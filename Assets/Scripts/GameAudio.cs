using UnityEngine;

/// <summary>
/// All music and sounds of the game in one place: drag a clip into its field and it plays at the right moment.
/// SkydiveIntro and PlayerInteraction say when. An empty field only gives a warning at the start.
/// Pause menu: the music goes on quietly, everything else stops. Slow motion: everything except the music gets deeper.
/// </summary>
public class GameAudio : MonoBehaviour
{
    [Header("Music and loops (sürekli çalar)")]
    [Tooltip("Arka planda çalan müzik. Oyun başlayınca başlar, bitince baştan çalar.")]
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.5f;
    [Tooltip("Orman gecesi (rüzgar, cırcır böceği...). Paraşüt açılınca yavaşça gelir, sonra hep çalar.")]
    public AudioClip ambience;
    [Range(0f, 1f)] public float ambienceVolume = 0.6f;
    [Tooltip("Düşerken kulakta uğuldayan rüzgar. Shift ile hızlanınca yükselir, paraşütte kısılır, inince susar.")]
    public AudioClip falling;
    [Range(0f, 1f)] public float fallingVolume = 0.8f;

    [Header("Sounds (bir kez çalar)")]
    [Tooltip("Uçağın patlaması. İki kez çalar: önce eşyaların yanında kısık, sonra uçak parçalanırken tam.")]
    public AudioClip explosion;
    [Range(0f, 1f)] public float explosionVolume = 1f;
    [Tooltip("Mor veya sarı kutuyu almak.")]
    public AudioClip pickUp;
    [Range(0f, 1f)] public float pickUpVolume = 0.8f;
    [Tooltip("Kancayı atmak (havada ve yerde).")]
    public AudioClip grapple;
    [Range(0f, 1f)] public float grappleVolume = 0.8f;
    [Tooltip("Paraşütün açılması.")]
    public AudioClip parachute;
    [Range(0f, 1f)] public float parachuteVolume = 0.9f;
    [Tooltip("Paraşütle yere inmek.")]
    public AudioClip landing;
    [Range(0f, 1f)] public float landingVolume = 0.9f;

    [Header("Mix")]
    [Tooltip("Buradaki bütün seslerin ortak yüksekliği.")]
    [Range(0f, 1f)] public float masterVolume = 1f;
    [Tooltip("Pause menüsünde müziğin yüksekliği bununla çarpılır. 0 = müzik de susar.")]
    [Range(0f, 1f)] public float pausedMusic = 0.35f;
    [Tooltip("Yavaş çekimde müzik dışındaki seslerin kalınlığı. 1 = değişmez, küçük = daha kalın ve yavaş.")]
    [Range(0.1f, 1f)] public float slowMotionPitch = 0.5f;
    [Tooltip("Sürekli seslerin açılıp kısılma süresi (saniye).")]
    public float loopFadeTime = 1.5f;

    [Header("Audio Sources (Inspector'dan ata)")]
    public AudioSource musicSource;
    public AudioSource ambienceSource;
    public AudioSource fallingSource;
    public AudioSource effectSource;

    [Header("State (oyun sırasında izlemek için)")]
    [Tooltip("0 = orman sesi yok, 1 = tam. SkydiveIntro ayarlar.")]
    public float ambienceAmount;
    [Tooltip("0 = rüzgar yok, 1 = en hızlı düşüş. SkydiveIntro ayarlar.")]
    public float fallingAmount;

    private void Start()
    {
        if (musicSource == null || ambienceSource == null || fallingSource == null || effectSource == null)
        {
            Debug.LogWarning("GameAudio: dört Audio Source da Inspector'dan atanmalı. Ses çalmaz.", this);
            enabled = false;
            return;
        }

        string empty = "";
        if (music == null) empty += " Music,";
        if (ambience == null) empty += " Ambience,";
        if (falling == null) empty += " Falling,";
        if (explosion == null) empty += " Explosion,";
        if (pickUp == null) empty += " Pick Up,";
        if (grapple == null) empty += " Grapple,";
        if (parachute == null) empty += " Parachute,";
        if (landing == null) empty += " Landing,";
        if (empty != "") Debug.LogWarning("GameAudio: şu ses alanları boş, bunlar çalmaz:" + empty.TrimEnd(','), this);

        musicSource.ignoreListenerPause = true; // the pause menu pauses all other sound
        StartLoop(musicSource, music);
        StartLoop(ambienceSource, ambience);
        StartLoop(fallingSource, falling);
        musicSource.volume = musicVolume * masterVolume;
    }

    private void StartLoop(AudioSource source, AudioClip clip)
    {
        source.clip = clip;
        source.loop = true;
        source.volume = 0f;
        if (clip != null) source.Play();
    }

    // Real time (unscaled), so fades also work in the pause menu and in slow motion.
    private void Update()
    {
        float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, loopFadeTime);
        float musicGoal = musicVolume * (AudioListener.pause ? pausedMusic : 1f);
        musicSource.volume = Mathf.MoveTowards(musicSource.volume, musicGoal * masterVolume, step);
        ambienceSource.volume = Mathf.MoveTowards(ambienceSource.volume, ambienceVolume * ambienceAmount * masterVolume, step);
        fallingSource.volume = Mathf.MoveTowards(fallingSource.volume, fallingVolume * fallingAmount * masterVolume, step);

        bool slow = Time.timeScale > 0f && Time.timeScale < 0.99f;
        float pitch = Mathf.MoveTowards(effectSource.pitch, slow ? slowMotionPitch : 1f, Time.unscaledDeltaTime * 3f);
        effectSource.pitch = pitch;
        ambienceSource.pitch = pitch;
        fallingSource.pitch = pitch;
    }

    /// <summary>strength 1 = full volume.</summary>
    public void PlayExplosion(float strength) { PlayOnce(explosion, explosionVolume * strength); }
    public void PlayPickUp() { PlayOnce(pickUp, pickUpVolume); }
    public void PlayGrapple() { PlayOnce(grapple, grappleVolume); }
    public void PlayParachute() { PlayOnce(parachute, parachuteVolume); }
    public void PlayLanding() { PlayOnce(landing, landingVolume); }

    private void PlayOnce(AudioClip clip, float volume)
    {
        if (clip != null && effectSource != null) effectSource.PlayOneShot(clip, volume * masterVolume);
    }
}
