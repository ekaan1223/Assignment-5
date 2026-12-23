using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only: puts the death screen, the Mission Failed screen and the marker of the hostage's secret place into the open scene and links them.
/// Menu: POW > Setup Death Screen. It can run again: what is already there stays as it is.
/// </summary>
public static class SetupDeathScreen
{
    static string bloodPath = "Assets/ImportedAssets/UI/UI_BloodEdge_01a.png";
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

        DeathScreen failed = mission.failScreen;
        if (failed == null)
        {
            failed = NewChild(mission.transform, "FailScreen").AddComponent<DeathScreen>();
            failed.hasBlood = false;
            failed.title = "MISSION FAILED";
            failed.replayText = "RETRY";
            failed.voiceTexts = new List<string> { "Görevi kaybettik, Bond. Çok geç kaldın." };
        }
        Link(failed, mission);
        mission.failScreen = failed;
        Changed(failed, mission);
        report.Add("Fail screen: " + failed.title);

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
