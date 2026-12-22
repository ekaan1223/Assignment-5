using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Simple pause menu: Esc stops the game and shows Resume / Restart / Quit. Mouse, or W/S and Enter.
/// While paused the scripts in "Turn Off While Paused" are disabled, so no key reaches the game,
/// slow motion cannot change the time, and the camera frees the mouse. They are turned on again afterwards.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Durunca kapanan scriptler: Player Controller, Player Interaction, Third Person Camera, Spy Vision, Skydive Intro.")]
    public List<MonoBehaviour> turnOffWhilePaused = new List<MonoBehaviour>();

    [Header("Keys")]
    public Key pauseKey = Key.Escape;

    [Header("Look")]
    public string title = "PAUSED";
    public string resumeText = "RESUME";
    public string restartText = "RESTART";
    public string quitText = "QUIT";
    public int titleFontSize = 48;
    public int buttonFontSize = 24;
    public Vector2 buttonSize = new Vector2(280f, 56f);
    [Tooltip("Arkadaki karartma.")]
    public Color backgroundColor = new Color(0f, 0f, 0f, 0.65f);
    public Color buttonColor = new Color(0.1f, 0.1f, 0.1f, 0.9f);
    [Tooltip("Seçili düğmenin rengi.")]
    public Color selectedColor = new Color(1f, 0.85f, 0.1f, 1f);

    [Header("State (oyun sırasında izlemek için)")]
    public bool isPaused;
    [Tooltip("0 = Resume, 1 = Restart, 2 = Quit.")]
    public int selected;

    private List<MonoBehaviour> turnedOff = new List<MonoBehaviour>();
    private Vector2 lastMouse;
    private GUIStyle textStyle;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (turnOffWhilePaused.Count == 0)
        {
            Debug.LogWarning("PauseMenu: Turn Off While Paused listesi boş. Oyun durunca tuşlar yine çalışır.", this);
        }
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
            if (isPaused) Resume();
            else Pause();
            return;
        }
        if (!isPaused) return;

        if (keyboard != null)
        {
            if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame) selected = (selected + 2) % 3;
            if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame) selected = (selected + 1) % 3;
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
        for (int i = 0; i < 3; i++)
        {
            if (!ButtonRect(i).Contains(point)) continue;
            if (point != lastMouse) selected = i;
            if (mouse.leftButton.wasPressedThisFrame)
            {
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
        isPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        foreach (MonoBehaviour script in turnedOff)
        {
            if (script != null) script.enabled = true;
        }
        turnedOff.Clear();
    }

    private void Choose(int button)
    {
        if (button == 0)
        {
            Resume();
        }
        else if (button == 1)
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
        DrawText(new Rect(0f, Screen.height * 0.45f - titleFontSize * 2.5f, Screen.width, titleFontSize * 2f), title, titleFontSize, Color.white);
        DrawButton(0, resumeText);
        DrawButton(1, restartText);
        DrawButton(2, quitText);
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
