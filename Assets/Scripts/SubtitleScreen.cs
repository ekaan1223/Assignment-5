using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the soldiers say, at the bottom of the screen. The nearer Bond is to the speaker, the clearer the text;
/// too far away nothing shows. When several soldiers talk, the clearest one is shown.
/// </summary>
public class SubtitleScreen : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Player. Uzaklık ona göre ölçülür.")]
    public Transform listener;

    [Header("Distance")]
    [Tooltip("Bu kadar yakındayken yazı tam görünür (metre).")]
    public float clearDistance = 4f;
    [Tooltip("Bundan uzakta yazı hiç görünmez (metre).")]
    public float farDistance = 16f;

    [Header("Look")]
    public int fontSize = 24;
    public Color textColor = Color.white;
    public Color speakerColor = new Color(1f, 0.85f, 0.1f, 1f);
    [Tooltip("Yazının arkasındaki kutu.")]
    public Color backColor = new Color(0f, 0f, 0f, 0.6f);
    [Tooltip("Ekranın altından uzaklık (piksel).")]
    public float bottomSpace = 70f;

    [Header("State (oyun sırasında izlemek için)")]
    public string shownText = "";
    [Tooltip("0 = görünmüyor, 1 = tam.")]
    public float opacity;

    private class Line
    {
        public string speaker;
        public string text;
        public Transform source;
        public float left;
    }

    private List<Line> lines = new List<Line>();
    private string shownSpeaker = "";
    private GUIStyle style;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (listener != null) return;
        Debug.LogWarning("SubtitleScreen: Listener (Player) Inspector'dan atanmalı. Alt yazı çıkmaz.", this);
        enabled = false;
    }

    /// <summary>One line at a time for each speaker: a new one takes the place of the old one.</summary>
    public void Show(string speaker, string text, Transform source, float seconds)
    {
        Clear(source);
        Line line = new Line();
        line.speaker = speaker;
        line.text = text;
        line.source = source;
        line.left = seconds;
        lines.Add(line);
    }

    public void Clear(Transform source)
    {
        lines.RemoveAll(line => line.source == source);
    }

    public void ClearAll()
    {
        lines.Clear();
    }

    private void Update()
    {
        opacity = 0f;
        shownText = "";
        for (int i = lines.Count - 1; i >= 0; i--)
        {
            Line line = lines[i];
            line.left -= Time.deltaTime;
            if (line.left <= 0f || line.source == null)
            {
                lines.RemoveAt(i);
                continue;
            }
            float clear = Mathf.InverseLerp(farDistance, clearDistance, Vector3.Distance(listener.position, line.source.position));
            if (clear <= opacity) continue;
            opacity = clear;
            shownText = line.text;
            shownSpeaker = line.speaker;
        }
    }

    private void OnGUI()
    {
        if (opacity <= 0f) return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontStyle = FontStyle.Bold;
            style.wordWrap = true;
            style.richText = true;
        }
        style.fontSize = fontSize;

        string text = "<color=#" + ColorUtility.ToHtmlStringRGB(speakerColor) + ">" + shownSpeaker + ":</color> " + shownText;
        GUIContent content = new GUIContent(text);
        float width = Mathf.Min(Screen.width * 0.7f, style.CalcSize(content).x + 40f);
        float height = style.CalcHeight(content, width - 30f) + 14f;
        Rect box = new Rect((Screen.width - width) * 0.5f, Screen.height - bottomSpace - height, width, height);

        GUI.color = new Color(backColor.r, backColor.g, backColor.b, backColor.a * opacity);
        GUI.DrawTexture(box, Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, opacity);
        style.normal.textColor = textColor;
        GUI.Label(new Rect(box.x + 15f, box.y, box.width - 30f, box.height), content, style);
        GUI.color = Color.white;
    }
}
