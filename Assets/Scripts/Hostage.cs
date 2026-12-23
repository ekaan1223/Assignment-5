using UnityEngine;

public enum HostageState
{
    Captive,
    Carried,
    Rescued,
    Dead,
    WaitingForRope,
    TakenAway
}

/// <summary>
/// A prisoner. Bond picks him up with E and carries him to a drop point (PlayerPickUp). There he is safe and waits until Bond
/// calls the rope (ExtractionRope), which pulls him up: from then on he is rescued. Soldiers can carry him to the truck
/// (TruckCarrier). The AlarmSystem kills him during the countdown, but not while Bond carries him.
/// </summary>
public class Hostage : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Taşınırken kapanan collider.")]
    public Collider body;
    [Tooltip("Görünen obje. Ölünce ya da kurtarılınca kapanır.")]
    public GameObject visual;
    [Tooltip("Boşsa ölürken yazı çıkmaz.")]
    public ComicWords comicWords;

    [Tooltip("Rehinenin ortasının yerden yüksekliği (metre).")]
    public float middleHeight = 0.825f;
    public string killWord = "BANG!";

    [Header("State (oyun sırasında izlemek için)")]
    public HostageState state = HostageState.Captive;
    [Tooltip("Kamyona yüklendi (PrisonTruck). Bond onu kamyondan da alabilir.")]
    public bool isOnTruck;
    [Tooltip("Bir asker onu kamyona taşıyor. Bond bu sırada alamaz.")]
    public bool isWithGuard;

    private Vector3 homePosition;
    private Quaternion homeRotation;

    private void Awake()
    {
        homePosition = transform.position;
        homeRotation = transform.rotation;
        if (body == null || visual == null) Debug.LogWarning("Hostage: Body ve Visual Inspector'dan atanmalı.", this);
    }

    public void PickUp()
    {
        state = HostageState.Carried;
        isOnTruck = false;
        if (body != null) body.enabled = false;
    }

    public void PutDown(Vector3 ground, float yaw)
    {
        state = HostageState.Captive;
        isWithGuard = false;
        transform.SetPositionAndRotation(ground + Vector3.up * middleHeight, Quaternion.Euler(0f, yaw, 0f));
        if (body != null) body.enabled = true;
    }

    /// <summary>At a drop point: nobody kills him any more, and Bond can call the rope for him.</summary>
    public void WaitForRope(Vector3 ground, float yaw)
    {
        PutDown(ground, yaw);
        state = HostageState.WaitingForRope;
    }

    /// <summary>The rope comes. ExtractionRope moves him from now on.</summary>
    public void Rescue()
    {
        state = HostageState.Rescued;
        if (body != null) body.enabled = false;
    }

    /// <summary>He is up and away.</summary>
    public void Vanish()
    {
        if (visual != null) visual.SetActive(false);
    }

    /// <summary>A soldier lifts him. TruckCarrier moves him from now on, and PutDown ends it.</summary>
    public void GiveToGuard()
    {
        isWithGuard = true;
        if (body != null) body.enabled = false;
    }

    /// <summary>He stands behind the truck, still a captive: Bond can take him from there (PrisonTruck).</summary>
    public void PutOnTruck(Transform slot)
    {
        PutDown(slot.position, slot.eulerAngles.y);
        isOnTruck = true;
    }

    /// <summary>The truck is gone, and he with it.</summary>
    public void TakeAway()
    {
        state = HostageState.TakenAway;
        isOnTruck = false;
        isWithGuard = false;
        if (body != null) body.enabled = false;
        Vanish();
    }

    /// <summary>Returns false when Bond has him or he is already out.</summary>
    public bool Kill()
    {
        if (state != HostageState.Captive) return false;
        state = HostageState.Dead;
        isWithGuard = false;
        if (visual != null) visual.SetActive(false);
        if (comicWords != null) comicWords.Show(killWord, transform.position + Vector3.up);
        return true;
    }

    public void ResetHostage()
    {
        state = HostageState.Captive;
        isOnTruck = false;
        isWithGuard = false;
        transform.SetPositionAndRotation(homePosition, homeRotation);
        if (body != null) body.enabled = true;
        if (visual != null) visual.SetActive(true);
    }
}
