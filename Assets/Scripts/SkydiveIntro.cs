using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum SkydiveState
{
    PlaneOpening,
    OnPlane,
    Sliding,
    Falling,
    Pulling,
    Holding,
    OpeningParachute,
    Parachute,
    Restarting,
    Landed,
    LandingBriefing,
    RockComing,
    Towed
}

/// <summary>
/// The opening of the level. The plane is on fire and its ramp opens. The player climbs up the tilted floor to his gear;
/// just before he reaches it the plane blows up and he slides out together with the gear. Then he falls with the rubble:
/// Shift falls faster (to catch up with things below), releasing it slows down. First the grappling gun (E),
/// then grapple from piece to piece to the yellow box (parachute, E), then glide down to the landing point.
/// Between the gun and the parachute rocks and a wall of rubble come at him; he has to hook something in time, and the last
/// piece tows him to the parachute (RockEscape).
/// Burning debris shoots at him on the way (DebrisStorm). Too low without a parachute, or no health left: the fall starts again. Every reference is assigned in the Inspector.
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
    [Tooltip("Sahnedeki GameAudio objesi. Boşsa bu bölümde ses çalmaz.")]
    public GameAudio sounds;
    [Tooltip("Bond ölünce açılan ekran. Boşsa düşüş kendiliğinden baştan başlar.")]
    public DeathScreen deathScreen;
    [Tooltip("Sahnedeki BriefingScreen objesi. Boşsa M'in brief'leri oynamaz.")]
    public BriefingScreen briefingScreen;
    [Tooltip("Düşerken üstüne gelen yanan enkaz. Boşsa enkaz gelmez.")]
    public DebrisStorm debrisStorm;
    [Tooltip("Kanca silahından sonra üstüne gelen kayalar ve paraşüte çekilme. Boşsa oynamaz.")]
    public RockEscape rockEscape;
    [Tooltip("Player'daki Player Health. Can biterse düşüş baştan başlar.")]
    public PlayerHealth health;

    [Header("Places (Inspector'dan ata)")]
    [Tooltip("Yanan uçak. Boşsa patlama olmaz, oyuncu kapaktan atlayınca düşüş başlar.")]
    public PlaneCrash planeCrash;
    [Tooltip("Oyuncunun paraşütle ineceği yer. Paraşüt açılınca bunun üstünde belirir.")]
    public Transform landingPoint;
    [Tooltip("Oyuncuyla birlikte düşen her şeyin ana objesi. Atlayınca oyuncunun yanında açılır.")]
    public Transform rubbleRoot;
    [Tooltip("Havadaki grappling gun (eskiden mor kutuydu). E ile alınır.")]
    public Transform grappleGunBox;
    [Tooltip("Sarı kutu: paraşüt.")]
    public Transform parachuteBox;
    [Tooltip("Kancayla tutunulabilen büyük parçalar.")]
    public List<Transform> grabPieces = new List<Transform>();
    [Tooltip("Hep oyuncunun etrafında kalan enkaz (tutunulan parçalar ve küçükler). Uzaklaşan parça karşı taraftan geri gelir, yani enkaz hiç bitmez.")]
    public List<Transform> endlessPieces = new List<Transform>();
    [Tooltip("Endless Pieces listesindeki parçaların Renderer'ları, aynı sırayla. Bond bunlara çarpınca canı azalır. Boşsa çarpmaz.")]
    public List<Renderer> endlessShapes = new List<Renderer>();
    [Tooltip("Endless Pieces'in oyuncunun etrafında doldurduğu kutunun kenarı (metre). Küçük = daha sık enkaz.")]
    public float endlessSize = 200f;
    [Tooltip("Düşerken dönen görseller.")]
    public List<Transform> tumblingPieces = new List<Transform>();
    [Tooltip("Oyuncunun üstündeki açık paraşüt. Paraşüt açılana kadar kapalı kalır.")]
    public GameObject parachuteCanopy;

    [Header("Effects (boş bırakılabilir)")]
    [Tooltip("Oyuncunun altından geçen bulutlar.")]
    public ParticleSystem clouds;
    [Tooltip("Oyuncunun yanından geçen rüzgar çizgileri.")]
    public ParticleSystem windLines;
    [Tooltip("Gökyüzünü tarayan projektörler. Sadece atmosfer, oyuncuyu yakalamazlar.")]
    public List<SearchlightSeeker> searchlights = new List<SearchlightSeeker>();
    [Tooltip("Yukarıdayken sis yoğunluğu. Küçük = yer daha uzaktan görünür. İnince normal sis geri gelir.")]
    public float skyFogDensity = 0.0022f;
    [Tooltip("Bu yükseklikten sonra sis tamamen seyrek (metre).")]
    public float skyFogHeight = 100f;

    [Tooltip("Bu yüksekliğin altında yeni bulut oluşmaz, ormanın içinde kalmasınlar diye (iniş noktasından metre).")]
    public float cloudStopHeight = 400f;

    [Header("Burning plane")]
    [Tooltip("Oyun başlayınca kameranın açılan kapağa baktığı süre (saniye).")]
    public float doorLookTime = 2.6f;
    [Tooltip("Sonra kameranın eşyalara döndüğü süre (saniye). Bundan sonra oyuncu yürüyebilir.")]
    public float gearLookTime = 1.4f;
    [Tooltip("Uçaktaki sarsıntı. 1 = tam. Eşyalara yaklaştıkça tama çıkar.")]
    public float planeShake = 0.6f;
    [Tooltip("Oyuncu eşyalara bu kadar yaklaşınca uçak patlar (metre).")]
    public float explodeRange = 3f;
    [Tooltip("Patlayınca kaymanın ilk hızı (metre/saniye).")]
    public float slideStartSpeed = 3f;
    [Tooltip("Kayarken hızlanma.")]
    public float slideAcceleration = 13f;
    [Tooltip("Patlama yüzüne gelince oynayan klibin süresi (Zombie Death, saniye). Bitince Bond dalışa geçer.")]
    public float blastClipTime = 2.9f;
    [Tooltip("O klip bitince Shift'e basmadan daldığı süre (saniye). Sonra kontrol oyuncuda.")]
    public float blastDiveTime = 1.5f;
    [Tooltip("Uçaktan çıkınca kutuların enkazdaki yerlerine dağılma süresi (saniye). Bu sırada alınamazlar.")]
    public float gearSpreadTime = 3f;
    [Tooltip("Kapaktan erken atlayıp bu kadar alçalınca uçak patlar ve düşüş başlar (metre).")]
    public float leavePlaneDrop = 7f;

    [Header("Falling")]
    [Tooltip("Etrafta düşen enkazın normal hızı (metre/saniye).")]
    public float slowFallSpeed = 14f;
    [Tooltip("Shift'e basmadan Bond'un düşme hızı (metre/saniye). Slow Fall Speed'den küçük olunca enkaz ondan hızlı düşer.")]
    public float noShiftFallSpeed = 8f;
    [Tooltip("Shift basılıyken düşme hızı (metre/saniye).")]
    public float fastFallSpeed = 32f;
    [Tooltip("Aranan kutu oyuncunun üstünde kalınca enkazın düşme hızı, geri yetişsin diye. Kutu aşağıdayken enkaz Slow Fall Speed ile düşer, yani kutu oyuncudan uzaklaşmaz.")]
    public float rubbleFallSpeed = 26f;
    [Tooltip("Düşme hızının ne kadar çabuk değiştiği.")]
    public float fallAcceleration = 45f;
    [Tooltip("WASD ile havada yana kayma hızı (metre/saniye).")]
    public float steerSpeed = 16f;
    [Tooltip("Yana kaymanın ne kadar çabuk hızlandığı.")]
    public float steerAcceleration = 50f;
    [Tooltip("WASD bırakılınca ne kadar çabuk durduğu. Büyük = hemen durur.")]
    public float steerStop = 35f;
    [Tooltip("Parçayı bırakınca düşme hızının yumuşakça değiştiği süre (saniye). Büyük = daha yumuşak bırakma.")]
    public float letGoTime = 1f;
    [Tooltip("Etrafta düşen sıradan parçalar Bond'un ortasına bu kadar yaklaşınca çarpar (metre). Hasarı: Debris Storm > Damage. Tuttuğu ve yeni bıraktığı parça çarpmaz.")]
    public float rubbleHitRadius = 0.9f;
    [Tooltip("Düşüş başlayınca parçaların çarpmadığı süre (saniye).")]
    public float rubbleSafeTime = 2f;

    [Header("Hit (çarpma hissi, 0 = kapalı)")]
    [Tooltip("Çarpınca her şeyin donduğu süre (saniye).")]
    public float hitFreezeTime = 0.06f;
    [Tooltip("Çarpınca kamera sarsıntısı.")]
    public float hitShakeStrength = 3f;
    [Tooltip("Çarpma sarsıntısının geçme süresi (saniye).")]
    public float hitShakeTime = 0.4f;
    [Tooltip("Bond'un geriye fırlama hızı (metre/saniye).")]
    public float knockSpeed = 18f;
    [Tooltip("Geriye fırlamanın süresi (saniye). Bitince kontrol tamamen geri gelir. 18 hız ile 0.35 saniye = yaklaşık 3 metre.")]
    public float knockTime = 0.35f;
    [Tooltip("Etrafta düşen parçanın çarpınca ileri fırlama hızı (metre/saniye).")]
    public float pieceKnockSpeed = 35f;
    [Tooltip("Fırlayan parçanın yavaşlayıp durma süresi (saniye).")]
    public float pieceKnockTime = 2f;
    [Tooltip("Space ile bırakınca Bond'un parçadan geriye sıçrama hızı (metre/saniye). 0 = sıçramaz.")]
    public float kickSpeed = 16f;
    [Tooltip("Sıçramanın süresi (saniye).")]
    public float kickTime = 0.5f;
    [Tooltip("Bond'un sıçradığı parçanın öbür yana itilme hızı (metre/saniye).")]
    public float pieceKickSpeed = 10f;

    [Tooltip("Shift'siz yavaş düşerken üstten gelen enkaz Bond'un en az bu kadar yanından geçer (metre). Küçük = daha çok çarpar.")]
    public float rubbleGrazeDistance = 5f;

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
    [Tooltip("Paraşütteyken Shift basılıyken öne itilme hızı (metre/saniye).")]
    public float parachutePushSpeed = 9f;
    [Tooltip("Paraşütteyken Shift basılıyken öne eğilme (derece).")]
    public float parachuteLean = 28f;

    [Header("Body")]
    [Tooltip("Ayaktan vücudun ortasına yükseklik (metre).")]
    public float bodyMiddle = 0.8f;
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
    public float cameraTurnTime = 1.4f;
    [Tooltip("Kameranın kendiliğinden dönme hızı (derece/saniye).")]
    public float cameraTurnSpeed = 150f;
    [Tooltip("Yavaş düşerken sarsıntı. 1 = tam.")]
    public float slowShake = 0.35f;
    [Tooltip("Shift ile dalarken sarsıntı. 1 = tam.")]
    public float fastShake = 1f;
    [Tooltip("Shift ile dalarken görüş açısına eklenen derece.")]
    public float fastFieldOfView = 14f;

    [Header("Texts")]
    [Tooltip("Uçaktayken en üstte yazan uyarı.")]
    public string planeWarning = "WE'RE GOING DOWN! GRAB YOUR GEAR AND JUMP!";
    public string firstBlastWord = "BOOM!";
    public string bigBlastWord = "KABOOM!";
    public string gunObjective = "FIND THE GRAPPLE GUN";
    public string parachuteObjective = "GRAPPLE TO THE PARACHUTE";
    public string gunPrompt = "E to take the grapple gun";
    public string parachutePrompt = "E to open the parachute";
    public string grabPrompt = "E to grapple";
    public string holdHint = "Look at the next piece    WASD / Space to let go";
    [Tooltip("Kamyon Bond'u çekerken yazar.")]
    public string towHint = "Space to let go";
    [Tooltip("Kamyon paraşütü geçip yere çakılırken yazar.")]
    public string plungeHint = "LET GO!  SPACE";
    [Tooltip("Kamyonu bırakmayıp yere çakılınca çıkan yazı.")]
    public string crashWord = "CRASH!";
    [Tooltip("Yere çakılınca oyunun donup karardığı süre (saniye). Sonra düşüş baştan başlar.")]
    public float crashTime = 1.2f;
    [Tooltip("Paraşüt kaçınca, Bond paraşütten bu kadar uzaklaşınca ekran kararır ve kamyonla son düşüş başlar (metre).")]
    public float missedDistance = 100f;
    [Tooltip("CrashSite altındaki SM_Vhc_OpelBlitz_01a. Bond kamyona bağlı kalırsa gizlenir ve düşen kamyon tam onun yerine çakılır; yoksa sahnede durur.")]
    public GameObject wreckTruck;
    [Tooltip("Çakıldıktan sonra ekran kararmadan önce kamyonun ve Bond'un göründüğü süre (saniye).")]
    public float crashShowTime = 2f;
    [Tooltip("Kamyonla son düşüşün yerdeki kamyona göre başladığı yükseklik (metre).")]
    public float plungeHeight = 300f;
    [Tooltip("Kamyonla son düşüşün dikliği (derece). 90 = dümdüz aşağı.")]
    [Range(20f, 85f)] public float plungeAngle = 55f;
    public string tooLowWord = "TOO LOW!";
    public string hitWord = "OUCH!";
    public string deadWord = "K.O.!";
    public string landWord = "THUD!";
    public int objectiveFontSize = 26;
    public Color gunColor = new Color(0.75f, 0.2f, 1f, 1f);
    public Color parachuteColor = new Color(1f, 0.85f, 0.1f, 1f);
    [Tooltip("Ekranın karardığı süre (saniye).")]
    public float fadeTime = 0.4f;

    [Header("State (oyun sırasında izlemek için)")]
    public SkydiveState state = SkydiveState.PlaneOpening;
    public float fallSpeed;
    [Tooltip("Açık: Shift basılı, hızlı dalıyor. Dalış klibi oynar.")]
    public bool isDiving;
    [Tooltip("Patlama klibinin kalan süresi (saniye).")]
    public float blastLeft;
    [Tooltip("Enkazın şu anki düşme hızı.")]
    public float rubbleSpeed;
    [Tooltip("İniş noktasından yükseklik (metre).")]
    public float height;
    public Transform target;

    private Transform body;
    private Vector3 planePosition;
    private Quaternion planeRotation;
    private Vector3 normalScale;
    private Vector3 middle;
    private Vector3 steerVelocity;
    private float bodyYaw;
    private Transform heldPiece;
    private Transform nextPiece;
    private List<Transform> safePieces = new List<Transform>();
    private Transform touchedPiece;
    private float freezeLeft;
    private float blastDiveLeft;
    private bool pressedInFreeze;
    private Vector3 knockDirection;
    private float knockLeft;
    private float knockLength = 1f; // seconds of this push
    private float knockPower;
    private float flyingPower;
    private Transform flyingPiece;
    private Vector3 flyingDirection;
    private float flyingLeft;
    private float rubbleSafeLeft;
    private float hookTimer;
    private Vector3 holdSide;
    private float cameraTurnLeft;
    private float cameraTurnPitch;
    private float fade;
    private float flash;
    private float openingTime;
    private float slideSpeed;
    private int slideStep;
    private int[] gearSteps;
    private float gearTime;
    private Vector3 gunHome;
    private Vector3 parachuteHome;
    private Vector3 gunStart;
    private Vector3 parachuteStart;
    private float hitShake;
    private float letGoTimer;
    private bool steerReleased;

    // Camera settings of the normal game, put back after the landing.
    private Vector3 normalOffset;
    private float normalDistance;
    private float normalMaxPitch;
    private LayerMask normalCollision;
    private float normalFog;

    private GUIStyle textStyle;

    // Hanging on the truck after the parachute was missed: first the screen turns black, then the last way down.
    private bool parachuteMissed;
    private bool towFades;
    private bool towPlunges;
    private float crashLeft;

    private void Start()
    {
        if (player == null || controller == null || interaction == null || cameraRig == null || viewCamera == null
            || landingPoint == null || rubbleRoot == null || grappleGunBox == null || parachuteBox == null)
        {
            Debug.LogWarning("SkydiveIntro: References ve Places altındaki alanlar Inspector'dan atanmalı. Açılış çalışmaz.", this);
            enabled = false;
            return;
        }

        if (sounds == null) Debug.LogWarning("SkydiveIntro: Sounds boş, açılışta ses çalmaz.", this);
        else sounds.section = skipIntro ? MusicSection.None : MusicSection.Plane;
        if (briefingScreen == null) Debug.LogWarning("SkydiveIntro: Briefing Screen boş, M'in brief'leri oynamaz.", this);
        if (debrisStorm == null) Debug.LogWarning("SkydiveIntro: Debris Storm boş, düşerken enkaz gelmez.", this);
        if (endlessShapes.Count != endlessPieces.Count) Debug.LogWarning("SkydiveIntro: Endless Shapes ile Endless Pieces aynı uzunlukta olmalı, eksik parçalar çarpmaz.", this);
        if (wreckTruck == null) Debug.LogWarning("SkydiveIntro: Wreck Truck boş, paraşüt kaçınca kamyon yere çakılmadan ölüm ekranı gelir.", this);
        if (rockEscape == null) Debug.LogWarning("SkydiveIntro: Rock Escape boş, düşerken kayalar gelmez.", this);
        if (health == null) Debug.LogWarning("SkydiveIntro: Health boş, can bitince düşüş baştan başlamaz.", this);
        if (planeCrash == null)
        {
            Debug.LogWarning("SkydiveIntro: Plane Crash boş, uçak patlamaz.", this);
            state = SkydiveState.OnPlane;
        }
        else
        {
            state = SkydiveState.PlaneOpening;
            player.canMove = false;
            interaction.enabled = false; // no crosshair over the briefing
            gearSteps = new int[planeCrash.gear.Count];
        }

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
        gunHome = grappleGunBox.localPosition;
        parachuteHome = parachuteBox.localPosition;
        gearTime = gearSpreadTime;

        if (parachuteCanopy != null) parachuteCanopy.SetActive(false);
        rubbleRoot.gameObject.SetActive(false);
        interaction.hasGrappleGun = false;
        SetSearchlights(false); // they sweep the ground until he jumps

        if (skipIntro)
        {
            if (planeCrash != null) planeCrash.gameObject.SetActive(false);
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

        bool fading = state == SkydiveState.OpeningParachute || state == SkydiveState.Restarting || towFades;
        fade = Mathf.MoveTowards(fade, fading ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime));

        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime / 0.5f);
        if (sounds != null) sounds.isQuickTime = state == SkydiveState.RockComing || (state == SkydiveState.Towed && rockEscape.step == RockStep.Aim);

        if (state == SkydiveState.PlaneOpening || state == SkydiveState.OnPlane)
        {
            UpdatePlane();
            return;
        }
        if (state == SkydiveState.Sliding)
        {
            UpdateSlide();
            return;
        }
        if (state == SkydiveState.LandingBriefing)
        {
            // Bond listens on one knee; the player gets the control back when M is done.
            if (!briefingScreen.isPlaying) GiveControl();
            return;
        }
        if (state == SkydiveState.Landed)
        {
            // Nothing left to do once the last fade is gone.
            if (fade <= 0f) enabled = false;
            return;
        }

        // The short stop of a hit. Only this script moves things in the air, so the game time (pause, slow motion) is not touched.
        if (freezeLeft > 0f && state != SkydiveState.Parachute)
        {
            freezeLeft -= Time.unscaledDeltaTime;
            if (InteractPressed()) pressedInFreeze = true; // the key is not lost
            return;
        }

        // It is black: the death screen asks, and the fall starts again after Replay.
        if (state == SkydiveState.Restarting && fade >= 1f)
        {
            SetWind(0f);
            if (deathScreen == null || deathScreen.Ask()) RestartFall();
            return;
        }

        if (HasCrashed && state == SkydiveState.Restarting) return; // he stays on the ground while it turns black

        bool fast = player.sprintAction.action.IsPressed();
        if (blastLeft > 0f) blastLeft -= Time.deltaTime;
        else if (blastDiveLeft > 0f && state == SkydiveState.Falling)
        {
            blastDiveLeft -= Time.deltaTime;
            fast = true; // the clip is over: he goes into the dive by himself
        }
        if (state == SkydiveState.Parachute)
        {
            UpdateParachute(fast);
            return;
        }

        if (!towPlunges) MoveRubble();
        if (state == SkydiveState.RockComing)
        {
            UpdateRock();
            return;
        }
        if (state == SkydiveState.Towed)
        {
            UpdateTow();
            return;
        }
        UpdateFall(fast);

        if (state == SkydiveState.OpeningParachute)
        {
            if (fade >= 1f) StartParachute();
        }
        else if (state == SkydiveState.Restarting)
        {
            if (fade >= 1f) RestartFall();
        }
        else if (RockShouldCome())
        {
            StartRock();
        }
        else
        {
            UpdateActions();
            if (state == SkydiveState.OpeningParachute) return;

            bool stormOff = rockEscape != null && rockEscape.stormOff;
            if (debrisStorm != null && !stormOff && debrisStorm.Move(middle, steerVelocity + Vector3.down * fallSpeed)) ShowHit(debrisStorm.hitDirection);
            if (touchedPiece != null && debrisStorm != null && debrisStorm.Hurt()) BumpInto(touchedPiece);
            if (health != null && health.isDead) FailFall(deadWord);
            else if (height < tooLowHeight) FailFall(tooLowWord);
        }
    }

    // He is pushed back, stops for a moment and loses his speed. "push" is the direction away from what hit him.
    private void ShowHit(Vector3 push)
    {
        hitShake = 1f;
        freezeLeft = hitFreezeTime;
        knockDirection = push;
        knockLeft = knockTime;
        knockLength = Mathf.Max(0.01f, knockTime);
        knockPower = knockSpeed;
        steerVelocity = Vector3.zero;
        fallSpeed = Mathf.Min(fallSpeed, noShiftFallSpeed);
        if (health == null || !health.isDead) Say(hitWord); // the last hit says K.O. instead
    }

    // Bond goes back, and the piece flies on in the direction he was moving.
    private void BumpInto(Transform piece)
    {
        Vector3 away = (middle - piece.position).normalized;
        Vector3 moving = steerVelocity + Vector3.down * (fallSpeed - rubbleSpeed);
        Vector3 push = away - Vector3.ClampMagnitude(moving, 1f);
        push = push.sqrMagnitude > 0.01f ? push.normalized : away;
        flyingPiece = piece;
        flyingDirection = -push;
        flyingLeft = pieceKnockTime;
        flyingPower = pieceKnockSpeed;
        ShowHit(push);
    }

    // Space: he pushes himself off, back and a little up.
    private void KickOff(Vector3 away)
    {
        if (kickSpeed <= 0f) return;
        knockDirection = (away.normalized + Vector3.up * 0.5f).normalized;
        knockLeft = kickTime;
        knockLength = Mathf.Max(0.01f, kickTime);
        knockPower = kickSpeed;
    }

    private void MoveFlyingPiece()
    {
        if (flyingPiece == null) return;

        flyingLeft -= Time.deltaTime;
        if (flyingLeft <= 0f || flyingPiece == heldPiece)
        {
            flyingPiece = null;
            return;
        }
        float strength = flyingLeft / Mathf.Max(0.01f, pieceKnockTime);
        flyingPiece.position += flyingDirection * (flyingPower * strength * Time.deltaTime);
        flyingPiece.Rotate(Vector3.Cross(flyingDirection, Vector3.up) + Vector3.one * 0.2f, 20f * flyingPower * strength * Time.deltaTime, Space.World);
    }

    private bool InteractPressed()
    {
        return Keyboard.current != null && Keyboard.current[interaction.interactKey].wasPressedThisFrame;
    }

    // ---------- The rocks, the wall and the tow to the parachute ----------

    private bool RockShouldCome()
    {
        if (rockEscape == null || !rockEscape.enabled) return false;
        if (!interaction.hasGrappleGun || gearTime < gearSpreadTime) return false;
        return rockEscape.ShouldStart();
    }

    private void StartRock()
    {
        if (heldPiece != null) LetGo();
        nextPiece = null;
        target = null;
        pressedInFreeze = false;
        interaction.reloadLeft = 0f; // the gun is always ready for this shot
        if (debrisStorm != null) debrisStorm.EndStorm(); // nothing else hits him now
        state = SkydiveState.RockComing;
        cameraTurnLeft = 0f;
        knockLeft = 0f;
        rockEscape.Begin(middle, parachuteBox.position);
        if (sounds != null) sounds.PlayQuickTimeStart();
    }

    // He falls next to the rubble and cannot steer; the only way out is the hook.
    private void UpdateRock()
    {
        float dt = Time.deltaTime;
        fallSpeed = rubbleSpeed;
        steerVelocity = Vector3.zero;
        isDiving = false;
        middle += Vector3.down * (rubbleSpeed * dt);
        bodyYaw = rockEscape.bodyYaw;
        TurnBody(dt);
        hitShake = 0f;
        cameraRig.shakeAmount = slowShake;
        cameraRig.extraFieldOfView = 0f;
        if (sounds != null) sounds.isPulling = false;
        SetWind(0.6f);
        UpdateRope();
        MoveEffects(middle);

        RockResult result = rockEscape.Move(middle, InteractPressed());
        if (result == RockResult.Waiting) return;

        state = SkydiveState.Falling;
        rubbleSafeLeft = rubbleSafeTime;
        if (result == RockResult.Hooked)
        {
            Grapple(rockEscape.rocks[rockEscape.index - 1].hookRock, false);
            return;
        }
        if (result == RockResult.TowHooked)
        {
            Grapple(rockEscape.towPiece, false);
            state = SkydiveState.Towed;
            return;
        }
        if (rockEscape.index > rockEscape.rocks.Count)
        {
            // He missed the truck: that is the end.
            KillBond();
            ShowHit(rockEscape.hitDirection);
            FailFall(deadWord);
            return;
        }
        letGoTimer = 0f;
        if (health != null) health.safeTimeLeft = 0f; // an older hit does not save him from the rock
        if (debrisStorm != null) debrisStorm.Hurt(rockEscape.damage);
        ShowHit(rockEscape.hitDirection);
    }

    // On the rope behind the piece. Space lets go at any moment; near the parachute time slows down and E hooks it.
    // The piece never stops: who never lets go hits the ground with it.
    private void UpdateTow()
    {
        float dt = Time.deltaTime;
        fallSpeed = rubbleSpeed;
        steerVelocity = Vector3.zero;
        isDiving = false;
        rubbleSafeLeft = 1f; // too fast to dodge anything
        if (crashLeft > 0f)
        {
            // The truck lies there and burns, Bond next to it. Then it turns black and the death screen comes.
            crashLeft -= dt;
            cameraRig.shakeAmount = Mathf.MoveTowards(cameraRig.shakeAmount, 0f, dt);
            if (crashLeft <= 0f) FailFall(deadWord);
            return;
        }
        bool flying = hookTimer < interaction.ropeShootTime;
        hookTimer += dt;
        bool ropeHolds = hookTimer >= interaction.ropeShootTime;
        if (flying && ropeHolds && sounds != null) sounds.PlayGrappleHit();
        middle = rockEscape.MoveTow(middle + Vector3.down * (rubbleSpeed * dt), parachuteBox.position, ropeHolds);

        bodyYaw = Mathf.LerpAngle(bodyYaw, YawTowards(rockEscape.towPiece.position), 1f - Mathf.Exp(-bodyTurnSpeed * dt));
        TurnBody(dt);
        if (rockEscape.towTime < rockEscape.towLookTime) rockEscape.LookAt(middle, rockEscape.towPiece.position, 400f * dt);

        float speed = Mathf.Clamp01(rockEscape.towSpeedNow / Mathf.Max(1f, rockEscape.towSpeed));
        cameraRig.shakeAmount = Mathf.Lerp(slowShake, fastShake, speed);
        cameraRig.extraFieldOfView = fastFieldOfView * speed;
        SetWind(Mathf.Lerp(0.6f, 1f, speed));
        UpdateRope();
        MoveEffects(middle);
        if (!towFades && !towPlunges && player.JumpPressed())
        {
            LetGoOfTow();
            KickOff(middle - rockEscape.towPiece.position);
            return;
        }

        if (rockEscape.ShouldGrapple(middle, parachuteBox))
        {
            if (sounds != null) sounds.PlayQuickTimeStart();
        }
        else if (rockEscape.step == RockStep.Aim)
        {
            RockResult result = rockEscape.MoveGrapple(middle, InteractPressed());
            if (result == RockResult.Hooked)
            {
                LetGoOfTow();
                interaction.reloadLeft = 0f; // the gun is always ready for this shot
                Grapple(parachuteBox, false);
                return;
            }
            if (result == RockResult.Hit)
            {
                // Too late: it costs no health. He still hangs on the rope and goes down with the truck.
                parachuteMissed = true;
            }
        }
        if (parachuteMissed && !towPlunges && Vector3.Distance(middle, parachuteBox.position) > missedDistance)
        {
            // Black like when the parachute opens, but he still hangs on the truck.
            towFades = true;
            if (fade >= 1f) StartPlunge();
        }
        if (towPlunges)
        {
            if (rockEscape.HasLanded) CrashOnWreck();
        }
        else if (TowHitsGround())
        {
            CrashWithTow();
        }
    }

    // The last way down: the truck and Bond behind it, straight to the place of the wreck, which is hidden so long.
    private void StartPlunge()
    {
        towFades = false;
        if (wreckTruck == null || rockEscape.towModel == null)
        {
            CrashWithTow(); // already black
            return;
        }
        towPlunges = true;
        rubbleSpeed = 0f; // the truck does not fall with the rubble any more
        wreckTruck.SetActive(false);
        rockEscape.StartPlunge(wreckTruck.transform, plungeHeight, plungeAngle);
        Vector3 down = rockEscape.towDirection;
        float yaw = Mathf.Atan2(down.x, down.z) * Mathf.Rad2Deg;
        rubbleRoot.gameObject.SetActive(false);
        middle = rockEscape.towPiece.position - down * rockEscape.ropeLength;
        bodyYaw = yaw;
        SetBody(Quaternion.Euler(0f, yaw, 0f));
        cameraRig.TurnTowards(yaw, plungeAngle * 0.6f, 360f);
        // The clouds made up there would still hang here.
        if (clouds != null) clouds.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (sounds != null) sounds.StopQuickTimeStart();
        height = body.position.y - landingPoint.position.y;
        UpdateRope();
    }

    public bool HasCrashed
    {
        get { return towPlunges && (crashLeft > 0f || state == SkydiveState.Restarting); }
    }

    // The truck lies where the wreck was. Bond is dead on the ground behind it; the flash hides the jump there.
    private void CrashOnWreck()
    {
        KillBond();
        if (sounds != null) sounds.PlayExplosion(1f);
        flash = 1f;
        Say(crashWord);
        heldPiece = null;
        UpdateRope();
        SetWind(0f);

        Vector3 behind = Quaternion.Euler(0f, bodyYaw, 0f) * Vector3.back;
        Vector3 place = wreckTruck.transform.position + behind * 6f;
        float ground = float.MaxValue; // the lowest hit, so he does not lie on a tree
        foreach (RaycastHit hit in Physics.RaycastAll(place + Vector3.up * 10f, Vector3.down, 30f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            bool own = hit.transform.IsChildOf(rockEscape.towPiece) || hit.transform.IsChildOf(body);
            if (!own) ground = Mathf.Min(ground, hit.point.y);
        }
        if (ground == float.MaxValue) ground = place.y;
        middle = new Vector3(place.x, ground + bodyMiddle, place.z);
        SetBody(Quaternion.Euler(0f, bodyYaw, 0f));
        cameraRig.TurnTowards(bodyYaw, 15f, 360f);
        cameraRig.extraFieldOfView = 0f;
        cameraRig.shakeAmount = fastShake;
        crashLeft = Mathf.Max(0.01f, crashShowTime);
    }

    private bool TowHitsGround()
    {
        if (height < 3f) return true;

        // Whatever comes first on the way of the piece, but not the piece, the rubble or Bond himself.
        Vector3 speed = rockEscape.towDirection * rockEscape.towSpeedNow + Vector3.down * rubbleSpeed;
        float distance = 4f + speed.magnitude * Time.deltaTime;
        foreach (RaycastHit hit in Physics.RaycastAll(rockEscape.towPiece.position, speed.normalized, distance, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(rubbleRoot) && !hit.transform.IsChildOf(rockEscape.towPiece) && !hit.transform.IsChildOf(body)) return true;
        }
        return false;
    }

    // He keeps the speed of the piece for a moment, then he falls and steers like always.
    private void LetGoOfTow()
    {
        Vector3 speed = rockEscape.towDirection * rockEscape.towSpeedNow;
        rockEscape.EndTow(middle);
        LetGo();
        steerVelocity = new Vector3(speed.x, 0f, speed.z);
        fallSpeed = Mathf.Clamp(rubbleSpeed - speed.y, rubbleSpeed, fastFallSpeed);
        rubbleSafeLeft = rubbleSafeTime;
    }

    // The place for the crash scene: he never let go. Until that scene is made: a blast, a black screen, and the fall starts again.
    private void CrashWithTow()
    {
        KillBond();
        if (sounds != null) sounds.PlayExplosion(1f);
        flash = 1f;
        FailFall(crashWord);
        UpdateRope();
        freezeLeft = crashTime; // the picture stands still while it turns black
    }

    private void KillBond()
    {
        if (health != null)
        {
            health.safeTimeLeft = 0f;
            health.TakeDamage(health.maxHealth); // RestartFall heals him
        }
        if (sounds != null) sounds.PlayHurt(true);
    }

    // The screen goes black, then RestartFall.
    private void FailFall(string word)
    {
        Say(word);
        LetGo();
        if (debrisStorm != null) debrisStorm.EndStorm();
        if (sounds != null) sounds.StopQuickTimeStart();
        state = SkydiveState.Restarting;
    }

    // ---------- Burning plane ----------

    private void UpdatePlane()
    {
        middle = body.position + Vector3.up * bodyMiddle;
        MoveEffects(middle);
        SetWind(0.3f); // the open ramp
        if (planeCrash == null)
        {
            if (body.position.y < planePosition.y - leavePlaneDrop) StartFalling();
            return;
        }

        Vector3 gearCenter = GearCenter();
        float gearDistance = Vector3.Distance(middle, gearCenter);
        cameraRig.shakeAmount = Mathf.Lerp(1f, planeShake, Mathf.InverseLerp(explodeRange, explodeRange + 6f, gearDistance));

        if (state == SkydiveState.PlaneOpening)
        {
            // First look at the opening ramp, then turn to the gear. The keyboard works after that, also while M still talks.
            if (openingTime == 0f)
            {
                planeCrash.ramp.Open();
                if (briefingScreen != null) briefingScreen.Play(briefingScreen.planeBriefing, sounds != null ? sounds.planeBriefing : null);
            }
            openingTime += Time.deltaTime;
            if (openingTime > doorLookTime)
            {
                float gearYaw = YawTowards(gearCenter);
                cameraRig.TurnTowards(gearYaw, 2f, cameraTurnSpeed * Time.deltaTime);
                body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.Euler(0f, gearYaw, 0f), cameraTurnSpeed * Time.deltaTime);
            }
            if (openingTime > doorLookTime + gearLookTime)
            {
                state = SkydiveState.OnPlane;
                player.canMove = true;
                interaction.enabled = true;
            }
            return;
        }

        if (gearDistance <= explodeRange)
        {
            StartSlide(YawTowards(gearCenter));
        }
        else if (body.position.y < planePosition.y - leavePlaneDrop)
        {
            // He jumped without his gear: the plane blows up behind him and the fall starts all the same.
            BlowUpPlane();
            foreach (Transform item in planeCrash.gear) item.gameObject.SetActive(false);
            StartFalling();
        }
    }

    private Vector3 GearCenter()
    {
        Vector3 center = Vector3.zero;
        foreach (Transform item in planeCrash.gear) center += item.position / planeCrash.gear.Count;
        return center;
    }

    private float YawTowards(Vector3 point)
    {
        Vector3 direction = point - body.position;
        return Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
    }

    private void StartSlide(float gearYaw)
    {
        state = SkydiveState.Sliding;
        TakeControl();
        bodyYaw = gearYaw;
        slideSpeed = slideStartSpeed;
        blastLeft = blastClipTime;
        blastDiveLeft = blastDiveTime;
        slideStep = 0;
        planeCrash.FirstBlast();
        if (sounds != null)
        {
            sounds.PlayExplosion(0.6f);
            sounds.section = MusicSection.Falling;
        }
        SetWind(0.6f);
        flash = 1f;
        Say(firstBlastWord);
    }

    // He slides on his back, down the floor and out over the ramp, and keeps seeing the fire he is leaving.
    private void UpdateSlide()
    {
        float dt = Time.deltaTime;
        blastLeft -= dt;
        slideSpeed += slideAcceleration * dt;
        cameraRig.shakeAmount = 1f;
        cameraRig.TurnTowards(bodyYaw, 8f, cameraTurnSpeed * dt);

        middle = FollowPath(middle, ref slideStep, Vector3.zero, slideSpeed * dt);
        TurnBody(dt);

        for (int i = 0; i < planeCrash.gear.Count; i++)
        {
            // The boxes start further up, so they are a little faster and come out next to him.
            Transform item = planeCrash.gear[i];
            Vector3 side = planeCrash.transform.forward * (i % 2 == 0 ? 1.3f : -1.3f);
            item.position = FollowPath(item.position, ref gearSteps[i], side, slideSpeed * 1.12f * dt);
            if (gearSteps[i] > 0) item.Rotate(Vector3.right, 200f * dt, Space.World);
        }

        MoveEffects(middle);
        if (slideStep >= 2 && !planeCrash.isBroken) BlowUpPlane();
        if (slideStep >= planeCrash.slidePath.Count) StartFalling();
    }

    // Moves a point along the slide path and counts the places it has passed.
    private Vector3 FollowPath(Vector3 position, ref int step, Vector3 side, float distance)
    {
        while (step < planeCrash.slidePath.Count)
        {
            Vector3 goal = planeCrash.slidePath[step].position + side;
            float left = Vector3.Distance(position, goal);
            if (left > distance) return Vector3.MoveTowards(position, goal, distance);

            position = goal;
            distance -= left;
            step++;
        }
        return position;
    }

    private void BlowUpPlane()
    {
        planeCrash.BreakApart();
        if (sounds != null)
        {
            sounds.PlayExplosion(1f);
            sounds.section = MusicSection.Falling;
        }
        flash = 1f;
        Say(bigBlastWord);
    }

    // ---------- Falling ----------

    // From here on this script moves the body and sets up the camera.
    private void TakeControl()
    {
        player.canMove = false;
        player.isSkydiving = true;
        interaction.enabled = false;
        controller.enabled = false;
        body.localScale = normalScale;

        cameraRig.maxDistance = cameraDistance;
        cameraRig.maxPitch = 88f;
        cameraRig.collisionLayers = 0; // nothing to bump into in the air
        cameraRig.followExactly = true; // the body turns around its middle; a late camera would jump with every turn
    }

    private void StartFalling()
    {
        bool slidOut = state == SkydiveState.Sliding;
        state = SkydiveState.Falling;
        SetSearchlights(true);
        TakeControl();

        float fallYaw = planeRotation.eulerAngles.y;
        steerVelocity = Vector3.zero;
        fallSpeed = slowFallSpeed * 0.5f;
        if (slidOut)
        {
            // Keep the speed of the slide for a moment.
            steerVelocity = Quaternion.Euler(0f, fallYaw, 0f) * Vector3.forward * steerSpeed;
        }
        else
        {
            middle = body.position + Vector3.up * bodyMiddle;
            bodyYaw = body.eulerAngles.y;
        }
        parachuteMissed = false;
        towFades = false;
        towPlunges = false;
        crashLeft = 0f;
        if (wreckTruck != null) wreckTruck.SetActive(true);
        rubbleSpeed = slowFallSpeed;
        letGoTimer = letGoTime;

        // The rubble always falls on the castle side, and the camera turns that way.
        rubbleRoot.SetPositionAndRotation(middle, Quaternion.Euler(0f, fallYaw, 0f));
        gearTime = gearSpreadTime;
        grappleGunBox.localPosition = gunHome;
        parachuteBox.localPosition = parachuteHome;
        if (slidOut && planeCrash.gear.Count >= 2)
        {
            // The boxes that slid out with him move on to their places in the rubble.
            gearTime = 0f;
            gunStart = rubbleRoot.InverseTransformPoint(planeCrash.gear[0].position);
            parachuteStart = rubbleRoot.InverseTransformPoint(planeCrash.gear[1].position);
            grappleGunBox.localPosition = gunStart;
            parachuteBox.localPosition = parachuteStart;
            foreach (Transform item in planeCrash.gear) item.gameObject.SetActive(false);
        }
        rubbleRoot.gameObject.SetActive(true);
        grappleGunBox.gameObject.SetActive(!interaction.hasGrappleGun);
        parachuteBox.gameObject.SetActive(true);
        if (windLines != null) windLines.Play();
        if (clouds != null) clouds.Play();
        if (health != null) health.Heal();
        if (debrisStorm != null) debrisStorm.StartStorm();
        if (rockEscape != null && rockEscape.enabled) rockEscape.ResetRocks();
        if (interaction.gasTank != null) interaction.gasTank.Fill();
        rubbleSafeLeft = rubbleSafeTime;
        safePieces.Clear();
        freezeLeft = 0f;
        knockLeft = 0f;
        flyingPiece = null;
        TurnCamera(cameraPitch);
    }

    private void MoveRubble()
    {
        // The box we look for never runs away: the rubble falls like the player without Shift, and faster while the box is above him.
        Transform goal = interaction.hasGrappleGun ? parachuteBox : grappleGunBox;
        float above = Mathf.InverseLerp(0f, 10f, goal.position.y - middle.y);
        rubbleSpeed = Mathf.MoveTowards(rubbleSpeed, Mathf.Lerp(slowFallSpeed, rubbleFallSpeed, above), 20f * Time.deltaTime);
        rubbleRoot.position += Vector3.down * (rubbleSpeed * Time.deltaTime);
        if (gearTime < gearSpreadTime)
        {
            gearTime += Time.deltaTime;
            float spread = Mathf.SmoothStep(0f, 1f, gearTime / gearSpreadTime);
            grappleGunBox.localPosition = Vector3.Lerp(gunStart, gunHome, spread);
            parachuteBox.localPosition = Vector3.Lerp(parachuteStart, parachuteHome, spread);
        }
        MoveFlyingPiece();
        touchedPiece = null;
        rubbleSafeLeft -= Time.deltaTime;
        for (int i = 0; i < endlessPieces.Count; i++)
        {
            Transform piece = endlessPieces[i];
            // The box moves with the player: what leaves it on one side comes back on the other side.
            if (piece == null) continue;
            Vector3 place = piece.position;
            Vector3 fromPlayer = place - middle;
            // What falls on him from above, because he is slower now, slides aside and only brushes past.
            Vector3 side = new Vector3(fromPlayer.x, 0f, fromPlayer.z);
            if (fallSpeed < rubbleSpeed && fromPlayer.y > 0f && fromPlayer.y < 20f && side.magnitude < rubbleGrazeDistance && piece != heldPiece && piece != nextPiece)
            {
                place += (side.sqrMagnitude > 0.01f ? side.normalized : Vector3.right) * (4f * Time.deltaTime);
                piece.position = place;
                fromPlayer = place - middle;
            }
            float half = endlessSize * 0.5f;
            Vector3 wrapped = new Vector3(
                Mathf.Repeat(fromPlayer.x + half, endlessSize) - half,
                Mathf.Repeat(fromPlayer.y + half, endlessSize) - half,
                Mathf.Repeat(fromPlayer.z + half, endlessSize) - half);
            if ((wrapped - fromPlayer).sqrMagnitude > 1f) piece.position = middle + wrapped;
            else if (i < endlessShapes.Count) CheckTouch(piece, endlessShapes[i]);
        }
        for (int i = 0; i < tumblingPieces.Count; i++)
        {
            if (tumblingPieces[i] == null) continue;
            // Every piece turns around its own direction and at its own speed.
            Vector3 axis = new Vector3(Mathf.Sin(i * 1.7f), Mathf.Cos(i * 2.3f), Mathf.Sin(i * 3.1f + 1f));
            tumblingPieces[i].Rotate(axis, tumbleSpeed * (0.5f + (i % 5) * 0.25f) * Time.deltaTime, Space.World);
        }
    }

    // Bumping into a falling piece hurts once. The piece he hooks, holds or has just left never does.
    private void CheckTouch(Transform piece, Renderer shape)
    {
        if (shape == null) return;
        if ((piece.position - middle).sqrMagnitude > 64f) // all pieces are smaller than this
        {
            if (safePieces.Count > 0) safePieces.Remove(piece);
            return;
        }

        // The box around the piece turns with it, so a thin plank stays thin.
        Vector3 point = shape.transform.InverseTransformPoint(middle);
        float distance = Mathf.Sqrt(shape.localBounds.SqrDistance(point));
        if (safePieces.Contains(piece))
        {
            if (distance > rubbleHitRadius + 1.5f) safePieces.Remove(piece); // far enough: from now on it hurts again
            return;
        }
        if (distance > rubbleHitRadius || piece == heldPiece || piece == nextPiece) return;

        safePieces.Add(piece);
        if (rubbleSafeLeft <= 0f) touchedPiece = piece;
    }

    private void UpdateFall(bool fast)
    {
        float dt = Time.deltaTime;
        bool holding = heldPiece != null;
        interaction.UpdateGun(holding);
        isDiving = fast && !holding;
        Vector3 steer = Vector3.zero;

        // Pushed back by a hit: fast at first, then slower until it is over.
        bool knocked = knockLeft > 0f;
        if (knocked)
        {
            middle += knockDirection * (knockPower * knockLeft / knockLength * dt);
            knockLeft -= dt;
        }

        if (holding)
        {
            // First the hook flies to the piece.
            bool flying = hookTimer < interaction.ropeShootTime;
            hookTimer += dt;
            if (flying && hookTimer >= interaction.ropeShootTime && sounds != null) sounds.PlayGrappleHit();
            // A hit does not break the rope: he swings away, then it pulls him back.
            float pull = hookTimer >= interaction.ropeShootTime && !knocked ? pullSpeed : 0f;

            // Fall with the piece; the rope pulls the player to his place next to it.
            Vector3 place = heldPiece.position + holdSide * holdDistance;
            if (heldPiece == parachuteBox)
            {
                // The parachute is light: the rope pulls it to him. He only loses the speed he still has from the truck.
                float slower = 1f - Mathf.Exp(-4f * dt);
                fallSpeed = Mathf.Lerp(fallSpeed, rubbleSpeed, slower);
                steerVelocity = Vector3.Lerp(steerVelocity, Vector3.zero, slower);
                middle += (steerVelocity + Vector3.down * fallSpeed) * dt;
                parachuteBox.position = Vector3.MoveTowards(parachuteBox.position, middle - holdSide * holdDistance, pull * dt);
                place = parachuteBox.position + holdSide * holdDistance;
            }
            else
            {
                fallSpeed = rubbleSpeed;
                steerVelocity = Vector3.zero;
                middle = Vector3.MoveTowards(middle + Vector3.down * (rubbleSpeed * dt), place, pull * dt);
            }
            if (state == SkydiveState.Pulling && Vector3.Distance(middle, place) < 0.1f) state = SkydiveState.Holding;
        }
        else
        {
            // Right after letting go he still falls like the piece did, then the speed changes softly.
            letGoTimer += dt;
            float soft = letGoTime > 0f ? Mathf.Clamp01(letGoTimer / letGoTime) : 1f;
            fallSpeed = Mathf.MoveTowards(fallSpeed, fast ? fastFallSpeed : noShiftFallSpeed, fallAcceleration * soft * soft * dt);

            Vector2 input = player.GetMoveInput();
            float cameraYaw = cameraRig.transform.eulerAngles.y;
            steer = Quaternion.Euler(0f, cameraYaw, 0f) * new Vector3(input.x, 0f, input.y);
            float change = steer.sqrMagnitude > 0.01f ? steerAcceleration : steerStop;
            steerVelocity = Vector3.MoveTowards(steerVelocity, steer * steerSpeed, change * dt);
            bodyYaw = Mathf.LerpAngle(bodyYaw, cameraYaw, 1f - Mathf.Exp(-bodyTurnSpeed * dt));

            middle += (steerVelocity + Vector3.down * fallSpeed) * dt;
        }

        if (sounds != null) sounds.isPulling = state == SkydiveState.Pulling && hookTimer >= interaction.ropeShootTime;
        TurnBody(dt);

        // Shake and wide view grow with the falling speed.
        float speed = Mathf.InverseLerp(slowFallSpeed, fastFallSpeed, fallSpeed);
        hitShake = Mathf.MoveTowards(hitShake, 0f, dt / Mathf.Max(0.01f, hitShakeTime));
        cameraRig.shakeAmount = Mathf.Lerp(slowShake, fastShake, speed) + hitShake * hitShakeStrength;
        SetWind(Mathf.Lerp(0.6f, 1f, speed));
        cameraRig.extraFieldOfView = fastFieldOfView * speed;
        UpdateCameraTurn();
        UpdateRope();
        MoveEffects(middle);
    }

    // Only left and right: how the body lies in the air is in the animation clip.
    private void TurnBody(float dt)
    {
        SetBody(Quaternion.Slerp(body.rotation, Quaternion.Euler(0f, bodyYaw, 0f), 1f - Mathf.Exp(-bodyTurnSpeed * dt)));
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
        bool pressed = InteractPressed() || pressedInFreeze;
        pressedInFreeze = false;

        if (pressed && target != null)
        {
            if (CanPickUp(target))
            {
                if (target == grappleGunBox) TakeGrappleGun();
                else OpenParachute();
            }
            else
            {
                ShootAt(target);
            }
            return;
        }

        // E was pressed while he still hung on the last piece: the gun is loaded again, so now it shoots.
        if (nextPiece != null && interaction.reloadLeft <= 0f)
        {
            Grapple(nextPiece, true);
            return;
        }

        // WASD lets go only after the keys were released once, so keys held during the pull do not drop the player.
        bool steering = player.GetMoveInput().sqrMagnitude > 0.25f;
        if (!steering) steerReleased = true;
        bool jump = player.JumpPressed();
        bool letGo = jump || (steering && steerReleased && state == SkydiveState.Holding);
        if (heldPiece == null || !letGo) return;

        Transform piece = heldPiece;
        bool kicks = jump && state == SkydiveState.Holding;
        LetGo();
        if (!kicks) return;
        Vector3 away = middle - piece.position;
        KickOff(away);
        flyingPiece = piece;
        flyingDirection = -away.normalized;
        flyingLeft = pieceKnockTime;
        flyingPower = pieceKickSpeed;
    }

    private bool CanPickUp(Transform box)
    {
        if (gearTime < gearSpreadTime) return false; // still flying to their places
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
        if (sounds != null) sounds.PlayPickUp();
        Say("GOT IT!");
    }

    // The gun has to be loaded. On a rope he lets go first, and the shot comes when the reload is over.
    private void ShootAt(Transform piece)
    {
        if (!interaction.HasGas()) return;

        if (heldPiece != null)
        {
            LetGo();
            nextPiece = piece;
        }
        else if (interaction.reloadLeft <= 0f)
        {
            Grapple(piece, true);
        }
    }

    private void Grapple(Transform piece, bool useGas)
    {
        nextPiece = null;
        hookTimer = 0f;
        if (useGas) interaction.UseGas();
        heldPiece = piece;
        holdSide = (middle - piece.position).normalized;
        steerReleased = false;
        state = SkydiveState.Pulling;
        if (sounds != null) sounds.PlayGrappleFire();
        Say(interaction.grappleWord);
    }

    private void LetGo()
    {
        if (heldPiece != null) interaction.StartReload();
        nextPiece = null;
        if (heldPiece != null) safePieces.Add(heldPiece);
        heldPiece = null;
        state = SkydiveState.Falling;
        letGoTimer = 0f;
    }

    // Once more after the animation of this frame, so the rope starts exactly at the end of the gun.
    private void LateUpdate()
    {
        if (heldPiece != null) UpdateRope();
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
        Vector3 start = interaction.ropeOrigin != null ? interaction.ropeOrigin.position : middle;
        float shot = interaction.ropeShootTime > 0f ? Mathf.Clamp01(hookTimer / interaction.ropeShootTime) : 1f;
        rope.SetPosition(0, start);
        rope.SetPosition(1, Vector3.Lerp(start, heldPiece.position, shot));
    }

    // ---------- Parachute, landing, restart ----------

    private void OpenParachute()
    {
        state = SkydiveState.OpeningParachute;
        nextPiece = null;
        if (debrisStorm != null) debrisStorm.EndStorm();
        if (health != null) health.Heal();
        target = null;
        player.isSkydiving = false;
        if (sounds != null)
        {
            sounds.section = MusicSection.Parachute;
            sounds.StopQuickTimeStart();
            sounds.PlayParachutePickUp();
            sounds.PlayParachute();
        }
        Say("FWOOMP!");
    }

    private void StartParachute()
    {
        state = SkydiveState.Parachute;
        heldPiece = null;
        interaction.reloadLeft = 0f;
        UpdateRope();
        rubbleRoot.gameObject.SetActive(false);
        if (parachuteCanopy != null) parachuteCanopy.SetActive(true);
        if (windLines != null) windLines.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        // The clouds made during the fall would still hang here and hide everything, so they are removed at once.
        if (clouds != null) clouds.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        middle = landingPoint.position + Vector3.up * (parachuteHeight + bodyMiddle);
        bodyYaw = landingPoint.eulerAngles.y;
        steerVelocity = Vector3.zero;
        fallSpeed = parachuteFallSpeed;
        cameraRig.extraFieldOfView = 0f;
        cameraRig.maxDistance = cameraDistance * 1.6f;
        cameraRig.TurnTowards(bodyYaw, parachutePitch, 360f);
        cameraTurnLeft = 0f;
        SetWind(0.35f);
    }

    private void UpdateParachute(bool fast)
    {
        float dt = Time.deltaTime;
        fallSpeed = Mathf.MoveTowards(fallSpeed, fast ? parachuteFastSpeed : parachuteFallSpeed, fallAcceleration * dt);

        Vector2 input = player.GetMoveInput();
        float cameraYaw = cameraRig.transform.eulerAngles.y;
        Vector3 steer = Quaternion.Euler(0f, cameraYaw, 0f) * new Vector3(input.x, 0f, input.y);
        Vector3 goal = steer * parachuteSteerSpeed;
        if (fast) goal += Quaternion.Euler(0f, cameraYaw, 0f) * Vector3.forward * parachutePushSpeed;
        steerVelocity = Vector3.MoveTowards(steerVelocity, goal, steerAcceleration * 0.4f * dt);
        middle += (steerVelocity + Vector3.down * fallSpeed) * dt;

        // Stay above the landing place.
        Vector3 center = landingPoint.position;
        Vector3 side = Vector3.ClampMagnitude(new Vector3(middle.x - center.x, 0f, middle.z - center.z), parachuteRadius);
        middle = new Vector3(center.x + side.x, middle.y, center.z + side.z);

        bodyYaw = Mathf.LerpAngle(bodyYaw, cameraYaw, 1f - Mathf.Exp(-2f * dt));
        Quaternion swing = Quaternion.Euler(Mathf.Sin(Time.time * 1.3f) * 4f + (fast ? parachuteLean : 0f), bodyYaw, Mathf.Sin(Time.time * 0.9f) * 5f);
        SetBody(Quaternion.Slerp(body.rotation, swing, 1f - Mathf.Exp(-bodyTurnSpeed * dt)));

        cameraRig.shakeAmount = fast ? slowShake : slowShake * 0.4f;
        interaction.UpdateGun(false);

        // The ground (terrain or anything on it) right below the feet.
        float feet = middle.y - bodyMiddle;
        RaycastHit hit;
        bool ground = Physics.Raycast(new Vector3(middle.x, middle.y + 1f, middle.z), Vector3.down, out hit, bodyMiddle + 1.2f + fallSpeed * dt, ~0, QueryTriggerInteraction.Ignore);
        if (ground && interaction.forest != null && hit.transform.IsChildOf(interaction.forest))
        {
            // Not on a tree: he slides off to the side and goes on down.
            Vector3 off = middle - hit.collider.bounds.center;
            off.y = 0f;
            middle += (off.sqrMagnitude > 0.01f ? off.normalized : Vector3.right) * (8f * dt);
        }
        else if (ground && !hit.transform.IsChildOf(body))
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
        SetSearchlights(false);
        SetWind(0f);
        if (sounds != null && !skipIntro) sounds.PlayLanding();

        body.SetPositionAndRotation(middle - Vector3.up * (bodyMiddle - 0.05f), Quaternion.Euler(0f, bodyYaw, 0f));
        RestoreCamera();
        controller.enabled = true;
        if (skipIntro)
        {
            GiveControl();
            return;
        }

        Say(landWord);
        bool briefing = briefingScreen != null
            && briefingScreen.Play(briefingScreen.landingBriefing, sounds != null ? sounds.landingBriefing : null);
        if (briefing)
        {
            state = SkydiveState.LandingBriefing;
        }
        else
        {
            GiveControl();
        }
    }

    private void GiveControl()
    {
        state = SkydiveState.Landed;
        player.canMove = true;
        interaction.enabled = true;
        if (sounds != null) sounds.StartGame();
    }

    // The plane is gone, so another try starts in the air where the plane was.
    private void RestartFall()
    {
        target = null;
        if (clouds != null) clouds.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        UpdateRope();
        body.SetPositionAndRotation(planePosition, planeRotation);
        StartFalling();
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
        cameraRig.TurnTowards(planeRotation.eulerAngles.y, cameraTurnPitch, cameraTurnSpeed * Time.deltaTime);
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
        foreach (SearchlightSeeker searchlight in searchlights)
        {
            if (searchlight != null) searchlight.SetSearchSky(sky);
        }
    }

    // The clouds and wind lines are made in a box around this object; made particles stay in the world and pass by.
    private void MoveEffects(Vector3 position)
    {
        if (clouds != null)
        {
            clouds.transform.position = position;
            if (height < cloudStopHeight && clouds.isEmitting) clouds.Stop();
        }
        if (windLines != null) windLines.transform.position = position;
    }

    private void SetWind(float amount)
    {
        if (sounds != null) sounds.fallingAmount = amount;
    }

    private void Say(string word)
    {
        if (comicWords != null) comicWords.Show(word, body, Vector3.up * 1.5f);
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

        bool falling = state == SkydiveState.Falling || state == SkydiveState.Pulling || state == SkydiveState.Holding || (state == SkydiveState.Towed && !towPlunges);
        if (state == SkydiveState.PlaneOpening || state == SkydiveState.OnPlane)
        {
            DrawObjective(planeWarning, Color.white);
            if (planeCrash != null && state == SkydiveState.OnPlane && planeCrash.gear.Count >= 2)
            {
                DrawMarker(planeCrash.gear[0], gunColor);
                DrawMarker(planeCrash.gear[1], parachuteColor);
            }
        }
        if (falling)
        {
            bool hasGun = interaction.hasGrappleGun;
            DrawObjective(hasGun ? parachuteObjective : gunObjective, hasGun ? parachuteColor : gunColor);
            DrawMarker(hasGun ? parachuteBox : grappleGunBox, hasGun ? parachuteColor : gunColor);
            if (debrisStorm != null) debrisStorm.DrawWarnings();

            string text = "";
            if (target != null && CanPickUp(target)) text = target == grappleGunBox ? gunPrompt : parachutePrompt;
            else if (target != null) text = grabPrompt;
            else if (state == SkydiveState.Holding) text = holdHint;
            if (state == SkydiveState.Towed && rockEscape.step == RockStep.Off && !towFades) text = rockEscape.towArrived ? plungeHint : towHint;
            interaction.DrawCrosshair(target != null, text);
        }

        if (state == SkydiveState.RockComing || state == SkydiveState.Towed) rockEscape.Draw(interaction.interactKey.ToString());

        if (flash > 0f)
        {
            GUI.color = new Color(1f, 0.85f, 0.6f, flash);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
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
        bool onPlane = state == SkydiveState.PlaneOpening || state == SkydiveState.OnPlane;
        string line = onPlane ? text : text + "    " + Mathf.Max(0, Mathf.RoundToInt(height)) + " m";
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
