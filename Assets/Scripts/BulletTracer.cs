using UnityEngine;

/// <summary>
/// The visible bullet of one soldier: a short bright line that flies from the muzzle to where the bullet goes.
/// Only a picture; whether Bond is hit is decided in EnemyGuard. Every reference is assigned in the Inspector.
/// </summary>
public class BulletTracer : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Bu objedeki Line Renderer.")]
    public LineRenderer line;
    [Tooltip("Tüfeğin namlu ucu. Mermi buradan çıkar.")]
    public Transform muzzle;

    [Header("Look")]
    [Tooltip("Merminin hızı (metre/saniye). Gerçek mermi görünmeyecek kadar hızlıdır.")]
    public float speed = 70f;
    [Tooltip("Arkasındaki izin uzunluğu (metre).")]
    public float length = 5f;

    private Vector3 from;
    private Vector3 way;
    private float distance;
    private float flown;

    private void Start()
    {
        if (line == null || muzzle == null)
        {
            Debug.LogWarning("BulletTracer: Line ve Muzzle Inspector'dan atanmalı. Askerin mermisi görünmez.", this);
            enabled = false;
            return;
        }
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.enabled = false;
    }

    /// <summary>A bullet flies from the muzzle to this place.</summary>
    public void Fire(Vector3 goal)
    {
        if (!enabled) return;
        from = muzzle.position;
        way = goal - from;
        distance = way.magnitude;
        if (distance < 0.01f) return;
        way /= distance;
        flown = 0f;
        Place();
        line.enabled = true;
    }

    private void LateUpdate()
    {
        if (!line.enabled) return;
        flown += speed * Time.deltaTime;
        if (flown - length >= distance) line.enabled = false;
        else Place();
    }

    // The front stops at the goal, then the tail catches up.
    private void Place()
    {
        line.SetPosition(0, from + way * Mathf.Max(0f, flown - length));
        line.SetPosition(1, from + way * Mathf.Min(distance, flown + 0.5f));
    }
}
