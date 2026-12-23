using UnityEngine;

/// <summary>
/// A stone or a smoke bomb that waits in the scene until BondWeapons throws it. It flies in an arc and stops at the first thing it touches:
/// the stone makes a noise there, the smoke bomb makes a cloud in which soldiers do not see Bond.
/// Every reference is assigned in the Inspector.
/// </summary>
public class ThrownItem : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public AlarmSystem alarm;
    [Tooltip("Player. Atılan şey Bond'a çarpmaz.")]
    public Transform bond;
    [Tooltip("Görünen obje. Atılmadan önce kapalıdır.")]
    public GameObject visual;
    [Tooltip("Sadece sis bombasında: duman efekti. Boşsa bu bir taştır.")]
    public ParticleSystem smoke;
    [Tooltip("Boşsa yazı çıkmaz.")]
    public ComicWords comicWords;
    [Tooltip("Boşsa ses çalmaz.")]
    public GameAudio sounds;
    [Tooltip("Bu objedeki 3D Audio Source.")]
    public AudioSource voice;

    [Header("Flight")]
    [Tooltip("Çarpışma yarıçapı (metre).")]
    public float radius = 0.06f;
    public LayerMask hitLayers = ~0;
    [Tooltip("Taş yere düştükten sonra bu kadar saniye görünür kalır.")]
    public float stayTime = 6f;

    [Header("Smoke (sadece sis bombası)")]
    [Tooltip("Sisin yarıçapı (metre). İçindeki Bond'u askerler görmez.")]
    public float smokeRadius = 4f;
    [Tooltip("Sisin süresi (saniye).")]
    public float smokeTime = 12f;

    [Header("Landing")]
    public string landWord = "TOK!";
    [Tooltip("Yere çarpma sesi. Boş bırakılabilir.")]
    public SoundSet landSounds = new SoundSet();

    [Header("State (oyun sırasında izlemek için)")]
    public bool isFlying;
    [Tooltip("Uçuyor, ya da sisi hâlâ duruyor.")]
    public bool isInUse;

    private Vector3 velocity;
    private float timer;
    private RaycastHit[] hits = new RaycastHit[16];

    private void Start()
    {
        if (alarm == null || bond == null || visual == null)
        {
            Debug.LogWarning("ThrownItem: Alarm, Bond ve Visual Inspector'dan atanmalı. " + name + " atılamaz.", this);
            enabled = false;
            return;
        }
        if (landSounds.clips.Count == 0 || sounds == null || voice == null) Debug.LogWarning("ThrownItem: " + name + " düşünce ses çalmaz (Land Sounds, Sounds ya da Voice boş).", this);
        Clear();
    }

    public void Throw(Vector3 from, Vector3 startVelocity)
    {
        if (!enabled) return;
        Clear();
        transform.position = from;
        velocity = startVelocity;
        timer = 0f;
        isFlying = true;
        isInUse = true;
        visual.SetActive(true);
    }

    /// <summary>Gone at once, the smoke too.</summary>
    public void Clear()
    {
        isFlying = false;
        isInUse = false;
        if (visual != null) visual.SetActive(false);
        if (smoke != null) smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void Update()
    {
        if (!isInUse) return;

        timer += Time.deltaTime;
        if (isFlying)
        {
            Fly();
            if (isFlying && timer > 10f) Clear(); // it fell out of the level
            return;
        }

        if (timer >= (smoke != null ? smokeTime : stayTime)) End();
    }

    private void Fly()
    {
        Vector3 step = velocity * Time.deltaTime + Physics.gravity * (0.5f * Time.deltaTime * Time.deltaTime);
        velocity += Physics.gravity * Time.deltaTime;

        int first = -1;
        int count = Physics.SphereCastNonAlloc(transform.position, radius, step.normalized, hits, step.magnitude, hitLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].transform.IsChildOf(bond)) continue;
            if (first < 0 || hits[i].distance < hits[first].distance) first = i;
        }
        if (first < 0)
        {
            transform.position += step;
            return;
        }

        transform.position += step.normalized * hits[first].distance;
        Land();
    }

    private void Land()
    {
        isFlying = false;
        timer = 0f;
        if (comicWords != null) comicWords.Show(landWord, transform.position + Vector3.up * 0.3f);
        if (sounds != null && voice != null) sounds.PlaySetAt(voice, landSounds, 1f);

        if (smoke == null)
        {
            alarm.MakeNoise(transform.position, NoiseType.Stone);
            return;
        }
        smoke.Play(true);
        alarm.AddSmoke(transform.position, smokeRadius, smokeTime);
    }

    private void End()
    {
        isInUse = false;
        visual.SetActive(false);
        if (smoke != null) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting); // the last puffs fade out
    }
}
