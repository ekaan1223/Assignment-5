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
/// The first hostage at a drop point completes it; the player can still go back for the others.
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
    [Tooltip("Görev tamam ekranında: kalan rehineler için oyuna dön.")]
    public Key rescueMoreKey = Key.Space;

    [Header("Texts")]
    public string objectiveText = "REACH THE CASTLE. GET THE INTEL. RESCUE THE PRISONERS.";
    [Tooltip("Hedef yazısı inişten sonra bu kadar saniye görünür.")]
    public float objectiveTime = 10f;
    public string completeTitle = "MISSION COMPLETE";
    public string deadTitle = "BOND IS DOWN";
    public string hostagesDeadTitle = "ALL HOSTAGES ARE DEAD";
    public string restartHint = "ENTER to try again from the castle entrance";
    public string forestRestartHint = "ENTER to try again from the landing place";
    public string playAgainHint = "ENTER to play again";
    public string rescueMoreHint = "SPACE to go back for the other hostages";
    public string hostagesText = "Hostages rescued";
    public string intelText = "Intel collected";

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

    private int rescuedAtEndScreen;
    private float objectiveLeft;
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
            if (health.isDead) End(MissionState.Failed, deadTitle);
            else if (hostagesRescued > rescuedAtEndScreen) End(MissionState.Complete, completeTitle);
            else if (hostagesAlive == 0) End(hostagesRescued > 0 ? MissionState.Complete : MissionState.Failed, hostagesRescued > 0 ? completeTitle : hostagesDeadTitle);
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || AudioListener.pause) return;
        if (HasDeathScreen)
        {
            if (deathScreen.Ask()) Restart();
            return;
        }
        if (keyboard[continueKey].wasPressedThisFrame)
        {
            if (state == MissionState.Failed) Restart();
            else SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
        else if (state == MissionState.Complete && hostagesAlive > 0 && keyboard[rescueMoreKey].wasPressedThisFrame)
        {
            GoOn();
        }
    }

    // Bond himself is dead. When only the hostages are lost the plain screen says so.
    private bool HasDeathScreen
    {
        get { return deathScreen != null && state == MissionState.Failed && health.isDead; }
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
            if (hostage.state == HostageState.Rescued) hostagesRescued++;
            else if (hostage.state != HostageState.Dead) hostagesAlive++;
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
    }

    private void End(MissionState result, string text)
    {
        state = result;
        title = text;
        rescuedAtEndScreen = hostagesRescued;
        alarm.isRunning = false; // the soldiers stop
        if (alarm.sounds != null) alarm.sounds.SetAlarm(false);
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
        rescuedAtEndScreen = 0;

        // The Character Controller would undo a jump to another place while it is on.
        player.controller.enabled = false;
        Transform start = reachedCastle ? restartPoint : forestRestartPoint;
        player.transform.SetPositionAndRotation(start.position, start.rotation);
        player.controller.enabled = true;
        cameraRig.TurnTowards(start.eulerAngles.y, 10f, 360f);
        objectiveLeft = objectiveTime;
        GoOn();
    }

    // ---------- Texts ----------

    private void OnGUI()
    {
        if (state == MissionState.NotStarted || HasDeathScreen) return;

        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label);
            textStyle.fontStyle = FontStyle.Bold;
        }

        string hostages = hostagesText + ":  " + hostagesRescued + " / " + alarm.hostages.Count;
        string intel = intelText + ":  " + intelCollected + " / " + alarm.documents.Count;
        if (state == MissionState.Running)
        {
            Rect corner = new Rect(Screen.width - 430f, 24f, 400f, 34f);
            DrawText(corner, hostages, 18, Color.white, TextAnchor.UpperRight);
            corner.y += 26f;
            DrawText(corner, intel, 18, Color.white, TextAnchor.UpperRight);
            if (objectiveLeft > 0f && !alarm.isAlert) DrawText(new Rect(0f, 60f, Screen.width, textFontSize * 2f), objectiveText, textFontSize, completeColor, TextAnchor.UpperCenter);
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
        if (won && hostagesAlive > 0) DrawLine(ref y, rescueMoreHint, completeColor);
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
