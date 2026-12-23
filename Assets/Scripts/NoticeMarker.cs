using UnityEngine;

/// <summary>
/// The triangle above a soldier or a searchlight that looks at Bond and is not sure yet. It is yellow and fills with red from its tip upwards;
/// when it is all red Bond is seen. When Bond gets out of sight it empties again. The riser grows with the fullest triangle
/// and has its loudest moment exactly when Bond is seen. The filling itself is Notice in EnemyGuard.
/// Every reference is assigned in the Inspector.
/// </summary>
public class NoticeMarker : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Sahnedeki AlarmSystem. Askerler onun listesinden gelir.")]
    public AlarmSystem alarm;
    [Tooltip("Main Camera.")]
    public Camera viewCamera;
    [Tooltip("Beyaz üçgen (UI_NoticeMarker_01a). Renkleri aşağıdan gelir.")]
    public Texture2D shape;
    [Tooltip("Riser'ı çalan 2D Audio Source. Boşsa ses çalmaz.")]
    public AudioSource riserSource;
    [Tooltip("Riser sesi. Boşsa ses çalmaz.")]
    public AudioClip riser;

    [Header("Look")]
    public Color startColor = new Color(0.984f, 0.949f, 0.212f, 1f);
    public Color fillColor = Color.red;
    public Color outlineColor = Color.black;
    [Tooltip("Üçgenin yüksekliği (piksel, 1080p ekranda).")]
    public float size = 46f;
    [Tooltip("Siyah kenarın kalınlığı (piksel, 1080p ekranda).")]
    public float outline = 5f;
    [Tooltip("Askerin ayağından bu kadar yukarıda durur (metre).")]
    public float height = 2.15f;

    [Header("Riser")]
    [Range(0f, 1f)] public float riserVolume = 0.7f;
    [Tooltip("Sesin en yüksek anı (saniye). Üçgen tam kırmızı olunca burası çalar.")]
    public float riserPeak = 5.1f;
    [Tooltip("Bond görüşten çıkınca ya da görülünce sesin kısılma süresi (saniye).")]
    public float riserFadeTime = 0.35f;

    private void Start()
    {
        if (alarm == null || viewCamera == null || shape == null)
        {
            Debug.LogWarning("NoticeMarker: Alarm, View Camera ve Shape Inspector'dan atanmalı. Askerlerin üstündeki üçgen çıkmaz.", this);
            enabled = false;
            return;
        }
        if (riserSource == null || riser == null) Debug.LogWarning("NoticeMarker: Riser Source ya da Riser boş, fark edilirken ses çalmaz.", this);
        useGUILayout = false;
    }

    private void Update()
    {
        if (riserSource == null || riser == null) return;
        if (Time.timeScale == 0f) // menu, map or radio: it goes on afterwards
        {
            if (riserSource.isPlaying) riserSource.Pause();
            return;
        }

        // The soldier who will be sure first leads the sound.
        float secondsLeft = Mathf.Infinity;
        if (alarm.isRunning && !alarm.isAlert)
        {
            foreach (EnemyGuard guard in alarm.guards)
            {
                if (guard != null && !guard.IsDown && guard.seesBond && guard.notice > 0f) secondsLeft = Mathf.Min(secondsLeft, guard.NoticeSecondsLeft);
            }
            foreach (SearchlightSeeker searchlight in alarm.searchlights)
            {
                if (searchlight != null && searchlight.seesBond && searchlight.notice > 0f) secondsLeft = Mathf.Min(secondsLeft, searchlight.NoticeSecondsLeft);
            }
        }

        float loudness = riserVolume * (alarm.sounds != null ? alarm.sounds.masterVolume : 1f);
        if (secondsLeft == Mathf.Infinity)
        {
            riserSource.volume = Mathf.MoveTowards(riserSource.volume, 0f, loudness * Time.deltaTime / Mathf.Max(0.01f, riserFadeTime));
            if (riserSource.volume <= 0f && riserSource.isPlaying) riserSource.Stop();
            return;
        }

        // Starts so far before its loudest moment as the triangle still needs. Bond came nearer or crouched: small jumps are left out.
        float wanted = Mathf.Clamp(riserPeak - secondsLeft, 0f, riser.length - 0.05f);
        if (!riserSource.isPlaying)
        {
            riserSource.clip = riser;
            riserSource.loop = false;
            riserSource.volume = 0f;
            riserSource.Play();
            riserSource.time = wanted;
        }
        else if (Mathf.Abs(riserSource.time - wanted) > 0.5f) riserSource.time = wanted;
        riserSource.volume = Mathf.MoveTowards(riserSource.volume, loudness, loudness * Time.deltaTime / 0.15f);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !alarm.isRunning || alarm.isAlert || Time.timeScale == 0f) return;

        float scale = Screen.height / 1080f;
        foreach (EnemyGuard guard in alarm.guards)
        {
            if (guard != null && !guard.IsDown && guard.notice > 0f) DrawAt(guard.transform.position + Vector3.up * height, guard.notice, scale);
        }
        foreach (SearchlightSeeker searchlight in alarm.searchlights)
        {
            if (searchlight != null && searchlight.notice > 0f) DrawAt(searchlight.head.position + Vector3.up * 1.2f, searchlight.notice, scale);
        }
        GUI.color = Color.white;
    }

    private void DrawAt(Vector3 place, float notice, float scale)
    {
        Vector3 screen = viewCamera.WorldToScreenPoint(place);
        if (screen.z > 0f) Draw(new Vector2(screen.x, Screen.height - screen.y), Mathf.Clamp01(notice), scale);
    }

    // The tip points at the soldier. Red covers the lower part of the same picture.
    private void Draw(Vector2 tip, float fill, float scale)
    {
        float side = size * scale;
        float edge = outline * scale;
        Rect rect = new Rect(tip.x - side * 0.5f, tip.y - side, side, side);

        GUI.color = outlineColor;
        GUI.DrawTexture(new Rect(rect.x - edge * 1.6f, rect.y - edge, side + edge * 3.2f, side + edge * 3.2f), shape);
        GUI.color = startColor;
        GUI.DrawTexture(rect, shape);
        GUI.color = fillColor;
        GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.yMax - side * fill, side, side * fill), shape, new Rect(0f, 0f, 1f, fill));
    }
}
