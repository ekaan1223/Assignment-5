using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Simple third person character: WASD to move, Space to jump.</summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float turnSpeed = 720f;

    private CharacterController controller;
    private InputAction moveAction;
    private InputAction jumpAction;
    private float verticalSpeed;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        moveAction = inputActions.FindAction("Player/Move", true);
        jumpAction = inputActions.FindAction("Player/Jump", true);
    }

    private void OnEnable()
    {
        moveAction.Enable();
        jumpAction.Enable();
    }

    private void OnDisable()
    {
        moveAction.Disable();
        jumpAction.Disable();
    }

    private void Update()
    {
        Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        float cameraYaw = cameraTransform ? cameraTransform.eulerAngles.y : 0f;
        Vector3 direction = Quaternion.Euler(0f, cameraYaw, 0f) * new Vector3(input.x, 0f, input.y);

        if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion target = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
        }

        if (controller.isGrounded)
        {
            // A small downward speed keeps the character on slopes and steps.
            verticalSpeed = jumpAction.WasPressedThisFrame() ? Mathf.Sqrt(-2f * gravity * jumpHeight) : -2f;
        }
        else
        {
            verticalSpeed += gravity * Time.deltaTime;
        }

        CollisionFlags hit = controller.Move((direction * moveSpeed + Vector3.up * verticalSpeed) * Time.deltaTime);
        if ((hit & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
    }
}
