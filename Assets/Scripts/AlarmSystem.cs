using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The shared alarm of the castle. A soldier who sees Bond calls ReportBond, and from then on all of them know where he is.
/// While the alarm is on a countdown runs: until its end the hostages and documents that are left are destroyed one by one.
/// Nobody sees Bond for "Calm Down Time": the alarm is over and what is left stays safe.
/// Every reference is assigned in the Inspector.
/// </summary>
public class AlarmSystem : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public PlayerController player;
    public PlayerInteraction interaction;
    public PlayerHealth health;
    [Tooltip("Boşsa ses çalmaz.")]
    public GameAudio sounds;
    [Tooltip("Boşsa ?, ! ve BANG! yazıları çıkmaz.")]
    public ComicWords comicWords;
    [Tooltip("Boşsa askerlerin bağırışı alt yazıda çıkmaz.")]
    public SubtitleScreen subtitles;
    [Tooltip("Bütün askerler.")]
    public List<EnemyGuard> guards = new List<EnemyGuard>();
    [Tooltip("Bütün rehineler.")]
    public List<Hostage> hostages = new List<Hostage>();
    [Tooltip("Bütün belgeler.")]
    public List<IntelItem> documents = new List<IntelItem>();
    [Tooltip("Alarmda açılan obje (ör. çıkış yolundaki kırmızı lambaların ana objesi). Boş bırakılabilir.")]
    public GameObject alarmLights;

    [Header("Countdown")]
    [Tooltip("Geri sayım (saniye). Kalan rehineler ve belgeler bu süreye eşit aralıklarla dağılır.")]
    public float countdownTime = 120f;
    [Tooltip("Bond bu kadar saniye kimseye görünmezse alarm biter.")]
    public float calmDownTime = 15f;

    [Header("Chase")]
    [Tooltip("Aynı anda en fazla kaç asker kovalar. Diğerleri nöbet yerinde bekler.")]
    public int maxChasers = 4;
    [Tooltip("Bundan uzaktaki asker kovalamaya katılmaz (metre).")]
    public float chaseRange = 35f;

    [Header("Shouts (alt yazı)")]
    public string shoutSpeaker = "Asker";
    [Tooltip("Bond'u ilk gören asker bunlardan birini bağırır.")]
    public List<string> alarmShouts = new List<string>();
    [Tooltip("Alarm bitince söylenen sözler.")]
    public List<string> calmShouts = new List<string>();

    [Header("Sounds (boş bırakılabilir, klip sürükle)")]
    [Tooltip("Askerin ateş sesi. Numaralı kayıtların hepsini ekle.")]
    public SoundSet shotSounds = new SoundSet();
    [Tooltip("Bond'u ilk gören askerin bağırışı.")]
    public SoundSet alarmVoices = new SoundSet();

    [Header("Look")]
    public string alarmText = "ALARM";
    public string hidingText = "STAY OUT OF SIGHT";
    public string hostageLostText = "A HOSTAGE WAS KILLED";
    public string documentLostText = "A DOCUMENT WAS BURNT";
    public string alarmOverText = "THEY LOST YOU";
    public Color alarmColor = new Color(1f, 0.2f, 0.15f, 1f);
    public Color calmColor = new Color(0.6f, 1f, 0.6f, 1f);
    public int timeFontSize = 40;
    public int textFontSize = 20;

    [Header("State (oyun sırasında izlemek için)")]
    [Tooltip("Görev sürüyor. MissionManager ayarlar; kapalıyken askerler durur.")]
    public bool isRunning;
    public bool isAlert;
    public float timeLeft;
    [Tooltip("Bond kaç saniyedir görünmüyor.")]
    public float unseenTime;
    public Vector3 lastSeenPosition;

    private List<EnemyGuard> chasers = new List<EnemyGuard>();
    private List<Hostage> hostageQueue = new List<Hostage>();
    private List<IntelItem> documentQueue = new List<IntelItem>();
    private int lossesPlanned;
    private int lossesDone;
    private int hostagesPlanned;
    private float chaserTimer;
    private string message = "";
    private Color messageColor;
    private float messageLeft;
    private GUIStyle textStyle;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (alarmLights != null) alarmLights.SetActive(false);

        if (player == null || interaction == null || health == null || player.controller == null)
        {
            Debug.LogWarning("AlarmSystem: Player, Interaction ve Health Inspector'dan atanmalı. Alarm çalışmaz.", this);
            enabled = false;
            return;
        }
        if (guards.Count == 0 || guards.Contains(null)) Debug.LogWarning("AlarmSystem: Guards listesi boş ya da içinde boş satır var.", this);
        if (hostages.Count == 0 || hostages.Contains(null)) Debug.LogWarning("AlarmSystem: Hostages listesi boş ya da içinde boş satır var.", this);
        if (documents.Contains(null)) Debug.LogWarning("AlarmSystem: Documents listesinde boş satır var.", this);
        if (subtitles == null) Debug.LogWarning("AlarmSystem: Subtitles boş, askerlerin bağırışı görünmez.", this);
        if (comicWords == null) Debug.LogWarning("AlarmSystem: Comic Words boş, ?, ! ve BANG! görünmez.", this);
        if (shotSounds.clips.Count == 0 || alarmVoices.clips.Count == 0) Debug.LogWarning("AlarmSystem: Shot Sounds ya da Alarm Voices boş, askerler sessiz ateş eder / bağırır.", this);
        if (sounds == null) Debug.LogWarning("AlarmSystem: Sounds boş, vurulunca ses çalmaz.", this);
    }

    /// <summary>Behind a purple box or on a purple ledge nobody sees Bond.</summary>
    public bool IsBondVisible()
    {
        if (!isRunning || health.isDead) return false;
        bool isHidden = interaction.state == InteractionState.Hidden || interaction.state == InteractionState.Hanging;
        return !isHidden;
    }

    /// <summary>A soldier sees Bond. The first one starts the alarm, and all the others hear it.</summary>
    public void ReportBond(EnemyGuard guard)
    {
        lastSeenPosition = player.transform.position;
        unseenTime = 0f;
        if (isAlert || !isRunning) return;

        isAlert = true;
        timeLeft = countdownTime;
        chaserTimer = 0f;
        PlanLosses();
        if (alarmLights != null) alarmLights.SetActive(true);
        Shout(guard, alarmShouts);
        PlayFrom(guard, alarmVoices);
        if (sounds != null) sounds.SetAlarm(true);
    }

    public bool IsChaser(EnemyGuard guard)
    {
        return chasers.Contains(guard);
    }

    public void HurtBond(float damage)
    {
        if (!isRunning || !health.TakeDamage(damage)) return;
        if (sounds != null) sounds.PlayHurt(health.isDead);
    }

    /// <summary>A sound that comes from this soldier. An empty set is silent.</summary>
    public void PlayFrom(EnemyGuard guard, SoundSet set)
    {
        if (sounds != null && guard.voice != null) sounds.PlaySetAt(guard.voice, set, 1f);
    }

    public void Say(string word, Vector3 position)
    {
        if (comicWords != null) comicWords.Show(word, position);
    }

    /// <summary>No alarm, soldiers back at their places. MissionManager calls it when the mission starts again.</summary>
    public void ResetAlarm()
    {
        EndAlarm();
        messageLeft = 0f;
        foreach (EnemyGuard guard in guards)
        {
            if (guard != null) guard.BackToStart();
        }
    }

    private void EndAlarm()
    {
        isAlert = false;
        timeLeft = 0f;
        unseenTime = 0f;
        chasers.Clear();
        if (alarmLights != null) alarmLights.SetActive(false);
        if (sounds != null) sounds.SetAlarm(false);
    }

    private void Update()
    {
        messageLeft = Mathf.Max(0f, messageLeft - Time.deltaTime);
        if (!isRunning || !isAlert) return;

        unseenTime += Time.deltaTime;
        if (unseenTime >= calmDownTime)
        {
            EnemyGuard speaker = chasers.Count > 0 ? chasers[0] : null;
            EndAlarm();
            ShowMessage(alarmOverText, calmColor);
            if (speaker != null) Shout(speaker, calmShouts);
            return;
        }

        chaserTimer -= Time.deltaTime;
        if (chaserTimer <= 0f)
        {
            chaserTimer = 1f;
            ChooseChasers();
        }

        timeLeft = Mathf.Max(0f, timeLeft - Time.deltaTime);
        float passed = countdownTime > 0f ? 1f - timeLeft / countdownTime : 1f;
        int wanted = Mathf.FloorToInt(passed * lossesPlanned + 0.0001f);
        while (lossesDone < wanted) DestroyNext();
    }

    // The soldiers nearest to where Bond was seen.
    private void ChooseChasers()
    {
        chasers.Clear();
        for (int i = 0; i < maxChasers; i++)
        {
            EnemyGuard best = null;
            float bestDistance = chaseRange;
            foreach (EnemyGuard guard in guards)
            {
                if (guard == null || !guard.isActiveAndEnabled || chasers.Contains(guard)) continue;
                float distance = Vector3.Distance(guard.transform.position, lastSeenPosition);
                if (distance >= bestDistance) continue;
                best = guard;
                bestDistance = distance;
            }
            if (best == null) return;
            chasers.Add(best);
        }
    }

    // ---------- Losses ----------

    // The ones furthest from Bond go first, so he has a chance to reach the near ones.
    private void PlanLosses()
    {
        hostageQueue.Clear();
        documentQueue.Clear();
        foreach (Hostage hostage in hostages)
        {
            if (hostage != null && hostage.state == HostageState.Captive) hostageQueue.Add(hostage);
        }
        foreach (IntelItem document in documents)
        {
            if (document != null && document.state == IntelState.Waiting) documentQueue.Add(document);
        }
        Vector3 bond = player.transform.position;
        hostageQueue.Sort((a, b) => (b.transform.position - bond).sqrMagnitude.CompareTo((a.transform.position - bond).sqrMagnitude));
        documentQueue.Sort((a, b) => (b.transform.position - bond).sqrMagnitude.CompareTo((a.transform.position - bond).sqrMagnitude));

        hostagesPlanned = hostageQueue.Count;
        lossesPlanned = hostageQueue.Count + documentQueue.Count;
        lossesDone = 0;
    }

    // Hostages are spread evenly between the documents, and the last loss is a hostage.
    private void DestroyNext()
    {
        lossesDone++;
        int hostagesBefore = Mathf.FloorToInt((lossesDone - 1) * hostagesPlanned / (float)lossesPlanned + 0.0001f);
        int hostagesNow = Mathf.FloorToInt(lossesDone * hostagesPlanned / (float)lossesPlanned + 0.0001f);
        if (hostagesNow > hostagesBefore)
        {
            Hostage hostage = hostageQueue[0];
            hostageQueue.RemoveAt(0);
            if (hostage.Kill()) ShowMessage(hostageLostText, alarmColor);
        }
        else
        {
            IntelItem document = documentQueue[0];
            documentQueue.RemoveAt(0);
            if (document.Burn()) ShowMessage(documentLostText, alarmColor);
        }
    }

    // ---------- Texts ----------

    private void Shout(EnemyGuard guard, List<string> shouts)
    {
        if (subtitles == null || shouts.Count == 0) return;
        subtitles.Show(shoutSpeaker, shouts[Random.Range(0, shouts.Count)], guard.transform, 3f);
    }

    private void ShowMessage(string text, Color color)
    {
        message = text;
        messageColor = color;
        messageLeft = 2.5f;
    }

    private void OnGUI()
    {
        if (!isRunning || (!isAlert && messageLeft <= 0f)) return;

        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label);
            textStyle.alignment = TextAnchor.UpperCenter;
            textStyle.fontStyle = FontStyle.Bold;
        }

        float y = 24f;
        if (isAlert)
        {
            int seconds = Mathf.CeilToInt(timeLeft);
            DrawText(y, alarmText + "  " + seconds / 60 + ":" + (seconds % 60).ToString("00"), timeFontSize, alarmColor);
            y += timeFontSize * 1.5f;
            if (unseenTime > 1f)
            {
                DrawText(y, hidingText + "  " + Mathf.CeilToInt(calmDownTime - unseenTime), textFontSize, calmColor);
                y += textFontSize * 1.6f;
            }
        }
        if (messageLeft > 0f) DrawText(y, message, textFontSize, messageColor);
    }

    private void DrawText(float y, string text, int size, Color color)
    {
        Rect rect = new Rect(0f, y, Screen.width, size * 2f);
        textStyle.fontSize = size;
        textStyle.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, textStyle);
        textStyle.normal.textColor = color;
        GUI.Label(rect, text, textStyle);
    }
}
