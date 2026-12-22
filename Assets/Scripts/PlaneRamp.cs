using UnityEngine;

/// <summary>
/// The cargo ramp at the back of the plane. Open() swings the ramp down and folds the rear door up under the ceiling.
/// SkydiveIntro calls it when the player presses E near the ramp. Every reference is assigned in the Inspector.
/// </summary>
public class PlaneRamp : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Aşağı inen rampa. Menteşesi kendi pivotunda.")]
    public Transform ramp;
    [Tooltip("Yukarı katlanan arka kapak. Menteşesi kendi pivotunda.")]
    public Transform door;
    [Tooltip("Rampa kapalıyken oyuncuyu durduran görünmez duvar. Rampa açılınca kapanır.")]
    public Collider blocker;

    [Header("Opening")]
    [Tooltip("Rampanın kaç derece indiği.")]
    public float rampAngle = 21f;
    [Tooltip("Arka kapağın kaç derece kalktığı.")]
    public float doorAngle = 25f;
    [Tooltip("Açılma süresi (saniye).")]
    public float openTime = 3f;

    [Header("State (oyun sırasında izlemek için)")]
    public bool isOpening;
    public bool isOpen;

    private float timer;

    private void Start()
    {
        if (ramp == null || door == null || blocker == null)
        {
            Debug.LogWarning("PlaneRamp: Ramp, Door ve Blocker Inspector'dan atanmalı. Kapak açılmaz.", this);
            enabled = false;
        }
    }

    public void Open()
    {
        if (!isOpen) isOpening = true;
    }

    private void Update()
    {
        if (!isOpening) return;

        timer += Time.deltaTime;
        float t = openTime > 0f ? Mathf.Clamp01(timer / openTime) : 1f;
        float eased = Mathf.SmoothStep(0f, 1f, t);
        ramp.localRotation = Quaternion.Euler(0f, 0f, -rampAngle * eased);
        door.localRotation = Quaternion.Euler(0f, 0f, -doorAngle * eased);
        if (t < 1f) return;

        isOpening = false;
        isOpen = true;
        blocker.enabled = false;
    }
}
