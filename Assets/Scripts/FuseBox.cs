using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A fuse box on a wall. When Bond opens it with E, the gate in "Gate" opens too and the lights in "Lights" go out for a while.
/// In the dark the soldiers in "Guards" see less far. In spy vision a big "!" stands over the box, through walls too.
/// When Bond looks at the box in spy vision and is near enough, M tells him about it once, in the same box as the briefings.
/// The blue arrow of this object points away from the wall. When the mission starts again (the gate is shut), the box is shut too.
/// Nothing is found or added by code: every reference is assigned in the Inspector.
/// </summary>
public class FuseBox : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public Transform player;
    [Tooltip("Player'daki Player Interaction. Ekrandaki yazıyı o çizer.")]
    public PlayerInteraction interaction;
    public AlarmSystem alarm;
    [Tooltip("Kutunun dönen kapağı. Boşsa kapak kıpırdamaz.")]
    public Transform door;
    [Tooltip("Kutuyla birlikte açılan kapı.")]
    public LockedGate gate;
    [Tooltip("Sahnedeki GameAudio objesi. Genel ses seviyesi buradan gelir.")]
    public GameAudio sounds;
    [Tooltip("Çizgi roman yazıları. Boşsa yazı çıkmaz.")]
    public ComicWords comicWords;

    [Header("Opening")]
    public Key openKey = Key.E;
    [Tooltip("Kutu en fazla kaç metreden açılır.")]
    public float useDistance = 2.2f;
    [Tooltip("Kapağın açılınca döndüğü açı (derece).")]
    public float doorAngle = 110f;
    [Tooltip("Kapağın açılma süresi (saniye).")]
    public float doorTime = 0.35f;
    public string openPrompt = "E to open the fuse box";
    public string openWord = "BZZT!";

    [Header("Darkness")]
    [Tooltip("Kutu açılınca sönen ışıklar.")]
    public List<Light> lights = new List<Light>();
    [Tooltip("Bu ışıkların fenerleri. Karanlıkta Lamp Off Material'ı giyerler.")]
    public List<Renderer> lamps = new List<Renderer>();
    [Tooltip("Sönük fener materyali. Boşsa fenerler parlamaya devam eder.")]
    public Material lampOffMaterial;
    [Tooltip("Işıklar kaç saniye sönük kalır. 0 = geri gelmez.")]
    public float darkTime = 45f;
    [Tooltip("Karanlıkta ışıkların ne kadarı kalır. 0 = hiç, 1 = hepsi.")]
    public float lightLeft = 0.12f;
    [Tooltip("Sönerken ve geri gelirken bu kadar saniye titrer.")]
    public float flickerTime = 0.6f;
    [Tooltip("Karanlıkta daha kısa gören askerler.")]
    public List<EnemyGuard> guards = new List<EnemyGuard>();
    [Tooltip("Karanlıkta görüş mesafeleri bununla çarpılır.")]
    public float darkSight = 0.5f;

    [Header("Exclamation mark (casus görüşünde)")]
    [Tooltip("Main Camera'daki Spy Vision.")]
    public SpyVision spyVision;
    public string sign = "!";
    public int signSize = 170;
    public Color signColor = new Color(1f, 0.85f, 0.1f, 1f);
    public Color signOutlineColor = Color.black;
    public int signOutlineSize = 6;
    [Tooltip("Kutunun ortasından bu kadar yukarıda durur (metre).")]
    public float signHeight = 1.1f;
    [Tooltip("Ünlem en fazla kaç metreden görünür. 0 = sınırsız.")]
    public float signRange = 60f;

    [Header("M's hint (bir kez)")]
    [Tooltip("Brief'lerin konuşma kutusu.")]
    public BriefingScreen briefingScreen;
    [Tooltip("M'in söyledikleri. Yazıyı buradan değiştir. Fotoğraf ya da resim koyarsan karede o görünür.")]
    public Briefing hint = new Briefing();
    [Tooltip("M'in sesi. Boşsa sadece yazı çıkar.")]
    public AudioClip hintVoice;
    [Tooltip("Bond kutuya en fazla bu kadar uzakken konuşur (metre).")]
    public float hintDistance = 20f;
    [Tooltip("Kutu ekranın ortasından en fazla bu kadar derece uzaktayken konuşur.")]
    public float hintAngle = 12f;
    [Tooltip("Bond kutuya bu kadar saniye bakınca konuşur.")]
    public float hintLookTime = 0.4f;
    [Tooltip("Açık: araya duvar girince konuşmaz.")]
    public bool hintNeedsClearView = true;

    [Header("Sounds (boş bırakılabilir, klip sürükle)")]
    [Tooltip("Kutunun kendi 3D Audio Source'u.")]
    public AudioSource boxSource;
    [Tooltip("Kapının kendi 3D Audio Source'u.")]
    public AudioSource gateSource;
    [Tooltip("Kapak açılırken.")]
    public AudioClip boxSound;
    public float boxVolume = 1f;
    [Tooltip("Işıklar sönerken, kutudan.")]
    public AudioClip lightsOffSound;
    public float lightsOffVolume = 1f;
    [Tooltip("Işıklar geri gelirken, kutudan.")]
    public AudioClip lightsOnSound;
    public float lightsOnVolume = 1f;
    [Tooltip("Zindan kapısından, kapının kendi sesine ek olarak.")]
    public AudioClip gateSound;
    public float gateSoundVolume = 1f;

    [Header("State (oyun sırasında izlemek için)")]
    public bool isOpen;
    public bool isDark;
    [Tooltip("Işıkların geri gelmesine kalan süre (saniye).")]
    public float darkLeft;
    public bool playerIsClose;
    [Tooltip("M kutudan bahsetti.")]
    public bool hintGiven;

    private Quaternion doorShut;
    private float doorAmount; // 0 = shut, 1 = open
    private float flickerLeft;
    private float lookTimer;
    private float signTimer;
    private readonly List<float> normalLights = new List<float>();
    private readonly List<float> normalSight = new List<float>();
    private readonly List<Material> normalLamps = new List<Material>();
    private GUIStyle style;

    private void Start()
    {
        if (player == null || interaction == null || alarm == null)
        {
            Debug.LogError("FuseBox: Player, Interaction ve Alarm Inspector'dan atanmalı.", this);
            enabled = false;
            return;
        }
        if (gate == null) Debug.LogWarning("FuseBox: Gate boş, kutu hiçbir kapıyı açmaz.", this);
        if (lights.Count == 0 || lights.Contains(null)) Debug.LogWarning("FuseBox: Lights listesi boş ya da içinde boş satır var.", this);
        if (lamps.Contains(null)) Debug.LogWarning("FuseBox: Lamps listesinde boş satır var.", this);
        if (guards.Count == 0 || guards.Contains(null)) Debug.LogWarning("FuseBox: Guards listesi boş ya da içinde boş satır var.", this);
        if (spyVision == null || spyVision.viewCamera == null) Debug.LogWarning("FuseBox: Spy Vision boş (ya da onun View Camera'sı), ünlem çıkmaz ve M konuşmaz.", this);
        if (briefingScreen == null) Debug.LogWarning("FuseBox: Briefing Screen boş, M kutudan bahsetmez.", this);

        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (door != null) doorShut = door.localRotation;
        foreach (Light lamp in lights) normalLights.Add(lamp != null ? lamp.intensity : 0f);
        foreach (Renderer lamp in lamps) normalLamps.Add(lamp != null ? lamp.sharedMaterial : null);
    }

    private void OnDisable()
    {
        if (isDark) LightsOn();
        ShowLights(1f);
    }

    private void Update()
    {
        // The mission started again: MissionManager has shut the gate.
        if (isOpen && gate != null && !gate.isOpen) Shut();

        MoveDoor();
        UpdateDarkness();
        UpdateHint();

        Vector3 toPlayer = player.position - transform.position;
        bool isInFront = Vector3.Dot(toPlayer, transform.forward) > 0f; // not through the wall behind the box
        bool canUse = !isOpen && isInFront && toPlayer.magnitude <= useDistance;
        if (canUse) interaction.KeepUseKey(); // E opens the box, not a platform behind it
        // A purple spot in the middle of the screen, a document or a hostage uses E first.
        playerIsClose = canUse && interaction.state == InteractionState.Free && interaction.target == null
            && interaction.enabled && !interaction.isUseKeyTaken;
        if (!playerIsClose || Keyboard.current == null) return;

        if (Keyboard.current[openKey].wasPressedThisFrame) Open();
    }

    public void Open()
    {
        if (isOpen) return;

        isOpen = true;
        PlayAt(boxSource, boxSound, boxVolume);
        if (comicWords != null) comicWords.Show(openWord, transform.position + Vector3.up * 0.8f);
        if (gate != null)
        {
            gate.Open();
            PlayAt(gateSource, gateSound, gateSoundVolume);
        }
        LightsOff();
    }

    // As at the beginning: the door is shut and the lights are on.
    private void Shut()
    {
        isOpen = false;
        if (isDark) LightsOn();
    }

    private void MoveDoor()
    {
        float wanted = isOpen ? 1f : 0f;
        if (door == null || doorAmount == wanted) return;

        doorAmount = Mathf.MoveTowards(doorAmount, wanted, Time.deltaTime / Mathf.Max(0.01f, doorTime));
        door.localRotation = doorShut * Quaternion.Euler(0f, doorAngle * Mathf.SmoothStep(0f, 1f, doorAmount), 0f);
    }

    // ---------- Darkness ----------

    private void LightsOff()
    {
        isDark = true;
        darkLeft = darkTime;
        flickerLeft = flickerTime;
        PlayAt(boxSource, lightsOffSound, lightsOffVolume);
        normalSight.Clear();
        foreach (EnemyGuard guard in guards)
        {
            normalSight.Add(guard != null ? guard.viewDistance : 0f);
            if (guard != null) guard.viewDistance *= darkSight;
        }
    }

    private void LightsOn()
    {
        isDark = false;
        darkLeft = 0f;
        flickerLeft = flickerTime;
        PlayAt(boxSource, lightsOnSound, lightsOnVolume);
        for (int i = 0; i < guards.Count && i < normalSight.Count; i++)
        {
            if (guards[i] != null) guards[i].viewDistance = normalSight[i];
        }
    }

    private void UpdateDarkness()
    {
        if (isDark && darkTime > 0f)
        {
            darkLeft -= Time.deltaTime;
            if (darkLeft <= 0f) LightsOn();
        }
        if (flickerLeft <= 0f) return; // nothing changes between two switches

        flickerLeft -= Time.deltaTime;
        bool isLit = flickerLeft > 0f ? Mathf.Repeat(flickerLeft * 9f, 1f) > 0.5f : !isDark;
        ShowLights(isLit ? 1f : lightLeft);
    }

    // 1 = as always.
    private void ShowLights(float amount)
    {
        for (int i = 0; i < lights.Count && i < normalLights.Count; i++)
        {
            if (lights[i] != null) lights[i].intensity = normalLights[i] * amount;
        }
        if (lampOffMaterial == null) return;
        for (int i = 0; i < lamps.Count && i < normalLamps.Count; i++)
        {
            if (lamps[i] != null) lamps[i].sharedMaterial = amount >= 1f ? normalLamps[i] : lampOffMaterial;
        }
    }

    // ---------- Spy vision ----------

    /// <summary>The box is shut and spy vision is on.</summary>
    private bool IsMarked
    {
        get { return !isOpen && alarm.isRunning && spyVision != null && spyVision.viewCamera != null && spyVision.amount > 0.5f; }
    }

    // M speaks once, when Bond has looked at the box for a moment.
    private void UpdateHint()
    {
        signTimer = IsMarked ? signTimer + Time.unscaledDeltaTime : 0f;
        if (hintGiven || !IsMarked || briefingScreen == null || briefingScreen.isPlaying || alarm.isAlert || !IsLookedAt())
        {
            lookTimer = 0f;
            return;
        }
        lookTimer += Time.deltaTime;
        if (lookTimer < hintLookTime) return;

        hintGiven = true;
        briefingScreen.Play(hint, hintVoice);
    }

    private bool IsLookedAt()
    {
        Transform eye = spyVision.viewCamera.transform;
        Vector3 way = transform.position - eye.position;
        if (Vector3.Distance(player.position, transform.position) > hintDistance || Vector3.Angle(eye.forward, way) > hintAngle) return false;
        if (!hintNeedsClearView) return true;

        RaycastHit block;
        if (!Physics.Linecast(eye.position, transform.position, out block, ~0, QueryTriggerInteraction.Ignore)) return true;
        return block.transform.IsChildOf(transform) || block.transform.IsChildOf(player);
    }

    private void PlayAt(AudioSource source, AudioClip clip, float volume)
    {
        if (source == null || clip == null) return;
        source.PlayOneShot(clip, volume * (sounds != null ? sounds.masterVolume : 1f));
    }

    private void OnGUI()
    {
        if (playerIsClose) interaction.DrawCrosshair(true, openPrompt);
        if (IsMarked && Time.timeScale > 0f && Event.current.type == EventType.Repaint) DrawSign();
    }

    // The same "!" as over the secret place (SecretPlaceMarker).
    private void DrawSign()
    {
        Camera view = spyVision.viewCamera;
        if (signRange > 0f && Vector3.Distance(player.position, transform.position) > signRange) return;
        Vector3 screen = view.WorldToScreenPoint(transform.position + Vector3.up * signHeight);
        if (screen.z < 0f) return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontStyle = FontStyle.Bold;
        }
        // Pops up like the comic words, then beats slowly.
        float scale = signTimer < 0.2f ? Mathf.Lerp(0.3f, 1.3f, signTimer / 0.2f) : 1f + 0.08f * Mathf.Sin(signTimer * 6f);
        style.fontSize = Mathf.Max(1, Mathf.RoundToInt(signSize * scale * Screen.height / 1080f));

        Rect rect = new Rect(screen.x - 300f, Screen.height - screen.y - 300f, 600f, 600f);
        style.normal.textColor = signOutlineColor;
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                if (x != 0 || y != 0) GUI.Label(new Rect(rect.x + x * signOutlineSize, rect.y + y * signOutlineSize, rect.width, rect.height), sign, style);
            }
        }
        style.normal.textColor = signColor;
        GUI.Label(rect, sign, style);
    }

    private void OnDrawGizmosSelected()
    {
        // The arrow away from the wall, a line to the gate and lines to the lights.
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(transform.position, transform.forward * 1.5f);
        Gizmos.color = Color.yellow;
        if (gate != null) Gizmos.DrawLine(transform.position, gate.transform.position);
        Gizmos.color = new Color(1f, 0.85f, 0.1f, 0.3f);
        foreach (Light lamp in lights)
        {
            if (lamp != null) Gizmos.DrawLine(transform.position, lamp.transform.position);
        }
    }
}
