using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;

/// <summary>
/// Editor-only helper: POW > Fill Climb Edges. Finds the edges Bond can get up on with the hook (the list "Platforms" on
/// PlayerInteraction) and puts a thin line on each of them, all in one mesh: SpyMarkers/SM_SpyMarker_ClimbEdges_01a.
/// Rocks and wreck parts have no straight edges, so they go as a whole into the spy vision group "Climb Shapes".
/// POW > Fill Hook Platforms runs it too. Run one of them when something high was added, moved or deleted.
/// The markers have no picture of their own (spy vision only), so this also draws them in the Scene view while Gizmos are on.
/// </summary>
public static class SpyClimbEdges
{
    const float Step = 0.2f;         // an edge is measured in pieces of this length
    const float ShortestLine = 0.5f;
    const float LineWidth = 0.05f;
    const float Flat = 0.6f;         // a face whose normal points up at least this much is a top

    const string markerPrefix = "SM_SpyMarker_";
    const string edgesName = markerPrefix + "ClimbEdges_01a";
    const string meshPath = "Assets/Environment/Meshes/" + edgesName + ".asset";
    const string materialPath = "Assets/Shaders/SpyVision_01/M_SpyVision_Marker_01a.mat";
    static Color softCyan = new Color(0.15f, 0.85f, 1f, 1f);

    public struct Line
    {
        public Vector3 from;
        public Vector3 to;
        public Collider platform;
    }

    private class Rim
    {
        public Vector3 from;
        public Vector3 to;
        public Vector3 inside; // a point on the top next to it
        public int tops;
    }

    [MenuItem("POW/Fill Climb Edges")]
    public static void Run()
    {
        PlayerInteraction interaction = Object.FindFirstObjectByType<PlayerInteraction>(FindObjectsInactive.Include);
        SpyVision spy = Object.FindFirstObjectByType<SpyVision>(FindObjectsInactive.Include);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (interaction == null || interaction.controller == null || spy == null || material == null)
        {
            Debug.LogWarning("POW: no PlayerInteraction (with its Controller) or SpyVision in the scene, or no " + materialPath + ".");
            return;
        }

        List<Renderer> shapes;
        List<Line> lines = FindLines(interaction, spy, out shapes);
        MeshFilter filter = EdgesObject(material);
        SaveMesh(filter, lines);

        Undo.RecordObject(spy, "Fill climb edges");
        SpyGroup edges = Group(spy, "Climb Edges", SpyLook.FlatLine, 0.55f, interaction.platformRange);
        edges.renderers = new List<Renderer> { filter.GetComponent<MeshRenderer>() };
        Group(spy, "Climb Shapes", SpyLook.OutlineOnly, 0.5f, interaction.platformRange).renderers = shapes;
        EditorUtility.SetDirty(spy);
        EditorSceneManager.MarkSceneDirty(spy.gameObject.scene);
        Debug.Log("POW: climb edges filled: " + lines.Count + " lines, " + lines.Sum(l => Vector3.Distance(l.from, l.to)).ToString("F0") + " m, and " + shapes.Count + " rocks and wreck parts.", filter);
    }

    // ---------- Finding the edges ----------

    /// <summary>Every edge of the hook platforms he can stand on, with a much lower floor in front of it.</summary>
    public static List<Line> FindLines(PlayerInteraction interaction, SpyVision spy, out List<Renderer> shapes)
    {
        Physics.SyncTransforms();
        List<Line> lines = new List<Line>();
        List<Renderer> whole = new List<Renderer>();
        List<Bounds> secrets = SecretPlaces(spy);
        foreach (Collider platform in interaction.platforms)
        {
            if (platform == null || !platform.enabled || !platform.gameObject.activeInHierarchy) continue;
            if (!IsBuilt(platform))
            {
                whole.AddRange(platform.GetComponentsInChildren<MeshRenderer>());
                continue;
            }
            foreach (Rim rim in FindRims(platform)) AddLines(rim, platform, interaction, secrets, lines);
        }
        shapes = whole.Distinct().ToList();
        return lines;
    }

    // Walls, floors and beams have straight edges; rocks, the wreck and the tent do not.
    static bool IsBuilt(Collider platform)
    {
        return platform.GetComponent<ProBuilderMesh>() != null || platform.name.Contains("Railing");
    }

    // The way the hostage tells about stays a secret here too.
    static List<Bounds> SecretPlaces(SpyVision spy)
    {
        List<Bounds> places = new List<Bounds>();
        foreach (SpyGroup group in spy.groups)
        {
            if (!group.afterSecret) continue;
            foreach (Renderer r in group.renderers)
            {
                if (r == null) continue;
                Bounds place = r.bounds;
                place.Expand(1f);
                places.Add(place);
            }
        }
        return places;
    }

    static IEnumerable<Rim> FindRims(Collider platform)
    {
        Vector3[] points;
        int[] corners;
        GetShape(platform, out points, out corners);

        Dictionary<(Vector3Int, Vector3Int), Rim> rims = new Dictionary<(Vector3Int, Vector3Int), Rim>();
        for (int t = 0; t < corners.Length; t += 3)
        {
            Vector3 a = points[corners[t]], b = points[corners[t + 1]], c = points[corners[t + 2]];
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.magnitude < 0.00001f || normal.normalized.y < Flat) continue;
            AddRim(rims, a, b, c);
            AddRim(rims, b, c, a);
            AddRim(rims, c, a, b);
        }
        return rims.Values.Where(rim => rim.tops == 1); // two tops: a line inside a flat floor
    }

    static void AddRim(Dictionary<(Vector3Int, Vector3Int), Rim> rims, Vector3 from, Vector3 to, Vector3 inside)
    {
        Vector3Int a = Vector3Int.RoundToInt(from * 200f), b = Vector3Int.RoundToInt(to * 200f);
        if (a == b) return;
        (Vector3Int, Vector3Int) key = IsBefore(a, b) ? (a, b) : (b, a);
        Rim rim;
        if (!rims.TryGetValue(key, out rim))
        {
            rim = new Rim { from = from, to = to, inside = inside };
            rims.Add(key, rim);
        }
        rim.tops++;
    }

    static bool IsBefore(Vector3Int a, Vector3Int b)
    {
        return a.x != b.x ? a.x < b.x : a.y != b.y ? a.y < b.y : a.z < b.z;
    }

    // In world space, with the corners of every triangle clockwise when you look at its front.
    static void GetShape(Collider platform, out Vector3[] points, out int[] corners)
    {
        MeshCollider meshCollider = platform as MeshCollider;
        BoxCollider box = platform as BoxCollider;
        Matrix4x4 place = platform.transform.localToWorldMatrix;
        if (meshCollider != null && meshCollider.sharedMesh != null)
        {
            points = meshCollider.sharedMesh.vertices;
            corners = meshCollider.sharedMesh.triangles;
        }
        else if (box != null)
        {
            points = new Vector3[8];
            for (int i = 0; i < 8; i++) points[i] = box.center + Vector3.Scale(box.size, new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2 & 1) - 0.5f));
            corners = new int[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
        }
        else
        {
            points = new Vector3[0];
            corners = new int[0];
        }
        points = points.Select(p => place.MultiplyPoint3x4(p)).ToArray();
        if (place.determinant < 0f) System.Array.Reverse(corners);
    }

    static void AddLines(Rim rim, Collider platform, PlayerInteraction interaction, List<Bounds> secrets, List<Line> lines)
    {
        Vector3 along = rim.to - rim.from;
        Vector3 away = Vector3.Cross(along, Vector3.up).normalized;
        if (away == Vector3.zero) return;
        if (Vector3.Dot(away, rim.inside - rim.from) > 0f) away = -away;

        int count = Mathf.Max(1, Mathf.CeilToInt(along.magnitude / Step));
        int first = -1;
        for (int i = 0; i <= count; i++)
        {
            Vector3 middle = rim.from + along * ((i + 0.5f) / count);
            bool isGood = i < count && !secrets.Exists(place => place.Contains(middle)) && IsClimbable(middle, away, interaction);
            if (isGood && first < 0) first = i;
            if (isGood || first < 0) continue;

            Line line = new Line { from = rim.from + along * ((float)first / count), to = rim.from + along * ((float)i / count), platform = platform };
            if (Vector3.Distance(line.from, line.to) >= ShortestLine) lines.Add(line);
            first = -1;
        }
    }

    // The same questions PlayerInteraction asks (FindEdge, FindStand, IsWorthAHook): the top really ends here, there is
    // air in front of it and a place to stand behind it, and the floor in front is much lower.
    static bool IsClimbable(Vector3 edge, Vector3 away, PlayerInteraction interaction)
    {
        if (IsUnderGround(edge) || HasTop(edge + away * 0.1f, interaction)) return false;
        RaycastHit rim; // something else on top of it: then that has the edge
        if (Physics.Raycast(edge - away * 0.04f + Vector3.up * 0.5f, Vector3.down, out rim, 0.6f, interaction.aimLayers, QueryTriggerInteraction.Ignore) && rim.point.y > edge.y + 0.06f) return false;
        Vector3 front = edge + away * (interaction.controller.radius + 0.1f) + Vector3.up * 0.1f;
        if (Physics.CheckSphere(front, 0.12f, interaction.aimLayers, QueryTriggerInteraction.Ignore)) return false;

        Vector3 start = edge + away * 0.1f + Vector3.up * 0.4f;
        foreach (float forward in new float[] { interaction.climbForward, 0.3f, 0.15f, interaction.climbForward + 0.4f })
        {
            RaycastHit top;
            Vector3 above = start - away * (forward + 0.1f);
            if (Physics.Linecast(start, above, interaction.aimLayers, QueryTriggerInteraction.Ignore)) continue;
            if (!Physics.Raycast(above, Vector3.down, out top, 1.8f, interaction.aimLayers, QueryTriggerInteraction.Ignore) || top.normal.y < 0.5f) continue;
            if (!HasRoom(top.point + Vector3.up * 0.05f, interaction)) continue;

            // A ray does not see a wall from the inside, so once more from the free place back to the front.
            if (Physics.Linecast(above, start, interaction.aimLayers, QueryTriggerInteraction.Ignore)) return false;
            if (Physics.Linecast(start, front, interaction.aimLayers, QueryTriggerInteraction.Ignore)) return false;
            RaycastHit floor;
            bool hasFloor = Physics.Raycast(front, Vector3.down, out floor, 100f, interaction.aimLayers, QueryTriggerInteraction.Ignore);
            return !hasFloor || top.point.y - floor.point.y >= interaction.platformMinHeight;
        }
        return false;
    }

    static bool HasTop(Vector3 place, PlayerInteraction interaction)
    {
        return Physics.Raycast(place + Vector3.up * 0.3f, Vector3.down, 0.7f, interaction.aimLayers, QueryTriggerInteraction.Ignore);
    }

    static bool HasRoom(Vector3 feet, PlayerInteraction interaction)
    {
        float radius = interaction.controller.radius * 0.8f;
        return !Physics.CheckCapsule(feet + Vector3.up * (radius + 0.05f), feet + Vector3.up * (interaction.controller.height - radius), radius, interaction.aimLayers, QueryTriggerInteraction.Ignore);
    }

    // Earth is no obstacle for the questions above, so the outside of the tunnels would look climbable.
    static bool IsUnderGround(Vector3 place)
    {
        foreach (Terrain land in Terrain.activeTerrains)
        {
            Vector3 local = place - land.transform.position;
            Vector3 size = land.terrainData.size;
            if (local.x < 0f || local.z < 0f || local.x >= size.x || local.z >= size.z) continue;
            if (local.y > land.SampleHeight(place) - 0.3f) return false;
            int holes = land.terrainData.holesResolution;
            return !land.terrainData.IsHole((int)(local.x / size.x * holes), (int)(local.z / size.z * holes));
        }
        return false;
    }

    // ---------- The lines in the scene ----------

    static MeshFilter EdgesObject(Material material)
    {
        GameObject root = GameObject.Find("/SpyMarkers");
        if (root == null)
        {
            root = new GameObject("SpyMarkers");
            Undo.RegisterCreatedObjectUndo(root, "Fill climb edges");
        }
        Transform old = root.transform.Find(edgesName);
        if (old != null) return old.GetComponent<MeshFilter>();

        GameObject made = new GameObject(edgesName, typeof(MeshFilter), typeof(MeshRenderer));
        Undo.RegisterCreatedObjectUndo(made, "Fill climb edges");
        made.transform.SetParent(root.transform, false);
        SetUpMarker(made.GetComponent<MeshRenderer>(), material);
        return made.GetComponent<MeshFilter>();
    }

    public static void SetUpMarker(MeshRenderer marker, Material material)
    {
        marker.sharedMaterials = new Material[] { material };
        marker.shadowCastingMode = ShadowCastingMode.Off;
        marker.receiveShadows = false;
        marker.lightProbeUsage = LightProbeUsage.Off;
        marker.reflectionProbeUsage = ReflectionProbeUsage.Off;
        marker.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
    }

    // Each line is a long thin box, so it can be seen from every side.
    static void SaveMesh(MeshFilter filter, List<Line> lines)
    {
        List<Vector3> points = new List<Vector3>();
        List<int> corners = new List<int>();
        int[] box = { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
        foreach (Line line in lines)
        {
            Vector3 along = (line.to - line.from).normalized * (LineWidth * 0.5f);
            Vector3 side = Vector3.Cross(Vector3.up, along).normalized * (LineWidth * 0.5f);
            Vector3 up = Vector3.Cross(along, side).normalized * (LineWidth * 0.5f);
            int first = points.Count;
            for (int i = 0; i < 8; i++)
            {
                Vector3 end = (i & 1) == 0 ? line.from - along : line.to + along;
                points.Add(filter.transform.InverseTransformPoint(end + up * ((i >> 1 & 1) * 2 - 1) + side * ((i >> 2 & 1) * 2 - 1)));
            }
            corners.AddRange(box.Select(c => c + first));
        }

        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        mesh.Clear();
        mesh.name = edgesName;
        mesh.indexFormat = points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(points);
        mesh.SetTriangles(corners, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(mesh, meshPath);
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);
        filter.sharedMesh = mesh;
        EditorUtility.SetDirty(filter);
    }

    // The colour, look and range of a group that is already there stay as they are.
    static SpyGroup Group(SpyVision spy, string name, SpyLook look, float strength, float range)
    {
        SpyGroup group = spy.groups.Find(g => g.name == name);
        if (group != null) return group;
        group = new SpyGroup { name = name, look = look, color = new Color(softCyan.r, softCyan.g, softCyan.b, strength), range = range };
        spy.groups.Add(group);
        return group;
    }

    // ---------- Scene view ----------

    [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
    static void DrawMarkers(SpyVision spy, GizmoType type)
    {
        foreach (SpyGroup group in spy.groups)
        {
            if (group.look == SpyLook.FlatLine && (type & GizmoType.Selected) == 0) continue; // the many lines only while the Main Camera is selected
            foreach (Renderer r in group.renderers)
            {
                if (r == null || !r.name.StartsWith(markerPrefix)) continue;
                MeshFilter filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                Gizmos.color = new Color(group.color.r, group.color.g, group.color.b, 0.6f);
                Gizmos.matrix = r.localToWorldMatrix;
                Gizmos.DrawMesh(filter.sharedMesh);
            }
        }
    }
}
