using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum InteractionState
{
    Free,
    Dashing,
    Hidden,
    Grappling,
    Hanging,
    Climbing
}

/// <summary>
/// Persona-style cover moves on the purple spots.
/// A small circle in the middle of the screen sends a ray; when it touches a spot, "E to hide" / "E to grab" shows.
/// E on a ground box: quick dash, crouch, low peek camera that looks forward.
/// E on a high ledge: grappling hook rope, pull up, hang with the normal free camera. Space climbs, C drops.
/// Put this on the Player next to PlayerController.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerInteraction : MonoBehaviour
{
    [Header("References (boşsa kendisi bulur)")]
    public PlayerController player;
    public Camera viewCamera;
    public ThirdPersonCamera cameraRig;

    [Header("Keys")]
    public Key interactKey = Key.E;
    public Key climbKey = Key.Space;
    public Key dropKey = Key.C;

    [Header("Aiming")]
    [Tooltip("Saklanma kutusuna en fazla kaç metreden gidilebilir.")]
    public float hideRange = 8f;
    [Tooltip("Tutunma yerine en fazla kaç metreden kanca atılabilir.")]
    public float hangRange = 10f;
    [Tooltip("Ray'in kalınlığı. 0 = ince çizgi. Biraz büyütmek hedeflemeyi kolaylaştırır.")]
    public float aimRadius = 0.1f;
    [Tooltip("Açıkken ray hiçbir şeye değmese de, ekranın ortasına en yakın açıdaki nokta seçilir (Seçenek B).")]
    public bool useAimAssist = false;
    [Tooltip("Aim assist'in ekran ortasından ne kadar uzaktaki noktayı kabul ettiği (derece).")]
    public float aimAssistAngle = 8f;
    public LayerMask aimLayers = ~0;

    [Header("Auto setup")]
    [Tooltip("Adında bu kelime geçen (Collider'lı) objeler oyun başında saklanma noktası olur. Büyük/küçük harf ve boşluk önemsiz. Ör. SM_Blockout_HidingSpot_01a.")]
    [UnityEngine.Serialization.FormerlySerializedAs("hideNamePrefix")]
    public string hideNameKey = "HidingSpot";
    [Tooltip("Adında bu kelime geçen (Collider'lı) objeler oyun başında tutunma noktası olur. Büyük/küçük harf ve boşluk önemsiz. Ör. SM_Blockout_HoldingPoint_01a.")]
    [UnityEngine.Serialization.FormerlySerializedAs("hangNamePrefix")]
    public string hangNameKey = "HoldingPoint";

    [Header("Hide")]
    [Tooltip("Kutuya atılma süresi (saniye).")]
    public float dashTime = 0.3f;
    [Tooltip("Atılırken yerden ne kadar kalkıyor (metre).")]
    public float dashArcHeight = 0.4f;
    [Tooltip("Çömelince boyun ne kadarı kalıyor. 0.6 = %60.")]
    public float crouchScale = 0.6f;
    [Tooltip("Kutu ile karakter arasındaki boşluk (metre).")]
    public float hideGap = 0.1f;
    [Tooltip("Peek kamerası kutunun üstünden ne kadar yukarıda (metre).")]
    public float peekAboveBox = 0.35f;

    [Header("Vault (kutunun önündeyken üstünden atlama)")]
    [Tooltip("Kutunun üstünden atlama süresi (saniye).")]
    public float vaultTime = 0.45f;
    [Tooltip("Atlarken kutunun üstünden ne kadar yukarıdan geçiyor (metre).")]
    public float vaultClearance = 0.1f;
    [Tooltip("Atlarken yana yatma açısı. 90 = kutunun üstünden yan yatıp kayıyor gibi.")]
    public float vaultRoll = 90f;

    [Header("Grappling hook")]
    [Tooltip("İpin çıktığı nokta (silahın ucu). Boşsa karakterin sağ elinin yanı kullanılır.")]
    public Transform ropeOrigin;
    [Tooltip("İpin hedefe ulaşma süresi (saniye).")]
    public float ropeShootTime = 0.15f;
    [Tooltip("İple yukarı çekilme süresi (saniye).")]
    public float pullTime = 0.4f;
    public float ropeWidth = 0.03f;
    public Color ropeColor = new Color(0.1f, 0.1f, 0.1f, 1f);
    [Tooltip("Boşsa basit bir materyal oluşturulur.")]
    public Material ropeMaterial;
    [Tooltip("Açıkken tutunurken ip görünür kalır.")]
    public bool keepRopeWhileHanging = true;

    [Header("Hang")]
    [Tooltip("Tutunurken kenarın üstü ile ayaklar arasındaki mesafe (metre).")]
    public float hangDepth = 1.5f;
    [Tooltip("Yukarı tırmanma süresi (saniye).")]
    public float climbTime = 0.35f;
    [Tooltip("Tırmanınca kenardan ne kadar içeri basıyor (metre).")]
    public float climbForward = 0.5f;

    [Header("Prompts")]
    public string hidePrompt = "E to hide";
    public string hangPrompt = "E to grab";
    public string hiddenHint = "E / WASD to leave";
    public string hangingHint = "Space to climb    C to drop";
    public int promptFontSize = 22;

    [Header("Comic words (boş = kapalı)")]
    public string hideWord = "WHOOSH!";
    public string vaultWord = "SWOOSH!";
    public string grappleWord = "SKINT!";
    public string climbWord = "HUP!";

    [Header("Crosshair")]
    public float crosshairSize = 12f;
    public float crosshairThickness = 2f;
    public Color crosshairColor = new Color(1f, 1f, 1f, 0.8f);
    [Tooltip("Ray bir noktaya değince crosshair bu renge döner.")]
    public Color crosshairTargetColor = new Color(1f, 0.2f, 0.9f, 1f);

    [Header("State (oyun sırasında izlemek için)")]
    public InteractionState state = InteractionState.Free;
    public InteractionSpot target;
    public InteractionSpot currentSpot;

    private CharacterController controller;
    private List<InteractionSpot> spots = new List<InteractionSpot>();
    private Vector3 normalScale;

    // Movement between two points (dash, pull, climb).
    private Vector3 moveStart;
    private Vector3 moveEnd;
    private Quaternion turnStart;
    private Quaternion turnEnd;
    private Vector3 scaleStart;
    private Vector3 scaleEnd;
    private float moveTimer;
    private float moveDuration;
    private float moveArc;
    private InteractionState stateAfterMove;

    private Vector3 ledgeEdge;
    private Vector3 ledgeInward;
    private float ledgeTop;
    private float coverTop;
    private bool moveReleased;
    private bool vaulting;
    private Vector3 vaultAxis;

    private LineRenderer rope;
    private Vector3 ropeAnchor;
    private float ropeTimer;

    private Texture2D ringTexture;
    private float ringTextureSize;
    private float ringTextureThickness;
    private GUIStyle promptStyle;

    private void Start()
    {
        if (player == null) player = GetComponent<PlayerController>();
        controller = GetComponent<CharacterController>();
        if (viewCamera == null) viewCamera = Camera.main;
        if (cameraRig == null && viewCamera != null) cameraRig = viewCamera.GetComponent<ThirdPersonCamera>();
        normalScale = transform.localScale;

        SetUpSpots();
        CreateRope();
    }

    private void SetUpSpots()
    {
        foreach (Collider col in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (col.GetComponent<InteractionSpot>() != null) continue;

            bool isHide = NameHas(col.name, hideNameKey);
            bool isHang = !isHide && NameHas(col.name, hangNameKey);
            if (!isHide && !isHang) continue;

            InteractionSpot spot = col.gameObject.AddComponent<InteractionSpot>();
            spot.type = isHide ? SpotType.Hide : SpotType.Hang;
            spot.spotCollider = col;
        }

        // Hide points with a box list: every box in the list leads to the same hide point.
        foreach (HidePoint point in FindObjectsByType<HidePoint>(FindObjectsSortMode.None))
        {
            foreach (GameObject box in point.boxes)
            {
                if (box == null) continue;

                InteractionSpot spot = box.GetComponent<InteractionSpot>();
                if (spot == null)
                {
                    spot = box.AddComponent<InteractionSpot>();
                    spot.type = SpotType.Hide;
                }
                spot.hidePoint = point.transform;
            }
        }

        spots.AddRange(FindObjectsByType<InteractionSpot>(FindObjectsSortMode.None));
    }

    // True when the object's name contains the key, ignoring case and spaces
    // ("SM_Blockout_HoldingPoint_01a" and "Holding Point (3)" both contain "HoldingPoint").
    public static bool NameHas(string objectName, string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        string name = objectName.Replace(" ", "");
        return name.IndexOf(key.Replace(" ", ""), System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void CreateRope()
    {
        GameObject ropeObject = new GameObject("GrappleRope");
        ropeObject.transform.SetParent(transform, false);
        rope = ropeObject.AddComponent<LineRenderer>();
        rope.positionCount = 2;
        rope.useWorldSpace = true;
        rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        if (ropeMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            ropeMaterial = new Material(shader);
            ropeMaterial.color = ropeColor;
        }
        rope.material = ropeMaterial;
        rope.enabled = false;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        bool interactPressed = keyboard[interactKey].wasPressedThisFrame;

        // WASD leaves the cover only after the keys were let go once, so running into the box does not pop you out.
        float moveInput = player.GetMoveInput().sqrMagnitude;
        if (moveInput < 0.01f) moveReleased = true;
        bool busy = state == InteractionState.Dashing || state == InteractionState.Grappling || state == InteractionState.Climbing;
        target = busy ? null : FindTarget();

        if (state == InteractionState.Free)
        {
            if (interactPressed && target != null) GoTo(target);
        }
        else if (state == InteractionState.Hidden)
        {
            if (interactPressed && target != null) GoTo(target);
            else if (interactPressed || (moveReleased && moveInput > 0.25f)) LeaveHide();
        }
        else if (state == InteractionState.Hanging)
        {
            if (interactPressed && target != null) GoTo(target);
            else if (keyboard[climbKey].wasPressedThisFrame) StartClimb();
            else if (interactPressed || keyboard[dropKey].wasPressedThisFrame) Release();
        }
        else if (state == InteractionState.Grappling)
        {
            UpdateGrapple();
        }
        else
        {
            UpdateMove();
        }

        UpdateRope();
    }

    // ---------- Aiming ----------

    private InteractionSpot FindTarget()
    {
        if (viewCamera == null) return null;

        Ray ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit[] hits;
        if (aimRadius > 0f) hits = Physics.SphereCastAll(ray, aimRadius, 200f, aimLayers, QueryTriggerInteraction.Ignore);
        else hits = Physics.RaycastAll(ray, 200f, aimLayers, QueryTriggerInteraction.Ignore);

        // The first thing the ray touches (not the player). A wall in front blocks the spot behind it.
        float nearest = Mathf.Infinity;
        InteractionSpot found = null;
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(transform)) continue;
            if (hit.distance < nearest)
            {
                nearest = hit.distance;
                found = hit.collider.GetComponentInParent<InteractionSpot>();
            }
        }

        if (IsUsable(found)) return found;
        if (!useAimAssist) return null;

        // Option B: the spot closest to the middle of the screen, inside a small angle, that the camera can see.
        InteractionSpot best = null;
        float bestAngle = aimAssistAngle;
        foreach (InteractionSpot spot in spots)
        {
            if (!IsUsable(spot)) continue;

            Vector3 center = spot.spotCollider.bounds.center;
            float angle = Vector3.Angle(ray.direction, center - ray.origin);
            if (angle > bestAngle) continue;

            RaycastHit block;
            if (Physics.Linecast(ray.origin, center, out block, aimLayers, QueryTriggerInteraction.Ignore))
            {
                if (block.collider != spot.spotCollider && !block.transform.IsChildOf(transform)) continue;
            }

            best = spot;
            bestAngle = angle;
        }

        return best;
    }

    private bool IsUsable(InteractionSpot spot)
    {
        if (spot == null || spot.spotCollider == null || spot == currentSpot) return false;
        // The other boxes of the group we are already hiding behind are not a new target.
        if (currentSpot != null && spot.hidePoint != null && spot.hidePoint == currentSpot.hidePoint) return false;

        float range = spot.type == SpotType.Hide ? hideRange : hangRange;
        Vector3 closest = spot.spotCollider.bounds.ClosestPoint(transform.position);
        return Vector3.Distance(transform.position, closest) <= range;
    }

    // ---------- Actions ----------

    private void GoTo(InteractionSpot spot)
    {
        Bounds box = spot.spotCollider.bounds;
        Vector3 from = transform.position;

        // Side of the spot that faces the player.
        Vector3 edge = box.ClosestPoint(new Vector3(from.x, box.center.y, from.z));
        Vector3 outward = from - edge;
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.0001f) outward = new Vector3(-transform.forward.x, 0f, -transform.forward.z);
        outward.Normalize();

        player.canMove = false;
        controller.enabled = false;
        rope.enabled = false;
        currentSpot = spot;

        vaulting = false;

        if (spot.type == SpotType.Hide)
        {
            Vector3 end = edge + outward * (controller.radius + hideGap);
            Vector3 lookDirection = -outward;

            if (spot.hidePoint != null)
            {
                // Use the whole group (all boxes of the hide point) as one cover.
                box = GetCoverBounds(spot);

                // Go to the chosen back point and look from it toward the box.
                end = spot.hidePoint.position;
                lookDirection = box.center - end;
                lookDirection.y = 0f;
                if (lookDirection.sqrMagnitude < 0.0001f) lookDirection = new Vector3(spot.hidePoint.forward.x, 0f, spot.hidePoint.forward.z);
                lookDirection.Normalize();

                // Player is on the other side of the box (the box is between him and the back point): jump over it.
                Vector3 boxToPlayer = from - box.center;
                boxToPlayer.y = 0f;
                vaulting = Vector3.Dot(boxToPlayer, -lookDirection) < 0f;
            }

            end.y = FindGround(end, box, spot.spotCollider);
            coverTop = box.max.y;

            float time = dashTime;
            float arc = dashArcHeight;
            if (vaulting)
            {
                time = vaultTime;
                arc = Mathf.Max(dashArcHeight, box.max.y + vaultClearance - (from.y + end.y) * 0.5f);
                vaultAxis = end - from;
                vaultAxis.y = 0f;
                vaultAxis.Normalize();
            }

            Vector3 crouched = new Vector3(normalScale.x, normalScale.y * crouchScale, normalScale.z);
            StartMove(end, Quaternion.LookRotation(lookDirection), crouched, time, arc, InteractionState.Hidden);
            state = InteractionState.Dashing;
            ComicWords.Show(vaulting ? vaultWord : hideWord, from + Vector3.up * 1.5f);
        }
        else
        {
            if (cameraRig != null) cameraRig.StopPeek();

            ledgeTop = box.max.y;
            ledgeEdge = new Vector3(edge.x, ledgeTop, edge.z);
            ledgeInward = -outward;

            Vector3 end = ledgeEdge + outward * (controller.radius + 0.05f);
            end.y = ledgeTop - hangDepth;

            StartMove(end, Quaternion.LookRotation(ledgeInward), normalScale, pullTime, 0f, InteractionState.Hanging);
            ropeAnchor = ledgeEdge;
            ropeTimer = 0f;
            rope.enabled = true;
            state = InteractionState.Grappling;
            ComicWords.Show(grappleWord, from + Vector3.up * 1.8f);
        }
    }

    private Bounds GetCoverBounds(InteractionSpot spot)
    {
        Bounds bounds = spot.spotCollider.bounds;
        HidePoint point = spot.hidePoint.GetComponent<HidePoint>();
        if (point == null) return bounds;

        foreach (GameObject boxObject in point.boxes)
        {
            if (boxObject == null) continue;
            Collider boxCollider = boxObject.GetComponent<Collider>();
            if (boxCollider != null) bounds.Encapsulate(boxCollider.bounds);
        }

        return bounds;
    }

    private float FindGround(Vector3 point, Bounds box, Collider spotCollider)
    {
        RaycastHit hit;
        Vector3 start = new Vector3(point.x, box.max.y + 0.5f, point.z);
        if (Physics.Raycast(start, Vector3.down, out hit, box.size.y + 3f, aimLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider != spotCollider && !hit.transform.IsChildOf(transform)) return hit.point.y;
        }

        return box.min.y;
    }

    private void LeaveHide()
    {
        transform.localScale = normalScale;
        if (cameraRig != null) cameraRig.StopPeek();
        FreePlayer();
    }

    private void Release()
    {
        FreePlayer();
    }

    private void StartClimb()
    {
        Vector3 end = ledgeEdge + ledgeInward * climbForward;
        end.y = ledgeTop + 0.05f;

        rope.enabled = false;
        vaulting = false;
        StartMove(end, transform.rotation, normalScale, climbTime, 0.3f, InteractionState.Free);
        state = InteractionState.Climbing;
        ComicWords.Show(climbWord, transform.position + Vector3.up * 1.8f);
    }

    private void FreePlayer()
    {
        state = InteractionState.Free;
        currentSpot = null;
        rope.enabled = false;
        controller.enabled = true;
        player.canMove = true;
    }

    // ---------- Movement ----------

    private void StartMove(Vector3 end, Quaternion facing, Vector3 endScale, float duration, float arc, InteractionState next)
    {
        moveStart = transform.position;
        moveEnd = end;
        turnStart = transform.rotation;
        turnEnd = facing;
        scaleStart = transform.localScale;
        scaleEnd = endScale;
        moveDuration = Mathf.Max(0.01f, duration);
        moveArc = arc;
        moveTimer = 0f;
        stateAfterMove = next;
    }

    private void UpdateGrapple()
    {
        // First the rope flies to the ledge, then the player is pulled.
        if (ropeTimer < ropeShootTime)
        {
            ropeTimer += Time.deltaTime;
            transform.rotation = Quaternion.Slerp(turnStart, turnEnd, Mathf.Clamp01(ropeTimer / Mathf.Max(0.01f, ropeShootTime)));
            return;
        }

        UpdateMove();
    }

    private void UpdateMove()
    {
        moveTimer += Time.deltaTime;
        float t = Mathf.Clamp01(moveTimer / moveDuration);

        // Dash and climb start fast and slow down; the rope pull speeds up.
        // A vault moves at an even speed so the top of the jump is right over the box.
        float eased = state == InteractionState.Grappling ? t * t : 1f - (1f - t) * (1f - t);
        if (vaulting) eased = t;

        Vector3 position = Vector3.Lerp(moveStart, moveEnd, eased) + Vector3.up * Mathf.Sin(t * Mathf.PI) * moveArc;
        Quaternion rotation = Quaternion.Slerp(turnStart, turnEnd, Mathf.Clamp01(vaulting ? t : t * 3f));
        transform.localScale = Vector3.Lerp(scaleStart, scaleEnd, t);

        if (vaulting)
        {
            // Lie on the side over the box, like sliding across it. The body's middle stays on the jump path.
            Quaternion roll = Quaternion.AngleAxis(Mathf.Sin(t * Mathf.PI) * vaultRoll, vaultAxis);
            float middle = controller.center.y * transform.localScale.y;
            position += Vector3.up * middle - roll * Vector3.up * middle;
            rotation = roll * rotation;
        }

        transform.position = position;
        transform.rotation = rotation;

        if (t >= 1f) Arrive();
    }

    private void Arrive()
    {
        state = stateAfterMove;
        vaulting = false;

        if (state == InteractionState.Hidden)
        {
            controller.enabled = true;
            moveReleased = false;
            float eyeHeight = coverTop - transform.position.y + peekAboveBox;
            if (cameraRig != null) cameraRig.StartPeek(eyeHeight, transform.eulerAngles.y);
        }
        else if (state == InteractionState.Hanging)
        {
            // Controller stays off while hanging so gravity does not pull the player down.
            rope.enabled = keepRopeWhileHanging;
        }
        else
        {
            FreePlayer();
        }
    }

    // ---------- Rope ----------

    private Vector3 GetRopeStart()
    {
        if (ropeOrigin != null) return ropeOrigin.position;
        return transform.position + transform.up * 1.1f * transform.localScale.y + transform.right * 0.3f;
    }

    private void UpdateRope()
    {
        if (!rope.enabled) return;

        rope.startWidth = ropeWidth;
        rope.endWidth = ropeWidth;
        rope.startColor = ropeColor;
        rope.endColor = ropeColor;

        Vector3 start = GetRopeStart();
        float shot = ropeShootTime > 0f ? Mathf.Clamp01(ropeTimer / ropeShootTime) : 1f;
        rope.SetPosition(0, start);
        rope.SetPosition(1, Vector3.Lerp(start, ropeAnchor, shot));
    }

    // ---------- Crosshair and prompt ----------

    private void OnGUI()
    {
        if (ringTexture == null || ringTextureSize != crosshairSize || ringTextureThickness != crosshairThickness)
        {
            MakeRingTexture();
        }

        Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Rect ringRect = new Rect(center.x - crosshairSize * 0.5f, center.y - crosshairSize * 0.5f, crosshairSize, crosshairSize);
        GUI.color = target != null ? crosshairTargetColor : crosshairColor;
        GUI.DrawTexture(ringRect, ringTexture);
        GUI.color = Color.white;

        string text = "";
        if (target != null) text = target.type == SpotType.Hide ? hidePrompt : hangPrompt;
        else if (state == InteractionState.Hidden) text = hiddenHint;
        else if (state == InteractionState.Hanging) text = hangingHint;
        if (text == "") return;

        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label);
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.fontStyle = FontStyle.Bold;
        }
        promptStyle.fontSize = promptFontSize;

        Rect textRect = new Rect(center.x - 300f, center.y + crosshairSize + 8f, 600f, promptFontSize * 2f);
        promptStyle.normal.textColor = Color.black;
        GUI.Label(new Rect(textRect.x + 2f, textRect.y + 2f, textRect.width, textRect.height), text, promptStyle);
        promptStyle.normal.textColor = Color.white;
        GUI.Label(textRect, text, promptStyle);
    }

    private void MakeRingTexture()
    {
        int size = 64;
        ringTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        ringTexture.filterMode = FilterMode.Bilinear;

        float outer = size * 0.5f - 1f;
        float inner = outer - Mathf.Max(1f, crosshairThickness * size / Mathf.Max(1f, crosshairSize));
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                // Soft edges so the small circle does not look jagged.
                float a = Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - inner + 0.5f);
                ringTexture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        ringTexture.Apply();

        ringTextureSize = crosshairSize;
        ringTextureThickness = crosshairThickness;
    }
}
