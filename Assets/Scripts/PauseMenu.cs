using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Simple pause menu: Esc stops the game and shows Resume / Options / Restart / Quit. Mouse, or W/S and Enter.
/// Options has a slider for the effects, the voices and the music: drag it, or A/D. Esc goes back.
/// While paused the scripts in "Turn Off While Paused" are disabled, so no key reaches the game,
/// slow motion cannot change the time, and the camera frees the mouse. They are turned on again afterwards.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Durunca kapanan scriptler: Player Controller, Player Interaction, Third Person Camera, Spy Vision, Skydive Intro.")]
    public List<MonoBehaviour> turnOffWhilePaused = new List<MonoBehaviour>();

    [Tooltip("Ses kaydırıcılarının ayarladığı Sound Options.")]
    public SoundOptions soundOptions;

    [Header("Keys")]
    public Key pauseKey = Key.Escape;

    [Header("Look")]
    public string title = "PAUSED";
    public string resumeText = "RESUME";
    public string optionsText = "OPTIONS";
    public string restartText = "RESTART";
    public string quitText = "QUIT";
    public string backText = "BACK";
    [Tooltip("Kaydırıcıların isimleri. Sırası değişmesin: efektler, konuşmalar, müzik.")]
    public string[] sliderTexts = { "VFX", "VOICE LINES", "MUSIC" };
    public int titleFontSize = 48;
    public int buttonFontSize = 24;
    public Vector2 buttonSize = new Vector2(280f, 56f);
    [Tooltip("Ses kaydırıcısının çizgisi.")]
    public Vector2 sliderSize = new Vector2(360f, 16f);
    [Tooltip("Arkadaki karartma.")]
    public Color backgroundColor = new Color(0f, 0f, 0f, 0.65f);
    public Color buttonColor = new Color(0.1f, 0.1f, 0.1f, 0.9f);
    [Tooltip("Seçili düğmenin rengi.")]
    public Color selectedColor = new Color(1f, 0.85f, 0.1f, 1f);

    [Header("State (oyun sırasında izlemek için)")]
    public bool isPaused;
    [Tooltip("Açık: ses kaydırıcıları görünüyor.")]
    public bool isInOptions;
    [Tooltip("0 = Resume, 1 = Options, 2 = Restart, 3 = Quit. Options'ta: 0-2 = kaydırıcılar, 3 = Back.")]
    public int selected;

    private List<MonoBehaviour> turnedOff = new List<MonoBehaviour>();
    private const int lineCount = 4; // the menu and the options both have four lines
    private int dragged = -1; // the slider that the mouse holds
    private Vector2 lastMouse;
    private GUIStyle textStyle;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (turnOffWhilePaused.Count == 0)
        {
            Debug.LogWarning("PauseMenu: Turn Off While Paused listesi boş. Oyun durunca tuşlar yine çalışır.", this);
        }
        if (soundOptions == null) Debug.LogWarning("PauseMenu: Sound Options boş, ses kaydırıcıları çalışmaz.", this);
    }

    private void OnDisable()
    {
        if (isPaused) Resume();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard[pauseKey].wasPressedThisFrame)
        {
            if (isInOptions) CloseOptions();
            else if (isPaused) Resume();
            else Pause();
            return;
        }
        if (!isPaused) return;

        if (keyboard != null)
        {
            if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame) selected = (selected + lineCount - 1) % lineCount;
            if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame) selected = (selected + 1) % lineCount;
            if (keyboard.enterKey.wasPressedThisFrame)
            {
                Choose(selected);
                return;
            }
            if (isInOptions && selected < 3)
            {
                float change = 0f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) change = 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) change = -1f;
                if (change != 0f && soundOptions != null) soundOptions.Set(selected, soundOptions.Get(selected) + change * 0.6f * Time.unscaledDeltaTime);
            }
        }

        // The mouse is read here and not in OnGUI, because OnGUI gets no clicks from the new Input System.
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        Vector2 point = mouse.position.ReadValue();
        point.y = Screen.height - point.y;
        if (!mouse.leftButton.isPressed) dragged = -1;
        if (dragged >= 0) DragSlider(point);
        for (int i = 0; i < lineCount; i++)
        {
            bool isSlider = isInOptions && i < 3;
            Rect rect = isSlider ? SliderLine(i) : ButtonRect(i);
            if (dragged >= 0 || !rect.Contains(point)) continue;
            if (point != lastMouse) selected = i;
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (isSlider)
                {
                    dragged = i;
                    DragSlider(point);
                    break;
                }
                Choose(i);
                return;
            }
        }
        lastMouse = point;
    }

    private void Pause()
    {
        isPaused = true;
        selected = 0;

        // Only the scripts that were on are turned on again later (the skydive is off after the landing).
        turnedOff.Clear();
        foreach (MonoBehaviour script in turnOffWhilePaused)
        {
            if (script == null || !script.enabled) continue;
            turnedOff.Add(script);
            script.enabled = false;
        }

        // After the scripts: Player Controller ends its slow motion (time back to 1) when it is turned off.
        Time.timeScale = 0f;
        AudioListener.pause = true;
    }

    private void Resume()
    {
        if (isInOptions) CloseOptions();
        isPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        foreach (MonoBehaviour script in turnedOff)
        {
            if (script != null) script.enabled = true;
        }
        turnedOff.Clear();
    }

    private void OpenOptions()
    {
        isInOptions = true;
        selected = 0;
        dragged = -1;
    }

    private void CloseOptions()
    {
        isInOptions = false;
        selected = 1;
        if (soundOptions != null) soundOptions.Save();
    }

    private void DragSlider(Vector2 point)
    {
        selected = dragged;
        Rect bar = SliderBar(dragged);
        if (soundOptions != null) soundOptions.Set(dragged, (point.x - bar.x) / bar.width);
    }

    private void Choose(int button)
    {
        if (isInOptions)
        {
            if (button == 3) CloseOptions();
        }
        else if (button == 0)
        {
            Resume();
        }
        else if (button == 1)
        {
            OpenOptions();
        }
        else if (button == 2)
        {
            Resume();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
        else
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    private Rect ButtonRect(int i)
    {
        float x = (Screen.width - buttonSize.x) * 0.5f;
        float y = Screen.height * 0.45f + i * (buttonSize.y + 14f);
        return new Rect(x, y, buttonSize.x, buttonSize.y);
    }

    // The whole line of a slider: name, bar and number.
    private Rect SliderLine(int i)
    {
        Rect bar = SliderBar(i);
        return new Rect(bar.x - 240f, ButtonRect(i).y, bar.width + 340f, buttonSize.y);
    }

    private Rect SliderBar(int i)
    {
        Rect line = ButtonRect(i);
        return new Rect((Screen.width - sliderSize.x) * 0.5f, line.center.y - sliderSize.y * 0.5f, sliderSize.x, sliderSize.y);
    }

    private void OnGUI()
    {
        if (!isPaused) return;

        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label);
            textStyle.alignment = TextAnchor.MiddleCenter;
            textStyle.fontStyle = FontStyle.Bold;
        }

        GUI.depth = -10; // in front of the other texts
        DrawBox(new Rect(0f, 0f, Screen.width, Screen.height), backgroundColor);
        DrawText(new Rect(0f, Screen.height * 0.45f - titleFontSize * 2.5f, Screen.width, titleFontSize * 2f), isInOptions ? optionsText : title, titleFontSize, Color.white);
        if (isInOptions)
        {
            for (int i = 0; i < 3; i++) DrawSlider(i);
            DrawButton(3, backText);
            return;
        }
        DrawButton(0, resumeText);
        DrawButton(1, optionsText);
        DrawButton(2, restartText);
        DrawButton(3, quitText);
    }

    private void DrawSlider(int i)
    {
        Rect bar = SliderBar(i);
        float value = soundOptions != null ? soundOptions.Get(i) : 0f;
        Color color = i == selected ? selectedColor : Color.white;
        DrawBox(SliderLine(i), buttonColor);
        DrawText(new Rect(bar.x - 230f, bar.center.y - 25f, 210f, 50f), i < sliderTexts.Length ? sliderTexts[i] : "", buttonFontSize, color);
        DrawBox(bar, new Color(1f, 1f, 1f, 0.2f));
        DrawBox(new Rect(bar.x, bar.y, bar.width * value, bar.height), color);
        DrawBox(new Rect(bar.x + bar.width * value - 5f, bar.y - 8f, 10f, bar.height + 16f), color);
        DrawText(new Rect(bar.xMax + 10f, bar.center.y - 25f, 80f, 50f), Mathf.RoundToInt(value * 100f).ToString(), buttonFontSize, color);
    }

    private void DrawButton(int i, string text)
    {
        bool isSelected = i == selected;
        DrawBox(ButtonRect(i), isSelected ? selectedColor : buttonColor);
        DrawText(ButtonRect(i), text, buttonFontSize, isSelected ? Color.black : Color.white);
    }

    private void DrawBox(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawText(Rect rect, string text, int size, Color color)
    {
        textStyle.fontSize = size;
        textStyle.normal.textColor = color;
        GUI.Label(rect, text, textStyle);
    }
}
