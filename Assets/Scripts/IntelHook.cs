using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Bond takes a document from far away: he looks at it, E shoots the hook, and the hook brings the document back to him.
/// Close to a document PlayerPickUp still takes it by hand, without gas.
/// Put it on the Player. Nothing is found or added by code: every reference is assigned in the Inspector.
/// </summary>
[DefaultExecutionOrder(-20)] // after PlayerPickUp and BondTakedown have decided about E, before PlayerInteraction reads it
public class IntelHook : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public PlayerController player;
    public PlayerInteraction interaction;
    [Tooltip("Main Camera.")]
    public Camera viewCamera;
    [Tooltip("Belgelerin listesi (Documents) buradan okunur.")]
    public AlarmSystem alarm;
    [Tooltip("Belgeyi çantaya koyan bileşen.")]
    public PlayerPickUp pickUp;
    [Tooltip("Boşsa belgeye atılan kanca gaz harcamaz.")]
    public GasTank gasTank;
    [Tooltip("Boşsa kanca sesi çalmaz.")]
    public GameAudio sounds;
    [Tooltip("Boşsa yazı çıkmaz.")]
    public ComicWords comicWords;

    [Header("Hook")]
    public Key hookKey = Key.E;
    [Tooltip("Belgeye atılan bir kancanın harcadığı gaz, dolu bidonun payı olarak. 0.25 = çeyrek bidon.")]
    public float gasShare = 0.25f;
    [Tooltip("Belgeye en fazla kaç metreden kanca atılır.")]
    public float range = 20f;
    [Tooltip("Ekranın ortasından en fazla kaç derece uzaktaki belge seçilir. Büyük = nişan almak kolay.")]
    public float aimAngle = 5f;
    [Tooltip("Kancanın belgeye gidiş hızı (metre/saniye).")]
    public float shootSpeed = 60f;
    [Tooltip("Belgenin Bond'a geliş hızı (metre/saniye).")]
    public float pullSpeed = 22f;
    public LayerMask blockLayers = ~0;

    [Header("Texts")]
    public string prompt = "E to hook the document";
    public string hookWord = "SKINT!";

    [Header("State (oyun sırasında izlemek için)")]
    [Tooltip("Nişan alınan belge.")]
    public IntelItem target;
    [Tooltip("Kancanın gittiği ya da getirdiği belge.")]
    public IntelItem pulled;
    public bool isComingBack;

    private Vector3 tip;
    private Vector3 grip; // from the point the hook holds to the pivot of the document

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (gasTank == null) Debug.LogWarning("IntelHook: Gas Tank boş, belge kancası gaz harcamaz.", this);
        if (sounds == null) Debug.LogWarning("IntelHook: Sounds boş, kanca sesi çalmaz.", this);
        if (player != null && interaction != null && viewCamera != null && alarm != null && pickUp != null)
        {
            foreach (IntelItem item in alarm.documents)
            {
                if (item != null && item.body == null) Debug.LogWarning("IntelHook: " + item.name + " için Body boş, kanca belgenin ortasını değil pivotunu hedef alır.", item);
            }
            return;
        }
        Debug.LogWarning("IntelHook: Player, Interaction, View Camera, Alarm ve Pick Up Inspector'dan atanmalı. Belgelere kanca atılamaz.", this);
        enabled = false;
    }

    private void Update()
    {
        target = null;
        if (pulled != null)
        {
            interaction.isUseKeyTaken = true;
            Pull();
            return;
        }
        if (!CanShoot()) return;

        target = FindDocument();
        if (target == null) return;

        interaction.isUseKeyTaken = true; // the purple spot behind the document does not use this E
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard[hookKey].wasPressedThisFrame) Shoot();
    }

    private bool CanShoot()
    {
        if (!alarm.isRunning || !interaction.enabled || !interaction.hasGrappleGun || interaction.isUseKeyTaken || interaction.reloadLeft > 0f) return false;
        if (interaction.state == InteractionState.Free) return player.canMove;
        if (interaction.state == InteractionState.OnBranch) return !interaction.hangsOnTree;
        return interaction.state == InteractionState.Hidden;
    }

    // The document closest to the middle of the screen, near enough and not behind a wall.
    private IntelItem FindDocument()
    {
        Transform eye = viewCamera.transform;
        Vector3 head = player.transform.position + Vector3.up * 1.5f;
        IntelItem best = null;
        float bestAngle = aimAngle;
        foreach (IntelItem item in alarm.documents)
        {
            if (item == null || item.state != IntelState.Waiting || item.isWithGuard) continue;
            Vector3 place = item.Middle;
            if (Vector3.Distance(head, place) > range) continue;
            float angle = Vector3.Angle(eye.forward, place - eye.position);
            if (angle >= bestAngle || IsBlocked(eye.position, item) || IsBlocked(head, item)) continue;
            best = item;
            bestAngle = angle;
        }
        return best;
    }

    private bool IsBlocked(Vector3 from, IntelItem item)
    {
        RaycastHit block;
        if (!Physics.Linecast(from, item.Middle, out block, blockLayers, QueryTriggerInteraction.Ignore)) return false;
        return !block.transform.IsChildOf(item.transform) && !block.transform.IsChildOf(player.transform);
    }

    private void Shoot()
    {
        float amount = gasTank != null ? gasTank.maxGas * gasShare : 0f;
        if (gasTank != null && !gasTank.HasGas(amount))
        {
            gasTank.ShowNoGas();
            return;
        }

        if (gasTank != null) gasTank.Use(amount);
        pulled = target;
        target = null;
        isComingBack = false;
        tip = Hand();
        interaction.ShowRope(tip);
        if (sounds != null) sounds.PlayGrappleFire();
        if (comicWords != null) comicWords.Show(hookWord, player.transform.position + Vector3.up * 1.8f);
    }

    private void Pull()
    {
        // The alarm burnt it, he took it by hand or the mission ended: the hook comes back empty.
        if (pulled.state != IntelState.Waiting || !alarm.isRunning)
        {
            pulled.PutBack();
            Finish();
            return;
        }

        if (!isComingBack)
        {
            Vector3 place = pulled.Middle;
            tip = Vector3.MoveTowards(tip, place, shootSpeed * Time.deltaTime);
            if (tip == place)
            {
                isComingBack = true;
                grip = pulled.transform.position - place;
                pulled.StartPull();
                if (sounds != null) sounds.PlayGrappleHit();
            }
        }
        else
        {
            tip = Vector3.MoveTowards(tip, Hand(), pullSpeed * Time.deltaTime);
            pulled.transform.position = tip + grip;
            if (Vector3.Distance(tip, Hand()) < 0.4f)
            {
                pickUp.TakeIntel(pulled);
                Finish();
                return;
            }
        }
        interaction.ShowRope(tip);
    }

    private void Finish()
    {
        pulled = null;
        isComingBack = false;
        interaction.HideRope();
        interaction.StartReload();
    }

    private Vector3 Hand()
    {
        return interaction.ropeOrigin != null ? interaction.ropeOrigin.position : player.transform.position + Vector3.up * 1.1f;
    }

    private void OnGUI()
    {
        if (target != null) interaction.DrawCrosshair(true, prompt);
    }
}
