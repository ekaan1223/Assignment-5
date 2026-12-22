using UnityEngine;

/// <summary>
/// A searchlight that looks for the player. While "Search Sky" is on, the head follows a point that wanders around the
/// falling player, so the beam keeps sweeping past and sometimes catches him. While "Locked" is on, it stays on him.
/// After the landing it sweeps the ground.
/// Every part is assigned in the Inspector.
/// </summary>
public class SearchlightSeeker : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Dönen kafa. Işın kafanın ileri (mavi ok) yönüne bakar.")]
    public Transform head;
    [Tooltip("Gökyüzünde aranan kişi: Player.")]
    public Transform skyTarget;
    [Tooltip("Oyuncu indikten sonra projektörün etrafında gezdiği yer.")]
    public Transform groundCenter;
    [Tooltip("Gökyüzünü ararken görünen uzun ışın.")]
    public GameObject skyBeam;
    [Tooltip("Işık oyuncuya bakarken lambada görünen parlama. Boş bırakılabilir.")]
    public GameObject flare;
    [Tooltip("Yeri ararken görünen kısa ışın.")]
    public GameObject groundBeam;
    [Tooltip("Yeri ararken yanan gerçek Spot Light.")]
    public Light groundLight;

    [Header("Search")]
    [Tooltip("Işın oyuncunun en fazla kaç derece yanına kadar geziyor. Küçük = daha sık yakalar.")]
    public float skyAngle = 14f;
    [Tooltip("Yerde aradığı alanın yarıçapı (metre).")]
    public float groundRadius = 14f;
    [Tooltip("Gezinme hızı. Büyük = daha telaşlı.")]
    public float wanderSpeed = 0.25f;
    [Tooltip("Kafanın en hızlı dönüşü (derece/saniye).")]
    public float turnSpeed = 25f;
    [Tooltip("Oyuncuya kilitlenince kafanın en hızlı dönüşü (derece/saniye).")]
    public float lockedTurnSpeed = 90f;
    [Tooltip("Işın oyuncuya bu kadar dereceden yakınsa onu yakalamış sayılır.")]
    public float catchAngle = 0.7f;
    [Tooltip("Projektörler aynı anda aynı yere bakmasın diye her birine farklı sayı ver.")]
    public float seed;

    [Header("State (oyun sırasında izlemek için)")]
    public bool searchSky = true;
    [Tooltip("Açıkken ışık oyuncunun üstünden ayrılmaz. SkydiveIntro ayarlar.")]
    public bool locked;
    [Tooltip("0 = oyuncuyu görmüyor, 1 = ışık tam üstünde.")]
    public float onTarget;

    private void Start()
    {
        if (head == null || skyTarget == null || groundCenter == null)
        {
            Debug.LogWarning("SearchlightSeeker: Head, Sky Target ve Ground Center Inspector'dan atanmalı.", this);
            enabled = false;
            return;
        }

        SetSearchSky(searchSky);
    }

    public void SetSearchSky(bool sky)
    {
        searchSky = sky;
        locked = false;
        onTarget = 0f;
        if (flare != null) flare.SetActive(false);
        if (skyBeam != null) skyBeam.SetActive(sky);
        if (groundBeam != null) groundBeam.SetActive(!sky);
        if (groundLight != null) groundLight.enabled = !sky;
    }

    private void Update()
    {
        float t = Time.time * wanderSpeed;
        Vector3 wander = new Vector3(Noise(t, seed), 0f, Noise(t, seed + 50f));

        if (searchSky && locked) wander = Vector3.zero;

        // An angle instead of metres: the search looks the same from far below and from near.
        float skyRadius = Vector3.Distance(head.position, skyTarget.position) * Mathf.Tan(skyAngle * Mathf.Deg2Rad);
        Vector3 point = searchSky ? skyTarget.position + wander * skyRadius : groundCenter.position + wander * groundRadius;
        Vector3 direction = point - head.position;
        if (direction.sqrMagnitude < 0.01f) return;

        float speed = locked ? lockedTurnSpeed : turnSpeed;
        head.rotation = Quaternion.RotateTowards(head.rotation, Quaternion.LookRotation(direction), speed * Time.deltaTime);

        if (searchSky)
        {
            float angle = Vector3.Angle(head.forward, skyTarget.position - head.position);
            onTarget = Mathf.InverseLerp(catchAngle * 2f, catchAngle, angle);
            bool shines = onTarget > 0.1f;
            if (flare != null && flare.activeSelf != shines) flare.SetActive(shines);
        }
    }

    // Smooth random value between about -1 and 1.
    private float Noise(float time, float row)
    {
        return Mathf.PerlinNoise(time, row + 0.37f) * 2f - 1f;
    }
}
