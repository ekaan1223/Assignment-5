using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A gate that slides away when the player presses E next to it.
/// From the inside it always opens. From the outside it needs the key; if no key is assigned it never opens from there.
/// The blue arrow of this object points to the outside.
/// Nothing is found or added by code: every reference is assigned in the Inspector.
/// </summary>
public class LockedGate : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Kayan parça: parmaklık ya da kapı.")]
    public Transform movingPart;
    public Transform player;
    [Tooltip("Player'daki Player Interaction. Ekrandaki yazıyı o çizer.")]
    public PlayerInteraction interaction;
    [Tooltip("Dışarıdan açan anahtar. Boşsa kapı dışarıdan hiç açılmaz, sadece içeriden açılır.")]
    public KeyPickup key;
    [Tooltip("Kapının üstündeki kilit işareti, kapı açılınca gizlenir. Boş olabilir.")]
    public GameObject lockSign;
    [Tooltip("Sahnedeki GameAudio objesi. Boşsa ses çalmaz.")]
    public GameAudio sounds;
    [Tooltip("Kapının kendi 3D Audio Source'u.")]
    public AudioSource gateSource;
    [Tooltip("Çizgi roman yazıları. Boşsa yazı çıkmaz.")]
    public ComicWords comicWords;

    [Header("Opening")]
    [Tooltip("Açılınca kapının gittiği yön ve mesafe (metre). Eksi Y = yere iner.")]
    public Vector3 openMove = new Vector3(0f, -5.1f, 0f);
    [Tooltip("Açılma süresi (saniye).")]
    public float openTime = 2.5f;
    public Key openKey = Key.E;
    [Tooltip("Kapı en fazla kaç metreden açılır.")]
    public float useDistance = 2.6f;
    [Tooltip("Karakterin kapıdan en fazla bu kadar yukarıda ya da aşağıda olabilir (metre).")]
    public float useHeight = 2f;

    [Header("Prompts")]
    public string openPrompt = "E to open the gate";
    public string lockedPrompt = "Locked from the other side";
    public string openWord = "CLANG!";

    [Header("State (oyun sırasında izlemek için)")]
    public bool isOpen;
    [Tooltip("Açık: karakter mavi okun gösterdiği tarafta (dışarıda).")]
    public bool playerIsOutside;
    public bool playerIsClose;

    private Vector3 closedPosition;
    private float openAmount; // 0 = closed, 1 = open

    private void Start()
    {
        if (movingPart == null || player == null || interaction == null)
        {
            Debug.LogError("LockedGate: Moving Part, Player ve Interaction Inspector'dan atanmalı.", this);
            enabled = false;
            return;
        }
        if (sounds == null || gateSource == null) Debug.LogWarning("LockedGate: Sounds ya da Gate Source boş, kapı sessiz açılır.", this);

        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        closedPosition = movingPart.position;
    }

    private void Update()
    {
        MoveGate();

        Vector3 toPlayer = player.position - transform.position;
        playerIsOutside = Vector3.Dot(toPlayer, transform.forward) > 0f;
        bool sameFloor = Mathf.Abs(toPlayer.y) <= useHeight;
        toPlayer.y = 0f;

        if (!isOpen && sameFloor && toPlayer.magnitude <= useDistance && CanOpen()) interaction.KeepUseKey(); // E opens the gate, not a platform behind it
        // A purple spot in the middle of the screen uses E first.
        playerIsClose = !isOpen && sameFloor && toPlayer.magnitude <= useDistance
            && interaction.state == InteractionState.Free && interaction.target == null
            && interaction.enabled && !interaction.isUseKeyTaken; // not in the pause menu or on the end screen, and a document or a hostage uses E first
        if (!playerIsClose || !CanOpen() || Keyboard.current == null) return;

        if (Keyboard.current[openKey].wasPressedThisFrame) Open();
    }

    private bool CanOpen()
    {
        return !playerIsOutside || (key != null && key.taken);
    }

    public void Open()
    {
        if (isOpen) return;

        isOpen = true;
        if (lockSign != null) lockSign.SetActive(false);
        if (comicWords != null) comicWords.Show(openWord, transform.position + Vector3.up * 2f);
        PlayMoveSound(openMove.y);
    }

    /// <summary>For other scripts, for example an alarm that shuts the gate again.</summary>
    public void Close()
    {
        if (!isOpen) return;

        isOpen = false;
        PlayMoveSound(-openMove.y);
    }

    private void MoveGate()
    {
        float wanted = isOpen ? 1f : 0f;
        if (openAmount == wanted) return;

        openAmount = Mathf.MoveTowards(openAmount, wanted, Time.deltaTime / Mathf.Max(0.01f, openTime));
        movingPart.position = closedPosition + openMove * Mathf.SmoothStep(0f, 1f, openAmount);
    }

    private void PlayMoveSound(float direction)
    {
        if (sounds == null || gateSource == null) return;

        if (direction > 0f) sounds.PlayGateRaise(gateSource);
        else sounds.PlayGateLower(gateSource);
    }

    private void OnGUI()
    {
        if (playerIsClose) interaction.DrawCrosshair(CanOpen(), CanOpen() ? openPrompt : lockedPrompt);
    }

    private void OnDrawGizmosSelected()
    {
        // The arrow to the outside, and a line to the key that opens the gate.
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(transform.position + Vector3.up, transform.forward * 2f);
        Gizmos.color = Color.yellow;
        if (key != null) Gizmos.DrawLine(transform.position + Vector3.up, key.transform.position);
    }
}
