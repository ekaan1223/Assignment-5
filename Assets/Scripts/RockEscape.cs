using System.Collections.Generic;
using UnityEngine;

public enum RockStep
{
    Off,
    LookAtRock,
    LookAtBond,
    Aim
}

public enum RockResult
{
    Waiting,
    Hooked,
    TowHooked,
    Hit
}

/// <summary>One rock that flies at Bond, and the rock he hooks to get out of its way.</summary>
[System.Serializable]
public class RockEvent
{
    [Tooltip("E'ye basılacakken ekranda çıkan yazı.")]
    public string text = "HOOK THE ROCK!";
    [Tooltip("Bond'a çarpmaya gelen kaya.")]
    public Transform crashRock;
    [Tooltip("Kancayı atacağı kaya.")]
    public Transform hookRock;
    [Tooltip("Çarpacak kayanın geldiği yön: paraşüte göre kaç derece yanda (artı = sağ) ve kaç derece yukarıda.")]
    public Vector2 rockAngle = new Vector2(75f, 20f);
    [Tooltip("Tutunulacak kayanın yönü: paraşüte göre kaç derece yanda (artı = sağ) ve kaç derece yukarıda.")]
    public Vector2 hookAngle = new Vector2(-35f, 10f);
}

/// <summary>
/// The danger scenes on the way to the parachute. Time slows down, the camera shows the danger, then Bond, then it turns to
/// what he can hook while spy vision is on, and the hook key has to be pressed in time.
/// First the rocks in "Rocks", one after the other. Last a wall of rubble closes the way in front of him, and a piece
/// comes from behind: hooked in time, it brushes past, breaks through the wall and tows him on the rope to the parachute.
/// Too late: the danger hits him and he falls on. SkydiveIntro starts it, moves it and does what follows.
/// Everything here is a child of the rubble root, so it falls together with Bond. Every reference is assigned in the Inspector.
/// </summary>
public class RockEscape : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public PlayerController player;
    [Tooltip("Main Camera'daki Third Person Camera.")]
    public ThirdPersonCamera cameraRig;
    [Tooltip("Main Camera.")]
    public Camera viewCamera;
    [Tooltip("Main Camera'daki Spy Vision. Boşsa casus görüşü açılmaz.")]
    public SpyVision spyVision;
    [Tooltip("Sahnedeki GameAudio objesi. Boşsa duvara çarpma sesi çalmaz.")]
    public GameAudio sounds;

    [Header("When (oyun saniyesi)")]
    [Tooltip("Kanca silahı alındıktan sonra ilk kayaya kadar serbest düşüş.")]
    public float freeFallTime = 8f;
    [Tooltip("İki tehlike arasındaki süre.")]
    public float gapTime = 1.8f;

    [Header("Time (gerçek saniye)")]
    [Tooltip("Zamanın hızı. 0.1 = on kat yavaş.")]
    public float slowTime = 0.12f;
    [Tooltip("Kameranın tehlikeyi gösterdiği süre.")]
    public float rockLookTime = 1.4f;
    [Tooltip("Kameranın Bond'u gösterdiği süre.")]
    public float bondLookTime = 1.1f;
    [Tooltip("Kameranın bir yerden öbürüne geçiş süresi.")]
    public float cameraMoveTime = 0.5f;
    [Tooltip("E'ye basmak için verilen süre. Büyük = kolay.")]
    public float pressTime = 2f;

    [Header("Rocks")]
    [Tooltip("Sırayla gelen kayalar.")]
    public List<RockEvent> rocks = new List<RockEvent>();
    [Tooltip("Çarpacak kaya Bond'dan bu kadar uzakta başlar (metre).")]
    public float rockStartDistance = 70f;
    [Tooltip("Tehlikenin ortası Bond'a bu kadar yaklaşınca çarpmış olur (metre).")]
    public float rockHitDistance = 2.5f;
    [Tooltip("Tutunulacak kayanın uzaklığı (metre).")]
    public float hookDistance = 22f;
    [Tooltip("Bir çarpmanın hasarı. Toplam can Player Health'te.")]
    public float damage = 30f;
    [Tooltip("Kayanın dönme hızı (derece/saniye).")]
    public float spin = 220f;
    [Tooltip("Kurtulunca kayanın uçup gittiği süre (saniye). Gap Time'dan kısa olsun.")]
    public float flyPastTime = 1.4f;

    [Header("Wall and tow (son tehlike)")]
    [Tooltip("Önü kapatan çöplerin ana objesi. Boşsa son tehlike gelmez.")]
    public Transform wall;
    [Tooltip("Duvarın parçaları. Çekilirken delinip savrulurlar.")]
    public List<Transform> wallPieces = new List<Transform>();
    [Tooltip("Çarpınca parçaların Bond'un gittiği yöne savrulma payı (en az, en çok). 1 = kamyon kadar hızlı.")]
    public Vector2 wallForward = new Vector2(0.35f, 0.8f);
    [Tooltip("Parçaların çarpma noktasından etrafa savrulma hızı (metre/saniye, en az ve en çok).")]
    public Vector2 wallSideways = new Vector2(6f, 16f);
    [Tooltip("Parçaların aşağı savrulma hızı (metre/saniye, en az ve en çok).")]
    public Vector2 wallDown = new Vector2(4f, 14f);
    [Tooltip("Savrulan parçaların aşağı doğru hızlanması.")]
    public float wallGravity = 10f;
    [Tooltip("Savrulan parçalar bu kadar saniye sonra kaybolur.")]
    public float wallFlyTime = 5f;
    [Tooltip("Arkadan gelen, kanca atılınca Bond'u paraşüte çeken parça.")]
    public Transform towPiece;
    [Tooltip("Tow Piece'in içindeki kamyon modeli. Son düşüşte tam yerdeki kamyonun yerine oturması için.")]
    public Transform towModel;
    public string towText = "HOOK THE TRUCK!";
    [Tooltip("Parça Bond'un arkasında bu kadar uzakta başlar (metre).")]
    public float towStartDistance = 60f;
    [Tooltip("E'ye basma süresi biterken parçanın Bond'a uzaklığı (metre).")]
    public float towNearDistance = 14f;
    [Tooltip("Parça Bond'un bu kadar yanından geçer (metre).")]
    public float towSide = 3f;
    [Tooltip("İpin boyu (metre).")]
    public float ropeLength = 10f;
    [Tooltip("Çekilmenin ilk hızı (metre/saniye).")]
    public float towStartSpeed = 40f;
    [Tooltip("Çekilmenin en yüksek hızı (metre/saniye).")]
    public float towSpeed = 110f;
    [Tooltip("Çöp duvarına kadar hızlanma.")]
    public float towAcceleration = 35f;
    [Tooltip("Yay çizerek düşerken hızlanma. En yüksek hıza (Tow Speed) ulaşınca durur, düşüş aynı hızla yere kadar sürer.")]
    public float diveAcceleration = 15f;
    [Tooltip("Parça paraşütün bu kadar yanından geçer (metre).")]
    public float passSide = 4f;
    [Tooltip("Bond bırakınca parçanın tek başına düşmeye devam ettiği süre (saniye). Sonra kaybolur.")]
    public float towFreeTime = 8f;
    [Tooltip("İpin sertliği. Büyük = Bond hemen çekilir, küçük = lastik gibi.")]
    public float ropeGrip = 12f;
    [Tooltip("Çekilmenin başında kameranın parçayı takip ettiği süre (saniye). Sonra fare serbest.")]
    public float towLookTime = 2.5f;
    [Tooltip("Bond paraşüte bu kadar yaklaşınca son E gelir: zaman yavaşlar, basınca paraşüte kanca atar (metre). Süresi: Press Time.")]
    public float grappleDistance = 80f;
    public string grappleText = "GRAPPLE THE PARACHUTE!";

    [Header("Camera")]
    [Tooltip("Kayayı gösterirken kameranın yeri (metre): x = yan, y = yukarı, z = kayanın arkasına.")]
    public Vector3 rockCamera = new Vector3(4f, 3f, 8f);
    [Tooltip("Bond'u gösterirken kameranın yeri (metre): x = yan, y = yukarı, z = Bond'un önüne.")]
    public Vector3 bondCamera = new Vector3(2.2f, 0.5f, 2.8f);
    [Tooltip("Önü kapatan çöpleri gösterirken kameranın Bond'a göre yeri (metre): x = yan, y = yukarı, z = öne (eksi = arkasında).")]
    public Vector3 wallCamera = new Vector3(-2.2f, 1.5f, -5f);

    [Header("Look")]
    public int textFontSize = 34;
    [Tooltip("Tuşun yazıldığı dairenin çapı (piksel). Dışındaki halka süre bitince buna değer.")]
    public float keySize = 84f;
    [Tooltip("Halkanın başlangıç çapı (piksel).")]
    public float ringSize = 280f;
    public Color ringColor = new Color(1f, 0.85f, 0.1f, 1f);
    [Tooltip("Süre biterken halkanın rengi.")]
    public Color lateColor = new Color(1f, 0.2f, 0.1f, 1f);

    [Header("State (oyun sırasında izlemek için)")]
    public RockStep step = RockStep.Off;
    [Tooltip("Sıradaki tehlike. Kayalardan sonraki = önü kapatan çöpler.")]
    public int index;
    [Tooltip("Sıradaki tehlikeye kalan süre (saniye).")]
    public float waitLeft;
    [Tooltip("Açıkken yanan enkaz gelmez.")]
    public bool stormOff;
    [Tooltip("Bond'un döndüğü yön (derece).")]
    public float bodyYaw;
    [Tooltip("Tehlikenin Bond'u ittiği yön.")]
    public Vector3 hitDirection;
    [Tooltip("E için kalan sürenin payı. 1 = yeni başladı, 0 = bitti.")]
    public float timeShare;
    [Tooltip("Çekilmenin süresi ve şu anki hızı.")]
    public float towTime;
    public float towSpeedNow;
    public Vector3 towDirection;
    [Tooltip("Parça paraşütü geçti, yere çakılıyor.")]
    public bool towArrived;

    private float time;
    private Transform danger; // what comes at him
    private Transform hook; // what he has to hook
    private Vector3 dangerSide; // from Bond to where the danger comes from
    private Vector3 hookSide;
    private Vector3 ahead; // level, towards the parachute
    private Transform flying;
    private Vector3 flyingVelocity;
    private float flyingLeft;
    private Vector3[] wallHome;
    private Quaternion[] wallHomeTurn;
    private Vector3[] wallVelocity;
    private Vector3[] wallSpin; // degrees per second
    private float[] wallDelay; // the far pieces fly a moment later
    private float wallLeft;
    private float wallDistance;
    private float towDone;
    private Vector3 towEnd;
    // The bend: down = curveStart * x + curve * x * x, where x is the level way since the bend began.
    private bool towBends;
    private Vector3 curveAhead;
    private float curveStart;
    private float curve;
    private float curveWay;
    private float towFreeLeft;
    private bool grappleCame; // only once in every tow
    private bool plunges; // the last way down to the ground, straight
    private float plungeLeft; // meters
    private Vector3 plungeEnd;
    private Quaternion plungeTurn;
    private Transform towParent;
    private Texture2D ringTexture;
    private Texture2D discTexture;
    private GUIStyle textStyle;

    private void Awake()
    {
        bool ready = player != null && cameraRig != null && viewCamera != null;
        foreach (RockEvent rock in rocks) ready = ready && rock.crashRock != null && rock.hookRock != null;
        if (!ready)
        {
            Debug.LogWarning("RockEscape: Player, Camera Rig, View Camera ve Rocks içindeki kayalar Inspector'dan atanmalı. Kaya sahneleri oynamaz.", this);
            enabled = false;
            return;
        }
        if (spyVision == null) Debug.LogWarning("RockEscape: Spy Vision boş, sahnelerde casus görüşü açılmaz.", this);
        if (sounds == null) Debug.LogWarning("RockEscape: Sounds boş, kamyonun duvara çarpma sesi çalmaz.", this);
        if (!HasWall()) Debug.LogWarning("RockEscape: Wall ya da Tow Piece boş, önü kapatan çöpler gelmez ve Bond paraşüte çekilmez.", this);

        if (towPiece != null) towParent = towPiece.parent;
        wallHome = new Vector3[wallPieces.Count];
        wallHomeTurn = new Quaternion[wallPieces.Count];
        wallVelocity = new Vector3[wallPieces.Count];
        wallSpin = new Vector3[wallPieces.Count];
        wallDelay = new float[wallPieces.Count];
        for (int i = 0; i < wallPieces.Count; i++)
        {
            wallHome[i] = wallPieces[i].localPosition;
            wallHomeTurn[i] = wallPieces[i].localRotation;
        }
        ResetRocks();
    }

    // The level was restarted in the middle of a scene: the next one must not start slow.
    private void OnDisable()
    {
        if (step != RockStep.Off) EndSlow();
    }

    private bool HasWall()
    {
        return wall != null && towPiece != null;
    }

    private bool IsWall()
    {
        return index >= rocks.Count;
    }

    /// <summary>A new fall: everything can come again.</summary>
    public void ResetRocks()
    {
        if (step != RockStep.Off) EndSlow();
        step = RockStep.Off;
        index = 0;
        waitLeft = freeFallTime;
        stormOff = false;
        flying = null;
        towFreeLeft = 0f;
        wallLeft = 0f;
        foreach (RockEvent rock in rocks)
        {
            rock.crashRock.gameObject.SetActive(false);
            rock.hookRock.gameObject.SetActive(false);
        }
        if (!HasWall()) return;
        wall.gameObject.SetActive(false);
        towPiece.gameObject.SetActive(false);
        plunges = false;
        if (towPiece.parent != towParent) towPiece.SetParent(towParent, true);
    }

    /// <summary>Called every frame while he falls with the hook gun. True when the next danger comes.</summary>
    public bool ShouldStart()
    {
        if (index >= rocks.Count + (HasWall() ? 1 : 0)) return false;
        waitLeft -= Time.deltaTime;
        return waitLeft <= 0f;
    }

    public void Begin(Vector3 middle, Vector3 parachute)
    {
        step = RockStep.LookAtRock;
        time = 0f;
        timeShare = 1f;
        stormOff = true;

        // All directions are measured from the way to the parachute, so every hook also brings him closer to it.
        Vector3 way = parachute - middle;
        float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        ahead = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        if (IsWall())
        {
            danger = wall;
            hook = towPiece;
            dangerSide = ahead;
            bodyYaw = yaw;
            wall.rotation = Quaternion.LookRotation(ahead);
            towPiece.rotation = wall.rotation;
            wallLeft = 0f;
            for (int i = 0; i < wallPieces.Count; i++)
            {
                wallPieces[i].localPosition = wallHome[i];
                wallPieces[i].localRotation = wallHomeTurn[i];
            }
        }
        else
        {
            RockEvent rock = rocks[index];
            danger = rock.crashRock;
            hook = rock.hookRock;
            dangerSide = Quaternion.Euler(-rock.rockAngle.y, yaw + rock.rockAngle.x, 0f) * Vector3.forward;
            hookSide = Quaternion.Euler(-rock.hookAngle.y, yaw + rock.hookAngle.x, 0f) * Vector3.forward;
            bodyYaw = yaw + rock.hookAngle.x;
        }
        hitDirection = -dangerSide;
        PlaceThings(middle, 0f);
        danger.gameObject.SetActive(true);
        hook.gameObject.SetActive(true);
    }

    // share: 0 = just started, 1 = it hits him.
    private void PlaceThings(Vector3 middle, float share)
    {
        wallDistance = Mathf.Lerp(rockStartDistance, rockHitDistance, share);
        danger.position = middle + dangerSide * wallDistance;
        if (IsWall())
        {
            Vector3 right = Vector3.Cross(Vector3.up, ahead);
            hook.position = middle - ahead * Mathf.Lerp(towStartDistance, towNearDistance, share) + right * towSide + Vector3.up * 0.5f;
        }
        else
        {
            hook.position = middle + hookSide * hookDistance;
            danger.Rotate(new Vector3(0.6f, 1f, 0.3f), spin * Time.deltaTime, Space.World);
        }
    }

    /// <summary>Called every frame until it returns something else than Waiting. "pressed" = the hook key.</summary>
    public RockResult Move(Vector3 middle, bool pressed)
    {
        Time.timeScale = slowTime; // every frame, because the pause menu sets it back to 1
        time += Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        float aimStart = rockLookTime + bondLookTime + cameraMoveTime;
        float wholeTime = aimStart + pressTime;
        PlaceThings(middle, time / wholeTime);
        MoveCamera(middle);

        if (time < rockLookTime) step = RockStep.LookAtRock;
        else if (time < rockLookTime + bondLookTime) step = RockStep.LookAtBond;
        else
        {
            step = RockStep.Aim;
            if (spyVision != null) spyVision.forceOn = true;
        }
        if (time < aimStart) return RockResult.Waiting; // the key counts from the moment it is shown

        timeShare = 1f - (time - aimStart) / Mathf.Max(0.01f, pressTime);
        if (!pressed && time < wholeTime) return RockResult.Waiting;

        // What looked slow is its real speed now.
        float speed = rockStartDistance / Mathf.Max(0.01f, wholeTime * slowTime);
        bool wasWall = IsWall();
        EndSlow();
        step = RockStep.Off;
        index++;
        waitLeft = gapTime;
        if (!wasWall)
        {
            LetFly(danger, -dangerSide * speed);
            if (!pressed && !HasWall() && index >= rocks.Count) stormOff = false;
            return pressed ? RockResult.Hooked : RockResult.Hit;
        }
        if (pressed)
        {
            StartTow(middle);
            return RockResult.TowHooked;
        }
        // Missed: the wall breaks on him and the piece flies on without him. The storm goes on until the parachute.
        BreakWall(middle, -ahead * speed);
        LetFly(towPiece, ahead * towSpeed);
        stormOff = false;
        return RockResult.Hit;
    }

    private void EndSlow()
    {
        Time.timeScale = player.isSlowMotion ? player.slowMotionScale : 1f;
        cameraRig.shotAmount = 0f;
        if (spyVision != null) spyVision.forceOn = false;
    }

    private void MoveCamera(Vector3 middle)
    {
        Quaternion body = Quaternion.Euler(0f, bodyYaw, 0f);
        Vector3 firstPlace;
        Vector3 firstLook;
        if (IsWall())
        {
            // Over Bond's shoulder to the closed way.
            firstPlace = middle + body * wallCamera;
            firstLook = danger.position;
        }
        else
        {
            // Behind the rock, over it to Bond.
            Vector3 side = Vector3.Cross(Vector3.up, dangerSide).normalized;
            firstPlace = danger.position + dangerSide * rockCamera.z + side * rockCamera.x + Vector3.up * rockCamera.y;
            firstLook = danger.position - dangerSide * 6f;
        }

        // In front of Bond, who is turning to the rock he can hook. At the wall the piece comes up behind him.
        Vector3 bondPlace = middle + body * bondCamera;
        Vector3 bondLook = IsWall() ? Vector3.Lerp(middle, hook.position, 0.05f) : middle;

        float toBond = Blend(rockLookTime);
        cameraRig.shotPosition = Vector3.Lerp(firstPlace, bondPlace, toBond);
        cameraRig.shotRotation = Quaternion.Slerp(Quaternion.LookRotation(firstLook - firstPlace), Quaternion.LookRotation(bondLook - bondPlace), toBond);
        cameraRig.shotAmount = Blend(0f) * (1f - Blend(rockLookTime + bondLookTime));

        // The normal camera already waits, turned to what he can hook.
        LookAt(middle, hook.position, 360f);
    }

    /// <summary>Turns the normal camera towards a point by at most this many degrees.</summary>
    public void LookAt(Vector3 middle, Vector3 point, float degrees)
    {
        Vector3 way = point - middle - Vector3.up * 0.6f;
        float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        float pitch = -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
        cameraRig.TurnTowards(yaw, pitch, degrees);
    }

    private float Blend(float start)
    {
        return Mathf.SmoothStep(0f, 1f, (time - start) / Mathf.Max(0.01f, cameraMoveTime));
    }

    // ---------- Towed to the parachute ----------

    private void StartTow(Vector3 middle)
    {
        towTime = 0f;
        towDone = 0f;
        towBends = false;
        towArrived = false;
        grappleCame = false;
        towSpeedNow = towStartSpeed;
        towDirection = ahead;
        wallDistance += Vector3.Dot(middle - towPiece.position, ahead); // from the piece to the wall
    }

    /// <summary>
    /// Moves the piece, and Bond on the rope behind it. Returns the new middle of Bond.
    /// First straight past him and through the wall, then in one long bend past the parachute and on down to the ground.
    /// </summary>
    public Vector3 MoveTow(Vector3 middle, Vector3 parachute, bool ropeHolds)
    {
        float dt = Time.deltaTime;
        towTime += dt;
        towEnd = parachute + Vector3.Cross(Vector3.up, ahead) * passSide + Vector3.up * 2.5f;
        if (plunges)
        {
            // On the last 60 m it turns to the pose of the wreck on the ground.
            plungeLeft = Mathf.Max(0f, plungeLeft - towSpeedNow * dt);
            towPiece.position = plungeEnd - towDirection * plungeLeft;
            towPiece.rotation = Quaternion.Slerp(plungeTurn, Quaternion.LookRotation(towDirection), plungeLeft / 60f);
        }
        else if (towBends)
        {
            MoveOnBend(dt);
            if (Vector3.Dot(towEnd - towPiece.position, towDirection) < 0f) towArrived = true;
        }
        else
        {
            towSpeedNow = Mathf.MoveTowards(towSpeedNow, towSpeed, towAcceleration * dt);
            float distance = towSpeedNow * dt;
            towDone += distance;
            towPiece.position += towDirection * distance;
            towPiece.rotation = Quaternion.Slerp(towPiece.rotation, Quaternion.LookRotation(towDirection), 1f - Mathf.Exp(-3f * dt));
            if (towDone > wallDistance - 3f && wall.gameObject.activeSelf && wallLeft <= 0f) BreakWall(towPiece.position, ahead * towSpeedNow);
            if (towDone > wallDistance) StartBend();
        }

        // The rope only pulls when it is tight.
        Vector3 fromPiece = middle - towPiece.position;
        if (!ropeHolds || fromPiece.magnitude <= ropeLength) return middle;
        float grip = Mathf.Max(ropeGrip, towSpeedNow * 0.2f); // so he does not stay far behind when it is very fast
        return Vector3.Lerp(middle, towPiece.position + fromPiece.normalized * ropeLength, 1f - Mathf.Exp(-grip * dt));
    }

    /// <summary>
    /// He missed the parachute: the piece comes down straight, in the direction the wreck on the ground looks, and ends exactly in its place.
    /// It leaves the rubble, which is hidden now.
    /// </summary>
    public void StartPlunge(Transform wreck, float height, float angle)
    {
        plunges = true;
        towPiece.SetParent(null, true);
        towSpeedNow = towSpeed;
        towDirection = Quaternion.Euler(angle, Mathf.Atan2(wreck.forward.x, wreck.forward.z) * Mathf.Rad2Deg, 0f) * Vector3.forward;
        plungeLeft = height / Mathf.Sin(angle * Mathf.Deg2Rad);
        plungeTurn = wreck.rotation * Quaternion.Inverse(towModel.localRotation);
        plungeEnd = wreck.position - plungeTurn * towModel.localPosition;
        towPiece.SetPositionAndRotation(plungeEnd - towDirection * plungeLeft, Quaternion.LookRotation(towDirection));
    }

    public bool HasLanded
    {
        get { return plunges && plungeLeft <= 0f; }
    }

    /// <summary>True once, when he comes near the parachute. The key and the slow time are the same as at the rocks.</summary>
    public bool ShouldGrapple(Vector3 middle, Transform parachute)
    {
        if (grappleCame || !towBends) return false;
        if (!towArrived && Vector3.Distance(middle, parachute.position) > grappleDistance) return false;

        grappleCame = true;
        step = RockStep.Aim;
        hook = parachute;
        time = 0f;
        timeShare = 1f;
        return true;
    }

    /// <summary>Called every frame until it returns something else than Waiting. Hit = too late: the piece takes him past the parachute.</summary>
    public RockResult MoveGrapple(Vector3 middle, bool pressed)
    {
        Time.timeScale = slowTime; // every frame, because the pause menu sets it back to 1
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        time += dt;
        timeShare = 1f - time / Mathf.Max(0.01f, pressTime);
        if (spyVision != null) spyVision.forceOn = true;
        LookAt(middle, hook.position, 500f * dt);
        if (!pressed && time < pressTime) return RockResult.Waiting;

        EndSlow();
        step = RockStep.Off;
        return pressed ? RockResult.Hooked : RockResult.Hit;
    }

    // Finds the bend (a parabola) that begins level, like the piece flies now, and goes past the parachute.
    private void StartBend()
    {
        towBends = true;
        curveWay = 0f;
        Vector3 way = towEnd - towPiece.position;
        float down = -way.y;
        way.y = 0f;
        float level = Mathf.Max(20f, way.magnitude);
        curveAhead = way.magnitude > 1f ? way.normalized : ahead;

        // Not too flat and not too sharp. When the parachute is higher or almost straight below, the piece only comes near it.
        curve = Mathf.Clamp(down / (level * level), 0.0006f, 0.03f);
        curveStart = Mathf.Clamp((down - curve * level * level) / level, -0.4f, 0.5f);
    }

    // Faster and faster up to towSpeed, then on with that speed. The way itself never changes.
    private void MoveOnBend(float dt)
    {
        towSpeedNow = Mathf.MoveTowards(towSpeedNow, towSpeed, diveAcceleration * dt);
        towDirection = (curveAhead + Vector3.down * (curveStart + 2f * curve * curveWay)).normalized;
        float step = towSpeedNow * dt * Vector3.Dot(towDirection, curveAhead);
        float down = curveStart * step + curve * (2f * curveWay + step) * step;
        curveWay += step;
        towPiece.position += curveAhead * step + Vector3.down * down;
        towPiece.rotation = Quaternion.Slerp(towPiece.rotation, Quaternion.LookRotation(towDirection, ahead), 1f - Mathf.Exp(-3f * dt));
    }

    /// <summary>He let go of the rope: the piece falls on without him, on the same way.</summary>
    public void EndTow(Vector3 middle)
    {
        if (wall.gameObject.activeSelf && wallLeft <= 0f) BreakWall(middle, ahead * 30f); // the way is free for him
        if (step != RockStep.Off) EndSlow();
        step = RockStep.Off;
        if (!towBends) StartBend();
        towFreeLeft = towFreeTime;
    }

    // ---------- What flies away ----------

    private void LetFly(Transform piece, Vector3 velocity)
    {
        if (flying != null) flying.gameObject.SetActive(false);
        flying = piece;
        flyingVelocity = velocity;
        flyingLeft = flyPastTime;
    }

    // The pieces fly on the way of what hit them, away from that point and down. The near ones first and fastest.
    private void BreakWall(Vector3 point, Vector3 velocity)
    {
        wallLeft = wallFlyTime;
        if (sounds != null) sounds.PlayTruckCrash();
        for (int i = 0; i < wallPieces.Count; i++)
        {
            Vector3 away = Vector3.ProjectOnPlane(wallPieces[i].position - point, ahead);
            float near = 1f / (1f + away.magnitude * 0.1f);
            Vector3 side = (away.normalized + Random.insideUnitSphere * 0.5f) * Random.Range(wallSideways.x, wallSideways.y);
            wallVelocity[i] = velocity * (Random.Range(wallForward.x, wallForward.y) * near) + side + Vector3.down * Random.Range(wallDown.x, wallDown.y);
            wallSpin[i] = Random.onUnitSphere * Random.Range(90f, 420f);
            wallDelay[i] = away.magnitude * 0.015f;
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (flying != null)
        {
            flying.position += flyingVelocity * dt;
            flying.Rotate(new Vector3(0.6f, 1f, 0.3f), spin * dt, Space.World);
            flyingLeft -= dt;
            if (flyingLeft <= 0f)
            {
                flying.gameObject.SetActive(false);
                flying = null;
            }
        }
        if (towFreeLeft > 0f)
        {
            MoveOnBend(dt);
            towFreeLeft -= dt;
            if (towFreeLeft <= 0f) towPiece.gameObject.SetActive(false);
        }
        if (wallLeft > 0f)
        {
            for (int i = 0; i < wallPieces.Count; i++)
            {
                wallDelay[i] -= dt;
                if (wallDelay[i] > 0f) continue;
                wallVelocity[i] += Vector3.down * (wallGravity * dt);
                wallPieces[i].position += wallVelocity[i] * dt;
                wallPieces[i].Rotate(wallSpin[i] * dt, Space.World);
            }
            wallLeft -= dt;
            if (wallLeft <= 0f) wall.gameObject.SetActive(false);
        }
    }

    // ---------- On the screen ----------

    /// <summary>The key on the rock, with a ring that closes around it. SkydiveIntro calls it from OnGUI.</summary>
    public void Draw(string key)
    {
        bool grapple = hook == null || (hook != towPiece && IsWall());
        if (step != RockStep.Aim || (!grapple && time < rockLookTime + bondLookTime + cameraMoveTime)) return;
        if (ringTexture == null) MakeTextures();

        Vector3 screen = viewCamera.WorldToScreenPoint(hook.position);
        if (screen.z < 0f) return;
        Vector2 center = new Vector2(screen.x, Screen.height - screen.y);
        Color color = Color.Lerp(lateColor, ringColor, timeShare * 2f);

        DrawTexture(center, Mathf.Lerp(keySize, ringSize, timeShare), ringTexture, color);
        DrawTexture(center, keySize, discTexture, Color.black);
        DrawTexture(center, keySize, ringTexture, color);
        DrawText(new Rect(center.x - 60f, center.y - 40f, 120f, 80f), key, Mathf.RoundToInt(keySize * 0.55f), Color.white);
        DrawText(new Rect(0f, Screen.height * 0.75f, Screen.width, textFontSize * 2f), grapple ? grappleText : IsWall() ? towText : rocks[index].text, textFontSize, color);
        GUI.color = Color.white;
    }

    private void DrawTexture(Vector2 center, float size, Texture2D texture, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), texture);
    }

    private void DrawText(Rect rect, string line, int size, Color color)
    {
        GUI.color = Color.white;
        textStyle.fontSize = size;
        textStyle.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), line, textStyle);
        textStyle.normal.textColor = color;
        GUI.Label(rect, line, textStyle);
    }

    private void MakeTextures()
    {
        textStyle = new GUIStyle(GUI.skin.label);
        textStyle.alignment = TextAnchor.MiddleCenter;
        textStyle.fontStyle = FontStyle.Bold;

        int size = 256;
        ringTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        discTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        ringTexture.wrapMode = TextureWrapMode.Clamp;
        discTexture.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float fromMiddle = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * size * 0.5f);
                float disc = Mathf.Clamp01(size * 0.5f - 1f - fromMiddle);
                float hole = Mathf.Clamp01(size * 0.5f - 14f - fromMiddle);
                discTexture.SetPixel(x, y, new Color(1f, 1f, 1f, disc * 0.75f));
                ringTexture.SetPixel(x, y, new Color(1f, 1f, 1f, disc - hole));
            }
        }
        ringTexture.Apply();
        discTexture.Apply();
    }
}
