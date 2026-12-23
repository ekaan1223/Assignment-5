using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The burning plane at the start of the level: blinking alarm lights, the first blast next to the gear,
/// then the plane breaks into pieces that spin away. SkydiveIntro decides when. Every reference is assigned in the Inspector,
/// so another plane model only needs its own pieces, path and gear put into these fields.
/// </summary>
public class PlaneCrash : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Uçağın arka kapağı. Oyun başlayınca kendiliğinden açılır.")]
    public PlaneRamp ramp;
    [Tooltip("Uçağın içindeki eşyalar: önce grappling gun, sonra sarı kutu. Patlayınca oyuncuyla birlikte kayarlar.")]
    public List<Transform> gear = new List<Transform>();
    [Tooltip("Patlayınca kayılan yol: kapağın başı, kapağın ucu, uçağın dışı. Uçak, ikinci noktada parçalanır.")]
    public List<Transform> slidePath = new List<Transform>();
    [Tooltip("Uçağın parçaları. Büyük patlamada her biri ayrı yöne savrulur.")]
    public List<Transform> pieces = new List<Transform>();
    [Tooltip("Uçağın içindeki yükler ve enkaz. İlk patlamada kapağa doğru kayarlar, uçak parçalanınca etrafa savrulurlar.")]
    public List<Transform> cargo = new List<Transform>();
    [Tooltip("Uçağın görünmez duvarları ve zemini. Uçak parçalanınca kapanır.")]
    public GameObject colliders;

    [Header("Effects (boş bırakılabilir)")]
    [Tooltip("Eşyaların yanındaki ilk patlama.")]
    public ParticleSystem firstBlast;
    [Tooltip("Uçağı parçalayan büyük patlama.")]
    public ParticleSystem bigBlast;
    [Tooltip("Yanıp sönen alarm ışıkları.")]
    public List<Light> alarmLights = new List<Light>();
    [Tooltip("Alarm ışıklarının saniyede yanıp sönme sayısı.")]
    public float alarmSpeed = 1.2f;

    [Header("Breaking apart")]
    [Tooltip("Parçaların patlamadan uzaklaşma hızı (metre/saniye).")]
    public float pieceSpeed = 11f;
    [Tooltip("Parçaların düşme hızı. Oyuncunun yavaş düşme hızından küçük olursa yukarıda kalırlar (metre/saniye).")]
    public float pieceFallSpeed = 9f;
    [Tooltip("Parçaların dönme hızı (derece/saniye).")]
    public float pieceSpin = 28f;
    [Tooltip("Parçalar bu kadar saniye sonra kaybolur.")]
    public float pieceTime = 14f;

    [Header("Cargo")]
    [Tooltip("İlk patlamada yüklerin kapağa doğru hızlanması.")]
    public float cargoAcceleration = 11f;
    [Tooltip("Uçak parçalanınca yüklerin savrulma hızı (metre/saniye, en az ve en çok).")]
    public Vector2 cargoSpeed = new Vector2(8f, 22f);

    [Header("State (oyun sırasında izlemek için)")]
    public bool isBroken;

    private float[] alarmIntensity;
    private Vector3[] directions;
    private float brokenTime;
    private bool cargoMoves;
    private Vector3[] cargoVelocity;
    private Vector3[] cargoSpin; // degrees per second
    private float[] cargoFloor; // height in the plane; it does not fall through the floor

    private void Start()
    {
        if (ramp == null || colliders == null || gear.Count == 0 || slidePath.Count == 0 || pieces.Count == 0)
        {
            Debug.LogWarning("PlaneCrash: Ramp, Gear, Slide Path, Pieces ve Colliders Inspector'dan atanmalı.", this);
        }

        alarmIntensity = new float[alarmLights.Count];
        for (int i = 0; i < alarmLights.Count; i++) alarmIntensity[i] = alarmLights[i].intensity;
    }

    /// <summary>The blast next to the gear, while the player is still inside.</summary>
    public void FirstBlast()
    {
        if (firstBlast != null) firstBlast.Play();
        ThrowCargo();
    }

    // A small jump, then down the floor to the ramp.
    private void ThrowCargo()
    {
        cargoMoves = true;
        cargoVelocity = new Vector3[cargo.Count];
        cargoSpin = new Vector3[cargo.Count];
        cargoFloor = new float[cargo.Count];
        for (int i = 0; i < cargo.Count; i++)
        {
            cargoVelocity[i] = transform.up * Random.Range(1f, 3.5f) + ToRamp() * Random.Range(1f, 5f);
            cargoSpin[i] = Random.onUnitSphere * Random.Range(60f, 300f);
            cargoFloor[i] = transform.InverseTransformPoint(cargo[i].position).y;
        }
    }

    private Vector3 ToRamp()
    {
        return (slidePath[Mathf.Min(1, slidePath.Count - 1)].position - transform.position).normalized;
    }

    private void MoveCargo()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < cargo.Count; i++)
        {
            if (!isBroken) cargoVelocity[i] += (ToRamp() * cargoAcceleration - transform.up * 8f) * dt;
            cargo[i].position += cargoVelocity[i] * dt;
            cargo[i].Rotate(cargoSpin[i] * dt, Space.World);
            if (isBroken) continue;

            Vector3 place = transform.InverseTransformPoint(cargo[i].position);
            if (place.y >= cargoFloor[i]) continue;
            place.y = cargoFloor[i];
            cargo[i].position = transform.TransformPoint(place);
            cargoVelocity[i] = Vector3.ProjectOnPlane(cargoVelocity[i], transform.up);
        }
    }

    /// <summary>The big blast: every piece flies away from the middle of the plane.</summary>
    public void BreakApart()
    {
        if (isBroken) return;

        isBroken = true;
        if (bigBlast != null) bigBlast.Play();
        if (colliders != null) colliders.SetActive(false);
        foreach (Light alarmLight in alarmLights) alarmLight.enabled = false;

        Vector3 center = Vector3.zero;
        foreach (Transform piece in pieces) center += piece.position / pieces.Count;
        directions = new Vector3[pieces.Count];
        for (int i = 0; i < pieces.Count; i++) directions[i] = (pieces[i].position - center).normalized;

        if (!cargoMoves) ThrowCargo();
        for (int i = 0; i < cargo.Count; i++)
        {
            Vector3 away = (cargo[i].position - center).normalized + Random.insideUnitSphere;
            cargoVelocity[i] = cargoVelocity[i] * 0.5f + away.normalized * Random.Range(cargoSpeed.x, cargoSpeed.y) + Vector3.down * pieceFallSpeed;
        }
    }

    private void Update()
    {
        if (cargoMoves) MoveCargo();
        if (!isBroken)
        {
            float blink = 0.25f + 0.75f * Mathf.Abs(Mathf.Sin(Time.time * alarmSpeed * Mathf.PI));
            for (int i = 0; i < alarmLights.Count; i++) alarmLights[i].intensity = alarmIntensity[i] * blink;
            return;
        }

        brokenTime += Time.deltaTime;
        for (int i = 0; i < pieces.Count; i++)
        {
            pieces[i].position += (directions[i] * pieceSpeed + Vector3.down * pieceFallSpeed) * Time.deltaTime;
            // Every piece turns around its own direction.
            Vector3 axis = new Vector3(Mathf.Sin(i * 1.7f + 1f), Mathf.Cos(i * 2.3f), Mathf.Sin(i * 3.1f + 1f));
            pieces[i].Rotate(axis, pieceSpin * Time.deltaTime, Space.World);
        }
        if (brokenTime > pieceTime) gameObject.SetActive(false);
    }
}
