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

    [Header("State (oyun sırasında izlemek için)")]
    public bool searchSky = true;
    public bool seesBond;
    [Tooltip("0 = fark etmedi, 1 = gördü.")]
    public float notice;

    private float sightTimer;

    private const float SightStep = 0.1f;

    private void Start()
    {
        if (head == null || skyTarget == null || groundCenter == null)
        {
            Debug.LogWarning("SearchlightSeeker: Head, Sky Target ve Ground Center Inspector'dan atanmalı.", this);
            enabled = false;
            return;
        }
        if (alarm == null || groundLight == null) Debug.LogWarning("SearchlightSeeker: Alarm ya da Ground Light boş, " + name + " Bond'u görmez.", this);

        sightTimer = Random.Range(0f, SightStep); // not all of them look in the same frame
        SetSearchSky(searchSky);
    }

    public void SetSearchSky(bool sky)
    {
        searchSky = sky;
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
        if (way.magnitude > Mathf.Min(sightDistance, groundLight.range)) return false;
        if (Vector3.Angle(lens.forward, way) > groundLight.spotAngle * 0.5f) return false;

        Vector3 eye = lens.position + way.normalized * ignoreNear; // in front of its own glass and of the wall it stands behind
        return alarm.HasClearLineToBond(eye, 0.9f, sightLayers) || alarm.HasClearLineToBond(eye, 0.55f, sightLayers);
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
