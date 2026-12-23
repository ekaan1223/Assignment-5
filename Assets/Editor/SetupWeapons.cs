using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;

/// <summary>
/// Editor-only: puts Bond's weapons, the F menu, the stones, the smoke bombs and the takedown into the open scene and fills
/// every Inspector field. Menu: POW > Setup Weapons. It can be run again: values changed by hand stay. The scene is not saved.
/// </summary>
public static class SetupWeapons
{
    static string attackerSource = "Assets/ImportedAssets/Animations/TakeDown/Ch49_nonPBR@Double Leg Takedown - Attacker.fbx";
    static string attackerClip = "Assets/ImportedAssets/Characters/MrBond_01/Animations/A_MrBond@DoubleLegTakedownAttacker.fbx";
    static string planeSmoke = "Assets/Environment/Materials/M_Vhc_PlaneSmoke_01a.mat";
    static string smokeMaterial = "Assets/Materials/M_Prop_SmokeBomb_01a.mat";
    static string ropeMaterial = "Assets/Materials/M_Prop_GrappleRope_01a.mat";
    static string stoneMaterial = "Assets/Environment/Materials/M_Castle_TunnelRock_01a.mat";
    static string canMaterial = "Assets/Environment/Materials/M_Castle_RustyMetal_01a.mat";
    static List<string> report = new List<string>();

    [MenuItem("POW/Setup Weapons")]
    public static void Run()
    {
        report.Clear();
        PlayerController player = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
        AlarmSystem alarm = Object.FindFirstObjectByType<AlarmSystem>(FindObjectsInactive.Include);
        if (player == null || alarm == null)
        {
            Debug.LogError("POW: Player ya da AlarmSystem bulunamadı. SampleScene açık mı?");
            return;
        }
        PlayerInteraction interaction = player.GetComponent<PlayerInteraction>();
        PlayerAnimation animation = player.GetComponent<PlayerAnimation>();
        GameAudio sounds = alarm.sounds;
        ComicWords comicWords = alarm.comicWords;

        bool isNew = player.GetComponent<BondWeapons>() == null;
        BondWeapons weapons = Component<BondWeapons>(player.gameObject);
        WeaponWheel wheel = Component<WeaponWheel>(player.gameObject);
        BondTakedown takedown = Component<BondTakedown>(player.gameObject);

        weapons.player = player;
        weapons.interaction = interaction;
        weapons.viewCamera = interaction.viewCamera;
        weapons.alarm = alarm;
        weapons.wheel = wheel;
        weapons.takedown = takedown;
        weapons.muzzle = interaction.ropeOrigin;
        weapons.sounds = sounds;
        weapons.comicWords = comicWords;
        weapons.gunVoice = GunVoice(player.transform);
        weapons.bulletTrail = Trail(player.transform);

        wheel.weapons = weapons;
        wheel.player = player;
        wheel.cameraRig = interaction.cameraRig;
        if (wheel.entries.Count == 0)
        {
            Entry(wheel, WeaponItem.SleepDart, "SLEEP DART", "Puts a soldier to sleep for 2 minutes. Only those very close hear it.");
            Entry(wheel, WeaponItem.Bullet, "BULLET", "Head 1, body 2, arm or leg 3 shots. Everybody around hears it.");
            Entry(wheel, WeaponItem.SilencedBullet, "SILENCER", "The same bullets, but quiet. The silencer breaks after 8 shots.");
            Entry(wheel, WeaponItem.SmokeBomb, "SMOKE BOMB", "Nobody sees Bond in the smoke.");
            Entry(wheel, WeaponItem.Stone, "STONE", "Soldiers who hear it go there and look.");
        }

        takedown.player = player;
        takedown.interaction = interaction;
        takedown.alarm = alarm;
        takedown.wheel = wheel;
        takedown.comicWords = comicWords;

        // Things to throw wait under one object.
        Transform root = FindOrMake("ThrownItems", null);
        weapons.stones.Clear();
        weapons.smokeBombs.Clear();
        for (int i = 1; i <= 4; i++) weapons.stones.Add(Item(root, "Stone_" + i.ToString("00") + "a", false, player, alarm));
        for (int i = 1; i <= 3; i++) weapons.smokeBombs.Add(Item(root, "SmokeBomb_" + i.ToString("00") + "a", true, player, alarm));

        ConnectAnimation(animation, weapons, takedown, isNew);

        MissionManager mission = Object.FindFirstObjectByType<MissionManager>(FindObjectsInactive.Include);
        if (mission != null)
        {
            mission.weapons = weapons;
            Save(mission);
        }
        else report.Add("MISSING MissionManager");

        PauseMenu pause = Object.FindFirstObjectByType<PauseMenu>(FindObjectsInactive.Include);
        if (pause != null)
        {
            foreach (MonoBehaviour script in new MonoBehaviour[] { weapons, wheel, takedown })
            {
                if (!pause.turnOffWhilePaused.Contains(script)) pause.turnOffWhilePaused.Add(script);
            }
            Save(pause);
        }
        else report.Add("MISSING PauseMenu");

        Save(weapons);
        Save(wheel);
        Save(takedown);
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        AssetDatabase.SaveAssets();
        CheckEmpty(weapons);
        CheckEmpty(wheel);
        CheckEmpty(takedown);
        CheckEmpty(animation);
        foreach (ThrownItem item in weapons.stones) CheckEmpty(item);
        foreach (ThrownItem item in weapons.smokeBombs) CheckEmpty(item);
        Debug.Log("POW weapons setup:\n" + string.Join("\n", report));
    }

    static void Entry(WeaponWheel wheel, WeaponItem item, string title, string description)
    {
        WheelEntry entry = new WheelEntry();
        entry.item = item;
        entry.title = title;
        entry.description = description;
        wheel.entries.Add(entry);
    }

    // ---------- Takedown clip ----------

    static void ConnectAnimation(PlayerAnimation animation, BondWeapons weapons, BondTakedown takedown, bool isNew)
    {
        if (!File.Exists(attackerClip))
        {
            AssetDatabase.CopyAsset(attackerSource, attackerClip);
            BondAnimations.PrepareModel(attackerClip, "DoubleLegTakedownAttacker");
        }
        AnimatorController controller = BondAnimations.GetController();
        foreach (bool armed in new[] { false, true })
        {
            AnimatorState state = BondAnimations.FindState(controller, PlayerPose.Takedown, armed);
            if (state.motion == null) state.motion = BondAnimations.LoadClip(attackerClip);
            EditorUtility.SetDirty(state);
        }
        BondAnimations.ApplyClipSettings();
        AnimationClip clip = BondAnimations.FindState(controller, PlayerPose.Takedown, true).motion as AnimationClip;

        animation.weapons = weapons;
        animation.takedown = takedown;
        UseClip(animation.poses);
        UseClip(animation.gunPoses);
        Save(animation);

        // The way over the ground is taken out of the clip in the Animator; BondTakedown moves him along the same way.
        if (!isNew) return;
        float size = animation.animator.humanScale * animation.model.lossyScale.y;
        takedown.clipLength = clip.length;
        takedown.moveForward = Way(clip, "RootT.z", size);
        takedown.moveRight = Way(clip, "RootT.x", size);
        report.Add("Takedown clip " + clip.length.ToString("F2") + " s, forward " + takedown.moveForward.Evaluate(clip.length).ToString("F2") + " m, right " + takedown.moveRight.Evaluate(clip.length).ToString("F2") + " m, human scale " + size.ToString("F2"));
    }

    static void UseClip(List<PoseRow> rows)
    {
        PoseRow row = rows.Find(candidate => candidate.pose == PlayerPose.Takedown);
        if (row == null)
        {
            row = new PoseRow();
            row.pose = PlayerPose.Takedown;
            rows.Add(row);
        }
        row.useClip = true;
    }

    static AnimationCurve Way(AnimationClip clip, string property, float size)
    {
        AnimationCurve source = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), property));
        AnimationCurve way = new AnimationCurve();
        if (source == null)
        {
            report.Add("BAD no " + property + " in the takedown clip");
            return way;
        }
        int steps = Mathf.CeilToInt(clip.length * 10f);
        for (int i = 0; i <= steps; i++)
        {
            float time = clip.length * i / steps;
            way.AddKey(new Keyframe(time, (source.Evaluate(time) - source.Evaluate(0f)) * size));
        }
        for (int i = 0; i < way.length; i++) AnimationUtility.SetKeyLeftTangentMode(way, i, AnimationUtility.TangentMode.Linear);
        for (int i = 0; i < way.length; i++) AnimationUtility.SetKeyRightTangentMode(way, i, AnimationUtility.TangentMode.Linear);
        return way;
    }

    // ---------- Gun ----------

    static AudioSource GunVoice(Transform player)
    {
        Transform child = FindOrMake("GunVoice", player);
        AudioSource voice = child.GetComponent<AudioSource>();
        if (voice != null) return voice;
        voice = child.gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
        return voice;
    }

    static LineRenderer Trail(Transform player)
    {
        Transform child = FindOrMake("BulletTrail", player);
        LineRenderer line = child.GetComponent<LineRenderer>();
        if (line != null) return line;
        line = child.gameObject.AddComponent<LineRenderer>();
        line.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ropeMaterial);
        line.startWidth = 0.015f;
        line.endWidth = 0.03f;
        line.startColor = new Color(1f, 0.9f, 0.5f, 1f);
        line.endColor = new Color(1f, 0.9f, 0.5f, 1f);
        line.useWorldSpace = true;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
        return line;
    }

    // ---------- Stones and smoke bombs ----------

    static ThrownItem Item(Transform root, string name, bool isSmoke, PlayerController player, AlarmSystem alarm)
    {
        Transform child = FindOrMake(name, root);
        bool isNew = child.GetComponent<ThrownItem>() == null;
        ThrownItem item = Component<ThrownItem>(child.gameObject);
        item.alarm = alarm;
        item.bond = player.transform;
        item.sounds = alarm.sounds;
        item.comicWords = alarm.comicWords;
        if (isNew)
        {
            item.landWord = isSmoke ? "PSSSH!" : "TOK!";
            item.voice = child.gameObject.AddComponent<AudioSource>();
            item.voice.playOnAwake = false;
            item.voice.spatialBlend = 1f;
            item.voice.rolloffMode = AudioRolloffMode.Linear;
            item.voice.minDistance = 2f;
            item.voice.maxDistance = 25f;
            item.voice.dopplerLevel = 0f;
        }
        if (item.visual == null) item.visual = Shape(child, isSmoke);
        if (isSmoke && item.smoke == null) item.smoke = Smoke(child, item);
        item.visual.SetActive(false);
        Save(item);
        return item;
    }

    // Built with ProBuilder in its real size, so no Transform is scaled.
    static GameObject Shape(Transform parent, bool isSmoke)
    {
        ProBuilderMesh mesh = isSmoke
            ? ShapeGenerator.GenerateCylinder(PivotLocation.Center, 12, 0.035f, 0.13f, 0)
            : ShapeGenerator.GenerateIcosahedron(PivotLocation.Center, 0.05f, 1);
        mesh.ToMesh();
        mesh.Refresh();
        mesh.gameObject.name = isSmoke ? "SM_Prop_SmokeBomb_01a" : "SM_Prop_Stone_01a";
        mesh.transform.SetParent(parent, false);
        MeshRenderer renderer = mesh.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(isSmoke ? canMaterial : stoneMaterial);
        return mesh.gameObject;
    }

    static ParticleSystem Smoke(Transform parent, ThrownItem item)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(smokeMaterial);
        if (material == null)
        {
            AssetDatabase.CopyAsset(planeSmoke, smokeMaterial);
            material = AssetDatabase.LoadAssetAtPath<Material>(smokeMaterial);
            material.SetColor("_BaseColor", new Color(0.62f, 0.64f, 0.66f, 0.85f));
            EditorUtility.SetDirty(material);
        }

        Transform child = FindOrMake("P_Prop_SmokeBomb_01a", parent);
        ParticleSystem smoke = child.gameObject.AddComponent<ParticleSystem>();
        smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = smoke.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;
        ParticleSystem.EmissionModule emission = smoke.emission;
        emission.rateOverTime = 16f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) }); // the cloud is there at once
        ParticleSystem.ShapeModule shape = smoke.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = item.smokeRadius * 0.8f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        ParticleSystem.SizeOverLifetimeModule size = smoke.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.2f, 0.9f), new Keyframe(1f, 1.1f)));
        ParticleSystem.ColorOverLifetimeModule color = smoke.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.12f), new GradientAlphaKey(0.7f, 0.7f), new GradientAlphaKey(0f, 1f) });
        color.color = new ParticleSystem.MinMaxGradient(fade);
        ParticleSystemRenderer renderer = child.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.maxParticleSize = 3f;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return smoke;
    }

    // ---------- Helpers ----------

    // Every empty reference in the Inspector, so nothing is forgotten.
    static void CheckEmpty(MonoBehaviour script)
    {
        SerializedProperty property = new SerializedObject(script).GetIterator();
        while (property.NextVisible(true))
        {
            if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null)
            {
                report.Add("EMPTY " + script.name + " > " + script.GetType().Name + " > " + property.propertyPath);
            }
        }
    }

    static Transform FindOrMake(string name, Transform parent)
    {
        if (parent != null)
        {
            Transform child = parent.Find(name);
            if (child != null) return child;
        }
        else
        {
            GameObject found = GameObject.Find("/" + name);
            if (found != null) return found.transform;
        }
        GameObject made = new GameObject(name);
        made.transform.SetParent(parent, false);
        report.Add("New " + name);
        return made.transform;
    }

    static T Component<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        return component != null ? component : target.AddComponent<T>();
    }

    static void Save(Object changed)
    {
        EditorUtility.SetDirty(changed);
        PrefabUtility.RecordPrefabInstancePropertyModifications(changed);
    }
}
