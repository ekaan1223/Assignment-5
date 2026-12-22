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
/// 2. Shows one clip field for every pose; the choice is stored in the Animator Controller.
/// 3. Connects the controller and PlayerAnimation to Mr. Bond in the open scene. The scene is not saved.
/// </summary>
public class BondAnimations : EditorWindow
{
    static string animationFolder = "Assets/ImportedAssets/Characters/MrBond_01/Animations";
    static string controllerPath = animationFolder + "/AC_MrBond_01a.controller";
    static string sourceFolderKey = "POW.BondAnimations.SourceFolder";

    // Which Mixamo names fit a pose, best first. Only a suggestion: every pose has its own field in the window.
    static string[] Suggestions(PlayerPose pose)
    {
        switch (pose)
        {
            case PlayerPose.Stand: return new[] { "idle", "breathingidle", "standingidle" };
            case PlayerPose.Walk: return new[] { "jog", "jogging", "slowrun", "walking", "walk", "walkforward" };
            case PlayerPose.Run: return new[] { "sprint", "running", "run", "runforward", "fastrun", "standardrun" };
            case PlayerPose.Jump: return new[] { "jumpingup", "jumpup", "jump", "jumping" };
            case PlayerPose.Fall: return new[] { "fallingidle", "falling", "fallidle" };
            case PlayerPose.Crouch: return new[] { "crouchidle", "crouchingidle", "idlecrouching", "crouchcoveridle" };
            case PlayerPose.CrouchWalk: return new[] { "crouchedwalking", "crouchwalking", "crouchwalk", "walkcrouchingforward", "sneakwalk", "sneaking", "crouchedsneakingleft" };
            case PlayerPose.Dash: return new[] { "jog", "running", "run", "runforward", "fastrun", "standardrun" };
            case PlayerPose.Hide: return new[] { "crouchcoveridle", "crouchidle", "crouchingidle", "idlecrouching" };
            case PlayerPose.Vault: return new[] { "jumpingup", "fallingidle", "jump", "jumping" };
            case PlayerPose.GrapplePull: return new[] { "hangingidle", "fallingidle" };
            case PlayerPose.Hang: return new[] { "hangingidle", "hangidle" };
            case PlayerPose.Climb: return new[] { "jumpingup", "hangingidle", "jump" };
            case PlayerPose.Slide: return new[] { "fallingidle", "falling", "fallidle" };
            case PlayerPose.FreeFall: return new[] { "fallingidle", "falling", "fallidle" };
            case PlayerPose.AirPull: return new[] { "hangingidle", "fallingidle" };
            case PlayerPose.AirHold: return new[] { "hangingidle", "fallingidle" };
            case PlayerPose.Parachute: return new[] { "hangingidle", "fallingidle" };
            // "idle": no kneeling clip, so he stands and Kneel Pose bends him on top of it (see Connect).
            case PlayerPose.Kneel: return new[] { "kneelingidle", "kneeling", "kneelidle", "idle" };
        }
        return new string[0];
    }

    // These play faster or slower with the real speed of the character.
    static bool FollowsSpeed(PlayerPose pose)
    {
        return pose == PlayerPose.Walk || pose == PlayerPose.Run || pose == PlayerPose.CrouchWalk;
    }

    // One movement upwards: played once, and the clip's own height is thrown away.
    static bool GoesUp(PlayerPose pose)
    {
        return pose == PlayerPose.Jump || pose == PlayerPose.Vault || pose == PlayerPose.Climb;
    }

    string sourceFolder = "";
    List<string> foundFiles = new List<string>();
    List<bool> takeFile = new List<bool>();
    Vector2 scroll;
    PlayerController player;
    PlayerInteraction interaction;
    SkydiveIntro skydive;
    KneelPose kneelPose;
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
            foreach (PlayerPose pose in System.Enum.GetValues(typeof(PlayerPose)))
            {
                AnimatorState state = FindState(controller, pose);
                if (state == null) continue;
                AnimationClip clip = (AnimationClip)EditorGUILayout.ObjectField(pose.ToString(), state.motion as AnimationClip, typeof(AnimationClip), false);
                if (clip == state.motion) continue;
                Undo.RecordObject(state, "Bond clip");
                state.motion = clip;
                EditorUtility.SetDirty(state);
            }
            if (GUILayout.Button("Boş pozlara klip öner")) FillEmptyPoses();
            if (GUILayout.Button("Döngü ve kök hareketi ayarlarını kliplere uygula")) ApplyClipSettings();
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("3. Açık sahnede Bond'a bağla (sahneyi kaydetmez)", EditorStyles.boldLabel);
        player = (PlayerController)EditorGUILayout.ObjectField("Player Controller", player, typeof(PlayerController), true);
        interaction = (PlayerInteraction)EditorGUILayout.ObjectField("Player Interaction", interaction, typeof(PlayerInteraction), true);
        skydive = (SkydiveIntro)EditorGUILayout.ObjectField("Skydive Intro", skydive, typeof(SkydiveIntro), true);
        kneelPose = (KneelPose)EditorGUILayout.ObjectField("Kneel Pose", kneelPose, typeof(KneelPose), true);
        bondAnimator = (Animator)EditorGUILayout.ObjectField("Mr. Bond Animator", bondAnimator, typeof(Animator), true);
        bool ready = controller != null && player != null && interaction != null && bondAnimator != null;
        EditorGUI.BeginDisabledGroup(!ready);
        if (GUILayout.Button("Bağla")) Connect(player, interaction, skydive, kneelPose, bondAnimator);
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.EndScrollView();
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
            if (System.Array.IndexOf(Suggestions(pose), plain) >= 0) return true;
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

    public static AnimatorState FindState(AnimatorController controller, PlayerPose pose)
    {
        foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
        {
            if (child.state.name == pose.ToString()) return child.state;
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

        // One state per pose. "Any State" goes to the state whose number is in Pose.
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (PlayerPose pose in System.Enum.GetValues(typeof(PlayerPose)))
        {
            if (FindState(controller, pose) != null) continue;
            int number = (int)pose;
            AnimatorState state = machine.AddState(pose.ToString(), new Vector3(350f + number / 10 * 250f, number % 10 * 60f, 0f));
            if (FollowsSpeed(pose))
            {
                state.speedParameter = "MoveSpeed";
                state.speedParameterActive = true;
            }
            AnimatorStateTransition transition = machine.AddAnyStateTransition(state);
            transition.AddCondition(AnimatorConditionMode.Equals, number, "Pose");
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = 0.15f;
            transition.canTransitionToSelf = false;
        }
        machine.defaultState = FindState(controller, PlayerPose.Stand);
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
                AnimationClip clip = LoadClip(file.Replace('\\', '/'));
                if (clip != null) clips[Plain(clip.name)] = clip;
            }
        }
        if (clips.Count == 0)
        {
            Debug.LogWarning("Bond Animations: projede klip yok, önce klipleri al.");
            return;
        }

        AnimatorController controller = GetController();
        List<string> report = new List<string>();
        foreach (PlayerPose pose in System.Enum.GetValues(typeof(PlayerPose)))
        {
            AnimatorState state = FindState(controller, pose);
            foreach (string name in Suggestions(pose))
            {
                if (state.motion == null && clips.ContainsKey(name)) state.motion = clips[name];
            }
            EditorUtility.SetDirty(state);
            report.Add(pose + ": " + (state.motion != null ? state.motion.name : "klip yok, kod pozu"));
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
        List<string> done = new List<string>();
        foreach (PlayerPose pose in System.Enum.GetValues(typeof(PlayerPose)))
        {
            Motion motion = FindState(controller, pose).motion;
            string path = motion != null ? AssetDatabase.GetAssetPath(motion) : "";
            if (path == "" || done.Contains(path)) continue;
            done.Add(path);

            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) continue;
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.loopTime = !GoesUp(pose);
                clip.loopPose = !GoesUp(pose);

                clip.lockRootPositionXZ = !FollowsSpeed(pose) && !GoesUp(pose);
                clip.keepOriginalPositionXZ = false;

                // The height of a jump comes from the Character Controller, so the clip's own height is not added to it.
                clip.lockRootHeightY = !GoesUp(pose);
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
    public static PlayerAnimation Connect(PlayerController player, PlayerInteraction interaction, SkydiveIntro skydive, KneelPose kneelPose, Animator animator)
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
        animation.skydive = skydive;
        animation.kneelPose = kneelPose;

        animation.bones.Clear();
        for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
        {
            Transform bone = animator.GetBoneTransform((HumanBodyBones)i);
            if (bone != null) animation.bones.Add(bone);
        }

        // A pose uses the clip when its state has one. The offsets typed by hand stay.
        foreach (PlayerPose pose in System.Enum.GetValues(typeof(PlayerPose)))
        {
            PoseRow row = animation.poses.Find(candidate => candidate.pose == pose);
            if (row == null)
            {
                row = new PoseRow();
                row.pose = pose;
                animation.poses.Add(row);
            }
            AnimationClip clip = FindState(controller, pose).motion as AnimationClip;
            row.useClip = clip != null;
            if (FollowsSpeed(pose) && clip != null && row.clipSpeed == 0f)
            {
                Vector3 speed = clip.averageSpeed;
                row.clipSpeed = new Vector2(speed.x, speed.z).magnitude;
            }
        }

        // No real kneeling clip: Kneel Pose goes on top of the standing clip.
        if (kneelPose != null)
        {
            Undo.RecordObject(kneelPose, "Bond animations");
            Motion kneel = FindState(controller, PlayerPose.Kneel).motion;
            kneelPose.blendFromAnimation = kneel != null && kneel == FindState(controller, PlayerPose.Stand).motion;
            EditorUtility.SetDirty(kneelPose);
        }

        EditorUtility.SetDirty(animation);
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Debug.Log("Bond Animations: bağlandı, " + animation.bones.Count + " kemik. Sahne kaydedilmedi.", animation);
        return animation;
    }
}
