using System.Collections.Generic;
using UnityEngine;

public enum TruckState
{
    Off,
    Waiting,
    Loading,
    Leaving,
    Gone
}

/// <summary>
/// The time limit of the whole mission. A truck stands in front of the castle. Two soldiers (TruckCarrier) carry hostages and
/// documents out of the castle and put them behind it, one by one. Bond can take them back from there while nobody has seen him.
/// When the time is over the truck drives away with all that is left in a short scene. Then the mission is lost, but Bond
/// can still extract himself (MissionManager). MissionManager starts it and starts it again.
/// Every reference is assigned in the Inspector.
/// </summary>
public class PrisonTruck : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Sahnedeki AlarmSystem. Rehineler ve belgeler onun listelerinden gelir.")]
    public AlarmSystem alarm;
    [Tooltip("Main Camera'daki Third Person Camera.")]
    public ThirdPersonCamera cameraRig;
    [Tooltip("Kamyonun kendisi. Önü mavi ok (Z).")]
    public Transform truck;
    [Tooltip("Rehinelerin beklediği yerler, kamyonun hemen arkasında (kasa kapalı). Sırası AlarmSystem > Hostages ile aynı.")]
    public List<Transform> hostageSlots = new List<Transform>();
    [Tooltip("Belgelerin durduğu yerler, arka kapağın dibinde. Sırası AlarmSystem > Documents ile aynı.")]
    public List<Transform> documentSlots = new List<Transform>();
    [Tooltip("Taşıyan askerlerin geldiği yer: rehinelerin durduğu yerlerin hemen arkası.")]
    public Transform unloadPlace;
    [Tooltip("Kaleden kamyona taşıyan askerler.")]
    public List<TruckCarrier> carriers = new List<TruckCarrier>();
    [Tooltip("Kamyonun giderken geçtiği noktalar, sırayla.")]
    public List<Transform> route = new List<Transform>();
    [Tooltip("Ara sahnede kameranın durduğu yer. Kamera kamyonu takip ederek döner.")]
    public Transform cameraPlace;
    [Tooltip("Kamyondaki 3D Audio Source, Output'u mixer'ın Effects grubu. Boşsa kamyon sessiz.")]
    public AudioSource engine;
    [Tooltip("Çalışıp giden kamyonun sesi. Boşsa kamyon sessiz.")]
    public AudioClip engineSound;
    [Range(0f, 1f)] public float engineVolume = 0.9f;
    [Tooltip("Ara sahnede kapanan scriptler: Player Controller, Player Interaction.")]
    public List<MonoBehaviour> turnOffInScene = new List<MonoBehaviour>();

    [Header("Time (saniye)")]
    [Tooltip("Görevin süresi. Bond yere inince (ya da yeniden başlayınca) başlar. 600 = 10 dakika.")]
    public float timeLimit = 600f;
    [Tooltip("Askerler taşımaya bu kadar saniye sonra başlar.")]
    public float loadDelay = 60f;

    [Header("Scene")]
    [Tooltip("Motor çalıştıktan kaç saniye sonra hareket eder.")]
    public float startTime = 1.8f;
    [Tooltip("Ara sahnenin süresi (saniye).")]
    public float sceneTime = 8f;
    public float driveSpeed = 5f;
    public float driveAcceleration = 3f;
    [Tooltip("Dönme hızı (derece/saniye).")]
    public float turnSpeed = 60f;
    [Tooltip("Yola bu kadar yakın duran askerler ara sahnede görünmez (metre).")]
    public float clearDistance = 2.2f;

    [Header("Look")]
    public string timeText = "The truck leaves in";
    public string sceneText = "THE TRUCK IS LEAVING";
    [Tooltip("Bundan az saniye kalınca süre kırmızı olur.")]
    public float redTime = 60f;

    [Header("State (oyun sırasında izlemek için)")]
    public TruckState state = TruckState.Off;
    public float timeLeft;
    [Tooltip("Açık: süre durur. Codec Screen, M ile konuşurken açar.")]
    public bool isTimeStopped;
    public int loaded;

    private Vector3 homePosition;
    private Quaternion homeRotation;
    private float sceneTimer;
    private float speed;
    private int routeIndex;
    private List<MonoBehaviour> turnedOff = new List<MonoBehaviour>();
    private List<GameObject> hidden = new List<GameObject>();
    private GUIStyle style;

    private void Awake()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (alarm == null || cameraRig == null || truck == null || hostageSlots.Count == 0 || documentSlots.Count == 0 || cameraPlace == null || unloadPlace == null
            || hostageSlots.Contains(null) || documentSlots.Contains(null) || route.Contains(null))
        {
            Debug.LogWarning("PrisonTruck: Alarm, Camera Rig, Truck, Hostage Slots, Document Slots, Route, Unload Place ve Camera Place Inspector'dan atanmalı, listelerde boş satır olmamalı. Süre sınırı çalışmaz.", this);
            enabled = false;
            return;
        }
        if (carriers.Count == 0 || carriers.Contains(null)) Debug.LogWarning("PrisonTruck: Carriers listesi boş ya da içinde boş satır var, kamyona kimse bir şey taşımaz.", this);
        if (route.Count == 0) Debug.LogWarning("PrisonTruck: Route boş, kamyon dümdüz gider.", this);
        if (engine == null || engineSound == null) Debug.LogWarning("PrisonTruck: Engine ya da Engine Sound boş, kamyon sessiz gider.", this);
        if (turnOffInScene.Count == 0) Debug.LogWarning("PrisonTruck: Turn Off In Scene boş, Bond ara sahnede de hareket eder.", this);
        homePosition = truck.position;
        homeRotation = truck.rotation;
    }

    private void OnDisable()
    {
        if (state == TruckState.Leaving) EndScene();
    }

    /// <summary>The whole time again and the truck empty at its place. MissionManager calls it after it has reset the hostages and documents.</summary>
    public void Begin()
    {
        if (!enabled) return;
        truck.SetPositionAndRotation(homePosition, homeRotation);
        truck.gameObject.SetActive(true);
        timeLeft = timeLimit;
        loaded = 0;
        foreach (TruckCarrier carrier in carriers)
        {
            if (carrier != null) carrier.ResetCarrier();
        }
        state = TruckState.Waiting;
    }

    private void Update()
    {
        if (state == TruckState.Leaving)
        {
            Drive();
            return;
        }
        if (!alarm.isRunning || (state != TruckState.Waiting && state != TruckState.Loading)) return;

        if (!isTimeStopped) timeLeft = Mathf.Max(0f, timeLeft - Time.deltaTime);
        if (state == TruckState.Waiting && timeLeft <= timeLimit - loadDelay) state = TruckState.Loading;
        if (timeLeft <= 0f) StartScene();
    }

    // ---------- Loading ----------

    /// <summary>The two soldiers carry now.</summary>
    public bool IsLoading
    {
        get { return state == TruckState.Loading; }
    }

    public bool CanLoad(Hostage hostage)
    {
        return hostage != null && !hostage.isThing && hostage.state == HostageState.Captive && !hostage.isOnTruck && !hostage.isWithGuard;
    }

    public bool CanLoad(IntelItem document)
    {
        return document != null && document.state == IntelState.Waiting && !document.isOnTruck && !document.isWithGuard;
    }

    /// <summary>One of the soldiers is already on his way to it.</summary>
    public bool IsTaken(Component target)
    {
        return carriers.Exists(carrier => carrier != null && !carrier.guard.IsDown && carrier.HasTarget(target));
    }

    public void Load(Hostage hostage)
    {
        hostage.PutOnTruck(HostageSlot(hostage));
        loaded++;
    }

    public void Load(IntelItem document)
    {
        document.PutOnTruck(DocumentSlot(document));
        loaded++;
    }

    private Transform HostageSlot(Hostage hostage)
    {
        return hostageSlots[alarm.hostages.IndexOf(hostage) % hostageSlots.Count];
    }

    private Transform DocumentSlot(IntelItem document)
    {
        return documentSlots[alarm.documents.IndexOf(document) % documentSlots.Count];
    }

    // ---------- The scene ----------

    private void StartScene()
    {
        // All the rest gets on at once, out of sight. Who is on Bond's shoulder or at a drop point stays with him.
        foreach (Hostage hostage in alarm.hostages) if (hostage != null && hostage.state == HostageState.Captive) hostage.TakeAway();
        foreach (IntelItem document in alarm.documents) if (document != null && document.state == IntelState.Waiting) document.TakeAway();

        state = TruckState.Leaving;
        sceneTimer = 0f;
        speed = 0f;
        routeIndex = 0;
        alarm.isRunning = false; // the soldiers stand still, so nobody shoots Bond meanwhile
        ClearTheWay();
        turnedOff.Clear();
        foreach (MonoBehaviour script in turnOffInScene)
        {
            if (script == null || !script.enabled) continue;
            turnedOff.Add(script);
            script.enabled = false;
        }
        if (engine != null && engineSound != null)
        {
            engine.clip = engineSound;
            engine.volume = engineVolume * (alarm.sounds != null ? alarm.sounds.masterVolume : 1f);
            engine.Play();
        }
        AimCamera();
    }

    private void Drive()
    {
        sceneTimer += Time.deltaTime;
        if (sceneTimer > startTime)
        {
            speed = Mathf.MoveTowards(speed, driveSpeed, driveAcceleration * Time.deltaTime);
            if (routeIndex < route.Count)
            {
                Vector3 way = route[routeIndex].position - truck.position;
                if (way.magnitude < 2.5f) routeIndex++;
                else truck.rotation = Quaternion.RotateTowards(truck.rotation, Quaternion.LookRotation(way), turnSpeed * Mathf.Clamp01(speed / 3f) * Time.deltaTime);
            }
            truck.position += truck.forward * (speed * Time.deltaTime);
        }
        AimCamera();
        if (sceneTimer >= sceneTime) EndScene();
    }

    // Nobody stands in the way of the truck while the picture is on it.
    private void ClearTheWay()
    {
        hidden.Clear();
        foreach (EnemyGuard guard in alarm.guards)
        {
            if (guard == null || !guard.gameObject.activeSelf || !IsInTheWay(guard.transform.position)) continue;
            hidden.Add(guard.gameObject);
            guard.gameObject.SetActive(false);
        }
    }

    private bool IsInTheWay(Vector3 place)
    {
        Vector3 from = truck.position;
        foreach (Transform point in route)
        {
            Vector3 way = point.position - from;
            float along = Mathf.Clamp01(Vector3.Dot(place - from, way) / Mathf.Max(0.01f, way.sqrMagnitude));
            if (Vector3.Distance(place, from + way * along) < clearDistance) return true;
            from = point.position;
        }
        return false;
    }

    private void AimCamera()
    {
        cameraRig.shotAmount = 1f;
        cameraRig.shotPosition = cameraPlace.position;
        cameraRig.shotRotation = Quaternion.LookRotation(truck.position + Vector3.up * 1.5f - cameraPlace.position);
    }

    private void EndScene()
    {
        state = TruckState.Gone;
        foreach (GameObject guard in hidden)
        {
            if (guard != null) guard.SetActive(true);
        }
        hidden.Clear();
        if (engine != null) engine.Stop();
        truck.gameObject.SetActive(false);
        cameraRig.shotAmount = 0f;
        foreach (MonoBehaviour script in turnedOff)
        {
            if (script != null) script.enabled = true;
        }
        turnedOff.Clear();
        alarm.isRunning = true;
    }

    // ---------- Texts ----------

    private void OnGUI()
    {
        bool isScene = state == TruckState.Leaving;
        bool isCounting = alarm.isRunning && (state == TruckState.Waiting || state == TruckState.Loading);
        if (!isScene && !isCounting) return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.fontStyle = FontStyle.Bold;
        }
        if (isScene)
        {
            // Two black bars like in the cinema.
            float bar = Screen.height * 0.11f;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, bar), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, Screen.height - bar, Screen.width, bar), Texture2D.whiteTexture);
            GUI.color = Color.white;
            DrawText(new Rect(0f, Screen.height - bar, Screen.width, bar), sceneText, 28, Color.white, TextAnchor.MiddleCenter);
            return;
        }
        int seconds = Mathf.CeilToInt(timeLeft);
        string text = timeText + "  " + seconds / 60 + ":" + (seconds % 60).ToString("00");
        DrawText(new Rect(Screen.width - 430f, 76f, 400f, 34f), text, 18, timeLeft < redTime ? new Color(1f, 0.25f, 0.2f, 1f) : Color.white, TextAnchor.UpperRight);
    }

    private void DrawText(Rect rect, string text, int size, Color color, TextAnchor anchor)
    {
        style.alignment = anchor;
        style.fontSize = size;
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
        style.normal.textColor = color;
        GUI.Label(rect, text, style);
    }
}
