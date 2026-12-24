using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Third person character: WASD to move, Shift to sprint, Space to jump.</summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Player'daki Character Controller.")]
    public CharacterController controller;
    [Tooltip("InputSystem_Actions içindeki Player/Move.")]
    public InputActionReference moveAction;
    [Tooltip("InputSystem_Actions içindeki Player/Jump.")]
    public InputActionReference jumpAction;
    [Tooltip("InputSystem_Actions içindeki Player/Sprint.")]
    public InputActionReference sprintAction;
    [Tooltip("Çizgi roman yazıları. Boşsa yazı çıkmaz.")]
    public ComicWords comicWords;
    public Transform cameraTransform;

    [Header("Movement")]
    [Tooltip("Yürüme hızı (metre/saniye).")]
    public float moveSpeed = 3.5f;
    [Tooltip("Shift basılıyken koşma hızı (metre/saniye).")]
    public float sprintSpeed = 6f;
    [Tooltip("Rehine ya da daktilo taşırken yürüme hızı (metre/saniye). Animasyon da bu hıza göre oynar.")]
    public float carrySpeed = 3f;
    [Tooltip("Hızın yürüme ile koşma arasında ne kadar çabuk değiştiği. 0 = anında.")]
    public float acceleration = 20f;
    [Tooltip("Karakterin dönüş hızı (derece/saniye).")]
    public float turnSpeed = 720f;

    [Header("Crouch")]
    [Tooltip("Basılı tutunca eğilme tuşu.")]
    public Key crouchKey = Key.LeftCtrl;
    [Tooltip("Eğilince boyun ne kadarı kalıyor. 0.6 = %60.")]
    public float crouchScale = 0.6f;
    [Tooltip("Eğilmiş yürüme hızı (metre/saniye).")]
    public float crouchSpeed = 1.8f;
    [Tooltip("Eğilip kalkma hızı. Büyük = hızlı.")]
    public float crouchBlendSpeed = 12f;

    [Header("Slow motion (düşerken sağ tık)")]
    [Tooltip("Yerden en az bu kadar yüksekte düşerken sağ tık basılıysa oyun yavaşlar (metre).")]
    public float slowMotionMinHeight = 3f;
    [Tooltip("Yavaş çekimde oyunun hızı. 1 = normal, 0.3 = %30 hız.")]
    public float slowMotionScale = 0.3f;
    [Tooltip("Yavaşlama seslerini çalacak Audio Source. Boşsa ses çalmaz.")]
    public AudioSource slowMotionAudio;
    [Tooltip("Yavaşlama başlarken çalan ses. Boş bırakılabilir.")]
    public AudioClip slowMotionStartSound;
    [Tooltip("Yavaşlama biterken çalan ses. Boş bırakılabilir.")]
    public AudioClip slowMotionEndSound;

    [Header("Jump")]
    [Tooltip("Coyote time: kenardan düştükten sonra hâlâ zıplayabildiğin süre (saniye). 0 = kapalı.")]
    public float coyoteTime = 0.15f;
    [Tooltip("Zıplama yüksekliği (metre).")]
    public float jumpHeight = 1.2f;
    [Tooltip("Yer çekimi. Daha eksi = daha hızlı düşer.")]
    public float gravity = -20f;
    [Tooltip("Başka bir script (ör. saklanma yerinden zıplayarak çıkış) bir sonraki karede zıplatmak isterse true olur.")]
    public bool jumpQueued;

    [Header("Comic FX (boş bırakılabilir)")]
    [Tooltip("Koşarken açılan toz efekti. Sahneden bir Particle System sürükle; boşsa hiçbir şey olmaz.")]
    public ParticleSystem sprintDust;
    [Tooltip("Zıplarken çıkan yazı. Boş bırakırsan çıkmaz.")]
    public string jumpWord = "SKINT!";
    [Tooltip("Koşmaya başlarken çıkan yazı. Boş bırakırsan çıkmaz.")]
    public string sprintWord = "ZOOM!";

    [Header("State (oyun sırasında izlemek için)")]
    [Tooltip("Kapalıyken klavye karakteri hareket ettirmez. Saklanırken ve tutunurken PlayerInteraction kapatır.")]
    public bool canMove = true;
    public bool isSprinting;
    public bool isCrouching;
    [Tooltip("Açık: M'in kutusu açık, Bond zıplamaz (Space konuşmayı geçer). Codec Screen açar.")]
    public bool isListening;
    public bool isSlowMotion;
    [Tooltip("Uçaktan düşerken SkydiveIntro açar: sağ tık yerden yükseklik ölçmeden oyunu yavaşlatır.")]
    public bool isSkydiving;
    [Tooltip("Rehine taşıyor: hep eğilir, yavaş yürür, koşamaz. PlayerPickUp ayarlar.")]
    public bool isCarrying;
    public float currentSpeed;

    private float verticalSpeed;
    private Vector3 standScale;
    private float normalFixedDeltaTime;
    private float lastGroundedTime = -100f;
    private bool jumpedSinceGrounded;

    private void Awake()
    {
        if (controller == null || moveAction == null || jumpAction == null || sprintAction == null)
        {
            Debug.LogError("PlayerController: Controller, Move, Jump ve Sprint Inspector'dan atanmalı.", this);
            enabled = false;
            return;
        }

        standScale = transform.localScale;
        normalFixedDeltaTime = Time.fixedDeltaTime;
    }

    private void OnEnable()
    {
        moveAction.action.Enable();
        jumpAction.action.Enable();
        sprintAction.action.Enable();
    }

    private void OnDisable()
    {
        moveAction.action.Disable();
        jumpAction.action.Disable();
        sprintAction.action.Disable();
        SetSlowMotion(false);
    }

    /// <summary>WASD input, also read by PlayerInteraction while the character is hidden.</summary>
    public Vector2 GetMoveInput()
    {
        return Vector2.ClampMagnitude(moveAction.action.ReadValue<Vector2>(), 1f);
    }

    /// <summary>True on the frame the Jump input was pressed. PlayerInteraction uses it to jump out of a hiding spot.</summary>
    public bool JumpPressed()
    {
        return !isListening && jumpAction.action.WasPressedThisFrame();
    }

    private void Update()
    {
        if (!canMove)
        {
            SetSlowMotion(isSkydiving && Mouse.current != null && Mouse.current.rightButton.isPressed);
            isSprinting = false;
            isCrouching = false;
            currentSpeed = 0f;
            verticalSpeed = -2f;
            SetDust(false);
            return;
        }

        Vector2 input = GetMoveInput();
        float cameraYaw = cameraTransform ? cameraTransform.eulerAngles.y : 0f;
        Vector3 direction = Quaternion.Euler(0f, cameraYaw, 0f) * new Vector3(input.x, 0f, input.y);

        if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion target = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
        }

        UpdateCrouch();

        // Sprint: Shift + moving, not while crouching.
        bool sprintNow = sprintAction.action.IsPressed() && input.sqrMagnitude > 0.01f && !isCrouching && !isCarrying;
        if (sprintNow && !isSprinting && controller.isGrounded)
        {
            Say(sprintWord, transform.position + Vector3.up * 1.6f);
        }
        isSprinting = sprintNow;

        float targetSpeed = isSprinting ? sprintSpeed : moveSpeed;
        if (isCrouching) targetSpeed = crouchSpeed;
        if (isCarrying) targetSpeed = carrySpeed;
        if (acceleration > 0f)
        {
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * Time.deltaTime);
        }
        else
        {
            currentSpeed = targetSpeed;
        }

        if (controller.isGrounded)
        {
            // A small downward speed keeps the character on slopes and steps.
            verticalSpeed = -2f;
            lastGroundedTime = Time.time;
            jumpedSinceGrounded = false;
        }
        else
        {
            verticalSpeed += gravity * Time.deltaTime;
        }

        // Coyote time: a jump still works for a moment after walking off an edge.
        bool canJump = !jumpedSinceGrounded && Time.time - lastGroundedTime <= coyoteTime;
        if (jumpQueued || (canJump && JumpPressed()))
        {
            jumpQueued = false;
            verticalSpeed = Mathf.Sqrt(-2f * gravity * jumpHeight);
            jumpedSinceGrounded = true;
            Say(jumpWord, transform.position + Vector3.up * 1.8f);
        }

        SetDust(isSprinting && controller.isGrounded);
        UpdateSlowMotion();

        CollisionFlags hit = controller.Move((direction * currentSpeed + Vector3.up * verticalSpeed) * Time.deltaTime);
        if ((hit & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
    }

    private void UpdateSlowMotion()
    {
        bool rightMouse = Mouse.current != null && Mouse.current.rightButton.isPressed;
        bool falling = !controller.isGrounded && verticalSpeed < 0f;

        // Once started, it lasts while falling with the right mouse held, even below the height.
        // The height is measured only when it matters (right mouse held in the air).
        bool slow = rightMouse && falling && (isSlowMotion || !HitsSomethingElse(Vector3.down, slowMotionMinHeight));
        SetSlowMotion(slow);
    }

    // True when a ray from the feet hits something that is not part of the player (e.g. the character model's colliders).
    private bool HitsSomethingElse(Vector3 direction, float distance)
    {
        foreach (RaycastHit hit in Physics.RaycastAll(transform.position + Vector3.up * 0.1f, direction, distance + 0.1f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(transform)) return true;
        }
        return false;
    }

    private void SetSlowMotion(bool on)
    {
        if (on == isSlowMotion) return;

        isSlowMotion = on;
        Time.timeScale = on ? slowMotionScale : 1f;
        Time.fixedDeltaTime = on ? normalFixedDeltaTime * slowMotionScale : normalFixedDeltaTime;

        AudioClip clip = on ? slowMotionStartSound : slowMotionEndSound;
        if (slowMotionAudio != null && clip != null) slowMotionAudio.PlayOneShot(clip);
    }

    private void UpdateCrouch()
    {
        // With somebody in his arms he walks upright: the soldiers see him like a standing man.
        bool wantCrouch = !isCarrying && (Keyboard.current != null && Keyboard.current[crouchKey].isPressed);

        // Stay down if there is a ceiling right above the head.
        if (!wantCrouch && isCrouching)
        {
            float standHeight = controller.height * standScale.y;
            if (HitsSomethingElse(Vector3.up, standHeight)) wantCrouch = true;
        }
        isCrouching = wantCrouch;

        Vector3 wanted = isCrouching ? new Vector3(standScale.x, standScale.y * crouchScale, standScale.z) : standScale;
        transform.localScale = Vector3.Lerp(transform.localScale, wanted, 1f - Mathf.Exp(-crouchBlendSpeed * Time.deltaTime));
    }

    private void Say(string word, Vector3 position)
    {
        if (comicWords != null) comicWords.Show(word, position);
    }

    private void SetDust(bool on)
    {
        if (sprintDust == null) return;

        ParticleSystem.EmissionModule emission = sprintDust.emission;
        emission.enabled = on;
        if (on && !sprintDust.isPlaying) sprintDust.Play();
    }
}
