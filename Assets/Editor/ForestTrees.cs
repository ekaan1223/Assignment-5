using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only tool (never runs in the game). Unity draws terrain trees one by one, which was most of the frame time.
/// "POW > Make Forest Fast" puts the same trees (same places, turns and sizes) into one prefab of normal objects,
/// which Unity can draw in big groups, and turns the terrain's own trees off. The look does not change.
/// The terrain still remembers its trees: after painting or removing some, run the menu again.
/// "POW > Back To Terrain Trees" undoes it. Neither menu saves the scene.
/// </summary>
public static class ForestTrees
{
    static string forestPath = "Assets/Environment/Prefabs/PF_Nature_PineForest_01a.prefab";
    static string forestName = "PF_Nature_PineForest_01a";
    static float terrainTreeDistance = 600f;

    [MenuItem("POW/Make Forest Fast")]
    public static void MakeFast()
    {
        List<Terrain> terrains = TerrainsWithTrees();
        if (terrains.Count == 0)
        {
            Debug.LogError("POW forest: no terrain with trees in the open scene, nothing changed.");
            return;
        }

        int count = 0;
        GameObject root = new GameObject(forestName);
        foreach (Terrain terrain in terrains)
        {
            TerrainData data = terrain.terrainData;
            TreePrototype[] kinds = data.treePrototypes;
            foreach (TreeInstance tree in data.treeInstances)
            {
                GameObject prefab = kinds[tree.prototypeIndex].prefab;
                GameObject copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                Vector3 size = prefab.transform.localScale;
                copy.transform.localPosition = terrain.transform.position + Vector3.Scale(tree.position, data.size);
                copy.transform.localRotation = Quaternion.Euler(0f, tree.rotation * Mathf.Rad2Deg, 0f);
                copy.transform.localScale = new Vector3(size.x * tree.widthScale, size.y * tree.heightScale, size.z * tree.widthScale);
                count++;
            }
        }

        GameObject forestPrefab = PrefabUtility.SaveAsPrefabAsset(root, forestPath);
        Object.DestroyImmediate(root);
        if (forestPrefab == null)
        {
            Debug.LogError("POW forest: could not save " + forestPath + ", the scene was not changed.");
            return;
        }

        RemoveForest(terrains[0]);
        GameObject forest = (GameObject)PrefabUtility.InstantiatePrefab(forestPrefab, terrains[0].gameObject.scene);
        Undo.RegisterCreatedObjectUndo(forest, "Make forest fast");
        foreach (Terrain terrain in terrains) SetTerrainTrees(terrain, false);

        // The old forest object is gone, so the grapple's Forest field gets the new one.
        foreach (PlayerInteraction interaction in Object.FindObjectsByType<PlayerInteraction>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(interaction, "Make forest fast");
            interaction.forest = forest.transform;
            EditorUtility.SetDirty(interaction);
        }
        Debug.Log("POW forest: " + count + " trees are now one fast forest object. Save the scene to keep it.", forest);
    }

    [MenuItem("POW/Back To Terrain Trees")]
    public static void BackToTerrain()
    {
        List<Terrain> terrains = TerrainsWithTrees();
        if (terrains.Count == 0) return;

        RemoveForest(terrains[0]);
        foreach (Terrain terrain in terrains) SetTerrainTrees(terrain, true);
        Debug.Log("POW forest: the terrain draws its own trees again.");
    }

    // The map has several terrain tiles; only some of them have trees.
    static List<Terrain> TerrainsWithTrees()
    {
        List<Terrain> found = new List<Terrain>();
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain.terrainData != null && terrain.terrainData.treeInstanceCount > 0) found.Add(terrain);
        }
        return found;
    }

    static void RemoveForest(Terrain terrain)
    {
        foreach (GameObject sceneObject in terrain.gameObject.scene.GetRootGameObjects())
        {
            if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(sceneObject) == forestPath) Undo.DestroyObjectImmediate(sceneObject);
        }
    }

    // Distance 0 hides only the trees; grass and other terrain details stay.
    // The tree objects have their own colliders, so the terrain's copies are switched off with them.
    static void SetTerrainTrees(Terrain terrain, bool on)
    {
        Undo.RecordObject(terrain, "Terrain trees");
        terrain.treeDistance = on ? terrainTreeDistance : 0f;

        TerrainCollider terrainCollider = terrain.GetComponent<TerrainCollider>();
        SerializedObject serialized = new SerializedObject(terrainCollider);
        serialized.FindProperty("m_EnableTreeColliders").boolValue = on;
        serialized.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
    }
}
