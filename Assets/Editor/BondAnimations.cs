using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only window (never runs in the game). Menu: POW > Bond Animations.
/// 1. Takes the needed Mixamo clips out of a folder (FBX files, also inside ZIPs) and imports them as Humanoid.
/// 2. Shows two clip fields for every pose, without and with the grappling gun; the choice is stored in the Animator Controller.
/// 3. Connects the controller and PlayerAnimation to Mr. Bond in the open scene. The scene is not saved.
/// </summary>
public class BondAnimations : EditorWindow
{
    static string animationFolder = "Assets/ImportedAssets/Characters/MrBond_01/Animations";
    static string controllerPath = animationFolder + "/AC_MrBond_01a.controller";
    // Its import settings hold the real T-pose of the Mixamo skeleton; every other clip copies it (see CopyTPose).
    static string tPosePath = animationFolder + "/A_MrBond@PistolIdle.fbx";
    static string deathClipPath = "Assets/ImportedAssets/Animations/Rifle Pack/death from the front.fbx";
    static int gunPoseNumber = 100; // the armed state of a pose has this much more in the "Pose" parameter
    static string sourceFolderKey = "POW.BondAnimations.SourceFolder";

    // Which clip names fit a pose, best first. Only a suggestion: every pose has its own two fields in the window.
    // armed = he has the grappling gun: pistol clips. There is no pistol clip for hanging on the rope, so there it is a plain one.
    static string[] Suggestions(PlayerPose pose, bool armed)
    {
        if (armed)
        {
            switch (pose)
            {
                // Aiming (right mouse button): the gun hand stays up. Otherwise the arms swing.
                case PlayerPose.AimStand: return new[] { "pistolidle" };
                case PlayerPose.AimWalk: return new[] { "pistolwalk" };
                case PlayerPose.AimRun: return new[] { "pistolrun" };
                case PlayerPose.Jump: return new[] { "pistoljump" };
                case PlayerPose.Vault: return new[] { "vaultoverbox", "pistoljump" };
                case PlayerPose.Climb: return new[] { "pistoljump" };
                case PlayerPose.Fall: return new[] { "pistoljump" };
                case PlayerPose.Crouch: return new[] { "crouchidle01", "pistolkneelingidle" };
                case PlayerPose.Hide: return new[] { "crouchidle01", "pistolkneelingidle" };
                case PlayerPose.Kneel: return new[] { "pistolkneelingidle" };
                case PlayerPose.CrouchWalk: return new[] { "crouchwalkforward", "pistolcrouchwalk", "crouchedwalking", "walkcrouchingforward", "pistolwalk" };
            }
        }

        switch (pose)
        {
            case PlayerPose.Walk: return new[] { "swaggerwalk" };
            case PlayerPose.AimWalk: return new[] { "swaggerwalk" };
            case PlayerPose.Run: return new[] { "sprint", "running" };
            case PlayerPose.AimRun: return new[] { "sprint", "running" };
            case PlayerPose.Dash: return new[] { "sprint", "running" };
            case PlayerPose.Jump: return new[] { "jumping", "sprint" };
            case PlayerPose.Fall: return new[] { "jumping", "sprint" };
            case PlayerPose.Vault: return new[] { "vaultoverbox", "jumping", "sprint" };
            case PlayerPose.Climb: return new[] { "jumping", "sprint" };
            case PlayerPose.Crouch: return new[] { "crouchidle01", "idle" };
            case PlayerPose.Hide: return new[] { "crouchidle01", "idle" };
            case PlayerPose.CrouchDown: return new[] { "standingtocrouch" };
            case PlayerPose.StandUp: return new[] { "crouchtostanding" };
            case PlayerPose.CrouchWalk: return new[] { "crouchwalkforward", "crouchedwalking", "walkcrouchingforward", "swaggerwalk" };
            case PlayerPose.Slide: return new[] { "flying" };
            case PlayerPose.Dive: return new[] { "flying" };
            case PlayerPose.FreeFall: return new[] { "falling" };
            case PlayerPose.GrapplePull: return new[] { "swinging" };
            case PlayerPose.AirHold: return new[] { "swinging" };
            case PlayerPose.Hang: return new[] { "hangingidle" };
            case PlayerPose.Parachute: return new[] { "floating", "hangingidle" };
            case PlayerPose.Blast: return new[] { "zombiedeath" };
            case PlayerPose.Takedown: return new[] { "doublelegtakedownattacker" };
            case PlayerPose.Carry: case PlayerPose.CarryWalk: case PlayerPose.Die: return new string[0]; // clips of other folders: POW > Setup Carry, Setup Bond Death
        }
        return new[] { "idle", "breathingidle", "standingidle" };
    }

    // These play faster or slower with the real speed of the character.
    static bool FollowsSpeed(PlayerPose pose)
    {
        return pose == PlayerPose.Walk || pose == PlayerPose.Run || pose == PlayerPose.CrouchWalk || pose == PlayerPose.AimWalk || pose == PlayerPose.AimRun;
    }

    // The clip travels while it falls. All of it is thrown away, so he falls in place and only the game moves him.
    static bool FallsInPlace(PlayerPose pose)
    {
        return pose == PlayerPose.Slide || pose == PlayerPose.FreeFall || pose == PlayerPose.Dive;
    }

    // One movement (a jump, a swing on the rope): played once, and the clip's own height is thrown away.
    static bool PlaysOnce(PlayerPose pose)
    {
        return pose == PlayerPose.Jump || pose == PlayerPose.Vault || pose == PlayerPose.Climb || pose == PlayerPose.GrapplePull || pose == PlayerPose.AirHold || pose == PlayerPose.Takedown || ChangesHeight(pose);
    }

    // How far the clip is comes from PlayerAnimation, not from the time.
    static bool FollowsCrouch(PlayerPose pose)
    {
        return pose == PlayerPose.CrouchDown || pose == PlayerPose.StandUp;
    }

    // Going down and standing up again: played once, but the height of the clip stays.
    static bool ChangesHeight(PlayerPose pose)
    {
        return FollowsCrouch(pose) || pose == PlayerPose.Blast;
    }

    string sourceFolder = "";
    List<string> foundFiles = new List<string>();
    List<bool> takeFile = new List<bool>();
    Vector2 scroll;
    PlayerController player;
    PlayerInteraction interaction;
    SkydiveIntro skydive;
    Animator bondAnimator;

    [MenuItem("POW/Bond Animations")]
    static void Open()
    {
        GetWindow<BondAnimations>("Bond Animations");
    }

    void OnEnable()
    {
        sourceFolder = EditorPrefs.GetString(sourceFolderKey, "D:/Downloads/Level Design Final");
    }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.LabelField("1. Klipleri al", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        sourceFolder = EditorGUILayout.TextField("Klasör", sourceFolder);
        if (GUILayout.Button("Seç", GUILayout.Width(50f)))
        {
            string picked = EditorUtility.OpenFolderPanel("Mixamo klasörü", sourceFolder, "");
            if (picked != "") sourceFolder = picked;
        }
        EditorGUILayout.EndHorizontal();
        if (GUILayout.Button("Klasördeki FBX ve ZIP'lere bak"))
        {
            EditorPrefs.SetString(sourceFolderKey, sourceFolder);
            foundFiles = FindFiles(sourceFolder);
            takeFile.Clear();
            foreach (string file in foundFiles) takeFile.Add(IsSuggested(file));
        }
        for (int i = 0; i < foundFiles.Count; i++)
        {
            takeFile[i] = EditorGUILayout.ToggleLeft(foundFiles[i].Replace('\\', '/'), takeFile[i]);
        }
        if (foundFiles.Count > 0 && GUILayout.Button("İşaretlileri projeye al"))
        {
            List<string> chosen = new List<string>();
            for (int i = 0; i < foundFiles.Count; i++) if (takeFile[i]) chosen.Add(foundFiles[i]);
            ImportFiles(chosen);
            FillEmptyPoses();
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("2. Hangi pozda hangi klip (boş = eski kod pozu)", EditorStyles.boldLabel);
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null)
        {
            EditorGUILayout.HelpBox("Klipler alınınca burada her poz için bir klip alanı çıkar.", MessageType.Info);
        }
        else
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(" ");
            EditorGUILayout.LabelField("Silahsız", GUILayout.MinWidth(80f));
            EditorGUILayout.LabelField("Silahlı", GUILayout.MinWidth(80f));
            EditorGUILayout.EndHorizontal();
            foreach (PlayerPose pose in System.Enum.GetValues(typeof(PlayerPose)))
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PrefixLabel(pose.ToString());
                DrawClipField(FindState(controller, pose, false));
                DrawClipField(FindState(controller, pose, true));
                EditorGUILayout.EndHorizontal();
            }
            if (GUILayout.Button("Boş pozlara klip öner")) FillEmptyPoses();
            if (GUILayout.Button("Döngü ve kök hareketi ayarlarını kliplere uygula")) ApplyClipSettings();
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("3. Açık sahnede Bond'a bağla (sahneyi kaydetmez)", EditorStyles.boldLabel);
        player = (PlayerController)EditorGUILayout.ObjectField("Player Controller", player, typeof(PlayerController), true);
        interaction = (PlayerInteraction)EditorGUILayout.ObjectField("Player Interaction", interaction, typeof(PlayerInteraction), true);
        skydive = (SkydiveIntro)EditorGUILayout.ObjectField("Skydive Intro", skydive, typeof(SkydiveIntro), true);
        bondAnimator = (Animator)EditorGUILayout.ObjectField("Mr. Bond Animator", bondAnimator, typeof(Animator), true);
        bool ready = controller != null && player != null && interaction != null && bondAnimator != null;
        EditorGUI.BeginDisabledGroup(!ready);
        if (GUILayout.Button("Bağla")) Connect(player, interaction, skydive, bondAnimator);
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.EndScrollView();
    }

    static void DrawClipField(AnimatorState state)
    {
        if (state == null) return;
        AnimationClip clip = (AnimationClip)EditorGUILayout.ObjectField(state.motion as AnimationClip, typeof(AnimationClip), false, GUILayout.MinWidth(80f));
        if (clip == state.motion) return;
        Undo.RecordObject(state, "Bond clip");
        state.motion = clip;
        EditorUtility.SetDirty(state);
    }

    // ---------- 1. Files ----------

    /// <summary>All FBX files in the folder and its subfolders. A file inside a ZIP is written as "zip path|name in the zip".</summary>
    public static List<string> FindFiles(string folder)
    {
        List<string> files = new List<string>();
        if (!Directory.Exists(folder))
        {
            Debug.LogWarning("Bond Animations: klasör yok: " + folder);
            return files;
        }
        foreach (string file in Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories))
        {
            string extension = Path.GetExtension(file).ToLowerInvariant();
            if (extension == ".fbx") files.Add(file);
            if (extension != ".zip") continue;
            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(file))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        if (entry.Name.ToLowerInvariant().EndsWith(".fbx")) files.Add(file + "|" + entry.FullName);
                    }
                }
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("Bond Animations: ZIP açılamadı: " + file + " (" + error.Message + ")");
            }
        }
        return files;
    }

    // "X Bot@Crouched Walking.fbx" -> "Crouched Walking". A number like "idle (2)" stays: in a pack it is another clip.
    static string ClipName(string file)
    {
        string name = Path.GetFileNameWithoutExtension(file.Substring(file.LastIndexOf('|') + 1));
        name = name.Substring(name.LastIndexOf('@') + 1);
        return name.Trim();
    }

    // Lower case letters and digits only, for comparing names.
    static string Plain(string name)
    {
        string plain = "";
        foreach (char letter in name.ToLowerInvariant()) if (char.IsLetterOrDigit(letter)) plain += letter;
        return plain;
    }

    // "left strafe walking" -> "LeftStrafeWalking"
    static string Pascal(string name)
    {
        string result = "";
        bool upper = true;
        foreach (char letter in name)
        {
            if (!char.IsLetterOrDigit(letter)) { upper = true; continue; }
            result += upper ? char.ToUpperInvariant(letter) : letter;
            upper = false;
        }
        return result;
    }

    public static bool IsSuggested(string file)
    {
        string plain = Plain(ClipName(file));
        foreach (PlayerPose pose in System.Enum.GetValues(typeof(PlayerPose)))
        {
            if (System.Array.IndexOf(Suggestions(pose, false), plain) >= 0 || System.Array.IndexOf(Suggestions(pose, true), plain) >= 0) return true;
        }
        return false;
    }

    /// <summary>Copies the files into the project as A_MrBond@Name.fbx and imports them as Humanoid clips. Files already there are kept.</summary>
    public static void ImportFiles(List<string> files)
    {
        Directory.CreateDirectory(animationFolder);
        foreach (string file in files)
        {
            string name = Pascal(ClipName(file));
            string path = animationFolder + "/A_MrBond@" + name + ".fbx";
            if (name == "" || File.Exists(path))
            {
                Debug.LogWarning("Bond Animations: atlandı, bu adda bir klip zaten var: " + path);
                continue;
            }

            int split = file.LastIndexOf('|');
            if (split < 0)
            {
                File.Copy(file, path);
            }
            else
            {
                using (ZipArchive zip = ZipFile.OpenRead(file.Substring(0, split)))
                {
                    zip.GetEntry(file.Substring(split + 1)).ExtractToFile(path);
                }
            }
            AssetDatabase.ImportAsset(path);
            PrepareModel(path, name);
        }
    }

    public static void PrepareModel(string path, string name)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importBlendShapes = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.preserveHierarchy = true; // a file without skin has one root bone (Hips), Unity would remove it
        importer.importAnimation = true;
        // Every file gets its own Humanoid avatar: Mixamo calls the bones "mixamorig:Hips", Mr. Bond calls them "Hips".
        // Unity carries the movement from one Humanoid to the other, the names do not have to match.
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.SaveAndReimport();

        CopyTPose(importer, AssetImporter.GetAtPath(tPosePath) as ModelImporter);

        Avatar avatar = null;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path)) if (asset is Avatar) avatar = (Avatar)asset;
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
        {
            Debug.LogWarning("Bond Animations: iskelet Humanoid'e oturmadı: " + path);
        }

        ModelImporterClipAnimation[] takes = importer.defaultClipAnimations;
        if (takes.Length == 0)
        {
            Debug.LogWarning("Bond Animations: bu dosyada animasyon yok: " + path);
            return;
        }
        // Mixamo files sometimes also have an empty "Take 001"; the longest one is the real clip.
        ModelImporterClipAnimation longest = takes[0];
        foreach (ModelImporterClipAnimation take in takes)
        {
            if (take.lastFrame - take.firstFrame > longest.lastFrame - longest.firstFrame) longest = take;
        }
        longest.name = name;
        importer.clipAnimations = new[] { longest };
        importer.SaveAndReimport();
    }

    /// <summary>
    /// A Mixamo file without skin has no T-pose: Unity takes the first frame of the clip for it, and then the hands come out
    /// twisted by up to 90 degrees. So the T-pose of the skeleton is copied from a file that has the right one.
    /// </summary>
    public static void CopyTPose(ModelImporter importer, ModelImporter source)
    {
        if (source == null)
        {
            Debug.LogWarning("Bond Animations: T-duruşu alınacak dosya yok, eller dönük olabilir: " + importer.assetPath);
            return;
        }
        if (source.assetPath == importer.assetPath) return;

        HumanDescription description = source.humanDescription;
        List<SkeletonBone> skeleton = new List<SkeletonBone>();
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(importer.assetPath);
        foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
        {
            SkeletonBone bone = new SkeletonBone();
            bone.name = part.name;
            bone.position = part.localPosition;
            bone.rotation = part.localRotation;
            bone.scale = part.localScale;
            int index = System.Array.FindIndex(description.skeleton, candidate => candidate.name == part.name);
            if (index >= 0 && part != model.transform)
            {
                // Only the pose: a copied bone would also carry the name of its parent in the other file.
                bone.position = description.skeleton[index].position;
                bone.rotation = description.skeleton[index].rotation;
                bone.scale = description.skeleton[index].scale;
            }
            skeleton.Add(bone);
        }
        description.skeleton = skeleton.ToArray();
        importer.humanDescription = description;
        importer.SaveAndReimport();
    }

    public static AnimationClip LoadClip(string path)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            AnimationClip clip = asset as AnimationClip;
            if (clip != null && !clip.name.StartsWith("__preview__")) return clip;
        }
        return null;
    }

    // ---------- 2. Animator Controller ----------

    // "Walk" without the gun, "GunWalk" with it.
    static string StateName(PlayerPose pose, bool armed)
    {
        return (armed ? "Gun" : "") + pose;
    }

    public static AnimatorState FindState(AnimatorController controller, PlayerPose pose, bool armed)
    {
        foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
        {
            if (child.state.name == StateName(pose, armed)) return child.state;
        }
        return null;
    }

    public static AnimatorController GetController()
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null)
        {
            Directory.CreateDirectory(animationFolder);
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("Pose", AnimatorControllerParameterType.Int);
            AnimatorControllerParameter speed = new AnimatorControllerParameter();
            speed.name = "MoveSpeed";
            speed.type = AnimatorControllerParameterType.Float;
            speed.defaultFloat = 1f;
            controller.AddParameter(speed);
        }

        // How far the vault clip is (0-1) comes from PlayerInteraction, so the clip and the way over the box fit together.
        if (!System.Array.Exists(controller.parameters, parameter => parameter.name == "VaultTime"))
        {
            controller.AddParameter("VaultTime", AnimatorControllerParameterType.Float);
        }

        // The same for going down and standing up, from PlayerAnimation.
        if (!System.Array.Exists(controller.parameters, parameter => parameter.name == "CrouchTime"))
        {
            controller.AddParameter("CrouchTime", AnimatorControllerParameterType.Float);
        }

        // One state per pose. "Any State" goes to the state whose number is in Pose.
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (bool armed in new[] { false, true })
        {
            foreach (PlayerPose pose in System.Enum.GetValues(typeof(PlayerPose)))
            {
                int number = (int)pose;
                Vector3 place = new Vector3(350f + number / 10 * 250f + (armed ? 600f : 0f), number % 10 * 60f, 0f);
                AnimatorState state = FindState(controller, pose, armed);
                bool isNew = state == null;
                if (isNew) state = machine.AddState(StateName(pose, armed), place);
                // Also for old states: without these the feet slide, and the vault and the crouch do not fit the movement.
                if (FollowsSpeed(pose))
                {
                    state.speedParameter = "MoveSpeed";
                    state.speedParameterActive = true;
                }
                if (pose == PlayerPose.Vault)
                {
                    state.timeParameter = "VaultTime";
                    state.timeParameterActive = true;
                }
                if (FollowsCrouch(pose))
                {
                    state.timeParameter = "CrouchTime";
                    state.timeParameterActive = true;
                }
                if (!isNew) continue;
                AnimatorStateTransition transition = machine.AddAnyStateTransition(state);
                transition.AddCondition(AnimatorConditionMode.Equals, number + (armed ? gunPoseNumber : 0), "Pose");
                transition.hasExitTime = false;
                transition.hasFixedDuration = true;
                transition.duration = pose == PlayerPose.Kneel ? 0.5f : FallsInPlace(pose) ? 0.35f : 0.15f; // M is on the radio: he kneels down calmly
                transition.canTransitionToSelf = false;
                // Falling with the gun is the second half of the jump clip: up and over, then down.
                if (armed && pose == PlayerPose.Fall) transition.offset = 0.4f;
            }
        }
        machine.defaultState = FindState(controller, PlayerPose.Stand, false);
        EditorUtility.SetDirty(controller);
        return controller;
    }

    /// <summary>Puts a fitting imported clip into every pose that has none. Clips chosen by hand stay.</summary>
    public static void FillEmptyPoses()
    {
        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        if (Directory.Exists(animationFolder))
        {
            foreach (string file in Directory.GetFiles(animationFolder, "*.fbx"))
            {
                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(file.Replace('\\', '/')))
                {
                    AnimationClip clip = asset as AnimationClip;
                    if (clip != null && !clip.name.StartsWith("__preview__")) clips[Plain(clip.name)] = clip;
                }
            }
        }
        if (clips.Count == 0)
        {
            Debug.LogWarning("Bond Animations: projede klip yok, önce klipleri al.");
            return;
        }

        AnimatorController controller = GetController();
        List<string> report = new List<string>();
        foreach (bool armed in new[] { false, true })
        {
            foreach (PlayerPose pose in System.Enum.GetValues(typeof(PlayerPose)))
            {
                AnimatorState state = FindState(controller, pose, armed);
                foreach (string name in Suggestions(pose, armed))
                {
                    if (state.motion == null && clips.ContainsKey(name)) state.motion = clips[name];
                }
                EditorUtility.SetDirty(state);
                report.Add(state.name + ": " + (state.motion != null ? state.motion.name : "klip yok, kod pozu"));
            }
        }
        ApplyClipSettings();
        AssetDatabase.SaveAssets();
        Debug.Log("Bond Animations:\n" + string.Join("\n", report));
    }

    /// <summary>
    /// Loop and root movement of every used clip. A clip used by more than one pose follows the first pose in the list.
    /// Movement along the ground that is not baked into the pose becomes root motion, and root motion is off on Mr. Bond:
    /// he stays in place and only the Character Controller moves him.
    /// </summary>
    public static void ApplyClipSettings()
    {
        AnimatorController controller = GetController();
        Dictionary<string, PlayerPose> firstPose = new Dictionary<string, PlayerPose>(); // file|clip -> pose
        List<string> paths = new List<string>();
        foreach (bool armed in new[] { false, true })
        {
            foreach (PlayerPose pose in System.Enum.GetValues(typeof(PlayerPose)))
            {
                Motion motion = FindState(controller, pose, armed).motion;
                string path = motion != null ? AssetDatabase.GetAssetPath(motion) : "";
                if (path == "") continue;
                if (!paths.Contains(path)) paths.Add(path);
                if (!firstPose.ContainsKey(path + "|" + motion.name)) firstPose.Add(path + "|" + motion.name, pose);
            }
        }

        foreach (string path in paths)
        {
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null || !path.StartsWith(animationFolder)) continue; // a clip of the soldiers or of the old man keeps its own settings
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                if (!firstPose.ContainsKey(path + "|" + clip.name)) continue;
                PlayerPose pose = firstPose[path + "|" + clip.name];
                clip.loopTime = !PlaysOnce(pose);
                clip.loopPose = !PlaysOnce(pose);

                clip.lockRootPositionXZ = !FollowsSpeed(pose) && !PlaysOnce(pose) && !FallsInPlace(pose);
                clip.keepOriginalPositionXZ = false;

                // The height of a jump comes from the Character Controller, so the clip's own height is not added to it.
                // The vault keeps it: only the difference to the height of the box is added.
                clip.lockRootHeightY = pose == PlayerPose.Vault || pose == PlayerPose.Takedown || ChangesHeight(pose) || (!PlaysOnce(pose) && !FallsInPlace(pose));
                clip.keepOriginalPositionY = true;
                clip.heightFromFeet = false;

                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }

    // ---------- 3. Scene ----------

    /// <summary>Adds PlayerAnimation to the player and fills its Inspector fields. Does not save the scene.</summary>
    public static PlayerAnimation Connect(PlayerController player, PlayerInteraction interaction, SkydiveIntro skydive, Animator animator)
    {
        AnimatorController controller = GetController();
        Undo.RecordObject(animator, "Bond animations");
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);

        PlayerAnimation animation = player.GetComponent<PlayerAnimation>();
        if (animation == null) animation = Undo.AddComponent<PlayerAnimation>(player.gameObject);
        Undo.RecordObject(animation, "Bond animations");
        animation.animator = animator;
        animation.model = animator.transform;
        animation.player = player;
        animation.interaction = interaction;
        animation.cameraRig = interaction.cameraRig;
        animation.skydive = skydive;

        animation.bones.Clear();
        for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
        {
            Transform bone = animator.GetBoneTransform((HumanBodyBones)i);
            if (bone != null) animation.bones.Add(bone);
        }

        FillRows(controller, animation.poses, false);
        FillRows(controller, animation.gunPoses, true);
        animation.gunPoseNumber = gunPoseNumber;

        EditorUtility.SetDirty(animation);
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Debug.Log("Bond Animations: bağlandı, " + animation.bones.Count + " kemik. Sahne kaydedilmedi.", animation);
        return animation;
    }

    /// <summary>Bond dies with the clip of the soldiers (Rifle Pack, death from the front). A clip chosen by hand stays. Then save the scene.</summary>
    [MenuItem("POW/Setup Bond Death")]
    public static void SetupDeath()
    {
        PlayerAnimation bond = Object.FindFirstObjectByType<PlayerAnimation>(FindObjectsInactive.Include);
        AnimationClip clip = LoadClip(deathClipPath);
        if (bond == null || clip == null)
        {
            Debug.LogError("POW bond death: BAD no PlayerAnimation in the scene or no clip " + deathClipPath);
            return;
        }
        AnimatorController controller = GetController();
        foreach (bool armed in new[] { false, true })
        {
            AnimatorState state = FindState(controller, PlayerPose.Die, armed);
            if (state.motion == null) state.motion = clip;
            EditorUtility.SetDirty(state);
            List<PoseRow> rows = armed ? bond.gunPoses : bond.poses;
            PoseRow row = rows.Find(candidate => candidate.pose == PlayerPose.Die);
            if (row == null)
            {
                row = new PoseRow();
                row.pose = PlayerPose.Die;
                rows.Add(row);
            }
            row.useClip = true;
        }
        if (bond.health == null) bond.health = bond.player.GetComponent<PlayerHealth>();
        EditorUtility.SetDirty(bond);
        EditorSceneManager.MarkSceneDirty(bond.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("POW bond death: " + clip.name + " " + clip.length.ToString("F2") + " s, health " + bond.health);
    }

    // A pose uses the clip when its state has one. The offsets typed by hand stay.
    static void FillRows(AnimatorController controller, List<PoseRow> rows, bool armed)
    {
        foreach (PlayerPose pose in System.Enum.GetValues(typeof(PlayerPose)))
        {
            PoseRow row = rows.Find(candidate => candidate.pose == pose);
            if (row == null)
            {
                row = new PoseRow();
                row.pose = pose;
                rows.Add(row);
            }
            AnimationClip clip = FindState(controller, pose, armed).motion as AnimationClip;
            row.useClip = clip != null;
            if (FollowsSpeed(pose) && clip != null && row.clipSpeed == 0f)
            {
                Vector3 speed = clip.averageSpeed;
                float metres = new Vector2(speed.x, speed.z).magnitude;
                if (metres > 0.1f) row.clipSpeed = metres; // an "In Place" clip has no speed of its own: type it by hand
            }
        }
    }
}
