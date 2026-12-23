using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A key that the player takes with E when he is close to it. LockedGate asks "taken".
/// Nothing is found or added by code: every reference is assigned in the Inspector.
/// </summary>
public class KeyPickup : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public Transform player;
    [Tooltip("Player'daki Player Interaction. Ekrandaki yazıyı o çizer.")]
    public PlayerInteraction interaction;
    [Tooltip("Alınınca gizlenecek obje (anahtarın kendisi).")]
    public GameObject keyModel;
    [Tooltip("Çizgi roman yazıları. Boşsa yazı çıkmaz.")]
    public ComicWords comicWords;

    [Header("Settings")]
    public Key takeKey = Key.E;
    [Tooltip("Anahtar en fazla kaç metreden alınır.")]
    public float takeDistance = 2.2f;
    public string takePrompt = "E to take the key";
    public string takeWord = "CLINK!";

    [Header("State (oyun sırasında izlemek için)")]
    public bool taken;
    public bool playerIsClose;

    private void Start()
    {
        if (player == null || interaction == null || keyModel == null)
        {
            Debug.LogError("KeyPickup: Player, Interaction ve Key Model Inspector'dan atanmalı.", this);
            enabled = false;
            return;
        }

        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
    }

    private void Update()
    {
        float distance = Vector3.Distance(player.position + Vector3.up, transform.position);
        if (!taken && distance <= takeDistance) interaction.KeepUseKey(); // E takes the key, not a platform behind it
        // A purple spot in the middle of the screen uses E first.
        playerIsClose = !taken && distance <= takeDistance && interaction.state == InteractionState.Free && interaction.target == null
            && interaction.enabled && !interaction.isUseKeyTaken; // not in the pause menu or on the end screen, and a document or a hostage uses E first
        if (!playerIsClose || Keyboard.current == null || !Keyboard.current[takeKey].wasPressedThisFrame) return;

        taken = true;
        playerIsClose = false;
        if (comicWords != null) comicWords.Show(takeWord, transform.position);
        keyModel.SetActive(false);
    }

    private void OnGUI()
    {
        if (playerIsClose) interaction.DrawCrosshair(true, takePrompt);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, takeDistance);
    }
}
