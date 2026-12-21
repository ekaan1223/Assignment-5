using UnityEngine;

public enum SpotType
{
    Hide,
    Hang
}

/// <summary>
/// Marks a purple object the player can use with E.
/// Hide = box on the ground (dash + crouch), Hang = high ledge (grappling hook + hang).
/// PlayerInteraction adds this automatically to objects named "HidableSpot..." and "Holding Point...",
/// so you only add it by hand to objects with other names.
/// </summary>
public class InteractionSpot : MonoBehaviour
{
    [Tooltip("Hide = yerdeki saklanma kutusu, Hang = yukarıdaki tutunma yeri.")]
    public SpotType type = SpotType.Hide;
    [Tooltip("Boşsa bu objedeki Collider kullanılır.")]
    public Collider spotCollider;

    private void Awake()
    {
        if (spotCollider == null) spotCollider = GetComponent<Collider>();
    }
}
