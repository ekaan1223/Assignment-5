using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Editor-only: puts a soldier model with bones (Mixamo FBX) into the enemy prefab, so all soldiers in the scene get it.
/// Copy the FBX files (the character and his clips) into the Nazi Officer folder, then menu: POW > Setup Enemy Model.
/// It imports the FBX as Humanoid, makes it as tall as the old model, uses our materials and connects the clips.
/// Without such an FBX it only makes the Animator Controller ready and says what is missing.
/// Clips chosen by hand in AC_Enemy_01a stay.
/// </summary>
public static class SetupEnemyModel
{
    static string prefabPath = "Assets/Prefabs/Characters/PF_Character_Enemy_01a.prefab";
    static string modelFolder = "Assets/ImportedAssets/Characters/WehrmachtSoldier_01";
    static string rifleFolder = "Assets/ImportedAssets/Animations/Rifle Pack";
    static string newModelFolder = "Assets/ImportedAssets/Characters/Nazi Officer";
    static string clipFolder = modelFolder + "/Animations";
    static string controllerPath = clipFolder + "/AC_Enemy_01a.controller";
    static string bondClips = "Assets/ImportedAssets/Characters/MrBond_01/Animations/";
    static string takedownClips = "Assets/ImportedAssets/Animations/TakeDown/";
    static float soldierHeight = 1.75f;
    static bool dieClip; // a real one, not the sleeping clip
    static Avatar soldierAvatar;
    static float soldierScale = 1f;
    static float walkSpeed, runSpeed; // how fast the clips themselves walk and run
    static List<string> report = new List<string>();

    [MenuItem("POW/Setup Enemy Model")]
    public static void Run()
    {
        report.Clear();
        string path = FindModel();
        if (path == null) report.Add("Kemikli model yok: Mixamo FBX'ini " + newModelFolder + " klasörüne koy ve bu menüye tekrar bas.");
        else PrepareModel(path);
        soldierAvatar = path != null ? LoadAvatar(path) : null;
        AnimatorController controller = MakeController();
        FillPrefab(path, controller);
        AssetDatabase.SaveAssets();
        Debug.Log("POW enemy model:\n" + string.Join("\n", report));
    }

    // The newest FBX in the folder that has a skin.
    static string FindModel()
    {
        string best = null;
        foreach (string file in ModelFiles(modelFolder, newModelFolder))
        {
            string path = file.Replace('\\', '/');
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null || model.GetComponentInChildren<SkinnedMeshRenderer>(true) == null)
            {
                report.Add(path + ": kemik yok, geçildi");
                continue;
            }
            if (best == null || File.GetLastWriteTime(path) > File.GetLastWriteTime(best)) best = path;
        }
        return best;
    }

    static List<string> ModelFiles(params string[] folders)
    {
        List<string> files = new List<string>();
        foreach (string folder in folders)
        {
            if (Directory.Exists(folder)) files.AddRange(Directory.GetFiles(folder, "*.fbx", SearchOption.AllDirectories));
        }
        return files;
    }

    static void PrepareModel(string path)
    {
        ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(path);
        float height = Height(path);
        bool isReady = importer.animationType == ModelImporterAnimationType.Human && !importer.importAnimation && Mathf.Abs(height - soldierHeight) < 0.02f;
        if (!isReady)
        {
            // The import scale makes him 1.75 m tall, the Transform scale stays 1. First the size and then the Humanoid
            // avatar: an avatar made before keeps the old size of the bones.
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.humanDescription = new HumanDescription();
            importer.globalScale = 1f;
            importer.SaveAndReimport();
            height = Height(path);
            if (height > 0.0001f) importer.globalScale = soldierHeight / height;
            importer.SaveAndReimport();
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
        }
        soldierScale = importer.globalScale;
        Avatar avatar = LoadAvatar(path);
        bool isHuman = avatar != null && avatar.isValid && avatar.isHuman;
        report.Add((isHuman ? "" : "BAD ") + path + ": " + height.ToString("F2") + " m -> " + Height(path).ToString("F2") + " m, Humanoid " + isHuman);
    }

    static float Height(string path)
    {
        GameObject copy = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        Bounds bounds = MeshBounds(copy);
        Object.DestroyImmediate(copy);
        return bounds.size.y;
    }

    // The real corners: the bounds of a skinned mesh can be much bigger than the body.
    static Bounds MeshBounds(GameObject model)
    {
        bool isFirst = true;
        Bounds bounds = new Bounds();
        foreach (SkinnedMeshRenderer skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            foreach (Vector3 corner in mesh.vertices)
            {
                Vector3 place = skin.transform.TransformPoint(corner);
                if (isFirst) bounds = new Bounds(place, Vector3.zero);
                else bounds.Encapsulate(place);
                isFirst = false;
            }
            Object.DestroyImmediate(mesh);
        }
        return bounds;
    }

    static Avatar LoadAvatar(string path)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is Avatar) return (Avatar)asset;
        }
        return null;
    }

    // ---------- Prefab ----------

    static void FillPrefab(string modelPath, AnimatorController controller)
    {
        GameObject prefab = PrefabUtility.LoadPrefabContents(prefabPath);
        EnemyGuard guard = prefab.GetComponent<EnemyGuard>();
        guard.body = prefab.GetComponent<CapsuleCollider>();
        GuardAnimation animation = prefab.GetComponent<GuardAnimation>();
        if (animation == null) animation = prefab.AddComponent<GuardAnimation>();
        animation.guard = guard;
        animation.hasDieClip = dieClip;
        if (walkSpeed > 0.3f) animation.walkClipSpeed = walkSpeed;
        if (runSpeed > 0.3f) animation.runClipSpeed = runSpeed;
        if (animation.model == null)
        {
            // The old model is the only child with meshes that is not the view shape.
            foreach (Transform child in prefab.transform)
            {
                if (child.name != "VisionCone" && !child.name.Contains("Blockout") && child.GetComponentInChildren<Renderer>(true) != null) animation.model = child;
            }
        }
        report.Add("Model: " + (animation.model != null ? animation.model.name : "BAD none"));

        if (modelPath != null)
        {
            Transform old = animation.model;
            GameObject made = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath), prefab.transform);
            made.name = "SK_Character_WehrmachtSoldier";
            Bounds bounds = MeshBounds(made);
            made.transform.localPosition = new Vector3(0f, -bounds.min.y, 0f); // the feet on the ground, wherever the pivot is
            UseOurMaterials(made, old);
            Animator animator = made.GetComponent<Animator>();
            if (animator == null) animator = made.AddComponent<Animator>();
            animator.avatar = LoadAvatar(modelPath);
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            animation.animator = animator;
            animation.model = made.transform;
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
                if (old != null) old.gameObject.SetActive(false);
            }
            SetupEnemyRifle.AddRifle(prefab, report); // the old rifle and hit zones went away with the old bones
            SetupEnemyHitZones.AddZones(prefab, report);
            SetupEnemyNotice.AddTracer(prefab, report);
        }
        PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
        PrefabUtility.UnloadPrefabContents(prefab);
    }

    // Mixamo keeps the names of the materials (or of the meshes), so each part finds the material the old part had.
    static void UseOurMaterials(GameObject model, Transform old)
    {
        string[] parts = { "Equipment", "Gear", "Skin", "Uniform" };
        List<Renderer> oldParts = new List<Renderer>();
        if (old != null) oldParts.AddRange(old.GetComponentsInChildren<Renderer>(true));
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                string name = (materials[i] != null ? materials[i].name : "") + " " + renderer.name;
                Material ours = InfantryMaterial(name);
                foreach (string part in parts)
                {
                    if (ours == null && name.ToLower().Contains(part.ToLower())) ours = AssetDatabase.LoadAssetAtPath<Material>(modelFolder + "/M_Character_WehrmachtSoldier" + part + "_01a.mat");
                }
                foreach (Renderer oldPart in oldParts)
                {
                    if (ours == null && oldPart.name == renderer.name) ours = oldPart.sharedMaterials[Mathf.Min(i, oldPart.sharedMaterials.Length - 1)];
                }
                report.Add((ours == null ? "BAD " : "") + renderer.name + " [" + (materials[i] != null ? materials[i].name : "-") + "] -> " + (ours != null ? ours.name : "no material found"));
                if (ours != null) materials[i] = ours;
            }
            renderer.sharedMaterials = materials;
        }
    }

    // The grey infantryman: three materials, made the first time from the textures next to him.
    static Material InfantryMaterial(string name)
    {
        string part = name.Contains("M_Soldier_Head") ? "Head" : name.Contains("M_Soldier_Eyes") ? "Eyes" : name.Contains("M_Soldier_") ? "Uniform" : "";
        if (part == "") return null;
        string path = newModelFolder + "/M_Character_GreyInfantry" + part + "_01a.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        // A copy of the old soldier's material, so the shader and the look stay the same.
        material = new Material(AssetDatabase.LoadAssetAtPath<Material>(modelFolder + "/M_Character_WehrmachtSoldier" + (part == "Uniform" ? "Uniform" : "Skin") + "_01a.mat"));
        foreach (string property in material.GetTexturePropertyNames())
        {
            Texture texture = material.GetTexture(property);
            if (texture != null && AssetDatabase.GetAssetPath(texture).StartsWith(modelFolder)) material.SetTexture(property, null);
        }
        string color = part == "Head" ? "german_head01_d" : part == "Eyes" ? "Map__13_Composite" : "infantry46_trousers_sniper_d";
        Texture map = AssetDatabase.LoadAssetAtPath<Texture>(newModelFolder + "/textures/" + color + ".png");
        if (map == null) report.Add("BAD texture missing: " + color);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", map);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", map);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ---------- Animator Controller ----------

    static AnimatorController MakeController()
    {
        Directory.CreateDirectory(clipFolder);
        AssetDatabase.Refresh();
        PrepareClip(takedownClips + "Ch49_nonPBR@Double Leg Takedown - Victim.fbx", "TakedownVictim", false);
        PrepareClip(takedownClips + "Ch49_nonPBR@Laying Sleeping.fbx", "LayingSleeping", true);

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("Pose", AnimatorControllerParameterType.Int);
            controller.AddParameter(new AnimatorControllerParameter { name = "MoveSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        }

        // Soldier clips by their file names. Until they are there he uses Mr. Bond's clips.
        AddState(controller, GuardPose.Idle, SoldierClip("SoldierIdle", true, "rifle idle", "idle") ?? bondClips + "A_MrBond@Idle.fbx", false);
        AddState(controller, GuardPose.Walk, SoldierClip("SoldierWalk", true, "rifle walk", "walk forward") ?? bondClips + "A_MrBond@PistolWalk.fbx", true);
        AddState(controller, GuardPose.Run, SoldierClip("SoldierRun", true, "rifle run", "run forward") ?? bondClips + "A_MrBond@PistolRun.fbx", true);
        AddState(controller, GuardPose.Aim, SoldierClip("SoldierAim", true, "firing rifle", "idle aiming") ?? bondClips + "A_MrBond@PistolIdle.fbx", false);
        AddState(controller, GuardPose.Die, SoldierClip("SoldierDie", false, "death from the front") ?? takedownClips + "Ch49_nonPBR@Laying Sleeping.fbx", false);
        dieClip = !report[report.Count - 1].EndsWith("LayingSleeping");
        AddState(controller, GuardPose.TakedownVictim, takedownClips + "Ch49_nonPBR@Double Leg Takedown - Victim.fbx", false);
        AddState(controller, GuardPose.Sleep, takedownClips + "Ch49_nonPBR@Laying Sleeping.fbx", false);
        walkSpeed = ClipSpeed(controller, GuardPose.Walk);
        runSpeed = ClipSpeed(controller, GuardPose.Run);
        EditorUtility.SetDirty(controller);
        return controller;
    }

    static void AddState(AnimatorController controller, GuardPose pose, string clipPath, bool followsSpeed)
    {
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState state = null;
        foreach (ChildAnimatorState child in machine.states)
        {
            if (child.state.name == pose.ToString()) state = child.state;
        }
        if (state == null)
        {
            state = machine.AddState(pose.ToString(), new Vector3(350f, (int)pose * 60f, 0f));
            state.speedParameter = "MoveSpeed";
            state.speedParameterActive = followsSpeed;
            AnimatorStateTransition transition = machine.AddAnyStateTransition(state);
            transition.AddCondition(AnimatorConditionMode.Equals, (int)pose, "Pose");
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = pose == GuardPose.TakedownVictim ? 0.1f : 0.25f;
            transition.canTransitionToSelf = false;
            if (pose == GuardPose.Idle) machine.defaultState = state;
        }
        // Mr. Bond's clip is only a stand-in: a soldier clip takes its place, a clip chosen by hand stays.
        bool isStandIn = state.motion == null || AssetDatabase.GetAssetPath(state.motion).StartsWith(bondClips) || (pose == GuardPose.Die && AssetDatabase.GetAssetPath(state.motion).StartsWith(takedownClips));
        if (isStandIn) state.motion = BondAnimations.LoadClip(clipPath);
        EditorUtility.SetDirty(state);
        report.Add((state.motion == null ? "BAD " : "") + state.name + ": " + (state.motion != null ? state.motion.name : "klip yok, " + clipPath));
    }

    static float ClipSpeed(AnimatorController controller, GuardPose pose)
    {
        foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
        {
            AnimationClip clip = child.state.motion as AnimationClip;
            if (child.state.name != pose.ToString() || clip == null) continue;
            report.Add(clip.name + " moves " + clip.averageSpeed.ToString("F2") + " m/s");
            return new Vector2(clip.averageSpeed.x, clip.averageSpeed.z).magnitude;
        }
        return 0f;
    }

    // The clip file with this name, ready to use. null = none.
    static string SoldierClip(string name, bool isLoop, params string[] words)
    {
        foreach (string word in words)
        {
            foreach (string file in ModelFiles(newModelFolder, rifleFolder))
            {
                string path = file.Replace('\\', '/');
                string fileName = Path.GetFileNameWithoutExtension(path).ToLower();
                if (fileName.Substring(fileName.IndexOf('@') + 1) != word) continue;
                PrepareClip(path, name, isLoop, !isLoop);
                UseSoldierAvatar(path);
                return path;
            }
        }
        return null;
    }

    // The rifle clips were made on the skeleton of this soldier, so they use his Humanoid avatar: nothing gets lost on the way.
    static void UseSoldierAvatar(string path)
    {
        ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(path);
        if (soldierAvatar == null || importer.sourceAvatar == soldierAvatar) return;
        importer.globalScale = soldierScale;
        importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
        importer.sourceAvatar = soldierAvatar;
        importer.SaveAndReimport();
    }

    // keepsWay: the way the body falls is part of the pose. Without it the clip stays in place and the agent moves him.
    static void PrepareClip(string path, string name, bool isLoop, bool keepsWay = true)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null || (importer.clipAnimations.Length > 0 && importer.clipAnimations[0].name == name)) return;
        BondAnimations.PrepareModel(path, name);
        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.loopTime = isLoop;
            clip.lockRootPositionXZ = keepsWay;
            clip.keepOriginalPositionXZ = keepsWay;
            clip.lockRootHeightY = true;
            clip.keepOriginalPositionY = true;
            clip.lockRootRotation = true;
            clip.keepOriginalOrientation = true;
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }
}
