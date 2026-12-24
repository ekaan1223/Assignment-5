using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>One photo of the comic strip.</summary>
[System.Serializable]
public class ComicPanel
{
    public Texture photo;
    [Tooltip("Konuşmanın kaçıncı saniyesinde çıkacağı. İlk fotoğraf her zaman başta görünür. Hepsi 0 ise paneller konuşmaya eşit aralıklarla dağılır.")]
    public float second;
}

/// <summary>One radio message: who speaks, what is written and what the square shows. The voice is in GameAudio.</summary>
[System.Serializable]
public class Briefing
{
    [Tooltip("Yazının üstünde görünen isim.")]
    public string speaker = "M";
    [Tooltip("Ekranda sırayla çıkan yazılar. Her eleman ayrı bir ekran. Süreleri sese göre kendiliğinden bölünür.")]
    [TextArea(2, 5)] public List<string> lines = new List<string>();
    [Tooltip("Her yazının sesin kaçıncı saniyesinde geldiği. Boşsa ses yazılara harf sayısına göre bölünür.")]
    public List<float> lineStarts = new List<float>();
    [Tooltip("Çizgi roman şeridi: fotoğraflar sırayla soldaki karede, M'in yerinde çıkar. Doluysa video kullanılmaz.")]
    public List<ComicPanel> strip = new List<ComicPanel>();
    [Tooltip("Soldaki karede dönen video (MP4). GIF'i Unity oynatmaz, MP4'e çevrilmeli.")]
    public VideoClip video;
    [Tooltip("Video yoksa karede duran resim.")]
    public Texture picture;
}

/// <summary>How a briefing ends.</summary>
public enum BriefingEnd
{
    [Tooltip("Ses ve yazı bitince kendiliğinden kapanır. Tuşla erken geçilir.")] ByItself,
    [Tooltip("Son yazı geldikten sonra tuşa basılana kadar açık kalır.")] WaitsForKey,
    [Tooltip("Tuş çalışmaz.")] NoKey
}

/// <summary>
/// M talks to Bond over the radio, like in Star Fox: a square picture on the left, the text next to it.
/// SkydiveIntro plays one briefing in the plane and one after the landing. A briefing with no voice, text or picture is skipped.
/// The video runs from the start of the game, unseen and silent, and jumps to its beginning when the briefing opens.
/// The briefing never waits for it: until the jump is done, the picture that was there stays.
/// A briefing with photos in its strip shows them in the place of M, one after another, and uses no video.
/// The next key first shows the whole text of the screen, then goes to the next text, and closes the box after the last one.
/// </summary>
public class BriefingScreen : MonoBehaviour
{
    [Header("Briefings (burayı doldur)")]
    [Tooltip("Oyun başlarken uçakta çalan brief. Sesi: GameAudio > Plane Briefing.")]
    public Briefing planeBriefing = new Briefing();
    [Tooltip("Yere inince Bond'un eğilip dinlediği brief. Sesi: GameAudio > Landing Briefing.")]
    public Briefing landingBriefing = new Briefing();

    [Header("Timing")]
    [Tooltip("Yazının ekrana gelme hızı: saniyede kaç harf.")]
    public float lettersPerSecond = 45f;
    [Tooltip("Ses yoksa bir harfin okunma süresi (saniye). Birden fazla yazı varsa sıradakine ne zaman geçeceğini belirler.")]
    public float secondsPerLetter = 0.07f;
    [Tooltip("Ses veya yazı bitince ekranın ne kadar daha durduğu (saniye).")]
    public float endPause = 0.8f;
    [Tooltip("Yazı gelirken basınca hepsi birden gelir. Yazı gelmişse sıradakine geçer, sonuncuysa kutu kapanır.")]
    public Key nextKey = Key.Space;

    [Header("Comic strip")]
    [Tooltip("Yeni fotoğraf karede biraz yakından başlar ve bu sürede yerine oturur (saniye).")]
    public float popTime = 0.18f;
    [Tooltip("Ne kadar yakından başladığı. 1 = hiç.")]
    public float popZoom = 1.25f;

    [Header("References (Inspector'dan ata)")]
    public GameAudio sounds;
    [Tooltip("Kutunun tamamı. Yerini değiştirmek için bunu taşı.")]
    public GameObject panel;
    [Tooltip("Soldaki kare.")]
    public RawImage picture;
    [Tooltip("Eskiden resim yokken görünen harf. Artık hep kapalı.")]
    public Text letterText;
    public Text speakerText;
    public Text bodyText;
    public VideoPlayer videoPlayer;

    [Header("State (oyun sırasında izlemek için)")]
    public bool isPlaying;
    [Tooltip("Açık: video arkada dönüyor ve görüntüsü var.")]
    public bool isVideoRunning;
    public float timer;
    public float length;
    [Tooltip("Kaçıncı yazı ekranda (0 = ilki).")]
    public int page;
    public BriefingEnd end;

    private Briefing current;
    private float lettersShown;

    private void Awake()
    {
        if (panel == null || picture == null || letterText == null || speakerText == null || bodyText == null || videoPlayer == null)
        {
            Debug.LogWarning("BriefingScreen: References altındaki alanlar Inspector'dan atanmalı. Brief çalmaz.", this);
            enabled = false;
            return;
        }
        if (sounds == null) Debug.LogWarning("BriefingScreen: Sounds boş, brief sessiz oynar.", this);
        videoPlayer.isLooping = true;
        videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime; // slow motion and pause do not touch it
        videoPlayer.errorReceived += OnVideoError;
        if (isPlaying) return;
        panel.SetActive(false);
        LoopVideo(VideoOf(planeBriefing) != null ? VideoOf(planeBriefing) : VideoOf(landingBriefing));
    }

    private void OnDestroy()
    {
        if (videoPlayer == null) return;
        videoPlayer.errorReceived -= OnVideoError;
    }

    // No video for a briefing with a comic strip.
    private VideoClip VideoOf(Briefing briefing)
    {
        return CountPhotos(briefing) > 0 ? null : briefing.video;
    }

    private int CountPhotos(Briefing briefing)
    {
        int count = 0;
        foreach (ComicPanel comic in briefing.strip)
        {
            if (comic.photo != null) count++;
        }
        return count;
    }

    // Runs on and on in the background until its briefing.
    private void LoopVideo(VideoClip video)
    {
        if (video == null || videoPlayer.clip == video) return;

        isVideoRunning = false;
        videoPlayer.clip = video;
        videoPlayer.Play();
    }

    private void OnVideoError(VideoPlayer source, string message)
    {
        Debug.LogWarning("BriefingScreen: video açılamadı: " + message, this);
    }

    /// <summary>Starts a briefing. Returns false when it is empty, so nobody waits for it.</summary>
    public bool Play(Briefing briefing, AudioClip voice, BriefingEnd howItEnds = BriefingEnd.ByItself)
    {
        float letters = CountLetters(briefing);
        bool isEmpty = voice == null && letters == 0f && briefing.video == null && briefing.picture == null && CountPhotos(briefing) == 0;
        if (!enabled || isEmpty)
        {
            Debug.LogWarning("BriefingScreen: brief boş, atlandı.", this);
            return false;
        }

        current = briefing;
        end = howItEnds;
        page = 0;
        lettersShown = 0f;
        timer = 0f;
        length = voice != null ? voice.length : Mathf.Max(3f, letters * secondsPerLetter);
        isPlaying = true;
        speakerText.text = briefing.speaker;
        bodyText.text = "";

        picture.texture = briefing.picture;
        picture.uvRect = SquarePart(briefing.picture);
        LoopVideo(VideoOf(briefing));
        if (VideoOf(briefing) != null)
        {
            if (isVideoRunning) videoPlayer.frame = 0;
            else Debug.LogWarning("BriefingScreen: video henüz açılmadı, brief onu beklemeden başladı.", this);
        }
        panel.SetActive(true);
        if (sounds != null) sounds.PlayVoice(voice);
        ShowPicture();
        return true;
    }

    public void Stop()
    {
        if (!isPlaying) return;

        isPlaying = false;
        panel.SetActive(false);
        if (current == planeBriefing) LoopVideo(VideoOf(landingBriefing)); // the next one
        else if (VideoOf(current) != null)
        {
            // it was the last one
            videoPlayer.Stop();
            videoPlayer.clip = null;
            isVideoRunning = false;
        }
        if (sounds != null) sounds.StopVoice();
    }

    private void Update()
    {
        if (!isVideoRunning && videoPlayer.texture != null && videoPlayer.frame > 0) isVideoRunning = true;
        if (!isPlaying || AudioListener.pause) return; // the pause menu also stops the voice

        // Real time, because the voice does not slow down in slow motion.
        timer += Time.unscaledDeltaTime;
        lettersShown += lettersPerSecond * Time.unscaledDeltaTime;
        bool pressed = end != BriefingEnd.NoKey && Keyboard.current != null && Keyboard.current[nextKey].wasPressedThisFrame;
        bool isDone = IsLastPage && IsPageFull;
        if (isDone && (pressed || (end != BriefingEnd.WaitsForKey && timer > length + endPause)))
        {
            Stop();
            return;
        }
        if (!IsPageFull)
        {
            if (pressed) lettersShown = current.lines[page].Length;
        }
        else if (!IsLastPage && (pressed || timer > PageStart(page + 1))) NextPage();
        ShowPicture();
        ShowText();
    }

    private void ShowPicture()
    {
        if (CountPhotos(current) > 0) ShowStrip();
        if (VideoOf(current) != null && isVideoRunning && videoPlayer.texture != null)
        {
            picture.texture = videoPlayer.texture;
            picture.uvRect = SquarePart(videoPlayer.texture);
        }
        picture.enabled = picture.texture != null;
        letterText.enabled = false; // Kaan never wants to see the letter
    }

    // ---------- Text ----------

    private bool IsLastPage
    {
        get { return page >= current.lines.Count - 1; }
    }

    private bool IsPageFull
    {
        get { return page >= current.lines.Count || lettersShown >= current.lines[page].Length; }
    }

    // Longer lines stay longer, if nobody has written down where they start in the voice.
    private float PageStart(int number)
    {
        if (number < current.lineStarts.Count) return current.lineStarts[number];
        float before = 0f;
        for (int i = 0; i < number; i++) before += current.lines[i].Length;
        return length * before / Mathf.Max(1f, CountLetters(current));
    }

    private void NextPage()
    {
        page++;
        lettersShown = 0f;
        float start = PageStart(page);
        if (timer >= start) return;

        // The key was faster than M, so his voice and the photos jump to this text too.
        timer = start;
        AudioSource voice = sounds != null ? sounds.voiceSource : null;
        if (voice != null && voice.isPlaying && voice.clip != null && start < voice.clip.length) voice.time = start;
    }

    // The letters of a line appear one after another.
    private void ShowText()
    {
        if (page >= current.lines.Count) return;
        string line = current.lines[page];
        bodyText.text = line.Substring(0, Mathf.Clamp(Mathf.FloorToInt(lettersShown), 0, line.Length));
    }

    // ---------- Comic strip ----------

    // The newest photo whose time has come. It fills the square where M is.
    private void ShowStrip()
    {
        int count = CountPhotos(current);
        bool hasTimes = false;
        foreach (ComicPanel comic in current.strip)
        {
            if (comic.second > 0f) hasTimes = true;
        }

        int number = 0;
        float newest = -1f;
        foreach (ComicPanel comic in current.strip)
        {
            if (comic.photo == null) continue;
            float start = hasTimes ? comic.second : length * number / count;
            if (number == 0) start = 0f; // the square is never empty
            number++;
            if (start > timer || start < newest) continue;
            newest = start;
            picture.texture = comic.photo;
        }
        if (newest < 0f) return;

        float part = popTime > 0f ? Mathf.Clamp01((timer - newest) / popTime) : 1f;
        float shown = 1f / Mathf.Lerp(Mathf.Max(1f, popZoom), 1f, part);
        Rect square = SquarePart(picture.texture);
        Vector2 center = square.center;
        square.size *= shown;
        square.center = center;
        picture.uvRect = square;
    }

    private float CountLetters(Briefing briefing)
    {
        float letters = 0f;
        foreach (string line in briefing.lines) letters += line.Length;
        return letters;
    }

    // The middle square of a wide or tall picture, so nothing is stretched.
    private Rect SquarePart(Texture texture)
    {
        if (texture == null) return new Rect(0f, 0f, 1f, 1f);
        float side = Mathf.Min(texture.width, texture.height);
        float width = side / texture.width;
        float height = side / texture.height;
        return new Rect((1f - width) * 0.5f, (1f - height) * 0.5f, width, height);
    }
}
