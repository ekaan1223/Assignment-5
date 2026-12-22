using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum SkydiveState
{
    OnPlane,
    Falling,
    Pulling,
    Holding,
    OpeningParachute,
    Parachute,
    Restarting,
    Landed
}

/// <summary>
/// The opening of the level. The player steps off the plane and falls together with the rubble:
/// Shift falls faster (to catch up with things below), releasing it slows down. First the purple box (grapple gun, E),
/// then grapple from piece to piece to the yellow box (parachute, E), then glide down to the landing point.
/// Too low without a parachute: back to the plane. Every reference is assigned in the Inspector.
/// </summary>
public class SkydiveIntro : MonoBehaviour
{
    [Header("Test")]
    [Tooltip("Açıksa açılış atlanır: oyun iniş noktasında, kanca elde başlar. Kaleyi denerken işine yarar.")]
    public bool skipIntro;

    [Header("References (Inspector'dan ata)")]
    public PlayerController player;
    [Tooltip("Player'daki Character Controller.")]
    public CharacterController controller;
    public PlayerInteraction interaction;
    [Tooltip("Main Camera'daki Third Person Camera.")]
    public ThirdPersonCamera cameraRig;
    [Tooltip("Main Camera.")]
    public Camera viewCamera;
    [Tooltip("Çizgi roman yazıları. Boşsa yazı çıkmaz.")]
    public ComicWords comicWords;
    [Tooltip("Kanca ipi (Player'ın altındaki GrappleRope). Boşsa ip görünmez.")]
    public LineRenderer rope;

    [Header("Places (Inspector'dan ata)")]
    [Tooltip("Uçağın arka kapağı. Yanında E'ye basınca açılır. Boşsa kapak açılmaz.")]
    public PlaneRamp planeRamp;
    [Tooltip("Oyuncu kapağa en fazla kaç metreden E ile açabilir.")]
    public float rampRange = 6f;
    [Tooltip("Oyuncunun paraşütle ineceği yer. Paraşüt açılınca bunun üstünde belirir.")]
    public Transform landingPoint;
    [Tooltip("Oyuncuyla birlikte düşen her şeyin ana objesi. Atlayınca oyuncunun yanında açılır.")]
    public Transform rubbleRoot;
    [Tooltip("Mor kutu: grapple gun.")]
    public Transform grappleGunBox;
    [Tooltip("Sarı kutu: paraşüt.")]
    public Transform parachuteBox;
    [Tooltip("Kancayla tutunulabilen büyük parçalar.")]
    public List<Transform> grabPieces = new List<Transform>();
    [Tooltip("Düşerken dönen görseller.")]
    public List<Transform> tumblingPieces = new List<Transform>();
    [Tooltip("Oyuncunun üstündeki açık paraşüt. Paraşüt açılana kadar kapalı kalır.")]
    public GameObject parachuteCanopy;

    [Header("Effects (boş bırakılabilir)")]
    [Tooltip("Oyuncunun altından geçen bulutlar.")]
    public ParticleSystem clouds;
    [Tooltip("Oyuncunun yanından geçen rüzgar çizgileri.")]
    public ParticleSystem windLines;
    [Tooltip("Oyuncuyu gökyüzünde arayan projektörler.")]
    public List<SearchlightSeeker> searchlights = new List<SearchlightSeeker>();
    [Tooltip("Projektör oyuncuyu yakalayınca onu aydınlatan ışık.")]
    public Light caughtLight;
    public float caughtIntensity = 40f;
    [Tooltip("Bir projektör oyuncuyu bu kadar süre aydınlatırsa yakalamış olur; o andan sonra hepsi inene kadar üstünde kalır (saniye).")]
    public float catchTime = 0.5f;
    [Tooltip("Atladıktan sonra projektörlerin yakalayamadığı süre (saniye).")]
    public float safeTime = 3f;
    [Tooltip("Yukarıdayken sis yoğunluğu. Küçük = yer daha uzaktan görünür. İnince normal sis geri gelir.")]
    public float skyFogDensity = 0.0022f;
    [Tooltip("Bu yükseklikten sonra sis tamamen seyrek (metre).")]
    public float skyFogHeight = 100f;

    [Header("Falling")]
    [Tooltip("Uçaktan bu kadar aşağı düşünce serbest düşüş başlar (metre).")]
    public float leavePlaneDrop = 1.5f;
    [Tooltip("Shift'e basmadan düşme hızı (metre/saniye).")]
    public float slowFallSpeed = 14f;
    [Tooltip("Shift basılıyken düşme hızı (metre/saniye).")]
    public float fastFallSpeed = 32f;
    [Tooltip("Enkazın düşme hızı. Yavaş ile hızlı arasında olmalı ki Shift ile yetişilsin, bırakınca o yetişsin.")]
    public float rubbleFallSpeed = 20f;
    [Tooltip("Düşme hızının ne kadar çabuk değiştiği.")]
    public float fallAcceleration = 45f;
    [Tooltip("WASD ile havada yana kayma hızı (metre/saniye).")]
    public float steerSpeed = 16f;
    [Tooltip("Yana kaymanın ne kadar çabuk hızlandığı.")]
    public float steerAcceleration = 50f;
    [Tooltip("WASD bırakılınca ne kadar çabuk durduğu. Büyük = hemen durur.")]
    public float steerStop = 35f;
    [Tooltip("Yana kayarken vücudun yatma açısı.")]
    public float steerLean = 35f;
    [Tooltip("WASD ile enkazın ortasından en fazla kaç metre uzağa kayılabilir. Sarı kutu bunun dışında: oraya kancayla gidilir.")]
    public float steerRadius = 30f;
    [Tooltip("Uzaktaki bir parçayı bırakınca oradan en fazla kaç metre daha dışarı kayılabilir.")]
    public float steerExtra = 15f;
    [Tooltip("Parçayı bırakınca düşme hızının yumuşakça değiştiği süre (saniye). Büyük = daha yumuşak bırakma.")]
    public float letGoTime = 1f;
    [Tooltip("Paraşütsüz bu kadar alçalınca (iniş noktasından metre) uçağa geri dönülür.")]
    public float tooLowHeight = 130f;

    [Header("Picking up and grappling")]
    [Tooltip("Kutular en fazla kaç metreden E ile alınır.")]
    public float pickUpRange = 6f;
    [Tooltip("Havada kancanın menzili (metre).")]
    public float grappleRange = 30f;
    [Tooltip("Ekranın ortasından en fazla bu kadar derece uzaktaki parça hedef olur.")]
    public float aimAngle = 14f;
    [Tooltip("Kancayla çekilme hızı (metre/saniye).")]
    public float pullSpeed = 32f;
    [Tooltip("Parçaya tutununca aradaki mesafe (metre).")]
    public float holdDistance = 2f;

    [Header("Parachute")]
    [Tooltip("Paraşüt açılınca iniş noktasından ne kadar yukarıda olunduğu (metre).")]
    public float parachuteHeight = 110f;
    public float parachuteFallSpeed = 8f;
    [Tooltip("Paraşütle inerken Shift basılıyken düşme hızı.")]
    public float parachuteFastSpeed = 14f;
    [Tooltip("Paraşütle iniş noktasından en fazla kaç metre uzağa kayılabilir.")]
    public float parachuteRadius = 12f;
    [Tooltip("Paraşütle WASD ile yana kayma hızı (metre/saniye).")]
    public float parachuteSteerSpeed = 8f;

    [Header("Body")]
    [Tooltip("Ayaktan vücudun ortasına yükseklik (metre).")]
    public float bodyMiddle = 0.8f;
    [Tooltip("Yavaş düşerken öne yatma açısı. 90 = yüzüstü.")]
    public float slowBodyAngle = 80f;
    [Tooltip("Shift ile dalarken öne yatma açısı. 90'dan büyük = baş aşağı.")]
    public float fastBodyAngle = 125f;
    [Tooltip("Vücudun dönme hızı. Büyük = hızlı.")]
    public float bodyTurnSpeed = 5f;
    [Tooltip("Parçaların dönme hızı (derece/saniye).")]
    public float tumbleSpeed = 40f;

    [Header("Camera")]
    public float cameraDistance = 5f;
    [Tooltip("Atlayınca kameranın aşağı bakma açısı.")]
    public float cameraPitch = 62f;
    [Tooltip("Paraşüt açılınca kameranın aşağı bakma açısı.")]
    public float parachutePitch = 22f;
    [Tooltip("Kameranın kendiliğinden döndüğü süre (saniye). Sonra fare serbest.")]
    public float cameraTurnTime = 1.2f;
    [Tooltip("Yavaş düşerken sarsıntı. 1 = tam.")]
    public float slowShake = 0.35f;
    [Tooltip("Shift ile dalarken sarsıntı. 1 = tam.")]
    public float fastShake = 1f;
    [Tooltip("Shift ile dalarken görüş açısına eklenen derece.")]
    public float fastFieldOfView = 14f;

    [Header("Texts")]
    public string rampObjective = "OPEN THE RAMP";
    public string rampPrompt = "E to open the ramp";
    public string planeObjective = "JUMP OUT OF THE PLANE";
    public string gunObjective = "FIND THE GRAPPLE GUN";
    public string parachuteObjective = "GRAPPLE TO THE PARACHUTE";
    public string gunPrompt = "E to take the grapple gun";
    public string parachutePrompt = "E to open the parachute";
    public string grabPrompt = "E to grapple";
    public string holdHint = "Look at the next piece    WASD / Space to let go";
    public string caughtWord = "SPOTTED!";
    public string tooLowWord = "TOO LOW!";
    public string landWord = "THUD!";
    public int objectiveFontSize = 26;
    public Color gunColor = new Color(0.75f, 0.2f, 1f, 1f);
    public Color parachuteColor = new Color(1f, 0.85f, 0.1f, 1f);
    [Tooltip("Ekranın karardığı süre (saniye).")]
    public float fadeTime = 0.4f;

    [Header("State (oyun sırasında izlemek için)")]
    public SkydiveState state = SkydiveState.OnPlane;
    public float fallSpeed;
    [Tooltip("İniş noktasından yükseklik (metre).")]
    public float height;
    public Transform target;
    [Tooltip("Açıksa projektörler oyuncuyu yakaladı; inene kadar bırakmazlar.")]
    public bool isCaught;

    private Transform body;
    private Vector3 planePosition;
    private Quaternion planeRotation;
    private Vector3 normalScale;
    private Vector3 middle;
    private Vector3 steerVelocity;
    private float bodyYaw;
    private Transform heldPiece;
    private Vector3 holdSide;
    private float cameraTurnLeft;
    private float cameraTurnPitch;
    private float fade;
    private float litTime;
    private float safeTimeLeft;
    private float currentRadius;
    private float letGoTimer;
    private bool steerReleased;

    // Camera settings of the normal game, put back after the landing.
    private Vector3 normalOffset;
    private float normalDistance;
    private float normalMaxPitch;
    private LayerMask normalCollision;
    private float normalFog;

    private GUIStyle textStyle;

    private void Start()
    {
        if (player == null || controller == null || interaction == null || cameraRig == null || viewCamera == null
            || landingPoint == null || rubbleRoot == null || grappleGunBox == null || parachuteBox == null)
        {
            Debug.LogWarning("SkydiveIntro: References ve Places altındaki alanlar Inspector'dan atanmalı. Açılış çalışmaz.", this);
            enabled = false;
            return;
        }

        if (planeRamp == null) Debug.LogWarning("SkydiveIntro: Plane Ramp boş, uçağın kapağı açılmaz.", this);

        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        body = player.transform;
        planePosition = body.position;
        planeRotation = body.rotation;
        normalScale = body.localScale;
        normalOffset = cameraRig.targetOffset;
        normalDistance = cameraRig.maxDistance;
        normalMaxPitch = cameraRig.maxPitch;
        normalCollision = cameraRig.collisionLayers;
        normalFog = RenderSettings.fogDensity;

        if (parachuteCanopy != null) parachuteCanopy.SetActive(false);
        rubbleRoot.gameObject.SetActive(false);
        interaction.hasGrappleGun = false;
        SetSearchlights(false); // they sweep the ground until he jumps

        if (skipIntro)
        {
            middle = landingPoint.position + Vector3.up * bodyMiddle;
            bodyYaw = landingPoint.eulerAngles.y;
            interaction.hasGrappleGun = true;
            cameraRig.TurnTowards(bodyYaw, 10f, 360f);
            Land();
        }
    }

    private void Update()
    {
        height = body.position.y - landingPoint.position.y;

        // Thin fog high up, the level's own fog near the ground.
        if (state != SkydiveState.Landed) RenderSettings.fogDensity = Mathf.Lerp(normalFog, skyFogDensity, Mathf.InverseLerp(20f, skyFogHeight, height));

        bool fading = state == SkydiveState.OpeningParachute || state == SkydiveState.Restarting;
        fade = Mathf.MoveTowards(fade, fading ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime));

        if (state == SkydiveState.OnPlane)
        {
            MoveEffects(body.position);
            if (CanOpenRamp() && Keyboard.current != null && Keyboard.current[interaction.interactKey].wasPressedThisFrame) planeRamp.Open();
            if (body.position.y < planePosition.y - leavePlaneDrop) StartFalling();
            return;
        }
        if (state == SkydiveState.Landed)
        {
            // Nothing left to do once the last fade is gone.
            if (fade <= 0f) enabled = false;
            return;
        }

        bool fast = player.sprintAction.action.IsPressed();
        if (state == SkydiveState.Parachute)
        {
            UpdateParachute(fast);
            return;
        }

        MoveRubble();
        UpdateFall(fast);

        if (state == SkydiveState.OpeningParachute)
        {
            if (fade >= 1f) StartParachute();
        }
        else if (state == SkydiveState.Restarting)
        {
            if (fade >= 1f) BackToPlane();
        }
        else
        {
            UpdateActions();
            if (state != SkydiveState.OpeningParachute && height < tooLowHeight)
            {
                Say(tooLowWord);
                LetGo();
                state = SkydiveState.Restarting;
            }
        }
    }

    private bool CanOpenRamp()
    {
        if (planeRamp == null || planeRamp.isOpen || planeRamp.isOpening) return false;
        return Vector3.Distance(body.position, planeRamp.ramp.position) <= rampRange;
    }

    // ---------- Falling ----------

    private void StartFalling()
    {
        state = SkydiveState.Falling;
        SetSearchlights(true);
        player.canMove = false;
        player.isSkydiving = true;
        interaction.enabled = false;
        controller.enabled = false;
        body.localScale = normalScale;

        middle = body.position + Vector3.up * bodyMiddle;
        bodyYaw = body.eulerAngles.y;
        fallSpeed = slowFallSpeed * 0.5f;
        steerVelocity = Vector3.zero;
        safeTimeLeft = safeTime;
        currentRadius = steerRadius;
        letGoTimer = letGoTime;

        // Turned toward the view, so the purple box falls in front of the player.
        rubbleRoot.SetPositionAndRotation(middle, Quaternion.Euler(0f, cameraRig.transform.eulerAngles.y, 0f));
        rubbleRoot.gameObject.SetActive(true);
        grappleGunBox.gameObject.SetActive(!interaction.hasGrappleGun);
        parachuteBox.gameObject.SetActive(true);
        if (windLines != null) windLines.Play();

        cameraRig.maxDistance = cameraDistance;
        cameraRig.maxPitch = 88f;
        cameraRig.collisionLayers = 0; // nothing to bump into in the air
        cameraRig.followExactly = true; // the body turns around its middle; a late camera would jump with every turn
        TurnCamera(cameraPitch);
    }

    private void MoveRubble()
    {
        rubbleRoot.position += Vector3.down * (rubbleFallSpeed * Time.deltaTime);
        for (int i = 0; i < tumblingPieces.Count; i++)
        {
            if (tumblingPieces[i] == null) continue;
            // Every piece turns around its own direction and at its own speed.
            Vector3 axis = new Vector3(Mathf.Sin(i * 1.7f), Mathf.Cos(i * 2.3f), Mathf.Sin(i * 3.1f + 1f));
            tumblingPieces[i].Rotate(axis, tumbleSpeed * (0.5f + (i % 5) * 0.25f) * Time.deltaTime, Space.World);
        }
    }

    private void UpdateFall(bool fast)
    {
        float dt = Time.deltaTime;
        bool holding = heldPiece != null;
        bool diving = fast && !holding;
        Vector3 steer = Vector3.zero;

        if (holding)
        {
            // Fall with the piece; the rope pulls the player to his place next to it.
            fallSpeed = rubbleFallSpeed;
            steerVelocity = Vector3.zero;
            Vector3 place = heldPiece.position + holdSide * holdDistance;
            middle = Vector3.MoveTowards(middle + Vector3.down * (rubbleFallSpeed * dt), place, pullSpeed * dt);
            if (state == SkydiveState.Pulling && Vector3.Distance(middle, place) < 0.1f) state = SkydiveState.Holding;
        }
        else
        {
            // Right after letting go he still falls like the piece did, then the speed changes softly.
            letGoTimer += dt;
            float soft = letGoTime > 0f ? Mathf.Clamp01(letGoTimer / letGoTime) : 1f;
            fallSpeed = Mathf.MoveTowards(fallSpeed, fast ? fastFallSpeed : slowFallSpeed, fallAcceleration * soft * soft * dt);

            Vector2 input = player.GetMoveInput();
            float cameraYaw = cameraRig.transform.eulerAngles.y;
            steer = Quaternion.Euler(0f, cameraYaw, 0f) * new Vector3(input.x, 0f, input.y);
            float change = steer.sqrMagnitude > 0.01f ? steerAcceleration : steerStop;
            steerVelocity = Vector3.MoveTowards(steerVelocity, steer * steerSpeed, change * dt);
            bodyYaw = Mathf.LerpAngle(bodyYaw, cameraYaw, 1f - Mathf.Exp(-bodyTurnSpeed * dt));

            Vector3 fromCenter = middle - rubbleRoot.position;
            fromCenter.y = 0f;
            // At the edge only the outward part of the steering stops. Nothing ever pushes the player back.
            Vector3 outward = fromCenter.normalized;
            float outwardSpeed = Vector3.Dot(steerVelocity, outward);
            if (fromCenter.magnitude > currentRadius && outwardSpeed > 0f) steerVelocity -= outward * outwardSpeed;

            middle += (steerVelocity + Vector3.down * fallSpeed) * dt;
        }

        // Belly down with a lean into the steering direction; head first while diving.
        float lean = Vector3.Dot(steer, Quaternion.Euler(0f, bodyYaw, 0f) * Vector3.right);
        Quaternion wanted = Quaternion.Euler(diving ? fastBodyAngle : slowBodyAngle, bodyYaw, 0f);
        wanted = Quaternion.AngleAxis(-lean * steerLean, Quaternion.Euler(0f, bodyYaw, 0f) * Vector3.forward) * wanted;
        SetBody(Quaternion.Slerp(body.rotation, wanted, 1f - Mathf.Exp(-bodyTurnSpeed * dt)));

        // Shake and wide view grow with the falling speed.
        float speed = Mathf.InverseLerp(slowFallSpeed, fastFallSpeed, fallSpeed);
        cameraRig.shakeAmount = Mathf.Lerp(slowShake, fastShake, speed);
        cameraRig.extraFieldOfView = fastFieldOfView * speed;
        UpdateCameraTurn();
        UpdateRope();
        MoveEffects(middle);
    }

    // Turns the body around its middle, so it does not swing around the feet.
    private void SetBody(Quaternion rotation)
    {
        body.SetPositionAndRotation(middle - rotation * Vector3.up * bodyMiddle, rotation);
        cameraRig.targetOffset = middle - body.position + Vector3.up * 0.6f;
    }

    // ---------- Boxes and grappling ----------

    private void UpdateActions()
    {
        target = FindTarget();
        bool pressed = Keyboard.current != null && Keyboard.current[interaction.interactKey].wasPressedThisFrame;

        if (pressed && target != null)
        {
            if (CanPickUp(target))
            {
                if (target == grappleGunBox) TakeGrappleGun();
                else OpenParachute();
            }
            else
            {
                Grapple(target);
            }
            return;
        }

        // WASD lets go only after the keys were released once, so keys held during the pull do not drop the player.
        bool steering = player.GetMoveInput().sqrMagnitude > 0.25f;
        if (!steering) steerReleased = true;
        bool letGo = player.JumpPressed() || (steering && steerReleased && state == SkydiveState.Holding);
        if (heldPiece != null && letGo) LetGo();
    }

    private bool CanPickUp(Transform box)
    {
        bool isBox = box == grappleGunBox || box == parachuteBox;
        return isBox && Vector3.Distance(middle, box.position) <= pickUpRange;
    }

    private Transform FindTarget()
    {
        // A box within reach always wins.
        if (!interaction.hasGrappleGun) return CanPickUp(grappleGunBox) ? grappleGunBox : null;
        if (CanPickUp(parachuteBox)) return parachuteBox;

        // Otherwise the piece closest to the middle of the screen.
        Transform best = null;
        float bestAngle = aimAngle;
        CheckAim(parachuteBox, ref best, ref bestAngle);
        foreach (Transform piece in grabPieces) CheckAim(piece, ref best, ref bestAngle);
        return best;
    }

    private void CheckAim(Transform piece, ref Transform best, ref float bestAngle)
    {
        if (piece == null || piece == heldPiece) return;
        if (Vector3.Distance(middle, piece.position) > grappleRange) return;

        float angle = Vector3.Angle(viewCamera.transform.forward, piece.position - viewCamera.transform.position);
        if (angle >= bestAngle) return;
        best = piece;
        bestAngle = angle;
    }

    private void TakeGrappleGun()
    {
        interaction.hasGrappleGun = true;
        grappleGunBox.gameObject.SetActive(false);
        Say("GOT IT!");
    }

    private void Grapple(Transform piece)
    {
        heldPiece = piece;
        holdSide = (middle - piece.position).normalized;
        steerReleased = false;
        state = SkydiveState.Pulling;
        Say(interaction.grappleWord);
    }

    private void LetGo()
    {
        heldPiece = null;
        state = SkydiveState.Falling;
        letGoTimer = 0f;

        // A piece far from the middle: he may stay out there and steer around it.
        Vector3 fromCenter = middle - rubbleRoot.position;
        fromCenter.y = 0f;
        currentRadius = Mathf.Max(steerRadius, fromCenter.magnitude + steerExtra);
    }

    private void UpdateRope()
    {
        if (rope == null) return;

        rope.enabled = heldPiece != null;
        if (heldPiece == null) return;

        rope.useWorldSpace = true;
        rope.positionCount = 2;
        rope.startWidth = interaction.ropeWidth;
        rope.endWidth = interaction.ropeWidth;
        rope.SetPosition(0, middle);
        rope.SetPosition(1, heldPiece.position);
    }

    // ---------- Parachute, landing, restart ----------

    private void OpenParachute()
    {
        state = SkydiveState.OpeningParachute;
        target = null;
        player.isSkydiving = false;
        Say("FWOOMP!");
    }

    private void StartParachute()
    {
        state = SkydiveState.Parachute;
        heldPiece = null;
        UpdateRope();
        rubbleRoot.gameObject.SetActive(false);
        if (parachuteCanopy != null) parachuteCanopy.SetActive(true);
        if (windLines != null) windLines.Stop();
        if (clouds != null) clouds.Stop();

        middle = landingPoint.position + Vector3.up * (parachuteHeight + bodyMiddle);
        bodyYaw = landingPoint.eulerAngles.y;
        steerVelocity = Vector3.zero;
        fallSpeed = parachuteFallSpeed;
        cameraRig.extraFieldOfView = 0f;
        cameraRig.maxDistance = cameraDistance * 1.6f;
        cameraRig.TurnTowards(bodyYaw, parachutePitch, 360f);
        cameraTurnLeft = 0f;
    }

    private void UpdateParachute(bool fast)
    {
        float dt = Time.deltaTime;
        fallSpeed = Mathf.MoveTowards(fallSpeed, fast ? parachuteFastSpeed : parachuteFallSpeed, fallAcceleration * dt);

        Vector2 input = player.GetMoveInput();
        float cameraYaw = cameraRig.transform.eulerAngles.y;
        Vector3 steer = Quaternion.Euler(0f, cameraYaw, 0f) * new Vector3(input.x, 0f, input.y);
        steerVelocity = Vector3.MoveTowards(steerVelocity, steer * parachuteSteerSpeed, steerAcceleration * 0.4f * dt);
        middle += (steerVelocity + Vector3.down * fallSpeed) * dt;

        // Stay above the landing place.
        Vector3 center = landingPoint.position;
        Vector3 side = Vector3.ClampMagnitude(new Vector3(middle.x - center.x, 0f, middle.z - center.z), parachuteRadius);
        middle = new Vector3(center.x + side.x, middle.y, center.z + side.z);

        bodyYaw = Mathf.LerpAngle(bodyYaw, cameraYaw, 1f - Mathf.Exp(-2f * dt));
        Quaternion swing = Quaternion.Euler(Mathf.Sin(Time.time * 1.3f) * 4f, bodyYaw, Mathf.Sin(Time.time * 0.9f) * 5f);
        SetBody(Quaternion.Slerp(body.rotation, swing, 1f - Mathf.Exp(-bodyTurnSpeed * dt)));

        cameraRig.shakeAmount = fast ? slowShake : slowShake * 0.4f;
        UpdateCaught();

        // The ground (terrain or anything on it) right below the feet.
        float feet = middle.y - bodyMiddle;
        RaycastHit hit;
        bool ground = Physics.Raycast(new Vector3(middle.x, middle.y + 1f, middle.z), Vector3.down, out hit, bodyMiddle + 1.2f + fallSpeed * dt, ~0, QueryTriggerInteraction.Ignore);
        if (ground && !hit.transform.IsChildOf(body))
        {
            middle.y = hit.point.y + bodyMiddle;
            Land();
        }
        else if (feet < center.y - 20f)
        {
            // There was no ground to touch: put him on the landing point instead of falling forever.
            middle = center + Vector3.up * bodyMiddle;
            Land();
        }
    }

    private void Land()
    {
        state = SkydiveState.Landed;
        RenderSettings.fogDensity = normalFog;
        player.isSkydiving = false;
        if (parachuteCanopy != null) parachuteCanopy.SetActive(false);
        if (clouds != null) clouds.Stop();
        if (windLines != null) windLines.Stop();
        if (caughtLight != null) caughtLight.enabled = false;
        SetSearchlights(false);

        body.SetPositionAndRotation(middle - Vector3.up * (bodyMiddle - 0.05f), Quaternion.Euler(0f, bodyYaw, 0f));
        RestoreCamera();
        controller.enabled = true;
        player.canMove = true;
        interaction.enabled = true;
        Say(landWord);
    }

    private void BackToPlane()
    {
        state = SkydiveState.OnPlane;
        target = null;
        SetSearchlights(false); // they lose him and sweep the ground again
        player.isSkydiving = false;
        rubbleRoot.gameObject.SetActive(false);
        if (windLines != null) windLines.Stop();
        if (caughtLight != null) caughtLight.enabled = false;
        UpdateRope();

        body.SetPositionAndRotation(planePosition, planeRotation);
        RestoreCamera();
        cameraRig.TurnTowards(planeRotation.eulerAngles.y, 12f, 360f);
        controller.enabled = true;
        player.canMove = true;
        interaction.enabled = true;
    }

    // ---------- Camera and effects ----------

    private void TurnCamera(float pitch)
    {
        cameraTurnPitch = pitch;
        cameraTurnLeft = cameraTurnTime;
    }

    private void UpdateCameraTurn()
    {
        if (cameraTurnLeft <= 0f) return;

        cameraTurnLeft -= Time.deltaTime;
        cameraRig.TurnTowards(cameraRig.transform.eulerAngles.y, cameraTurnPitch, 90f * Time.deltaTime);
    }

    private void RestoreCamera()
    {
        cameraRig.targetOffset = normalOffset;
        cameraRig.maxDistance = normalDistance;
        cameraRig.maxPitch = normalMaxPitch;
        cameraRig.collisionLayers = normalCollision;
        cameraRig.shakeAmount = 0f;
        cameraRig.extraFieldOfView = 0f;
        cameraRig.followExactly = false;
    }

    private void SetSearchlights(bool sky)
    {
        isCaught = false;
        litTime = 0f;
        foreach (SearchlightSeeker searchlight in searchlights)
        {
            if (searchlight != null) searchlight.SetSearchSky(sky);
        }
    }

    // The clouds and wind lines are made in a box around this object; made particles stay in the world and pass by.
    private void MoveEffects(Vector3 position)
    {
        if (clouds != null) clouds.transform.position = position;
        if (windLines != null) windLines.transform.position = position;
        UpdateCaught();
    }

    private void UpdateCaught()
    {
        float caught = 0f;
        foreach (SearchlightSeeker searchlight in searchlights)
        {
            if (searchlight != null) caught = Mathf.Max(caught, searchlight.onTarget);
        }

        // One light held on him long enough: all of them stay on him until he lands.
        safeTimeLeft -= Time.deltaTime;
        bool safe = state == SkydiveState.OnPlane || safeTimeLeft > 0f;
        litTime = caught > 0.5f && !safe ? litTime + Time.deltaTime : 0f;
        if (!isCaught && litTime >= catchTime)
        {
            isCaught = true;
            foreach (SearchlightSeeker searchlight in searchlights)
            {
                if (searchlight != null) searchlight.locked = true;
            }
            Say(caughtWord);
        }

        if (caughtLight == null) return;
        caughtLight.enabled = caught > 0.01f;
        caughtLight.intensity = caughtIntensity * caught;
        caughtLight.transform.position = body.position + Vector3.down * 3f;
    }

    private void Say(string word)
    {
        if (comicWords != null) comicWords.Show(word, body.position + Vector3.up * 1.5f);
    }

    // ---------- Texts on the screen ----------

    private void OnGUI()
    {
        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label);
            textStyle.alignment = TextAnchor.MiddleCenter;
            textStyle.fontStyle = FontStyle.Bold;
        }

        bool falling = state == SkydiveState.Falling || state == SkydiveState.Pulling || state == SkydiveState.Holding;
        if (state == SkydiveState.OnPlane)
        {
            bool closed = planeRamp != null && !planeRamp.isOpen;
            DrawObjective(closed ? rampObjective : planeObjective, Color.white);
            if (CanOpenRamp()) DrawText(new Rect(0f, Screen.height * 0.5f + 30f, Screen.width, 50f), rampPrompt, interaction.promptFontSize, Color.white);
        }
        if (falling)
        {
            bool hasGun = interaction.hasGrappleGun;
            DrawObjective(hasGun ? parachuteObjective : gunObjective, hasGun ? parachuteColor : gunColor);
            DrawMarker(hasGun ? parachuteBox : grappleGunBox, hasGun ? parachuteColor : gunColor);

            string text = "";
            if (target != null && CanPickUp(target)) text = target == grappleGunBox ? gunPrompt : parachutePrompt;
            else if (target != null) text = grabPrompt;
            else if (state == SkydiveState.Holding) text = holdHint;
            interaction.DrawCrosshair(target != null, text);
        }

        if (fade > 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }

    private void DrawObjective(string text, Color color)
    {
        string line = state == SkydiveState.OnPlane ? text : text + "    " + Mathf.Max(0, Mathf.RoundToInt(height)) + " m";
        DrawText(new Rect(0f, 40f, Screen.width, objectiveFontSize * 2f), line, objectiveFontSize, color);
    }

    // A small square with the distance on the box we are looking for; it stays at the screen edge when the box is out of view.
    private void DrawMarker(Transform box, Color color)
    {
        Vector3 screen = viewCamera.WorldToScreenPoint(box.position);
        if (screen.z < 0f)
        {
            screen.x = Screen.width - screen.x;
            screen.y = 0f;
        }
        float x = Mathf.Clamp(screen.x, 60f, Screen.width - 60f);
        float y = Mathf.Clamp(Screen.height - screen.y, 100f, Screen.height - 60f);

        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(x - 8f, y - 8f, 16f, 16f), Texture2D.whiteTexture);
        GUI.color = color;
        GUI.DrawTexture(new Rect(x - 6f, y - 6f, 12f, 12f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        DrawText(new Rect(x - 60f, y + 8f, 120f, 26f), Mathf.RoundToInt(Vector3.Distance(middle, box.position)) + " m", 16, color);
    }

    private void DrawText(Rect rect, string text, int size, Color color)
    {
        textStyle.fontSize = size;
        textStyle.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, textStyle);
        textStyle.normal.textColor = color;
        GUI.Label(rect, text, textStyle);
    }
}
