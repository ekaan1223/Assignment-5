using System.Collections.Generic;
using UnityEngine;

/// <summary>What the soldiers can hear.</summary>
public enum NoiseType
{
    Shot,
    SilencedShot,
    SleepShot,
    Stone
}

/// <summary>
/// The shared alarm of the castle. A soldier who sees Bond calls ReportBond, and from then on all of them know where he is.
/// While the alarm is on a countdown runs: until its end the hostages and documents that are left are destroyed one by one.
/// Nobody sees Bond for "Calm Down Time": the alarm is over and what is left stays safe.
/// Before the alarm there is "watch out": after a loud shot, a body or a soldier who woke up they walk faster and see better,
/// but there is no countdown. Noises and smoke go through here too.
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
    [Tooltip("Bond'u görebilen projektörler. Alarmda hepsi ona döner.")]
    public List<SearchlightSeeker> searchlights = new List<SearchlightSeeker>();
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
    public float calmDownTime = 10f;

    [Header("Watch out")]
    [Tooltip("Baygın/ölü bir asker bulununca, biri uyanınca ya da susturucusuz ateş duyulunca bu kadar saniye dikkatli olurlar.")]
    public float watchOutTime = 45f;

    [Header("Noises (kaç metreden duyulur)")]
    public float shotRange = 25f;
    public float silencedShotRange = 6f;
    public float sleepShotRange = 3f;
    public float stoneRange = 12f;
    [Tooltip("Arada duvar varsa mesafe bununla çarpılır.")]
    public float wallMultiplier = 0.6f;
    [Tooltip("Bir sese en fazla kaç asker bakmaya gider (en yakınlar).")]
    public int maxListeners = 2;

    [Header("Chase")]
    [Tooltip("Bond görülünce ona bu kadar yakın olan askerlerin hepsi saldırmaya gelir (metre).")]
    public float helpRange = 15f;
    [Tooltip("Bond'u bir projektör gördüyse, ona bu kadar yakın olan askerlerin hepsi gelir (metre). Alarm bitene kadar geçerli.")]
    public float searchlightHelpRange = 20f;
    [Tooltip("Yakında bundan az asker varsa daha uzaktakiler de (Chase Range içinde) gelir, toplam bu kadar olana dek. Diğerleri nöbet yerinde bekler.")]
    public int maxChasers = 3;
    [Tooltip("Bundan uzaktaki asker kovalamaya katılmaz (metre).")]
    public float chaseRange = 25f;

    [Tooltip("Bond gözlerinin önünde saklanırsa, ona bu kadar yakın bir engel (kutu, siper) onu gizlemez (metre).")]
    public float coverDepth = 2.5f;

    [Header("Shouts (alt yazı)")]
    public string shoutSpeaker = "Asker";
    [Tooltip("Bond'u ilk gören asker bunlardan birini bağırır.")]
    public List<string> alarmShouts = new List<string>();
    [Tooltip("Alarm bitince söylenen sözler.")]
    public List<string> calmShouts = new List<string>();
    [Tooltip("Yerde yatan bir asker bulunca.")]
    public List<string> bodyShouts = new List<string>();
    [Tooltip("Uyutulan asker uyanınca.")]
    public List<string> wakeUpShouts = new List<string>();

    [Header("Enemy shooting sounds (düşman ateş sesi, klip sürükle)")]
    [Tooltip("Askerin ateş sesi, askerin olduğu yerden gelir. Numaralı kayıtların hepsini ekle.")]
    public SoundSet shotSounds = new SoundSet();
    [Header("Enemy voices (boş bırakılabilir, klip sürükle)")]
    [Tooltip("Bond'u ilk gören askerin bağırışı.")]
    public SoundSet alarmVoices = new SoundSet();

    [Header("Hostage's secret (ilk alınan rehine söyler)")]
    [Tooltip("Bond ilk rehineyi omzuna alınca söylenen sözler, sırayla. Boşsa bir şey söylenmez.")]
    [TextArea(1, 3)] public List<string> secretLines = new List<string>
    {
        "Dur, dinle! Zindanın altında gizli bir geçit var. Biz kazdık.",
        "Güneydoğu köşesine bak: sandıklarla kömür yığınının arasında, yerde bir delik.",
        "Tünele inince sola dön ve sonuna kadar git. Kalenin dışına, köşesine çıkarsın."

    };
    public string secretSpeaker = "Tutsak";
    [Tooltip("Bu sözlerin ses kaydı (hepsi tek dosya). Boşsa sadece alt yazı çıkar.")]
    public AudioClip secretVoice;
    [Range(0f, 1f)] public float secretVolume = 1f;
    [Tooltip("Bond rehineyi aldıktan kaç saniye sonra konuşmaya başlar.")]
    public float secretDelay = 1f;
    [Tooltip("Ses kaydı yokken bir harfin ekranda kaldığı süre (saniye). Kayıt varsa sözler kaydın süresine yayılır.")]
    public float secretSecondsPerLetter = 0.07f;

    [Tooltip("Gizli geçidin ünlemi. Boşsa kamera oraya dönmez.")]
    public SecretPlaceMarker secretPlace;
    [Tooltip("Kaçıncı söz başlarken kamera oraya döner (0 = ilk söz).")]
    public int secretPlaceLine = 1;

    [Header("Look")]
    public string alarmText = "ALARM";
    public string hidingText = "STAY OUT OF SIGHT";
    public string hostageLostText = "A HOSTAGE WAS KILLED";
    public string documentLostText = "A DOCUMENT WAS BURNT";
    public string alarmOverText = "THEY LOST YOU";
    public string watchOutText = "WATCH OUT";
    public Color watchOutColor = new Color(1f, 0.6f, 0.1f, 1f);
    public Color alarmColor = new Color(1f, 0.2f, 0.15f, 1f);
    public Color calmColor = new Color(0.6f, 1f, 0.6f, 1f);
    public int timeFontSize = 40;
    public int textFontSize = 20;

    [Header("State (oyun sırasında izlemek için)")]
    [Tooltip("Görev sürüyor. MissionManager ayarlar; kapalıyken askerler durur.")]
    public bool isRunning;
    public bool isAlert;
    [Tooltip("Askerler bir şeyden şüpheleniyor, ama Bond'u görmediler.")]
    public bool isWatchOut;
    public float watchOutLeft;
    public float timeLeft;
    [Tooltip("Bond kaç saniyedir görünmüyor.")]
    public float unseenTime;
    public Vector3 lastSeenPosition;
    [Tooltip("Açık: kamera gizli geçidi gösteriyor. Bond bu sırada vurulmaz ve fark edilmez. SecretPlaceMarker ayarlar.")]
    public bool isBondSafe;
    [Tooltip("Sırrı söyleyen rehine. Boşsa daha kimse söylemedi.")]
    public Hostage secretTeller;
    [Tooltip("Sır söylendi: Bond gizli geçidi biliyor.")]
    public bool isSecretKnown;

    /// <summary>Bond has heard about the hidden way out (SpyVision shows it from then on).</summary>
    public bool IsSecretKnown
    {
        get { return isSecretKnown; }
    }

    private struct Smoke
    {
        public Vector3 middle;
        public float radius;
        public float secondsLeft;
    }

    private List<Smoke> smokes = new List<Smoke>();
    private List<EnemyGuard> listeners = new List<EnemyGuard>();
    private List<EnemyGuard> chasers = new List<EnemyGuard>();
    private List<Hostage> hostageQueue = new List<Hostage>();
    private List<IntelItem> documentQueue = new List<IntelItem>();
    private int lossesPlanned;
    private int lossesDone;
    private int hostagesPlanned;
    private float chaserTimer;
    private bool isSearchlightAlarm;
    private string message = "";
    private Color messageColor;
    private float messageLeft;
    private int secretIndex;
    private float secretWait;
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
        if (searchlights.Count == 0 || searchlights.Contains(null)) Debug.LogWarning("AlarmSystem: Searchlights listesi boş ya da içinde boş satır var.", this);
        if (hostages.Count == 0 || hostages.Contains(null)) Debug.LogWarning("AlarmSystem: Hostages listesi boş ya da içinde boş satır var.", this);
        if (documents.Contains(null)) Debug.LogWarning("AlarmSystem: Documents listesinde boş satır var.", this);
        if (subtitles == null) Debug.LogWarning("AlarmSystem: Subtitles boş, askerlerin bağırışı görünmez.", this);
        if (comicWords == null) Debug.LogWarning("AlarmSystem: Comic Words boş, ?, ! ve BANG! görünmez.", this);
        if (shotSounds.clips.Count == 0 || alarmVoices.clips.Count == 0) Debug.LogWarning("AlarmSystem: Shot Sounds ya da Alarm Voices boş, askerler sessiz ateş eder / bağırır.", this);
        if (secretPlace == null) Debug.LogWarning("AlarmSystem: Secret Place boş, rehine anlatırken kamera gizli geçide dönmez.", this);
        if (sounds == null) Debug.LogWarning("AlarmSystem: Sounds boş, vurulunca ses çalmaz.", this);
    }

    /// <summary>Behind a box, on the way there or on a ledge.</summary>
    public bool IsBondHidden
    {
        get { return interaction.IsGoingToHide || interaction.IsHiding || (interaction.state == InteractionState.Hanging && !interaction.hangsOnPlatform); }
    }

    /// <summary>Nobody sees a hidden Bond, except who was looking at him in an alarm when he hid ("sawHim").</summary>
    public bool CanBeSeen(bool sawHim)
    {
        if (!isRunning || health.isDead) return false;
        return !IsBondHidden || (isAlert && sawHim);
    }

    public Vector3 BondChest
    {
        get { return player.transform.position + Vector3.up * (player.controller.height * player.transform.localScale.y * 0.7f); }
    }

    /// <summary>No wall and no smoke between these eyes and Bond, at this share of his height. The cover he hid behind in front of these eyes does not count.</summary>
    public bool HasClearLineToBond(Vector3 eyes, float heightShare, LayerMask layers)
    {
        // The player gets lower when he crouches, so low walls cover him.
        Transform bond = player.transform;
        Vector3 goal = bond.position + Vector3.up * (player.controller.height * bond.localScale.y * heightShare);
        if (DistanceToSmoke(eyes, goal) < Mathf.Infinity) return false;
        RaycastHit hit;
        if (!Physics.Linecast(eyes, goal, out hit, layers, QueryTriggerInteraction.Ignore)) return true;
        return hit.transform.IsChildOf(bond) || (IsBondHidden && Vector3.Distance(hit.point, goal) < coverDepth);
    }

    /// <summary>A soldier sees Bond, or a searchlight (null). The first one starts the alarm, and all the others hear it.</summary>
    public void ReportBond(EnemyGuard guard)
    {
        lastSeenPosition = player.transform.position;
        unseenTime = 0f;
        if (guard == null && isRunning) isSearchlightAlarm = true;
        if (isAlert || !isRunning) return;

        isAlert = true;
        EndWatchOut();
        timeLeft = countdownTime;
        chaserTimer = 0f;
        PlanLosses();
        if (alarmLights != null) alarmLights.SetActive(true);
        if (guard == null) guard = NearestGuard(lastSeenPosition);
        if (guard != null)
        {
            Shout(guard, alarmShouts);
            PlayFrom(guard, alarmVoices);
        }
        if (sounds != null) sounds.SetAlarm(true);
    }

    // The soldier who shouts when a searchlight found Bond.
    private EnemyGuard NearestGuard(Vector3 place)
    {
        EnemyGuard nearest = null;
        foreach (EnemyGuard guard in guards)
        {
            if (guard == null || !guard.isActiveAndEnabled || guard.IsDown) continue;
            if (nearest == null || (guard.transform.position - place).sqrMagnitude < (nearest.transform.position - place).sqrMagnitude) nearest = guard;
        }
        return nearest;
    }

    // ---------- Watch out ----------

    /// <summary>A soldier found a comrade on the ground.</summary>
    public void ReportBody(EnemyGuard finder)
    {
        StartWatchOut();
        if (!isAlert) Shout(finder, bodyShouts);
    }

    /// <summary>A soldier woke up from the sleep bullet and warns the others.</summary>
    public void ReportWakeUp(EnemyGuard guard)
    {
        StartWatchOut();
        if (!isAlert) Shout(guard, wakeUpShouts);
    }

    public void StartWatchOut()
    {
        if (!isRunning || isAlert) return;
        isWatchOut = true;
        watchOutLeft = watchOutTime;
    }

    private void EndWatchOut()
    {
        isWatchOut = false;
        watchOutLeft = 0f;
    }

    // ---------- Noises and smoke ----------

    /// <summary>Something can be heard at this place. The nearest soldiers who hear it come and look.</summary>
    public void MakeNoise(Vector3 place, NoiseType type)
    {
        if (!isRunning || isAlert) return;

        float range = type == NoiseType.Shot ? shotRange : type == NoiseType.SilencedShot ? silencedShotRange : type == NoiseType.SleepShot ? sleepShotRange : stoneRange;
        listeners.Clear();
        foreach (EnemyGuard guard in guards)
        {
            if (guard == null || !guard.isActiveAndEnabled || guard.IsDown) continue;
            float distance = Vector3.Distance(guard.transform.position, place);
            if (distance > range) continue;
            if (distance > range * wallMultiplier && IsBehindWall(guard, place)) continue;
            listeners.Add(guard);
        }
        if (listeners.Count == 0) return;
        if (type == NoiseType.Shot) StartWatchOut();

        listeners.Sort((a, b) => (a.transform.position - place).sqrMagnitude.CompareTo((b.transform.position - place).sqrMagnitude));
        for (int i = 0; i < listeners.Count && i < maxListeners; i++)
        {
            // Not both on the same spot.
            Vector3 side = Vector3.Cross(Vector3.up, listeners[i].transform.position - place).normalized;
            listeners[i].HearNoise(i == 0 ? place : place + side);
        }
    }

    private bool IsBehindWall(EnemyGuard guard, Vector3 place)
    {
        RaycastHit hit;
        Vector3 ears = guard.transform.position + Vector3.up * guard.eyeHeight;
        if (!Physics.Linecast(place + Vector3.up * 0.5f, ears, out hit, guard.sightLayers, QueryTriggerInteraction.Ignore)) return false;
        return !hit.transform.IsChildOf(guard.transform) && !hit.transform.IsChildOf(player.transform);
    }

    /// <summary>A smoke bomb: nobody sees Bond in it or through it.</summary>
    public void AddSmoke(Vector3 middle, float radius, float seconds)
    {
        Smoke smoke = new Smoke();
        smoke.middle = middle;
        smoke.radius = radius;
        smoke.secondsLeft = seconds;
        smokes.Add(smoke);
    }

    /// <summary>How far the eye gets from here to there before the first smoke. Infinity = no smoke on the way.</summary>
    public float DistanceToSmoke(Vector3 from, Vector3 to)
    {
        float nearest = Mathf.Infinity;
        Vector3 way = to - from;
        float length = way.magnitude;
        if (length < 0.001f) return nearest;
        way /= length;
        foreach (Smoke smoke in smokes)
        {
            Vector3 toMiddle = smoke.middle - from;
            float along = Vector3.Dot(toMiddle, way);
            float half = smoke.radius * smoke.radius - (toMiddle.sqrMagnitude - along * along);
            if (half < 0f) continue;
            half = Mathf.Sqrt(half);
            if (along + half < 0f || along - half > length) continue;
            nearest = Mathf.Min(nearest, Mathf.Max(0f, along - half));
        }
        return nearest;
    }

    private void UpdateSmoke()
    {
        for (int i = smokes.Count - 1; i >= 0; i--)
        {
            Smoke smoke = smokes[i];
            smoke.secondsLeft -= Time.deltaTime;
            if (smoke.secondsLeft > 0f) smokes[i] = smoke;
            else smokes.RemoveAt(i);
        }
    }

    public bool IsChaser(EnemyGuard guard)
    {
        return chasers.Contains(guard);
    }

    public void HurtBond(float damage)
    {
        if (!isRunning || isBondSafe || !health.TakeDamage(damage)) return;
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
        EndWatchOut();
        smokes.Clear();
        messageLeft = 0f;
        secretTeller = null;
        isSecretKnown = false;
        if (secretPlace != null) secretPlace.Hide();
        foreach (EnemyGuard guard in guards)
        {
            if (guard != null) guard.BackToStart();
        }
        foreach (SearchlightSeeker searchlight in searchlights)
        {
            if (searchlight != null) searchlight.Forget();
        }
    }

    private void EndAlarm()
    {
        isAlert = false;
        isSearchlightAlarm = false;
        timeLeft = 0f;
        unseenTime = 0f;
        chasers.Clear();
        if (alarmLights != null) alarmLights.SetActive(false);
        if (sounds != null) sounds.SetAlarm(false);
    }

    private void Update()
    {
        messageLeft = Mathf.Max(0f, messageLeft - Time.deltaTime);
        UpdateSmoke();
        if (!isRunning) return;
        UpdateSecret();
        if (isWatchOut)
        {
            watchOutLeft -= Time.deltaTime;
            if (watchOutLeft <= 0f) EndWatchOut();
        }
        if (!isAlert) return;

        unseenTime += Time.deltaTime;
        if (unseenTime >= calmDownTime)
        {
            EnemyGuard speaker = chasers.Find(guard => !guard.IsDown);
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

    // ---------- The hostage's secret ----------

    // The first hostage on Bond's shoulder tells him about the hidden way out. Once in every try.
    private void UpdateSecret()
    {
        if (subtitles == null || secretLines.Count == 0) return;
        if (secretTeller == null)
        {
            secretTeller = hostages.Find(hostage => hostage != null && !hostage.isThing && hostage.state == HostageState.Carried);
            secretIndex = 0;
            secretWait = secretDelay;
            return;
        }
        if (secretIndex >= secretLines.Count) return;
        if (secretTeller.state == HostageState.Dead)
        {
            secretTeller = null; // he could not finish: the next one tells it
            return;
        }
        if (secretTeller.state == HostageState.Rescued)
        {
            secretIndex = secretLines.Count;
            isSecretKnown = true;
            return;
        }

        secretWait -= Time.deltaTime;
        if (secretWait > 0f) return;
        if (secretIndex == 0 && secretVoice != null && sounds != null) sounds.PlayTalk(secretVoice, secretVolume);

        string line = secretLines[secretIndex];
        secretWait = SecretSeconds(line);
        subtitles.Show(secretSpeaker, line, secretTeller.transform, secretWait);
        if (secretIndex == secretPlaceLine && secretPlace != null) secretPlace.Show();
        secretIndex++;
        if (secretIndex >= secretLines.Count) isSecretKnown = true;
    }

    // With a recording a line stays as long as its part of all letters.
    private float SecretSeconds(string line)
    {
        if (secretVoice == null) return Mathf.Max(2f, line.Length * secretSecondsPerLetter);
        int letters = 0;
        foreach (string other in secretLines) letters += other.Length;
        return secretVoice.length * line.Length / Mathf.Max(1, letters);
    }

    // The soldiers nearest to where Bond was seen.
    private void ChooseChasers()
    {
        chasers.Clear();
        float range = isSearchlightAlarm ? Mathf.Max(helpRange, searchlightHelpRange) : helpRange;
        foreach (EnemyGuard guard in guards)
        {
            if (guard == null || !guard.isActiveAndEnabled || guard.IsDown) continue;
            if (Vector3.Distance(guard.transform.position, lastSeenPosition) < range) chasers.Add(guard);
        }
        while (chasers.Count < maxChasers)
        {
            EnemyGuard best = null;
            float bestDistance = chaseRange;
            foreach (EnemyGuard guard in guards)
            {
                if (guard == null || !guard.isActiveAndEnabled || guard.IsDown || chasers.Contains(guard)) continue;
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
            if (hostage != null && !hostage.isThing && hostage.state == HostageState.Captive) hostageQueue.Add(hostage);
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
        if (!isRunning || (!isAlert && !isWatchOut && messageLeft <= 0f)) return;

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
        else if (isWatchOut)
        {
            DrawText(y, watchOutText, timeFontSize, watchOutColor);
            y += timeFontSize * 1.5f;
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
