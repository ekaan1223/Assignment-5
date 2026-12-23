using UnityEngine;
using UnityEngine.AI;

public enum GuardState
{
    Patrol,
    Talking,
    Suspicious,
    Chasing,
    Searching,
    OnGuard
}

/// <summary>
/// One soldier. He walks his PatrolRoute (without a route he stands at his post), looks for Bond and tells the AlarmSystem.
/// He sees Bond when he is near enough, in front of him and not behind a wall. Hidden behind a purple box or hanging on a
/// purple ledge Bond is not seen. On alert the nearest soldiers chase and shoot, the others watch their posts.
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
    public float viewAngle = 90f;
    [Tooltip("Bond bu kadar yakındaysa arkası dönükken de fark eder (metre).")]
    public float nearDistance = 1.2f;
    [Tooltip("Alarmdayken görüş mesafesi bununla çarpılır.")]
    public float alertViewMultiplier = 1.5f;
    [Tooltip("En uzaktan fark etme süresi (saniye). Bond ne kadar yakınsa o kadar çabuk fark eder.")]
    public float noticeTime = 1.2f;
    [Tooltip("Göz yüksekliği (metre).")]
    public float eyeHeight = 1.6f;
    [Tooltip("Görüşü kesen katmanlar.")]
    public LayerMask sightLayers = ~0;

    [Header("Alert")]
    public float runSpeed = 4.2f;
    [Tooltip("Bond'a bu kadar yaklaşınca durup ateş eder (metre).")]
    public float shootDistance = 9f;
    [Tooltip("Bond'u görünce ilk ateşe kadar nişan alma süresi (saniye).")]
    public float aimTime = 0.9f;
    [Tooltip("İki ateş arasındaki süre (saniye).")]
    public float shootInterval = 1.6f;
    [Tooltip("Bir kurşunun hasarı. Bond'un canı 100, yani 20 = beş isabet.")]
    public float damage = 20f;
    [Tooltip("Dibindeyken isabet ihtimali (0-1).")]
    public float hitChanceNear = 0.8f;
    [Tooltip("En uzaktayken isabet ihtimali (0-1).")]
    public float hitChanceFar = 0.3f;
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

    private const float SightStep = 0.1f;

    /// <summary>He is free to talk: nothing is wrong and he is not talking already.</summary>
    public bool IsCalm
    {
        get { return isActiveAndEnabled && state == GuardState.Patrol && notice <= 0f; }
    }

    /// <summary>How far he sees now. GuardViewCone draws the same number.</summary>
    public float CurrentViewDistance
    {
        get { return viewDistance * (alarm.isAlert ? alertViewMultiplier : 1f); }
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
            Stop();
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
            if (state != GuardState.Patrol && state != GuardState.Talking && state != GuardState.Suspicious) state = GuardState.Patrol;
            if (notice > 0f) state = GuardState.Suspicious;
            else if (state == GuardState.Suspicious) state = GuardState.Patrol;

            if (state == GuardState.Suspicious) LookAtBond();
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

        // Near = at once, far = slowly. "?" when he starts to wonder, "!" when he is sure.
        if (notice <= 0f) alarm.Say(noticeWord, HeadPosition());
        float distance = Vector3.Distance(transform.position, alarm.player.transform.position);
        float time = Mathf.Lerp(0.2f, noticeTime, distance / Mathf.Max(0.1f, viewDistance));
        notice += Time.deltaTime / Mathf.Max(0.05f, time);
        if (notice < 1f) return;

        notice = 0f;
        alarm.Say(alertWord, HeadPosition());
        alarm.ReportBond(this);
    }

    private bool CanSeeBond()
    {
        if (!alarm.IsBondVisible()) return false;

        Transform bond = alarm.player.transform;
        float distance = CurrentViewDistance;
        Vector3 toBond = bond.position - transform.position;
        if (toBond.sqrMagnitude > distance * distance) return false;

        Vector3 flat = new Vector3(toBond.x, 0f, toBond.z);
        bool veryNear = flat.magnitude < nearDistance;
        if (!veryNear && Vector3.Angle(transform.forward, flat) > viewAngle * 0.5f) return false;

        // The head or the chest is enough. The player gets lower when he crouches, so low walls cover him.
        float bodyHeight = alarm.player.controller.height * bond.localScale.y;
        return HasClearLine(bond, bodyHeight * 0.9f) || HasClearLine(bond, bodyHeight * 0.55f);
    }

    private bool HasClearLine(Transform bond, float height)
    {
        RaycastHit hit;
        Vector3 eyes = transform.position + Vector3.up * eyeHeight;
        Vector3 goal = bond.position + Vector3.up * height;
        if (!Physics.Linecast(eyes, goal, out hit, sightLayers, QueryTriggerInteraction.Ignore)) return true;
        return hit.transform.IsChildOf(bond);
    }

    private Vector3 HeadPosition()
    {
        return transform.position + Vector3.up * (eyeHeight + 0.5f);
    }

    // ---------- Calm ----------

    private void Patrol()
    {
        if (route == null)
        {
            if (!WalkTo(homePosition, walkSpeed)) return;

            // At his post: looks slowly to the left and to the right.
            lookPhase += Time.deltaTime / Mathf.Max(0.1f, lookAroundTime);
            Turn(homeRotation * Quaternion.Euler(0f, Mathf.Sin(lookPhase * Mathf.PI * 2f) * lookAroundAngle, 0f));
            return;
        }

        if (!WalkTo(route.points[pointIndex].position, walkSpeed)) return;

        waitLeft += Time.deltaTime;
        if (waitLeft < route.waitTime) return;
        waitLeft = 0f;
        NextPoint();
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
        if (Random.value <= chance) alarm.HurtBond(damage);
    }

    // ---------- Movement ----------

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
        if (!agent.isOnNavMesh || !agent.hasPath) return;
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
