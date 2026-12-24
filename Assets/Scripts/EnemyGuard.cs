using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum GuardState
{
    Patrol,
    Talking,
    Suspicious,
    Chasing,
    Searching,
    OnGuard,
    Investigating,
    Takedown,
    Asleep,
    Dead
}

/// <summary>Where a bullet hit him.</summary>
public enum GuardHitZone
{
    Head,
    Body,
    Limb
}

/// <summary>
/// One soldier. He walks his PatrolRoute (without a route he stands at his post), looks for Bond and tells the AlarmSystem.
/// He sees Bond when he is near enough, in front of him and not behind a wall. Hidden behind a purple box or hanging on a
/// purple ledge, on the way behind a box and in smoke Bond is not seen, unless this soldier was looking at him in an alarm; crouching or high above him he is seen less.
/// He walks to noises, notices comrades who lie on the ground, and can be put to sleep, shot or taken down from behind.
/// On alert the nearest soldiers chase and shoot, the others watch their posts.
/// Every reference is assigned in the Inspector.
/// </summary>
public class EnemyGuard : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Bu askerdeki Nav Mesh Agent.")]
    public NavMeshAgent agent;
    [Tooltip("Yürüyeceği rota. Boşsa nöbet yerinde durur.")]
    public PatrolRoute route;
    [Tooltip("Sahnedeki AlarmSystem.")]
    public AlarmSystem alarm;
    [Tooltip("Bu askerin 3D Audio Source'u: adım, bağırış ve ateş sesi buradan çıkar. Boşsa sessiz.")]
    public AudioSource voice;
    [Tooltip("Bu askerin mermi izi (Bullet Tracer). Boşsa mermisi görünmez.")]
    public BulletTracer tracer;
    [Tooltip("Kamyona eşya taşıyan askerde dolu (Truck Carrier). Diğerlerinde boş.")]
    public TruckCarrier carrier;

    [Header("Patrol")]
    [Tooltip("Rotaya kaçıncı noktadan başlıyor (0 = ilk). Aynı rotadaki iki askeri ayırmak için.")]
    public int firstPoint;
    public float walkSpeed = 1.4f;
    [Tooltip("Dönme hızı (derece/saniye).")]
    public float turnSpeed = 240f;
    [Tooltip("İki adım sesi arası (metre).")]
    public float stepLength = 1.4f;
    [Range(0f, 1f)] public float stepLoudness = 0.6f;
    [Tooltip("Açık: toprakta yürüyor (orman). Kapalı: taş.")]
    public bool walksOnDirt;
    [Tooltip("Rotası olmayan asker sağa sola en fazla kaç derece bakınıyor. 0 = kıpırdamaz.")]
    public float lookAroundAngle = 35f;
    [Tooltip("Bir bakınma turunun süresi (saniye).")]
    public float lookAroundTime = 8f;

    [Header("Sight")]
    [Tooltip("Bond'u en fazla kaç metreden görür. Yerdeki görüş alanı da bu değerle çizilir.")]
    public float viewDistance = 8f;
    [Tooltip("Görüş açısının tamamı (derece). Yerdeki görüş alanı da bu değerle çizilir.")]
    public float viewAngle = 70f;
    [Tooltip("Bond ayakta ve bu kadar yakındaysa arkası dönükken de fark eder (metre). Eğilerek arkasından yaklaşan Bond'u duymaz.")]
    public float nearDistance = 1f;
    [Tooltip("Alarmdayken görüş mesafesi bununla çarpılır.")]
    public float alertViewMultiplier = 1.25f;
    [Tooltip("'Watch out' durumunda görüş mesafesi bununla çarpılır.")]
    public float watchOutViewMultiplier = 1.15f;
    [Tooltip("Bond eğiliyorsa görüş mesafesi bununla çarpılır (alarmda geçerli değil).")]
    public float crouchViewMultiplier = 0.6f;
    [Tooltip("Bond kancayla çekilirken ya da askerin çok üstündeyken görüş mesafesi bununla çarpılır.")]
    public float aboveViewMultiplier = 0.4f;
    [Tooltip("Bond askerden bu kadar yukarıdaysa 'üstünde' sayılır (metre).")]
    public float aboveHeight = 2f;
    [Tooltip("En uzaktan fark etme süresi (saniye). Bond ne kadar yakınsa o kadar çabuk fark eder.")]
    public float noticeTime = 3.5f;
    [Tooltip("Dibindeyken fark etme süresi (saniye). Üstündeki sarı üçgen bu sürede kırmızı dolar.")]
    public float noticeTimeNear = 1.2f;
    [Tooltip("'Watch out' durumunda fark etme süresi bununla çarpılır.")]
    public float watchOutNoticeMultiplier = 0.6f;
    [Tooltip("Göz yüksekliği (metre).")]
    public float eyeHeight = 1.6f;
    [Tooltip("Görüşü kesen katmanlar.")]
    public LayerMask sightLayers = ~0;

    [Header("Noises")]
    [Tooltip("Ses duyunca yürümeden önce durup baktığı süre (saniye).")]
    public float listenTime = 0.8f;
    [Tooltip("Sesin geldiği yerde etrafa bakma süresi (saniye).")]
    public float investigateTime = 5f;
    [Tooltip("Sese giderken ve 'watch out' durumunda yürüme hızı bununla çarpılır.")]
    public float hurryMultiplier = 1.3f;

    [Header("Falling")]
    [Tooltip("Uyutucu mermiden sonra kaç saniye uyur. Uyanınca herkes 'watch out' durumuna geçer.")]
    public float sleepTime = 120f;
    [Tooltip("Takedown'dan sonra kaç saniye baygın kalır. 0 = uyanmaz.")]
    public float takedownSleepTime = 0f;
    [Tooltip("Bond en fazla bu kadar yakından takedown yapabilir (metre).")]
    public float takedownRange = 1.6f;
    [Tooltip("Bond askerin arkasında sayıldığı açının tamamı (derece).")]
    public float takedownAngle = 130f;
    [Tooltip("Takedown başlarken Bond ile arasındaki mesafe (metre). İki klip buna göre denk gelir.")]
    public float takedownDistance = 1.4f;
    [Tooltip("Takedown'da Bond'a göre yönü (derece): 180 = yüzü Bond'a dönük, 0 = sırtı dönük.")]
    public float takedownTurn = 180f;
    [Tooltip("Bond koşup gelene kadar geçen süre (saniye): asker bu sırada ona döner, sonra victim klibi başlar.")]
    public float takedownDelay = 1.2f;
    [Tooltip("Bond tarafı takedown'ı bitirmezse asker bu kadar saniye sonra yine de yere yatar.")]
    public float takedownTimeLimit = 12f;
    [Tooltip("Askerin Capsule Collider'ı. Yerde yatarken kapanır.")]
    public Collider body;

    [Header("Hit zones (POW > Setup Enemy Hit Zones doldurur)")]
    [Tooltip("Kafadan kaç normal mermide ölür.")]
    public int headBullets = 1;
    [Tooltip("Gövdeden kaç normal mermide ölür.")]
    public int bodyBullets = 2;
    [Tooltip("Kol ve bacaktan kaç normal mermide ölür. Karışık vuruşlar toplanır: 1 gövde + 1 kol yetmez, bir mermi daha gerekir.")]
    public int limbBullets = 3;
    [Tooltip("Kafanın Collider'ları (kemiklerde, Is Trigger açık).")]
    public List<Collider> headZones = new List<Collider>();
    [Tooltip("Gövdenin Collider'ları.")]
    public List<Collider> bodyZones = new List<Collider>();
    [Tooltip("Kolların ve bacakların Collider'ları.")]
    public List<Collider> limbZones = new List<Collider>();

    [Header("Alert")]
    public float runSpeed = 4.2f;
    [Tooltip("Bond'a bu kadar yaklaşınca durup ateş eder (metre).")]
    public float shootDistance = 9f;
    [Tooltip("Bond'u görünce ilk ateşe kadar nişan alma süresi (saniye).")]
    public float aimTime = 1.3f;
    [Tooltip("İki ateş arasındaki süre (saniye).")]
    public float shootInterval = 2f;
    [Tooltip("Bir kurşunun hasarı. Bond'un canı 100, yani 25 = dördüncü isabette ölür.")]
    public float damage = 25f;
    [Tooltip("Dibindeyken isabet ihtimali (0-1).")]
    public float hitChanceNear = 0.5f;
    [Tooltip("En uzaktayken isabet ihtimali (0-1).")]
    public float hitChanceFar = 0.2f;
    [Tooltip("Bond'u kaybettiği yerin etrafında bu kadar metre arar.")]
    public float searchRadius = 6f;

    [Header("Comic words (boş = kapalı)")]
    public string noticeWord = "?";
    public string alertWord = "!";
    public string shootWord = "BANG!";

    [Header("State (oyun sırasında izlemek için)")]
    public GuardState state = GuardState.Patrol;
    public bool seesBond;
    [Tooltip("0 = fark etmedi, 1 = gördü.")]
    public float notice;
    public int pointIndex;
    [Tooltip("Yerde yatarken: başka bir asker onu gördü.")]
    public bool isFound;
    [Tooltip("Uyanmasına kalan süre (saniye).")]
    public float sleepLeft;
    [Tooltip("Aldığı yara: 1 = öldü.")]
    public float wound;

    private Vector3 homePosition;
    private Quaternion homeRotation;
    private int direction = 1;
    private float waitLeft;
    private float sightTimer;
    private float shootTimer;
    private float searchWait;
    private float lookPhase;
    private Transform talkPartner;
    private Vector3 walkGoal;
    private Vector3 lastPlace;
    private float stepDistance;
    private bool isInvestigating;
    private Vector3 noisePlace;
    private float listenLeft;
    private float investigateLeft;
    private Vector3 takedownPlace;
    private Quaternion takedownRotation;
    private float takedownTimer;

    private const float SightStep = 0.1f;
    private const float ComradeSpace = 1.5f; // metres between two soldiers who wait at the same place

    /// <summary>He is free to talk: nothing is wrong and he is not talking already.</summary>
    public bool IsCalm
    {
        get { return isActiveAndEnabled && state == GuardState.Patrol && notice <= 0f && !alarm.isWatchOut; }
    }

    /// <summary>Asleep, dead or in Bond's hands: he sees, hears and does nothing.</summary>
    public bool IsDown
    {
        get { return state == GuardState.Takedown || IsLying; }
    }

    /// <summary>He lies on the ground.</summary>
    public bool IsLying
    {
        get { return state == GuardState.Asleep || state == GuardState.Dead; }
    }

    /// <summary>Bond has reached him: the victim clip plays (GuardAnimation).</summary>
    public bool IsTakedownFall
    {
        get { return state == GuardState.Takedown && takedownTimer >= takedownDelay; }
    }

    /// <summary>He aims at Bond now (GuardAnimation).</summary>
    public bool IsAiming
    {
        get { return !IsDown && alarm.isRunning && alarm.isAlert && seesBond; }
    }

    /// <summary>How far he sees Bond now. GuardViewCone draws the same number.</summary>
    public float CurrentViewDistance
    {
        get
        {
            float distance = viewDistance;
            if (alarm.isAlert) distance *= alertViewMultiplier;
            else
            {
                if (alarm.isWatchOut) distance *= watchOutViewMultiplier;
                if (alarm.player.isCrouching) distance *= crouchViewMultiplier;
            }
            // People seldom look up.
            bool isAbove = alarm.player.transform.position.y - transform.position.y > aboveHeight;
            if (isAbove || alarm.interaction.IsPulledUp) distance *= aboveViewMultiplier;
            return distance;
        }
    }

    /// <summary>Inside this circle he notices a standing Bond behind his back too.</summary>
    public float CurrentNearDistance
    {
        get { return alarm.player.isCrouching ? 0f : Mathf.Min(nearDistance, CurrentViewDistance); }
    }

    private void Start()
    {
        if (agent == null || alarm == null || alarm.player == null || alarm.interaction == null)
        {
            Debug.LogWarning("EnemyGuard: Agent ve Alarm Inspector'dan atanmalı (Alarm'da da Player ve Interaction). Asker çalışmaz.", this);
            enabled = false;
            return;
        }
        if (route != null && (route.points.Count == 0 || route.points.Contains(null)))
        {
            Debug.LogWarning("EnemyGuard: " + route.name + " rotasında boş nokta var. Asker yerinde durur.", this);
            route = null;
        }
        if (tracer == null) Debug.LogWarning("EnemyGuard: " + name + " için Tracer boş, mermisi görünmez.", this);
        if (body == null) Debug.LogWarning("EnemyGuard: Body boş, " + name + " yerde yatarken de yolu kapatır.", this);
        if (headZones.Count == 0 || bodyZones.Count == 0 || limbZones.Count == 0) Debug.LogWarning("EnemyGuard: " + name + " için Hit Zones boş, her vuruş gövde sayılır.", this);

        homePosition = transform.position;
        homeRotation = transform.rotation;
        agent.updateRotation = false;
        sightTimer = Random.Range(0f, SightStep); // not all soldiers look in the same frame
        lookPhase = Random.Range(0f, 1f);
        BackToStart();
    }

    /// <summary>As at the beginning of the game: at the first point of the route, or at the post.</summary>
    public void BackToStart()
    {
        if (!enabled) return;

        state = GuardState.Patrol;
        seesBond = false;
        notice = 0f;
        waitLeft = 0f;
        direction = 1;
        talkPartner = null;
        isInvestigating = false;
        isFound = false;
        sleepLeft = 0f;
        wound = 0f;
        if (body != null) body.enabled = true;
        agent.enabled = true;
        pointIndex = route != null ? firstPoint % route.points.Count : 0;
        Vector3 place = route != null ? route.points[pointIndex].position : homePosition;
        agent.Warp(place);
        lastPlace = transform.position;
        stepDistance = 0f;
        transform.rotation = homeRotation;
        if (agent.isOnNavMesh) agent.ResetPath();
        else Debug.LogWarning("EnemyGuard: " + name + " NavMesh'in üstünde değil, yürüyemez. NavMesh'i yeniden Bake et ya da askeri taşı.", this);
    }

    private void Update()
    {
        if (!alarm.isRunning)
        {
            if (!IsDown) Stop();
            return;
        }
        if (IsDown)
        {
            UpdateDown();
            return;
        }

        UpdateSight();
        UpdateSteps();

        if (alarm.isAlert)
        {
            UpdateAlert();
        }
        else
        {
            if (notice > 0f) state = GuardState.Suspicious;
            else if (isInvestigating) state = GuardState.Investigating;
            else if (state != GuardState.Talking) state = GuardState.Patrol;

            if (state == GuardState.Suspicious) LookAtBond();
            else if (state == GuardState.Investigating) Investigate();
            else if (state == GuardState.Talking) TalkStanding();
            else Patrol();
        }
    }

    private void UpdateSteps()
    {
        stepDistance += Vector3.Distance(transform.position, lastPlace);
        lastPlace = transform.position;
        if (stepDistance < stepLength) return;

        stepDistance = 0f;
        if (alarm.sounds != null && voice != null) alarm.sounds.PlaySetAt(voice, walksOnDirt ? alarm.sounds.dirtSteps : alarm.sounds.stoneSteps, stepLoudness);
    }

    // ---------- Sight ----------

    private void UpdateSight()
    {
        sightTimer -= Time.deltaTime;
        if (sightTimer <= 0f)
        {
            sightTimer += SightStep;
            seesBond = CanSeeBond();
            if (!alarm.isAlert) LookForBodies();
        }

        if (!seesBond)
        {
            notice = Mathf.MoveTowards(notice, 0f, Time.deltaTime / Mathf.Max(0.05f, noticeTime));
            return;
        }

        if (alarm.isAlert)
        {
            alarm.ReportBond(this);
            return;
        }

        if (alarm.isBondSafe) return; // the camera shows the secret place: nobody gets surer meanwhile

        // Near = soon, far = slowly. NoticeMarker shows it above him; "!" when he is sure.
        notice += Time.deltaTime / CurrentNoticeTime();
        if (notice < 1f) return;

        notice = 0f;
        alarm.Say(alertWord, HeadPosition());
        alarm.ReportBond(this);
    }

    // How long he needs from nothing to sure, with Bond where he is now.
    private float CurrentNoticeTime()
    {
        float distance = Vector3.Distance(transform.position, alarm.player.transform.position);
        float time = Mathf.Lerp(noticeTimeNear, noticeTime, distance / Mathf.Max(0.1f, viewDistance));
        if (alarm.isWatchOut) time *= watchOutNoticeMultiplier;
        return Mathf.Max(0.05f, time);
    }

    /// <summary>Bond is seen after this many seconds, if nothing changes.</summary>
    public float NoticeSecondsLeft
    {
        get { return Mathf.Clamp01(1f - notice) * CurrentNoticeTime(); }
    }

    private bool CanSeeBond()
    {
        if (!alarm.CanBeSeen(seesBond)) return false; // seesBond is still the answer of the last look

        Transform bond = alarm.player.transform;
        float distance = CurrentViewDistance;
        Vector3 toBond = bond.position - transform.position;
        if (toBond.sqrMagnitude > distance * distance) return false;

        Vector3 flat = new Vector3(toBond.x, 0f, toBond.z);
        bool veryNear = flat.magnitude < CurrentNearDistance;
        if (!veryNear && Vector3.Angle(transform.forward, flat) > viewAngle * 0.5f) return false;

        // The head or the chest is enough.
        Vector3 eyes = transform.position + Vector3.up * eyeHeight;
        return alarm.HasClearLineToBond(eyes, 0.9f, sightLayers) || alarm.HasClearLineToBond(eyes, 0.55f, sightLayers);
    }

    // A comrade on the ground, whom nobody has found yet.
    private void LookForBodies()
    {
        foreach (EnemyGuard other in alarm.guards)
        {
            if (other == null || other == this || other.isFound || !other.IsLying) continue;
            Vector3 way = other.transform.position - transform.position;
            if (way.sqrMagnitude > viewDistance * viewDistance) continue;
            if (Vector3.Angle(transform.forward, new Vector3(way.x, 0f, way.z)) > viewAngle * 0.5f) continue;

            Vector3 eyes = transform.position + Vector3.up * eyeHeight;
            Vector3 goal = other.transform.position + Vector3.up * 0.4f;
            if (alarm.DistanceToSmoke(eyes, goal) < Mathf.Infinity) continue;
            if (Physics.Linecast(eyes, goal, sightLayers, QueryTriggerInteraction.Ignore)) continue;

            other.isFound = true;
            alarm.Say(alertWord, HeadPosition());
            alarm.ReportBody(this);
            LookAt(other.transform.position);
            return;
        }
    }

    // ---------- Noises ----------

    /// <summary>He stops what he does, listens, walks there and looks around. AlarmSystem chooses who comes.</summary>
    public void HearNoise(Vector3 place)
    {
        if (!enabled || IsDown || alarm.isAlert) return;
        alarm.Say(noticeWord, HeadPosition());
        LookAt(place);
    }

    private void LookAt(Vector3 place)
    {
        isInvestigating = true;
        noisePlace = place;
        listenLeft = listenTime;
        investigateLeft = investigateTime;
        Stop();
    }

    private void Investigate()
    {
        if (listenLeft > 0f)
        {
            listenLeft -= Time.deltaTime;
            Stop();
            TurnTo(noisePlace);
            return;
        }
        // On the way he counts down too, slowly: a place he cannot reach does not hold him for ever.
        bool isThere = WalkTo(noisePlace, walkSpeed * hurryMultiplier) || !agent.isOnNavMesh;
        investigateLeft -= Time.deltaTime * (isThere ? 1f : 0.15f);
        if (isThere) transform.Rotate(0f, turnSpeed * 0.3f * Time.deltaTime, 0f);
        if (investigateLeft <= 0f) isInvestigating = false;
    }

    // ---------- Falling ----------

    /// <summary>Bond's sleep bullet: he lies down and wakes up after Sleep Time.</summary>
    public void HitBySleepBullet()
    {
        if (!enabled || IsDown) return;
        LieDown(GuardState.Asleep, sleepTime);
    }

    /// <summary>Bond's normal bullet, which flew along this line. Returns where it hit him.</summary>
    public GuardHitZone HitByBullet(Ray shot)
    {
        GuardHitZone zone = FindZone(shot);
        if (!enabled || state == GuardState.Dead || state == GuardState.Takedown) return zone;

        int bullets = zone == GuardHitZone.Head ? headBullets : zone == GuardHitZone.Body ? bodyBullets : limbBullets;
        wound += 1f / Mathf.Max(1, bullets);
        if (wound > 0.99f) // three times 1/3 is not exactly 1
        {
            LieDown(GuardState.Dead, 0f);
            return zone;
        }

        // Only wounded: he knows from where the shot came. He sees Bond much sooner now, if he can see him at all.
        if (!alarm.isAlert)
        {
            LookAt(alarm.player.transform.position);
            notice = Mathf.Max(notice, 0.5f);
        }
        return zone;
    }

    /// <summary>The line touches him within this distance. For an arm or a leg that is outside his capsule.</summary>
    public bool IsOnLine(Ray shot, float distance)
    {
        float nearest = distance;
        return IsNearer(headZones, shot, ref nearest) || IsNearer(bodyZones, shot, ref nearest) || IsNearer(limbZones, shot, ref nearest);
    }

    // The nearest zone on the line. Between two zones (beside the neck, between the legs) it counts as a limb.
    private GuardHitZone FindZone(Ray shot)
    {
        if (headZones.Count == 0 || bodyZones.Count == 0 || limbZones.Count == 0) return GuardHitZone.Body;

        float nearest = Mathf.Infinity;
        GuardHitZone zone = GuardHitZone.Limb;
        if (IsNearer(headZones, shot, ref nearest)) zone = GuardHitZone.Head;
        if (IsNearer(bodyZones, shot, ref nearest)) zone = GuardHitZone.Body;
        if (IsNearer(limbZones, shot, ref nearest)) zone = GuardHitZone.Limb;
        return zone;
    }

    private bool IsNearer(List<Collider> zones, Ray shot, ref float nearest)
    {
        bool found = false;
        foreach (Collider zone in zones)
        {
            RaycastHit hit;
            if (zone == null || !zone.Raycast(shot, out hit, 200f) || hit.distance >= nearest) continue;
            nearest = hit.distance;
            found = true;
        }
        return found;
    }

    /// <summary>Bond stands near enough behind him and he does not see him.</summary>
    public bool CanTakeDown(Vector3 bondPosition)
    {
        if (!isActiveAndEnabled || IsDown || seesBond || !alarm.isRunning) return false;
        Vector3 toBond = bondPosition - transform.position;
        if (Mathf.Abs(toBond.y) > 0.8f) return false;
        toBond.y = 0f;
        return toBond.magnitude <= takedownRange && Vector3.Angle(-transform.forward, toBond) <= takedownAngle * 0.5f;
    }

    /// <summary>Call it when Bond's attacker clip starts, with Bond already turned to the soldier.</summary>
    public void StartTakedown(Transform bond)
    {
        if (!enabled || IsDown) return;
        ForgetEverything();
        state = GuardState.Takedown;
        takedownTimer = 0f;

        Vector3 away = transform.position - bond.position;
        away.y = 0f;
        away = away.sqrMagnitude > 0.01f ? away.normalized : bond.forward;
        takedownPlace = bond.position + away * takedownDistance;
        takedownPlace.y = transform.position.y;
        NavMeshHit hit; // not through a wall
        if (agent.isOnNavMesh && NavMesh.Raycast(transform.position, takedownPlace, out hit, NavMesh.AllAreas)) takedownPlace = hit.position;
        takedownRotation = Quaternion.LookRotation(away) * Quaternion.Euler(0f, takedownTurn, 0f);
        agent.enabled = false;
        if (body != null) body.enabled = false;
    }

    /// <summary>Call it when Bond's clip ends: the soldier goes on lying there (the sleeping clip).</summary>
    public void EndTakedown()
    {
        if (state != GuardState.Takedown) return;
        transform.SetPositionAndRotation(takedownPlace, takedownRotation);
        LieDown(GuardState.Asleep, takedownSleepTime);
    }

    private void LieDown(GuardState how, float seconds)
    {
        ForgetEverything();
        state = how;
        sleepLeft = seconds;
        isFound = false;
        agent.enabled = false;
        if (body != null) body.enabled = false;
        if (alarm.subtitles != null) alarm.subtitles.Clear(transform);
    }

    private void ForgetEverything()
    {
        Stop();
        seesBond = false;
        notice = 0f;
        isInvestigating = false;
        talkPartner = null;
    }

    private void UpdateDown()
    {
        if (state == GuardState.Takedown)
        {
            // He hears Bond too late: he turns around and steps to the place where the two clips fit together.
            takedownTimer += Time.deltaTime;
            float left = takedownDelay * 0.7f - takedownTimer;
            float t = left > 0f ? Mathf.Clamp01(Time.deltaTime / (left + Time.deltaTime)) : 1f;
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, takedownPlace, t), Quaternion.Slerp(transform.rotation, takedownRotation, t));
            if (takedownTimer > takedownTimeLimit) EndTakedown();
            return;
        }
        if (state != GuardState.Asleep || sleepLeft <= 0f) return;
        sleepLeft -= Time.deltaTime;
        if (sleepLeft <= 0f) WakeUp();
    }

    private void WakeUp()
    {
        sleepLeft = 0f;
        isFound = false;
        state = GuardState.Patrol;
        if (body != null) body.enabled = true;
        agent.enabled = true;
        lastPlace = transform.position;
        alarm.Say(alertWord, HeadPosition());
        alarm.ReportWakeUp(this);
    }

    private Vector3 HeadPosition()
    {
        return transform.position + Vector3.up * (eyeHeight + 0.5f);
    }

    // ---------- Calm ----------

    private void Patrol()
    {
        if (carrier != null && !alarm.isAlert && carrier.Work()) return;
        if (route == null)
        {
            if (!WalkTo(homePosition, PatrolSpeed())) return;

            // At his post: looks slowly to the left and to the right.
            lookPhase += Time.deltaTime / Mathf.Max(0.1f, lookAroundTime);
            Turn(homeRotation * Quaternion.Euler(0f, Mathf.Sin(lookPhase * Mathf.PI * 2f) * lookAroundAngle, 0f));
            return;
        }

        // Somebody stands there already: he waits next to him, not inside him.
        Vector3 place = route.points[pointIndex].position;
        if (IsTakenByOther(place)) Stop();
        else if (!WalkTo(place, PatrolSpeed())) return;

        waitLeft += Time.deltaTime;
        if (waitLeft < route.waitTime) return;
        waitLeft = 0f;
        NextPoint();
    }

    private bool IsTakenByOther(Vector3 place)
    {
        if ((place - transform.position).sqrMagnitude > ComradeSpace * ComradeSpace) return false;
        foreach (EnemyGuard other in alarm.guards)
        {
            if (other == null || other == this || !other.isActiveAndEnabled) continue;
            if ((other.transform.position - place).sqrMagnitude < 0.8f * 0.8f && (other.transform.position - transform.position).sqrMagnitude < ComradeSpace * ComradeSpace) return true;
        }
        return false;
    }

    private float PatrolSpeed()
    {
        return alarm.isWatchOut ? walkSpeed * hurryMultiplier : walkSpeed;
    }

    private void NextPoint()
    {
        int count = route.points.Count;
        if (count < 2) return;
        if (route.isLoop)
        {
            pointIndex = (pointIndex + 1) % count;
            return;
        }
        if (pointIndex + direction < 0 || pointIndex + direction >= count) direction = -direction;
        pointIndex += direction;
    }

    /// <summary>GuardConversation stops him and turns him to the other soldier. null = the talk is over.</summary>
    public void Talk(Transform partner)
    {
        talkPartner = partner;
        if (partner != null) state = GuardState.Talking;
        else if (state == GuardState.Talking) state = GuardState.Patrol;
    }

    private void TalkStanding()
    {
        Stop();
        if (talkPartner != null) TurnTo(talkPartner.position);
        else state = GuardState.Patrol;
    }

    private void LookAtBond()
    {
        Stop();
        if (seesBond) TurnTo(alarm.player.transform.position);
    }

    // ---------- Alert ----------

    private void UpdateAlert()
    {
        talkPartner = null;
        isInvestigating = false;
        if (!alarm.IsChaser(this))
        {
            // Too far away or enough others are there: he goes to his post and watches. If he sees Bond he shoots from there.
            state = GuardState.OnGuard;
            if (seesBond) ShootStanding();
            else Patrol();
            return;
        }

        if (seesBond)
        {
            state = GuardState.Chasing;
            float distance = Vector3.Distance(transform.position, alarm.player.transform.position);
            if (distance <= shootDistance) ShootStanding();
            else WalkTo(alarm.lastSeenPosition, runSpeed);
            return;
        }

        // Runs to where Bond was seen last, then looks around there.
        shootTimer = 0f;
        if (state != GuardState.Searching)
        {
            state = GuardState.Chasing;
            if (WalkTo(alarm.lastSeenPosition, runSpeed)) StartSearch();
            return;
        }
        if (alarm.unseenTime < 0.5f)
        {
            state = GuardState.Chasing; // somebody else saw him again
            return;
        }
        searchWait -= Time.deltaTime;
        if (searchWait <= 0f) StartSearch();
        else if (agent.hasPath) FaceWalkDirection();
        else transform.Rotate(0f, turnSpeed * 0.3f * Time.deltaTime, 0f);
    }

    private void StartSearch()
    {
        state = GuardState.Searching;
        searchWait = Random.Range(2.5f, 4f);
        Vector2 offset = Random.insideUnitCircle * searchRadius;
        NavMeshHit hit;
        Vector3 place = alarm.lastSeenPosition + new Vector3(offset.x, 0f, offset.y);
        if (agent.isOnNavMesh && NavMesh.SamplePosition(place, out hit, 2f, NavMesh.AllAreas))
        {
            agent.isStopped = false;
            agent.speed = walkSpeed * 1.5f;
            walkGoal = hit.position;
            agent.SetDestination(hit.position);
        }
    }

    private void ShootStanding()
    {
        Stop();
        Transform bond = alarm.player.transform;
        TurnTo(bond.position);

        shootTimer += Time.deltaTime;
        if (shootTimer < aimTime) return;
        shootTimer = aimTime - shootInterval * Random.Range(0.85f, 1.15f);

        alarm.Say(shootWord, HeadPosition());
        alarm.PlayFrom(this, alarm.shotSounds);
        float distance = Vector3.Distance(transform.position, bond.position);
        float chance = Mathf.Lerp(hitChanceNear, hitChanceFar, distance / Mathf.Max(0.1f, viewDistance * alertViewMultiplier));
        bool isHit = Random.value <= chance && !alarm.isBondSafe;
        if (tracer != null) tracer.Fire(isHit ? alarm.BondChest : MissPlace());
        if (isHit) alarm.HurtBond(damage);
    }

    // Close past Bond, on to the next wall.
    private Vector3 MissPlace()
    {
        Vector3 eyes = transform.position + Vector3.up * eyeHeight;
        Vector3 side = Vector3.Cross(Vector3.up, alarm.BondChest - eyes).normalized * (Random.value < 0.5f ? -1f : 1f);
        Vector3 beside = alarm.BondChest + side * Random.Range(0.5f, 1.1f) + Vector3.up * Random.Range(-0.2f, 0.5f);
        Vector3 way = (beside - eyes).normalized;
        RaycastHit hit;
        if (Physics.Raycast(beside, way, out hit, 20f, sightLayers, QueryTriggerInteraction.Ignore)) return hit.point;
        return beside + way * 20f;
    }

    // ---------- Movement ----------

    /// <summary>TruckCarrier walks him with it. Returns true when he is there.</summary>
    public bool GoTo(Vector3 place, float speed)
    {
        return WalkTo(place, speed);
    }

    // Returns true when he is there.
    private bool WalkTo(Vector3 place, float speed)
    {
        if (!agent.isOnNavMesh) return false;

        Vector3 away = place - transform.position;
        if (new Vector2(away.x, away.z).magnitude < 0.4f && Mathf.Abs(away.y) < 1.5f)
        {
            Stop();
            return true;
        }

        agent.isStopped = false;
        agent.speed = speed;
        if (!agent.pathPending && (!agent.hasPath || (walkGoal - place).sqrMagnitude > 0.25f))
        {
            walkGoal = place;
            agent.SetDestination(place);
        }
        FaceWalkDirection();

        // The place itself cannot be reached (Bond stood on a box): the end of the path is good enough.
        return !agent.pathPending && agent.hasPath && agent.pathStatus != NavMeshPathStatus.PathComplete && agent.remainingDistance < 0.5f;
    }

    private void Stop()
    {
        if (!agent.enabled || !agent.isOnNavMesh || !agent.hasPath) return;
        agent.ResetPath();
        agent.velocity = Vector3.zero;
    }

    private void FaceWalkDirection()
    {
        Vector3 velocity = agent.desiredVelocity;
        velocity.y = 0f;
        if (velocity.sqrMagnitude > 0.05f) Turn(Quaternion.LookRotation(velocity));
    }

    private void TurnTo(Vector3 place)
    {
        Vector3 flat = place - transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.01f) Turn(Quaternion.LookRotation(flat));
    }

    private void Turn(Quaternion wanted)
    {
        transform.rotation = Quaternion.RotateTowards(transform.rotation, wanted, turnSpeed * Time.deltaTime);
    }

    // The view of a selected soldier in the Scene view.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = seesBond ? Color.red : new Color(0.3f, 0.6f, 1f, 1f);
        Vector3 eyes = transform.position + Vector3.up * eyeHeight;
        Vector3 last = eyes;
        for (int i = 0; i <= 12; i++)
        {
            float angle = Mathf.Lerp(-viewAngle * 0.5f, viewAngle * 0.5f, i / 12f);
            Vector3 point = eyes + Quaternion.Euler(0f, angle, 0f) * transform.forward * viewDistance;
            Gizmos.DrawLine(last, point);
            last = point;
        }
        Gizmos.DrawLine(last, eyes);
    }
}
