using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only: puts the death screen, the screens for a failed, partly complete and complete mission and the marker of the hostage's secret place into the open scene and links them.
/// Menu: POW > Setup Death Screen. It can run again: what is already there stays as it is.
/// </summary>
public static class SetupDeathScreen
{
    static string bloodPath = "Assets/ImportedAssets/UI/T_UI_BloodEdge_01a_C.png";
    static string placeName = "SM_SpyMarker_LearnedWayDungeon_01a";

    [MenuItem("POW/Setup Death Screen")]
    public static void Run()
    {
        List<string> report = new List<string>();
        MissionManager mission = Object.FindFirstObjectByType<MissionManager>(FindObjectsInactive.Include);
        if (mission == null || mission.alarm == null || mission.cameraRig == null)
        {
            Debug.LogError("POW death screen:\nBAD no MissionManager with Alarm and Camera Rig in the open scene");
            return;
        }

        DeathScreen screen = mission.deathScreen != null ? mission.deathScreen : NewChild(mission.transform, "DeathScreen").AddComponent<DeathScreen>();
        Link(screen, mission);
        if (screen.bloodEdge == null) screen.bloodEdge = LoadBlood();
        mission.deathScreen = screen;
        Changed(screen, mission);
        report.Add((screen.sounds == null || screen.briefingScreen == null || screen.bloodEdge == null ? "BAD " : "") + "Death screen: " + screen.sounds + ", " + screen.briefingScreen + ", " + screen.bloodEdge);

        // Kaan's lines. Only texts that still are our first ones change, so changes by hand stay.
        if (screen.voiceTexts.Count == 1 && screen.voiceTexts[0] == "Bond? Bond, cevap ver! BOOOND!")
        {
            screen.voiceTexts = new List<string>
            {
                "BOND, LANET OLSUN, SANA DİKKAT ET DEMİŞTİM!",
                "BOND! BOOOOOND!",
                "Nükleer protokolünü başlatın, başka hiçbir şansımız kalmadı."
            };
        }
        mission.failScreen = EndScreen(mission.failScreen, mission, "FailScreen", "MISSION FAILED", "RETRY", new Color(1f, 0.2f, 0.15f, 1f),
            "Senden bunu beklemenin fazla olduğunu biliyordum...",
            "Ajan Lyra'yı ön saflara gönderin, artık tek şansımız o...");
        mission.partialScreen = EndScreen(mission.partialScreen, mission, "PartialScreen", "MISSION PARTLY COMPLETE", "PLAY AGAIN", mission.completeColor,
            "Bu sadece onları yavaşlatacak ama hâlâ işimiz bitmedi. Bond, üsse dön ve yeni emirlerini bekle.",
            "Bravo Bond, üsse dön ve yeni emirlerini bekle.");
        mission.completeScreen = EndScreen(mission.completeScreen, mission, "CompleteScreen", "MISSION COMPLETE", "PLAY AGAIN", mission.completeColor,
            "Etkilendim Bond, sonunda Almanların önüne geçmeyi başardık.",
            "Bravo Bond, tüm dünyayı nükleer tehditten kurtardın.");
        Changed(mission, mission);
        report.Add("End screens: " + mission.failScreen.name + ", " + mission.partialScreen.name + ", " + mission.completeScreen.name);

        SkydiveIntro skydive = mission.skydive;
        if (skydive != null)
        {
            // The field belongs to the falling part; without it a deadly fall starts again by itself as before.
            SerializedObject fall = new SerializedObject(skydive);
            SerializedProperty field = fall.FindProperty("deathScreen");
            if (field != null)
            {
                field.objectReferenceValue = screen;
                fall.ApplyModifiedProperties();
            }
            report.Add(field != null ? "Fall linked" : "BAD SkydiveIntro has no field deathScreen yet");
        }

        SecretPlaceMarker marker = Object.FindFirstObjectByType<SecretPlaceMarker>(FindObjectsInactive.Include);
        if (marker == null) marker = NewChild(mission.alarm.transform, "SecretPlaceMarker").AddComponent<SecretPlaceMarker>();
        marker.alarm = mission.alarm;
        marker.cameraRig = mission.cameraRig;
        if (marker.place == null)
        {
            foreach (Transform found in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (found.name == placeName) marker.place = found;
            }
        }
        mission.alarm.secretPlace = marker;
        Changed(marker, mission.alarm);
        report.Add(marker.place != null ? "Secret place at " + marker.place.position : "BAD no " + placeName);
        Debug.Log("POW death screen:\n" + string.Join("\n", report));
    }

    static DeathScreen EndScreen(DeathScreen screen, MissionManager mission, string name, string title, string again, Color color, params string[] texts)
    {
        bool isNew = screen == null;
        if (isNew) screen = NewChild(mission.transform, name).AddComponent<DeathScreen>();
        if (isNew || (screen.voiceTexts.Count == 1 && screen.voiceTexts[0] == "Görevi kaybettik, Bond. Çok geç kaldın."))
        {
            screen.hasBlood = false;
            screen.title = title;
            screen.titleColor = color;
            screen.replayText = again;
            screen.voiceTexts = new List<string>(texts);
        }
        Link(screen, mission);
        Changed(screen, mission);
        return screen;
    }

    static void Link(DeathScreen screen, MissionManager mission)
    {
        screen.sounds = mission.alarm.sounds;
        screen.cameraRig = mission.cameraRig;
        screen.briefingScreen = Object.FindFirstObjectByType<BriefingScreen>(FindObjectsInactive.Include);
    }

    static GameObject NewChild(Transform parent, string name)
    {
        GameObject made = new GameObject(name);
        made.transform.SetParent(parent, false);
        return made;
    }

    static void Changed(Object first, Component second)
    {
        EditorUtility.SetDirty(first);
        EditorUtility.SetDirty(second);
        EditorSceneManager.MarkSceneDirty(second.gameObject.scene);
    }

    static Texture2D LoadBlood()
    {
        TextureImporter importer = AssetImporter.GetAtPath(bloodPath) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.GUI)
        {
            importer.textureType = TextureImporterType.GUI;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(bloodPath);
    }
}
