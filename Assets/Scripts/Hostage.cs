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
/// The typewriter is carried and pulled up in the same way (Is Thing): nobody kills it and no soldier takes it.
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

    [Header("Thing (daktilo)")]
    [Tooltip("Açık: insan değil, taşınan bir eşya. Rehine sayılmaz, istihbarat sayılır ve Bond onu çıkarmadan görevden ayrılamaz.")]
    public bool isThing;
    [Tooltip("Ekran yazılarındaki adı. Sadece Is Thing açıkken.")]
    public string thingName = "typewriter";
    [Tooltip("Eşyayı casus görüşü olmadan da belli eden hafif ışık. Taşınırken söner. İnsanda boş kalır.")]
    public Light glow;

    [Header("Carrying")]
    [Tooltip("Taşınırken yeri, taşıyanın ayaklarından ölçülür (metre): X sağa, Y yukarı, Z öne. POW > Setup Carry kollarının üstüne koyar.")]
    public Vector3 carryOffset = new Vector3(0f, 1.1f, 0.35f);
    [Tooltip("Modeldeki Animator, Controller'ı AC_OldMan_01a. Eşyada boş kalır.")]
    public Animator animator;
    [Tooltip("Animator'daki sayı: 0 = ayakta, 1 = kucakta.")]
    public string poseParameter = "Pose";

    [Header("State (oyun sırasında izlemek için)")]
    public HostageState state = HostageState.Captive;
    [Tooltip("Kamyona yüklendi (PrisonTruck). Bond onu kamyondan da alabilir.")]
    public bool isOnTruck;
    [Tooltip("Bir asker onu kamyona taşıyor. Bond bu sırada alamaz.")]
    public bool isWithGuard;

    private Vector3 homePosition;
    private Quaternion homeRotation;
    private bool isLifted;

    private void Awake()
    {
        homePosition = transform.position;
        homeRotation = transform.rotation;
        if (body == null || visual == null) Debug.LogWarning("Hostage: Body ve Visual Inspector'dan atanmalı.", this);
        if (animator == null && !isThing) Debug.LogWarning("Hostage: Animator boş, " + name + " taşınırken klip oynamaz.", this);
        if (glow == null && isThing) Debug.LogWarning("Hostage: Glow boş, " + name + " uzaktan belli olmaz.", this);
    }

    private void Update()
    {
        if (glow != null) glow.enabled = state == HostageState.Captive && !isWithGuard;
        if (animator != null && animator.isActiveAndEnabled) animator.SetInteger(poseParameter, state == HostageState.Carried || (isWithGuard && isLifted) ? 1 : 0);
    }

    /// <summary>In the arms of Bond or of a soldier. They call it every frame after their own animation.</summary>
    public void FollowCarrier(Transform carrier, Vector3 lift)
    {
        isLifted = true;
        transform.SetPositionAndRotation(carrier.position + carrier.rotation * (carryOffset + lift), carrier.rotation);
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
        isLifted = false;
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
        if (state != HostageState.Captive || isThing) return false;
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
        isLifted = false;
        transform.SetPositionAndRotation(homePosition, homeRotation);
        if (body != null) body.enabled = true;
        if (visual != null) visual.SetActive(true);
    }
}
