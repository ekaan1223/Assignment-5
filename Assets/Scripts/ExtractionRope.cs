using UnityEngine;

/// <summary>
/// A rope that comes down from above, takes one hostage and pulls him up. PlayerPickUp calls Extract; several of these let
/// several hostages go up at the same time. The hostage counts as rescued from the moment of the call.
/// Every reference is assigned in the Inspector.
/// </summary>
public class ExtractionRope : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Görünen ip. Pivotu alt ucunda, ip yukarı doğru uzuyor.")]
    public Transform rope;

    [Header("Movement")]
    [Tooltip("İp bu kadar yukarıdan iner, rehine bu kadar yukarı çekilir (metre). Üstte tavan varsa rehine tavana varınca kaybolur.")]
    public float liftHeight = 25f;
    [Tooltip("İpin inme süresi (saniye).")]
    public float downTime = 1.6f;
    [Tooltip("Rehinenin ipi tuttuğu süre (saniye).")]
    public float holdTime = 0.6f;
    [Tooltip("Yukarı çekilme süresi (saniye).")]
    public float upTime = 4f;
    [Tooltip("İpin ucunun rehinedeki yeri, ortasından ölçülür (metre): X sağa, Y yukarı, Z öne. Göğsünün önü, başının yanından geçer. Eşyada ip üstünün ortasına gelir.")]
    public Vector3 gripPoint = new Vector3(0.14f, 0.33f, 0.14f);

    [Header("State (oyun sırasında izlemek için)")]
    [Tooltip("Çekilen rehine. Boşsa ip boşta.")]
    public Hostage hostage;
    public float timer;

    private Vector3 start;
    private float freeHeight;

    public bool IsBusy
    {
        get { return hostage != null; }
    }

    private void Start()
    {
        if (rope != null)
        {
            rope.gameObject.SetActive(false);
            return;
        }
        Debug.LogWarning("ExtractionRope: Rope Inspector'dan atanmalı. Rehine ipsiz yukarı çıkar.", this);
    }

    public void Extract(Hostage who)
    {
        hostage = who;
        hostage.Rescue();
        timer = 0f;
        start = hostage.transform.position;
        RaycastHit ceiling;
        freeHeight = liftHeight;
        if (Physics.Raycast(start, Vector3.up, out ceiling, liftHeight, ~0, QueryTriggerInteraction.Ignore)) freeHeight = ceiling.distance;
        if (rope != null) rope.gameObject.SetActive(true);
        Move();
    }

    /// <summary>The mission starts again: the rope is gone. The hostage is put back by himself (ResetHostage).</summary>
    public void Stop()
    {
        hostage = null;
        if (rope != null) rope.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (hostage == null) return;
        timer += Time.deltaTime;
        Move();
    }

    private void Move()
    {
        float down = Mathf.Clamp01(timer / Mathf.Max(0.01f, downTime));
        float up = Mathf.Clamp01((timer - downTime - holdTime) / Mathf.Max(0.01f, upTime));
        float above = (1f - down) * (1f - down) * liftHeight; // slower near the hostage
        float lift = up * up * liftHeight;                    // slowly off the ground, then faster

        if (rope != null) rope.position = start + (hostage.isThing ? Vector3.up * hostage.middleHeight : hostage.transform.rotation * gripPoint) + Vector3.up * (above + lift);
        hostage.transform.position = start + Vector3.up * lift;
        if (lift > freeHeight) hostage.Vanish();
        if (up < 1f) return;
        hostage.Vanish();
        Stop();
    }
}
