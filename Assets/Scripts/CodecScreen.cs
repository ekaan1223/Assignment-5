using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Video;

public enum CodecState { Closed, Calling, Talking, HangingUp }

/// <summary>
/// M: Bond calls M, like the codec calls in Metal Gear Solid. M's video on the left, Bond's portrait on the right,
/// the frequency and the wave of the voice in the middle, the text below. The game stands still meanwhile.
/// M answers with one of the recordings in GameAudio > M CODEC: random, and none comes again before all the others have played.
/// The video runs from the start of the game, unseen and silent, and jumps to its beginning when M answers.
/// Every reference is assigned in the Inspector.
/// </summary>
public class CodecScreen : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public GameAudio sounds;
    [Tooltip("Sadece görev sürerken konuşulur (inişteki brief bittikten sonra).")]
    public MissionManager mission;
    [Tooltip("Bu objedeki Video Player. M'in videosunu oynatır.")]
    public VideoPlayer videoPlayer;
    [Tooltip("Konuşurken kapanan scriptler: Pause Menu'deki liste, Pause Menu'nün kendisi ve Map Screen.")]
    public List<MonoBehaviour> turnOffWhileOpen = new List<MonoBehaviour>();

    [Header("Portraits (burayı doldur)")]
    [Tooltip("Sol portre: M konuşurken dönen video (MP4). Speaker Picture doluysa kullanılmaz.")]
    public VideoClip video;
    [Tooltip("Sol portre: M'in fotoğrafı. Doluysa video yerine bu görünür.")]
    public Texture speakerPicture;
    [Tooltip("Sağ portre: Bond'un resmi. Boşsa ismin ilk harfi görünür.")]
    public Texture bondPicture;
    public string speakerName = "M";
    public string bondName = "BOND";

    [Header("Texts")]
    [Tooltip("Kayıtların yazıları. Sırası GameAudio > M CODEC > Radio Talks > Clips ile aynı: Element 0 ilk kaydın yazısı.")]
    [TextArea(2, 5)] public List<string> talkTexts = new List<string>();
    public string frequency = "007.00";
    public string callingText = "CALLING...";
    [Tooltip("Kayıt listesi boşken çıkan yazı.")]
    public string noAnswerText = "NO ANSWER";
    public string closeHint = "M to hang up";

    [Header("Key and timing (saniye)")]
    public Key callKey = Key.M;
    [Tooltip("M açana kadar geçen en kısa süre. Çağrı sesi daha uzunsa o bitene kadar beklenir.")]
    public float callTime = 1.2f;
    [Tooltip("Konuşma bitince ekranın ne kadar daha durduğu.")]
    public float endPause = 0.8f;

    [Header("Look (1080p ekrana göre piksel)")]
    public Color backgroundColor = new Color(0.02f, 0.07f, 0.05f, 0.97f);
    [Tooltip("Arkadaki çizgi roman noktaları.")]
    public Color dotColor = new Color(0.1f, 0.35f, 0.22f, 0.5f);
    public Color screenColor = new Color(0.03f, 0.16f, 0.1f, 1f);
    public Color lightColor = new Color(0.45f, 1f, 0.65f, 1f);
    public Color wavesOffColor = new Color(0.1f, 0.35f, 0.22f, 1f);
    [Tooltip("Portreler bu renkle çarpılır. Beyaz = resmin kendi rengi.")]
    public Color portraitTint = new Color(0.7f, 1f, 0.8f, 1f);
    public Color inkColor = Color.black;
    public float portraitSize = 400f;
    public float ink = 10f;
    public int textFontSize = 32;
    [Tooltip("Ses dalgasının sese duyarlılığı.")]
    public float waveStrength = 6f;

    [Header("State (oyun sırasında izlemek için)")]
    public CodecState state = CodecState.Closed;
    public float timer;
    public float length;
    [Tooltip("Açık: video arkada dönüyor ve görüntüsü var.")]
    public bool isVideoRunning;

    private const int WaveBars = 11;
    private const int WaveSteps = 8;

    private readonly List<MonoBehaviour> turnedOff = new List<MonoBehaviour>();
    private readonly float[] samples = new float[WaveBars * 64];
    private readonly float[] wave = new float[WaveBars];
    private AudioClip voice;
    private string text = "";
    private Texture2D dot;
    private GUIStyle style;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (sounds == null || mission == null || videoPlayer == null || turnOffWhileOpen.Count == 0)
        {
            Debug.LogWarning("CodecScreen: Sounds, Mission, Video Player ve Turn Off While Open Inspector'dan atanmalı. M çalışmaz.", this);
            enabled = false;
            return;
        }
        if (sounds.radioTalks.clips.Count == 0) Debug.LogWarning("CodecScreen: GameAudio > M CODEC > Radio Talks boş, M cevap vermez.", this);
        if (bondPicture == null) Debug.LogWarning("CodecScreen: Bond Picture boş, Bond'un yerinde harf görünür.", this);
        if (video == null || speakerPicture != null) return; // the photo comes first
        videoPlayer.clip = video;
        videoPlayer.isLooping = true;
        videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime; // the game stands still during the call
        videoPlayer.Play();
    }

    private void OnDisable()
    {
        if (state != CodecState.Closed) Close();
    }

    private void Update()
    {
        if (!isVideoRunning && videoPlayer.texture != null && videoPlayer.frame > 0) isVideoRunning = true;

        // One frame later, so the Esc that hangs up does not open the pause menu as well.
        if (state == CodecState.HangingUp)
        {
            Close();
            return;
        }

        Keyboard keyboard = Keyboard.current;
        bool pressed = keyboard != null && keyboard[callKey].wasPressedThisFrame;
        if (state == CodecState.Closed)
        {
            if (pressed && mission.state == MissionState.Running) Call();
            return;
        }
        if (pressed || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame))
        {
            state = CodecState.HangingUp;
            return;
        }

        timer += Time.unscaledDeltaTime; // the game itself stands still
        if (state == CodecState.Calling && timer > length) Answer();
        else if (state == CodecState.Talking && timer > length + endPause) state = CodecState.HangingUp;
        UpdateWave();
    }

    private void Call()
    {
        state = CodecState.Calling;
        timer = 0f;
        text = callingText;
        turnedOff.Clear();
        foreach (MonoBehaviour script in turnOffWhileOpen)
        {
            if (script == null || !script.enabled) continue;
            turnedOff.Add(script);
            script.enabled = false;
        }

        // After the scripts: Player Controller and the weapon menu end their slow motion when they are turned off.
        Time.timeScale = 0f;

        length = callTime;
        if (sounds.codecCall != null) length = Mathf.Max(length, sounds.codecCall.length);
        sounds.PlayVoice(sounds.codecCall);
    }

    private void Answer()
    {
        state = CodecState.Talking;
        timer = 0f;
        voice = sounds.radioTalks.Next();
        if (voice == null)
        {
            text = noAnswerText;
            length = 1.5f;
            return;
        }

        int number = sounds.radioTalks.clips.IndexOf(voice);
        text = number < talkTexts.Count ? talkTexts[number] : "";
        length = voice.length;
        sounds.PlayVoice(voice);
        if (isVideoRunning) videoPlayer.frame = 0;
    }

    private void Close()
    {
        state = CodecState.Closed;
        voice = null;
        if (sounds != null) sounds.StopVoice();
        Time.timeScale = 1f;
        foreach (MonoBehaviour script in turnedOff)
        {
            if (script != null) script.enabled = true;
        }
        turnedOff.Clear();
    }

    // Each bar shows how loud its part of the sound is right now.
    private void UpdateWave()
    {
        if (sounds.voiceSource != null && sounds.voiceSource.isPlaying) sounds.voiceSource.GetOutputData(samples, 0);
        else System.Array.Clear(samples, 0, samples.Length);

        int part = samples.Length / WaveBars;
        for (int bar = 0; bar < WaveBars; bar++)
        {
            float loudest = 0f;
            for (int i = 0; i < part; i++) loudest = Mathf.Max(loudest, Mathf.Abs(samples[bar * part + i]));
            float goal = Mathf.Clamp01(loudest * waveStrength);
            wave[bar] = Mathf.Max(goal, wave[bar] - Time.unscaledDeltaTime * 4f);
        }
    }

    // ---------- Drawing ----------

    private void OnGUI()
    {
        if (state == CodecState.Closed || Event.current.type != EventType.Repaint) return;

        if (dot == null) MakeDot();
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.fontStyle = FontStyle.Bold;
            style.wordWrap = true;
        }

        GUI.depth = -5; // in front of the other texts
        float size = Screen.height / 1080f;
        Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
        Fill(screen, backgroundColor);
        GUI.color = dotColor;
        float dotStep = 18f * size;
        GUI.DrawTextureWithTexCoords(screen, dot, new Rect(0f, 0f, screen.width / dotStep, screen.height / dotStep));

        float middle = screen.width * 0.5f;
        float side = portraitSize * size;
        float waveWidth = 480f * size;
        float gap = 40f * size;
        float top = 190f * size;
        Texture moving = isVideoRunning && videoPlayer.texture != null ? videoPlayer.texture : speakerPicture;
        DrawPortrait(new Rect(middle - waveWidth * 0.5f - gap - side, top, side, side), moving, speakerName, false, size);
        DrawPortrait(new Rect(middle + waveWidth * 0.5f + gap, top, side, side), bondPicture, bondName, true, size);
        DrawMiddle(new Rect(middle - waveWidth * 0.5f, top, waveWidth, side), size);

        float textWidth = waveWidth + (gap + side) * 2f;
        Rect box = new Rect(middle - textWidth * 0.5f, top + side + 110f * size, textWidth, 210f * size);
        DrawBox(box, size);
        DrawText(new Rect(box.x + gap, box.y, box.width - gap * 2f, box.height), ShownText(), textFontSize * size, lightColor);
        DrawText(new Rect(box.x, box.yMax + 15f * size, box.width, 40f * size), closeHint, 20f * size, lightColor);
        GUI.color = Color.white;
    }

    // The letters appear while M talks.
    private string ShownText()
    {
        if (state != CodecState.Talking || voice == null) return text;
        float shown = Mathf.Clamp01(timer / Mathf.Max(0.1f, length * 0.8f));
        return text.Substring(0, Mathf.RoundToInt(text.Length * shown));
    }

    private void DrawPortrait(Rect rect, Texture portrait, string title, bool showLetter, float size)
    {
        DrawBox(rect, size);
        if (portrait != null)
        {
            // The middle square of a wide or tall picture, so nothing is stretched.
            float shortSide = Mathf.Min(portrait.width, portrait.height);
            float width = shortSide / portrait.width;
            float height = shortSide / portrait.height;
            GUI.color = portraitTint;
            GUI.DrawTextureWithTexCoords(rect, portrait, new Rect((1f - width) * 0.5f, (1f - height) * 0.5f, width, height));
        }
        else if (showLetter && title != "")
        {
            DrawText(rect, title.Substring(0, 1), 200f * size, lightColor);
        }

        Rect name = new Rect(rect.x, rect.yMax + ink * size, rect.width, 60f * size);
        DrawText(name, title, 36f * size, lightColor);
    }

    private void DrawMiddle(Rect rect, float size)
    {
        DrawBox(rect, size);
        float edge = 24f * size;
        float bottom = rect.y + rect.height * 0.62f;
        float step = (rect.width - edge * 2f) / WaveBars;
        float rise = (bottom - rect.y - edge) / WaveSteps;
        for (int bar = 0; bar < WaveBars; bar++)
        {
            int lit = Mathf.RoundToInt(wave[bar] * WaveSteps);
            for (int i = 0; i < WaveSteps; i++)
            {
                Rect block = new Rect(rect.x + edge + bar * step, bottom - (i + 1) * rise, step * 0.8f, rise * 0.75f);
                Fill(block, i < lit ? lightColor : wavesOffColor);
            }
        }
        DrawText(new Rect(rect.x, bottom, rect.width, rect.yMax - bottom), frequency, 90f * size, lightColor);
    }

    private void DrawBox(Rect rect, float size)
    {
        float edge = ink * size;
        Fill(new Rect(rect.x - edge, rect.y - edge, rect.width + edge * 2f, rect.height + edge * 2f), inkColor);
        Fill(rect, screenColor);
    }

    private void Fill(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
    }

    private void DrawText(Rect rect, string words, float fontSize, Color color)
    {
        GUI.color = Color.white;
        style.alignment = TextAnchor.MiddleCenter;
        style.fontSize = Mathf.Max(8, Mathf.RoundToInt(fontSize));
        style.normal.textColor = inkColor;
        float shadow = Mathf.Max(2f, fontSize * 0.07f);
        GUI.Label(new Rect(rect.x + shadow, rect.y + shadow, rect.width, rect.height), words, style);
        style.normal.textColor = color;
        GUI.Label(rect, words, style);
    }

    // One round comic dot with a soft edge. It is repeated over the whole screen.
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
                dot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(width * 0.28f - distance)));
            }
        }
        dot.Apply();
    }
}
