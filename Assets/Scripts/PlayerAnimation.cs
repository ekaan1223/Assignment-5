using System.Collections.Generic;
using UnityEngine;

/// <summary>Everything the player's body can be doing. The number is the value of the "Pose" parameter in the Animator Controller.</summary>
public enum PlayerPose
{
    Stand = 0,
    Walk = 1,
    Run = 2,
    Jump = 3,
    Fall = 4,
    Crouch = 5,
    CrouchWalk = 6,
    Dash = 7,
    Hide = 8,
    Vault = 9,
    GrapplePull = 10,
    Hang = 11,
    Climb = 12,
    Slide = 13,
    FreeFall = 14,
    AirPull = 15,
    AirHold = 16,
    Parachute = 17,
    Kneel = 18
}

/// <summary>One line of the list: who moves the bones in this pose, the clip or the old code.</summary>
[System.Serializable]
public class PoseRow
{
    public PlayerPose pose;
    [Tooltip("Açık: Animator'daki klip oynar. Kapalı: Animator durur, eski kod pozu aynen kalır.")]
    public bool useClip;
    [Tooltip("Klip oynarken modelin kayması (metre). Eller kenara denk gelmiyorsa ya da ayaklar yere giriyorsa Y'yi değiştir.")]
    public Vector3 modelOffset;
    [Tooltip("Klip oynarken modelin sağa sola dönmesi (derece). Klip yan yürüyorsa gittiği yöne çevirir.")]
    public float modelTurn;
    [Tooltip("Klibin kendi yürüme hızı (metre/saniye). Klip, karakterin gerçek hızına göre hızlanır. 0 = klip hep normal hızda.")]
    public float clipSpeed;
    [Tooltip("Eğilme klibi yoksa aç: model, eski kod pozundaki gibi boydan kısalır. Kapalı: model tam boyda kalır, çünkü klip zaten eğilir.")]
    public bool keepSquash;
}

/// <summary>
/// Plays the character's animation clips. It only reads what the other scripts are doing and tells the Animator;
/// the Character Controller and the other scripts still do all the moving.
/// There are two lists: "Poses" before he has the grappling gun and "Gun Poses" while he holds it. Each line says if the
/// pose uses a clip or keeps the old code pose. Every reference is assigned in the Inspector.
/// </summary>
[DefaultExecutionOrder(-50)] // the model is in its place before the rope is drawn from the gun
public class PlayerAnimation : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Mr. Bond modelindeki Animator. Controller'ı dolu, Apply Root Motion kapalı olmalı.")]
    public Animator animator;
    [Tooltip("Player'ın altındaki Mr. Bond modeli.")]
    public Transform model;
    public PlayerController player;
    public PlayerInteraction interaction;
    [Tooltip("Sahnedeki SkydiveIntro objesi. Boşsa düşüş ve paraşüt pozları oynamaz.")]
    public SkydiveIntro skydive;
    [Tooltip("Player'daki Kneel Pose. Kneel satırında klip açıksa kapatılır; Kneel Pose'da Blend From Animation açıksa klibin üstünde çalışmaya devam eder.")]
    public KneelPose kneelPose;
    [Tooltip("Animator'ın oynattığı bütün kemikler. Klipsiz bir poza geçince eski hallerine dönerler.")]
    public List<Transform> bones = new List<Transform>();

    [Header("Poses (hangi durumda klip, hangisinde kod)")]
    [Tooltip("Silahı almadan önce (uçak, düşüşün başı). Klipler: POW > Bond Animations.")]
    public List<PoseRow> poses = new List<PoseRow>();
    [Tooltip("Grappling gun elindeyken. Klipler: POW > Bond Animations.")]
    public List<PoseRow> gunPoses = new List<PoseRow>();

    [Header("Animator parameters")]
    public string poseParameter = "Pose";
    public string speedParameter = "MoveSpeed";
    [Tooltip("Silahlı pozların Pose sayısı bu kadar büyüktür. Animator Controller ile aynı olmalı.")]
    public int gunPoseNumber = 100;

    [Header("When does it change")]
    [Tooltip("Bundan yavaşsa duruyor sayılır (metre/saniye).")]
    public float moveThreshold = 0.2f;
    [Tooltip("Havada yukarı doğru bundan hızlıysa zıplıyor sayılır (metre/saniye).")]
    public float jumpUpSpeed = 1f;
    [Tooltip("Ayak yerden bu kadar süre kesilince düşme pozu başlar (saniye). Merdivende titremesin diye.")]
    public float fallDelay = 0.15f;
    [Tooltip("Poz değişince modelin yeni yerine ve yönüne geçme hızı. Büyük = hızlı.")]
    public float modelBlendSpeed = 15f;

    [Header("State (oyun sırasında izlemek için)")]
    public PlayerPose pose = PlayerPose.Stand;
    [Tooltip("Açık: Gun Poses listesi geçerli.")]
    public bool isArmed;
    [Tooltip("Açık: şu an klip oynuyor. Kapalı: şu an kod pozu geçerli.")]
    public bool isClipPlaying;

    private PoseRow row;
    private float airTime;
    private float moveSpeed;
    private float standHeight;
    private Vector3 modelPosition;
    private Vector3 modelScale;
    private Quaternion modelRotation;
    private Vector3 offset;
    private float turn;
    private float squash;
    private Vector3[] bonePositions;
    private Quaternion[] boneRotations;

    // Only in the editor, when the component is added: one line for every pose, all of them with the old code pose.
    private void Reset()
    {
        poses.Clear();
        gunPoses.Clear();
        foreach (PlayerPose value in System.Enum.GetValues(typeof(PlayerPose)))
        {
            PoseRow newRow = new PoseRow();
            newRow.pose = value;
            poses.Add(newRow);
            PoseRow gunRow = new PoseRow();
            gunRow.pose = value;
            gunPoses.Add(gunRow);
        }
    }

    private void Start()
    {
        if (animator == null || model == null || player == null || player.controller == null || interaction == null || bones.Count == 0 || bones.Contains(null))
        {
            Debug.LogWarning("PlayerAnimation: Animator, Model, Player, Interaction ve Bones Inspector'dan atanmalı. Animasyon oynamaz.", this);
            enabled = false;
            return;
        }
        if (animator.runtimeAnimatorController == null)
        {
            Debug.LogWarning("PlayerAnimation: Animator'ın Controller alanı boş. Animasyon oynamaz.", this);
            enabled = false;
            return;
        }
        if (animator.applyRootMotion) Debug.LogWarning("PlayerAnimation: Animator'da Apply Root Motion açık. Kapat, yoksa klip karakteri kaydırır.", this);
        if (skydive == null) Debug.LogWarning("PlayerAnimation: Skydive boş, düşüş ve paraşüt pozları oynamaz.", this);
        if (kneelPose == null) Debug.LogWarning("PlayerAnimation: Kneel Pose boş.", this);

        if (gunPoses.Count == 0) Debug.LogWarning("PlayerAnimation: Gun Poses boş, silah eldeyken animasyon oynamaz.", this);

        standHeight = transform.localScale.y;
        modelPosition = model.localPosition;
        modelScale = model.localScale;
        modelRotation = model.localRotation;
        bonePositions = new Vector3[bones.Count];
        boneRotations = new Quaternion[bones.Count];
        for (int i = 0; i < bones.Count; i++)
        {
            bonePositions[i] = bones[i].localPosition;
            boneRotations[i] = bones[i].localRotation;
        }

        // Only one of them may move the bones while he kneels, unless Kneel Pose is made to go on top of the clip.
        // The briefing where he kneels comes after the fall, so he always has the gun there.
        PoseRow kneelRow = FindRow(PlayerPose.Kneel, true);
        if (kneelPose != null && kneelRow != null && kneelRow.useClip && !kneelPose.blendFromAnimation) kneelPose.enabled = false;

        animator.enabled = false;
        isArmed = interaction.hasGrappleGun;
        row = FindRow(pose, isArmed);
    }

    // After the Update of the other scripts, so it sees what they decided in this frame.
    private void LateUpdate()
    {
        if (Time.timeScale == 0f) return; // the pause menu turns the other scripts off

        PlayerPose newPose = ReadPose();
        if (row == null || newPose != pose || isArmed != interaction.hasGrappleGun)
        {
            pose = newPose;
            isArmed = interaction.hasGrappleGun;
            row = FindRow(pose, isArmed);
        }

        bool useClip = row != null && row.useClip;
        if (useClip != isClipPlaying)
        {
            isClipPlaying = useClip;
            animator.enabled = useClip;
            if (!useClip) RestoreModel();
        }
        if (!useClip) return;

        animator.SetInteger(poseParameter, (int)pose + (isArmed ? gunPoseNumber : 0));
        animator.SetFloat(speedParameter, row.clipSpeed > 0f ? moveSpeed / row.clipSpeed : 1f);

        // The old code makes the whole player shorter to crouch. A clip that crouches itself keeps the model at its full height.
        float blend = 1f - Mathf.Exp(-modelBlendSpeed * Time.deltaTime);
        squash = Mathf.Lerp(squash, row.keepSquash ? 1f : 0f, blend);
        float unsquash = Mathf.Lerp(standHeight / Mathf.Max(0.01f, transform.localScale.y), 1f, squash);
        model.localScale = new Vector3(modelScale.x, modelScale.y * unsquash, modelScale.z);
        offset = Vector3.Lerp(offset, row.modelOffset, blend);
        turn = Mathf.LerpAngle(turn, row.modelTurn, blend);
        model.localPosition = modelPosition + new Vector3(offset.x, offset.y * unsquash, offset.z);
        model.localRotation = modelRotation * Quaternion.Euler(0f, turn, 0f);
    }

    private PoseRow FindRow(PlayerPose wanted, bool armed)
    {
        foreach (PoseRow candidate in armed ? gunPoses : poses)
        {
            if (candidate.pose == wanted) return candidate;
        }
        return null;
    }

    // Back to how the model looks without any clip, so the old code poses start from the same place as before.
    private void RestoreModel()
    {
        offset = Vector3.zero;
        turn = 0f;
        squash = 0f;
        model.localPosition = modelPosition;
        model.localRotation = modelRotation;
        model.localScale = modelScale;
        for (int i = 0; i < bones.Count; i++)
        {
            bones[i].localPosition = bonePositions[i];
            bones[i].localRotation = boneRotations[i];
        }
    }

    // ---------- What is the player doing ----------

    private PlayerPose ReadPose()
    {
        moveSpeed = 0f;

        // KneelPose needs a moment to stand up again; until then the bones are still its own.
        if (kneelPose != null && kneelPose.enabled && !kneelPose.blendFromAnimation && (kneelPose.isKneeling || kneelPose.amount > 0f)) return PlayerPose.Kneel;

        if (skydive != null && skydive.enabled)
        {
            switch (skydive.state)
            {
                case SkydiveState.PlaneOpening: return PlayerPose.Stand;
                case SkydiveState.Sliding: return PlayerPose.Slide;
                case SkydiveState.Falling: return PlayerPose.FreeFall;
                case SkydiveState.Pulling: return PlayerPose.AirPull;
                case SkydiveState.Holding: return PlayerPose.AirHold;
                case SkydiveState.OpeningParachute: return PlayerPose.FreeFall;
                case SkydiveState.Parachute: return PlayerPose.Parachute;
                case SkydiveState.Restarting: return PlayerPose.FreeFall;
                case SkydiveState.LandingBriefing: return PlayerPose.Kneel;
            }
        }

        switch (interaction.state)
        {
            case InteractionState.Dashing: return interaction.vaulting ? PlayerPose.Vault : PlayerPose.Dash;
            case InteractionState.Hidden: return PlayerPose.Hide;
            case InteractionState.Grappling: return PlayerPose.GrapplePull;
            case InteractionState.Hanging: return PlayerPose.Hang;
            case InteractionState.Climbing: return PlayerPose.Climb;
            case InteractionState.OnBranch: return interaction.hangsOnTree && !interaction.standsUnderHook ? PlayerPose.Hang : PlayerPose.Stand;
        }

        if (!player.canMove)
        {
            airTime = 0f;
            return PlayerPose.Stand;
        }
        return ReadWalking();
    }

    private PlayerPose ReadWalking()
    {
        Vector3 velocity = player.controller.velocity;
        if (player.controller.isGrounded)
        {
            airTime = 0f;
        }
        else
        {
            airTime += Time.deltaTime;
            if (velocity.y > jumpUpSpeed) return PlayerPose.Jump;
            if (airTime > fallDelay) return PlayerPose.Fall;
        }

        moveSpeed = new Vector2(velocity.x, velocity.z).magnitude;
        bool moving = moveSpeed > moveThreshold;
        if (player.isCrouching) return moving ? PlayerPose.CrouchWalk : PlayerPose.Crouch;
        if (!moving) return PlayerPose.Stand;
        return player.isSprinting ? PlayerPose.Run : PlayerPose.Walk;
    }
}
