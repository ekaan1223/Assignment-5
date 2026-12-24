using UnityEngine;

public enum IntelState
{
    Waiting,
    Collected,
    Burnt,
    TakenAway
}

/// <summary>A document. Bond takes it with E (PlayerPickUp); the AlarmSystem burns it during the countdown.</summary>
public class IntelItem : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Görünen obje. Toplanınca ya da yanınca kapanır.")]
    public GameObject visual;
    [Tooltip("Belgenin kendi Collider'ı. Kanca bunun ortasına nişan alır.")]
    public Collider body;
    [Tooltip("Boşsa yanarken yazı çıkmaz.")]
    public ComicWords comicWords;
    [Tooltip("Belgeyi casus görüşü olmadan da belli eden hafif ışık. Bir asker onu taşırken söner.")]
    public Light glow;

    public string burnWord = "FWOOSH!";

    [Header("State (oyun sırasında izlemek için)")]
    public IntelState state = IntelState.Waiting;
    [Tooltip("Kamyona yüklendi (PrisonTruck). Bond onu kamyondan da alabilir.")]
    public bool isOnTruck;
    [Tooltip("Bir asker onu kamyona taşıyor. Bond bu sırada alamaz.")]
    public bool isWithGuard;

    private bool wasPulled;
    private Vector3 startPosition;
    private Vector3 homePosition;
    private Quaternion homeRotation;

    private void Awake()
    {
        homePosition = transform.position;
        homeRotation = transform.rotation;
    }

    private void Start()
    {
        if (visual == null) Debug.LogWarning("IntelItem: Visual Inspector'dan atanmalı, yoksa belge toplanınca kaybolmaz.", this);
        if (glow == null) Debug.LogWarning("IntelItem: Glow Inspector'dan atanmalı, yoksa belge uzaktan belli olmaz.", this);
    }

    public void Collect()
    {
        state = IntelState.Collected;
        isOnTruck = false;
        if (visual != null) visual.SetActive(false);
    }

    /// <summary>Returns false when Bond already has it.</summary>
    public bool Burn()
    {
        if (state != IntelState.Waiting) return false;
        state = IntelState.Burnt;
        isWithGuard = false;
        if (visual != null) visual.SetActive(false);
        if (comicWords != null) comicWords.Show(burnWord, transform.position + Vector3.up * 0.5f);
        return true;
    }

    /// <summary>A soldier takes it. TruckCarrier moves it from now on.</summary>
    public void GiveToGuard()
    {
        isWithGuard = true;
        if (glow != null) glow.enabled = false;
        if (body != null) body.enabled = false;
    }

    /// <summary>He put it down here.</summary>
    public void LeaveGuard(Vector3 place, Quaternion rotation)
    {
        isWithGuard = false;
        if (glow != null) glow.enabled = true;
        if (body != null) body.enabled = true;
        transform.SetPositionAndRotation(place, rotation);
    }

    /// <summary>It lies behind the truck, and Bond can still take it (PrisonTruck).</summary>
    public void PutOnTruck(Transform slot)
    {
        LeaveGuard(slot.position, slot.rotation);
        isOnTruck = true;
    }

    /// <summary>The truck is gone, and the document with it.</summary>
    public void TakeAway()
    {
        state = IntelState.TakenAway;
        isOnTruck = false;
        isWithGuard = false;
        if (visual != null) visual.SetActive(false);
    }

    /// <summary>The middle of what he sees.</summary>
    public Vector3 Middle
    {
        get { return body != null ? body.bounds.center : transform.position; }
    }

    /// <summary>The hook takes it from its place (IntelHook).</summary>
    public void StartPull()
    {
        if (!wasPulled) startPosition = transform.position;
        wasPulled = true;
    }

    /// <summary>Back to its place, when the hook did not bring it to Bond.</summary>
    public void PutBack()
    {
        if (wasPulled) transform.position = startPosition;
        wasPulled = false;
    }

    public void ResetItem()
    {
        PutBack();
        LeaveGuard(homePosition, homeRotation);
        isOnTruck = false;
        state = IntelState.Waiting;
        if (visual != null) visual.SetActive(true);
    }
}
