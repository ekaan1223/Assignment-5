using UnityEngine;

/// <summary>
/// A searchlight, only for the mood: it never catches the player. While "Search Sky" is on, the head follows a point that
/// wanders around the falling player, so the beam keeps sweeping past. After the landing it sweeps the ground.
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
    [Tooltip("Yeri ararken görünen kısa ışın.")]
    public GameObject groundBeam;
    [Tooltip("Yeri ararken yanan gerçek Spot Light.")]
    public Light groundLight;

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

    [Header("State (oyun sırasında izlemek için)")]
    public bool searchSky = true;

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
        if (skyBeam != null) skyBeam.SetActive(sky);
        if (groundBeam != null) groundBeam.SetActive(!sky);
        if (groundLight != null) groundLight.enabled = !sky;
    }

    private void Update()
    {
        float t = Time.time * wanderSpeed;
        Vector3 wander = new Vector3(Noise(t, seed), 0f, Noise(t, seed + 50f));

        // An angle instead of metres: the search looks the same from far below and from near.
        float skyRadius = Vector3.Distance(head.position, skyTarget.position) * Mathf.Tan(skyAngle * Mathf.Deg2Rad);
        Vector3 point = searchSky ? skyTarget.position + wander * skyRadius : groundCenter.position + wander * groundRadius;
        Vector3 direction = point - head.position;
        if (direction.sqrMagnitude < 0.01f) return;

        head.rotation = Quaternion.RotateTowards(head.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
    }

    // Smooth random value between about -1 and 1.
    private float Noise(float time, float row)
    {
        return Mathf.PerlinNoise(time, row + 0.37f) * 2f - 1f;
    }
}
