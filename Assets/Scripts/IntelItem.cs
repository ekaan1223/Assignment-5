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

    public string burnWord = "FWOOSH!";

    [Header("State (oyun sırasında izlemek için)")]
    public IntelState state = IntelState.Waiting;
    [Tooltip("Kamyona yüklendi (PrisonTruck). Bond onu kamyondan da alabilir.")]
    public bool isOnTruck;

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
        if (visual != null) visual.SetActive(false);
        if (comicWords != null) comicWords.Show(burnWord, transform.position + Vector3.up * 0.5f);
        return true;
    }

    /// <summary>It lies on the truck, and Bond can still take it. PrisonTruck calls it again while it drives.</summary>
    public void PutOnTruck(Transform slot)
    {
        transform.SetPositionAndRotation(slot.position, slot.rotation);
        isOnTruck = true;
    }

    /// <summary>The truck is gone, and the document with it.</summary>
    public void TakeAway()
    {
        state = IntelState.TakenAway;
        isOnTruck = false;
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
        transform.SetPositionAndRotation(homePosition, homeRotation);
        isOnTruck = false;
        state = IntelState.Waiting;
        if (visual != null) visual.SetActive(true);
    }
}
