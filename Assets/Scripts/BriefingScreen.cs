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
/// SkydiveIntro plays one briefing in the plane and one after the landing. A briefing with no voice, text or picture is skipped.
/// The video runs from the start of the game, unseen and silent, and jumps to its beginning when the briefing opens.
/// The briefing never waits for it: until the jump is done, the picture that was there stays.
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
    [Tooltip("Açık: video arkada dönüyor ve görüntüsü var.")]
    public bool isVideoRunning;
    public float timer;
    public float length;

    private Briefing current;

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
        LoopVideo(planeBriefing.video != null ? planeBriefing.video : landingBriefing.video);
    }

    private void OnDestroy()
    {
        if (videoPlayer == null) return;
        videoPlayer.errorReceived -= OnVideoError;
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
        timer = 0f;
        length = voice != null ? voice.length : Mathf.Max(3f, letters * secondsPerLetter);
        isPlaying = true;
        speakerText.text = briefing.speaker;
        bodyText.text = "";
        letterText.text = briefing.speaker != "" ? briefing.speaker.Substring(0, 1) : "";

        picture.texture = briefing.picture;
        picture.uvRect = SquarePart(briefing.picture);
        LoopVideo(briefing.video);
        if (briefing.video != null)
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
        if (current == planeBriefing) LoopVideo(landingBriefing.video); // the next one
        else if (current.video != null)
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
        if (current.video != null && isVideoRunning && videoPlayer.texture != null)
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
