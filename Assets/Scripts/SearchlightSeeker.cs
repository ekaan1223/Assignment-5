using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A searchlight. While "Search Sky" is on, the head follows a point that wanders around the falling player, only for the mood.
/// After the landing it sweeps the ground and sees Bond: who stands in the light long enough is reported to the AlarmSystem.
/// During an alarm every searchlight turns to him, whoever saw him.
/// Every part is assigned in the Inspector.
/// </summary>
public class SearchlightSeeker : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Dönen kafa. Işın kafanın ileri (mavi ok) yönüne bakar.")]
    public Transform head;
    [Tooltip("Boşsa kafanın tamamı eğilir. Doluysa kafa sadece sağa sola döner, bunlar yukarı aşağı eğilir (kuledeki eski projektör).")]
    public List<Transform> tiltParts = new List<Transform>();
    [Tooltip("Gökyüzünde aranan kişi: Player.")]
    public Transform skyTarget;
    [Tooltip("Oyuncu indikten sonra projektörün etrafında gezdiği yer.")]
    public Transform groundCenter;
    [Tooltip("Gökyüzünü ararken görünen uzun ışın.")]
    public GameObject skyBeam;
    [Tooltip("Yeri ararken görünen kısa ışın.")]
    public GameObject groundBeam;
    [Tooltip("Yeri ararken yanan gerçek Spot Light. Bond'u bu ışığın açısı ve menzili içinde görür.")]
    public Light groundLight;
    [Tooltip("Sahnedeki AlarmSystem. Boşsa projektör sadece süstür, Bond'u görmez.")]
    public AlarmSystem alarm;

    [Header("Search")]
    [Tooltip("Işın oyuncunun en fazla kaç derece yanına kadar geziyor. Küçük = oyuncuya daha yakın geçer.")]
    public float skyAngle = 14f;
    [Tooltip("Yerde aradığı alanın yarıçapı (metre).")]
    public float groundRadius = 14f;
    [Tooltip("Gezinme hızı. Büyük = daha telaşlı.")]
    public float wanderSpeed = 0.25f;
    [Tooltip("Kafanın en hızlı dönüşü (derece/saniye).")]
    public float turnSpeed = 25f;
    [Tooltip("Projektörler aynı anda aynı yere bakmasın diye her birine farklı sayı ver.")]
    public float seed;

    [Header("Sight (indikten sonra)")]
    [Tooltip("Bond ışığın içinde bu kadar saniye kalırsa görülür.")]
    public float noticeTime = 1.8f;
    [Tooltip("Bond'u en fazla kaç metreden görür (ışığın menzilini geçemez).")]
    public float sightDistance = 60f;
    [Tooltip("Bond'u fark ederken ışığın onu takip etme hızı (derece/saniye). Küçük = kaçması kolay.")]
    public float followSpeed = 8f;
    [Tooltip("Alarmda Bond'a dönme hızı (derece/saniye).")]
    public float alertTurnSpeed = 60f;
    [Tooltip("Görüşü kesen katmanlar.")]
    public LayerMask sightLayers = ~0;
    [Tooltip("Projektörün önündeki bu kadar metrede duran duvar görüşü kesmez (kendi camı, kuledekinin önündeki korkuluk).")]
    public float ignoreNear = 0.6f;

    [Header("Walls (alarmda Bond içerideyken)")]
    [Tooltip("Bond ile arada duvar ya da çatı varsa ışın ve ışık ilk çarptığı yerde biter, içeri sızmaz. Ağaçlar duvar sayılmaz.")]
    public bool stopsAtWalls = true;
    [Tooltip("Ground Beam meshinin uzunluğu (metre).")]
    public float beamLength = 38.5f;
    [Tooltip("Işık çarptığı yerden bu kadar sonra söner (metre).")]
    public float wallDepth = 0.3f;
    [Tooltip("Bond'un üstünde bu kadar metre içinde çatı varsa içeride sayılır.")]
    public float roofHeight = 40f;

    [Header("State (oyun sırasında izlemek için)")]
    public bool searchSky = true;
    public bool seesBond;
    [Tooltip("0 = fark etmedi, 1 = gördü.")]
    public float notice;
    [Tooltip("Açık: Bond ile arada duvar var, ışık duvarda bitiyor.")]
    public bool isCut;

    private float sightTimer;
    private float normalRange;
    private float reach;
    private Vector3 beamScale;
    private readonly RaycastHit[] hits = new RaycastHit[32];

    private const float SightStep = 0.1f;
    private const float ReachSpeed = 200f; // metres per second, when the way gets free again

    private void Start()
    {
        if (head == null || skyTarget == null || groundCenter == null)
        {
            Debug.LogWarning("SearchlightSeeker: Head, Sky Target ve Ground Center Inspector'dan atanmalı.", this);
            enabled = false;
            return;
        }
        if (alarm == null || groundLight == null) Debug.LogWarning("SearchlightSeeker: Alarm ya da Ground Light boş, " + name + " Bond'u görmez.", this);

        normalRange = groundLight != null ? groundLight.range : 0f;
        reach = normalRange;
        if (groundBeam != null) beamScale = groundBeam.transform.localScale;
        sightTimer = Random.Range(0f, SightStep); // not all of them look in the same frame
        SetSearchSky(searchSky);
    }

    public void SetSearchSky(bool sky)
    {
        searchSky = sky;
        isCut = false;
        if (skyBeam != null) skyBeam.SetActive(sky);
        if (groundBeam != null) groundBeam.SetActive(!sky);
        if (groundLight != null) groundLight.enabled = !sky;
        Forget();
    }

    /// <summary>He is not seen and nothing was noticed. AlarmSystem calls it when the mission starts again.</summary>
    public void Forget()
    {
        seesBond = false;
        notice = 0f;
    }

    /// <summary>Bond is seen after this many seconds, if he stays in the light.</summary>
    public float NoticeSecondsLeft
    {
        get { return Mathf.Clamp01(1f - notice) * noticeTime; }
    }

    private void Update()
    {
        bool isWatching = !searchSky && alarm != null && groundLight != null && alarm.isRunning;
        if (isWatching) UpdateSight();
        else Forget();

        if (isWatching && alarm.isAlert)
        {
            // At him while somebody sees him, then around the place where he was seen last.
            Vector3 place = alarm.unseenTime < 0.5f ? alarm.BondChest : alarm.lastSeenPosition + Wander() * 4f;
            TurnTo(place, alertTurnSpeed);
            return;
        }
        if (isWatching && notice > 0f)
        {
            if (seesBond) TurnTo(alarm.BondChest, followSpeed); // else it waits there for a moment
            return;
        }

        // An angle instead of metres: the search looks the same from far below and from near.
        float skyRadius = Vector3.Distance(head.position, skyTarget.position) * Mathf.Tan(skyAngle * Mathf.Deg2Rad);
        TurnTo(searchSky ? skyTarget.position + Wander() * skyRadius : groundCenter.position + Wander() * groundRadius, turnSpeed);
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
            notice = 0f;
            alarm.ReportBond(null);
            return;
        }
        if (alarm.isBondSafe) return;

        notice += Time.deltaTime / Mathf.Max(0.05f, noticeTime);
        if (notice < 1f) return;
        notice = 0f;
        alarm.ReportBond(null);
    }

    private bool CanSeeBond()
    {
        if (!groundLight.isActiveAndEnabled || groundLight.intensity <= 0f || !alarm.CanBeSeen(seesBond)) return false;

        Transform lens = groundLight.transform;
        Vector3 way = alarm.BondChest - lens.position;
        if (way.magnitude > Mathf.Min(sightDistance, normalRange)) return false;
        if (Vector3.Angle(lens.forward, way) > groundLight.spotAngle * 0.5f) return false;

        Vector3 eye = lens.position + way.normalized * ignoreNear; // in front of its own glass and of the wall it stands behind
        return alarm.HasClearLineToBond(eye, 0.9f, sightLayers) || alarm.HasClearLineToBond(eye, 0.55f, sightLayers);
    }

    // ---------- Walls ----------

    // After the turning of this frame. Without shadows the light would shine through roofs, and the beam is only a mesh.
    private void LateUpdate()
    {
        if (!stopsAtWalls || searchSky || groundLight == null || alarm == null) return;

        // Inside nothing may come through, so the first wall anywhere in the cone counts. Outside the middle of the beam is enough.
        bool isInside = WallDistance(alarm.BondChest, Vector3.up, roofHeight) < roofHeight;
        isCut = alarm.isRunning && (isInside || alarm.isAlert) && IsBondBehindWall();
        float wall = !isCut ? normalRange : isInside ? NearestWall() : RayFromLens(groundLight.transform.forward);
        float wanted = Mathf.Min(normalRange, wall + wallDepth);
        reach = wanted < reach ? wanted : Mathf.MoveTowards(reach, wanted, ReachSpeed * Time.deltaTime);
        groundLight.range = Mathf.Max(0.1f, reach);
        if (groundBeam != null) groundBeam.transform.localScale = beamScale * Mathf.Clamp(reach / beamLength, 0.01f, 1f); // all sides the same, so the cone keeps its angle
    }

    private bool IsBondBehindWall()
    {
        Vector3 chest = alarm.BondChest;
        Vector3 way = chest - groundLight.transform.position;
        float distance = way.magnitude;
        return WallDistance(groundLight.transform.position + way.normalized * ignoreNear, way.normalized, distance) < distance - ignoreNear - 0.5f;
    }

    // The first wall in the cone: rays in the middle, halfway and at the rim.
    private float NearestWall()
    {
        Transform lens = groundLight.transform;
        float nearest = RayFromLens(lens.forward);
        for (int i = 0; i < 12; i++)
        {
            float side = groundLight.spotAngle * (i < 8 ? 0.5f : 0.25f);
            Quaternion turn = Quaternion.AngleAxis(i * (i < 8 ? 45f : 90f), Vector3.forward) * Quaternion.Euler(side, 0f, 0f);
            nearest = Mathf.Min(nearest, RayFromLens(lens.rotation * turn * Vector3.forward));
        }
        return nearest;
    }

    private float RayFromLens(Vector3 direction)
    {
        return ignoreNear + WallDistance(groundLight.transform.position + direction * ignoreNear, direction, normalRange);
    }

    // Trees, Bond and soldiers do not stop it, they would make the light jump.
    private float WallDistance(Vector3 from, Vector3 direction, float distance)
    {
        float nearest = distance;
        int count = Physics.RaycastNonAlloc(from, direction, hits, distance, sightLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider other = hits[i].collider;
            if (hits[i].distance >= nearest || other is CapsuleCollider || other is CharacterController) continue;
            if (other.transform.IsChildOf(alarm.player.transform)) continue;
            if (alarm.interaction.forest != null && other.transform.IsChildOf(alarm.interaction.forest)) continue;
            nearest = hits[i].distance;
        }
        return nearest;
    }

    // ---------- Turning ----------

    private void TurnTo(Vector3 place, float speed)
    {
        Vector3 direction = place - head.position;
        if (direction.sqrMagnitude < 0.01f) return;
        float step = speed * Time.deltaTime;
        if (tiltParts.Count == 0)
        {
            head.rotation = Quaternion.RotateTowards(head.rotation, Quaternion.LookRotation(direction), step);
            return;
        }

        Vector3 flat = new Vector3(direction.x, 0f, direction.z);
        if (flat.sqrMagnitude > 0.01f) head.rotation = Quaternion.RotateTowards(head.rotation, Quaternion.LookRotation(flat), step);
        Quaternion tilt = Quaternion.Euler(-Mathf.Atan2(direction.y, flat.magnitude) * Mathf.Rad2Deg, 0f, 0f);
        foreach (Transform part in tiltParts)
        {
            if (part != null) part.localRotation = Quaternion.RotateTowards(part.localRotation, tilt, step);
        }
    }

    private Vector3 Wander()
    {
        float t = Time.time * wanderSpeed;
        return new Vector3(Noise(t, seed), 0f, Noise(t, seed + 50f));
    }

    // Smooth random value between about -1 and 1.
    private float Noise(float time, float row)
    {
        return Mathf.PerlinNoise(time, row + 0.37f) * 2f - 1f;
    }
}
