using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The place where the player crouches when hiding behind a box, or behind a group of boxes.
/// Put it behind the cover and drag the boxes it belongs to into "Boxes": looking at any of them gives the same hide point.
/// It can also be a child of a single hiding spot box, named "HidePoint..." (e.g. HidePoint_01a); then Boxes can stay empty.
/// The player looks from this point toward the boxes, so put it on the side away from the enemies.
/// </summary>
public class HidePoint : MonoBehaviour
{
    [Tooltip("Sahnede noktanın görünen rengi.")]
    public Color gizmoColor = new Color(1f, 0.2f, 0.9f, 1f);
    [Tooltip("Bu noktaya bağlı kutular (ör. 3 kutuluk grup). Hangisine bakıp E'ye basılsa karakter buraya gelir.")]
    public List<GameObject> boxes = new List<GameObject>();

    private void OnDrawGizmos()
    {
        Gizmos.color = gizmoColor;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.3f);
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 1f);

        // Lines to the boxes of the group.
        foreach (GameObject box in boxes)
        {
            if (box != null) Gizmos.DrawLine(transform.position + Vector3.up * 0.5f, box.transform.position);
        }

        // Line toward the box: the direction the player will look.
        if (boxes.Count == 0 && transform.parent != null)
        {
            Vector3 toBox = transform.parent.position - transform.position;
            toBox.y = 0f;
            Gizmos.DrawLine(transform.position + Vector3.up * 0.5f, transform.position + Vector3.up * 0.5f + toBox.normalized * 0.8f);
        }
    }
}
