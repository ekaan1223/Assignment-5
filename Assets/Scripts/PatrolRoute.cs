using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A drawn patrol route. Drag empty objects into "Points"; the line between them shows in the Scene view.
/// Then drag this route into an EnemyGuard's "Route" field.
/// </summary>
public class PatrolRoute : MonoBehaviour
{
    [Tooltip("Askerin sırayla yürüdüğü noktalar. Noktaları sahnede taşıyarak rotayı değiştirebilirsin.")]
    public List<Transform> points = new List<Transform>();
    [Tooltip("Açık: son noktadan ilkine döner (halka). Kapalı: aynı yoldan geri gelir.")]
    public bool isLoop = true;
    [Tooltip("Her noktada bekleme süresi (saniye).")]
    public float waitTime = 2f;
    [Tooltip("Rotanın sahnedeki rengi.")]
    public Color color = new Color(1f, 0.35f, 0.1f, 1f);

    private void OnDrawGizmos()
    {
        Gizmos.color = color;
        for (int i = 0; i < points.Count; i++)
        {
            if (points[i] == null) continue;
            Vector3 from = points[i].position + Vector3.up * 0.2f;
            Gizmos.DrawSphere(from, 0.2f);

            bool isLast = i == points.Count - 1;
            if (isLast && !isLoop) continue;
            Transform next = points[(i + 1) % points.Count];
            if (next == null) continue;

            // The line and a small arrow in the middle that shows the direction.
            Vector3 to = next.position + Vector3.up * 0.2f;
            Gizmos.DrawLine(from, to);
            Vector3 direction = (to - from).normalized;
            Vector3 middle = (from + to) * 0.5f;
            Vector3 side = Vector3.Cross(Vector3.up, direction) * 0.25f;
            Gizmos.DrawLine(middle, middle - direction * 0.4f + side);
            Gizmos.DrawLine(middle, middle - direction * 0.4f - side);
        }
    }
}
