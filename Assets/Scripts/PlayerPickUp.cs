using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Bond's hands: E takes a document or lifts a hostage, G puts the hostage down. While he carries someone he stays crouched,
/// walks slowly, cannot sprint, and has no grappling gun, so no weapon either; smoke bombs and stones still work (BondWeapons). At a drop point the hostage is safe.
/// Put it on the Player. Every reference is assigned in the Inspector.
/// </summary>
[DefaultExecutionOrder(-40)] // after PlayerAnimation has moved the body, and before PlayerInteraction reads E
public class PlayerPickUp : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public PlayerController player;
    public PlayerInteraction interaction;
    [Tooltip("Main Camera.")]
    public Camera viewCamera;
    public AlarmSystem alarm;
    [Tooltip("Boşsa toplama sesi çalmaz.")]
    public GameAudio sounds;
    [Tooltip("Rehinenin durduğu yer: omuz kemiğinin altında boş bir obje. Yerini ve yönünü bu objeden ayarla.")]
    public Transform carryPoint;
    [Tooltip("Rehinelerin bırakıldığı yerler.")]
    public List<Transform> dropPoints = new List<Transform>();

    [Header("Pick up")]
    public Key useKey = Key.E;
    public Key putDownKey = Key.G;
    [Tooltip("En fazla kaç metreden alınır.")]
    public float range = 2.2f;
    [Tooltip("Ekranın ortasından en fazla kaç derece uzaktaki şey alınır.")]
    public float aimAngle = 35f;
    [Tooltip("Rehine, bırakma noktasına bu kadar yaklaşınca kurtulur (metre).")]
    public float dropRange = 1.8f;

    [Header("Texts")]
    public string intelPrompt = "E to take the document";
    public string hostagePrompt = "E to carry the hostage";
    public string carryHint = "Bring the hostage to the exit    G to put down";
    public int fontSize = 22;

    [Header("State (oyun sırasında izlemek için)")]
    public Hostage carried;
    public Hostage nearHostage;
    public IntelItem nearIntel;

    private bool hadGrappleGun;
    private GUIStyle style;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (sounds == null) Debug.LogWarning("PlayerPickUp: Sounds boş, toplama sesi çalmaz.", this);
        if (dropPoints.Count == 0 || dropPoints.Contains(null)) Debug.LogWarning("PlayerPickUp: Drop Points listesi boş ya da içinde boş satır var.", this);
        if (player != null && interaction != null && viewCamera != null && alarm != null && carryPoint != null) return;
        Debug.LogWarning("PlayerPickUp: Player, Interaction, View Camera, Alarm ve Carry Point Inspector'dan atanmalı. Toplama ve taşıma çalışmaz.", this);
        enabled = false;
    }

    private void Update()
    {
        nearHostage = null;
        nearIntel = null;
        bool canUse = alarm.isRunning && interaction.state == InteractionState.Free && player.canMove;
        if (canUse) FindNearest();
        interaction.isUseKeyTaken = nearHostage != null || nearIntel != null;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !canUse) return;

        if (keyboard[useKey].wasPressedThisFrame)
        {
            if (nearIntel != null) TakeIntel(nearIntel);
            else if (nearHostage != null) PickUp(nearHostage);
        }
        else if (carried != null && keyboard[putDownKey].wasPressedThisFrame && player.controller.isGrounded)
        {
            PutDown();
        }
    }

    // After the animation, so the hostage does not lag behind the shoulder.
    private void LateUpdate()
    {
        if (carried == null) return;

        carried.transform.SetPositionAndRotation(carryPoint.position, carryPoint.rotation);
        foreach (Transform point in dropPoints)
        {
            if (point == null || Vector3.Distance(point.position, player.transform.position) > dropRange) continue;
            Hostage saved = carried;
            LetGo();
            saved.Rescue();
            return;
        }
    }

    private void FindNearest()
    {
        float best = range;
        foreach (IntelItem item in alarm.documents)
        {
            if (item != null && item.state == IntelState.Waiting && IsInReach(item.transform.position, ref best)) nearIntel = item;
        }
        if (nearIntel != null || carried != null) return;
        foreach (Hostage hostage in alarm.hostages)
        {
            if (hostage != null && hostage.state == HostageState.Captive && IsInReach(hostage.transform.position, ref best)) nearHostage = hostage;
        }
    }

    // Near enough, roughly where the camera looks (seen from above), and nearer than the best one so far.
    private bool IsInReach(Vector3 place, ref float best)
    {
        Vector3 fromBond = place - (player.transform.position + Vector3.up * 0.8f);
        if (Mathf.Abs(fromBond.y) > 1.5f) return false;
        fromBond.y = 0f;
        if (fromBond.magnitude > best) return false;

        Vector3 fromCamera = place - viewCamera.transform.position;
        Vector3 look = viewCamera.transform.forward;
        fromCamera.y = 0f;
        look.y = 0f;
        if (fromBond.magnitude > 0.6f && Vector3.Angle(look, fromCamera) > aimAngle) return false;

        best = fromBond.magnitude;
        return true;
    }

    public void TakeIntel(IntelItem item)
    {
        item.Collect();
        if (sounds != null) sounds.PlayPickUp();
    }

    public void PickUp(Hostage hostage)
    {
        carried = hostage;
        hostage.PickUp();
        hadGrappleGun = interaction.hasGrappleGun;
        interaction.hasGrappleGun = false;
        player.isCarrying = true;
        if (sounds != null) sounds.PlayPickUp();
    }

    /// <summary>On the ground next to Bond. MissionManager also uses it when the mission starts again.</summary>
    public void PutDown()
    {
        if (carried == null) return;
        Hostage hostage = carried;
        LetGo();

        // Half a metre in front of him, unless a wall is there; then right at his place.
        Transform bond = player.transform;
        Vector3 place = bond.position;
        if (!Physics.Raycast(bond.position + Vector3.up * 0.8f, bond.forward, 1.2f, ~0, QueryTriggerInteraction.Ignore)) place += bond.forward * 0.8f;
        else place -= bond.forward * 0.6f;
        RaycastHit ground;
        if (Physics.Raycast(place + Vector3.up * 0.8f, Vector3.down, out ground, 3f, ~0, QueryTriggerInteraction.Ignore)) place.y = ground.point.y;
        hostage.PutDown(place, bond.eulerAngles.y);
    }

    private void LetGo()
    {
        carried = null;
        interaction.hasGrappleGun = hadGrappleGun;
        player.isCarrying = false;
    }

    private void OnGUI()
    {
        string text = "";
        if (nearIntel != null) text = intelPrompt;
        else if (nearHostage != null) text = hostagePrompt;
        else if (carried != null && alarm.isRunning) text = carryHint;
        if (text == "") return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontStyle = FontStyle.Bold;
        }
        style.fontSize = fontSize;
        Rect rect = new Rect(0f, Screen.height * 0.5f + 60f, Screen.width, fontSize * 2f);
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
        style.normal.textColor = Color.white;
        GUI.Label(rect, text, style);
    }
}
