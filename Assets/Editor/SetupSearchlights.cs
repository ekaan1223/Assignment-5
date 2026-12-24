using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only: connects all searchlights with the AlarmSystem so that they see Bond after the landing. The old one on the
/// tower gets the same script as the others instead of its Animator. Menu: POW > Setup Searchlights. It can run again.
/// </summary>
public static class SetupSearchlights
{
    static string outlineMaterialPath = "Assets/Environment/Materials/M_Light_SearchlightOutline_01a.mat";

    /// <summary>One line for every searchlight that draws the rim of its light. It can run again. Then save the scene.</summary>
    [MenuItem("POW/Setup Searchlight Outlines")]
    public static void SetupOutlines()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(outlineMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(material, outlineMaterialPath);
        }
        int count = 0;
        foreach (SearchlightSeeker seeker in Object.FindObjectsByType<SearchlightSeeker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (seeker.outline == null)
            {
                GameObject line = new GameObject("SearchlightOutline_01a");
                line.transform.SetParent(seeker.transform, false);
                seeker.outline = line.AddComponent<LineRenderer>();
            }
            LineRenderer outline = seeker.outline;
            outline.sharedMaterial = material;
            outline.useWorldSpace = true;
            outline.loop = true;
            outline.widthMultiplier = 0.3f;
            outline.numCornerVertices = 2;
            outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            outline.receiveShadows = false;
            outline.enabled = false;
            EditorUtility.SetDirty(outline);
            EditorUtility.SetDirty(seeker);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(seeker.gameObject.scene);
            count++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("POW searchlight outlines: " + count);
    }

    [MenuItem("POW/Setup Searchlights")]
    public static void Run()
    {
        List<string> report = new List<string>();
        AlarmSystem alarm = Object.FindFirstObjectByType<AlarmSystem>(FindObjectsInactive.Include);
        if (alarm == null || alarm.player == null)
        {
            Debug.LogError("POW searchlights:\nBAD no AlarmSystem with a Player in the open scene");
            return;
        }
        AddTower(alarm, report);

        alarm.searchlights.Clear();
        foreach (SearchlightSeeker searchlight in Object.FindObjectsByType<SearchlightSeeker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            searchlight.alarm = alarm;
            if (searchlight.groundLight != null && searchlight.sightDistance == 60f) searchlight.sightDistance = Mathf.Min(75f, searchlight.groundLight.range); // as far as its light reaches
            alarm.searchlights.Add(searchlight);
            Save(searchlight);
            if (searchlight.groundLight == null) report.Add("BAD " + searchlight.name + " has no Ground Light");
            else report.Add(searchlight.name + ": " + searchlight.groundLight.spotAngle + " degrees, " + searchlight.groundLight.range + " m, looks around " + searchlight.groundCenter.position.ToString("F0"));
        }
        alarm.searchlights.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        EditorUtility.SetDirty(alarm);
        EditorSceneManager.MarkSceneDirty(alarm.gameObject.scene);
        report.Add("Searchlights: " + alarm.searchlights.Count);
        Debug.Log("POW searchlights:\n" + string.Join("\n", report));
    }

    static void AddTower(AlarmSystem alarm, List<string> report)
    {
        GameObject tower = GameObject.Find("/Lighting/Searchlight");
        if (tower == null)
        {
            report.Add("BAD no /Lighting/Searchlight");
            return;
        }
        SearchlightSeeker old = tower.GetComponent<SearchlightSeeker>();
        if (old != null)
        {
            if (old.groundBeam == null) old.groundBeam = tower.transform.Find("Head/SpotLight/Beam").gameObject;
            if (old.ignoreNear < 1f) old.ignoreNear = 3.2f; // it stands behind the wall of the tower
            return;
        }

        Transform head = tower.transform.Find("Head");
        Transform mesh = head.Find("HeadMesh");
        Transform spot = head.Find("SpotLight");
        SearchlightSeeker seeker = tower.AddComponent<SearchlightSeeker>();
        seeker.head = head;
        seeker.tiltParts = new List<Transform> { mesh, spot };
        seeker.skyTarget = alarm.player.transform;
        seeker.groundLight = spot.GetComponent<Light>();
        seeker.groundBeam = spot.Find("Beam").gameObject;
        seeker.ignoreNear = 3.2f; // it stands behind the wall of the tower
        seeker.searchSky = false;
        seeker.groundRadius = 16f;
        seeker.seed = 77.3f;

        // In front of the castle, where its Animator looked too.
        Transform center = new GameObject("GroundCenter").transform;
        center.SetParent(tower.transform, false);
        center.position = new Vector3(-3f, -1f, -997f);
        seeker.groundCenter = center;

        Animator sweep = tower.GetComponent<Animator>();
        if (sweep != null)
        {
            sweep.enabled = false; // both would turn the head
            Save(sweep);
        }
        report.Add("The tower light has the script now");
    }

    static void Save(Component changed)
    {
        EditorUtility.SetDirty(changed);
        if (PrefabUtility.IsPartOfPrefabInstance(changed)) PrefabUtility.RecordPrefabInstancePropertyModifications(changed);
    }
}
