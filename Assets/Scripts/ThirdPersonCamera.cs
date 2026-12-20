using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Orbits the target with the mouse and moves closer when a wall is in the way.</summary>
public class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.45f, 0f);
    [SerializeField] private float distance = 2.8f;
    [SerializeField] private float lookSensitivity = 0.12f;
    [SerializeField] private float minPitch = -35f;
    [SerializeField] private float maxPitch = 70f;
    [SerializeField] private float collisionRadius = 0.15f;

    private InputAction lookAction;
    private float yaw;
    private float pitch = 12f;

    private void Awake()
    {
        lookAction = inputActions.FindAction("Player/Look", true);
        yaw = target.eulerAngles.y;
    }

    private void OnEnable()
    {
        lookAction.Enable();
        Cursor.lockState = CursorLockMode.Locked;
    }

    private void OnDisable()
    {
        lookAction.Disable();
        Cursor.lockState = CursorLockMode.None;
    }

    private void LateUpdate()
    {
        Vector2 look = lookAction.ReadValue<Vector2>() * lookSensitivity;
        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + targetOffset;
        Vector3 back = rotation * Vector3.back;
        float currentDistance = distance;

        foreach (RaycastHit hit in Physics.SphereCastAll(pivot, collisionRadius, back, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            // distance is 0 when the sphere starts inside a collider
            if (!hit.transform.IsChildOf(target) && hit.distance > 0f) currentDistance = Mathf.Min(currentDistance, hit.distance);
        }

        transform.SetPositionAndRotation(pivot + back * currentDistance, rotation);
    }
}
