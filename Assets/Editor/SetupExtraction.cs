using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only: puts the ropes that pull the hostages up
/// into the open scene (Mission > ExtractionRopes). Menu: POW > Setup Extraction. It can run again: what is there stays.
/// </summary>
public static class SetupExtraction
{
    static string meshPath = "Assets/Environment/Meshes/SM_Prop_Rope_01a.asset";
    static string materialPath = "Assets/Environment/Materials/M_Prop_Rope_01a.mat";
    static int ropeCount = 3;

    [MenuItem("POW/Setup Extraction")]
    public static void Run()
    {
        List<string> report = new List<string>();
        PlayerPickUp pickUp = Object.FindFirstObjectByType<PlayerPickUp>(FindObjectsInactive.Include);
        MissionManager mission = Object.FindFirstObjectByType<MissionManager>(FindObjectsInactive.Include);
        if (pickUp == null || mission == null)
        {
            Debug.LogError("POW extraction:\nBAD no PlayerPickUp or MissionManager in the open scene");
            return;
        }

        pickUp.ropes.RemoveAll(rope => rope == null);
        if (pickUp.ropes.Count == 0)
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            report.Add(mesh == null || material == null ? "BAD missing " + meshPath + " or " + materialPath : "Rope: " + mesh.vertexCount + " vertices, " + mesh.triangles.Length / 3 + " triangles, bounds " + mesh.bounds);
            if (mesh != null && material != null)
            {
                Transform root = new GameObject("ExtractionRopes").transform;
                root.SetParent(mission.transform, false);
                for (int i = 0; i < ropeCount; i++) pickUp.ropes.Add(MakeRope(root, i, mesh, material));
            }
        }
        if (pickUp.carryHint == "Bring the hostage to the exit    G to put down") pickUp.carryHint = "Bring the hostage to an exit    G to put down";
        EditorUtility.SetDirty(pickUp);
        EditorUtility.SetDirty(mission);
        EditorSceneManager.MarkSceneDirty(pickUp.gameObject.scene);
        report.Add((pickUp.ropes.Count == 0 ? "BAD " : "") + pickUp.ropes.Count + " ropes");

        foreach (Transform point in pickUp.dropPoints)
        {
            RaycastHit ceiling;
            bool isCovered = Physics.Raycast(point.position + Vector3.up, Vector3.up, out ceiling, 60f, ~0, QueryTriggerInteraction.Ignore);
            report.Add(point.name + " at " + point.position + ": " + (isCovered ? ceiling.transform.name + " is " + (ceiling.distance + 1f).ToString("F1") + " m above" : "open sky"));
        }
        Debug.Log("POW extraction:\n" + string.Join("\n", report));
    }

    static ExtractionRope MakeRope(Transform root, int number, Mesh mesh, Material material)
    {
        GameObject made = new GameObject("ExtractionRope_0" + (number + 1) + "a");
        made.transform.SetParent(root, false);
        ExtractionRope rope = made.AddComponent<ExtractionRope>();
        GameObject visual = new GameObject("SM_Prop_Rope_01a");
        visual.transform.SetParent(made.transform, false);
        visual.AddComponent<MeshFilter>().sharedMesh = mesh;
        visual.AddComponent<MeshRenderer>().sharedMaterial = material;
        visual.SetActive(false);
        rope.rope = visual.transform;
        return rope;
    }

}
