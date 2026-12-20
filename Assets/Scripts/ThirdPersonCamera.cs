using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

/// <summary>Orbits the target with the mouse and moves closer when a wall is in the way.</summary>
public class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField] private InputActionAsset inputActions;

    [Header("Follow")]
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.45f, 0f);

    [Header("Distance limits")]
    [Tooltip("Closest the camera comes to the character. Larger than the character radius (0.25) can push it into a wall.")]
    [SerializeField] private float minDistance = 0.25f;
    [Tooltip("Distance used when nothing is in the way.")]
    [FormerlySerializedAs("distance")]
    [SerializeField] private float maxDistance = 2.8f;

    [Header("Look")]
    [SerializeField] private float lookSensitivity = 0.12f;
    [SerializeField] private float minPitch = -35f;
    [SerializeField] private float maxPitch = 70f;

    [Header("Collision")]
    [SerializeField] private LayerMask collisionLayers = ~0;
    [Tooltip("Size of the sphere that keeps the camera away from walls.")]
    [SerializeField] private float collisionRadius = 0.15f;
    [Tooltip("Seconds to move closer. 0 is instant; higher values can show the inside of a wall.")]
    [SerializeField] private float moveInTime = 0f;
    [Tooltip("Seconds to move back out when the way is clear.")]
    [SerializeField] private float moveOutTime = 0.25f;
    [Tooltip("The character is hidden when the camera is closer than this, so it does not fill the screen.")]
    [SerializeField] private float hideCharacterDistance = 0.7f;

    private InputAction lookAction;
    private Renderer[] targetRenderers;
    private float yaw;
    private float pitch = 12f;
    private float currentDistance;
    private float distanceVelocity;
    private bool characterHidden;

    private void Awake()
    {
        lookAction = inputActions.FindAction("Player/Look", true);
        targetRenderers = target.GetComponentsInChildren<Renderer>();
        yaw = target.eulerAngles.y;
        currentDistance = maxDistance;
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

        float freeDistance = Mathf.Max(minDistance, GetFreeDistance(pivot, back));
        float smoothTime = freeDistance < currentDistance ? moveInTime : moveOutTime;
        if (smoothTime > 0f)
        {
            currentDistance = Mathf.SmoothDamp(currentDistance, freeDistance, ref distanceVelocity, smoothTime);
        }
        else
        {
            currentDistance = freeDistance;
            distanceVelocity = 0f;
        }

        transform.SetPositionAndRotation(pivot + back * currentDistance, rotation);
        SetCharacterHidden(currentDistance < hideCharacterDistance);
    }

    private float GetFreeDistance(Vector3 pivot, Vector3 direction)
    {
        float freeDistance = maxDistance;
        foreach (RaycastHit hit in Physics.SphereCastAll(pivot, collisionRadius, direction, maxDistance, collisionLayers, QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(target)) freeDistance = Mathf.Min(freeDistance, hit.distance);
        }

        return freeDistance;
    }

    private void SetCharacterHidden(bool hidden)
    {
        if (hidden == characterHidden) return;

        characterHidden = hidden;
        foreach (Renderer targetRenderer in targetRenderers)
        {
            // The shadow stays visible while the body is hidden.
            targetRenderer.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }
    }
}
