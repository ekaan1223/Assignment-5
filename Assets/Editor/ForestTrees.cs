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
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null || terrain.terrainData.treeInstanceCount == 0)
        {
            Debug.LogError("POW forest: no terrain with trees in the open scene, nothing changed.");
            return;
        }

        TerrainData data = terrain.terrainData;
        TreePrototype[] kinds = data.treePrototypes;
        GameObject root = new GameObject(forestName);
        foreach (TreeInstance tree in data.treeInstances)
        {
            GameObject prefab = kinds[tree.prototypeIndex].prefab;
            GameObject copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            Vector3 size = prefab.transform.localScale;
            copy.transform.localPosition = Vector3.Scale(tree.position, data.size);
            copy.transform.localRotation = Quaternion.Euler(0f, tree.rotation * Mathf.Rad2Deg, 0f);
            copy.transform.localScale = new Vector3(size.x * tree.widthScale, size.y * tree.heightScale, size.z * tree.widthScale);
        }

        GameObject forestPrefab = PrefabUtility.SaveAsPrefabAsset(root, forestPath);
        Object.DestroyImmediate(root);
        if (forestPrefab == null)
        {
            Debug.LogError("POW forest: could not save " + forestPath + ", the scene was not changed.");
            return;
        }

        RemoveForest(terrain);
        GameObject forest = (GameObject)PrefabUtility.InstantiatePrefab(forestPrefab, terrain.gameObject.scene);
        forest.transform.position = terrain.transform.position;
        Undo.RegisterCreatedObjectUndo(forest, "Make forest fast");
        SetTerrainTrees(terrain, false);
        Debug.Log("POW forest: " + data.treeInstanceCount + " trees are now one fast forest object. Save the scene to keep it.", forest);
    }

    [MenuItem("POW/Back To Terrain Trees")]
    public static void BackToTerrain()
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null) return;

        RemoveForest(terrain);
        SetTerrainTrees(terrain, true);
        Debug.Log("POW forest: the terrain draws its own trees again.", terrain);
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
