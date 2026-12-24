using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

/// <summary>
/// Orbits the target with the mouse and moves closer when a wall is in the way.
/// While the player hides, PlayerInteraction switches it to a low "peek" view that looks forward over the cover.
/// </summary>
public class ThirdPersonCamera : MonoBehaviour
{
    [Tooltip("InputSystem_Actions içindeki Player/Look.")]
    public InputActionReference lookAction;
    [Tooltip("Bu objedeki Camera (zoom için).")]
    public Camera viewCamera;
    [Tooltip("Karakterin Renderer'ları (modelin bütün Skinned Mesh Renderer'ları). Kamera yaklaşınca gizlenir, zoom'da saydamlaşır.")]
    public Renderer[] characterRenderers;

    [Header("Follow")]
    public Transform target;
    [Tooltip("Kameranın baktığı noktanın karakterin ayağından yüksekliği.")]
    public Vector3 targetOffset = new Vector3(0f, 1.45f, 0f);
    [Tooltip("Normal ve peek görünümü arasındaki geçiş hızı. Büyük = hızlı.")]
    public float viewBlendSpeed = 8f;

    [Header("Distance limits")]
    [Tooltip("Closest the camera comes to the character. Larger than the character radius (0.25) can push it into a wall.")]
    public float minDistance = 0.25f;
    [Tooltip("Distance used when nothing is in the way.")]
    [FormerlySerializedAs("distance")]
    public float maxDistance = 2.8f;

    [Header("Look")]
    public float lookSensitivity = 0.12f;
    public float minPitch = -35f;
    public float maxPitch = 70f;

    [Header("Zoom (sağ tık)")]
    [Tooltip("Sağ tık basılıyken görüş açısı. Küçük = daha yakın.")]
    public float zoomFieldOfView = 35f;
    [Tooltip("Sağ tık basılıyken kamera uzaklığı bununla çarpılır. 1 = aynı kalır.")]
    public float zoomDistanceMultiplier = 0.6f;
    [Tooltip("Sağ tık basılıyken fare hassasiyeti bununla çarpılır.")]
    public float zoomSensitivityMultiplier = 0.5f;
    [Tooltip("Zoom'a girip çıkma hızı. Büyük = hızlı.")]
    public float zoomSpeed = 10f;
    [Tooltip("Sağ tık basılıyken karakterin görünürlüğü. 1 = tam görünür, 0 = tamamen görünmez.")]
    public float zoomCharacterAlpha = 0.3f;

    [Header("Shoulder (Q ile sağ/sol)")]
    [Tooltip("Normal oynarken kameranın omuz üstü yana kayması (metre). 0 = tam arkada.")]
    public float normalShoulder = 0.5f;
    [Tooltip("Kamerayı sağ omuzdan sol omuza (ve geri) alan tuş.")]
    public Key shoulderSwapKey = Key.Q;
    [Tooltip("Açıksa kamera sol omuzda.")]
    public bool shoulderLeft;

    [Header("Peek (saklanırken)")]
    [Tooltip("Saklanırken kameranın karaktere uzaklığı.")]
    public float peekDistance = 1.3f;
    [Tooltip("Kameranın sağa kayması (omuz üstü). Eksi = sol.")]
    public float peekShoulder = 0.45f;
    [Tooltip("Kapalıyken saklanırken de etrafa serbestçe bakılır. Açıkken bakış aşağıdaki sınırlarla öne kilitlenir.")]
    public bool limitPeekLook = false;
    [Tooltip("limitPeekLook açıkken sağa/sola en fazla kaç derece bakılabilir.")]
    public float peekYawLimit = 60f;
    public float peekMinPitch = -10f;
    public float peekMaxPitch = 30f;
    [Tooltip("Kamera peek sınırının dışındaysa sınıra dönme hızı (derece/saniye).")]
    public float peekTurnSpeed = 240f;

    [Header("Shake (düşerken)")]
    [Tooltip("Sarsıntı en güçlüyken kameranın dönme açısı (derece).")]
    public float shakeAngle = 1.2f;
    [Tooltip("Sarsıntı en güçlüyken kameranın kayması (metre).")]
    public float shakeDistance = 0.08f;
    [Tooltip("Sarsıntının hızı. Büyük = daha titrek.")]
    public float shakeFrequency = 12f;

    [Header("Recoil (ateş edince, BondWeapons çağırır)")]
    [Tooltip("Bir atışta kameranın yukarı tepme açısı (derece).")]
    public float kickUp = 3.2f;
    [Tooltip("Sağa ya da sola rastgele en fazla kayma (derece).")]
    public float kickSide = 0.9f;
    [Tooltip("Bir atışta görüş açısının bir an genişlemesi (derece). 0 = yok.")]
    public float kickFieldOfView = 3f;
    [Tooltip("Zoom'dayken tepmenin ne kadarı kalır.")]
    public float kickZoomed = 0.7f;
    [Tooltip("Tepmenin hızı. Büyük = daha sert.")]
    public float kickSpeed = 60f;
    [Tooltip("Nişanın eski yerine dönme hızı. Büyük = daha çabuk.")]
    public float recoilReturnSpeed = 9f;
    [Tooltip("Atıştaki ekran sarsıntısının gücü. 1 = Shake ayarlarının tamamı, 0 = yok.")]
    public float kickShake = 0.8f;
    [Tooltip("Atış sarsıntısının süresi (saniye).")]
    public float kickShakeTime = 0.3f;
    [Tooltip("Atış sarsıntısının hızı. Büyük = daha titrek.")]
    public float kickShakeFrequency = 26f;

    [Header("Collision")]
    public LayerMask collisionLayers = ~0;
    [Tooltip("Size of the sphere that keeps the camera away from walls.")]
    public float collisionRadius = 0.15f;
    [Tooltip("Seconds to move closer. 0 is instant; higher values can show the inside of a wall.")]
    public float moveInTime = 0f;
    [Tooltip("Seconds to move back out when the way is clear.")]
    public float moveOutTime = 0.25f;
    [Tooltip("The character is hidden when the camera is closer than this, so it does not fill the screen.")]
    public float hideCharacterDistance = 0.7f;

    [Header("State (oyun sırasında izlemek için)")]
    public bool isPeeking;
    [Tooltip("Saklanırken eğilince kameranın yana kayması. PlayerInteraction ayarlar.")]
    public float leanOffset;
    public bool isZooming;
    [Tooltip("Sarsıntının şu anki gücü. 0 = yok, 1 = tam. SkydiveIntro ayarlar.")]
    public float shakeAmount;
    [Tooltip("Açıksa kamera bakış noktasını yumuşatmadan, tam takip eder. Düşerken SkydiveIntro açar.")]
    public bool followExactly;
    [Tooltip("Görüş açısına eklenen derece (hızlı düşme hissi). SkydiveIntro ayarlar.")]
    public float extraFieldOfView;
    [Tooltip("Casus görüşünde karakterin ne kadar saydamlaştığı (0 = hiç). SpyVision ayarlar.")]
    public float spyFade;
    [Tooltip("Açık: fare kamerayı döndürmez. Silah menüsü (WeaponWheel) açıkken ayarlar.")]
    public bool isLookLocked;
    [Tooltip("Sahne çekimi: 0 = normal kamera, 1 = kamera Shot Position'da. RockEscape ayarlar.")]
    public float shotAmount;
    public Vector3 shotPosition;
    public Quaternion shotRotation = Quaternion.identity;

    private float yaw;
    private float pitch = 12f;
    private float currentDistance;
    private float distanceVelocity;
    private bool characterHidden;
    private float peekHeight;
    private float peekYaw;
    private Vector3 currentOffset;
    private float currentShoulder;
    private float normalFieldOfView;
    private float zoomAmount;
    private Vector3 recoilGoal; // x = up, y = to the side, z = wider view
    private Vector3 recoil;
    private float recoilShakeLeft; // 1 at the shot, then down to 0
    private Material[][] normalMaterials;
    private Material[][] fadeMaterials;
    private bool characterFaded;

    private void Awake()
    {
        if (target == null || lookAction == null)
        {
            Debug.LogError("ThirdPersonCamera: Target ve Look Action Inspector'dan atanmalı.", this);
            enabled = false;
            return;
        }

        CreateFadeMaterials();
        yaw = target.eulerAngles.y;
        currentDistance = maxDistance;
        currentOffset = targetOffset;
        if (viewCamera != null) normalFieldOfView = viewCamera.fieldOfView;
    }

    private void OnEnable()
    {
        if (lookAction != null) lookAction.action.Enable();
        Cursor.lockState = CursorLockMode.Locked;
    }

    private void OnDisable()
    {
        if (lookAction != null) lookAction.action.Disable();
        Cursor.lockState = CursorLockMode.None;
    }

    /// <summary>Low view behind cover. height = eye height above the feet, forwardYaw = the direction to look.</summary>
    public void StartPeek(float height, float forwardYaw)
    {
        isPeeking = true;
        peekHeight = height;
        peekYaw = forwardYaw;
    }

    public void StopPeek()
    {
        isPeeking = false;
    }

    /// <summary>Turns the view toward a direction by at most this many degrees (used while the mouse should not decide alone).</summary>
    public void TurnTowards(float wantedYaw, float wantedPitch, float degrees)
    {
        yaw = Mathf.MoveTowardsAngle(yaw, wantedYaw, degrees);
        pitch = Mathf.MoveTowards(pitch, wantedPitch, degrees);
    }

    /// <summary>A shot: the view jumps up, shakes shortly and comes back by itself. strength 1 = the full Recoil settings.</summary>
    public void Kick(float strength)
    {
        strength *= Mathf.Lerp(1f, kickZoomed, zoomAmount);
        recoilGoal += new Vector3(kickUp, Random.Range(-kickSide, kickSide), kickFieldOfView) * strength;
        ShakeShortly(strength);
    }

    /// <summary>Only the short shake of a shot. strength 1 = Kick Shake.</summary>
    public void ShakeShortly(float strength)
    {
        recoilShakeLeft = Mathf.Max(recoilShakeLeft, strength);
    }

    // Real time (unscaled) everywhere, so the camera and zoom stay at normal speed during slow motion.
    private void LateUpdate()
    {
        // Right mouse button: zoom in.
        isZooming = Mouse.current != null && Mouse.current.rightButton.isPressed;
        if (Keyboard.current != null && Keyboard.current[shoulderSwapKey].wasPressedThisFrame) shoulderLeft = !shoulderLeft;
        zoomAmount = Mathf.MoveTowards(zoomAmount, isZooming ? 1f : 0f, zoomSpeed * Time.unscaledDeltaTime);
        if (viewCamera != null) viewCamera.fieldOfView = Mathf.Lerp(normalFieldOfView + extraFieldOfView, zoomFieldOfView, zoomAmount);

        float sensitivity = lookSensitivity * Mathf.Lerp(1f, zoomSensitivityMultiplier, zoomAmount);
        Vector2 look = isLookLocked ? Vector2.zero : lookAction.action.ReadValue<Vector2>() * sensitivity;
        yaw += look.x;
        pitch -= look.y;

        if (isPeeking && limitPeekLook)
        {
            // Keep the view pointing forward over the cover; turn back to the limit smoothly instead of snapping.
            float yawDelta = Mathf.DeltaAngle(peekYaw, yaw);
            float clampedYaw = Mathf.Clamp(yawDelta, -peekYawLimit, peekYawLimit);
            yaw = peekYaw + Mathf.MoveTowards(yawDelta, clampedYaw, peekTurnSpeed * Time.unscaledDeltaTime);
            pitch = Mathf.MoveTowards(pitch, Mathf.Clamp(pitch, peekMinPitch, peekMaxPitch), peekTurnSpeed * Time.unscaledDeltaTime);
        }
        else
        {
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        float blend = 1f - Mathf.Exp(-viewBlendSpeed * Time.unscaledDeltaTime);
        Vector3 wantedOffset = isPeeking ? new Vector3(0f, peekHeight, 0f) : targetOffset;
        currentOffset = followExactly ? wantedOffset : Vector3.Lerp(currentOffset, wantedOffset, blend);
        float side = shoulderLeft ? -1f : 1f;
        currentShoulder = Mathf.Lerp(currentShoulder, (isPeeking ? peekShoulder : normalShoulder) * side, blend);
        float wantedDistance = isPeeking ? peekDistance : maxDistance;
        wantedDistance *= Mathf.Lerp(1f, zoomDistanceMultiplier, zoomAmount);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + currentOffset + Quaternion.Euler(0f, yaw, 0f) * Vector3.right * (currentShoulder + leanOffset);
        Vector3 back = rotation * Vector3.back;

        float freeDistance = Mathf.Max(minDistance, GetFreeDistance(pivot, back, wantedDistance));
        float smoothTime = freeDistance < currentDistance ? moveInTime : moveOutTime;
        if (smoothTime > 0f)
        {
            currentDistance = Mathf.SmoothDamp(currentDistance, freeDistance, ref distanceVelocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
        }
        else
        {
            currentDistance = freeDistance;
            distanceVelocity = 0f;
        }

        UpdateCharacterFade();
        Vector3 position = pivot + back * currentDistance;
        recoilGoal *= Mathf.Exp(-recoilReturnSpeed * Time.unscaledDeltaTime);
        recoil = Vector3.Lerp(recoil, recoilGoal, 1f - Mathf.Exp(-kickSpeed * Time.unscaledDeltaTime));
        if (viewCamera != null) viewCamera.fieldOfView += recoil.z;
        rotation *= Quaternion.Euler(-recoil.x, recoil.y, 0f);
        recoilShakeLeft = Mathf.MoveTowards(recoilShakeLeft, 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, kickShakeTime));
        Shake(ref position, ref rotation, shakeAmount, shakeFrequency);
        Shake(ref position, ref rotation, recoilShakeLeft * kickShake, kickShakeFrequency);
        if (shotAmount > 0f)
        {
            position = Vector3.Lerp(position, shotPosition, shotAmount);
            rotation = Quaternion.Slerp(rotation, shotRotation, shotAmount);
        }
        transform.SetPositionAndRotation(position, rotation);
        SetCharacterHidden(currentDistance < hideCharacterDistance);
    }

    private void Shake(ref Vector3 position, ref Quaternion rotation, float amount, float frequency)
    {
        if (amount <= 0f) return;
        // Game time, so the shake also slows down in slow motion.
        float t = Time.time * frequency;
        Vector3 noise = new Vector3(Noise(t, 1f), Noise(t, 2f), Noise(t, 3f));
        position += rotation * noise * (shakeDistance * amount);
        rotation *= Quaternion.Euler(noise.y * shakeAngle * amount, noise.x * shakeAngle * amount, noise.z * shakeAngle * amount);
    }

    // Smooth random value between -1 and 1.
    private float Noise(float time, float row)
    {
        return Mathf.PerlinNoise(time, row * 10f) * 2f - 1f;
    }

    private float GetFreeDistance(Vector3 pivot, Vector3 direction, float wantedDistance)
    {
        float freeDistance = wantedDistance;
        foreach (RaycastHit hit in Physics.SphereCastAll(pivot, collisionRadius, direction, wantedDistance, collisionLayers, QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(target)) freeDistance = Mathf.Min(freeDistance, hit.distance);
        }

        return freeDistance;
    }

    // ---------- See-through character while zooming ----------

    private void CreateFadeMaterials()
    {
        // A transparent copy of every character material, used only while zooming.
        normalMaterials = new Material[characterRenderers.Length][];
        fadeMaterials = new Material[characterRenderers.Length][];
        for (int i = 0; i < characterRenderers.Length; i++)
        {
            normalMaterials[i] = characterRenderers[i].sharedMaterials;
            fadeMaterials[i] = new Material[normalMaterials[i].Length];
            for (int j = 0; j < normalMaterials[i].Length; j++)
            {
                if (normalMaterials[i][j] == null) continue;
                fadeMaterials[i][j] = new Material(normalMaterials[i][j]);
                MakeTransparent(fadeMaterials[i][j]);
            }
        }
    }

    private void MakeTransparent(Material material)
    {
        if (material.HasProperty("_Tweak_transparency"))
        {
            // Unity Toon Shader: "Tweak Transparency" is the alpha. It only works with Clipping = Clip Transparency on the material.
            if (!material.IsKeywordEnabled("_IS_CLIPPING_TRANSMODE"))
            {
                Debug.LogWarning("ThirdPersonCamera: " + material.name + " zoom'da saydamlaşamaz. Toon materyalinde Clipping ayarını Clip Transparency yap.", this);
            }
            material.SetShaderPassEnabled("SRPDefaultUnlit", false); // no outline while see-through
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            return;
        }

        // Same settings as choosing Surface Type = Transparent on a URP Lit material.
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.DisableKeyword("_ALPHATEST_ON"); // cutout (hair) would vanish at low alpha; blend it instead
        material.renderQueue = (int)RenderQueue.Transparent;
    }

    private void UpdateCharacterFade()
    {
        float alpha = Mathf.Min(Mathf.Lerp(1f, zoomCharacterAlpha, zoomAmount), 1f - spyFade);
        bool fade = alpha < 0.99f;
        if (fade != characterFaded)
        {
            characterFaded = fade;
            for (int i = 0; i < characterRenderers.Length; i++)
            {
                characterRenderers[i].sharedMaterials = fade ? fadeMaterials[i] : normalMaterials[i];
            }
        }

        if (!fade) return;

        foreach (Material[] materials in fadeMaterials)
        {
            foreach (Material material in materials)
            {
                if (material == null) continue;
                if (material.HasProperty("_Tweak_transparency"))
                {
                    material.SetFloat("_Tweak_transparency", alpha - 1f);
                    continue;
                }

                if (!material.HasProperty("_BaseColor")) continue;
                Color color = material.GetColor("_BaseColor");
                color.a = alpha;
                material.SetColor("_BaseColor", color);
            }
        }
    }

    private void SetCharacterHidden(bool hidden)
    {
        if (hidden == characterHidden) return;

        characterHidden = hidden;
        foreach (Renderer targetRenderer in characterRenderers)
        {
            // The shadow stays visible while the body is hidden.
            targetRenderer.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }
    }
}
