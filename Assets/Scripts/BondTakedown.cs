using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// E behind a soldier: Bond plays the attacker clip and the soldier (EnemyGuard) the victim clip at the same time.
/// After Bond's first punch (Stop Time) the soldier sleeps and Bond stands up. Bond moves along the ground exactly as in the clip (Move Forward / Move Right);
/// POW > Setup Weapons reads these curves from the clip. Every reference is assigned in the Inspector.
/// </summary>
[DefaultExecutionOrder(-30)] // after PlayerPickUp has decided about E, before PlayerInteraction reads it
public class BondTakedown : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public PlayerController player;
    public PlayerInteraction interaction;
    public AlarmSystem alarm;
    public WeaponWheel wheel;

    [Header("Takedown")]
    public Key takedownKey = Key.E;
    public string prompt = "E to take down";
    public int fontSize = 22;
    [Tooltip("Çizgi roman yazıları. Boşsa yazı çıkmaz.")]
    public ComicWords comicWords;
    public string takedownWord = "THUD!";

    [Header("Clip (POW > Setup Weapons doldurur)")]
    [Tooltip("Takedown klibin bu saniyesinde kesilir: ilk yumruk 3. saniyede iniyor. Asker o an uyku klibine geçer. 0 = klip sonuna kadar oynar.")]
    public float stopTime = 3.05f;
    [Tooltip("Attacker klibinin tam süresi (saniye).")]
    public float clipLength = 2f;
    [Tooltip("Klipte Bond'un öne gittiği yol (metre), zamana göre (saniye).")]
    public AnimationCurve moveForward = AnimationCurve.Constant(0f, 1f, 0f);
    [Tooltip("Klipte Bond'un sağa gittiği yol (metre), zamana göre (saniye).")]
    public AnimationCurve moveRight = AnimationCurve.Constant(0f, 1f, 0f);

    [Header("Sounds (numaralı kayıtlar, boş = sessiz)")]
    [Tooltip("Bond askeri kapıp yere yatırırken.")]
    public SoundSet tackleSounds = new SoundSet();
    [Tooltip("Yatırma sesi, E'ye bastıktan kaç saniye sonra çalar.")]
    public float tackleSoundTime = 1f;
    [Tooltip("Asker yere çarpınca.")]
    public SoundSet fallSounds = new SoundSet();
    [Tooltip("Düşme sesi, E'ye bastıktan kaç saniye sonra çalar.")]
    public float fallSoundTime = 1.85f;
    [Tooltip("Bond yumruk atınca.")]
    public SoundSet punchSounds = new SoundSet();
    [Tooltip("Yumruk sesi, E'ye bastıktan kaç saniye sonra çalar.")]
    public float punchSoundTime = 2.95f;

    [Header("State (oyun sırasında izlemek için)")]
    [Tooltip("Açık: takedown sürüyor, Player Animation Takedown pozunu oynatır.")]
    public bool isActive;
    [Tooltip("E'ye basınca bayılacak asker.")]
    public EnemyGuard target;

    private float timer;
    private RaycastHit[] hits = new RaycastHit[16];
    private GUIStyle style;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (player != null && player.controller != null && interaction != null && alarm != null && wheel != null) return;
        Debug.LogWarning("BondTakedown: Player, Interaction, Alarm ve Wheel Inspector'dan atanmalı. Takedown çalışmaz.", this);
        enabled = false;
    }

    private void Update()
    {
        if (isActive)
        {
            UpdateTakedown();
            return;
        }

        target = null;
        bool canUse = alarm.isRunning && interaction.state == InteractionState.Free && player.canMove && !player.isCarrying && !wheel.isOpen;
        if (!canUse || interaction.isUseKeyTaken || !player.controller.isGrounded) return;

        FindTarget();
        if (target == null) return;
        interaction.isUseKeyTaken = true;
        if (Keyboard.current != null && Keyboard.current[takedownKey].wasPressedThisFrame) StartTakedown();
    }

    private void FindTarget()
    {
        float best = Mathf.Infinity;
        foreach (EnemyGuard guard in alarm.guards)
        {
            if (guard == null || !guard.CanTakeDown(player.transform.position)) continue;
            float distance = Vector3.Distance(guard.transform.position, player.transform.position);
            if (distance >= best) continue;
            best = distance;
            target = guard;
        }
    }

    private void StartTakedown()
    {
        isActive = true;
        timer = 0f;
        player.canMove = false;
        player.controller.enabled = false; // the two bodies touch, so only the clip moves him

        // Bond turns to the soldier and stays; EnemyGuard puts the soldier at the right distance.
        Vector3 way = target.transform.position - player.transform.position;
        way.y = 0f;
        if (way.sqrMagnitude > 0.0001f) player.transform.rotation = Quaternion.LookRotation(way);
        target.StartTakedown(player.transform);
    }

    private void UpdateTakedown()
    {
        interaction.isUseKeyTaken = true;
        if (!alarm.isRunning)
        {
            End(false); // the mission is over; MissionManager decides if he can move
            return;
        }

        float length = stopTime > 0f ? Mathf.Min(stopTime, clipLength) : clipLength;
        float before = timer;
        timer = Mathf.Min(timer + Time.deltaTime, length);
        PlayAt(tackleSoundTime, before, tackleSounds);
        PlayAt(fallSoundTime, before, fallSounds);
        PlayAt(punchSoundTime, before, punchSounds);
        Vector3 step = new Vector3(moveRight.Evaluate(timer) - moveRight.Evaluate(before), 0f, moveForward.Evaluate(timer) - moveForward.Evaluate(before));
        Move(player.transform.rotation * step);
        if (timer >= length) End(true);
    }

    // Once, in the frame in which the clip reaches this time.
    private void PlayAt(float time, float before, SoundSet set)
    {
        if (before < time && timer >= time && alarm.sounds != null) alarm.sounds.PlayTakedown(set);
    }

    // The clip does not know the walls: he stops in front of them.
    private void Move(Vector3 step)
    {
        if (step.sqrMagnitude < 0.0000001f) return;
        float radius = player.controller.radius;
        Vector3 middle = player.transform.position + Vector3.up * (player.controller.stepOffset + radius + 0.05f);
        int count = Physics.SphereCastNonAlloc(middle, radius, step.normalized, hits, step.magnitude + 0.02f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].transform.IsChildOf(player.transform) || hits[i].transform.IsChildOf(target.transform)) continue;
            return;
        }
        player.transform.position += step;
    }

    private void End(bool canMove)
    {
        isActive = false;
        player.controller.enabled = true;
        if (canMove)
        {
            player.canMove = true;
            if (comicWords != null) comicWords.Show(takedownWord, target.transform.position + Vector3.up);
        }
        target.EndTakedown();
        target = null;
        interaction.isUseKeyTaken = false;
    }

    private void OnGUI()
    {
        if (target == null || isActive) return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontStyle = FontStyle.Bold;
        }
        style.fontSize = fontSize;
        Rect rect = new Rect(0f, Screen.height * 0.5f + 60f, Screen.width, fontSize * 2f);
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), prompt, style);
        style.normal.textColor = Color.white;
        GUI.Label(rect, prompt, style);
    }
}
