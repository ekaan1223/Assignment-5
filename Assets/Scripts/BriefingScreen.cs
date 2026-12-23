using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>One radio message: who speaks, what is written and what the square shows. The voice is in GameAudio.</summary>
[System.Serializable]
public class Briefing
{
    [Tooltip("Yazının üstünde görünen isim.")]
    public string speaker = "M";
    [Tooltip("Ekranda sırayla çıkan yazılar. Her eleman ayrı bir ekran. Süreleri sese göre kendiliğinden bölünür.")]
    [TextArea(2, 5)] public List<string> lines = new List<string>();
    [Tooltip("Soldaki karede dönen video (MP4). GIF'i Unity oynatmaz, MP4'e çevrilmeli.")]
    public VideoClip video;
    [Tooltip("Video yoksa karede duran resim. İkisi de boşsa karede ismin ilk harfi görünür.")]
    public Texture picture;
}

/// <summary>
/// M talks to Bond over the radio, like in Star Fox: a square picture on the left, the text next to it.
/// SkydiveIntro plays one briefing in the plane and one after the landing, RadioTalk one whenever Bond calls M. A briefing with no voice, text or picture is skipped.
/// The next video waits in the background, already opened and paused on its first picture.
/// Voice and text start together with the moving video.
/// </summary>
public class BriefingScreen : MonoBehaviour
{
    [Header("Briefings (burayı doldur)")]
    [Tooltip("Oyun başlarken uçakta çalan brief. Sesi: GameAudio > Plane Briefing.")]
    public Briefing planeBriefing = new Briefing();
    [Tooltip("Yere inince Bond'un eğilip dinlediği brief. Sesi: GameAudio > Landing Briefing.")]
    public Briefing landingBriefing = new Briefing();

    [Header("Timing")]
    [Tooltip("Ses yoksa bir harfin okunma süresi (saniye).")]
    public float secondsPerLetter = 0.07f;
    [Tooltip("Ses veya yazı bitince ekranın ne kadar daha durduğu (saniye).")]
    public float endPause = 0.8f;
    [Tooltip("Video hazır değilse ses ve yazı onu en fazla bu kadar bekler (saniye).")]
    public float longestVideoWait = 2f;
    [Tooltip("Brief'i geçme tuşu.")]
    public Key skipKey = Key.Enter;

    [Header("References (Inspector'dan ata)")]
    public GameAudio sounds;
    [Tooltip("Kutunun tamamı. Yerini değiştirmek için bunu taşı.")]
    public GameObject panel;
    [Tooltip("Soldaki kare.")]
    public RawImage picture;
    [Tooltip("Video ve resim yokken karede görünen harf.")]
    public Text letterText;
    public Text speakerText;
    public Text bodyText;
    public VideoPlayer videoPlayer;

    [Header("State (oyun sırasında izlemek için)")]
    public bool isPlaying;
    [Tooltip("Açık: sıradaki video arkada yüklendi, ilk karesinde bekliyor.")]
    public bool isVideoReady;
    [Tooltip("Açık: videonun oynamaya başlaması bekleniyor, ses ve yazı onunla başlayacak.")]
    public bool isWaiting;
    [Tooltip("Son brief'te ses ve yazının videoyu kaç saniye beklediği.")]
    public float lastVideoWait;
    public float timer;
    public float length;

    private Briefing current;
    private AudioClip currentVoice;
    private long readyFrame;
    private bool isLoading;

    private void Awake()
    {
        if (panel == null || picture == null || letterText == null || speakerText == null || bodyText == null || videoPlayer == null)
        {
            Debug.LogWarning("BriefingScreen: References altındaki alanlar Inspector'dan atanmalı. Brief çalmaz.", this);
            enabled = false;
            return;
        }
        if (sounds == null) Debug.LogWarning("BriefingScreen: Sounds boş, brief sessiz oynar.", this);
        videoPlayer.sendFrameReadyEvents = true;
        videoPlayer.frameReady += OnVideoFrame;
        videoPlayer.errorReceived += OnVideoError;
        if (isPlaying) return;
        panel.SetActive(false);
        LoadVideo(planeBriefing.video != null ? planeBriefing.video : landingBriefing.video);
    }

    private void OnDestroy()
    {
        if (videoPlayer == null) return;
        videoPlayer.frameReady -= OnVideoFrame;
        videoPlayer.errorReceived -= OnVideoError;
    }

    /// <summary>Opens a video in the background. It plays unseen up to its first picture and is paused there.</summary>
    public void LoadVideo(VideoClip video)
    {
        if (video == null || isPlaying) return;
        if (videoPlayer.clip == video && (isVideoReady || isLoading)) return;

        isLoading = true;
        isVideoReady = false;
        videoPlayer.clip = video;
        videoPlayer.Play();
    }

    // Unity calls this when a new picture of the video is really there.
    private void OnVideoFrame(VideoPlayer source, long frame)
    {
        if (isPlaying && current.video != null)
        {
            // The waiting picture does not count: the screen opens when the video moves.
            if (isWaiting && !(isVideoReady && frame == readyFrame)) ShowScreen();
            return;
        }
        if (isVideoReady) return;

        isLoading = false;
        isVideoReady = true;
        readyFrame = frame;
        videoPlayer.Pause();
    }

    private void OnVideoError(VideoPlayer source, string message)
    {
        Debug.LogWarning("BriefingScreen: video açılamadı: " + message, this);
    }

    /// <summary>Starts a briefing. Returns false when it is empty, so nobody waits for it.</summary>
    public bool Play(Briefing briefing, AudioClip voice)
    {
        float letters = CountLetters(briefing);
        bool isEmpty = voice == null && letters == 0f && briefing.video == null && briefing.picture == null;
        if (!enabled || isEmpty)
        {
            Debug.LogWarning("BriefingScreen: brief boş, atlandı.", this);
            return false;
        }

        current = briefing;
        currentVoice = voice;
        timer = 0f;
        length = voice != null ? voice.length : Mathf.Max(3f, letters * secondsPerLetter);
        isPlaying = true;
        speakerText.text = briefing.speaker;
        bodyText.text = "";
        letterText.text = briefing.speaker != "" ? briefing.speaker.Substring(0, 1) : "";

        picture.texture = briefing.picture;
        picture.uvRect = SquarePart(briefing.picture);
        isWaiting = briefing.video != null;
        if (!isWaiting)
        {
            ShowScreen(); // the next video goes on loading meanwhile
            return true;
        }
        if (videoPlayer.clip != briefing.video)
        {
            isVideoReady = false;
            videoPlayer.clip = briefing.video;
        }
        videoPlayer.Play();
        return true;
    }

    // The picture, the voice and the text all start here.
    private void ShowScreen()
    {
        isWaiting = false;
        lastVideoWait = timer;
        timer = 0f;
        panel.SetActive(true);
        if (sounds != null) sounds.PlayVoice(currentVoice);
        ShowPicture();
    }

    public void Stop()
    {
        if (!isPlaying) return;

        isPlaying = false;
        isWaiting = false;
        panel.SetActive(false);
        if (current.video != null)
        {
            videoPlayer.Stop();
            isLoading = false;
            isVideoReady = false;
        }
        LoadVideo(current == planeBriefing ? landingBriefing.video : current.video); // the next one
        if (sounds != null) sounds.StopVoice();
    }

    private void Update()
    {
        if (!isPlaying || AudioListener.pause) return; // the pause menu also stops the voice

        // Real time, because the voice does not slow down in slow motion.
        timer += Time.unscaledDeltaTime;
        if (isWaiting)
        {
            if (timer < longestVideoWait) return;
            Debug.LogWarning("BriefingScreen: video " + longestVideoWait + " saniyede başlamadı, brief onsuz başladı.", this);
            ShowScreen();
            return;
        }
        bool skip = Keyboard.current != null && Keyboard.current[skipKey].wasPressedThisFrame;
        if (skip || timer > length + endPause)
        {
            Stop();
            return;
        }
        ShowPicture();
        ShowText();
    }

    private void ShowPicture()
    {
        if (current.video != null && videoPlayer.texture != null && videoPlayer.frame >= 0)
        {
            picture.texture = videoPlayer.texture;
            picture.uvRect = SquarePart(videoPlayer.texture);
        }
        picture.enabled = picture.texture != null;
        letterText.enabled = !picture.enabled;
    }

    // Longer lines stay longer. The letters of a line appear one after another.
    private void ShowText()
    {
        float letters = CountLetters(current);
        if (letters == 0f) return;

        float start = 0f;
        for (int i = 0; i < current.lines.Count; i++)
        {
            float duration = length * current.lines[i].Length / letters;
            bool isLast = i == current.lines.Count - 1;
            if (timer < start + duration || isLast)
            {
                float shown = duration > 0f ? Mathf.Clamp01((timer - start) / (duration * 0.8f)) : 1f;
                bodyText.text = current.lines[i].Substring(0, Mathf.RoundToInt(current.lines[i].Length * shown));
                return;
            }
            start += duration;
        }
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
