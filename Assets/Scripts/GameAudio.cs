using UnityEngine;

/// <summary>
/// All music and sounds of the game in one place, in segments: drag a clip into its field and it plays at the right moment.
/// SkydiveIntro and PlayerInteraction say when. An empty field only gives a warning at the start.
/// Pause menu: the music goes on quietly, everything else stops. Slow motion: everything except the music gets deeper.
/// </summary>
public class GameAudio : MonoBehaviour
{
    [Header("PLANE EXPLOSION AND FALLING SEQUENCE")]
    [Tooltip("Uçağın içinde çalan müzik. Uçak patlayınca susar, yerine aşağıdaki Music gelir.")]
    public AudioClip planeMusic;
    [Range(0f, 1f)] public float planeMusicVolume = 0.5f;
    [Tooltip("Uçak hata / arıza sesi. Patlamaya kadar tekrar tekrar çalar.")]
    public AudioClip planeMalfunction;
    [Range(0f, 1f)] public float planeMalfunctionVolume = 0.4f;
    [Tooltip("Oyun başındaki ara sahnede M'in sesi. Yazısı ve videosu: BriefingScreen > Plane Briefing.")]
    public AudioClip planeBriefing;
    [Range(0f, 1f)] public float planeBriefingVolume = 1f;
    [Tooltip("Uçağın patlaması. İki kez çalar: önce eşyaların yanında kısık, sonra uçak parçalanırken tam.")]
    public AudioClip explosion;
    [Range(0f, 1f)] public float explosionVolume = 1f;
    [Tooltip("Düşerken süzülme / rüzgar sesi. Shift ile hızlanınca yükselir, paraşütte kısılır, inince susar.")]
    public AudioClip falling;
    [Range(0f, 1f)] public float fallingVolume = 0.8f;
    [Tooltip("Mor kutuyu (kanca) toplama sesi.")]
    public AudioClip pickUp;
    [Range(0f, 1f)] public float pickUpVolume = 0.8f;
    [Tooltip("Sarı kutuyu (paraşüt) toplama sesi.")]
    public AudioClip parachutePickUp;
    [Range(0f, 1f)] public float parachutePickUpVolume = 0.8f;
    [Tooltip("Paraşütün açılması. Toplama sesiyle birlikte çalar.")]
    public AudioClip parachute;
    [Range(0f, 1f)] public float parachuteVolume = 0.9f;

    [Header("LANDING")]
    [Tooltip("Paraşütle yere inmek.")]
    public AudioClip landing;
    [Range(0f, 1f)] public float landingVolume = 0.9f;
    [Tooltip("İnince M'in sesi. Yazısı ve videosu: BriefingScreen > Landing Briefing.")]
    public AudioClip landingBriefing;
    [Range(0f, 1f)] public float landingBriefingVolume = 1f;

    [Header("WHOLE GAME")]
    [Tooltip("Uçaktan sonra bütün oyun boyunca çalan müzik. Plane Music boşsa uçakta da bu çalar.")]
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.5f;
    [Tooltip("Orman gecesi (rüzgar, cırcır böceği...). Paraşüt açılınca yavaşça gelir, sonra hep çalar.")]
    public AudioClip ambience;
    [Range(0f, 1f)] public float ambienceVolume = 0.6f;
    [Tooltip("Kancayı atmak (havada ve yerde).")]
    public AudioClip grapple;
    [Range(0f, 1f)] public float grappleVolume = 0.8f;

    [Header("Mix")]
    [Tooltip("Buradaki bütün seslerin ortak yüksekliği.")]
    [Range(0f, 1f)] public float masterVolume = 1f;
    [Tooltip("Pause menüsünde müziğin yüksekliği bununla çarpılır. 0 = müzik de susar.")]
    [Range(0f, 1f)] public float pausedMusic = 0.35f;
    [Tooltip("M konuşurken müziğin ve arıza sesinin yüksekliği bununla çarpılır, sesi duyulsun diye.")]
    [Range(0f, 1f)] public float loweredByVoice = 0.4f;
    [Tooltip("Yavaş çekimde müzik dışındaki seslerin kalınlığı. 1 = değişmez, küçük = daha kalın ve yavaş.")]
    [Range(0.1f, 1f)] public float slowMotionPitch = 0.5f;
    [Tooltip("Sürekli seslerin açılıp kısılma süresi (saniye).")]
    public float loopFadeTime = 1.5f;

    [Header("Audio Sources (Inspector'dan ata)")]
    public AudioSource planeMusicSource;
    public AudioSource malfunctionSource;
    public AudioSource voiceSource;
    public AudioSource musicSource;
    public AudioSource ambienceSource;
    public AudioSource fallingSource;
    public AudioSource effectSource;

    [Header("State (oyun sırasında izlemek için)")]
    [Tooltip("Açıkken uçak müziği ve arıza sesi çalar. SkydiveIntro ayarlar.")]
    public bool inPlane;
    [Tooltip("0 = orman sesi yok, 1 = tam. SkydiveIntro ayarlar.")]
    public float ambienceAmount;
    [Tooltip("0 = rüzgar yok, 1 = en hızlı düşüş. SkydiveIntro ayarlar.")]
    public float fallingAmount;

    private void Start()
    {
        if (planeMusicSource == null || malfunctionSource == null || voiceSource == null
            || musicSource == null || ambienceSource == null || fallingSource == null || effectSource == null)
        {
            Debug.LogWarning("GameAudio: yedi Audio Source da Inspector'dan atanmalı. Ses çalmaz.", this);
            enabled = false;
            return;
        }

        string empty = "";
        if (planeMusic == null) empty += " Plane Music,";
        if (planeMalfunction == null) empty += " Plane Malfunction,";
        if (planeBriefing == null) empty += " Plane Briefing,";
        if (explosion == null) empty += " Explosion,";
        if (falling == null) empty += " Falling,";
        if (pickUp == null) empty += " Pick Up,";
        if (parachutePickUp == null) empty += " Parachute Pick Up,";
        if (parachute == null) empty += " Parachute,";
        if (landing == null) empty += " Landing,";
        if (landingBriefing == null) empty += " Landing Briefing,";
        if (music == null) empty += " Music,";
        if (ambience == null) empty += " Ambience,";
        if (grapple == null) empty += " Grapple,";
        if (empty != "") Debug.LogWarning("GameAudio: şu ses alanları boş, bunlar çalmaz:" + empty.TrimEnd(','), this);

        // The pause menu pauses all other sound.
        planeMusicSource.ignoreListenerPause = true;
        musicSource.ignoreListenerPause = true;
        StartLoop(planeMusicSource, planeMusic);
        StartLoop(malfunctionSource, planeMalfunction);
        StartLoop(ambienceSource, ambience);
        StartLoop(fallingSource, falling);
        musicSource.clip = music;
        musicSource.loop = true;
        musicSource.volume = 0f;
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
        float voice = voiceSource.isPlaying ? loweredByVoice : 1f;
        float musicAmount = (AudioListener.pause ? pausedMusic : 1f) * voice * masterVolume;
        bool planeMusicOn = inPlane && planeMusic != null;
        planeMusicSource.volume = Mathf.MoveTowards(planeMusicSource.volume, planeMusicOn ? planeMusicVolume * musicAmount : 0f, step);
        malfunctionSource.volume = Mathf.MoveTowards(malfunctionSource.volume, inPlane ? planeMalfunctionVolume * voice * masterVolume : 0f, step);
        if (!planeMusicOn && music != null && !musicSource.isPlaying) musicSource.Play(); // from its beginning when the plane is gone
        musicSource.volume = Mathf.MoveTowards(musicSource.volume, planeMusicOn ? 0f : musicVolume * musicAmount, step);
        ambienceSource.volume = Mathf.MoveTowards(ambienceSource.volume, ambienceVolume * ambienceAmount * masterVolume, step);
        fallingSource.volume = Mathf.MoveTowards(fallingSource.volume, fallingVolume * fallingAmount * masterVolume, step);

        bool slow = Time.timeScale > 0f && Time.timeScale < 0.99f;
        float pitch = Mathf.MoveTowards(effectSource.pitch, slow ? slowMotionPitch : 1f, Time.unscaledDeltaTime * 3f);
        effectSource.pitch = pitch;
        malfunctionSource.pitch = pitch;
        ambienceSource.pitch = pitch;
        fallingSource.pitch = pitch;
    }

    /// <summary>strength 1 = full volume.</summary>
    public void PlayExplosion(float strength) { PlayOnce(explosion, explosionVolume * strength); }
    public void PlayPickUp() { PlayOnce(pickUp, pickUpVolume); }
    public void PlayGrapple() { PlayOnce(grapple, grappleVolume); }
    public void PlayParachutePickUp() { PlayOnce(parachutePickUp, parachutePickUpVolume); }
    public void PlayParachute() { PlayOnce(parachute, parachuteVolume); }
    public void PlayLanding() { PlayOnce(landing, landingVolume); }

    /// <summary>M's voice; BriefingScreen starts and stops it. One voice at a time.</summary>
    public void PlayVoice(AudioClip clip)
    {
        if (voiceSource == null) return;

        voiceSource.Stop();
        voiceSource.clip = clip;
        voiceSource.volume = (clip == landingBriefing ? landingBriefingVolume : planeBriefingVolume) * masterVolume;
        if (clip != null) voiceSource.Play();
    }

    public void StopVoice()
    {
        if (voiceSource != null) voiceSource.Stop();
    }

    private void PlayOnce(AudioClip clip, float volume)
    {
        if (clip != null && effectSource != null) effectSource.PlayOneShot(clip, volume * masterVolume);
    }
}
