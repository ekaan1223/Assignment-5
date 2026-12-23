using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor-only setup tool (never runs in the game). Fills every empty Inspector reference of the player scripts
/// in SampleScene once, so the game code itself never has to find anything.
/// Menu: POW > Setup Scene References. Safe to run again: it only fills what is empty and refills the spot lists.
/// </summary>
public static class SetupSceneReferences
{
    static string scenePath = "Assets/Scenes/SampleScene.unity";
    static string inputActionsPath = "Assets/InputSystem_Actions.inputactions";
    static string ropeMaterialPath = "Assets/Materials/M_Prop_GrappleRope_01a.mat";

    static string spyMaskPath = "Assets/Shaders/SpyVision_01/M_PostProcess_SpyMask_01a.mat";

    [MenuItem("POW/Setup Scene References")]
    public static void Run()
    {
        // Use the open scene if it is SampleScene (keeps unsaved work), otherwise open it.
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != scenePath) scene = EditorSceneManager.OpenScene(scenePath);
        List<string> report = new List<string>();

        GameObject playerObject = GameObject.FindWithTag("Player");
        GameObject cameraObject = GameObject.FindWithTag("MainCamera");
        if (playerObject == null || cameraObject == null)
        {
            Debug.LogError("POW setup: Player or MainCamera tag not found, nothing changed.");
            return;
        }

        CharacterController characterController = playerObject.GetComponent<CharacterController>();
        Camera camera = cameraObject.GetComponent<Camera>();
        ThirdPersonCamera cameraRig = cameraObject.GetComponent<ThirdPersonCamera>();
        PlayerController player = playerObject.GetComponent<PlayerController>();

        PlayerInteraction interaction = playerObject.GetComponent<PlayerInteraction>();
        if (interaction == null) { interaction = Undo.AddComponent<PlayerInteraction>(playerObject); report.Add("Added PlayerInteraction to Player"); }
        ComicWords comicWords = playerObject.GetComponent<ComicWords>();
        if (comicWords == null) { comicWords = Undo.AddComponent<ComicWords>(playerObject); report.Add("Added ComicWords to Player"); }

        // Input action references (sub-assets of the .inputactions file).
        InputActionReference move = null, jump = null, sprint = null, look = null;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(inputActionsPath))
        {
            InputActionReference reference = asset as InputActionReference;
            if (reference == null || reference.action == null || reference.action.actionMap == null) continue;
            if (reference.action.actionMap.name != "Player") continue;
            if (reference.action.name == "Move") move = reference;
            if (reference.action.name == "Jump") jump = reference;
            if (reference.action.name == "Sprint") sprint = reference;
            if (reference.action.name == "Look") look = reference;
        }

        // PlayerController
        if (player != null)
        {
            Undo.RecordObject(player, "POW setup");
            if (player.controller == null) { player.controller = characterController; report.Add("PlayerController.controller"); }
            if (player.moveAction == null) { player.moveAction = move; report.Add("PlayerController.moveAction"); }
            if (player.jumpAction == null) { player.jumpAction = jump; report.Add("PlayerController.jumpAction"); }
            if (player.sprintAction == null) { player.sprintAction = sprint; report.Add("PlayerController.sprintAction"); }
            if (player.cameraTransform == null) { player.cameraTransform = cameraObject.transform; report.Add("PlayerController.cameraTransform"); }
            if (player.comicWords == null) { player.comicWords = comicWords; report.Add("PlayerController.comicWords"); }
            if (player.slowMotionAudio == null)
            {
                // An empty Audio Source for the slow motion sounds; the clips stay empty until chosen.
                AudioSource source = Undo.AddComponent<AudioSource>(playerObject);
                source.playOnAwake = false;
                player.slowMotionAudio = source;
                report.Add("PlayerController.slowMotionAudio (new Audio Source on Player)");
            }
            EditorUtility.SetDirty(player);
        }

        // ThirdPersonCamera
        if (cameraRig != null)
        {
            Undo.RecordObject(cameraRig, "POW setup");
            if (cameraRig.target == null) { cameraRig.target = playerObject.transform; report.Add("ThirdPersonCamera.target"); }
            if (cameraRig.lookAction == null) { cameraRig.lookAction = look; report.Add("ThirdPersonCamera.lookAction"); }
            if (cameraRig.viewCamera == null) { cameraRig.viewCamera = camera; report.Add("ThirdPersonCamera.viewCamera"); }
            if (cameraRig.characterRenderers == null || cameraRig.characterRenderers.Length == 0)
            {
                List<Renderer> renderers = new List<Renderer>();
                foreach (Renderer r in playerObject.GetComponentsInChildren<Renderer>())
                {
                    if (!(r is LineRenderer)) renderers.Add(r);
                }
                cameraRig.characterRenderers = renderers.ToArray();
                report.Add("ThirdPersonCamera.characterRenderers (" + renderers.Count + ")");
            }
            EditorUtility.SetDirty(cameraRig);
        }

        // Frost overlay for slow motion, on the Main Camera.
        FrostOverlay frost = cameraObject.GetComponent<FrostOverlay>();
        if (frost == null) { frost = Undo.AddComponent<FrostOverlay>(cameraObject); report.Add("Added FrostOverlay to Main Camera"); }
        Undo.RecordObject(frost, "POW setup");
        if (frost.player == null) { frost.player = player; report.Add("FrostOverlay.player"); }
        EditorUtility.SetDirty(frost);

        // Spy vision (Left Alt), on the Main Camera.
        SpyVision spy = cameraObject.GetComponent<SpyVision>();
        if (spy == null)
        {
            spy = Undo.AddComponent<SpyVision>(cameraObject);
            spy.groups.Add(NewSpyGroup("Objectives", new Color(1f, 0.82f, 0.1f), true, 0f, "TunnelKey, Parachute"));
            spy.groups.Add(NewSpyGroup("Grapple Gun", new Color(0.75f, 0.25f, 1f), true, 0f, "GrappleGun, GrapplingGun"));
            spy.groups.Add(NewSpyGroup("Enemies", new Color(1f, 0.12f, 0.1f), true, 30f, "Character_Enemy"));
            spy.groups.Add(NewSpyGroup("Intel", new Color(1f, 0.5f, 0.1f), false, 40f, "ValuableInfo"));
            spy.groups.Add(NewSpyGroup("Hiding Spots", new Color(1f, 0.3f, 0.9f), false, 40f, "HidingSpot"));
            spy.groups.Add(NewSpyGroup("Grab Points", new Color(0.15f, 0.85f, 1f), false, 40f, "HoldingPoint, CargoPallet, WingPanel, Prop_Container"));
            spy.groups.Add(NewSpyGroup("Hostages", new Color(0.3f, 1f, 0.4f), true, 0f, "Hostage"));
            spy.groups.Add(NewSpyGroup("Secret Ways", new Color(0.05f, 0.3f, 1f), true, 60f, "SpyMarker_SecretWay, Castle_GapFrame, Castle_SkylightFrame, Castle_ChuteFrame"));
            spy.groups[spy.groups.Count - 1].look = SpyLook.FlatGlow;
            spy.groups.Add(NewSpyGroup("Learned Way", new Color(0.05f, 0.3f, 1f), true, 0f, "SpyMarker_LearnedWay, EscapeTunnel_HoleFrame"));
            spy.groups[spy.groups.Count - 1].look = SpyLook.FlatGlow;
            spy.groups[spy.groups.Count - 1].afterSecret = true;
            report.Add("Added SpyVision to Main Camera (climb edges: POW > Fill Climb Edges)");
        }
        Undo.RecordObject(spy, "POW setup");
        if (spy.viewCamera == null) { spy.viewCamera = camera; report.Add("SpyVision.viewCamera"); }
        if (spy.cameraData == null) { spy.cameraData = cameraObject.GetComponent<UniversalAdditionalCameraData>(); report.Add("SpyVision.cameraData"); }
        if (spy.cameraRig == null) { spy.cameraRig = cameraRig; report.Add("SpyVision.cameraRig"); }
        if (spy.alarm == null) { spy.alarm = Object.FindFirstObjectByType<AlarmSystem>(FindObjectsInactive.Include); report.Add("SpyVision.alarm"); }
        if (spy.maskMaterial == null) { spy.maskMaterial = AssetDatabase.LoadAssetAtPath<Material>(spyMaskPath); report.Add("SpyVision.maskMaterial"); }
        if (spy.playerRenderers.Count == 0 && cameraRig != null) { spy.playerRenderers.AddRange(cameraRig.characterRenderers); report.Add("SpyVision.playerRenderers"); }
        AutoSpotLists.FillSpyGroups(spy);
        foreach (SpyGroup group in spy.groups) report.Add("Spy vision " + group.name + ": " + group.renderers.Count);
        EditorUtility.SetDirty(spy);

        // ComicWords
        Undo.RecordObject(comicWords, "POW setup");
        if (comicWords.viewCamera == null) { comicWords.viewCamera = camera; report.Add("ComicWords.viewCamera"); }
        EditorUtility.SetDirty(comicWords);

        // Grappling rope: a child with a Line Renderer and a simple dark material.
        Undo.RecordObject(interaction, "POW setup");
        if (interaction.rope == null)
        {
            Material ropeMaterial = AssetDatabase.LoadAssetAtPath<Material>(ropeMaterialPath);
            if (ropeMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                ropeMaterial = new Material(shader);
                ropeMaterial.SetColor("_BaseColor", new Color(0.1f, 0.1f, 0.1f, 1f));
                AssetDatabase.CreateAsset(ropeMaterial, ropeMaterialPath);
                report.Add("Created " + ropeMaterialPath);
            }

            GameObject ropeObject = new GameObject("GrappleRope");
            Undo.RegisterCreatedObjectUndo(ropeObject, "POW setup");
            ropeObject.transform.SetParent(playerObject.transform, false);
            LineRenderer line = ropeObject.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.startWidth = 0.03f;
            line.endWidth = 0.03f;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.sharedMaterial = ropeMaterial;
            line.enabled = false;
            interaction.rope = line;
            report.Add("PlayerInteraction.rope (new child GrappleRope)");
        }

        // PlayerInteraction references
        if (interaction.player == null) { interaction.player = player; report.Add("PlayerInteraction.player"); }
        if (interaction.controller == null) { interaction.controller = characterController; report.Add("PlayerInteraction.controller"); }
        if (interaction.viewCamera == null) { interaction.viewCamera = camera; report.Add("PlayerInteraction.viewCamera"); }
        if (interaction.cameraRig == null) { interaction.cameraRig = cameraRig; report.Add("PlayerInteraction.cameraRig"); }
        if (interaction.comicWords == null) { interaction.comicWords = comicWords; report.Add("PlayerInteraction.comicWords"); }

        // Spot lists: same filling as the automatic one (AutoSpotLists).
        AutoSpotLists.FillLists(interaction);
        report.Add("Lists: " + interaction.hidingSpots.Count + " hiding spots, " + interaction.holdingPoints.Count + " holding points, " + interaction.hidePoints.Count + " hide points");
        EditorUtility.SetDirty(interaction);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log("POW setup done:\n" + string.Join("\n", report));
    }

    static SpyGroup NewSpyGroup(string name, Color color, bool throughWalls, float range, string autoFillNames)
    {
        SpyGroup group = new SpyGroup();
        group.name = name;
        group.color = color;
        group.throughWalls = throughWalls;
        group.range = range;
        group.autoFillNames = autoFillNames;
        return group;
    }
}
