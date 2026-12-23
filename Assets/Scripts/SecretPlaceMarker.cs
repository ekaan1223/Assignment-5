using UnityEngine;

/// <summary>
/// The place the first hostage tells about. When he comes to it, the camera turns there by itself for a moment and a big "!"
/// stands over the place, through walls too. Meanwhile Bond cannot be hurt or noticed. Then the mouse is free again, and the
/// "!" stays a little longer. AlarmSystem calls Show. Every reference is assigned in the Inspector.
/// </summary>
public class SecretPlaceMarker : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public AlarmSystem alarm;
    [Tooltip("Main Camera'daki Third Person Camera.")]
    public ThirdPersonCamera cameraRig;
    [Tooltip("Gizli geçidin girişi. Ünlem bunun üstünde durur, kamera buraya döner.")]
    public Transform place;

    [Header("Camera")]
    [Tooltip("Dönme hızı (derece/saniye).")]
    public float turnSpeed = 200f;
    [Tooltip("Oraya döndükten sonra kilitli kaldığı süre (saniye).")]
    public float holdTime = 1.2f;
    [Tooltip("Kilit en geç bu kadar saniye sonra kalkar.")]
    public float longestLock = 3f;

    [Header("Look")]
    public string word = "!";
    public int fontSize = 170;
    public Color textColor = new Color(1f, 0.85f, 0.1f, 1f);
    public Color outlineColor = Color.black;
    public int outlineSize = 6;
    [Tooltip("Girişten bu kadar yukarıda durur (metre).")]
    public float height = 1.5f;
    [Tooltip("Ünlem ekranda en fazla bu kadar saniye kalır. Sonra yeri casus görüşünde görünür.")]
    public float showTime = 12f;
    [Tooltip("Bond girişe bu kadar yaklaşınca ünlem kaybolur (metre).")]
    public float arriveDistance = 4f;

    [Header("State (oyun sırasında izlemek için)")]
    public bool isShown;
    [Tooltip("Açık: kamera kilitli, Bond güvende.")]
    public bool isTurning;
    public float timer;

    private float holdLeft;
    private GUIStyle style;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (alarm != null && cameraRig != null && cameraRig.viewCamera != null && place != null) return;
        Debug.LogWarning("SecretPlaceMarker: Alarm, Camera Rig (onda da View Camera) ve Place Inspector'dan atanmalı. Gizli geçidin ünlemi çıkmaz.", this);
        enabled = false;
    }

    private void OnDisable()
    {
        Hide();
    }

    public void Show()
    {
        if (!enabled) return;
        isShown = true;
        isTurning = true;
        timer = 0f;
        holdLeft = holdTime;
        alarm.isBondSafe = true;
    }

    public void Hide()
    {
        if (isTurning) Unlock();
        isShown = false;
    }

    private void Unlock()
    {
        isTurning = false;
        alarm.isBondSafe = false;
        cameraRig.isLookLocked = false;
    }

    private void Update()
    {
        if (!isShown || Time.timeScale == 0f) return;
        if (!alarm.isRunning)
        {
            Hide();
            return;
        }

        timer += Time.unscaledDeltaTime;
        if (isTurning) TurnCamera();
        if (timer > showTime || Vector3.Distance(alarm.player.transform.position, place.position) < arriveDistance)
        {
            if (!isTurning) Hide();
        }
    }

    private void TurnCamera()
    {
        cameraRig.isLookLocked = true;
        Vector3 way = place.position + Vector3.up * height - (cameraRig.target.position + cameraRig.targetOffset);
        Vector3 angles = Quaternion.LookRotation(way).eulerAngles;
        float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x), cameraRig.minPitch, cameraRig.maxPitch);
        cameraRig.TurnTowards(angles.y, pitch, turnSpeed * Time.unscaledDeltaTime);

        Vector3 view = cameraRig.transform.eulerAngles;
        bool isThere = Mathf.Abs(Mathf.DeltaAngle(view.y, angles.y)) < 5f && Mathf.Abs(Mathf.DeltaAngle(view.x, pitch)) < 5f;
        if (isThere) holdLeft -= Time.unscaledDeltaTime;
        if (holdLeft <= 0f || timer > longestLock) Unlock();
    }

    private void OnGUI()
    {
        if (!isShown || Time.timeScale == 0f || Event.current.type != EventType.Repaint) return;
        Vector3 screen = cameraRig.viewCamera.WorldToScreenPoint(place.position + Vector3.up * height);
        if (screen.z < 0f) return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontStyle = FontStyle.Bold;
        }
        // Pops up like the comic words, then beats slowly.
        float scale = timer < 0.2f ? Mathf.Lerp(0.3f, 1.3f, timer / 0.2f) : 1f + 0.08f * Mathf.Sin(timer * 6f);
        style.fontSize = Mathf.Max(1, Mathf.RoundToInt(fontSize * scale * Screen.height / 1080f));

        Rect rect = new Rect(screen.x - 300f, Screen.height - screen.y - 300f, 600f, 600f);
        style.normal.textColor = outlineColor;
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                if (x != 0 || y != 0) GUI.Label(new Rect(rect.x + x * outlineSize, rect.y + y * outlineSize, rect.width, rect.height), word, style);
            }
        }
        style.normal.textColor = textColor;
        GUI.Label(rect, word, style);
    }
}
