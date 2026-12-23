using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Burning pieces of the plane that shoot at the falling player from all sides, mostly from below. A hit takes health.
/// Most only brush past him. A few fly to where he falls or steers; changing the direction, Shift or a grapple dodges them.
/// Unlike the pieces to hold on to, they glow and leave a trail. SkydiveIntro starts, moves and stops the storm.
/// </summary>
public class DebrisStorm : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Uçan yanan parçalar. Sırayla tekrar tekrar kullanılırlar.")]
    public List<Transform> pieces = new List<Transform>();
    [Tooltip("Her parçanın izi. Sırası Pieces listesiyle aynı.")]
    public List<TrailRenderer> trails = new List<TrailRenderer>();
    public PlayerHealth health;
    public Camera viewCamera;
    [Tooltip("Sahnedeki GameAudio objesi. Boşsa çarpma sesi çalmaz.")]
    public GameAudio sounds;

    [Header("Storm")]
    [Tooltip("Düşüş başlayınca ilk parçaya kadar geçen süre (saniye).")]
    public float firstDelay = 4f;
    [Tooltip("İki parça arasındaki süre, düşüşün başında (saniye).")]
    public float slowInterval = 1.1f;
    [Tooltip("İki parça arasındaki süre, düşüşün sonuna doğru (saniye).")]
    public float fastInterval = 0.55f;
    [Tooltip("Parçaların sıklaşma süresi (saniye).")]
    public float buildUpTime = 50f;
    [Tooltip("Parçalar oyuncudan bu kadar uzakta başlar (metre).")]
    public float startDistance = 90f;
    [Tooltip("Parçaların oyuncuya yaklaşma hızı (metre/saniye).")]
    public float slowSpeed = 40f;
    public float fastSpeed = 60f;
    [Tooltip("Tam oyuncuya gelen parçaların payı. 0 = hepsi sıyırıp geçer, 1 = hepsi üstüne gelir.")]
    [Range(0f, 1f)] public float hitShare = 0.15f;
    [Tooltip("Sıyıranlar Bond'un ortasından en az (x) ve en çok (y) bu kadar uzaktan geçer (metre). x, Hit Radius'tan büyük olsun.")]
    public Vector2 grazeDistance = new Vector2(3f, 6f);
    [Tooltip("Üstüne gelenlerden, oyuncunun WASD ile kaydığı yönü de hesaba katanların payı. 0 = hep aynı yöne kaymak hepsinden kaçırır, 1 = hepsi önünü keser.")]
    [Range(0f, 1f)] public float leadShare = 0.4f;
    [Tooltip("Aşağıdan gelenlerin payı. Kalanı sağdan, soldan, önden, arkadan ve yukarıdan gelir.")]
    [Range(0f, 1f)] public float fromBelowShare = 0.4f;
    [Tooltip("Dönme hızı (derece/saniye).")]
    public float spin = 200f;

    [Header("Hit")]
    [Tooltip("Oyuncunun ortasına bu kadar yaklaşan parça çarpar (metre).")]
    public float hitRadius = 1.7f;
    [Tooltip("Bir çarpmanın hasarı. Toplam can Player Health'te.")]
    public float damage = 20f;
    [Tooltip("Çarpan parçanın geri fırlama hızı (metre/saniye).")]
    public float bounceSpeed = 35f;

    [Header("Warning")]
    [Tooltip("Üstüne gelen parçanın işareti çarpmadan bu kadar önce çıkar (saniye).")]
    public float warningTime = 1.6f;
    public string warningText = "!";
    public int warningFontSize = 44;
    public Color warningColor = new Color(1f, 0.25f, 0.05f, 1f);

    [Header("State (oyun sırasında izlemek için)")]
    public float stormTime;
    [Tooltip("Son çarpan parçanın Bond'u ittiği yön.")]
    public Vector3 hitDirection;

    private Vector3[] velocities;
    private float[] ages;
    private bool[] bounced; // it has already hit him and flies away
    private float nextTime;
    private int next;
    private Vector3 target;
    private Vector3 targetVelocity;
    private GUIStyle textStyle;

    private void Awake()
    {
        if (pieces.Count == 0 || pieces.Count != trails.Count || health == null || viewCamera == null)
        {
            Debug.LogWarning("DebrisStorm: Pieces, Trails, Health ve View Camera Inspector'dan atanmalı. Enkaz gelmez.", this);
            enabled = false;
            return;
        }
        velocities = new Vector3[pieces.Count];
        ages = new float[pieces.Count];
        bounced = new bool[pieces.Count];
        EndStorm();
    }

    public void StartStorm()
    {
        stormTime = 0f;
        nextTime = firstDelay;
    }

    public void EndStorm()
    {
        foreach (Transform piece in pieces) piece.gameObject.SetActive(false);
    }

    /// <summary>Called every frame of the fall. Returns true when a piece hit the player.</summary>
    public bool Move(Vector3 playerMiddle, Vector3 playerVelocity)
    {
        if (!enabled) return false;

        target = playerMiddle;
        targetVelocity = playerVelocity;
        stormTime += Time.deltaTime;
        if (stormTime >= nextTime)
        {
            nextTime = stormTime + Mathf.Lerp(slowInterval, fastInterval, stormTime / Mathf.Max(0.01f, buildUpTime));
            Launch(next);
            next = (next + 1) % pieces.Count;
        }

        float lifeTime = startDistance * 2f / Mathf.Max(0.01f, slowSpeed);
        bool hit = false;
        for (int i = 0; i < pieces.Count; i++)
        {
            if (!pieces[i].gameObject.activeSelf) continue;

            ages[i] += Time.deltaTime;
            pieces[i].position += velocities[i] * Time.deltaTime;
            Vector3 axis = new Vector3(Mathf.Sin(i * 1.7f), Mathf.Cos(i * 2.3f), Mathf.Sin(i * 3.1f + 1f));
            pieces[i].Rotate(axis, (bounced[i] ? spin * 4f : spin) * Time.deltaTime, Space.World);

            if (!bounced[i] && Vector3.Distance(pieces[i].position, target) < hitRadius)
            {
                // It pushes him along its way and flies back itself.
                Vector3 push = (velocities[i] - targetVelocity).normalized;
                velocities[i] = targetVelocity - push * bounceSpeed;
                bounced[i] = true;
                ages[i] = Mathf.Max(ages[i], lifeTime - 1.5f);
                if (Hurt())
                {
                    hit = true;
                    hitDirection = push;
                }
            }
            else if (ages[i] > lifeTime)
            {
                pieces[i].gameObject.SetActive(false);
            }
        }
        return hit;
    }

    /// <summary>Also for the pieces that only fall along: SkydiveIntro calls it when the player bumps into one.</summary>
    public bool Hurt()
    {
        return Hurt(damage);
    }

    public bool Hurt(float amount)
    {
        if (!enabled || !health.TakeDamage(amount)) return false;

        if (sounds != null)
        {
            sounds.PlayDebrisHit();
            sounds.PlayHurt(health.isDead);
        }
        return true;
    }

    private void Launch(int i)
    {
        // The side it comes from.
        Vector2 circle = Random.insideUnitCircle.normalized;
        Vector3 side = new Vector3(circle.x, Random.Range(-0.4f, 0.5f), circle.y);
        if (Random.value < fromBelowShare) side = new Vector3(circle.x * 0.6f, -1f, circle.y * 0.6f);
        side.Normalize();

        // Most only brush past: beside his way, and as fast sideways as he is, so they come close but do not touch him.
        bool hits = Random.value < hitShare;
        Vector3 miss = hits ? Vector3.zero : Vector3.ProjectOnPlane(Random.onUnitSphere, side).normalized * Random.Range(grazeDistance.x, grazeDistance.y);
        pieces[i].position = target + side * startDistance + miss;
        Vector3 follow = !hits || Random.value < leadShare ? targetVelocity : new Vector3(0f, targetVelocity.y, 0f);
        velocities[i] = follow - side * Random.Range(slowSpeed, fastSpeed);
        ages[i] = 0f;
        bounced[i] = false;
        trails[i].Clear();
        pieces[i].gameObject.SetActive(true);
        trails[i].Clear();
    }

    /// <summary>A "!" on every piece that is about to hit. At the screen edge when it comes from outside the view.</summary>
    public void DrawWarnings()
    {
        if (!enabled) return;

        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label);
            textStyle.alignment = TextAnchor.MiddleCenter;
            textStyle.fontStyle = FontStyle.Bold;
        }
        textStyle.fontSize = warningFontSize;

        for (int i = 0; i < pieces.Count; i++)
        {
            if (!pieces[i].gameObject.activeSelf || bounced[i]) continue;

            // When and how close it will pass if nothing changes.
            Vector3 way = target - pieces[i].position;
            Vector3 speed = velocities[i] - targetVelocity;
            float time = Vector3.Dot(way, speed) / Mathf.Max(0.01f, speed.sqrMagnitude);
            if (time < 0f || time > warningTime || (way - speed * time).magnitude > hitRadius * 1.5f) continue;

            Vector3 screen = viewCamera.WorldToScreenPoint(pieces[i].position);
            Vector2 fromMiddle = new Vector2(screen.x - Screen.width * 0.5f, screen.y - Screen.height * 0.5f);
            Vector2 edge = new Vector2(Screen.width * 0.5f - 60f, Screen.height * 0.5f - 60f);
            bool behind = screen.z < 0f;
            if (behind) fromMiddle = -fromMiddle;
            float outside = Mathf.Max(Mathf.Abs(fromMiddle.x) / edge.x, Mathf.Abs(fromMiddle.y) / edge.y);
            if (behind || outside > 1f) fromMiddle /= Mathf.Max(0.001f, outside);

            Rect rect = new Rect(Screen.width * 0.5f + fromMiddle.x - 50f, Screen.height * 0.5f - fromMiddle.y - 50f, 100f, 100f);
            textStyle.normal.textColor = Color.black;
            GUI.Label(new Rect(rect.x + 3f, rect.y + 3f, rect.width, rect.height), warningText, textStyle);
            textStyle.normal.textColor = warningColor;
            GUI.Label(rect, warningText, textStyle);
        }
    }
}
