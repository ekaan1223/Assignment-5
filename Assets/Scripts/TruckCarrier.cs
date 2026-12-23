using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The second job of a soldier: he walks into the castle, takes a document or a hostage and carries it behind the truck, again
/// and again while the truck is being loaded (PrisonTruck). His EnemyGuard asks him whenever nothing is wrong. On an alarm,
/// asleep, dead or in Bond's hands he lets go of what he carries, and Bond can take it from the ground.
/// Every reference is assigned in the Inspector.
/// </summary>
[DefaultExecutionOrder(50)] // after the Animator, so what he carries does not lag behind
public class TruckCarrier : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public EnemyGuard guard;
    public PrisonTruck truck;
    [Tooltip("Rehinenin durduğu yer: askerin omuz kemiğinin altında boş bir obje.")]
    public Transform hostagePoint;
    [Tooltip("Belgenin durduğu yer: askerin göğsünün önünde boş bir obje.")]
    public Transform documentPoint;

    [Header("Carrying")]
    [Tooltip("Açık: önce rehinelere gider. Kapalı: önce belgelere.")]
    public bool prefersHostages;
    [Tooltip("Boş giderken hızı (metre/saniye).")]
    public float walkSpeed = 2f;
    [Tooltip("Bir şey taşırken hızı (metre/saniye).")]
    public float carrySpeed = 1.5f;
    [Tooltip("Bu kadar yakından alır (metre).")]
    public float reach = 2f;
    [Tooltip("Alırken ve bırakırken durduğu süre (saniye).")]
    public float handTime = 1f;

    [Header("State (oyun sırasında izlemek için)")]
    public Hostage hostage;
    public IntelItem document;
    public bool isCarrying;

    private Vector3 place;
    private float handLeft;
    private float searchLeft;
    private readonly List<Component> cannotReach = new List<Component>();

    private void Start()
    {
        if (guard != null && guard.alarm != null && truck != null && truck.unloadPlace != null && hostagePoint != null && documentPoint != null) return;
        Debug.LogWarning("TruckCarrier: Guard (ve Alarm'ı), Truck (ve Unload Place'i), Hostage Point ve Document Point Inspector'dan atanmalı. Asker bir şey taşımaz.", this);
        enabled = false;
    }

    /// <summary>He is on his way to this hostage or document, or carries it.</summary>
    public bool HasTarget(Component target)
    {
        return target != null && (target == hostage || target == document);
    }

    /// <summary>Nothing in his hands and nothing planned. PrisonTruck calls it when the time starts again.</summary>
    public void ResetCarrier()
    {
        ForgetTarget();
        cannotReach.Clear();
        searchLeft = 0f;
    }

    /// <summary>EnemyGuard calls it every frame while all is calm. False = no work, he goes to his post.</summary>
    public bool Work()
    {
        if (!enabled || !truck.IsLoading) return false;
        if (!IsTargetThere()) ForgetTarget();
        if (hostage == null && document == null && !FindTarget()) return false;

        if (handLeft > 0f)
        {
            handLeft -= Time.deltaTime;
            return true;
        }
        if (isCarrying)
        {
            if (!guard.GoTo(truck.unloadPlace.position, carrySpeed)) return true;
            if (hostage != null) truck.Load(hostage);
            else truck.Load(document);
            ForgetTarget();
            handLeft = handTime;
            return true;
        }

        if (!guard.GoTo(place, walkSpeed)) return true;
        Vector3 way = TargetPosition() - transform.position;
        way.y = 0f;
        if (way.magnitude > reach)
        {
            // It was moved or the way ended before it: something else first.
            cannotReach.Add(hostage != null ? (Component)hostage : document);
            ForgetTarget();
            return true;
        }
        isCarrying = true;
        if (hostage != null) hostage.GiveToGuard();
        else document.GiveToGuard();
        handLeft = handTime;
        return true;
    }

    private void LateUpdate()
    {
        if (!isCarrying) return;
        if (!IsTargetThere()) // killed or burnt during the countdown, or the truck took all with it
        {
            ForgetTarget();
            return;
        }
        if (guard.IsDown || guard.alarm.isAlert)
        {
            Drop();
            return;
        }
        if (hostage != null) hostage.transform.SetPositionAndRotation(hostagePoint.position, hostagePoint.rotation);
        else document.transform.SetPositionAndRotation(documentPoint.position, documentPoint.rotation);
    }

    // On the ground beside him.
    private void Drop()
    {
        Vector3 side = transform.right * 0.7f;
        if (Physics.Raycast(transform.position + Vector3.up * 0.8f, transform.right, 1f, ~0, QueryTriggerInteraction.Ignore)) side = Vector3.zero;
        Vector3 ground = transform.position + side;
        if (hostage != null) hostage.PutDown(ground, transform.eulerAngles.y);
        else document.LeaveGuard(ground + Vector3.up * 0.12f, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        ForgetTarget();
    }

    private void ForgetTarget()
    {
        hostage = null;
        document = null;
        isCarrying = false;
        handLeft = 0f;
    }

    private bool IsTargetThere()
    {
        if (hostage != null) return hostage.state == HostageState.Captive && !hostage.isOnTruck && hostage.isWithGuard == isCarrying;
        if (document != null) return document.state == IntelState.Waiting && !document.isOnTruck && document.isWithGuard == isCarrying;
        return false;
    }

    private Vector3 TargetPosition()
    {
        return hostage != null ? hostage.transform.position : document.transform.position;
    }

    // ---------- What to fetch next ----------

    private bool FindTarget()
    {
        searchLeft -= Time.deltaTime;
        if (searchLeft > 0f) return false;
        searchLeft = 1f;

        if (prefersHostages) return FindHostage() || FindDocument();
        return FindDocument() || FindHostage();
    }

    private bool FindHostage()
    {
        float best = Mathf.Infinity;
        Vector3 floor;
        foreach (Hostage other in guard.alarm.hostages)
        {
            if (!truck.CanLoad(other) || truck.IsTaken(other) || cannotReach.Contains(other)) continue;
            float distance = Vector3.Distance(other.transform.position, truck.unloadPlace.position);
            if (distance >= best || !CanReach(other.transform, other.middleHeight, out floor)) continue;
            best = distance;
            hostage = other;
            place = floor;
        }
        return hostage != null;
    }

    private bool FindDocument()
    {
        float best = Mathf.Infinity;
        Vector3 floor;
        foreach (IntelItem other in guard.alarm.documents)
        {
            if (!truck.CanLoad(other) || truck.IsTaken(other) || cannotReach.Contains(other)) continue;
            float distance = Vector3.Distance(other.transform.position, truck.unloadPlace.position);
            if (distance >= best || !CanReach(other.transform, 1f, out floor)) continue;
            best = distance;
            document = other;
            place = floor;
        }
        return document != null;
    }

    // Floor beside it, on the same storey and not behind a wall, with a whole way from here and on to the truck.
    private bool CanReach(Transform target, float height, out Vector3 floor)
    {
        floor = target.position;
        NavMeshHit hit;
        if (!guard.agent.isOnNavMesh || !NavMesh.SamplePosition(target.position + Vector3.down * height, out hit, 1.6f, NavMesh.AllAreas)) return false;
        floor = hit.position;
        if (new Vector2(floor.x - target.position.x, floor.z - target.position.z).magnitude > reach - 0.5f) return false;

        RaycastHit wall;
        if (Physics.Linecast(floor + Vector3.up * 1.4f, target.position + Vector3.up * 0.1f, out wall, guard.sightLayers, QueryTriggerInteraction.Ignore)
            && !wall.transform.IsChildOf(target) && Vector3.Distance(wall.point, target.position) > 0.8f) return false;

        NavMeshPath path = new NavMeshPath();
        return NavMesh.CalculatePath(transform.position, floor, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
    }
}
