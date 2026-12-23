using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor-only: puts the rifle into the right hand of the soldier in the enemy prefab, so all soldiers have it.
/// Menu: POW > Setup Enemy Rifle. It makes one clean mesh out of the downloaded file (1.10 m long, muzzle along +Z, pivot
/// where the right hand holds it) with two toon materials, and finds its place in the hand from the aiming clip.
/// A rifle that is already in the hand stays as it is: move it by hand in the prefab, or delete it and run the menu again.
/// </summary>
public static class SetupEnemyRifle
{
    static string prefabPath = "Assets/Prefabs/Characters/PF_Character_Enemy_01a.prefab";
    static string folder = "Assets/ImportedAssets/Models/Props/M1Garand_01";
    static string sourcePath = folder + "/Source/SM_Prop_M1Garand_Source_01a.fbx";
    static string meshPath = folder + "/SM_Prop_M1Garand_01a.asset";
    static string woodPath = folder + "/M_Prop_M1GarandWood_01a.mat";
    static string metalPath = folder + "/M_Prop_M1GarandMetal_01a.mat";
    static string toonPath = "Assets/ImportedAssets/Characters/WehrmachtSoldier_01/M_Character_WehrmachtSoldierUniform_01a.mat";
    static string clipFolder = "Assets/ImportedAssets/Animations/Rifle Pack/";
    static string rifleName = "SM_Prop_M1Garand_01a";

    static float length = 1.1f;
    // Where the right hand holds it, in the units of the file: along the rifle and up (the narrow part behind the trigger).
    static Vector2 gripInFile = new Vector2(-1.5f, -1.2f);
    static float lengthInFile = 59.7133f;

    [MenuItem("POW/Setup Enemy Rifle")]
    public static void Run()
    {
        List<string> report = new List<string>();
        GameObject prefab = PrefabUtility.LoadPrefabContents(prefabPath);
        if (AddRifle(prefab, report)) PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
        PrefabUtility.UnloadPrefabContents(prefab);
        AssetDatabase.SaveAssets();
        Debug.Log("POW enemy rifle:\n" + string.Join("\n", report));
    }

    /// <summary>Returns true when the prefab changed.</summary>
    public static bool AddRifle(GameObject prefab, List<string> report)
    {
        GuardAnimation animation = prefab.GetComponent<GuardAnimation>();
        if (animation == null || animation.animator == null || !animation.animator.isHuman)
        {
            report.Add("BAD the soldier has no bones: run POW > Setup Enemy Model first");
            return false;
        }
        foreach (Transform child in prefab.GetComponentsInChildren<Transform>(true))
        {
            if (child.name != rifleName) continue;
            report.Add("The rifle is already in the hand, nothing changed");
            return false;
        }
        Mesh mesh = MakeMesh(report);
        AnimationClip aim = BondAnimations.LoadClip(clipFolder + "idle aiming.fbx");
        if (mesh == null || aim == null)
        {
            report.Add("BAD missing: " + (mesh == null ? sourcePath : "idle aiming.fbx"));
            return false;
        }

        // The place in the hand is measured on a copy, so the prefab keeps its T-pose.
        GameObject copy = Object.Instantiate(prefab);
        copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Animator body = copy.GetComponent<GuardAnimation>().animator;
        aim.SampleAnimation(body.gameObject, 0f);
        Vector3 right = Palm(body, true);
        Vector3 forward = (Palm(body, false) - right).normalized;
        Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
        Transform hand = body.GetBoneTransform(HumanBodyBones.RightHand);
        Vector3 localPosition = hand.InverseTransformPoint(right);
        Quaternion localRotation = Quaternion.Inverse(hand.rotation) * rotation;

        CheckClip(body, "idle aiming", localPosition, localRotation, report);
        CheckClip(body, "idle", localPosition, localRotation, report);
        CheckClip(body, "walk forward", localPosition, localRotation, report);
        CheckClip(body, "run forward", localPosition, localRotation, report);
        CheckClip(body, "death from the front", localPosition, localRotation, report);
        Object.DestroyImmediate(copy);

        GameObject rifle = new GameObject(rifleName);
        rifle.transform.SetParent(animation.animator.GetBoneTransform(HumanBodyBones.RightHand), false);
        rifle.transform.localPosition = localPosition;
        rifle.transform.localRotation = localRotation;
        rifle.AddComponent<MeshFilter>().sharedMesh = mesh;
        rifle.AddComponent<MeshRenderer>().sharedMaterials = new Material[] { ToonMaterial(woodPath, new Color(0.36f, 0.2f, 0.1f)), ToonMaterial(metalPath, new Color(0.16f, 0.17f, 0.19f)) };
        report.Add("Rifle in " + rifle.transform.parent.name + ", scale " + rifle.transform.lossyScale.ToString("F3"));
        return true;
    }

    // The middle of the palm: between the wrist and the middle finger, on the side to which the fingers bend.
    static Vector3 Palm(Animator body, bool isRight)
    {
        Vector3 wrist = body.GetBoneTransform(isRight ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand).position;
        Transform knuckle = body.GetBoneTransform(isRight ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
        Transform tip = body.GetBoneTransform(isRight ? HumanBodyBones.RightMiddleDistal : HumanBodyBones.LeftMiddleDistal);
        if (knuckle == null) knuckle = body.GetBoneTransform(isRight ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
        if (tip == null) tip = body.GetBoneTransform(isRight ? HumanBodyBones.RightIndexDistal : HumanBodyBones.LeftIndexDistal);
        if (knuckle == null) return wrist;
        Vector3 along = (knuckle.position - wrist).normalized;
        Vector3 bend = tip != null ? Vector3.ProjectOnPlane(tip.position - knuckle.position, along) : Vector3.zero;
        return Vector3.Lerp(wrist, knuckle.position, 0.8f) + (bend.magnitude > 0.005f ? bend.normalized * 0.03f : Vector3.zero);
    }

    // Numbers only: does the left hand stay at the rifle, and where does the muzzle point?
    static void CheckClip(Animator body, string clipName, Vector3 localPosition, Quaternion localRotation, List<string> report)
    {
        AnimationClip clip = BondAnimations.LoadClip(clipFolder + clipName + ".fbx");
        if (clip == null) return;
        for (int i = 0; i < 3; i++)
        {
            clip.SampleAnimation(body.gameObject, clip.length * i * 0.45f);
            Transform hand = body.GetBoneTransform(HumanBodyBones.RightHand);
            Vector3 grip = hand.TransformPoint(localPosition);
            Vector3 forward = hand.rotation * localRotation * Vector3.forward;
            Vector3 toLeft = Palm(body, false) - grip;
            float along = Vector3.Dot(toLeft, forward);
            Vector3 butt = grip - forward * 0.37f;
            float shoulder = Vector3.Distance(butt, body.GetBoneTransform(HumanBodyBones.RightUpperArm).position);
            report.Add(clipName + " " + i + ": left hand " + (toLeft - forward * along).magnitude.ToString("F2") + " m off the rifle, " + along.ToString("F2") + " m along; muzzle " + forward.ToString("F2")
                + "; butt to shoulder " + shoulder.ToString("F2") + " m; muzzle height " + (grip + forward * 0.73f).y.ToString("F2"));
        }
    }

    // ---------- Mesh and materials ----------

    static Mesh MakeMesh(List<string> report)
    {
        Mesh made = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (made != null) return made;
        ModelImporter importer = AssetImporter.GetAtPath(sourcePath) as ModelImporter;
        if (importer == null) return null;
        importer.isReadable = true;
        importer.importAnimation = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.SaveAndReimport();

        Mesh source = null;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(sourcePath))
        {
            if (asset is Mesh && (source == null || ((Mesh)asset).vertexCount > source.vertexCount)) source = (Mesh)asset;
        }
        if (source == null) return null;

        // In the file the muzzle points to +X, up is +Z and the bolt handle is at -Y. Unity turns X around when it imports.
        float unit = source.bounds.size.x / lengthInFile; // how big one unit of the file is now
        float scale = length / source.bounds.size.x;
        Vector3[] corners = source.vertices;
        Vector3[] normals = source.normals;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 p = corners[i];
            corners[i] = new Vector3(-p.y, p.z - gripInFile.y * unit, -p.x - gripInFile.x * unit) * scale;
            normals[i] = new Vector3(-normals[i].y, normals[i].z, -normals[i].x).normalized;
        }

        // Wood = the part with the lowest point (the sling loop under the stock belongs to it), all the rest is metal.
        int wood = 0;
        float lowest = Mathf.Infinity;
        for (int part = 0; part < source.subMeshCount; part++)
        {
            foreach (int corner in source.GetTriangles(part))
            {
                if (corners[corner].y >= lowest) continue;
                lowest = corners[corner].y;
                wood = part;
            }
        }
        List<int> woodCorners = new List<int>(source.GetTriangles(wood));
        List<int> metalCorners = new List<int>();
        for (int part = 0; part < source.subMeshCount; part++)
        {
            if (part != wood) metalCorners.AddRange(source.GetTriangles(part));
        }

        made = new Mesh();
        made.name = rifleName;
        made.vertices = corners;
        made.normals = normals;
        if (source.uv.Length == corners.Length) made.uv = source.uv;
        made.subMeshCount = 2;
        made.SetTriangles(woodCorners, 0);
        made.SetTriangles(metalCorners, 1);
        made.RecalculateBounds();
        AssetDatabase.CreateAsset(made, meshPath);
        report.Add("Mesh: " + made.bounds.min.ToString("F2") + " to " + made.bounds.max.ToString("F2") + ", " + woodCorners.Count / 3 + " wood and " + metalCorners.Count / 3 + " metal triangles");
        return made;
    }

    // The same toon look as the soldiers, with one plain color.
    static Material ToonMaterial(string path, Color color)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(AssetDatabase.LoadAssetAtPath<Material>(toonPath));
        foreach (string property in material.GetTexturePropertyNames()) material.SetTexture(property, null);
        material.SetColor("_BaseColor", color);
        material.SetColor("_Color", color);
        material.SetColor("_1st_ShadeColor", color * new Color(0.26f, 0.3f, 0.42f, 1f));
        material.SetColor("_2nd_ShadeColor", color * new Color(0.07f, 0.08f, 0.13f, 1f));
        material.SetFloat("_Outline_Width", 2f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
