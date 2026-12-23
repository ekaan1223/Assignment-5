using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Comic book sound words (SKINT!, WHOOSH!, POW!) that pop up at a point in the world, grow, rise and fade.
/// Put this on any one object in the scene (the Player is fine). Other scripts call ComicWords.Show("POW!", position).
/// </summary>
public class ComicWords : MonoBehaviour
{
    [Tooltip("Main Camera. Yazılar bu kameraya göre ekrana çizilir.")]
    public Camera viewCamera;

    [Header("Look")]
    [Tooltip("Boşsa Unity'nin varsayılan fontu. Kalın bir çizgi roman fontu sürükleyebilirsin.")]
    public Font font;
    public int fontSize = 44;
    public Color textColor = new Color(1f, 0.85f, 0.1f, 1f);
    public Color outlineColor = Color.black;
    [Tooltip("Siyah kontur kalınlığı (piksel).")]
    public int outlineSize = 3;
    [Tooltip("Yazının rastgele eğilebileceği en büyük açı (derece).")]
    public float maxTilt = 15f;

    [Header("Motion")]
    [Tooltip("Yazının ekranda kalma süresi (saniye).")]
    public float lifeTime = 0.8f;
    [Tooltip("Yazının yukarı kayma hızı (metre/saniye).")]
    public float riseSpeed = 0.6f;
    [Tooltip("İlk anda ne kadar büyüyüp geri oturduğu. 1 = hiç.")]
    public float popScale = 1.3f;

    private class Word
    {
        public string text;
        public Vector3 position;
        public Transform follow;
        public float age;
        public float tilt;
    }

    private List<Word> words = new List<Word>();
    private GUIStyle style;

    private void Awake()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
    }

    public void Show(string text, Vector3 position)
    {
        if (string.IsNullOrEmpty(text)) return;

        Word word = new Word();
        word.text = text;
        word.position = position;
        word.tilt = Random.Range(-maxTilt, maxTilt);
        words.Add(word);
    }

    /// <summary>The word stays with this object, so it can be read even when he falls fast.</summary>
    public void Show(string text, Transform follow, Vector3 offset)
    {
        if (string.IsNullOrEmpty(text)) return;

        Show(text, offset);
        words[words.Count - 1].follow = follow;
    }

    private void Update()
    {
        for (int i = words.Count - 1; i >= 0; i--)
        {
            words[i].age += Time.deltaTime;
            words[i].position += Vector3.up * riseSpeed * Time.deltaTime;
            if (words[i].age > lifeTime) words.RemoveAt(i);
        }
    }

    private void OnGUI()
    {
        Camera cam = viewCamera;
        if (cam == null || words.Count == 0) return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontStyle = FontStyle.Bold;
        }
        style.font = font;

        foreach (Word word in words)
        {
            Vector3 place = word.follow != null ? word.follow.position + word.position : word.position;
            Vector3 screen = cam.WorldToScreenPoint(place);
            if (screen.z < 0f) continue;

            float t = word.age / lifeTime;
            // Quick pop: grows past full size, then settles.
            float scale = t < 0.15f ? Mathf.Lerp(0.3f, popScale, t / 0.15f) : Mathf.Lerp(popScale, 1f, (t - 0.15f) / 0.2f);
            float alpha = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
            style.fontSize = Mathf.Max(1, Mathf.RoundToInt(fontSize * scale));

            Vector2 center = new Vector2(screen.x, Screen.height - screen.y);
            Rect rect = new Rect(center.x - 300f, center.y - 100f, 600f, 200f);

            Matrix4x4 oldMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(word.tilt, center);

            style.normal.textColor = new Color(outlineColor.r, outlineColor.g, outlineColor.b, outlineColor.a * alpha);
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    if (x == 0 && y == 0) continue;
                    Rect offset = rect;
                    offset.x += x * outlineSize;
                    offset.y += y * outlineSize;
                    GUI.Label(offset, word.text, style);
                }
            }

            style.normal.textColor = new Color(textColor.r, textColor.g, textColor.b, textColor.a * alpha);
            GUI.Label(rect, word.text, style);

            GUI.matrix = oldMatrix;
        }
    }
}
