using UnityEngine;

/// <summary>What a soldier's body does. The number is the value of the "Pose" parameter in AC_Enemy_01a.</summary>
public enum GuardPose
{
    Idle = 0,
    Walk = 1,
    Run = 2,
    Aim = 3,
    TakedownVictim = 4,
    Sleep = 5,
    Die = 6,
    Carry = 7,
    CarryWalk = 8
}

/// <summary>
/// Plays the soldier's clips. It only reads his EnemyGuard; the Nav Mesh Agent does all the moving.
/// Without an Animator (a model without bones) nothing plays, and the model is only laid on the ground when he is down.
/// Every reference is assigned in the Inspector; POW > Setup Enemy Model fills them for a new model.
/// </summary>
public class GuardAnimation : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public EnemyGuard guard;
    [Tooltip("Görünen asker modeli.")]
    public Transform model;
    [Tooltip("Modeldeki Animator, Controller'ı AC_Enemy_01a. Model kemiksizse boş kalır: klip oynamaz, asker yere düz yatar.")]
    public Animator animator;
    [Tooltip("Elindeki tüfek. Kamyona bir şey taşırken görünmez. Boşsa tüfek hep elinde kalır.")]
    public GameObject rifle;

    [Header("Animator parameters")]
    public string poseParameter = "Pose";
    public string speedParameter = "MoveSpeed";
    [Tooltip("Yürüme klibinin kendi hızı (metre/saniye). Ayaklar kayıyorsa değiştir.")]
    public float walkClipSpeed = 1.4f;
    [Tooltip("Koşma klibinin kendi hızı (metre/saniye).")]
    public float runClipSpeed = 4f;
    [Tooltip("Taşıyarak yürüme klibinin kendi hızı (metre/saniye).")]
    public float carryClipSpeed = 0.9f;
    [Tooltip("Bundan yavaşsa duruyor sayılır (metre/saniye).")]
    public float moveThreshold = 0.15f;
    [Tooltip("Bundan hızlıysa koşuyor sayılır (metre/saniye).")]
    public float runThreshold = 2.6f;

    [Header("Lying")]
    [Tooltip("Açık: vurulunca Die pozunun klibi oynar. Kapalı: ölen asker de uyuma klibiyle yatar.")]
    public bool hasDieClip;
    [Tooltip("Uyuma klibi yatak yüksekliğinde. Model bu kadar kayar (metre) ki asker yerde yatsın.")]
    public float sleepHeight = -0.82f;
    [Tooltip("Takedown'dan sonra: victim klibinin bittiği yer (metre). Uyuma klibi buraya kayar.")]
    public Vector3 lyingOffset = new Vector3(0.13f, 0f, -1.07f);
    [Tooltip("Takedown'dan sonra: victim klibinin bittiği yön (derece).")]
    public float lyingTurn = -18f;
    [Tooltip("Victim klibinden uyuma klibine geçiş süresi (saniye). Animator'daki geçişle aynı olmalı.")]
    public float lyingBlendTime = 0.25f;

    [Header("Model without bones")]
    [Tooltip("Kemiksiz model yerde yatarken yerden yüksekliği (metre).")]
    public float flatHeight = 0.2f;

    [Header("State (oyun sırasında izlemek için)")]
    public GuardPose pose;

    private Vector3 homePosition;
    private Quaternion homeRotation;
    private bool wasTakedown;
    private float blend;
    private Vector3 lyingPosition;
    private Quaternion lyingRotation;

    private void Start()
    {
        if (guard == null || guard.agent == null || guard.alarm == null || model == null)
        {
            Debug.LogWarning("GuardAnimation: Guard ve Model Inspector'dan atanmalı (Guard'da da Agent ve Alarm). Animasyon oynamaz.", this);
            enabled = false;
            return;
        }
        homePosition = model.localPosition;
        homeRotation = model.localRotation;
        lyingRotation = Quaternion.identity;
        if (animator != null && animator.runtimeAnimatorController == null)
        {
            Debug.LogWarning("GuardAnimation: Animator'ın Controller alanı boş. Animasyon oynamaz.", this);
            animator = null;
        }
    }

    private void Update()
    {
        float speed = guard.agent.enabled ? guard.agent.velocity.magnitude : 0f;
        pose = ChoosePose(speed);
        if (animator == null)
        {
            LayFlat();
            return;
        }

        float clipSpeed = pose == GuardPose.Walk ? walkClipSpeed : pose == GuardPose.Run ? runClipSpeed : pose == GuardPose.CarryWalk ? carryClipSpeed : 0f;
        animator.SetInteger(poseParameter, (int)pose);
        animator.SetFloat(speedParameter, clipSpeed > 0f ? Mathf.Clamp(speed / clipSpeed, 0.5f, 2f) : 1f);
        MoveToLyingPlace();
        bool isCarrying = pose == GuardPose.Carry || pose == GuardPose.CarryWalk;
        if (rifle != null && rifle.activeSelf == isCarrying) rifle.SetActive(!isCarrying);
    }

    private GuardPose ChoosePose(float speed)
    {
        if (guard.IsTakedownFall) return GuardPose.TakedownVictim;
        if (guard.state == GuardState.Takedown) return GuardPose.Idle;
        if (guard.state == GuardState.Dead && hasDieClip) return GuardPose.Die;
        if (guard.IsLying) return GuardPose.Sleep;
        if (guard.carrier != null && guard.carrier.isCarrying) return speed > moveThreshold ? GuardPose.CarryWalk : GuardPose.Carry;
        if (speed > runThreshold) return GuardPose.Run;
        if (speed > moveThreshold) return GuardPose.Walk;
        return guard.IsAiming ? GuardPose.Aim : GuardPose.Idle;
    }

    // The sleeping clip is too high, and the victim clip ends away from where it began. The model moves while the clips blend.
    private void MoveToLyingPlace()
    {
        if (pose == GuardPose.TakedownVictim) wasTakedown = true;
        else if (pose != GuardPose.Sleep) wasTakedown = false;

        bool isAsleep = pose == GuardPose.Sleep;
        if (isAsleep)
        {
            lyingPosition = Vector3.up * sleepHeight + (wasTakedown ? lyingOffset : Vector3.zero);
            lyingRotation = Quaternion.Euler(0f, wasTakedown ? lyingTurn : 0f, 0f);
        }
        blend = Mathf.MoveTowards(blend, isAsleep ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, lyingBlendTime));
        model.localPosition = homePosition + lyingPosition * blend;
        model.localRotation = Quaternion.Slerp(Quaternion.identity, lyingRotation, blend) * homeRotation;
    }

    private void LayFlat()
    {
        bool isFlat = guard.IsLying || guard.IsTakedownFall;
        model.localPosition = isFlat ? homePosition + Vector3.up * flatHeight : homePosition;
        model.localRotation = isFlat ? Quaternion.Euler(-90f, 0f, 0f) * homeRotation : homeRotation;
    }
}
