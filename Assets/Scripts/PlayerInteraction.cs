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
    Climbing,
    OnBranch
}

/// <summary>
/// Persona-style cover moves on the purple spots.
/// A small circle in the middle of the screen sends a ray; when it touches a spot, "E to hide" / "E to grab" shows.
/// E on a ground box: quick dash, crouch, low peek camera that looks forward.
/// E on a high ledge: grappling hook rope, pull up, hang with the normal free camera. Space climbs, C drops.
/// E on a tree (trunk or branch, big or medium): the same rope, and the player stays where the hook hit the wood.
/// If the wood has a top right there he stands on it, otherwise he hangs at that point. Any tree under Forest with a collider works.
/// Put this on the Player next to PlayerController. Nothing is found or added by code:
/// every reference and every spot is assigned in the Inspector.
/// </summary>
public class PlayerInteraction : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public PlayerController player;
    [Tooltip("Player'daki Character Controller.")]
    public CharacterController controller;
    [Tooltip("Main Camera.")]
    public Camera viewCamera;
    [Tooltip("Main Camera'daki Third Person Camera.")]
    public ThirdPersonCamera cameraRig;
    [Tooltip("Player'daki Gas Tank. Boşsa kanca gaz harcamaz.")]
    public GasTank gasTank;
    [Tooltip("Çizgi roman yazıları. Boşsa yazı çıkmaz.")]
    public ComicWords comicWords;
    [Tooltip("Sahnedeki GameAudio objesi (kanca sesi). Boşsa ses çalmaz.")]
    public GameAudio sounds;
    [Tooltip("Kanca ipi: Player'ın altında Line Renderer'lı bir obje. Boşsa ip görünmez.")]
    public LineRenderer rope;

    [Header("Spots (Inspector'dan ata)")]
    [Tooltip("Saklanma kutuları. Hierarchy'de hepsini seçip bu listenin başlığına sürükleyebilirsin.")]
    public List<Collider> hidingSpots = new List<Collider>();
    [Tooltip("Tutunma yerleri. Hierarchy'de hepsini seçip bu listenin başlığına sürükleyebilirsin.")]
    public List<Collider> holdingPoints = new List<Collider>();
    [Tooltip("Arka noktalar. Bir HidePoint'in Boxes listesindeki kutulardan birine bakıp E'ye basınca karakter o noktaya gider.")]
    public List<HidePoint> hidePoints = new List<HidePoint>();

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

    [Header("Lean (saklanırken sağ tık + A/D)")]
    [Tooltip("Sağ tık basılıyken sola eğilme tuşu.")]
    public Key leanLeftKey = Key.A;
    [Tooltip("Sağ tık basılıyken sağa eğilme tuşu.")]
    public Key leanRightKey = Key.D;
    [Tooltip("Karakterin yana yatma açısı (derece).")]
    public float leanAngle = 20f;
    [Tooltip("Eğilince kameranın yana kayma mesafesi (metre).")]
    public float leanCameraOffset = 0.6f;
    [Tooltip("Eğilme hızı. Büyük = hızlı.")]
    public float leanSpeed = 6f;

    [Header("Vault (kutunun önündeyken üstünden atlama)")]
    [Tooltip("Kutunun üstünden atlama süresi (saniye).")]
    public float vaultTime = 0.45f;
    [Tooltip("Atlarken kutunun üstünden ne kadar yukarıdan geçiyor (metre).")]
    public float vaultClearance = 0.1f;
    [Tooltip("Atlarken yana yatma açısı. 90 = kutunun üstünden yan yatıp kayıyor gibi.")]
    public float vaultRoll = 90f;

    [Header("Grappling hook")]
    [Tooltip("Kapalıyken kanca atılamaz. Düşerken alınan silah (SkydiveIntro) bunu açar.")]
    public bool hasGrappleGun = true;
    [Tooltip("İpin ve kancanın çıktığı nokta: eldeki silahın ucundaki Muzzle objesi. Boşsa karakterin yanından çıkar.")]
    public Transform ropeOrigin;
    [Tooltip("İpin hedefe ulaşma süresi (saniye).")]
    public float ropeShootTime = 0.15f;
    [Tooltip("İple yukarı çekilme süresi (saniye).")]
    public float pullTime = 0.4f;
    public float ropeWidth = 0.03f;
    public Color ropeColor = new Color(0.1f, 0.1f, 0.1f, 1f);
    [Tooltip("Açıkken tutunurken ip görünür kalır.")]
    public bool keepRopeWhileHanging = true;
    [Tooltip("Kanca bırakıldıktan sonra silahın yeniden dolma süresi (saniye). Dolmadan kanca atılamaz. 0 = beklemez.")]
    public float reloadTime = 0.3f;

    [Header("Trees")]
    [Tooltip("Ağaçların ana objesi (PF_Nature_OakForest_01a). Altındaki collider'lı bütün ağaçlara kanca atılabilir. Boşsa ağaçlara atılamaz.")]
    public Transform forest;
    [Tooltip("Ağaca en fazla kaç metreden kanca atılabilir.")]
    public float branchRange = 25f;
    [Tooltip("Bakış çizgisi ağacın odununa bu kadar yaklaşınca orası hedef olur (metre). Büyük = nişan almak kolay.")]
    public float branchAimRadius = 1.5f;
    [Tooltip("Ağaca çekilme hızı (metre/saniye).")]
    public float branchPullSpeed = 25f;
    [Tooltip("Kancanın değdiği yerin en fazla bu kadar üstünde dalın üst yüzü varsa orada durur, yoksa asılı kalır (metre).")]
    public float branchStandHeight = 1.5f;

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
    public string branchPrompt = "E to grapple the tree";
    public string branchHint = "Space to jump    WASD to walk";
    public string treeHangHint = "Space to jump    WASD to let go";
    public string hiddenHint = "E / WASD / Space to leave";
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

    [Header("Reload ring (nişangahın etrafında kendi kuyruğunu yutan yılan)")]
    [Tooltip("Halkanın başlangıçtaki çapı (piksel). Reload bitince 0 olur.")]
    public float reloadRingSize = 64f;
    [Tooltip("Yılanın kalınlığı (piksel).")]
    public float reloadRingThickness = 9f;
    [Tooltip("Dönme hızı (derece/saniye).")]
    public float reloadRingSpin = 900f;
    public Color reloadRingColor = new Color(0.35f, 0.9f, 0.3f, 1f);
    [Tooltip("Yılanın üstündeki çizgilerin rengi.")]
    public Color reloadRingStripeColor = new Color(0.1f, 0.5f, 0.2f, 1f);
    [Tooltip("Dış çizgi (mürekkep).")]
    public Color reloadRingInkColor = Color.black;
    public float reloadRingInk = 2f;

    [Header("State (oyun sırasında izlemek için)")]
    public InteractionState state = InteractionState.Free;
    public Collider target;
    public Collider currentSpot;
    [Tooltip("-1 = tam sola, 1 = tam sağa eğik.")]
    public float lean;
    [Tooltip("Açık: kutunun üstünden atlıyor.")]
    public bool vaulting;
    [Tooltip("Açık: ağaçta asılı. Kapalı: dalın üstünde duruyor.")]
    public bool hangsOnTree;
    [Tooltip("Açık: kanca ağacın alçak bir yerinde, ayakları yere değiyor. Asılma yerine duruş pozu oynar.")]
    public bool standsUnderHook;
    [Tooltip("Silahın dolmasına kalan süre (saniye).")]
    public float reloadLeft;

    private Vector3 normalScale;
    private float longestSpot;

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
    private Quaternion hideRotation;
    private Vector3 vaultAxis;

    private RaycastHit[] treeHits = new RaycastHit[64];
    private Vector3 hookPoint;
    private Vector3 hookNormal;

    private Vector3 ropeAnchor;
    private float ropeTimer;

    private bool hookIsOut;
    private Collider nextSpot;
    private Vector3 nextPoint;
    private Vector3 nextNormal;
    private Texture2D discTexture;

    private Texture2D ringTexture;
    private float ringTextureSize;
    private float ringTextureThickness;
    private GUIStyle promptStyle;

    private void Start()
    {
        if (player == null || controller == null || viewCamera == null)
        {
            Debug.LogError("PlayerInteraction: Player, Controller ve View Camera Inspector'dan atanmalı.", this);
            enabled = false;
            return;
        }

        if (sounds == null) Debug.LogWarning("PlayerInteraction: Sounds boş, kanca sesi çalmaz.", this);
        if (gasTank == null) Debug.LogWarning("PlayerInteraction: Gas Tank boş, kanca sınırsız.", this);
        if (ropeOrigin == null) Debug.LogWarning("PlayerInteraction: Rope Origin boş, ip silahın ucundan değil karakterin yanından çıkar.", this);
        if (forest == null) Debug.LogWarning("PlayerInteraction: Forest boş, ağaçlara kanca atılamaz.", this);

        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        normalScale = transform.localScale;
        if (rope != null) rope.enabled = false;

        foreach (Collider spot in hidingSpots) MeasureSpot(spot);
        foreach (Collider spot in holdingPoints) MeasureSpot(spot);
    }

    private void MeasureSpot(Collider spot)
    {
        if (spot != null) longestSpot = Mathf.Max(longestSpot, spot.bounds.size.magnitude);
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

        // E was pressed while he still hung on the last hook: the gun is loaded again, so now it shoots.
        UpdateGun(hookIsOut);
        if (nextSpot != null && reloadLeft <= 0f)
        {
            Collider spot = nextSpot;
            hookPoint = nextPoint;
            hookNormal = nextNormal;
            GoTo(spot);
        }

        if (state == InteractionState.Free)
        {
            if (interactPressed && target != null) TryGoTo(target);
        }
        else if (state == InteractionState.Hidden)
        {
            // Right mouse held: A/D lean to peek around the cover (and do not leave it). E still jumps to the next spot.
            bool aiming = cameraRig != null && cameraRig.isZooming;
            float wantedLean = 0f;
            if (aiming)
            {
                if (keyboard[leanLeftKey].isPressed) wantedLean -= 1f;
                if (keyboard[leanRightKey].isPressed) wantedLean += 1f;
            }
            UpdateLean(wantedLean);

            if (interactPressed && target != null) TryGoTo(target);
            else if (player.JumpPressed())
            {
                // Jump out of cover: stand up and jump; held WASD carries into the jump.
                LeaveHide();
                player.jumpQueued = true;
            }
            else if (interactPressed || (!aiming && moveReleased && moveInput > 0.25f)) LeaveHide();
        }
        else if (state == InteractionState.Hanging)
        {
            if (interactPressed && target != null) TryGoTo(target);
            else if (keyboard[climbKey].wasPressedThisFrame) StartClimb();
            else if (interactPressed || keyboard[dropKey].wasPressedThisFrame) Release();
        }
        else if (state == InteractionState.OnBranch)
        {
            if (interactPressed && target != null) TryGoTo(target);
            else if (player.JumpPressed())
            {
                FreePlayer();
                player.jumpQueued = true;
            }
            else if (keyboard[dropKey].wasPressedThisFrame || (moveReleased && moveInput > 0.25f)) FreePlayer();
        }
        else if (state == InteractionState.Grappling)
        {
            UpdateGrapple();
        }
        else
        {
            UpdateMove();
        }

        if (sounds != null) sounds.isPulling = state == InteractionState.Grappling && ropeTimer >= ropeShootTime;
    }

    // After the animation of this frame, so the rope starts exactly at the end of the gun.
    private void LateUpdate()
    {
        if (rope != null) UpdateRope();
    }

    // ---------- Aiming ----------

    private Collider FindTarget()
    {
        Ray ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Collider found = FindFirstHit(ray);
        if (IsUsable(found)) return found;
        if (!useAimAssist) return FindTree(ray);

        // Option B: the spot closest to the middle of the screen, inside a small angle, that the camera can see.
        Collider best = null;
        float bestAngle = aimAssistAngle;
        foreach (Collider spot in hidingSpots) CheckAimAssist(spot, ray, ref best, ref bestAngle);
        foreach (Collider spot in holdingPoints) CheckAimAssist(spot, ray, ref best, ref bestAngle);

        return best != null ? best : FindTree(ray);
    }

    // Finds the wood the player looks at and the exact point where the hook will hit it.
    private Collider FindTree(Ray ray)
    {
        if (forest == null || !hasGrappleGun) return null;

        // First the thin ray: the wood exactly in the middle of the screen.
        float reach = Vector3.Distance(ray.origin, transform.position) + branchRange;
        int count = Physics.RaycastNonAlloc(ray, treeHits, reach, aimLayers, QueryTriggerInteraction.Ignore);
        int first = -1;
        for (int i = 0; i < count; i++)
        {
            if (treeHits[i].transform.IsChildOf(transform)) continue;
            if (first < 0 || treeHits[i].distance < treeHits[first].distance) first = i;
        }
        if (first >= 0 && CanHook(treeHits[first], ray)) return SetHook(treeHits[first]);

        // Then a thick ray, so looking close to a branch is enough.
        count = Physics.SphereCastNonAlloc(ray, branchAimRadius, treeHits, reach, aimLayers, QueryTriggerInteraction.Ignore);
        int best = -1;
        float bestAngle = Mathf.Infinity;
        for (int i = 0; i < count; i++)
        {
            if (!CanHook(treeHits[i], ray)) continue;
            float angle = Vector3.Angle(ray.direction, treeHits[i].point - ray.origin);
            if (angle >= bestAngle) continue;
            best = i;
            bestAngle = angle;
        }
        if (best < 0) return null;

        // Something between the camera and that point (a wall, another branch) blocks it.
        RaycastHit block;
        Vector3 end = treeHits[best].point + treeHits[best].normal * 0.1f;
        bool blocked = Physics.Linecast(ray.origin, end, out block, aimLayers, QueryTriggerInteraction.Ignore) && !block.transform.IsChildOf(transform);
        return blocked ? null : SetHook(treeHits[best]);
    }

    private bool CanHook(RaycastHit hit, Ray ray)
    {
        if (hit.distance <= 0f || !IsTree(hit.collider)) return false; // 0 = the ray already started inside it

        // Not behind the player, not where he already is, and not too far.
        Vector3 fromPlayer = hit.point - (transform.position + Vector3.up);
        return Vector3.Dot(fromPlayer, ray.direction) > 0f && fromPlayer.magnitude > 2f && fromPlayer.magnitude <= branchRange;
    }

    private Collider SetHook(RaycastHit hit)
    {
        hookPoint = hit.point;
        hookNormal = hit.normal;
        return hit.collider;
    }

    private bool IsTree(Collider spot)
    {
        return forest != null && spot.transform.IsChildOf(forest);
    }

    // Where the feet go. "away" is the flat direction from the wood to the player.
    private Vector3 PlaceOnTree(Collider tree, Vector3 away)
    {
        // The hook hit the top of a branch, or the top is right above the hook: stand there.
        hangsOnTree = false;
        standsUnderHook = false;
        if (hookNormal.y > 0.5f) return hookPoint + Vector3.up * 0.05f;

        RaycastHit top;
        Ray down = new Ray(hookPoint - away * 0.15f + Vector3.up * branchStandHeight, Vector3.down);
        if (tree.Raycast(down, out top, branchStandHeight) && top.normal.y > 0.5f) return top.point + Vector3.up * 0.05f;

        // Otherwise hang with the hands at the hook, but never with the feet under the ground.
        hangsOnTree = true;
        Vector3 hands = hookPoint + away * (controller.radius + 0.05f);
        Vector3 feet = hands + Vector3.down * hangDepth;
        RaycastHit ground;
        if (Physics.Raycast(hands, Vector3.down, out ground, hangDepth, aimLayers, QueryTriggerInteraction.Ignore))
        {
            feet.y = ground.point.y + 0.05f;
            standsUnderHook = true;
        }
        return feet;
    }

    // The first thing the ray touches (not the player). A wall in front blocks the spot behind it.
    private Collider FindFirstHit(Ray ray)
    {
        // A spot further than this can never be in range, so the ray does not need to search the whole level every frame.
        float reach = Vector3.Distance(ray.origin, transform.position) + Mathf.Max(hideRange, hangRange) + longestSpot + aimRadius;
        RaycastHit first;
        bool touched = aimRadius > 0f
            ? Physics.SphereCast(ray, aimRadius, out first, reach, aimLayers, QueryTriggerInteraction.Ignore)
            : Physics.Raycast(ray, out first, reach, aimLayers, QueryTriggerInteraction.Ignore);
        if (!touched) return null;
        if (!first.transform.IsChildOf(transform)) return first.collider;

        // The player is in the way (rare): look at everything along the ray and skip the player.
        RaycastHit[] hits;
        if (aimRadius > 0f) hits = Physics.SphereCastAll(ray, aimRadius, reach, aimLayers, QueryTriggerInteraction.Ignore);
        else hits = Physics.RaycastAll(ray, reach, aimLayers, QueryTriggerInteraction.Ignore);

        float nearest = Mathf.Infinity;
        Collider found = null;
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(transform)) continue;
            if (hit.distance < nearest)
            {
                nearest = hit.distance;
                found = hit.collider;
            }
        }

        return found;
    }

    private void CheckAimAssist(Collider spot, Ray ray, ref Collider best, ref float bestAngle)
    {
        if (spot == null) return;

        // The quick angle check first, so the slower checks run only for spots near the middle of the screen.
        Vector3 center = spot.bounds.center;
        float angle = Vector3.Angle(ray.direction, center - ray.origin);
        if (angle > bestAngle || !IsUsable(spot)) return;

        RaycastHit block;
        if (Physics.Linecast(ray.origin, center, out block, aimLayers, QueryTriggerInteraction.Ignore))
        {
            if (block.collider != spot && !block.transform.IsChildOf(transform)) return;
        }

        best = spot;
        bestAngle = angle;
    }

    private bool IsHidingSpot(Collider spot)
    {
        return hidingSpots.Contains(spot);
    }

    // The hide point whose Boxes list has this box, or null.
    private HidePoint GetHidePoint(Collider spot)
    {
        foreach (HidePoint point in hidePoints)
        {
            if (point != null && point.boxes.Contains(spot.gameObject)) return point;
        }

        return null;
    }

    private bool IsUsable(Collider spot)
    {
        if (spot == null || spot == currentSpot) return false;

        bool isHide = IsHidingSpot(spot);
        if (!isHide && (!hasGrappleGun || !holdingPoints.Contains(spot))) return false;

        // The other boxes of the group we are already hiding behind are not a new target.
        if (isHide && currentSpot != null)
        {
            HidePoint point = GetHidePoint(spot);
            if (point != null && point == GetHidePoint(currentSpot)) return false;
        }

        float range = isHide ? hideRange : hangRange;
        Vector3 closest = spot.bounds.ClosestPoint(transform.position);
        return Vector3.Distance(transform.position, closest) <= range;
    }

    // ---------- Reload ----------

    /// <summary>The hook came back. SkydiveIntro uses the same reload while he falls.</summary>
    public void StartReload()
    {
        reloadLeft = reloadTime;
        if (sounds != null) sounds.PlayGrappleReload();
    }

    /// <summary>Every frame: the gun reloads, and the gas fills up while the hook is not in use.</summary>
    public void UpdateGun(bool hookInUse)
    {
        reloadLeft = Mathf.Max(0f, reloadLeft - Time.deltaTime);
        if (gasTank != null && !hookInUse) gasTank.Refill();
    }

    /// <summary>Not enough gas for one more hook: the gas can shakes.</summary>
    public bool HasGas()
    {
        if (gasTank == null || gasTank.HasGas()) return true;

        gasTank.ShowNoGas();
        return false;
    }

    public void UseGas()
    {
        if (gasTank != null) gasTank.Use();
    }

    private void ReleaseHook()
    {
        nextSpot = null;
        if (rope != null) rope.enabled = false;
        if (!hookIsOut) return;

        hookIsOut = false;
        StartReload();
    }

    // ---------- Actions ----------

    // Boxes to hide behind need no hook. For the hook the gun has to be loaded.
    private void TryGoTo(Collider spot)
    {
        if (IsHidingSpot(spot))
        {
            ReleaseHook();
            GoTo(spot);
        }
        else if (!HasGas())
        {
            return;
        }
        else if (hookIsOut)
        {
            // He stays where he hangs while the hook comes back, then Update shoots at this spot.
            Vector3 point = hookPoint;
            Vector3 normal = hookNormal;
            ReleaseHook();
            nextSpot = spot;
            nextPoint = point;
            nextNormal = normal;
        }
        else if (reloadLeft <= 0f)
        {
            GoTo(spot);
        }
    }

    private void GoTo(Collider spot)
    {
        ResetLean();
        Bounds box = spot.bounds;
        Vector3 from = transform.position;

        // Side of the spot that faces the player.
        Vector3 edge = box.ClosestPoint(new Vector3(from.x, box.center.y, from.z));
        Vector3 outward = from - edge;
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.0001f) outward = new Vector3(-transform.forward.x, 0f, -transform.forward.z);
        outward.Normalize();

        player.canMove = false;
        controller.enabled = false;
        if (rope != null) rope.enabled = false;
        currentSpot = spot;
        nextSpot = null;

        vaulting = false;

        if (IsHidingSpot(spot))
        {
            Vector3 end = edge + outward * (controller.radius + hideGap);
            Vector3 lookDirection = -outward;

            HidePoint point = GetHidePoint(spot);
            if (point != null)
            {
                // Use the whole group (all boxes of the hide point) as one cover.
                box = GetCoverBounds(spot, point);

                // Go to the chosen back point and look from it toward the box.
                end = point.transform.position;
                lookDirection = box.center - end;
                lookDirection.y = 0f;
                if (lookDirection.sqrMagnitude < 0.0001f) lookDirection = new Vector3(point.transform.forward.x, 0f, point.transform.forward.z);
                lookDirection.Normalize();

                // Player is on the other side of the box (the box is between him and the back point): jump over it.
                Vector3 boxToPlayer = from - box.center;
                boxToPlayer.y = 0f;
                vaulting = Vector3.Dot(boxToPlayer, -lookDirection) < 0f;
            }

            end.y = FindGround(end, box, spot);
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
            Say(vaulting ? vaultWord : hideWord, from + Vector3.up * 1.5f);
        }
        else if (IsTree(spot))
        {
            if (cameraRig != null) cameraRig.StopPeek();

            // On the side of the wood that was hit; straight under or on top of a branch, on the player's side.
            Vector3 away = new Vector3(hookNormal.x, 0f, hookNormal.z);
            if (away.magnitude < 0.3f) away = new Vector3(from.x - hookPoint.x, 0f, from.z - hookPoint.z);
            if (away.sqrMagnitude < 0.0001f) away = -transform.forward;
            away.Normalize();

            Vector3 place = PlaceOnTree(spot, away);
            float time = Vector3.Distance(from, place) / Mathf.Max(0.01f, branchPullSpeed);
            StartMove(place, Quaternion.LookRotation(-away), normalScale, time, hangsOnTree ? 0f : 1f, InteractionState.OnBranch);
            ShootHook(hookPoint);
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
            ShootHook(ledgeEdge);
        }
    }

    private void ShootHook(Vector3 anchor)
    {
        ropeAnchor = anchor;
        ropeTimer = 0f;
        hookIsOut = true;
        UseGas();
        if (rope != null) rope.enabled = true;
        state = InteractionState.Grappling;
        if (sounds != null) sounds.PlayGrappleFire();
        Say(grappleWord, transform.position + Vector3.up * 1.8f);
    }

    private Bounds GetCoverBounds(Collider spot, HidePoint point)
    {
        Bounds bounds = spot.bounds;
        foreach (GameObject boxObject in point.boxes)
        {
            // Only boxes that are also in the Hiding Spots list count, so their colliders are known.
            foreach (Collider other in hidingSpots)
            {
                if (other != null && other.gameObject == boxObject) bounds.Encapsulate(other.bounds);
            }
        }

        return bounds;
    }

    private void Say(string word, Vector3 position)
    {
        if (comicWords != null) comicWords.Show(word, position);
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

    private void UpdateLean(float wantedLean)
    {
        lean = Mathf.MoveTowards(lean, wantedLean, leanSpeed * Time.deltaTime);
        transform.rotation = hideRotation * Quaternion.Euler(0f, 0f, -lean * leanAngle);
        if (cameraRig != null) cameraRig.leanOffset = lean * leanCameraOffset;
    }

    private void ResetLean()
    {
        if (lean != 0f) transform.rotation = hideRotation;
        lean = 0f;
        if (cameraRig != null) cameraRig.leanOffset = 0f;
    }

    private void LeaveHide()
    {
        ResetLean();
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

        ReleaseHook();
        vaulting = false;
        StartMove(end, transform.rotation, normalScale, climbTime, 0.3f, InteractionState.Free);
        state = InteractionState.Climbing;
        Say(climbWord, transform.position + Vector3.up * 1.8f);
    }

    private void FreePlayer()
    {
        state = InteractionState.Free;
        currentSpot = null;
        ReleaseHook();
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
            if (ropeTimer >= ropeShootTime && sounds != null) sounds.PlayGrappleHit();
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
            hideRotation = transform.rotation;
            lean = 0f;
            controller.enabled = true;
            moveReleased = false;
            float eyeHeight = coverTop - transform.position.y + peekAboveBox;
            if (cameraRig != null) cameraRig.StartPeek(eyeHeight, transform.eulerAngles.y);
        }
        else if (state == InteractionState.Hanging)
        {
            // Controller stays off while hanging so gravity does not pull the player down.
            if (!keepRopeWhileHanging) ReleaseHook();
        }
        else if (state == InteractionState.OnBranch)
        {
            // Controller stays off, so he stays exactly there until Space or WASD. Then the tree's collider carries him.
            moveReleased = false;
            if (!hangsOnTree || !keepRopeWhileHanging) ReleaseHook();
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
        rope.positionCount = 2;
        rope.useWorldSpace = true;
        rope.SetPosition(0, start);
        rope.SetPosition(1, Vector3.Lerp(start, ropeAnchor, shot));
    }

    // ---------- Crosshair and prompt ----------

    private void OnGUI()
    {
        string text = "";
        if (target != null) text = IsHidingSpot(target) ? hidePrompt : IsTree(target) ? branchPrompt : hangPrompt;
        else if (state == InteractionState.Hidden) text = hiddenHint;
        else if (state == InteractionState.Hanging) text = hangingHint;
        else if (state == InteractionState.OnBranch) text = hangsOnTree ? treeHangHint : branchHint;
        DrawCrosshair(target != null, text);
    }

    /// <summary>The small circle and the text under it. SkydiveIntro uses it too, so both look the same.</summary>
    public void DrawCrosshair(bool onTarget, string text)
    {
        if (ringTexture == null || ringTextureSize != crosshairSize || ringTextureThickness != crosshairThickness)
        {
            MakeRingTexture();
        }

        Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        if (reloadLeft > 0f && Event.current.type == EventType.Repaint) DrawReloadRing(center);
        Rect ringRect = new Rect(center.x - crosshairSize * 0.5f, center.y - crosshairSize * 0.5f, crosshairSize, crosshairSize);
        GUI.color = onTarget ? crosshairTargetColor : crosshairColor;
        GUI.DrawTexture(ringRect, ringTexture);
        GUI.color = Color.white;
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

    // An ouroboros: the snake bites its own tail and turns around the crosshair. The head keeps swallowing the tail,
    // so the ring gets smaller and is gone when the gun is loaded. It is drawn with small round dots.
    private void DrawReloadRing(Vector2 center)
    {
        if (discTexture == null) discTexture = MakeCircleTexture(-1f);

        float left = Mathf.Clamp01(reloadLeft / Mathf.Max(0.001f, reloadTime));
        float radius = reloadRingSize * 0.5f * left;
        float thickness = reloadRingThickness * Mathf.Lerp(0.4f, 1f, left);
        float headAngle = (reloadTime - reloadLeft) * reloadRingSpin * Mathf.Deg2Rad;
        const int dots = 60;

        // First the ink around the whole body, then the body itself: thick at the neck, thin at the tail.
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = dots - 1; i >= 0; i--)
            {
                float along = i / (float)dots; // 0 = neck, 1 = end of the tail
                float size = thickness * Mathf.Lerp(1f, 0.25f, along);
                Color color = i / 4 % 2 == 0 ? reloadRingColor : reloadRingStripeColor;
                if (pass == 0) DrawDisc(OnRing(center, radius, headAngle - along * Mathf.PI * 2f), size + reloadRingInk * 2f, reloadRingInkColor);
                else DrawDisc(OnRing(center, radius, headAngle - along * Mathf.PI * 2f), size, color);
            }
        }

        // The head lies over the tail: a wide back, a narrow nose and two eyes.
        Vector2 back = OnRing(center, radius, headAngle);
        Vector2 forward = new Vector2(-Mathf.Sin(headAngle), Mathf.Cos(headAngle));
        Vector2 side = new Vector2(forward.y, -forward.x);
        Vector2 nose = back + forward * thickness * 0.8f;
        DrawDisc(back, thickness * 1.7f + reloadRingInk * 2f, reloadRingInkColor);
        DrawDisc(nose, thickness * 1.2f + reloadRingInk * 2f, reloadRingInkColor);
        DrawDisc(back, thickness * 1.7f, reloadRingColor);
        DrawDisc(nose, thickness * 1.2f, reloadRingColor);
        DrawDisc(back + forward * thickness * 0.35f + side * thickness * 0.45f, thickness * 0.4f, reloadRingInkColor);
        DrawDisc(back + forward * thickness * 0.35f - side * thickness * 0.45f, thickness * 0.4f, reloadRingInkColor);
        GUI.color = Color.white;
    }

    private Vector2 OnRing(Vector2 center, float radius, float angle)
    {
        return center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
    }

    private void DrawDisc(Vector2 middle, float size, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(middle.x - size * 0.5f, middle.y - size * 0.5f, size, size), discTexture);
    }

    private void MakeRingTexture()
    {
        float outer = 31f;
        ringTexture = MakeCircleTexture(outer - Mathf.Max(1f, crosshairThickness * 64f / Mathf.Max(1f, crosshairSize)));
        ringTextureSize = crosshairSize;
        ringTextureThickness = crosshairThickness;
    }

    // A white circle with a hole of this radius. Below 0 = no hole.
    private Texture2D MakeCircleTexture(float inner)
    {
        int size = 64;
        Texture2D circle = new Texture2D(size, size, TextureFormat.RGBA32, false);
        circle.filterMode = FilterMode.Bilinear;

        float outer = size * 0.5f - 1f;
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                // Soft edges so the small circle does not look jagged.
                float a = Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - inner + 0.5f);
                circle.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        circle.Apply();
        return circle;
    }
}
