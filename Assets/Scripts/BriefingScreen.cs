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
    [Tooltip("Konuşmanın kaçıncı saniyesinde çıkacağı. Hepsi 0 ise paneller konuşmaya eşit aralıklarla dağılır.")]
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
    [Tooltip("Çizgi roman şeridi: fotoğraflar sırayla, yazı kutusunun üstünde çıkar. Doluysa video kullanılmaz.")]
    public List<ComicPanel> strip = new List<ComicPanel>();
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
/// A briefing with photos in its strip shows them as comic panels, one after another, and uses no video.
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

    [Header("Comic strip (1080p ekrana göre piksel)")]
    [Tooltip("Şeridin ekranın üstünden uzaklığı.")]
    public float stripTop = 60f;
    [Tooltip("Şeridin tamamının en büyük boyu ve eni. Paneller buna sığacak kadar büyür.")]
    public Vector2 stripSize = new Vector2(1700f, 560f);
    [Tooltip("Bir sırada en fazla bu kadar panel. Fazlası alt sıraya geçer.")]
    public int panelsInRow = 4;
    public float panelGap = 30f;
    [Tooltip("Siyah çerçevenin kalınlığı.")]
    public float ink = 10f;
    [Tooltip("Fotoğrafın üstündeki çizgi roman noktaları. Alpha 0 = nokta yok.")]
    public Color dotColor = new Color(0f, 0f, 0f, 0.22f);
    public float dotSize = 9f;
    [Tooltip("Bir panelin yerine oturma süresi (saniye).")]
    public float popTime = 0.18f;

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
    private Texture2D dot;

    private void Awake()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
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
    public bool Play(Briefing briefing, AudioClip voice)
    {
        float letters = CountLetters(briefing);
        bool isEmpty = voice == null && letters == 0f && briefing.video == null && briefing.picture == null && CountPhotos(briefing) == 0;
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
        if (VideoOf(current) != null && isVideoRunning && videoPlayer.texture != null)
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

    // ---------- Comic strip ----------

    private void OnGUI()
    {
        if (!isPlaying || Event.current.type != EventType.Repaint) return;
        int count = CountPhotos(current);
        if (count == 0) return;

        if (dot == null) MakeDot();
        GUI.depth = -4; // in front of the other texts, behind the pause menu
        float size = Screen.height / 1080f;
        int perRow = Mathf.Max(1, panelsInRow);
        int rows = Mathf.CeilToInt(count / (float)perRow);
        perRow = Mathf.CeilToInt(count / (float)rows); // 5 photos = 3 + 2, not 4 + 1
        float gap = panelGap * size;
        float rowHeight = (stripSize.y * size - gap * (rows - 1)) / rows;

        // All rows get the same height, small enough for the widest one.
        float widest = 0f;
        for (int row = 0; row < rows; row++) widest = Mathf.Max(widest, RowShape(row, perRow));
        float room = Mathf.Min(stripSize.x * size, Screen.width * 0.94f) - gap * (perRow - 1);
        float height = Mathf.Min(rowHeight, room / widest);

        float allHeight = height * rows + gap * (rows - 1);
        float y = stripTop * size + (stripSize.y * size - allHeight) * 0.5f;
        bool spread = !HasTimes();
        int number = 0;
        float x = 0f;
        foreach (ComicPanel comic in current.strip)
        {
            if (comic.photo == null) continue;
            int row = number / perRow;
            if (number % perRow == 0)
            {
                int inRow = Mathf.Min(perRow, count - number);
                x = (Screen.width - RowShape(row, perRow) * height - gap * (inRow - 1)) * 0.5f;
            }
            Rect rect = new Rect(x, y + row * (height + gap), Shape(comic.photo) * height, height);
            float age = timer - (spread ? length * number / count : comic.second);
            if (age >= 0f) DrawPanel(rect, comic.photo, age, size);
            x += rect.width + gap;
            number++;
        }
        GUI.color = Color.white;
    }

    private bool HasTimes()
    {
        foreach (ComicPanel comic in current.strip)
        {
            if (comic.second > 0f) return true;
        }
        return false;
    }

    // Width of a photo or of a whole row, when it is 1 high.
    private float Shape(Texture photo)
    {
        return (float)photo.width / photo.height;
    }

    private float RowShape(int row, int perRow)
    {
        float shape = 0f;
        int number = 0;
        foreach (ComicPanel comic in current.strip)
        {
            if (comic.photo == null) continue;
            if (number / perRow == row) shape += Shape(comic.photo);
            number++;
        }
        return shape;
    }

    // It comes in a little too big and falls into its place.
    private void DrawPanel(Rect rect, Texture photo, float age, float size)
    {
        float part = popTime > 0f ? Mathf.Clamp01(age / popTime) : 1f;
        float bigger = Mathf.Lerp(1.25f, 1f, part);
        Vector2 center = rect.center;
        rect.size *= bigger;
        rect.center = center;

        float edge = ink * size;
        GUI.color = new Color(0f, 0f, 0f, part);
        GUI.DrawTexture(new Rect(rect.x - edge, rect.y - edge, rect.width + edge * 2f, rect.height + edge * 2f), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, part);
        GUI.DrawTexture(rect, photo);
        GUI.color = new Color(dotColor.r, dotColor.g, dotColor.b, dotColor.a * part);
        float step = Mathf.Max(2f, dotSize * size);
        GUI.DrawTextureWithTexCoords(rect, dot, new Rect(0f, 0f, rect.width / step, rect.height / step));
    }

    // One round dot with a soft edge. It is repeated over the photo.
    private void MakeDot()
    {
        int width = 32;
        dot = new Texture2D(width, width, TextureFormat.RGBA32, true);
        dot.wrapMode = TextureWrapMode.Repeat;
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < width; y++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(width * 0.5f, width * 0.5f));
                dot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(width * 0.3f - distance)));
            }
        }
        dot.Apply();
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
