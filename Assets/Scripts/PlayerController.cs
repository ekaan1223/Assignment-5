using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Third person character: WASD to move, Shift to sprint, Space to jump.</summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("References")]
    public InputActionAsset inputActions;
    public Transform cameraTransform;

    [Header("Movement")]
    [Tooltip("Yürüme hızı (metre/saniye).")]
    public float moveSpeed = 3.5f;
    [Tooltip("Shift basılıyken koşma hızı (metre/saniye).")]
    public float sprintSpeed = 6f;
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

    [Header("Jump")]
    [Tooltip("Zıplama yüksekliği (metre).")]
    public float jumpHeight = 1.2f;
    [Tooltip("Yer çekimi. Daha eksi = daha hızlı düşer.")]
    public float gravity = -20f;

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
    public float currentSpeed;

    private CharacterController controller;
    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction sprintAction;
    private float verticalSpeed;
    private Vector3 standScale;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        // Hide/grapple/crosshair and comic words are added here, so nothing has to be added by hand in Unity.
        if (GetComponent<PlayerInteraction>() == null) gameObject.AddComponent<PlayerInteraction>();
        if (FindFirstObjectByType<ComicWords>() == null) gameObject.AddComponent<ComicWords>();

        standScale = transform.localScale;
        moveAction = inputActions.FindAction("Player/Move", true);
        jumpAction = inputActions.FindAction("Player/Jump", true);
        sprintAction = inputActions.FindAction("Player/Sprint", true);
    }

    private void OnEnable()
    {
        moveAction.Enable();
        jumpAction.Enable();
        sprintAction.Enable();
    }

    private void OnDisable()
    {
        moveAction.Disable();
        jumpAction.Disable();
        sprintAction.Disable();
    }

    /// <summary>WASD input, also read by PlayerInteraction while the character is hidden.</summary>
    public Vector2 GetMoveInput()
    {
        return Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
    }

    private void Update()
    {
        if (!canMove)
        {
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
        bool sprintNow = sprintAction.IsPressed() && input.sqrMagnitude > 0.01f && !isCrouching;
        if (sprintNow && !isSprinting && controller.isGrounded)
        {
            ComicWords.Show(sprintWord, transform.position + Vector3.up * 1.6f);
        }
        isSprinting = sprintNow;

        float targetSpeed = isSprinting ? sprintSpeed : moveSpeed;
        if (isCrouching) targetSpeed = crouchSpeed;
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
            if (jumpAction.WasPressedThisFrame())
            {
                verticalSpeed = Mathf.Sqrt(-2f * gravity * jumpHeight);
                ComicWords.Show(jumpWord, transform.position + Vector3.up * 1.8f);
            }
        }
        else
        {
            verticalSpeed += gravity * Time.deltaTime;
        }

        SetDust(isSprinting && controller.isGrounded);

        CollisionFlags hit = controller.Move((direction * currentSpeed + Vector3.up * verticalSpeed) * Time.deltaTime);
        if ((hit & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
    }

    private void UpdateCrouch()
    {
        bool wantCrouch = Keyboard.current != null && Keyboard.current[crouchKey].isPressed;

        // Stay down if there is a ceiling right above the head.
        if (!wantCrouch && isCrouching)
        {
            float standHeight = controller.height * standScale.y;
            if (Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.up, standHeight, ~0, QueryTriggerInteraction.Ignore)) wantCrouch = true;
        }
        isCrouching = wantCrouch;

        Vector3 wanted = isCrouching ? new Vector3(standScale.x, standScale.y * crouchScale, standScale.z) : standScale;
        transform.localScale = Vector3.Lerp(transform.localScale, wanted, 1f - Mathf.Exp(-crouchBlendSpeed * Time.deltaTime));
    }

    private void SetDust(bool on)
    {
        if (sprintDust == null) return;

        ParticleSystem.EmissionModule emission = sprintDust.emission;
        emission.enabled = on;
        if (on && !sprintDust.isPlaying) sprintDust.Play();
    }
}
