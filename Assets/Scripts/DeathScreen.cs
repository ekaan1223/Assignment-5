using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Bond is dead: blood runs down the screen like in the old Bond films, M talks to him with subtitles, then Replay or Quit.
/// Whoever sees that Bond is dead calls Ask every frame; it answers true once, when the player chose Replay, and the caller
/// starts again at his own place (MissionManager: landing place or castle entrance, SkydiveIntro: the fall).
/// The same screen with other texts, without blood and with its own voices also ends a failed, a partly complete and a
/// complete mission.
/// Every reference is assigned in the Inspector.
/// </summary>
public class DeathScreen : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("M'in sesi buradan çalar (Talk Source, Voice Lines ayarına bağlı). Boşsa sadece alt yazı çıkar.")]
    public GameAudio sounds;
    [Tooltip("Main Camera'daki Third Person Camera. Ekran açıkken fare kamerayı döndürmez.")]
    public ThirdPersonCamera cameraRig;
    [Tooltip("Ölünce açık olan konuşma kutusu kapanır.")]
    public BriefingScreen briefingScreen;
    [Tooltip("Kanın alt kenarı: yukarısı dolu, aşağısı damlalı beyaz resim (UI_BloodEdge_01a).")]
    public Texture2D bloodEdge;

    [Header("M's voice (Kaan kaydedecek)")]
    [Tooltip("M'in ses kayıtları. Sırası Voice Texts ile aynı: Element 0 ilk yazının kaydı. Eksik olan yazı sessiz çıkar.")]
    public SoundSet voices = new SoundSet();
    [Tooltip("M'in sözleri. Ekran her açıldığında rastgele biri gelir, iki kez üst üste aynısı gelmez.")]
    [TextArea(2, 5)] public List<string> voiceTexts = new List<string> { "Bond? Bond, cevap ver! BOOOND!" };
    [Tooltip("M'in yüzü, sözün yanında. Sırası Voice Texts ile aynı: Element 0 ilk yazının fotoğrafı. Eksik olan yazı fotoğrafsız çıkar.")]
    public List<Texture2D> photos = new List<Texture2D>();
    [Tooltip("Fotoğrafı konuşma kutusundaki gibi çizgi roman yapan malzeme (M_UI_ComicPhoto_01a). Boşsa fotoğraf renkli çıkar.")]
    public Material photoMaterial;
    [Tooltip("Fotoğrafın boyu, ekran yüksekliğine göre. 0.2 = beşte biri.")]
    [Range(0.05f, 0.35f)] public float photoSize = 0.2f;
    public string speaker = "M";
    [Tooltip("Kan inmeye başladıktan kaç saniye sonra konuşur.")]
    public float voiceDelay = 1.2f;
    [Tooltip("Ses kaydı yokken yazının ekranda kaldığı süre (saniye).")]
    public float textTime = 5f;

    [Header("Blood")]
    [Tooltip("Kapalı: kan inmez, ekran kararır (Mission Failed ekranı).")]
    public bool hasBlood = true;
    [Tooltip("Kan yokken arkadaki karartma.")]
    public Color darkColor = new Color(0f, 0f, 0f, 0.85f);
    [Tooltip("Kanın ekranın altına inme süresi (saniye).")]
    public float bloodTime = 2.6f;
    public Color bloodColor = new Color(0.62f, 0f, 0.02f, 0.8f);
    [Tooltip("Arkadan daha hızlı inen ikinci kat.")]
    public Color backBloodColor = new Color(0.35f, 0f, 0.01f, 0.7f);

    [Header("Menu")]
    public string title = "BOND IS DOWN";
    public string replayText = "REPLAY";
    public string quitText = "QUIT";
    [Tooltip("Düğmeler kaç saniye sonra çıkar.")]
    public float menuDelay = 1.8f;
    public int titleFontSize = 60;
    public int buttonFontSize = 24;
    public int subtitleFontSize = 26;
    public Vector2 buttonSize = new Vector2(280f, 56f);
    public Color titleColor = Color.white;
    public Color buttonColor = new Color(0.1f, 0.1f, 0.1f, 0.9f);
    public Color selectedColor = new Color(1f, 0.85f, 0.1f, 1f);

    [Header("State (oyun sırasında izlemek için)")]
    [Tooltip("Başlığın altındaki satır. Ekranı açan script yazar.")]
    public string note = "";
    public bool isOpen;
    public float timer;
    [Tooltip("0 = Replay, 1 = Quit.")]
    public int selected;

    private bool isReplayChosen;
    private bool hasSpoken;
    private int lastVoice = -1;
    private string subtitle = "";
    private float subtitleLeft;
    private RenderTexture comicPhoto; // the photo of this line, drawn with Photo Material
    private Vector2 lastMouse;
    private GUIStyle textStyle;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (cameraRig == null) Debug.LogWarning("DeathScreen: Camera Rig boş, ölüm ekranında fare kamerayı döndürür.", this);
        if (hasBlood && bloodEdge == null) Debug.LogWarning("DeathScreen: Blood Edge boş, kan düz bir çizgi gibi iner.", this);
        if (sounds == null) Debug.LogWarning("DeathScreen: Sounds boş, M'in sesi çalmaz.", this);
        else if (voices.clips.Count == 0) Debug.LogWarning("DeathScreen: Voices boş, sadece alt yazı çıkar.", this);
        if (photoMaterial == null) Debug.LogWarning("DeathScreen: Photo Material boş, M'in fotoğrafı renkli çıkar.", this);
        if (photos.Count < voiceTexts.Count || photos.Contains(null)) Debug.LogWarning("DeathScreen: Photos eksik, bazı sözler M'in yüzü olmadan çıkar.", this);
    }

    /// <summary>Opens the screen if it is not open. Returns true once: the player wants to play again, and the screen is closed.</summary>
    public bool Ask()
    {
        if (!isOpen) Open();
        if (!isReplayChosen) return false;
        Close();
        return true;
    }

    private void Open()
    {
        isOpen = true;
        isReplayChosen = false;
        hasSpoken = false;
        timer = 0f;
        selected = 0;
        subtitleLeft = 0f;
        if (briefingScreen != null) briefingScreen.Stop();
    }

    private void OnDestroy()
    {
        if (comicPhoto != null) comicPhoto.Release();
    }

    private void Close()
    {
        isOpen = false;
        isReplayChosen = false;
        if (sounds != null) sounds.StopTalk();
        if (cameraRig != null) cameraRig.isLookLocked = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    private void Update()
    {
        if (!isOpen || AudioListener.pause) return; // the pause menu is in front

        if (cameraRig != null) cameraRig.isLookLocked = true;
        Cursor.lockState = CursorLockMode.None;
        timer += Time.unscaledDeltaTime;
        subtitleLeft -= Time.unscaledDeltaTime;
        if (!hasSpoken && timer >= voiceDelay) Speak();
        if (timer >= menuDelay) UpdateMenu();
    }

    private void Speak()
    {
        hasSpoken = true;
        int count = Mathf.Max(voiceTexts.Count, voices.clips.Count);
        if (count == 0) return;
        int number = Random.Range(0, count);
        if (number == lastVoice) number = (number + 1) % count;
        lastVoice = number;
        MakeComicPhoto(number < photos.Count ? photos[number] : null);
        AudioClip voice = number < voices.clips.Count ? voices.clips[number] : null;
        subtitle = number < voiceTexts.Count ? voiceTexts[number] : "";
        subtitleLeft = voice != null ? voice.length + 0.5f : textTime;
        if (voice != null && sounds != null) sounds.PlayTalk(voice, voices.volume);
    }

    // Once for each line, as large as it is on the screen, so the ink lines and the dots stay sharp.
    private void MakeComicPhoto(Texture2D photo)
    {
        if (comicPhoto != null) comicPhoto.Release();
        comicPhoto = null;
        if (photo == null || photoMaterial == null) return;
        float scale = Screen.height * photoSize / Mathf.Min(photo.width, photo.height);
        comicPhoto = new RenderTexture(Mathf.RoundToInt(photo.width * scale), Mathf.RoundToInt(photo.height * scale), 0);
        Graphics.Blit(photo, comicPhoto, photoMaterial);
    }

    private void UpdateMenu()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame) selected = 1 - selected;
            if (keyboard.enterKey.wasPressedThisFrame)
            {
                Choose(selected);
                return;
            }
        }

        // The mouse is read here and not in OnGUI, because OnGUI gets no clicks from the new Input System.
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        Vector2 point = mouse.position.ReadValue();
        point.y = Screen.height - point.y;
        for (int i = 0; i < 2; i++)
        {
            if (!ButtonRect(i).Contains(point)) continue;
            if (point != lastMouse) selected = i;
            if (mouse.leftButton.wasReleasedThisFrame) Choose(i); // not the press, or Bond would shoot with the same click
        }
        lastMouse = point;
    }

    private void Choose(int button)
    {
        if (button == 0)
        {
            isReplayChosen = true;
            return;
        }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------- Drawing ----------

    private void OnGUI()
    {
        if (!isOpen || Event.current.type != EventType.Repaint) return;

        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label);
            textStyle.alignment = TextAnchor.MiddleCenter;
            textStyle.fontStyle = FontStyle.Bold;
            textStyle.wordWrap = true;
        }

        GUI.depth = -5; // in front of the game's texts and the black of the fall, behind the pause menu
        float share = timer / Mathf.Max(0.01f, bloodTime);
        if (hasBlood)
        {
            DrawBlood(share * 1.35f, backBloodColor, true);
            DrawBlood(share, bloodColor, false);
        }
        else
        {
            GUI.color = new Color(darkColor.r, darkColor.g, darkColor.b, darkColor.a * Mathf.Clamp01(share * 2f));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        if (timer >= menuDelay)
        {
            DrawText(new Rect(0f, Screen.height * 0.24f, Screen.width, titleFontSize * 2f), title, titleFontSize, titleColor);
            if (note != "") DrawText(new Rect(0f, Screen.height * 0.24f + titleFontSize * 1.9f, Screen.width, 40f), note, 22, Color.white);
            DrawButton(0, replayText);
            DrawButton(1, quitText);
        }
        if (hasSpoken && subtitleLeft > 0f && subtitle != "")
        {
            Texture photo = lastVoice < photos.Count ? photos[lastVoice] : null;
            if (comicPhoto != null) photo = comicPhoto;
            float size = photo != null ? Mathf.Round(Screen.height * photoSize) : 0f;
            float width = Screen.width * 0.7f - size;
            float left = Mathf.Round((Screen.width - size - width) * 0.5f);
            if (photo != null) DrawPhoto(new Rect(left, Mathf.Round(Screen.height * 0.96f - size), size, size), photo);
            DrawText(new Rect(left + size, Screen.height * 0.8f, width, subtitleFontSize * 4.5f), speaker + ": " + subtitle, subtitleFontSize, Color.white);
        }
    }

    // In a thin frame, like in the talking box.
    private void DrawPhoto(Rect rect, Texture photo)
    {
        GUI.color = selectedColor;
        GUI.DrawTexture(new Rect(rect.x - 4f, rect.y - 4f, rect.width + 8f, rect.height + 8f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(rect, photo, ScaleMode.ScaleAndCrop, false);
    }

    // share 0 = above the screen, 1 = the whole screen is red. The drops get longer on their way.
    private void DrawBlood(float share, Color color, bool isMirrored)
    {
        share = Mathf.Clamp01(share);
        float edge = Mathf.Round(Screen.height * Mathf.Lerp(0.12f, 0.45f, share));
        float full = Mathf.Round((Screen.height + edge) * share * share * (3f - 2f * share) - edge); // the filled part ends here
        GUI.color = color;
        if (full > 0f) GUI.DrawTexture(new Rect(0f, 0f, Screen.width, full), Texture2D.whiteTexture);
        if (bloodEdge != null && full < Screen.height) GUI.DrawTextureWithTexCoords(new Rect(0f, full, Screen.width, edge), bloodEdge, isMirrored ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f));
        GUI.color = Color.white;
    }

    private Rect ButtonRect(int i)
    {
        return new Rect((Screen.width - buttonSize.x) * 0.5f, Screen.height * 0.45f + i * (buttonSize.y + 14f), buttonSize.x, buttonSize.y);
    }

    private void DrawButton(int i, string text)
    {
        bool isSelected = i == selected;
        GUI.color = isSelected ? selectedColor : buttonColor;
        GUI.DrawTexture(ButtonRect(i), Texture2D.whiteTexture);
        GUI.color = Color.white;
        textStyle.fontSize = buttonFontSize;
        textStyle.normal.textColor = isSelected ? Color.black : Color.white;
        GUI.Label(ButtonRect(i), text, textStyle);
    }

    private void DrawText(Rect rect, string text, int size, Color color)
    {
        textStyle.fontSize = size;
        textStyle.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, textStyle);
        textStyle.normal.textColor = color;
        GUI.Label(rect, text, textStyle);
    }
}
