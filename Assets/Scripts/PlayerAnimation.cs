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
    AirHold = 16,
    Parachute = 17,
    Kneel = 18,
    Dive = 19,
    AimStand = 20,
    AimWalk = 21,
    AimRun = 22,
    Takedown = 23,
    CrouchDown = 24,
    StandUp = 25,
    Blast = 26,
    Carry = 27,
    CarryWalk = 28,
    Die = 29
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
    [Tooltip("Main Camera'daki Third Person Camera. Sağ tık (zoom) nişan pozlarını açar. Boşsa nişan pozları oynamaz.")]
    public ThirdPersonCamera cameraRig;
    [Tooltip("Sahnedeki SkydiveIntro objesi. Boşsa düşüş ve paraşüt pozları oynamaz.")]
    public SkydiveIntro skydive;
    [Tooltip("Player'daki Bond Weapons. Ateş edince nişan pozu oynar. Boşsa sadece sağ tıkta oynar.")]
    public BondWeapons weapons;
    [Tooltip("Player'daki Bond Takedown. Boşsa takedown klibi oynamaz.")]
    public BondTakedown takedown;
    [Tooltip("Player'daki Player Health. Ölünce ölme klibi oynar, Bond yerde kalır. Boşsa ölünce ayakta durur.")]
    public PlayerHealth health;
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
    [Tooltip("Vault klibinin neresinde olduğu (0-1). Klip böylece gövdenin yoluyla hep aynı anda gider.")]
    public string vaultParameter = "VaultTime";
    [Tooltip("Eğilme ve ayağa kalkma kliplerinin neresinde olduğu (0-1).")]
    public string crouchParameter = "CrouchTime";
    [Tooltip("Silahlı pozların Pose sayısı bu kadar büyüktür. Animator Controller ile aynı olmalı.")]
    public int gunPoseNumber = 100;

    [Header("When does it change")]
    [Tooltip("Bundan yavaşsa duruyor sayılır (metre/saniye).")]
    public float moveThreshold = 0.2f;
    [Tooltip("Havada yukarı doğru bundan hızlıysa zıplıyor sayılır (metre/saniye).")]
    public float jumpUpSpeed = 1f;
    [Tooltip("Ayak yerden bu kadar süre kesilince düşme pozu başlar (saniye). Merdivende titremesin diye.")]
    public float fallDelay = 0.15f;
    [Tooltip("Dururken eğilme klibinin süresi (saniye). Klip bu süreye sığar.")]
    public float crouchDownTime = 0.35f;
    [Tooltip("Dururken eğilmeden ayağa kalkma klibinin süresi (saniye).")]
    public float standUpTime = 0.35f;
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
    private float crouchAmount; // 0 = standing, 1 = down
    private Vector3 modelPosition;
    private Vector3 modelScale;
    private Quaternion modelRotation;
    private Vector3 offset;
    private float turn;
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
        if (cameraRig == null) Debug.LogWarning("PlayerAnimation: Camera Rig boş, sağ tıkta nişan pozları oynamaz.", this);
        if (skydive == null) Debug.LogWarning("PlayerAnimation: Skydive boş, düşüş ve paraşüt pozları oynamaz.", this);

        foreach (PlayerPose change in new[] { PlayerPose.CrouchDown, PlayerPose.StandUp })
        {
            if (FindRow(change, false) == null || FindRow(change, true) == null) Debug.LogWarning("PlayerAnimation: Poses ya da Gun Poses listesinde " + change + " satırı yok, eğilip kalkma klibi oynamaz.", this);
        }
        if (weapons == null || takedown == null) Debug.LogWarning("PlayerAnimation: Weapons ya da Takedown boş, ateş ve takedown animasyonu eksik kalır.", this);
        if (health == null) Debug.LogWarning("PlayerAnimation: Health boş, Bond ölünce ölme klibi oynamaz.", this);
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
        if (pose == PlayerPose.Vault) animator.SetFloat(vaultParameter, interaction.vaultClipTime);
        if (pose == PlayerPose.CrouchDown) animator.SetFloat(crouchParameter, crouchAmount);
        if (pose == PlayerPose.StandUp) animator.SetFloat(crouchParameter, 1f - crouchAmount);

        // The old code makes the whole player shorter to crouch. The model keeps its full height: the clip is shown as it is.
        float blend = 1f - Mathf.Exp(-modelBlendSpeed * Time.deltaTime);
        float unsquash = standHeight / Mathf.Max(0.01f, transform.localScale.y);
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

        // Goes on while he walks too, so a clip never starts from the wrong height.
        bool isDown = player.isCrouching || interaction.state == InteractionState.Hidden;
        crouchAmount = Mathf.MoveTowards(crouchAmount, isDown ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, isDown ? crouchDownTime : standUpTime));

        if (skydive != null && skydive.enabled)
        {
            switch (skydive.state)
            {
                case SkydiveState.PlaneOpening: return PlayerPose.Stand;
                case SkydiveState.Sliding: return skydive.blastLeft > 0f ? PlayerPose.Blast : PlayerPose.Slide;
                case SkydiveState.Falling: return skydive.blastLeft > 0f ? PlayerPose.Blast : skydive.isDiving ? PlayerPose.Dive : PlayerPose.FreeFall;
                case SkydiveState.Pulling: return PlayerPose.AirHold;
                case SkydiveState.Holding: return PlayerPose.AirHold;
                case SkydiveState.RockComing: return PlayerPose.FreeFall;
                case SkydiveState.Towed: return skydive.HasCrashed ? PlayerPose.Die : PlayerPose.AirHold;
                case SkydiveState.OpeningParachute: return PlayerPose.FreeFall;
                case SkydiveState.Parachute: return PlayerPose.Parachute;
                case SkydiveState.Restarting: return skydive.HasCrashed ? PlayerPose.Die : PlayerPose.FreeFall;
                case SkydiveState.LandingBriefing: return PlayerPose.Kneel;
            }
        }

        if (health != null && health.isDead) return PlayerPose.Die; // played once, he stays on the ground until he is healed

        if (takedown != null && takedown.isActive)
        {
            crouchAmount = 1f; // he kneels when it ends, so he gets up with the Stand Up clip
            return PlayerPose.Takedown;
        }

        switch (interaction.state)
        {
            case InteractionState.Dashing: return ReadDash();
            case InteractionState.Hidden: return IsAiming() ? PlayerPose.Kneel : PlayerPose.Hide;
            case InteractionState.Grappling: return PlayerPose.GrapplePull;
            case InteractionState.Hanging: return PlayerPose.Hang;
            case InteractionState.Climbing: return PlayerPose.Climb;
            case InteractionState.OnBranch: return interaction.hangsOnTree && !interaction.standsUnderHook ? PlayerPose.Hang : IsAiming() ? PlayerPose.AimStand : PlayerPose.Stand;
        }

        if (!player.canMove)
        {
            airTime = 0f;
            return PlayerPose.Stand;
        }
        return ReadWalking();
    }

    // To a box to hide behind: he runs. If he vaults: run to it, over it, then hide.
    private PlayerPose ReadDash()
    {
        switch (interaction.vaultStep)
        {
            case VaultStep.Run:
                moveSpeed = interaction.hideMoveSpeed;
                return PlayerPose.Run;
            case VaultStep.Over: return PlayerPose.Vault;
            case VaultStep.Turn: return PlayerPose.Hide;
        }
        if (interaction.hideMoveSpeed <= 0f) return PlayerPose.Dash; // over something without a vault
        moveSpeed = interaction.hideMoveSpeed;
        return PlayerPose.Run;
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
        if (player.isCarrying) return moving ? PlayerPose.CarryWalk : PlayerPose.Carry;
        bool aiming = IsAiming();
        if (player.isCrouching)
        {
            if (moving) return PlayerPose.CrouchWalk;
            if (aiming) return PlayerPose.Kneel; // the gun is up only in the pistol clip
            return crouchAmount < 1f && FindRow(PlayerPose.CrouchDown, interaction.hasGrappleGun) != null ? PlayerPose.CrouchDown : PlayerPose.Crouch;
        }
        if (!moving)
        {
            if (aiming) return PlayerPose.AimStand;
            return crouchAmount > 0f && FindRow(PlayerPose.StandUp, interaction.hasGrappleGun) != null ? PlayerPose.StandUp : PlayerPose.Stand;
        }
        if (player.isSprinting) return aiming ? PlayerPose.AimRun : PlayerPose.Run;
        return aiming ? PlayerPose.AimWalk : PlayerPose.Walk;
    }

    // Right mouse button, and only when he has something to aim with.
    private bool IsAiming()
    {
        if (!interaction.hasGrappleGun) return false;
        return (cameraRig != null && cameraRig.isZooming) || (weapons != null && weapons.isShooting);
    }
}
