using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Editor-only: puts the old man with bones into the hostages and connects the carrying clips from the Carry folder: Bond and the
/// two soldiers of the truck carry (Carrying, Walking), the old man lies in their arms (Being Carried). The typewriter on the
/// interrogation table becomes a thing that Bond has to carry out. It can run again; clips chosen by hand stay.
/// Menu: POW > Setup Carry, then save the scene.
/// </summary>
public static class SetupCarry
{
    static string modelPath = "Assets/ImportedAssets/Characters/Old Man/SM_Character_OldMan_Mixamo_01a.fbx";
    static string materialFolder = "Assets/ImportedAssets/Characters/OldMan_01/M_Character_OldMan";
    static string clipStart = "Assets/ImportedAssets/Animations/Carry/SM_Character_OldMan_Mixamo_01a@";
    static float manHeight = 1.65f;
    static float bodyHalf = 0.1f; // half of his body, from the arms under him to the middle of his hips
    static float chestFront = 0.22f; // the middle of a body that lies against the chest
    static float fastestSteps = 1.7f; // the walking clip of Bond never plays faster than this
    static string soundFolder = "Assets/ImportedAssets/Sounds/Takedown";
    static string manName = "SK_Character_OldMan_01a";
    static string manControllerPath = "Assets/ImportedAssets/Characters/Old Man/AC_OldMan_01a.controller";
    static string idlePath = "Assets/ImportedAssets/Characters/MrBond_01/Animations/A_MrBond@Idle.fbx";
    static string soldierPath = "Assets/Prefabs/Characters/PF_Character_Enemy_01a.prefab";
    static string soldierControllerPath = "Assets/ImportedAssets/Characters/WehrmachtSoldier_01/Animations/AC_Enemy_01a.controller";
    public static List<string> report = new List<string>();

    public static AnimationClip Clip(string file)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(clipStart + file + ".fbx"))
        {
            if (asset is AnimationClip && !asset.name.StartsWith("__preview")) return (AnimationClip)asset;
        }
        report.Add("BAD no clip in " + clipStart + file + ".fbx");
        return null;
    }

    public static Avatar ManAvatar()
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(modelPath)) if (asset is Avatar) return (Avatar)asset;
        return null;
    }

    static float Height()
    {
        GameObject copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
        float low = Mathf.Infinity, high = -Mathf.Infinity;
        foreach (SkinnedMeshRenderer skin in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            foreach (Vector3 corner in mesh.vertices)
            {
                float y = skin.transform.TransformPoint(corner).y;
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
            }
            Object.DestroyImmediate(mesh);
        }
        Object.DestroyImmediate(copy);
        return high - low;
    }

    /// <summary>The model as Humanoid and 1.65 m tall by its import scale; the clips on the same bones.</summary>
    public static void Import()
    {
        ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        if (importer.animationType != ModelImporterAnimationType.Human || Mathf.Abs(Height() - manHeight) > 0.02f)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.globalScale = 1f;
            importer.SaveAndReimport();
            importer.globalScale = manHeight / Height();
            importer.SaveAndReimport();
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
        }
        Avatar avatar = ManAvatar();
        report.Add((avatar != null && avatar.isValid && avatar.isHuman ? "" : "BAD ") + "old man " + Height().ToString("F2") + " m, Humanoid");

        foreach (string file in new[] { "Being Carried", "Carrying", "Carrying Turn", "Walking", "Walk To Stop" })
        {
            ModelImporter clip = AssetImporter.GetAtPath(clipStart + file + ".fbx") as ModelImporter;
            if (clip == null)
            {
                report.Add("BAD missing " + file);
                continue;
            }
            if (clip.sourceAvatar == avatar && clip.clipAnimations.Length > 0 && clip.clipAnimations[0].lockRootPositionXZ) continue;
            clip.materialImportMode = ModelImporterMaterialImportMode.None;
            clip.importCameras = false;
            clip.importLights = false;
            clip.importAnimation = true;
            clip.globalScale = importer.globalScale;
            clip.animationType = ModelImporterAnimationType.Human;
            clip.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            clip.sourceAvatar = avatar;
            clip.SaveAndReimport();
            ModelImporterClipAnimation[] clips = clip.defaultClipAnimations;
            foreach (ModelImporterClipAnimation part in clips)
            {
                // In place: the game moves the carrier, and the carrier moves the man.
                part.name = file.Replace(" ", "");
                part.loopTime = file != "Being Carried"; // lifted once, then he stays in the arms
                part.lockRootRotation = true;
                part.keepOriginalOrientation = true;
                part.lockRootHeightY = true;
                part.keepOriginalPositionY = true;
                part.lockRootPositionXZ = true;
                part.keepOriginalPositionXZ = true;
            }
            clip.clipAnimations = clips;
            clip.SaveAndReimport();
        }
    }

    // ---------- Everything ----------

    [MenuItem("POW/Setup Carry")]
    public static void Run()
    {
        report.Clear();
        MissionManager mission = Object.FindFirstObjectByType<MissionManager>(FindObjectsInactive.Include);
        PlayerAnimation bond = Object.FindFirstObjectByType<PlayerAnimation>(FindObjectsInactive.Include);
        BondTakedown takedown = Object.FindFirstObjectByType<BondTakedown>(FindObjectsInactive.Include);
        if (mission == null || mission.alarm == null || bond == null)
        {
            Debug.LogError("POW carry:\nBAD no MissionManager with Alarm or no PlayerAnimation in the open scene");
            return;
        }
        Import();
        TrimLift();
        AnimationClip lying = Clip("Being Carried"), carrying = Clip("Carrying"), walking = Clip("Walking");
        if (lying == null || carrying == null || walking == null)
        {
            Debug.LogError("POW carry:\n" + string.Join("\n", report));
            return;
        }

        // Where the clips have the arms of Bond and of a soldier, and the back and knees of the man at the end of his clip.
        GameObject soldier = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(soldierPath));
        Animator soldierAnimator = soldier.GetComponent<GuardAnimation>().animator;
        GameObject man = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
        GameObject copy = Object.Instantiate(bond.animator.gameObject);
        copy.transform.localScale = bond.animator.transform.lossyScale;
        Animator bondAnimator = copy.GetComponent<Animator>();
        Vector3 bondArms = Arms(bondAnimator, carrying), soldierArms = Arms(soldierAnimator, carrying);
        Animator manAnimator = man.GetComponent<Animator>();
        lying.SampleAnimation(man, lying.length);
        Vector3 back = At(manAnimator, HumanBodyBones.Chest), knees = (At(manAnimator, HumanBodyBones.LeftLowerLeg) + At(manAnimator, HumanBodyBones.RightLowerLeg)) * 0.5f;
        Vector3 hips = At(manAnimator, HumanBodyBones.Hips);
        report.Add("arms of Bond " + bondArms.ToString("F2") + ", of a soldier " + soldierArms.ToString("F2") + "; man: hips " + hips.ToString("F2") + ", chest " + back.ToString("F2") + ", knees " + knees.ToString("F2") + ", head " + At(manAnimator, HumanBodyBones.Head).ToString("F2"));
        // His hips lie on the arms: half a body above them, in the middle between the hands.
        Vector3 manOffset = bondArms + Vector3.up * bodyHalf - hips;
        manOffset.x = -(back.x + knees.x) * 0.5f;
        manOffset.z = Mathf.Max(bondArms.z, chestFront) - hips.z; // in front of the chest, not in it
        float bondSpeed = FootSpeed(bondAnimator, walking), soldierSpeed = FootSpeed(soldierAnimator, walking);
        report.Add("the walk with a load: Bond " + bondSpeed.ToString("F2") + " m/s, soldier " + soldierSpeed.ToString("F2") + " m/s");
        Object.DestroyImmediate(soldier);
        Object.DestroyImmediate(man);
        Object.DestroyImmediate(copy);

        SetupBond(bond, carrying, walking, bondSpeed);
        SetupSoldiers(carrying, walking, soldierSpeed);
        AnimatorController manController = ManController(lying);
        foreach (Hostage hostage in mission.alarm.hostages)
        {
            if (hostage.isThing) continue;
            SetupMan(hostage, manController);
            hostage.carryOffset = manOffset + Vector3.up * hostage.middleHeight; // measured from his middle, the model stands on his feet
            EditorUtility.SetDirty(hostage);
        }
        foreach (TruckCarrier carrier in mission.truck.carriers)
        {
            carrier.hostageLift = soldierArms - bondArms;
            Transform old = null;
            foreach (Transform child in carrier.GetComponentsInChildren<Transform>(true)) if (child.name == "HostagePoint") old = child;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            carrier.documentPoint.position = carrier.transform.TransformPoint(soldierArms + Vector3.up * 0.08f);
            carrier.documentPoint.rotation = carrier.transform.rotation;
            PrefabUtility.RecordPrefabInstancePropertyModifications(carrier.documentPoint);
            EditorUtility.SetDirty(carrier);
        }
        foreach (Transform child in bond.GetComponentsInChildren<Transform>(true))
        {
            if (child.name != "CarryPoint") continue;
            Object.DestroyImmediate(child.gameObject);
            break;
        }
        SetupTypewriter(mission, bondArms);
        MoveRoute("Route_CastleWest_01a", "Point_02a", new Vector3(-31f, -1f, -985.5f));
        MoveRoute("Route_CastleEast_01a", "Point_02a", new Vector3(-28.5f, -1f, -985.5f));
        EditorUtility.SetDirty(mission.alarm);
        if (takedown != null)
        {
            FillSounds(takedown.tackleSounds, "Tackle", 1f);
            FillSounds(takedown.fallSounds, "BodyFall", 1f);
            FillSounds(takedown.punchSounds, "Punch", 0.8f);
            EditorUtility.SetDirty(takedown);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(mission.gameObject.scene);
        AutoSpotLists.FillSpyGroups(Object.FindFirstObjectByType<SpyVision>(FindObjectsInactive.Include));
        Debug.Log("POW carry:\n" + string.Join("\n", report));
    }

    // The clip begins on the ground. Here he is lifted at once, so it begins where he has reached the arms.
    static void TrimLift()
    {
        AnimationClip clip = Clip("Being Carried");
        ModelImporter importer = AssetImporter.GetAtPath(clipStart + "Being Carried.fbx") as ModelImporter;
        if (clip == null || importer.clipAnimations[0].firstFrame > importer.defaultClipAnimations[0].firstFrame + 1f) return;
        GameObject man = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
        Animator animator = man.GetComponent<Animator>();
        clip.SampleAnimation(man, clip.length);
        float end = At(animator, HumanBodyBones.Hips).y;
        float start = 0f;
        string heights = "";
        for (float t = 0f; t < clip.length; t += 1f / clip.frameRate)
        {
            clip.SampleAnimation(man, t);
            float height = At(animator, HumanBodyBones.Hips).y;
            if (height < end * 0.93f) start = t;
            if (Mathf.RoundToInt(t * clip.frameRate) % 10 == 0) heights += " " + height.ToString("F2");
        }
        Object.DestroyImmediate(man);
        ModelImporterClipAnimation[] parts = importer.clipAnimations;
        parts[0].firstFrame += start * clip.frameRate;
        importer.clipAnimations = parts;
        importer.SaveAndReimport();
        report.Add("Being Carried begins at " + start.ToString("F2") + " s of " + clip.length.ToString("F2") + " s; his hips every 10 frames:" + heights + ", at the end " + end.ToString("F2"));
    }

    // All numbered recordings of this sound. A list that is already filled stays.
    static void FillSounds(SoundSet set, string sound, float volume)
    {
        if (set.clips.Count > 0) return;
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip S_Character_" + sound, new[] { soundFolder })) set.clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid)));
        set.clips.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        set.volume = volume;
        report.Add((set.clips.Count == 0 ? "BAD " : "") + sound + " sounds: " + set.clips.Count);
    }

    static Vector3 At(Animator animator, HumanBodyBones bone)
    {
        return animator.transform.InverseTransformPoint(animator.GetBoneTransform(bone).position);
    }

    // The middle between the two lower arms: what he carries lies there.
    static Vector3 Arms(Animator animator, AnimationClip clip)
    {
        clip.SampleAnimation(animator.gameObject, 0f);
        return (At(animator, HumanBodyBones.LeftLowerArm) + At(animator, HumanBodyBones.RightLowerArm) + At(animator, HumanBodyBones.LeftHand) * 2f + At(animator, HumanBodyBones.RightHand) * 2f) / 6f;
    }

    // An "In Place" clip has no speed of its own: it is how fast the foot on the ground slides back.
    static float FootSpeed(Animator animator, AnimationClip clip)
    {
        float way = 0f, time = 0f;
        float step = 1f / 30f;
        for (float t = 0f; t + step < clip.length; t += step)
        {
            clip.SampleAnimation(animator.gameObject, t);
            Vector3 left = At(animator, HumanBodyBones.LeftFoot), right = At(animator, HumanBodyBones.RightFoot);
            clip.SampleAnimation(animator.gameObject, t + step);
            float back = left.y < right.y ? left.z - At(animator, HumanBodyBones.LeftFoot).z : right.z - At(animator, HumanBodyBones.RightFoot).z;
            way += back;
            time += step;
        }
        return way / time;
    }

    static AnimatorState AddState(AnimatorController controller, string name, int number, Motion clip, bool followsSpeed)
    {
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState state = null;
        foreach (ChildAnimatorState child in machine.states) if (child.state.name == name) state = child.state;
        if (state == null)
        {
            state = machine.AddState(name, new Vector3(350f, number * 60f, 0f));
            AnimatorStateTransition transition = machine.AddAnyStateTransition(state);
            transition.AddCondition(AnimatorConditionMode.Equals, number, "Pose");
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = 0.25f;
            transition.canTransitionToSelf = false;
        }
        if (followsSpeed)
        {
            state.speedParameter = "MoveSpeed";
            state.speedParameterActive = true;
        }
        if (state.motion == null) state.motion = clip; // a clip chosen by hand stays
        EditorUtility.SetDirty(state);
        EditorUtility.SetDirty(controller);
        return state;
    }

    static void SetupBond(PlayerAnimation bond, AnimationClip carrying, AnimationClip walking, float speed)
    {
        AnimatorController controller = BondAnimations.GetController();
        foreach (bool armed in new[] { false, true })
        {
            foreach (PlayerPose pose in new[] { PlayerPose.Carry, PlayerPose.CarryWalk })
            {
                AnimatorState state = BondAnimations.FindState(controller, pose, armed);
                if (state.motion == null) state.motion = pose == PlayerPose.Carry ? carrying : walking;
                EditorUtility.SetDirty(state);
                List<PoseRow> rows = armed ? bond.gunPoses : bond.poses;
                PoseRow row = rows.Find(candidate => candidate.pose == pose);
                if (row == null)
                {
                    row = new PoseRow();
                    row.pose = pose;
                    rows.Add(row);
                }
                row.useClip = true;
                if (pose == PlayerPose.CarryWalk && row.clipSpeed == 0f) row.clipSpeed = Mathf.Max(speed, bond.player.carrySpeed / fastestSteps); // he walks faster than the clip: rather a little sliding than running legs
            }
        }
        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(bond);
    }

    static void SetupSoldiers(AnimationClip carrying, AnimationClip walking, float speed)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(soldierControllerPath);
        AddState(controller, "Carry", (int)GuardPose.Carry, carrying, false);
        AddState(controller, "CarryWalk", (int)GuardPose.CarryWalk, walking, true);
        GameObject prefab = PrefabUtility.LoadPrefabContents(soldierPath);
        GuardAnimation animation = prefab.GetComponent<GuardAnimation>();
        animation.carryClipSpeed = speed;
        foreach (Transform child in prefab.GetComponentsInChildren<Transform>(true)) if (child.name == "SM_Prop_M1Garand_01a") animation.rifle = child.gameObject;
        report.Add(animation.rifle != null ? "the rifle is hidden while he carries" : "BAD no rifle in the prefab");
        PrefabUtility.SaveAsPrefabAsset(prefab, soldierPath);
        PrefabUtility.UnloadPrefabContents(prefab);
    }

    static AnimatorController ManController(AnimationClip lying)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(manControllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(manControllerPath);
            controller.AddParameter("Pose", AnimatorControllerParameterType.Int);
        }
        AnimatorState stand = AddState(controller, "Stand", 0, BondAnimations.LoadClip(idlePath), false);
        AddState(controller, "BeingCarried", 1, lying, false);
        controller.layers[0].stateMachine.defaultState = stand;
        report.Add((stand.motion == null ? "BAD " : "") + "old man stands with " + (stand.motion != null ? stand.motion.name : "no clip"));
        return controller;
    }

    static void SetupMan(Hostage hostage, AnimatorController controller)
    {
        Renderer old = null;
        foreach (Renderer renderer in hostage.GetComponentsInChildren<Renderer>(true)) if (renderer.name == "SM_Character_OldMan_01a") old = renderer;
        Transform man = hostage.transform.Find(manName);
        if (man == null)
        {
            man = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath), hostage.transform)).transform;
            man.name = manName;
        }
        man.localPosition = Vector3.down * hostage.middleHeight;
        man.localRotation = Quaternion.identity;
        foreach (SkinnedMeshRenderer skin in man.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Material[] materials = skin.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material ours = AssetDatabase.LoadAssetAtPath<Material>(materialFolder + skin.name.Replace("OldMan", "") + "_01a.mat");
                if (ours != null) materials[i] = ours;
                else report.Add("BAD no material for " + skin.name);
            }
            skin.sharedMaterials = materials;
            Bounds bounds = skin.localBounds;
            bounds.Expand(1.4f); // lying in the arms he reaches further than standing
            skin.localBounds = bounds;
            if (old != null)
            {
                skin.shadowCastingMode = old.shadowCastingMode;
                skin.receiveShadows = old.receiveShadows;
                skin.renderingLayerMask = old.renderingLayerMask;
                skin.gameObject.layer = old.gameObject.layer;
            }
        }
        Animator animator = man.GetComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        hostage.animator = animator;
        bool hadOld = old != null;
        if (hadOld) Object.DestroyImmediate(old.gameObject);
        report.Add(hostage.name + ": " + man.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length + " parts, " + (hadOld ? "the model without bones is gone" : "was there"));
    }

    // Bond carries it like a hostage. Its own object stays as it is, under a new parent with the collider and the script.
    static void SetupTypewriter(MissionManager mission, Vector3 bondArms)
    {
        AlarmSystem alarm = mission.alarm;
        Hostage thing = alarm.hostages.Find(hostage => hostage.isThing);
        if (thing == null)
        {
            GameObject model = null;
            foreach (Transform child in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (child.name.Contains("Typewriter") && child.GetComponentInChildren<Renderer>(true) != null && (model == null || model.transform.IsChildOf(child))) model = child.gameObject;
            }
            if (model == null)
            {
                report.Add("BAD no typewriter in the scene");
                return;
            }
            Bounds bounds = new Bounds();
            bool isFirst = true;
            Quaternion turn = Quaternion.Euler(0f, model.transform.eulerAngles.y, 0f);
            foreach (MeshFilter part in model.GetComponentsInChildren<MeshFilter>(true))
            {
                foreach (Vector3 corner in part.sharedMesh.vertices)
                {
                    Vector3 place = Quaternion.Inverse(turn) * part.transform.TransformPoint(corner);
                    if (isFirst) bounds = new Bounds(place, Vector3.zero);
                    else bounds.Encapsulate(place);
                    isFirst = false;
                }
            }
            foreach (Collider old in model.GetComponentsInChildren<Collider>(true)) old.enabled = false;
            foreach (Transform child in model.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0); // it moves now
            GameObject made = new GameObject("IntelTypewriter_01a");
            made.transform.SetParent(alarm.documents[0].transform.parent, false);
            made.transform.SetPositionAndRotation(turn * bounds.center, turn);
            BoxCollider box = made.AddComponent<BoxCollider>();
            box.size = bounds.size;
            model.transform.SetParent(made.transform, true);
            thing = made.AddComponent<Hostage>();
            thing.isThing = true;
            thing.body = box;
            thing.visual = model;
            thing.middleHeight = bounds.extents.y;
            alarm.hostages.Add(thing);
        }
        Vector3 size = ((BoxCollider)thing.body).size;
        thing.carryOffset = new Vector3(0f, bondArms.y + size.y * 0.5f + 0.03f, Mathf.Max(bondArms.z, 0.14f + size.z * 0.5f));
        EditorUtility.SetDirty(thing);
        report.Add("typewriter at " + thing.transform.position + ", " + size.ToString("F2") + " m, carried at " + thing.carryOffset.ToString("F2"));
    }

    // The two patrols in front of the castle met on the place of the soldier who guards the truck, and all three stood in each other.
    static void MoveRoute(string route, string point, Vector3 place)
    {
        PatrolRoute found = null;
        foreach (PatrolRoute other in Object.FindObjectsByType<PatrolRoute>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (other.name == route) found = other;
        Transform target = found != null ? found.transform.Find(point) : null;
        NavMeshHit hit;
        if (target == null || !NavMesh.SamplePosition(place, out hit, 2.5f, NavMesh.AllAreas))
        {
            report.Add("BAD " + route + " " + point + ": no point or no NavMesh at " + place);
            return;
        }
        Vector3 before = target.position;
        target.position = hit.position;
        EditorUtility.SetDirty(target);
        NavMeshPath path = new NavMeshPath();
        NavMesh.CalculatePath(found.points[0].position, hit.position, NavMesh.AllAreas, path);
        report.Add((path.status == NavMeshPathStatus.PathComplete ? "" : "BAD ") + route + " " + point + " " + before.ToString("F1") + " -> " + hit.position.ToString("F1") + ", way " + path.status);
    }
}
