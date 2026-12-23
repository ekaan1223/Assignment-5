using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Editor-only: puts the truck that ends the mission time in front of the castle, with its places, its way out, the camera of
/// the scene, two soldiers who guard it and two who carry (TruckCarrier), and links it to the MissionManager.
/// Menu: POW > Setup Prison Truck. It can run again: a truck in front of the castle stays, an older one without carriers is
/// made again. Afterwards run POW > Setup Enemies And Mission (new soldiers, NavMesh).
/// </summary>
public static class SetupPrisonTruck
{
    static string prefabPath = "Assets/Environment/Prefabs/PF_Vhc_OpelBlitz_01a.prefab";
    static string soldierPath = "Assets/Prefabs/Characters/PF_Character_Enemy_01a.prefab";
    static string mixerPath = "Assets/Settings/AM_Game_01a.mixer";
    static Vector3 place = new Vector3(-27f, -0.5f, -976f);
    static float yaw = 180f;
    static Vector3 cameraPlace = new Vector3(-20.5f, 2.6f, -971.5f);
    static Vector3[] way =
    {
        new Vector3(-27.6f, -0.7f, -979f), new Vector3(-34.2f, -1.3f, -987f), new Vector3(-34.2f, -2f, -995f), new Vector3(-33.6f, -2f, -1003f)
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
        AudioClip engineSound = null;
        float engineVolume = 0.9f;
        if (mission.truck != null)
        {
            if (mission.truck.unloadPlace != null)
            {
                Debug.Log("POW prison truck:\nIt is already there, nothing changed");
                return;
            }
            engineSound = mission.truck.engineSound;
            engineVolume = mission.truck.engineVolume;
            Object.DestroyImmediate(mission.truck.gameObject);
        }

        PrisonTruck made = Child(mission.transform, "PrisonTruck", Vector3.zero).gameObject.AddComponent<PrisonTruck>();
        made.alarm = mission.alarm;
        made.engineSound = engineSound;
        made.engineVolume = engineVolume;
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
            slot.position = Ground(slot.position);
            made.hostageSlots.Add(slot);
        }
        for (int i = 0; i < mission.alarm.documents.Count; i++)
        {
            Transform slot = Child(places, "DocumentPlace_" + (i + 1).ToString("00") + "a", Vector3.zero);
            slot.localPosition = new Vector3(-0.9f + 0.2f * (i % 10), 0.12f + 0.2f * (i / 10), -3.2f);
            made.documentSlots.Add(slot);
        }
        made.unloadPlace = Child(places, "UnloadPlace", Vector3.zero);
        made.unloadPlace.localPosition = new Vector3(0f, 0f, -5.1f);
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

        AddSoldiers(made, truck.transform, report);
        mission.truck = made;
        EditorUtility.SetDirty(mission);
        EditorSceneManager.MarkSceneDirty(mission.gameObject.scene);

        Physics.SyncTransforms();
        report.Add("Truck at " + truck.transform.position + ", " + made.hostageSlots.Count + " hostage and " + made.documentSlots.Count + " document places, colliders " + truck.GetComponentsInChildren<Collider>().Length);
        foreach (Collider other in Physics.OverlapBox(place + new Vector3(0f, 1.5f, 0f), new Vector3(1.1f, 1.2f, 3.03f), Quaternion.Euler(0f, yaw, 0f), ~0, QueryTriggerInteraction.Ignore))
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

    // Two stand at the front corners and look away from the truck, so its back is the weak side. Two carry.
    static void AddSoldiers(PrisonTruck made, Transform truck, List<string> report)
    {
        string[] names = { "PF_Character_Enemy_50a", "PF_Character_Enemy_51a", "PF_Character_Enemy_52a", "PF_Character_Enemy_53a" };
        Vector3[] posts = { new Vector3(-2.2f, 0f, 3.6f), new Vector3(2.2f, 0f, 3.6f), new Vector3(-2.3f, 0f, -1f), new Vector3(2.3f, 0f, -1f) };
        float[] turns = { -40f, 40f, -90f, 90f };
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(soldierPath);
        Transform parent = made.alarm.guards[0].transform.parent;
        for (int i = 0; i < names.Length; i++)
        {
            GameObject soldier = null;
            foreach (EnemyGuard other in Object.FindObjectsByType<EnemyGuard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (other.name == names[i]) soldier = other.gameObject;
            }
            if (soldier == null) soldier = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            soldier.name = names[i];
            soldier.transform.SetPositionAndRotation(Ground(truck.TransformPoint(posts[i])), Quaternion.Euler(0f, yaw + turns[i], 0f));
            EnemyGuard guard = soldier.GetComponent<EnemyGuard>();
            guard.alarm = made.alarm;
            guard.walksOnDirt = true;
            guard.viewDistance = 12f; // as the others outside
            if (i >= 2)
            {
                TruckCarrier carrier = soldier.GetComponent<TruckCarrier>();
                if (carrier == null) carrier = soldier.AddComponent<TruckCarrier>();
                carrier.guard = guard;
                carrier.truck = made;
                carrier.prefersHostages = i == 3;
                Transform bone = null;
                foreach (Transform child in soldier.GetComponentsInChildren<Transform>(true)) if (child.name.EndsWith("Spine2")) bone = child;
                if (bone == null)
                {
                    report.Add("BAD " + names[i] + " has no bone Spine2");
                    bone = soldier.transform;
                }
                carrier.hostagePoint = Hand(bone, "HostagePoint", soldier.transform, new Vector3(-0.42f, 1.62f, 0f), Quaternion.Euler(90f, 0f, 0f)); // the same as on Bond's shoulder
                carrier.documentPoint = Hand(bone, "DocumentPoint", soldier.transform, new Vector3(0f, 1.12f, 0.38f), Quaternion.identity);
                guard.carrier = carrier;
                made.carriers.Add(carrier);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(soldier); // its name
            PrefabUtility.RecordPrefabInstancePropertyModifications(guard);
            PrefabUtility.RecordPrefabInstancePropertyModifications(soldier.transform);
            report.Add(names[i] + " at " + soldier.transform.position + (i < 2 ? " guards" : " carries"));
        }
    }

    static Transform Hand(Transform bone, string name, Transform soldier, Vector3 position, Quaternion rotation)
    {
        Transform point = bone.Find(name);
        if (point != null) return point;
        point = new GameObject(name).transform;
        point.SetParent(bone, false);
        point.SetPositionAndRotation(soldier.TransformPoint(position), soldier.rotation * rotation);
        return point;
    }

    static Vector3 Ground(Vector3 near)
    {
        RaycastHit hit;
        if (Physics.Raycast(near + Vector3.up * 2f, Vector3.down, out hit, 6f, ~0, QueryTriggerInteraction.Ignore)) near.y = hit.point.y;
        return near;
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
                if (!other.transform.IsChildOf(truck) && !touched.Exists(t => t.StartsWith(other.name))) touched.Add(other.name + " " + other.ClosestPointOnBounds(position).ToString("F1") + " with the truck at " + position.ToString("F1"));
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
