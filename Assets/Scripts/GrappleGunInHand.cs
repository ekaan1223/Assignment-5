using UnityEngine;

/// <summary>
/// Shows the grappling gun in the character's hand while he has it, and hides it while he does not.
/// The gun is a child of the right hand bone, so it follows every animation. Where it sits in the hand is the
/// Transform of the gun object: move and turn that one. Every reference is assigned in the Inspector.
/// </summary>
[DefaultExecutionOrder(-60)] // before PlayerAnimation and before the rope is drawn
public class GrappleGunInHand : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Player'daki Player Interaction. Has Grapple Gun açıkken silah elde görünür.")]
    public PlayerInteraction interaction;
    [Tooltip("Sağ el kemiğinin altındaki silah objesi. Eldeki yerini ve yönünü bu objenin Transform'undan ayarla.")]
    public GameObject gun;

    private void Start()
    {
        if (interaction != null && gun != null) return;
        Debug.LogWarning("GrappleGunInHand: Interaction ve Gun Inspector'dan atanmalı. Silah elde görünmez.", this);
        enabled = false;
    }

    private void LateUpdate()
    {
        if (gun.activeSelf != interaction.hasGrappleGun) gun.SetActive(interaction.hasGrappleGun);
    }
}
