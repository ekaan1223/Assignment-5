using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Editor-only: puts the soldiers' routes, talks, alarm, intel, hostages and the mission into the open scene and fills
/// every Inspector field. Menu: POW > Setup Enemies And Mission. It can be run again: things that exist are kept
/// (moved route points and edited lines too), only what is missing is added, and the lists and the NavMesh are made again.
/// </summary>
public static class SetupMission
{
    static string enemyPrefabPath = "Assets/Prefabs/Characters/PF_Character_Enemy_01a.prefab";
    static string navMeshPath = "Assets/Scenes/NavMesh_Castle_01a.asset";
    static string coneMaterialPath = "Assets/Materials/M_Blockout_ViewCone_01a.mat";
    static float outdoorView = 12f; // inside the castle the prefab value counts
    static List<string> report = new List<string>();

    static SubtitleScreen subtitles;
    static AlarmSystem alarm;
    static Transform routesRoot;
    static Transform talksRoot;

    [MenuItem("POW/Setup Enemies And Mission")]
    public static void Run()
    {
        report.Clear();
        PlayerController player = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
        if (player == null)
        {
            Debug.LogError("POW: Player bulunamadı. SampleScene açık mı?");
            return;
        }
        PlayerInteraction interaction = player.GetComponent<PlayerInteraction>();
        PlayerHealth health = player.GetComponent<PlayerHealth>();
        ComicWords comicWords = player.GetComponent<ComicWords>();
        ThirdPersonCamera cameraRig = Object.FindFirstObjectByType<ThirdPersonCamera>(FindObjectsInactive.Include);
        GameAudio sounds = Object.FindFirstObjectByType<GameAudio>(FindObjectsInactive.Include);

        PrepareEnemyPrefab();

        Transform missionRoot = FindOrMake("Mission", null);
        alarm = Component<AlarmSystem>(missionRoot.gameObject);
        MissionManager mission = Component<MissionManager>(missionRoot.gameObject);
        subtitles = Component<SubtitleScreen>(missionRoot.gameObject);
        routesRoot = FindOrMake("PatrolRoutes", missionRoot);
        talksRoot = FindOrMake("GuardConversations", missionRoot);

        subtitles.listener = player.transform;
        alarm.player = player;
        alarm.interaction = interaction;
        alarm.health = health;
        alarm.sounds = sounds;
        alarm.comicWords = comicWords;
        alarm.subtitles = subtitles;
        GameObject lights = FindAlarmLights();
        if (lights != null) alarm.alarmLights = lights;
        if (alarm.bodyShouts.Count == 0)
        {
            alarm.bodyShouts.AddRange(new string[] { "Yerde biri yatıyor! Herkes dikkat etsin!", "Adamımız vurulmuş! Gözünüzü açın!" });
            alarm.wakeUpShouts.AddRange(new string[] { "Biri beni uyuttu! Burada bir yabancı var!", "Başım... Dikkat edin, içeride biri var!" });
        }
        report.Add("Alarm lights: " + (alarm.alarmLights != null ? alarm.alarmLights.name : "none"));
        if (alarm.alarmShouts.Count == 0)
        {
            alarm.alarmShouts.AddRange(new string[] { "Alarm! Kalede biri var!", "Davetsiz misafir! Belgeleri yakın!", "İşte orada! Sakın kaçırmayın!" });
            alarm.calmShouts.AddRange(new string[] { "Kayboldu... Herkes yerine dönsün.", "Gitmiş olmalı. Gözünüzü dört açın." });
        }

        // The two soldiers on the forest road are new.
        GameObject road1 = Enemy("38a", new Vector3(-29f, -3.2f, -1010f));
        GameObject road2 = Enemy("39a", new Vector3(-30f, -1f, -985f));

        road1.GetComponent<EnemyGuard>().walksOnDirt = true;
        road2.GetComponent<EnemyGuard>().walksOnDirt = true;

        Route("Route_ForestRoad_01a", false, 3f, new Vector3[] { V(-29, -3, -1010), V(-30, -1, -985), V(-27, -0.5f, -970) }, "38a", "39a:2");
        Route("Route_FrontCorridor_01a", false, 3f, new Vector3[] { V(-44, 3.2f, -954), V(-25, 3.2f, -954), V(-7, 3.2f, -954) }, "04a");
        Route("Route_Hall_01a", true, 2f, new Vector3[] { V(-31, 3.2f, -949), V(-18, 3.2f, -949), V(-18, 3.2f, -941), V(-31, 3.2f, -941) }, "19a", "21a:2");
        Route("Route_WestCorridor_01a", false, 3f, new Vector3[] { V(-46, 3.2f, -953), V(-46, 3.2f, -941) }, "05a");
        Route("Route_Dungeon_01a", true, 2f, new Vector3[] { V(-28, 3.2f, -935), V(-20, 3.2f, -935), V(-20, 3.2f, -928), V(-28, 3.2f, -928) }, "25a", "26a:2");
        Route("Route_WestRoom_01a", true, 2f, new Vector3[] { V(-39, 3.2f, -932), V(-36, 3.2f, -928), V(-35, 3.2f, -935), V(-40, 3.2f, -936) }, "31a");
        Route("Route_EastRoom_01a", true, 2f, new Vector3[] { V(-9, 3.2f, -927), V(-9, 3.2f, -935), V(-13, 3.2f, -935), V(-13, 3.2f, -927) }, "32a");
        Route("Route_NorthCorridor_01a", false, 3f, new Vector3[] { V(-39, 3.2f, -922), V(-12, 3.2f, -922) }, "36a", "35a:1");
        Route("Route_NorthHall_01a", false, 3f, new Vector3[] { V(-42, 3.2f, -912), V(-8, 3.2f, -912) }, "10a", "15a:1");
        Route("Route_WestYard_01a", false, 3f, new Vector3[] { V(-51.5f, 3.2f, -953), V(-51.5f, 3.2f, -912) }, "06a", "08a:1");

        OutsideSoldiers();
        Talks();
        FillEnemies();
        FillIntelAndHostages(comicWords);
        FillPlayer(player, interaction, cameraRig, sounds);
        FillMission(mission, player, interaction, health, cameraRig);
        BakeNavMesh(missionRoot);
        CheckRoutes();
        SeparateSoldiers();

        EditorUtility.SetDirty(alarm);
        EditorUtility.SetDirty(subtitles);
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Debug.Log("POW mission setup:\n" + string.Join("\n", report));
    }

    static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

    // ---------- Soldiers ----------

    static void PrepareEnemyPrefab()
    {
        GameObject prefab = PrefabUtility.LoadPrefabContents(enemyPrefabPath);
        NavMeshAgent agent = prefab.GetComponent<NavMeshAgent>();
        if (agent == null) agent = prefab.AddComponent<NavMeshAgent>();
        agent.radius = 0.35f;
        agent.height = 1.75f;
        agent.acceleration = 14f;
        agent.stoppingDistance = 0f;
        agent.autoBraking = true;
        EnemyGuard guard = prefab.GetComponent<EnemyGuard>();
        if (guard == null) guard = prefab.AddComponent<EnemyGuard>();
        guard.agent = agent;
        guard.body = prefab.GetComponent<CapsuleCollider>();
        MakeEasier(guard);
        AudioSource voice = prefab.GetComponent<AudioSource>();
        if (voice == null) voice = prefab.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 1f;
        voice.rolloffMode = AudioRolloffMode.Linear;
        voice.minDistance = 2f;
        voice.maxDistance = 22f;
        voice.dopplerLevel = 0f;
        guard.voice = voice;
        AddViewCone(prefab.transform, guard);
        PrefabUtility.SaveAsPrefabAsset(prefab, enemyPrefabPath);
        PrefabUtility.UnloadPrefabContents(prefab);
    }

    // The first version was too hard. Only values that still are the old ones change, so changes by hand stay.
    static void MakeEasier(EnemyGuard guard)
    {
        if (guard.viewAngle == 90f) guard.viewAngle = 70f;
        if (guard.nearDistance == 1.2f) guard.nearDistance = 1f;
        if (guard.alertViewMultiplier == 1.5f) guard.alertViewMultiplier = 1.25f;
        if (guard.noticeTime == 1.2f) guard.noticeTime = 2.2f;
        if (guard.aimTime == 0.9f) guard.aimTime = 1.3f;
        if (guard.shootInterval == 1.6f) guard.shootInterval = 2f;
        if (guard.damage == 20f) guard.damage = 12f;
        if (guard.hitChanceNear == 0.8f) guard.hitChanceNear = 0.5f;
        if (guard.hitChanceFar == 0.3f) guard.hitChanceFar = 0.2f;
        if (alarm == null) return;
        if (alarm.calmDownTime == 15f) alarm.calmDownTime = 10f;
        if (alarm.maxChasers == 4) alarm.maxChasers = 3;
        if (alarm.chaseRange == 35f) alarm.chaseRange = 25f;
    }

    // The shape on the ground that shows what he really sees. His own range and angle drive it.
    static void AddViewCone(Transform soldier, EnemyGuard guard)
    {
        if (soldier.Find("VisionCone") != null) return;

        guard.viewDistance = 8f;
        Transform child = FindOrMake("VisionCone", soldier);
        GuardViewCone cone = Component<GuardViewCone>(child.gameObject);
        cone.guard = guard;
        cone.shape = Component<MeshFilter>(child.gameObject);
        cone.shapeRenderer = Component<MeshRenderer>(child.gameObject);
        cone.shapeRenderer.sharedMaterial = ConeMaterial();
        cone.shapeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        cone.shapeRenderer.receiveShadows = false;
    }

    static Material ConeMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(coneMaterialPath);
        if (material != null) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetColor("_BaseColor", new Color(0f, 0.7f, 1f, 0.2f));
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Cull", 0f);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        AssetDatabase.CreateAsset(material, coneMaterialPath);
        return material;
    }

    // Under the open sky he sees further than in the rooms.
    static bool IsOutdoors(Transform soldier)
    {
        return !Physics.Raycast(soldier.position + Vector3.up * 2f, Vector3.up, 40f, ~0, QueryTriggerInteraction.Ignore);
    }

    static GameObject FindEnemy(string number)
    {
        foreach (EnemyGuard guard in Object.FindObjectsByType<EnemyGuard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (guard.name == "PF_Character_Enemy_" + number) return guard.gameObject;
        }
        return null;
    }

    static GameObject Enemy(string number, Vector3 place)
    {
        GameObject enemy = FindEnemy(number);
        if (enemy != null) return enemy;
        GameObject first = FindEnemy("01a");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(enemyPrefabPath);
        enemy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, first.transform.parent);
        enemy.name = "PF_Character_Enemy_" + number;
        enemy.transform.position = place;
        SetOutdoorView(enemy.GetComponent<EnemyGuard>());
        report.Add("New soldier " + number);
        return enemy;
    }

    // A soldier is "04a", or "39a:2" to start at point 2 of the route.
    static void Route(string name, bool isLoop, float wait, Vector3[] places, params string[] soldiers)
    {
        Transform root = routesRoot.Find(name);
        PatrolRoute route;
        if (root == null)
        {
            root = FindOrMake(name, routesRoot);
            root.position = places[0];
            route = Component<PatrolRoute>(root.gameObject);
            route.isLoop = isLoop;
            route.waitTime = wait;
            for (int i = 0; i < places.Length; i++)
            {
                Transform point = FindOrMake("Point_" + (i + 1).ToString("00") + "a", root);
                point.position = places[i];
                route.points.Add(point);
            }
        }
        route = Component<PatrolRoute>(root.gameObject);

        foreach (string soldier in soldiers)
        {
            string[] parts = soldier.Split(':');
            GameObject enemy = FindEnemy(parts[0]);
            if (enemy == null)
            {
                report.Add("MISSING soldier " + parts[0]);
                continue;
            }
            EnemyGuard guard = enemy.GetComponent<EnemyGuard>();
            if (guard.route == null)
            {
                guard.route = route;
                guard.firstPoint = parts.Length > 1 ? int.Parse(parts[1]) : 0;
            }
            Save(guard);
        }
    }

    static void FillEnemies()
    {
        alarm.guards.Clear();
        foreach (EnemyGuard guard in Object.FindObjectsByType<EnemyGuard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            guard.alarm = alarm;
            MakeEasier(guard);
            Save(guard);
            alarm.guards.Add(guard);

            // The old 2 m view shapes: ViewCone shows the real view now. The first time only, so later changes by hand stay.
            foreach (MeshCollider old in guard.GetComponentsInChildren<MeshCollider>(true))
            {
                if (!old.name.Contains("Blockout_Vision")) continue;
                old.enabled = false;
                if (!old.gameObject.activeSelf) continue;
                old.gameObject.SetActive(false);
                EditorUtility.SetDirty(old.gameObject);
                SetOutdoorView(guard);
            }
        }
        alarm.guards.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        report.Add("Soldiers: " + alarm.guards.Count);
    }

    static void SetOutdoorView(EnemyGuard guard)
    {
        if (guard.viewDistance == outdoorView || !IsOutdoors(guard.transform)) return;
        guard.viewDistance = outdoorView;
        Save(guard);
        report.Add(guard.name + " sees " + outdoorView + " m (outdoors)");
    }

    // Around the castle and in the forest. Each has a way around him: the routes are short and he waits at both ends.
    static void OutsideSoldiers()
    {
        string[] numbers = { "43a", "44a", "45a", "46a", "47a", "48a", "49a" };
        Vector3[] places = { V(-44, -4, -1085), V(-40, -4, -1050), V(-14, -4, -1075), V(-64, -4, -1070), V(-64, -2, -1000), V(4, 0, -972), V(-54, 0, -966) };
        for (int i = 0; i < numbers.Length; i++)
        {
            places[i] = OnGround(places[i]);
            bool isNew = FindEnemy(numbers[i]) == null;
            EnemyGuard guard = Enemy(numbers[i], places[i]).GetComponent<EnemyGuard>();
            if (!isNew) continue;
            guard.walksOnDirt = true;
            guard.viewDistance = outdoorView;
            Save(guard);
        }
        Route("Route_ForestPath_01a", false, 5f, new Vector3[] { places[0], places[1] }, "43a", "44a:1");
        Route("Route_ForestEast_01a", false, 6f, new Vector3[] { places[2], OnGround(V(-10, -4, -1050)) }, "45a");
        Route("Route_ForestWest_01a", false, 6f, new Vector3[] { places[3], OnGround(V(-60, -4, -1045)) }, "46a");
        Route("Route_Cottage_01a", false, 6f, new Vector3[] { places[4], OnGround(V(-62, -2, -975)) }, "47a");
        Route("Route_CastleEast_01a", false, 6f, new Vector3[] { places[5], OnGround(V(-8, 0, -972)) }, "48a");
        Route("Route_CastleWest_01a", false, 6f, new Vector3[] { places[6], OnGround(V(-42, 0, -966)) }, "49a");
    }

    // The lowest thing under the open sky there: the ground, not the top of a tree.
    static Vector3 OnGround(Vector3 place)
    {
        float height = Mathf.Infinity;
        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(place.x, 60f, place.z), Vector3.down, 100f, ~0, QueryTriggerInteraction.Ignore)) height = Mathf.Min(height, hit.point.y);
        if (height < Mathf.Infinity) place.y = height;
        return place;
    }

    // ---------- What the soldiers say ----------

    static void Talks()
    {
        Talk("Talk_Gate_01a", new string[] { "01a", "02a" },
            new string[] { "0Duydun mu? Gece ormana bir uçak düşmüş.", "1Düşmüş mü, düşürülmüş mü?", "0Bilmem. Ama albay nöbetçi sayısını ikiye katladı." },
            new string[] { "1Ayaklarım dondu.", "0Söylenme. İçeridekiler daha beter durumda.", "1Bilim insanları mı? Onların hiç olmazsa sobası var." });
        Talk("Talk_Hall_01a", new string[] { "19a", "20a" },
            new string[] { "0Zindanın kapısı kilitli mi?", "1Kilitli. Oraya artık buradan geçilmiyor.", "0Tavandan da geçecek halleri yok ya." },
            new string[] { "1Alarm çalarsa ne yapıyoruz?", "0Önce belgeler yakılacak. Sonra esirler. Tek tek.", "1İki dakikada mı?", "0Emir böyle." });
        Talk("Talk_Dungeon_01a", new string[] { "25a", "29a" },
            new string[] { "0Yaşlı profesör yine çalışmayı reddetmiş.", "1O olmadan bomba bitmez.", "0Biterse de biz bitmiş oluruz." },
            new string[] { "1Duvarda çentikler gördüm. Gün sayıyorlar.", "0Saysınlar. Buradan çıkan olmadı." });
        Talk("Talk_NorthCorridor_01a", new string[] { "36a", "35a" },
            new string[] { "0Senin tarafta bir şey var mı?", "1Fareler var. Bir de senin ayak seslerin.", "0İyi. Böyle kalsın." },
            new string[] { "1Doğu koridorda neden nöbetçi yok?", "0Adam yetmiyor. Kimseye söyleme." });
        Talk("Talk_NorthHall_01a", new string[] { "10a", "12a" },
            new string[] { "0Planlar hâlâ masaların üstünde duruyor.", "1Sabah Berlin'e gidecekler.", "0Sabaha kadar gözünü ayırma." },
            new string[] { "1Sen hiç casus gördün mü?", "0Görseydim casus olmazdı." });
        Talk("Talk_WestYard_01a", new string[] { "06a", "08a" },
            new string[] { "0Ormandan ses geldi sanki.", "1Rüzgârdır.", "0Rüzgâr ıslık çalmaz." },
            new string[] { "1Projektörler yine takılıyor.", "0Karanlıkta kalırsak bağır, yeter." });
        Talk("Talk_ForestPath_01a", new string[] { "43a", "44a" },
            new string[] { "0Yoldan ayrılma, orman karanlık.", "1Uçak bu tarafa mı düştü?", "0Kuyruğu düşmüş. Gerisini arıyorlar." },
            new string[] { "1Kaç saattir yürüyoruz?", "0Sayma. Sayınca uzuyor." });
        Talk("Talk_ForestRoad_01a", new string[] { "38a", "39a" },
            new string[] { "0Paraşüt gördüğünü söyleyen var.", "1Bu havada mı? Kartaldır o.", "0Kartal smokin giymez." },
            new string[] { "1Yanık kulübeye baktın mı?", "0Orada bir şey yok. Dönüp duruyoruz işte." });
    }

    // The first letter of a line is the number of the soldier who says it.
    static void Talk(string name, string[] soldiers, params string[][] talks)
    {
        Transform root = talksRoot.Find(name);
        bool isNew = root == null;
        if (isNew) root = FindOrMake(name, talksRoot);
        GuardConversation conversation = Component<GuardConversation>(root.gameObject);
        conversation.subtitles = subtitles;
        conversation.alarm = alarm;
        if (isNew)
        {
            foreach (string soldier in soldiers)
            {
                GameObject enemy = FindEnemy(soldier);
                if (enemy == null) report.Add("MISSING soldier " + soldier + " for " + name);
                else conversation.guards.Add(enemy.GetComponent<EnemyGuard>());
                conversation.speakerNames.Add("Asker");
            }
            foreach (string[] lines in talks)
            {
                GuardTalk talk = new GuardTalk();
                foreach (string text in lines)
                {
                    GuardLine line = new GuardLine();
                    line.guard = text[0] - '0';
                    line.text = text.Substring(1);
                    talk.lines.Add(line);
                }
                conversation.talks.Add(talk);
            }
        }
        EditorUtility.SetDirty(conversation);
    }

    // ---------- Intel, hostages, player, mission ----------

    static void FillIntelAndHostages(ComicWords comicWords)
    {
        alarm.documents.Clear();
        alarm.hostages.Clear();
        foreach (Collider shape in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (shape.name.Contains("ValuableInfo"))
            {
                IntelItem item = Component<IntelItem>(shape.gameObject);
                item.visual = shape.gameObject;
                item.comicWords = comicWords;
                item.body = shape;
                alarm.documents.Add(item);
                Save(item);
            }
            else if (shape.name.Contains("Blockout_Hostage"))
            {
                Hostage hostage = Component<Hostage>(shape.gameObject);
                if (hostage.visual == null) hostage.visual = shape.gameObject; // a model that was put there stays
                hostage.body = shape;
                hostage.comicWords = comicWords;
                alarm.hostages.Add(hostage);
                Save(hostage);
            }
        }
        alarm.documents.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        alarm.hostages.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        report.Add("Documents: " + alarm.documents.Count + ", hostages: " + alarm.hostages.Count);
    }

    static void FillPlayer(PlayerController player, PlayerInteraction interaction, ThirdPersonCamera cameraRig, GameAudio sounds)
    {
        PlayerPickUp pickUp = Component<PlayerPickUp>(player.gameObject);
        pickUp.player = player;
        pickUp.interaction = interaction;
        pickUp.viewCamera = interaction.viewCamera;
        pickUp.alarm = alarm;
        pickUp.sounds = sounds;
        pickUp.dropPoints.Clear();
        foreach (Collider shape in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (shape.name.Contains("DropPoint")) pickUp.dropPoints.Add(shape.transform);
        }
        pickUp.dropPoints.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

        if (pickUp.carryPoint == null)
        {
            // On the highest spine bone, so it moves with every clip. It lies along the left shoulder; the camera is on the right.
            Transform bone = player.transform;
            foreach (Transform child in player.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.EndsWith("Spine2") || child.name.EndsWith("UpperChest")) bone = child;
            }
            Transform point = FindOrMake("CarryPoint", bone);
            point.position = player.transform.TransformPoint(new Vector3(-0.42f, 1.62f, 0f));
            point.rotation = player.transform.rotation * Quaternion.Euler(90f, 0f, 0f);
            pickUp.carryPoint = point;
            report.Add("CarryPoint on " + bone.name);
        }
        Save(pickUp);

        PauseMenu pause = Object.FindFirstObjectByType<PauseMenu>(FindObjectsInactive.Include);
        if (pause != null && !pause.turnOffWhilePaused.Contains(pickUp))
        {
            pause.turnOffWhilePaused.Add(pickUp);
            EditorUtility.SetDirty(pause);
        }
    }

    static void FillMission(MissionManager mission, PlayerController player, PlayerInteraction interaction, PlayerHealth health, ThirdPersonCamera cameraRig)
    {
        mission.player = player;
        mission.interaction = interaction;
        mission.health = health;
        mission.pickUp = player.GetComponent<PlayerPickUp>();
        mission.alarm = alarm;
        mission.cameraRig = cameraRig;
        mission.skydive = Object.FindFirstObjectByType<SkydiveIntro>(FindObjectsInactive.Include);
        mission.subtitles = subtitles;
        mission.gates.Clear();
        mission.gates.AddRange(Object.FindObjectsByType<LockedGate>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        report.Add("Gates: " + mission.gates.Count);
        if (mission.restartPoint == null)
        {
            mission.restartPoint = FindOrMake("RestartPoint", mission.transform);
            mission.restartPoint.position = V(-18.15f, 3.25f, -963.7f); // SM_Blockout_CheckPoint_01a, at the castle entrance
        }
        FillForestRestart(mission);
        EditorUtility.SetDirty(mission);
    }

    /// <summary>Where Bond starts again before he has reached the castle, and the line that counts as "at the castle".</summary>
    public static void FillForestRestart(MissionManager mission)
    {
        if (mission.forestRestartPoint == null && mission.skydive != null && mission.skydive.landingPoint != null)
        {
            Transform landing = mission.skydive.landingPoint;
            mission.forestRestartPoint = FindOrMake("RestartPoint_Forest", mission.transform);
            mission.forestRestartPoint.SetPositionAndRotation(landing.position + Vector3.up * 0.1f, Quaternion.Euler(0f, landing.eulerAngles.y, 0f));
        }
        if (mission.castleLine == null)
        {
            // Just outside the entrance; the whole castle is on the +Z side of it, so every way in crosses it.
            mission.castleLine = FindOrMake("CastleLine", mission.transform);
            mission.castleLine.SetPositionAndRotation(V(-18f, 3.25f, -970f), Quaternion.identity);
        }
        EditorUtility.SetDirty(mission);
    }

    static GameObject FindAlarmLights()
    {
        foreach (Transform child in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (child.name.Contains("AlarmLights")) return child.gameObject;
        }
        return null;
    }

    // ---------- NavMesh ----------

    static void BakeNavMesh(Transform missionRoot)
    {
        // An existing volume stays as it is in the scene.
        bool isNew = missionRoot.Find("NavMeshSurface") == null;
        Transform root = FindOrMake("NavMeshSurface", missionRoot);
        NavMeshSurface surface = Component<NavMeshSurface>(root.gameObject);
        if (isNew)
        {
            root.position = V(-25f, 5f, -949f);
            surface.center = Vector3.zero;
            surface.size = V(94f, 24f, 162f);
        }
        surface.collectObjects = CollectObjects.Volume;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        surface.navMeshData.name = Path.GetFileNameWithoutExtension(navMeshPath);

        NavMeshData old = AssetDatabase.LoadAssetAtPath<NavMeshData>(navMeshPath);
        if (old == null)
        {
            AssetDatabase.CreateAsset(surface.navMeshData, navMeshPath);
        }
        else
        {
            EditorUtility.CopySerialized(surface.navMeshData, old);
            surface.RemoveData();
            surface.navMeshData = old;
            surface.AddData();
            EditorUtility.SetDirty(old);
        }
        AssetDatabase.SaveAssets();
        EditorUtility.SetDirty(surface);
        report.Add("NavMesh: " + new FileInfo(navMeshPath).Length / 1024 + " KB");
    }

    // Every leg of every route must be walkable, and without a long way round (a locked gate).
    static void CheckRoutes()
    {
        foreach (PatrolRoute route in Object.FindObjectsByType<PatrolRoute>(FindObjectsSortMode.None))
        {
            for (int i = 0; i < route.points.Count; i++)
            {
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(route.points[i].position, out hit, 2f, NavMesh.AllAreas))
                {
                    report.Add("BAD " + route.name + " point " + (i + 1) + ": no floor to walk on");
                    continue;
                }
                route.points[i].position = hit.position;
                EditorUtility.SetDirty(route.points[i]);
            }
            for (int i = 0; i < route.points.Count; i++)
            {
                if (i == route.points.Count - 1 && !route.isLoop) continue;
                Vector3 from = route.points[i].position;
                Vector3 to = route.points[(i + 1) % route.points.Count].position;
                NavMeshPath path = new NavMeshPath();
                NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path);
                float length = 0f;
                for (int c = 1; c < path.corners.Length; c++) length += Vector3.Distance(path.corners[c - 1], path.corners[c]);
                if (path.status != NavMeshPathStatus.PathComplete || length > Vector3.Distance(from, to) * 1.6f + 3f)
                {
                    report.Add("BAD " + route.name + " leg " + (i + 1) + ": " + path.status + ", " + length.ToString("F0") + " m");
                }
            }
        }
        CheckHostages();
        foreach (EnemyGuard guard in alarm.guards)
        {
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(guard.transform.position, out hit, 1f, NavMesh.AllAreas)) report.Add("BAD " + guard.name + ": stands off the NavMesh");
        }
    }

    // Two soldiers on one spot: the one with a route starts at his first point instead.
    static void SeparateSoldiers()
    {
        foreach (EnemyGuard guard in alarm.guards)
        {
            foreach (EnemyGuard other in alarm.guards)
            {
                if (other == guard || Vector3.Distance(guard.transform.position, other.transform.position) > 0.8f) continue;
                if (guard.route == null)
                {
                    if (other.route == null) report.Add("BAD " + guard.name + " and " + other.name + " stand on the same spot");
                    continue;
                }
                guard.transform.position = guard.route.points[guard.firstPoint].position;
                Save(guard.transform);
                report.Add(guard.name + " moved away from " + other.name);
            }
        }
    }

    // How far is the walk with each hostage to the nearest drop point?
    static void CheckHostages()
    {
        List<Transform> drops = Object.FindFirstObjectByType<PlayerPickUp>(FindObjectsInactive.Include).dropPoints;
        foreach (Hostage hostage in alarm.hostages)
        {
            float best = Mathf.Infinity;
            string bestName = "";
            foreach (Transform drop in drops)
            {
                NavMeshHit from, to;
                NavMeshPath path = new NavMeshPath();
                Vector3 feet = hostage.transform.position + Vector3.down * hostage.middleHeight;
                if (!NavMesh.SamplePosition(feet, out from, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(drop.position + Vector3.up * 0.6f, out to, 1.5f, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                float length = 0f;
                for (int c = 1; c < path.corners.Length; c++) length += Vector3.Distance(path.corners[c - 1], path.corners[c]);
                if (length >= best) continue;
                best = length;
                bestName = drop.name;
            }
            report.Add((bestName == "" ? "BAD " : "") + hostage.name + ": " + (bestName == "" ? "no way out on foot" : best.ToString("F0") + " m to " + bestName));
        }
    }

    // ---------- Helpers ----------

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
