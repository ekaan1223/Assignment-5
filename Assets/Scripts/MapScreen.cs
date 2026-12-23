using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// M opens the map over the whole screen and closes it again; the game stands still meanwhile, like in the pause menu.
/// The picture goes into "Map". Only during the mission. Every reference is assigned in the Inspector.
/// </summary>
public class MapScreen : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Harita sadece görev sürerken açılır.")]
    public MissionManager mission;
    [Tooltip("Harita açıkken kapanan scriptler: Pause Menu'deki liste, Pause Menu'nün kendisi ve Radio Talk.")]
    public List<MonoBehaviour> turnOffWhileOpen = new List<MonoBehaviour>();

    [Header("Map (haritanı buraya koy)")]
    [Tooltip("Haritanın resmi. Ekrana sığacak kadar büyür, oranı bozulmaz.")]
    public Texture map;

    [Header("Key")]
    public Key mapKey = Key.M;

    [Header("Look")]
    public Color backgroundColor = new Color(0.05f, 0.05f, 0.07f, 0.95f);
    [Tooltip("Haritanın ekranın kenarına uzaklığı (1080p ekrana göre piksel).")]
    public float margin = 60f;
    [Tooltip("Resim boşken çıkan yazı.")]
    public string emptyText = "NO MAP YET";
    public string closeHint = "M to close";
    public int fontSize = 22;

    [Header("State (oyun sırasında izlemek için)")]
    public bool isOpen;

    private List<MonoBehaviour> turnedOff = new List<MonoBehaviour>();
    private bool closing;
    private GUIStyle textStyle;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (mission == null || turnOffWhileOpen.Count == 0)
        {
            Debug.LogWarning("MapScreen: Mission ve Turn Off While Open Inspector'dan atanmalı. Harita açılmaz.", this);
            enabled = false;
            return;
        }
        if (map == null) Debug.LogWarning("MapScreen: Map resmi boş, harita ekranı boş açılır.", this);
    }

    private void OnDisable()
    {
        if (isOpen) Close();
    }

    private void Update()
    {
        // One frame later, so the Esc that closes the map does not open the pause menu as well.
        if (closing)
        {
            Close();
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        bool pressed = keyboard[mapKey].wasPressedThisFrame;
        if (isOpen) closing = pressed || keyboard.escapeKey.wasPressedThisFrame;
        else if (pressed && mission.state == MissionState.Running) Open();
    }

    private void Open()
    {
        isOpen = true;
        turnedOff.Clear();
        foreach (MonoBehaviour script in turnOffWhileOpen)
        {
            if (script == null || !script.enabled) continue;
            turnedOff.Add(script);
            script.enabled = false;
        }

        // After the scripts: Player Controller and the weapon menu end their slow motion when they are turned off.
        Time.timeScale = 0f;
    }

    private void Close()
    {
        isOpen = false;
        closing = false;
        Time.timeScale = 1f;
        foreach (MonoBehaviour script in turnedOff)
        {
            if (script != null) script.enabled = true;
        }
        turnedOff.Clear();
    }

    private void OnGUI()
    {
        if (!isOpen || Event.current.type != EventType.Repaint) return;

        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label);
            textStyle.alignment = TextAnchor.MiddleCenter;
            textStyle.fontStyle = FontStyle.Bold;
        }

        GUI.depth = -5; // in front of the other texts
        Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
        GUI.color = backgroundColor;
        GUI.DrawTexture(screen, Texture2D.whiteTexture);
        GUI.color = Color.white;

        float size = Screen.height / 1080f;
        float edge = margin * size;
        Rect inside = new Rect(edge, edge, screen.width - edge * 2f, screen.height - edge * 2f);
        textStyle.normal.textColor = Color.white;
        textStyle.fontSize = Mathf.RoundToInt(fontSize * 2f * size);
        if (map != null) GUI.DrawTexture(inside, map, ScaleMode.ScaleToFit);
        else GUI.Label(inside, emptyText, textStyle);
        textStyle.fontSize = Mathf.RoundToInt(fontSize * size);
        GUI.Label(new Rect(0f, screen.height - edge, screen.width, edge), closeHint, textStyle);
    }
}
