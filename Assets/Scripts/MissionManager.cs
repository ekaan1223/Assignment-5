using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum MissionState
{
    NotStarted,
    Running,
    Failed,
    Complete
}

/// <summary>
/// The mission: reach the castle, take the intel, rescue the prisoners. It starts when Bond has landed.
/// No health left (DeathScreen) or all hostages dead: it fails and starts again at the castle entrance, not in the plane.
/// Before Bond has reached the castle it starts again where he landed.
/// Bond gathers hostages at the drop points and calls the rope for each of them (PlayerPickUp). The mission is complete when
/// he has extracted at least one and the typewriter (Hostage, Is Thing; it counts as intel) and then extracts himself: fully with all hostages and all documents, else partly. When the time is over and
/// the truck has left (PrisonTruck) he can still extract himself, but the mission has failed.
/// Every reference is assigned in the Inspector.
/// </summary>
public class MissionManager : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public PlayerController player;
    public PlayerInteraction interaction;
    public PlayerHealth health;
    public PlayerPickUp pickUp;
    [Tooltip("Player'daki Bond Weapons. Boşsa yeniden başlayınca susturucu yenilenmez.")]
    public BondWeapons weapons;
    public AlarmSystem alarm;
    [Tooltip("Main Camera'daki Third Person Camera.")]
    public ThirdPersonCamera cameraRig;
    [Tooltip("Boşsa görev oyun başlar başlamaz başlar.")]
    public SkydiveIntro skydive;
    public SubtitleScreen subtitles;
    [Tooltip("Bond ölünce açılan ekran. Boşsa eski yazılı ekran çıkar.")]
    public DeathScreen deathScreen;
    [Tooltip("Görev başarısız olunca açılan ekran (kansız Death Screen, kendi sesleriyle). Boşsa sade ekran çıkar.")]
    public DeathScreen failScreen;
    [Tooltip("Bond bir kısmını kurtarıp çıkınca açılan ekran. Boşsa sade ekran çıkar.")]
    public DeathScreen partialScreen;
    [Tooltip("Bond bütün rehineleri ve belgeleri alıp çıkınca açılan ekran. Boşsa sade ekran çıkar.")]
    public DeathScreen completeScreen;
    [Tooltip("Görevin süresi ve kamyon. Boşsa süre sınırı yok.")]
    public PrisonTruck truck;
    [Tooltip("Kaleye ulaştıktan sonra kaybedince buradan başlar (kalenin girişi).")]
    public Transform restartPoint;
    [Tooltip("Kaleye ulaşmadan kaybedince buradan başlar (iniş yeri).")]
    public Transform forestRestartPoint;
    [Tooltip("Kale çizgisi: mavi oku (Z) kaleye bakar. Bond bu çizgiyi geçince kaleye ulaşmış sayılır.")]
    public Transform castleLine;
    [Tooltip("Yeniden başlayınca tekrar kapanan kapılar. Bond aldığı anahtarı kaybetmez.")]
    public List<LockedGate> gates = new List<LockedGate>();

    [Header("Keys")]
    public Key continueKey = Key.Enter;

    [Header("Texts")]
    public string objectiveText = "REACH THE CASTLE. GET THE INTEL. RESCUE THE PRISONERS.";
    [Tooltip("Hedef yazısı inişten sonra bu kadar saniye görünür.")]
    public float objectiveTime = 10f;
    public string completeTitle = "MISSION COMPLETE";
    public string partialTitle = "MISSION PARTLY COMPLETE";
    public string deadTitle = "BOND IS DOWN";
    public string failedTitle = "MISSION FAILED";
    [Tooltip("Kamyon gittikten sonraki hedef.")]
    public string truckGoneText = "THE TRUCK IS GONE. GO TO AN EXIT AND EXTRACT YOURSELF.";
    public string hostagesDeadTitle = "ALL HOSTAGES ARE DEAD";
    public string restartHint = "ENTER to try again from the castle entrance";
    public string forestRestartHint = "ENTER to try again from the landing place";
    public string playAgainHint = "ENTER to play again";
    [Tooltip("Kurtarılacak rehine kalmayınca çıkan hedef.")]
    public string leaveText = "NOBODY IS LEFT TO RESCUE. GO TO AN EXIT AND EXTRACT YOURSELF.";
    public string hostagesText = "Hostages rescued";
    public string intelText = "Intel collected";
    [Tooltip("Daktilo çıkarılana kadar sayıların altında durur. {0} yerine adı gelir.")]
    public string thingText = "Still to extract:  {0}";

    [Header("Bond dies")]
    [Tooltip("Ölünce kan ekranı bu kadar saniye sonra iner. O zamana kadar ölme animasyonu görünür.")]
    public float deathTime = 2.3f;
    [Tooltip("Havada ölürse yere düşme hızlanması (metre/saniye²).")]
    public float deathGravity = 20f;

    [Header("Look")]
    public int titleFontSize = 52;
    public int textFontSize = 24;
    public Color completeColor = new Color(1f, 0.85f, 0.1f, 1f);
    public Color failColor = new Color(1f, 0.2f, 0.15f, 1f);
    public Color backgroundColor = new Color(0f, 0f, 0f, 0.75f);

    [Header("State (oyun sırasında izlemek için)")]
    public MissionState state = MissionState.NotStarted;
    public bool reachedCastle;
    public int hostagesRescued;
    public int hostagesAlive;
    public int intelCollected;
    public int intelLeft;

    private float objectiveLeft;
    private float deathLeft;
    private float deathFallSpeed;
    private string title = "";
    private GUIStyle textStyle;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (player == null || interaction == null || health == null || pickUp == null || alarm == null || cameraRig == null || restartPoint == null)
        {
            Debug.LogWarning("MissionManager: References altındaki alanlar Inspector'dan atanmalı. Görev başlamaz.", this);
            enabled = false;
            return;
        }
        if (skydive == null) Debug.LogWarning("MissionManager: Skydive boş, görev hemen başlar.", this);
        if (subtitles == null) Debug.LogWarning("MissionManager: Subtitles boş.", this);
        if (deathScreen == null) Debug.LogWarning("MissionManager: Death Screen boş, Bond ölünce sade ekran çıkar.", this);
        if (failScreen == null) Debug.LogWarning("MissionManager: Fail Screen boş, görev başarısız olunca sade ekran çıkar.", this);
        if (partialScreen == null || completeScreen == null) Debug.LogWarning("MissionManager: Partial Screen ya da Complete Screen boş, görev bitince sade ekran çıkar.", this);
        if (truck == null) Debug.LogWarning("MissionManager: Truck boş, görevin süre sınırı yok.", this);
        if (weapons == null) Debug.LogWarning("MissionManager: Weapons boş, yeniden başlayınca susturucu yenilenmez.", this);
        if (forestRestartPoint == null || castleLine == null)
        {
            Debug.LogWarning("MissionManager: Forest Restart Point ya da Castle Line boş, Bond hep kale girişinde yeniden başlar.", this);
            reachedCastle = true;
        }
    }

    private void Update()
    {
        Count();

        if (state == MissionState.NotStarted)
        {
            if (skydive == null || skydive.state == SkydiveState.Landed) StartMission();
            return;
        }

        if (state == MissionState.Running)
        {
            objectiveLeft = Mathf.Max(0f, objectiveLeft - Time.deltaTime);
            if (!reachedCastle) reachedCastle = Vector3.Dot(player.transform.position - castleLine.position, castleLine.forward) > 0f;
            pickUp.canLeaveAlone = IsTruckGone;
            if (health.isDead) End(MissionState.Failed, deadTitle);
            else if (pickUp.wantsToLeave) End(IsTruckGone ? MissionState.Failed : MissionState.Complete, IsTruckGone ? failedTitle : IsAllDone ? completeTitle : partialTitle);
            else if (hostagesAlive == 0 && hostagesRescued == 0 && !IsTruckGone && !IsTruckLeaving) End(MissionState.Failed, hostagesDeadTitle);
            return;
        }

        if (state == MissionState.Failed && deathLeft > 0f)
        {
            // The dying clip first. In the air he drops to the ground meanwhile.
            deathLeft -= Time.deltaTime;
            deathFallSpeed = player.controller.isGrounded ? 2f : deathFallSpeed + deathGravity * Time.deltaTime;
            player.controller.Move(Vector3.down * deathFallSpeed * Time.deltaTime);
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || AudioListener.pause) return;
        bool goesOn = EndScreen != null ? EndScreen.Ask() : keyboard[continueKey].wasPressedThisFrame;
        if (!goesOn) return;
        if (state == MissionState.Failed) Restart();
        else SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private bool IsTruckGone
    {
        get { return truck != null && truck.state == TruckState.Gone; }
    }

    // The scene in which it takes the rest away: Bond can still go to an exit after it, so the mission does not end yet.
    private bool IsTruckLeaving
    {
        get { return truck != null && truck.state == TruckState.Leaving; }
    }

    private bool IsAllDone
    {
        get { return hostagesRescued == HostageCount && intelCollected == IntelCount; }
    }

    private int HostageCount
    {
        get { return alarm.hostages.FindAll(hostage => hostage == null || !hostage.isThing).Count; }
    }

    // The documents and the typewriter.
    private int IntelCount
    {
        get { return alarm.documents.Count + alarm.hostages.Count - HostageCount; }
    }

    private DeathScreen EndScreen
    {
        get
        {
            if (state == MissionState.Complete) return IsAllDone ? completeScreen : partialScreen;
            return state != MissionState.Failed ? null : health.isDead ? deathScreen : failScreen;
        }
    }

    private void Count()
    {
        hostagesRescued = 0;
        hostagesAlive = 0;
        intelCollected = 0;
        intelLeft = 0;
        foreach (Hostage hostage in alarm.hostages)
        {
            if (hostage == null) continue;
            if (hostage.isThing)
            {
                if (hostage.state == HostageState.Rescued) intelCollected++;
                else if (hostage.state != HostageState.TakenAway) intelLeft++;
                continue;
            }
            if (hostage.state == HostageState.Rescued) hostagesRescued++;
            else if (hostage.state != HostageState.Dead && hostage.state != HostageState.TakenAway) hostagesAlive++;
        }
        foreach (IntelItem document in alarm.documents)
        {
            if (document == null) continue;
            if (document.state == IntelState.Collected) intelCollected++;
            else if (document.state == IntelState.Waiting) intelLeft++;
        }
    }

    private void StartMission()
    {
        state = MissionState.Running;
        health.Heal();
        objectiveLeft = objectiveTime;
        alarm.isRunning = true;
        if (truck != null) truck.Begin();
    }

    private void End(MissionState result, string text)
    {
        state = result;
        title = text;
        if (EndScreen != null && EndScreen != deathScreen)
        {
            EndScreen.title = text;
            EndScreen.note = hostagesText + ":  " + hostagesRescued + " / " + HostageCount + "     " + intelText + ":  " + intelCollected + " / " + IntelCount;
        }
        alarm.isRunning = false; // the soldiers stop
        if (alarm.sounds != null) alarm.sounds.SetAlarm(false);
        if (health.isDead) pickUp.PutDown(); // his arms are empty before he falls
        deathLeft = health.isDead ? deathTime : 0f;
        deathFallSpeed = 0f;
        interaction.StopEverything();
        interaction.enabled = false;
        player.canMove = false;
        if (subtitles != null) subtitles.ClearAll();
    }

    private void GoOn()
    {
        state = MissionState.Running;
        interaction.enabled = true;
        player.canMove = true;
        alarm.isRunning = true;
        if (alarm.sounds != null) alarm.sounds.SetAlarm(alarm.isAlert);
    }

    /// <summary>Everything as at the beginning, and Bond at the castle entrance, or where he landed if he was not at the castle yet.</summary>
    public void Restart()
    {
        pickUp.PutDown();
        pickUp.ResetExtraction();
        foreach (Hostage hostage in alarm.hostages)
        {
            if (hostage != null) hostage.ResetHostage();
        }
        foreach (IntelItem document in alarm.documents)
        {
            if (document != null) document.ResetItem();
        }
        foreach (LockedGate gate in gates)
        {
            if (gate != null) gate.Close(); // a key that Bond already has stays with him
        }
        alarm.ResetAlarm();
        if (weapons != null) weapons.ResetWeapons();
        health.Heal();

        // The Character Controller would undo a jump to another place while it is on.
        player.controller.enabled = false;
        Transform start = reachedCastle ? restartPoint : forestRestartPoint;
        player.transform.SetPositionAndRotation(start.position, start.rotation);
        player.controller.enabled = true;
        cameraRig.TurnTowards(start.eulerAngles.y, 10f, 360f);
        objectiveLeft = objectiveTime;
        if (truck != null) truck.Begin();
        GoOn();
    }

    // ---------- Texts ----------

    private void OnGUI()
    {
        if (state == MissionState.NotStarted || EndScreen != null) return;

        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label);
            textStyle.fontStyle = FontStyle.Bold;
        }

        string hostages = hostagesText + ":  " + hostagesRescued + " / " + HostageCount;
        string intel = intelText + ":  " + intelCollected + " / " + IntelCount;
        if (state == MissionState.Running)
        {
            Rect corner = new Rect(Screen.width - 430f, 24f, 400f, 34f);
            DrawText(corner, hostages, 18, Color.white, TextAnchor.UpperRight);
            corner.y += 26f;
            DrawText(corner, intel, 18, Color.white, TextAnchor.UpperRight);
            Hostage missing = pickUp.MissingThing;
            if (missing != null && missing.state != HostageState.TakenAway)
            {
                corner.y += 52f; // under the time of the truck
                DrawText(corner, string.Format(thingText, missing.thingName), 18, completeColor, TextAnchor.UpperRight);
            }
            if ((objectiveLeft > 0f || hostagesAlive == 0 || IsTruckGone) && !alarm.isAlert && alarm.isRunning) DrawText(new Rect(0f, 60f, Screen.width, textFontSize * 2f), IsTruckGone ? truckGoneText : hostagesAlive == 0 ? leaveText : objectiveText, textFontSize, completeColor, TextAnchor.UpperCenter);
            return;
        }

        bool won = state == MissionState.Complete;
        GUI.color = backgroundColor;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        float y = Screen.height * 0.3f;
        DrawText(new Rect(0f, y, Screen.width, titleFontSize * 2f), title, titleFontSize, won ? completeColor : failColor, TextAnchor.UpperCenter);
        y += titleFontSize * 2f;
        DrawLine(ref y, hostages, Color.white);
        DrawLine(ref y, intel, Color.white);
        y += textFontSize;
        DrawLine(ref y, won ? playAgainHint : reachedCastle ? restartHint : forestRestartHint, completeColor);
    }

    private void DrawLine(ref float y, string text, Color color)
    {
        DrawText(new Rect(0f, y, Screen.width, textFontSize * 2f), text, textFontSize, color, TextAnchor.UpperCenter);
        y += textFontSize * 1.8f;
    }

    private void DrawText(Rect rect, string text, int size, Color color, TextAnchor anchor)
    {
        textStyle.alignment = anchor;
        textStyle.fontSize = size;
        textStyle.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, textStyle);
        textStyle.normal.textColor = color;
        GUI.Label(rect, text, textStyle);
    }
}
