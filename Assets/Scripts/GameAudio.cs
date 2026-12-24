using System.Collections.Generic;
using UnityEngine;

public enum MusicSection
{
    Plane,
    Falling,
    Parachute,
    Game,
    None
}

/// <summary>
/// All music and sounds of the game in one place, in segments: drag a clip into its field and it plays at the right moment.
/// SkydiveIntro and PlayerInteraction say when. An empty field only gives a warning at the start.
/// Only one music plays at a time, the one of the current section; the next one fades in while the old one fades out.
/// Pause menu: its own music, which has been running silently since the start. Everything else stops.
/// Slow motion: everything except the music gets deeper.
/// </summary>
public class GameAudio : MonoBehaviour
{
    [Header("MUSIC (aynı anda sadece biri çalar, M'in sesi bundan bağımsız)")]
    [Tooltip("1) Uçağın içinde. Uçak patlayınca susar.")]
    public AudioClip planeMusic;
    [Range(0f, 1f)] public float planeMusicVolume = 0.5f;
    [Tooltip("2) Düşerken, kancayı ve paraşütü ararken. Paraşüt alınınca susar.")]
    public AudioClip fallingMusic;
    [Range(0f, 1f)] public float fallingMusicVolume = 0.8f;
    [Tooltip("3) Paraşütü alınca başlar. Bir kez çalar, inince de kesilmez; M'in iniş konuşması bitince yavaşça susar (Landing Fade Time).")]
    public AudioClip parachuteMusic;
    [Range(0f, 1f)] public float parachuteMusicVolume = 0.5f;
    [Tooltip("4) M'in iniş konuşmasından sonra çalar, sadece Play Game Music açıksa.")]
    public AudioClip gameMusic;
    [Range(0f, 1f)] public float gameMusicVolume = 0.5f;
    [Tooltip("Kapalı: M'in iniş konuşmasından sonra sadece Ambience duyulur. Açık: Game Music de başlar.")]
    public bool playGameMusic;
    [Tooltip("Pause ekranının müziği. Oyun başından beri sessizce ilerler, pause açılınca kaldığı yerden duyulur. Boşsa pause'da oyunun müziği kısık devam eder.")]
    public AudioClip pauseMusic;
    [Range(0f, 1f)] public float pauseMusicVolume = 0.5f;

    [Header("PLANE EXPLOSION AND FALLING SEQUENCE")]
    [Tooltip("Uçak hata / arıza sesi. Patlamaya kadar tekrar tekrar çalar.")]
    public AudioClip planeMalfunction;
    [Range(0f, 1f)] public float planeMalfunctionVolume = 0.4f;
    [Tooltip("Oyun başındaki ara sahnede M'in sesi. Yazısı ve videosu: BriefingScreen > Plane Briefing.")]
    public AudioClip planeBriefing;
    [Range(0f, 1f)] public float planeBriefingVolume = 1f;
    [Tooltip("Uçağın patlaması. İki kez çalar: önce eşyaların yanında kısık, sonra uçak parçalanırken tam.")]
    public AudioClip explosion;
    [Range(0f, 1f)] public float explosionVolume = 1f;
    [Tooltip("Düşerken süzülme / rüzgar sesi (müzik değil). Shift ile hızlanınca yükselir, paraşütte kısılır, inince susar.")]
    public AudioClip fallingWind;
    [Range(0f, 1f)] public float fallingWindVolume = 0.8f;
    [Tooltip("Grappling gun'ı toplama sesi.")]
    public AudioClip pickUp;
    [Range(0f, 1f)] public float pickUpVolume = 0.8f;
    [Tooltip("Sarı kutuyu (paraşüt) toplama sesi.")]
    public AudioClip parachutePickUp;
    [Range(0f, 1f)] public float parachutePickUpVolume = 0.8f;
    [Tooltip("Yanan enkazın Bond'a çarpması.")]
    public AudioClip debrisHit;
    [Range(0f, 1f)] public float debrisHitVolume = 0.9f;
    [Tooltip("Quick time event başlarken çalar: sağdan kaya, soldan kaya, kamyon ve paraşüt. Yavaş çekimde kalınlaşmaz.")]
    public AudioClip quickTimeStart;
    [Range(0f, 1f)] public float quickTimeStartVolume = 1f;
    [Tooltip("Kamyonun çöp duvarına çarpması.")]
    public AudioClip truckCrash;
    [Range(0f, 1f)] public float truckCrashVolume = 1f;
    [Tooltip("Paraşütün açılması. Toplama sesiyle birlikte çalar.")]
    public AudioClip parachute;
    [Range(0f, 1f)] public float parachuteVolume = 0.9f;

    [Header("BOND")]
    [Tooltip("Bond'un canı acıyınca çıkardığı sesler. Enkazın çarpma sesi ayrı: Debris Hit.")]
    public SoundSet hurt = new SoundSet();
    [Tooltip("Canı bitince (K.O.) çıkardığı ses. Boşsa Hurt seslerinden biri çalar.")]
    public AudioClip death;
    [Range(0f, 1f)] public float deathVolume = 1f;

    [Header("FOOTSTEPS AND CLIMBING (ne zaman: Player > Footstep Sounds)")]
    [Tooltip("Kale, merdiven, tünel ve arazi olmayan her zemin.")]
    public SoundSet stoneSteps = new SoundSet();
    [Tooltip("Orman zemini ve ağaç dalları.")]
    public SoundSet dirtSteps = new SoundSet();
    [Tooltip("Uçağın içi.")]
    public SoundSet metalSteps = new SoundSet();
    [Tooltip("Asılı durduğu kenardan yukarı tırmanırken.")]
    public SoundSet climb = new SoundSet();

    [Header("LANDING")]
    [Tooltip("Paraşütle yere inmek. Bu çalarken müzik susar, bitince yavaşça geri gelir.")]
    public AudioClip landing;
    [Range(0f, 1f)] public float landingVolume = 0.9f;
    [Tooltip("İnince M'in sesi. Yazısı ve videosu: BriefingScreen > Landing Briefing.")]
    public AudioClip landingBriefing;
    [Range(0f, 1f)] public float landingBriefingVolume = 1f;

    [Header("M CODEC (oyunda M'ye basınca)")]
    [Tooltip("M'yi ararken çalan çağrı sesi. Bir kez çalar, bitince M açar.")]
    public AudioClip codecCall;
    [Range(0f, 1f)] public float codecCallVolume = 0.8f;
    [Tooltip("M'in görev sırasındaki konuşmalarının yüksekliği. Klipler: CodecScreen > Lines > Voice.")]
    [Range(0f, 1f)] public float codecVolume = 1f;

    [Header("WHOLE GAME")]
    [Tooltip("Orman gecesi (rüzgar, cırcır böceği...). M'in iniş konuşması bitince yavaşça gelir, sonra hep çalar.")]
    public AudioClip ambience;
    [Range(0f, 1f)] public float ambienceVolume = 0.6f;
    [Tooltip("Ambience'ın üstüne kısık çalan böcek sesleri. Onunla birlikte gelir.")]
    public AudioClip forestLife;
    [Range(0f, 1f)] public float forestLifeVolume = 0.2f;
    [Tooltip("Arada bir, sağdan veya soldan öten baykuş.")]
    public AudioClip owl;
    [Range(0f, 1f)] public float owlVolume = 0.4f;
    [Tooltip("İki baykuş sesi arasındaki en kısa ve en uzun süre (saniye).")]
    public Vector2 owlPause = new Vector2(25f, 60f);

    [Header("CASTLE")]
    [Tooltip("Spot ışıklarının elektrik uğultusu. Sadece yanlarındayken duyulur.")]
    public AudioClip lightHum;
    [Range(0f, 1f)] public float lightHumVolume = 0.35f;
    [Tooltip("Yerdeki iki spot ışığının jeneratörü.")]
    public AudioClip machineHum;
    [Range(0f, 1f)] public float machineHumVolume = 0.5f;
    [Tooltip("Alarm sireni. Is Alarm açıkken çalar (düşmanlar SetAlarm ile açar).")]
    public AudioClip siren;
    [Range(0f, 1f)] public float sirenVolume = 0.5f;
    [Tooltip("Yukarı açılan kale kapısı. Kapının kendi scripti PlayGateRaise ile çalar.")]
    public AudioClip gateRaise;
    [Tooltip("Aşağı açılan kale kapısı. Kapının kendi scripti PlayGateLower ile çalar.")]
    public AudioClip gateLower;
    [Range(0f, 1f)] public float gateVolume = 0.8f;

    [Header("GRAPPLING GUN (havada ve yerde)")]
    [Tooltip("Ateş etme: kanca silahtan çıkarken.")]
    public AudioClip grappleFire;
    [Range(0f, 1f)] public float grappleFireVolume = 0.8f;
    [Tooltip("Çarpma: kanca hedefe değince.")]
    public AudioClip grappleHit;
    [Range(0f, 1f)] public float grappleHitVolume = 0.8f;
    [Tooltip("Çekme / wind: Bond çekilirken tekrar tekrar çalar, çekilme bitince susar.")]
    public AudioClip grappleWind;
    [Range(0f, 1f)] public float grappleWindVolume = 0.7f;
    [Tooltip("Reload: kanca bırakılınca. Reload süresi: Player > Player Interaction > Reload Time.")]
    public AudioClip grappleReload;
    [Range(0f, 1f)] public float grappleReloadVolume = 0.8f;

    [Header("Mix")]
    [Tooltip("Buradaki bütün seslerin ortak yüksekliği.")]
    [Range(0f, 1f)] public float masterVolume = 1f;
    [Tooltip("Pause Music boşken: oyunun müziği pause'da bununla çarpılır. 0 = susar.")]
    [Range(0f, 1f)] public float pausedMusic = 0.35f;
    [Tooltip("M konuşurken müziğin ve arıza sesinin yüksekliği bununla çarpılır, sesi duyulsun diye.")]
    [Range(0f, 1f)] public float loweredByVoice = 0.2f;
    [Tooltip("Yavaş çekimde müzik dışındaki seslerin kalınlığı. 1 = değişmez, küçük = daha kalın ve yavaş.")]
    [Range(0.1f, 1f)] public float slowMotionPitch = 0.5f;
    [Tooltip("Quick time event sırasında düşüş müziğinin yüksekliği bununla çarpılır. 0 = susar, 1 = kısılmaz.")]
    [Range(0f, 1f)] public float quickTimeMusic = 0.35f;
    [Tooltip("Quick time event sırasında müzikte bundan ince sesler duyulmaz (hertz). Küçük = daha boğuk.")]
    public float quickTimeCutoff = 600f;
    [Tooltip("Müziğin boğuklaşma ve geri gelme süresi (saniye).")]
    public float quickTimeFade = 0.3f;
    [Tooltip("Müziklerin ve sürekli seslerin birbirine geçme süresi (saniye).")]
    public float loopFadeTime = 1.5f;
    [Tooltip("M'in iniş konuşması bitince paraşüt müziğinin susma ve Ambience'ın gelme süresi (saniye).")]
    public float landingFadeTime = 4f;
    [Tooltip("Pause açılıp kapanınca müziklerin birbirine geçme süresi (saniye).")]
    public float pauseFadeTime = 0.6f;

    [Header("Audio Sources (Inspector'dan ata)")]
    public AudioSource planeMusicSource;
    public AudioSource fallingMusicSource;
    [Tooltip("Falling Music Source'un yanındaki Audio Low Pass Filter. Quick time event'te müziği boğuklaştırır.")]
    public AudioLowPassFilter fallingMusicFilter;
    public AudioSource parachuteMusicSource;
    public AudioSource gameMusicSource;
    public AudioSource pauseMusicSource;
    public AudioSource malfunctionSource;
    public AudioSource voiceSource;
    [Tooltip("Oyundaki diğer konuşmalar: rehineler, ölüm ekranı. Output'u mixer'ın Voice grubu.")]
    public AudioSource talkSource;
    public AudioSource ambienceSource;
    public AudioSource windSource;
    public AudioSource effectSource;
    [Tooltip("Kancanın çekme sesi.")]
    public AudioSource grappleWindSource;
    [Tooltip("Numaralı sesler sırayla bunlardan çalar, böylece her birinin tonu ayrı olabilir.")]
    public List<AudioSource> setSources = new List<AudioSource>();
    public AudioSource forestLifeSource;
    public AudioSource owlSource;
    public AudioSource sirenSource;
    [Tooltip("Spot ışıklarının üstündeki 3D kaynaklar.")]
    public List<AudioSource> lightHumSources = new List<AudioSource>();
    [Tooltip("Yerdeki spot ışıklarının yanındaki 3D kaynaklar.")]
    public List<AudioSource> machineHumSources = new List<AudioSource>();

    [Header("State (oyun sırasında izlemek için)")]
    [Tooltip("Hangi bölümün müziği çalıyor. SkydiveIntro ayarlar.")]
    public MusicSection section = MusicSection.Game;
    [Tooltip("0 = orman sesi yok, 1 = tam. SkydiveIntro ayarlar.")]
    public float ambienceAmount;
    [Tooltip("0 = rüzgar yok, 1 = en hızlı düşüş. SkydiveIntro ayarlar.")]
    public float fallingAmount;
    [Tooltip("Açık: kanca Bond'u çekiyor. PlayerInteraction ve SkydiveIntro ayarlar.")]
    public bool isPulling;
    [Tooltip("Açık: quick time event var, müzik kısık ve boğuk. SkydiveIntro ayarlar.")]
    public bool isQuickTime;
    [Tooltip("Açık: siren çalar. SetAlarm ayarlar.")]
    public bool isAlarm;
    [Tooltip("İniş sesi bitene kadar müziğin sustuğu süre (saniye).")]
    public float landingTimeLeft;

    private bool parachuteMusicStarted;
    private int nextSetSource;
    private float quickTimeAmount; // 0 = normal music, 1 = quiet and muffled
    private float owlTimer;
    private float parachuteFadeSpeed;

    private void Start()
    {
        if (planeMusicSource == null || fallingMusicSource == null || parachuteMusicSource == null || gameMusicSource == null
            || pauseMusicSource == null || malfunctionSource == null || voiceSource == null
            || ambienceSource == null || windSource == null || effectSource == null)
        {
            Debug.LogWarning("GameAudio: on Audio Source da Inspector'dan atanmalı. Ses çalmaz.", this);
            enabled = false;
            return;
        }

        string empty = "";
        if (planeMusic == null) empty += " Plane Music,";
        if (fallingMusic == null) empty += " Falling Music,";
        if (parachuteMusic == null) empty += " Parachute Music,";
        if (gameMusic == null) empty += " Game Music,";
        if (pauseMusic == null) empty += " Pause Music,";
        if (planeMalfunction == null) empty += " Plane Malfunction,";
        if (planeBriefing == null) empty += " Plane Briefing,";
        if (explosion == null) empty += " Explosion,";
        if (fallingWind == null) empty += " Falling Wind,";
        if (pickUp == null) empty += " Pick Up,";
        if (parachutePickUp == null) empty += " Parachute Pick Up,";
        if (debrisHit == null) empty += " Debris Hit,";
        if (quickTimeStart == null) empty += " Quick Time Start,";
        if (truckCrash == null) empty += " Truck Crash,";
        if (codecCall == null) empty += " Codec Call,";
        if (parachute == null) empty += " Parachute,";
        if (hurt.clips.Count == 0) empty += " Hurt,";
        if (stoneSteps.clips.Count == 0) empty += " Stone Steps,";
        if (dirtSteps.clips.Count == 0) empty += " Dirt Steps,";
        if (metalSteps.clips.Count == 0) empty += " Metal Steps,";
        if (climb.clips.Count == 0) empty += " Climb,";
        if (forestLife == null) empty += " Forest Life,";
        if (owl == null) empty += " Owl,";
        if (lightHum == null) empty += " Light Hum,";
        if (machineHum == null) empty += " Machine Hum,";
        if (siren == null) empty += " Siren,";
        if (gateRaise == null) empty += " Gate Raise,";
        if (gateLower == null) empty += " Gate Lower,";
        if (death == null) empty += " Death,";
        if (landing == null) empty += " Landing,";
        if (landingBriefing == null) empty += " Landing Briefing,";
        if (ambience == null) empty += " Ambience,";
        if (grappleFire == null) empty += " Grapple Fire,";
        if (grappleHit == null) empty += " Grapple Hit,";
        if (grappleWind == null) empty += " Grapple Wind,";
        if (grappleReload == null) empty += " Grapple Reload,";
        if (empty != "") Debug.LogWarning("GameAudio: şu ses alanları boş, bunlar çalmaz:" + empty.TrimEnd(','), this);

        if (fallingMusicFilter == null) Debug.LogWarning("GameAudio: Falling Music Filter boş, müzik quick time event'te kısılır ama boğuklaşmaz.", this);
        else fallingMusicFilter.enabled = false;

        if (grappleWindSource == null) Debug.LogWarning("GameAudio: Grapple Wind Source boş, kancanın çekme sesi çalmaz.", this);

        if (setSources.Count == 0 || setSources.Contains(null)) Debug.LogWarning("GameAudio: Set Sources boş veya eksik, adım, tırmanma ve acı sesleri çalmaz.", this);
        if (forestLifeSource == null || owlSource == null || sirenSource == null) Debug.LogWarning("GameAudio: Forest Life, Owl ve Siren Source atanmalı, yoksa o sesler çalmaz.", this);

        SetUpMusic(planeMusicSource, planeMusic);
        SetUpMusic(fallingMusicSource, fallingMusic);
        SetUpMusic(parachuteMusicSource, parachuteMusic);
        parachuteMusicSource.loop = false;
        SetUpMusic(gameMusicSource, gameMusic);
        SetUpMusic(pauseMusicSource, pauseMusic);
        if (pauseMusic != null) pauseMusicSource.Play(); // silent, but it goes on all the time
        StartLoop(malfunctionSource, planeMalfunction);
        StartLoop(ambienceSource, ambience);
        StartLoop(windSource, fallingWind);
        if (forestLifeSource != null) StartLoop(forestLifeSource, forestLife);
        StartHums(lightHumSources, lightHum, lightHumVolume);
        StartHums(machineHumSources, machineHum, machineHumVolume);
        owlTimer = Random.Range(owlPause.x, owlPause.y);
    }

    // The pause menu pauses all other sound, so the music has to ignore that.
    private void SetUpMusic(AudioSource source, AudioClip clip)
    {
        source.clip = clip;
        source.loop = true;
        source.volume = 0f;
        source.ignoreListenerPause = true;
    }

    private void StartLoop(AudioSource source, AudioClip clip)
    {
        source.clip = clip;
        source.loop = true;
        source.volume = 0f;
        if (clip != null) source.Play();
    }

    // These stand in the world: Unity makes them quieter with the distance.
    private void StartHums(List<AudioSource> sources, AudioClip clip, float volume)
    {
        foreach (AudioSource source in sources)
        {
            if (source == null) continue;
            StartLoop(source, clip);
            source.volume = volume * masterVolume;
            if (clip != null) source.time = Random.Range(0f, clip.length); // not all in step
        }
    }

    // Real time (unscaled), so fades also work in the pause menu and in slow motion.
    private void Update()
    {
        float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, loopFadeTime);
        bool talks = voiceSource.isPlaying || (talkSource != null && talkSource.isPlaying); // the end screens use the second one
        float voice = talks ? loweredByVoice : 1f;
        UpdateMusic(voice * masterVolume, step);
        bool inPlane = section == MusicSection.Plane;
        malfunctionSource.volume = Mathf.MoveTowards(malfunctionSource.volume, inPlane ? planeMalfunctionVolume * voice * masterVolume : 0f, step);
        float ambienceStep = AudioListener.pause ? 0f : ambienceVolume * masterVolume * Time.unscaledDeltaTime / Mathf.Max(0.01f, landingFadeTime);
        ambienceSource.volume = Mathf.MoveTowards(ambienceSource.volume, ambienceVolume * ambienceAmount * masterVolume, ambienceStep);
        windSource.volume = Mathf.MoveTowards(windSource.volume, fallingWindVolume * fallingAmount * masterVolume, step);

        bool slow = Time.timeScale > 0f && Time.timeScale < 0.99f;
        float pitch = Mathf.MoveTowards(effectSource.pitch, slow ? slowMotionPitch : 1f, Time.unscaledDeltaTime * 3f);
        effectSource.pitch = pitch;
        malfunctionSource.pitch = pitch;
        ambienceSource.pitch = pitch;
        windSource.pitch = pitch;
        UpdateGrappleWind(pitch);
        if (!AudioListener.pause) UpdateNight(pitch);
    }

    private void UpdateNight(float pitch)
    {
        if (forestLifeSource != null)
        {
            // Goes up and down together with the ambience.
            float share = ambienceVolume > 0f ? ambienceSource.volume / ambienceVolume : 0f;
            forestLifeSource.volume = forestLifeVolume * share;
            forestLifeSource.pitch = pitch;
        }

        if (owlSource != null && owl != null && ambienceAmount > 0f)
        {
            owlTimer -= Time.deltaTime;
            if (owlTimer <= 0f)
            {
                owlTimer = owl.length + Random.Range(owlPause.x, owlPause.y);
                owlSource.clip = owl;
                owlSource.panStereo = Random.Range(-0.7f, 0.7f);
                owlSource.volume = owlVolume * masterVolume * Random.Range(0.5f, 1f);
                owlSource.Play();
            }
        }

        if (sirenSource != null && siren != null)
        {
            if (isAlarm && !sirenSource.isPlaying)
            {
                sirenSource.clip = siren;
                sirenSource.loop = true;
                sirenSource.volume = 0f;
                sirenSource.Play();
            }
            sirenSource.volume = Mathf.MoveTowards(sirenSource.volume, isAlarm ? sirenVolume * masterVolume : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, loopFadeTime));
            if (!isAlarm && sirenSource.isPlaying && sirenSource.volume <= 0f) sirenSource.Stop();
        }
    }

    // Starts from the beginning with every pull. A very short fade at the end, so it does not click.
    private void UpdateGrappleWind(float pitch)
    {
        if (grappleWindSource == null || grappleWind == null || AudioListener.pause) return;

        grappleWindSource.pitch = pitch;
        if (isPulling)
        {
            grappleWindSource.volume = grappleWindVolume * masterVolume;
            if (grappleWindSource.isPlaying) return;
            grappleWindSource.clip = grappleWind;
            grappleWindSource.loop = true;
            grappleWindSource.Play();
        }
        else if (grappleWindSource.isPlaying)
        {
            grappleWindSource.volume = Mathf.MoveTowards(grappleWindSource.volume, 0f, Time.unscaledDeltaTime / 0.1f);
            if (grappleWindSource.volume <= 0f) grappleWindSource.Stop();
        }
    }

    private void UpdateMusic(float amount, float step)
    {
        bool paused = AudioListener.pause;
        if (!paused) landingTimeLeft = Mathf.Max(0f, landingTimeLeft - Time.unscaledDeltaTime);

        // The pause music goes up and the game music goes down, and the other way round when the menu closes.
        float pauseStep = Time.unscaledDeltaTime / Mathf.Max(0.01f, pauseFadeTime);
        pauseMusicSource.volume = Mathf.MoveTowards(pauseMusicSource.volume, paused ? pauseMusicVolume * masterVolume : 0f, pauseStep);
        bool pauseMusicHeard = paused || pauseMusicSource.volume > 0f;
        if (pauseMusicHeard) step = pauseStep;

        if (landingTimeLeft > 0f) amount = 0f;
        if (paused) amount *= pauseMusic != null ? 0f : pausedMusic;

        // The parachute music plays once. If it is over before M is done, it stays quiet until StartGame.
        bool inParachute = section == MusicSection.Parachute;
        bool playParachute = inParachute && (!parachuteMusicStarted || parachuteMusicSource.isPlaying);
        if (inParachute) parachuteMusicStarted = true;
        float parachuteStep = inParachute || pauseMusicHeard ? step : parachuteFadeSpeed * Time.unscaledDeltaTime;

        FadeMusic(planeMusicSource, section == MusicSection.Plane, planeMusicVolume * amount, step);
        FadeFallingMusic(amount, step);
        FadeMusic(parachuteMusicSource, playParachute, parachuteMusicVolume * amount, parachuteStep);
        FadeMusic(gameMusicSource, section == MusicSection.Game, gameMusicVolume * amount, step);
    }

    // During a quick time event it sounds like through a wall, so the sound of the event is heard.
    private void FadeFallingMusic(float amount, float step)
    {
        float quickStep = Time.unscaledDeltaTime / Mathf.Max(0.01f, quickTimeFade);
        bool changing = isQuickTime || quickTimeAmount > 0f;
        if (!AudioListener.pause) quickTimeAmount = Mathf.MoveTowards(quickTimeAmount, isQuickTime ? 1f : 0f, quickStep);
        if (fallingMusicFilter != null)
        {
            fallingMusicFilter.enabled = quickTimeAmount > 0f;
            fallingMusicFilter.cutoffFrequency = 22000f * Mathf.Pow(Mathf.Max(10f, quickTimeCutoff) / 22000f, quickTimeAmount);
        }
        float volume = fallingMusicVolume * amount * (isQuickTime ? quickTimeMusic : 1f);
        FadeMusic(fallingMusicSource, section == MusicSection.Falling, volume, changing ? Mathf.Max(step, quickStep) : step);
    }

    // The music of the current section starts from its beginning. The others fade out and stop.
    private void FadeMusic(AudioSource source, bool isCurrent, float goal, float step)
    {
        if (source.clip == null) return;

        if (isCurrent && !source.isPlaying) source.Play();
        source.volume = Mathf.MoveTowards(source.volume, isCurrent ? goal : 0f, step);
        if (!isCurrent && source.isPlaying && source.volume <= 0f) source.Stop();
    }

    /// <summary>M's landing talk is over: the parachute music fades out while the forest fades in.</summary>
    public void StartGame()
    {
        if (parachuteMusicSource != null) parachuteFadeSpeed = parachuteMusicSource.volume / Mathf.Max(0.01f, landingFadeTime);
        section = playGameMusic ? MusicSection.Game : MusicSection.None;
        ambienceAmount = 1f;
    }

    /// <summary>strength 1 = full volume.</summary>
    public void PlayExplosion(float strength) { PlayOnce(explosion, explosionVolume * strength); }
    public void PlayPickUp() { PlayOnce(pickUp, pickUpVolume); }
    public void PlayGrappleFire() { PlayOnce(grappleFire, grappleFireVolume); }
    public void PlayGrappleHit() { PlayOnce(grappleHit, grappleHitVolume); }
    public void PlayGrappleReload() { PlayOnce(grappleReload, grappleReloadVolume); }
    // Not from the effect source: slow motion starts at the same moment and would make it deeper.
    public void PlayQuickTimeStart()
    {
        if (quickTimeStart == null || setSources.Count == 0) return;
        nextSetSource = (nextSetSource + 1) % setSources.Count;
        AudioSource source = setSources[nextSetSource];
        if (source == null) return;
        source.pitch = 1f;
        source.clip = quickTimeStart;
        source.volume = quickTimeStartVolume * masterVolume;
        source.Play();
    }
    /// <summary>The clip is longer than the event, so its rest is cut off when the parachute opens or Bond dies.</summary>
    public void StopQuickTimeStart()
    {
        if (quickTimeStart == null) return;
        foreach (AudioSource source in setSources)
        {
            if (source != null && source.clip == quickTimeStart) source.Stop();
        }
    }
    public void PlayParachutePickUp() { PlayOnce(parachutePickUp, parachutePickUpVolume); }
    public void PlayTruckCrash() { PlayOnce(truckCrash, truckCrashVolume); }
    public void PlayDebrisHit() { PlayOnce(debrisHit, debrisHitVolume); }
    /// <summary>Bond's voice when a hit hurts; the last hit has its own.</summary>
    public void PlayHurt(bool isDead)
    {
        if (isDead && death != null)
        {
            PlayOnce(death, deathVolume);
            return;
        }
        PlaySet(hurt, 1f);
    }

    /// <summary>loudness 1 = full volume. FootstepSounds chooses the set by the ground.</summary>
    public void PlayStep(SoundSet steps, float loudness) { PlaySet(steps, loudness); }
    public void PlayClimb() { PlaySet(climb, 1f); }
    public void PlayTakedown(SoundSet set) { PlaySet(set, 1f); }

    /// <summary>Starts or ends the castle's siren.</summary>
    public void SetAlarm(bool on) { isAlarm = on; }

    /// <summary>The gate gives its own 3D Audio Source, so the sound comes from the gate.</summary>
    public void PlayGateRaise(AudioSource gate) { PlayAt(gate, gateRaise, gateVolume); }
    public void PlayGateLower(AudioSource gate) { PlayAt(gate, gateLower, gateVolume); }

    /// <summary>Plays the next recording of a set from the object's own 3D Audio Source (for guards).</summary>
    public void PlaySetAt(AudioSource source, SoundSet set, float loudness)
    {
        AudioClip clip = set.Next();
        if (source == null || clip == null) return;

        // Every play has its own pitch and volume. In slow motion all sounds are deeper.
        float slow = effectSource != null ? effectSource.pitch : 1f;
        source.pitch = Random.Range(set.pitchRange.x, set.pitchRange.y) * slow;
        source.clip = clip;
        source.volume = set.volume * Random.Range(set.volumeRange.x, set.volumeRange.y) * loudness * masterVolume;
        source.Play();
    }

    private void PlaySet(SoundSet set, float loudness)
    {
        if (setSources.Count == 0) return;

        nextSetSource = (nextSetSource + 1) % setSources.Count;
        PlaySetAt(setSources[nextSetSource], set, loudness);
    }

    private void PlayAt(AudioSource source, AudioClip clip, float volume)
    {
        if (source != null && clip != null) source.PlayOneShot(clip, volume * masterVolume);
    }

    public void PlayParachute() { PlayOnce(parachute, parachuteVolume); }
    public void PlayLanding()
    {
        PlayOnce(landing, landingVolume);
        if (landing != null) landingTimeLeft = landing.length;
    }

    /// <summary>M's voice; BriefingScreen starts and stops it. One voice at a time.</summary>
    public void PlayVoice(AudioClip clip)
    {
        if (voiceSource == null) return;

        voiceSource.Stop();
        voiceSource.clip = clip;
        float volume = codecVolume;
        if (clip == planeBriefing) volume = planeBriefingVolume;
        if (clip == landingBriefing) volume = landingBriefingVolume;
        if (clip == codecCall) volume = codecCallVolume;
        voiceSource.volume = volume * masterVolume;
        if (clip != null) voiceSource.Play();
    }

    /// <summary>For every other talking person (hostages, death screen). The Voice Lines slider changes it.</summary>
    public void PlayTalk(AudioClip clip, float volume)
    {
        if (talkSource == null)
        {
            Debug.LogWarning("GameAudio: Talk Source boş, konuşma çalmaz.", this);
            return;
        }
        talkSource.Stop();
        talkSource.clip = clip;
        talkSource.volume = volume * masterVolume;
        if (clip != null) talkSource.Play();
    }

    /// <summary>While Bond talks with M the others wait: a hostage stops in the middle of his sentence and goes on afterwards. The music plays on.</summary>
    public void PauseWorld(bool on)
    {
        foreach (AudioSource source in new[] { talkSource, effectSource })
        {
            if (source == null) continue;
            if (on) source.Pause();
            else source.UnPause();
        }
    }

    public void StopTalk()
    {
        if (talkSource != null) talkSource.Stop();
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
