using UnityEngine;

public enum SpotType
{
    Hide,
    Hang
}

/// <summary>
/// Marks a purple object the player can use with E.
/// Hide = box on the ground (dash + crouch), Hang = high ledge (grappling hook + hang).
/// PlayerInteraction adds this automatically to objects whose name contains "HidingSpot" or "HoldingPoint"
/// (e.g. SM_Blockout_HidingSpot_01a, SM_Blockout_HoldingPoint_01a), so you only add it by hand to objects with other names.
/// </summary>
public class InteractionSpot : MonoBehaviour
{
    [Tooltip("Hide = yerdeki saklanma kutusu, Hang = yukarıdaki tutunma yeri.")]
    public SpotType type = SpotType.Hide;
    [Tooltip("Boşsa bu objedeki Collider kullanılır.")]
    public Collider spotCollider;
    [Tooltip("Sadece Hide için: karakterin çömeleceği arka nokta. Boşsa çocuklarda HidePoint bileşeni ya da adı \"HidePoint\" ile başlayan obje (ör. HidePoint_01a) aranır. O da yoksa kutunun oyuncuya bakan yüzü kullanılır.")]
    public Transform hidePoint;

    private void Awake()
    {
        if (spotCollider == null) spotCollider = GetComponent<Collider>();

        if (hidePoint == null)
        {
            HidePoint marker = GetComponentInChildren<HidePoint>();
            if (marker != null) hidePoint = marker.transform;
        }
        if (hidePoint == null)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>())
            {
                if (child.name.StartsWith("HidePoint")) hidePoint = child;
            }
        }
    }
}
