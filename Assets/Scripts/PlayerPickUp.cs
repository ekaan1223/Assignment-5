using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Bond's hands: E takes a document or lifts a hostage, G puts the hostage down. While he carries someone he stays crouched,
/// walks slowly, cannot sprint, and has no grappling gun, so no weapon either; smoke bombs and stones still work (BondWeapons). At a drop point he puts the
/// hostage down: E then calls the rope that pulls this hostage up, and with empty hands Bond can leave himself (another key,
/// so nobody ends the mission by mistake). Put it on the Player. Every reference is assigned in the Inspector.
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
    [Tooltip("Rehinelerin bırakıldığı yerler.")]
    public List<Transform> dropPoints = new List<Transform>();
    [Tooltip("Rehineleri yukarı çeken ipler. Kaç ip varsa aynı anda o kadar rehine çekilir.")]
    public List<ExtractionRope> ropes = new List<ExtractionRope>();

    [Header("Pick up")]
    public Key useKey = Key.E;
    public Key putDownKey = Key.G;
    [Tooltip("Bond'un kendisi için EXTRACT: görevi bitirir. Eli boşken, bırakma noktasında.")]
    public Key leaveKey = Key.T;
    [Tooltip("En fazla kaç metreden alınır.")]
    public float range = 2.2f;
    [Tooltip("Ekranın ortasından en fazla kaç derece uzaktaki şey alınır.")]
    public float aimAngle = 35f;
    [Tooltip("Bond, bırakma noktasına bu kadar yaklaşınca rehineyi orada bırakır (metre).")]
    public float dropRange = 1.8f;
    [Tooltip("Bırakılan rehineler noktanın etrafında bu uzaklıkta durur (metre).")]
    public float waitDistance = 1.3f;
    [Tooltip("Bond bırakma noktasına bu kadar yakınken kendisi çıkabilir (metre).")]
    public float leaveRange = 3f;

    [Header("Texts")]
    public string intelPrompt = "E to take the document";
    public string hostagePrompt = "E to carry the hostage";
    [Tooltip("{0} yerine eşyanın adı gelir (daktilo).")]
    public string thingPrompt = "E to carry the {0}";
    public string carryHint = "Bring the hostage to the exit    G to put down";
    public string thingCarryHint = "Bring the {0} to the exit    G to put down";
    public string extractPrompt = "E  EXTRACT THE HOSTAGE";
    public string thingExtractPrompt = "E  EXTRACT THE {0}";
    public string ropeBusyPrompt = "The rope is coming...";
    public string leavePrompt = "T  EXTRACT YOURSELF (ends the mission)";
    [Tooltip("Daha kimse kurtarılmadıysa.")]
    public string cannotLeavePrompt = "Extract at least one hostage before you leave";
    [Tooltip("Daktilo daha çıkarılmadıysa.")]
    public string thingMissingPrompt = "Extract the {0} before you leave";
    public int fontSize = 22;

    [Header("State (oyun sırasında izlemek için)")]
    public Hostage carried;
    public Hostage nearHostage;
    public IntelItem nearIntel;
    [Tooltip("Bond'un yanında durduğu bırakma noktası.")]
    public Transform nearDropPoint;
    [Tooltip("Bond EXTRACT dedi: MissionManager görevi bitirir.")]
    public bool wantsToLeave;
    [Tooltip("Kamyon gitti: Bond kimseyi kurtarmadan da çıkabilir. MissionManager ayarlar.")]
    public bool canLeaveAlone;

    private bool hadGrappleGun;
    private GUIStyle style;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (sounds == null) Debug.LogWarning("PlayerPickUp: Sounds boş, toplama sesi çalmaz.", this);
        if (dropPoints.Count == 0 || dropPoints.Contains(null)) Debug.LogWarning("PlayerPickUp: Drop Points listesi boş ya da içinde boş satır var.", this);
        if (ropes.Count == 0 || ropes.Contains(null)) Debug.LogWarning("PlayerPickUp: Ropes listesi boş ya da içinde boş satır var, rehineler ipsiz kaybolur.", this);
        if (player != null && interaction != null && viewCamera != null && alarm != null) return;
        Debug.LogWarning("PlayerPickUp: Player, Interaction, View Camera ve Alarm Inspector'dan atanmalı. Toplama ve taşıma çalışmaz.", this);
        enabled = false;
    }

    private void Update()
    {
        nearHostage = null;
        nearIntel = null;
        nearDropPoint = null;
        bool canUse = alarm.isRunning && interaction.state == InteractionState.Free && player.canMove;
        if (canUse)
        {
            FindNearest();
            nearDropPoint = dropPoints.Find(point => point != null && Vector3.Distance(point.position, player.transform.position) <= leaveRange);
        }
        interaction.isUseKeyTaken = nearHostage != null || nearIntel != null;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !canUse) return;

        if (keyboard[useKey].wasPressedThisFrame)
        {
            if (nearIntel != null) TakeIntel(nearIntel);
            else if (nearHostage != null && nearHostage.state == HostageState.WaitingForRope) Extract(nearHostage);
            else if (nearHostage != null) PickUp(nearHostage);
        }
        else if (CanLeave && keyboard[leaveKey].wasPressedThisFrame)
        {
            wantsToLeave = true;
        }
        else if (carried != null && keyboard[putDownKey].wasPressedThisFrame && player.controller.isGrounded)
        {
            PutDown();
        }
    }

    // After the animation, so the hostage does not lag behind the arms.
    private void LateUpdate()
    {
        if (carried == null) return;

        carried.FollowCarrier(player.transform, Vector3.zero);
        foreach (Transform point in dropPoints)
        {
            if (point == null || Vector3.Distance(point.position, player.transform.position) > dropRange) continue;
            Hostage waiting = carried;
            LetGo();
            waiting.WaitForRope(FreePlace(point), player.transform.eulerAngles.y);
            if (sounds != null) sounds.PlayPickUp();
            return;
        }
    }

    /// <summary>What has to come out in any case (the typewriter) and is not out yet. null = nothing.</summary>
    public Hostage MissingThing
    {
        get { return alarm.hostages.Find(hostage => hostage != null && hostage.isThing && hostage.state != HostageState.Rescued); }
    }

    /// <summary>At a drop point, nobody in his arms, somebody has been rescued and the typewriter is out.</summary>
    private bool CanLeave
    {
        get { return nearDropPoint != null && carried == null && (canLeaveAlone || (MissingThing == null && alarm.hostages.Exists(hostage => hostage != null && !hostage.isThing && hostage.state == HostageState.Rescued))); }
    }

    // The hostages stand in a circle around the point: the first place without a hostage or a wall.
    private Vector3 FreePlace(Transform point)
    {
        Vector3 middle = GroundAt(point.position, player.transform.position.y);
        for (int i = 0; i < 8; i++)
        {
            Vector3 way = Quaternion.Euler(0f, point.eulerAngles.y + i * 45f, 0f) * Vector3.forward;
            Vector3 place = GroundAt(middle + way * waitDistance, middle.y);
            if (Mathf.Abs(place.y - middle.y) > 0.6f) continue;
            if (Physics.Raycast(middle + Vector3.up * 0.8f, way, waitDistance + 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (alarm.hostages.Exists(other => other != null && other.state == HostageState.WaitingForRope && Vector3.Distance(other.transform.position, place + Vector3.up * other.middleHeight) < 0.7f)) continue;
            return place;
        }
        return middle;
    }

    private Vector3 GroundAt(Vector3 place, float height)
    {
        place.y = height;
        RaycastHit ground;
        if (Physics.Raycast(place + Vector3.up * 0.8f, Vector3.down, out ground, 3f, ~0, QueryTriggerInteraction.Ignore)) place.y = ground.point.y;
        return place;
    }

    private void Extract(Hostage hostage)
    {
        if (ropes.Count == 0)
        {
            hostage.Rescue();
            hostage.Vanish();
            return;
        }
        ExtractionRope free = ropes.Find(rope => rope != null && !rope.IsBusy);
        if (free == null) return; // the prompt says that a rope is coming
        free.Extract(hostage);
        if (sounds != null) sounds.PlayPickUp();
    }

    /// <summary>MissionManager calls it when the mission starts again.</summary>
    public void ResetExtraction()
    {
        wantsToLeave = false;
        canLeaveAlone = false;
        foreach (ExtractionRope rope in ropes)
        {
            if (rope != null) rope.Stop();
        }
    }

    // What stands behind the truck can be taken only while nobody has seen Bond.
    private void FindNearest()
    {
        float best = range;
        foreach (IntelItem item in alarm.documents)
        {
            if (item != null && item.state == IntelState.Waiting && !item.isWithGuard && !(item.isOnTruck && alarm.isAlert) && IsInReach(item.transform.position, ref best)) nearIntel = item;
        }
        if (nearIntel != null || carried != null) return;
        foreach (Hostage hostage in alarm.hostages)
        {
            if (hostage != null && !hostage.isWithGuard && !(hostage.isOnTruck && alarm.isAlert) && (hostage.state == HostageState.Captive || hostage.state == HostageState.WaitingForRope) && IsInReach(hostage.transform.position, ref best)) nearHostage = hostage;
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

    private static string TextFor(Hostage who, string person, string thing)
    {
        return who.isThing ? string.Format(thing, who.thingName) : person;
    }

    private void OnGUI()
    {
        string text = "";
        if (nearIntel != null) text = intelPrompt;
        else if (nearHostage != null && nearHostage.state == HostageState.WaitingForRope) text = ropes.Count == 0 || ropes.Exists(rope => rope != null && !rope.IsBusy) ? TextFor(nearHostage, extractPrompt, thingExtractPrompt).ToUpperInvariant() : ropeBusyPrompt;
        else if (nearHostage != null) text = TextFor(nearHostage, hostagePrompt, thingPrompt);
        else if (carried != null && alarm.isRunning) text = TextFor(carried, carryHint, thingCarryHint);
        if (alarm.isRunning && nearDropPoint != null && carried == null) text += (text == "" ? "" : "\n") + (CanLeave ? leavePrompt : MissingThing != null ? string.Format(thingMissingPrompt, MissingThing.thingName) : cannotLeavePrompt);
        if (text == "") return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.UpperCenter;
            style.fontStyle = FontStyle.Bold;
        }
        style.fontSize = fontSize;
        Rect rect = new Rect(0f, Screen.height * 0.5f + 60f, Screen.width, fontSize * 3.5f);
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
        style.normal.textColor = Color.white;
        GUI.Label(rect, text, style);
    }
}
