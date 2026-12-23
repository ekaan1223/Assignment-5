using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only: gives the soldier in the enemy prefab his visible bullets, and the open scene the triangle above the soldiers
/// with its riser. Menu: POW > Setup Enemy Notice. It can run again: what is already there stays as it is.
/// </summary>
public static class SetupEnemyNotice
{
    static string prefabPath = "Assets/Prefabs/Characters/PF_Character_Enemy_01a.prefab";
    static string rifleName = "SM_Prop_M1Garand_01a";
    static string materialPath = "Assets/Materials/M_Prop_BulletTracer_01a.mat";
    static string shapePath = "Assets/ImportedAssets/UI/UI_NoticeMarker_01a.png";
    static string riserPath = "Assets/ImportedAssets/Sounds/Enemy/S_UI_NoticeRiser_01a.wav";

    [MenuItem("POW/Setup Enemy Notice")]
    public static void Run()
    {
        List<string> report = new List<string>();
        GameObject prefab = PrefabUtility.LoadPrefabContents(prefabPath);
        if (AddTracer(prefab, report)) PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
        PrefabUtility.UnloadPrefabContents(prefab);
        AddMarker(report);
        AssetDatabase.SaveAssets();
        Debug.Log("POW enemy notice:\n" + string.Join("\n", report));
    }

    /// <summary>Returns true when the prefab changed.</summary>
    public static bool AddTracer(GameObject prefab, List<string> report)
    {
        EnemyGuard guard = prefab.GetComponent<EnemyGuard>();
        Transform rifle = null;
        foreach (Transform child in prefab.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == rifleName) rifle = child;
        }
        if (guard == null || rifle == null)
        {
            report.Add("BAD no EnemyGuard or no rifle: run POW > Setup Enemy Rifle first");
            return false;
        }

        // Only values that still are the old ones change, so changes by hand stay.
        if (guard.noticeTime == 2.2f) guard.noticeTime = 3.5f;
        if (guard.noticeTimeNear == 0.6f) guard.noticeTimeNear = 1.2f;

        Transform muzzle = rifle.Find("Muzzle");
        if (muzzle == null)
        {
            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(rifle, false);
            muzzle.localPosition = MuzzlePlace(rifle.GetComponent<MeshFilter>().sharedMesh);
        }
        if (guard.tracer == null)
        {
            GameObject made = new GameObject("BulletTracer");
            made.transform.SetParent(prefab.transform, false);
            guard.tracer = made.AddComponent<BulletTracer>();
            LineRenderer line = made.AddComponent<LineRenderer>();
            line.sharedMaterial = TracerMaterial();
            line.startWidth = 0.005f; // the tail
            line.endWidth = 0.05f;
            line.useWorldSpace = true;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            guard.tracer.line = line;
        }
        guard.tracer.muzzle = muzzle;
        report.Add("Tracer from " + muzzle.localPosition.ToString("F3") + " on the rifle, notice " + guard.noticeTimeNear + " to " + guard.noticeTime + " s");
        return true;
    }

    // The middle of the front end of the barrel (+Z).
    static Vector3 MuzzlePlace(Mesh mesh)
    {
        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (Vector3 corner in mesh.vertices)
        {
            if (corner.z < mesh.bounds.max.z - 0.01f) continue;
            sum += corner;
            count++;
        }
        Vector3 place = sum / Mathf.Max(1, count);
        place.z = mesh.bounds.max.z;
        return place;
    }

    static Material TracerMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material != null) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetColor("_BaseColor", new Color(3f, 2.2f, 0.9f, 1f)); // brighter than white, so it glows with bloom
        AssetDatabase.CreateAsset(material, materialPath);
        return material;
    }

    static void AddMarker(List<string> report)
    {
        AlarmSystem alarm = Object.FindFirstObjectByType<AlarmSystem>(FindObjectsInactive.Include);
        if (alarm == null || alarm.comicWords == null || alarm.comicWords.viewCamera == null)
        {
            report.Add("BAD no AlarmSystem in the open scene, or its Comic Words have no camera");
            return;
        }

        NoticeMarker marker = Object.FindFirstObjectByType<NoticeMarker>(FindObjectsInactive.Include);
        if (marker == null)
        {
            GameObject made = new GameObject("NoticeMarker");
            made.transform.SetParent(alarm.transform, false);
            marker = made.AddComponent<NoticeMarker>();
            marker.riserSource = made.AddComponent<AudioSource>();
            marker.riserSource.playOnAwake = false;
            marker.riserSource.spatialBlend = 0f;
        }
        marker.alarm = alarm;
        marker.viewCamera = alarm.comicWords.viewCamera;
        if (marker.shape == null) marker.shape = LoadShape();
        if (marker.riser == null) marker.riser = AssetDatabase.LoadAssetAtPath<AudioClip>(riserPath);
        EditorUtility.SetDirty(marker);
        EditorSceneManager.MarkSceneDirty(marker.gameObject.scene);
        report.Add((marker.shape == null || marker.riser == null ? "BAD " : "") + "Marker: shape " + marker.shape + ", riser " + marker.riser + ", " + alarm.guards.Count + " soldiers");
        foreach (EnemyGuard guard in alarm.guards)
        {
            if (guard == null || guard.tracer == null || guard.tracer.muzzle == null || guard.tracer.line == null) report.Add("BAD no tracer: " + guard);
        }
    }

    static Texture2D LoadShape()
    {
        TextureImporter importer = AssetImporter.GetAtPath(shapePath) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.GUI)
        {
            importer.textureType = TextureImporterType.GUI; // clamped, no mip maps
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(shapePath);
    }
}
