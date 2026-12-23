using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Editor-only: puts the truck that ends the mission time into the great hall, with its places, its way out and the camera of
/// the scene, and links it to the MissionManager. Menu: POW > Setup Prison Truck. It can run again: a truck that is already
/// there stays as it is. Afterwards run POW > Setup Enemies And Mission, because the truck stands in the way of the soldiers.
/// </summary>
public static class SetupPrisonTruck
{
    static string prefabPath = "Assets/Environment/Prefabs/PF_Vhc_OpelBlitz_01a.prefab";
    static string mixerPath = "Assets/Settings/AM_Game_01a.mixer";
    static Vector3 place = new Vector3(-25.5f, 3.16f, -940f);
    static float yaw = 180f;
    static Vector3 cameraPlace = new Vector3(-22.5f, 5.6f, -932f);
    static Vector3[] way =
    {
        new Vector3(-25.5f, 3.16f, -949f), new Vector3(-25.5f, 3.16f, -958f), new Vector3(-31f, 3.16f, -966f)
    };

    [MenuItem("POW/Setup Prison Truck")]
    public static void Run()
    {
        List<string> report = new List<string>();
        MissionManager mission = Object.FindFirstObjectByType<MissionManager>(FindObjectsInactive.Include);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (mission == null || mission.alarm == null || prefab == null)
        {
            Debug.LogError("POW prison truck:\nBAD no MissionManager with Alarm in the open scene, or no " + prefabPath);
            return;
        }
        if (mission.truck != null)
        {
            Debug.Log("POW prison truck:\nIt is already there, nothing changed");
            return;
        }

        PrisonTruck made = Child(mission.transform, "PrisonTruck", Vector3.zero).gameObject.AddComponent<PrisonTruck>();
        made.alarm = mission.alarm;
        made.cameraRig = mission.cameraRig;
        made.turnOffInScene = new List<MonoBehaviour> { mission.player, mission.interaction };

        GameObject truck = (GameObject)PrefabUtility.InstantiatePrefab(prefab, made.transform);
        truck.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));
        made.truck = truck.transform;
        foreach (ParticleSystem effect in truck.GetComponentsInChildren<ParticleSystem>(true)) effect.gameObject.SetActive(false); // the fire of the falling truck
        foreach (Light light in truck.GetComponentsInChildren<Light>(true)) light.gameObject.SetActive(false);

        // Behind the truck: the hostages in two rows, the documents in three layers at the tailgate. Not children of the truck, so they stay when it drives.
        Transform places = Child(made.transform, "Places", place);
        places.rotation = Quaternion.Euler(0f, yaw, 0f);
        for (int i = 0; i < mission.alarm.hostages.Count; i++)
        {
            Transform slot = Child(places, "HostagePlace_" + (i + 1).ToString("00") + "a", Vector3.zero);
            slot.localPosition = new Vector3(-0.8f + 1.6f / 3f * (i % 4), 0f, i / 4 % 2 == 0 ? -3.6f : -4.3f);
            made.hostageSlots.Add(slot);
        }
        for (int i = 0; i < mission.alarm.documents.Count; i++)
        {
            Transform slot = Child(places, "DocumentPlace_" + (i + 1).ToString("00") + "a", Vector3.zero);
            slot.localPosition = new Vector3(-0.9f + 0.2f * (i % 10), 0.12f + 0.2f * (i / 10), -3.2f);
            made.documentSlots.Add(slot);
        }
        for (int i = 0; i < way.Length; i++) made.route.Add(Child(made.transform, "Route_" + (i + 1).ToString("00") + "a", way[i]));
        made.cameraPlace = Child(made.transform, "CameraPlace", cameraPlace);

        AudioSource engine = Child(truck.transform, "Engine", place + Vector3.up).gameObject.AddComponent<AudioSource>();
        engine.playOnAwake = false;
        engine.spatialBlend = 0f; // the picture is far from Bond, so everybody hears it
        AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(mixerPath);
        AudioMixerGroup[] groups = mixer != null ? mixer.FindMatchingGroups("Effects") : new AudioMixerGroup[0];
        if (groups.Length > 0) engine.outputAudioMixerGroup = groups[0];
        else report.Add("BAD no group Effects in " + mixerPath);
        made.engine = engine;

        // The patrol in the hall went through the place of the truck.
        foreach (PatrolRoute route in Object.FindObjectsByType<PatrolRoute>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            foreach (Transform point in route.points)
            {
                if (point == null || Mathf.Abs(point.position.x - place.x) > 1.6f || Mathf.Abs(point.position.z - place.z) > 3.5f || Mathf.Abs(point.position.y - place.y) > 1f) continue;
                report.Add(route.name + " " + point.name + " moved from " + point.position);
                point.position = new Vector3(place.x + 3f, point.position.y, point.position.z);
            }
        }

        mission.truck = made;
        EditorUtility.SetDirty(mission);
        EditorSceneManager.MarkSceneDirty(mission.gameObject.scene);

        Physics.SyncTransforms();
        report.Add("Truck at " + truck.transform.position + ", " + made.hostageSlots.Count + " hostage and " + made.documentSlots.Count + " document places, colliders " + truck.GetComponentsInChildren<Collider>().Length);
        foreach (Collider other in Physics.OverlapBox(place + new Vector3(0f, 1.5f, 0f), new Vector3(1.1f, 1.2f, 3.03f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!other.transform.IsChildOf(truck.transform)) report.Add("BAD in the truck: " + other.name);
        }
        foreach (Transform slot in made.hostageSlots)
        {
            RaycastHit ground;
            bool hasGround = Physics.Raycast(slot.position + Vector3.up, Vector3.down, out ground, 3f, ~0, QueryTriggerInteraction.Ignore);
            if (!hasGround || Mathf.Abs(ground.point.y - slot.position.y) > 0.1f) report.Add("BAD ground under " + slot.name + ": " + (hasGround ? ground.point.y.ToString("F2") : "none"));
            foreach (Collider other in Physics.OverlapSphere(slot.position + Vector3.up * 0.8f, 0.25f, ~0, QueryTriggerInteraction.Ignore)) report.Add("BAD at " + slot.name + ": " + other.name);
        }
        CheckWay(made, truck.transform, report);
        Debug.Log("POW prison truck:\n" + string.Join("\n", report));
    }

    // Drives the same way as PrisonTruck, without the game, and looks what the truck touches.
    static void CheckWay(PrisonTruck made, Transform truck, List<string> report)
    {
        List<string> touched = new List<string>();
        Vector3 position = place;
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        float speed = 0f;
        int next = 0;
        for (float time = made.startTime; time < made.sceneTime; time += 0.02f)
        {
            speed = Mathf.MoveTowards(speed, made.driveSpeed, made.driveAcceleration * 0.02f);
            if (next < made.route.Count)
            {
                Vector3 toPoint = made.route[next].position - position;
                if (toPoint.magnitude < 2.5f) next++;
                else rotation = Quaternion.RotateTowards(rotation, Quaternion.LookRotation(toPoint), made.turnSpeed * Mathf.Clamp01(speed / 3f) * 0.02f);
            }
            position += rotation * Vector3.forward * (speed * 0.02f);
            foreach (Collider other in Physics.OverlapBox(position + Vector3.up * 1.5f, new Vector3(1.05f, 1.15f, 3f), rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!other.transform.IsChildOf(truck) && !touched.Contains(other.name)) touched.Add(other.name);
            }
        }
        report.Add("The way ends at " + position.ToString("F1") + ", touches: " + (touched.Count == 0 ? "nothing" : string.Join(", ", touched)));
    }

    static Transform Child(Transform parent, string name, Vector3 position)
    {
        Transform made = new GameObject(name).transform;
        made.SetParent(parent, false);
        if (position != Vector3.zero) made.position = position;
        return made;
    }
}
