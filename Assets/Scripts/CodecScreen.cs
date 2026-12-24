using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum CodecState { Closed, Calling, Talking }

/// <summary>When M calls because of a line. He says it when Bond answers.</summary>
public enum CodecMoment
{
    [Tooltip("Görev başlar başlamaz.")] MissionStart,
    [Tooltip("Görevin başında, ilk cümleden biraz sonra.")] AfterStart,
    [Tooltip("Ayakta duran Bond'a bir asker yakınken.")] SoldierNear,
    [Tooltip("Kaleye girince bir asker çok yakınken ya da sis bombası seçilince.")] SoldierVeryNear,
    [Tooltip("Bond ilk rehineyi omzuna alınca.")] HostageCarried,
    [Tooltip("Bond kancayla yüksek bir yere asılınca ya da dala çıkınca.")] HighUp,
    [Tooltip("Susturuculu mermi seçilince.")] SilencerChosen,
    [Tooltip("Görev ilerlemişken etrafta asker yokken.")] QuietTime,
    [Tooltip("Bunun için aramaz. Alarm varken ya da söyleyecek başka şey kalmayınca M'ye basılırsa söyler.")] NoTimeToTalk
}

[System.Serializable]
public class CodecLine
{
    public CodecMoment moment;
    [Tooltip("Yazılar ve fotoğraflar. Lines'taki her eleman ayrı bir ekran.")]
    public Briefing talk = new Briefing();
    [Tooltip("M'in sesi. Boşsa sadece yazı çıkar.")]
    public AudioClip voice;
    [Tooltip("Açık: bu oyunda söylendi. Oyuncu durup dururken arayınca bir daha gelmez.")]
    public bool isTold;
    [Tooltip("Açık: M bu cümle için bir kez aradı.")]
    public bool hasRung;
}

/// <summary>
/// M's tips over the radio while the mission runs. At the moment a line is about, the radio rings once, and M says it when Bond answers with
/// the call key, also when he calls later. Without such a call M says the next line that Bond has not heard yet; a line heard that way can
/// still ring when its moment comes. It uses the same talking box as the briefings (BriefingScreen).
/// While they talk the whole game stands still, only the music, M and his box go on. The call key ends the talk too.
/// Every reference is assigned in the Inspector.
/// </summary>
public class CodecScreen : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public GameAudio sounds;
    [Tooltip("Sadece görev sürerken konuşulur (inişteki brief bittikten sonra). Bond, silahlar ve askerler de buradan okunur.")]
    public MissionManager mission;
    [Tooltip("Konuşma kutusu: briflerin kullandığı Briefing Screen.")]
    public BriefingScreen briefingScreen;
    [Tooltip("M ile konuşurken fare kamerayı döndürmesin diye.")]
    public ThirdPersonCamera cameraRig;
    [Tooltip("M ile konuşurken kapanan scriptler: tuş ya da fare okuyan her şey. Pause Menu, kamera ve Spy Vision burada olmaz.")]
    public List<MonoBehaviour> turnOffWhileTalking = new List<MonoBehaviour>();

    [Header("Talks (burayı doldur)")]
    [Tooltip("M'in konuşmaları. Her birinin kendi ses kutusu (Voice) var. M'ye basınca bu sırayla gelir.")]
    public List<CodecLine> lines = new List<CodecLine>();
    public string speaker = "M";
    public string callingText = "CALLING...";
    [Tooltip("Ararken karede duran fotoğraf.")]
    public Texture callingPhoto;

    [Header("Key and timing (saniye)")]
    public Key callKey = Key.M;
    [Tooltip("M'in telsizi bu kadar kez çalar. Açılmazsa susar; oyuncu sonra arayınca yine o cümle gelir.")]
    public int ringCount = 3;
    [Tooltip("İki çalış arasındaki sessizlik.")]
    public float ringPause = 1.2f;
    [Tooltip("M açana kadar geçen en kısa süre. Çağrı sesi daha uzunsa o bitene kadar beklenir.")]
    public float callTime = 1.2f;
    [Tooltip("Görevin başındaki ilk cümle için bu kadar saniye sonra arar.")]
    public float startTime = 2f;
    [Tooltip("Görevin başındaki ikinci cümle (After Start) bu kadar saniye sonra.")]
    public float afterStartTime = 25f;
    [Tooltip("Sakin zaman cümlesi en erken bu kadar saniye sonra.")]
    public float quietTime = 150f;
    [Tooltip("Bir konuşmadan ya da çalıştan sonra M en erken bu kadar saniye sonra yine arar.")]
    public float pauseBetween = 12f;

    [Header("Distances (metre)")]
    public float nearDistance = 25f;
    public float veryNearDistance = 14f;

    [Header("Look (çalarken)")]
    public string ringText = "M IS CALLING   [M]";
    public int ringFontSize = 26;
    public Color ringColor = new Color(1f, 0.85f, 0.1f, 1f);
    [Tooltip("Yazının ekranın üstünden uzaklığı (piksel).")]
    public float ringHeight = 120f;

    [Header("State (oyun sırasında izlemek için)")]
    public CodecState state = CodecState.Closed;
    public float timer;
    public float length;
    [Tooltip("Görevin başından beri geçen süre.")]
    public float missionTime;
    [Tooltip("M'in yine arayabilmesine kalan süre.")]
    public float pauseLeft;
    [Tooltip("En yakın ayakta askerin uzaklığı.")]
    public float soldierDistance;
    [Tooltip("Telsizin susmasına kalan süre. 0 = çalmıyor.")]
    public float ringLeft;
    [Tooltip("M'in aradığı ama henüz söyleyemediği cümle sayısı.")]
    public int callsMissed;
    [Tooltip("Açık: M ile konuşuluyor, oyun duruyor.")]
    public bool isFrozen;

    private readonly Briefing calling = new Briefing();
    private readonly List<CodecLine> waiting = new List<CodecLine>(); // he rang for these, the newest is the last
    private readonly List<MonoBehaviour> turnedOff = new List<MonoBehaviour>();
    private bool wasLookLocked;
    private float nextRing;
    private GUIStyle style;

    private void Start()
    {
        useGUILayout = false; // OnGUI uses fixed positions only, so Unity can skip its layout step every frame.
        if (sounds == null || mission == null || briefingScreen == null)
        {
            Debug.LogWarning("CodecScreen: Sounds, Mission ve Briefing Screen Inspector'dan atanmalı. M konuşmaz.", this);
            enabled = false;
            return;
        }
        if (sounds.codecCall == null) Debug.LogWarning("CodecScreen: GameAudio > Codec Call boş, M arayınca ses çalmaz, sadece yazı çıkar.", this);
        if (mission.truck == null) Debug.LogWarning("CodecScreen: Mission Manager > Truck boş, konuşurken durduracak süre yok.", this);
        if (cameraRig == null || turnOffWhileTalking.Count == 0)
        {
            Debug.LogWarning("CodecScreen: Camera Rig ya da Turn Off While Talking boş. M ile konuşurken bazı tuşlar yine çalışır.", this);
        }
        if (lines.Count == 0) Debug.LogWarning("CodecScreen: Lines boş, M'in söyleyecek şeyi yok.", this);
        int silent = 0;
        foreach (CodecLine line in lines)
        {
            if (line.voice == null) silent++;
        }
        if (silent > 0) Debug.LogWarning("CodecScreen: " + silent + " konuşmanın Voice kutusu boş, onlar sadece yazıyla çıkar.", this);
    }

    private void Update()
    {
        if (AudioListener.pause || (Time.timeScale == 0f && !isFrozen)) return; // the pause menu or the map is open

        bool running = mission.state == MissionState.Running && mission.alarm.isRunning; // not in the scene of the truck
        if (running) missionTime += Time.deltaTime;
        if (state != CodecState.Closed && (!running || !briefingScreen.isPlaying)) // over, skipped, or the mission has ended
        {
            if (!running) briefingScreen.Stop();
            state = CodecState.Closed;
            pauseLeft = pauseBetween;
        }
        if (!running)
        {
            StopRinging();
            return;
        }

        bool pressed = Keyboard.current != null && Keyboard.current[callKey].wasPressedThisFrame;
        if (state == CodecState.Closed)
        {
            pauseLeft = briefingScreen.isPlaying ? pauseBetween : Mathf.Max(0f, pauseLeft - Time.deltaTime);
            if (briefingScreen.isPlaying) return; // another talk has the box
            if (pressed)
            {
                bool answers = ringLeft > 0f;
                StopRinging();
                if (answers) Say(NextLine());
                else Call();
            }
            else if (mission.alarm.isAlert) StopRinging();
            else if (ringLeft > 0f) KeepRinging();
            else if (pauseLeft <= 0f) RingAtMoment();
            return;
        }
        if (pressed)
        {
            briefingScreen.Stop();
            return;
        }
        timer += Time.unscaledDeltaTime; // the voice does not slow down in slow motion
        if (state == CodecState.Calling && timer > length) Say(NextLine());
    }

    // After every Update, so the Space that closes the box does not make him jump as well.
    private void LateUpdate()
    {
        SetListening(briefingScreen.isPlaying);
        bool talks = state != CodecState.Closed && briefingScreen.isPlaying; // not the briefings of the opening
        if (talks && !isFrozen) Freeze();
        else if (!talks && isFrozen) Unfreeze();
        if (isFrozen) Time.timeScale = 0f; // every frame, because the pause menu sets it back to 1
    }

    private void OnDestroy()
    {
        if (isFrozen) Time.timeScale = 1f; // Restart in the middle of a talk
    }

    private void Freeze()
    {
        isFrozen = true;
        turnedOff.Clear();
        foreach (MonoBehaviour script in turnOffWhileTalking)
        {
            if (script == null || !script.enabled) continue;
            turnedOff.Add(script);
            script.enabled = false;
        }
        sounds.PauseWorld(true);

        // After the scripts: the weapon menu gives the camera back when it is turned off.
        if (cameraRig == null) return;
        wasLookLocked = cameraRig.isLookLocked;
        cameraRig.isLookLocked = true;
    }

    private void Unfreeze()
    {
        isFrozen = false;
        Time.timeScale = 1f;
        if (cameraRig != null) cameraRig.isLookLocked = wasLookLocked;
        sounds.PauseWorld(false);
        foreach (MonoBehaviour script in turnedOff)
        {
            if (script != null) script.enabled = true;
        }
        turnedOff.Clear();
    }

    private void OnDisable()
    {
        if (mission != null && mission.player != null) SetListening(false);
    }

    private void SetListening(bool on)
    {
        mission.player.isListening = on;
        if (mission.truck != null) mission.truck.isTimeStopped = on;
    }

    // ---------- M calls ----------

    /// <summary>The radio is free.</summary>
    public bool CanRing
    {
        get { return enabled && state == CodecState.Closed && ringLeft <= 0f && pauseLeft <= 0f && !briefingScreen.isPlaying; }
    }

    /// <summary>M calls. He says this when Bond answers, or the next time Bond calls him.</summary>
    public void Ring(Briefing talk, AudioClip voice)
    {
        Ring(new CodecLine { talk = talk, voice = voice });
    }

    private void Ring(CodecLine line)
    {
        line.hasRung = true;
        waiting.Add(line);
        callsMissed = waiting.Count;
        ringLeft = ringCount * (RingLength + ringPause) - ringPause; // it ends with the last ring
        nextRing = 0f;
    }

    private void KeepRinging()
    {
        ringLeft -= Time.unscaledDeltaTime;
        nextRing -= Time.unscaledDeltaTime;
        if (ringLeft <= 0f) StopRinging();
        else if (nextRing <= 0f)
        {
            sounds.PlayVoice(sounds.codecCall);
            nextRing = ringPause + RingLength;
        }
    }

    private float RingLength
    {
        get { return sounds.codecCall != null ? sounds.codecCall.length : 1f; }
    }

    private void StopRinging()
    {
        if (nextRing == 0f && ringLeft <= 0f) return;
        ringLeft = 0f;
        nextRing = 0f;
        pauseLeft = pauseBetween;
        sounds.StopVoice();
    }

    private void RingAtMoment()
    {
        soldierDistance = NearestSoldier();
        foreach (CodecLine line in lines)
        {
            if (line.hasRung || !IsNow(line.moment)) continue;
            Ring(line);
            return;
        }
    }

    private bool IsNow(CodecMoment moment)
    {
        InteractionState bond = mission.interaction.state;
        WeaponItem weapon = mission.weapons != null ? mission.weapons.selected : WeaponItem.SleepDart;
        switch (moment)
        {
            case CodecMoment.MissionStart: return missionTime > startTime;
            case CodecMoment.AfterStart: return missionTime > afterStartTime;
            case CodecMoment.SoldierNear: return soldierDistance < nearDistance && !mission.player.isCrouching && bond == InteractionState.Free;
            case CodecMoment.SoldierVeryNear: return weapon == WeaponItem.SmokeBomb || (mission.reachedCastle && soldierDistance < veryNearDistance);
            case CodecMoment.HostageCarried: return mission.pickUp.carried != null && !mission.pickUp.carried.isThing;
            case CodecMoment.HighUp: return bond == InteractionState.Hanging || bond == InteractionState.OnBranch;
            case CodecMoment.SilencerChosen: return weapon == WeaponItem.SilencedBullet;
            case CodecMoment.QuietTime: return missionTime > quietTime && soldierDistance > nearDistance;
            default: return false;
        }
    }

    private float NearestSoldier()
    {
        float nearest = Mathf.Infinity;
        Vector3 bond = mission.player.transform.position;
        foreach (EnemyGuard guard in mission.alarm.guards)
        {
            if (guard == null || guard.IsDown || !guard.gameObject.activeInHierarchy) continue;
            nearest = Mathf.Min(nearest, Vector3.Distance(guard.transform.position, bond));
        }
        return nearest;
    }

    // ---------- Bond calls ----------

    private void Call()
    {
        timer = 0f;
        length = callTime;
        if (sounds.codecCall != null) length = Mathf.Max(length, sounds.codecCall.length);
        calling.speaker = speaker;
        calling.picture = callingPhoto;
        calling.lines.Clear();
        calling.lines.Add(callingText);
        if (briefingScreen.Play(calling, sounds.codecCall, BriefingEnd.NoKey)) state = CodecState.Calling;
    }

    // First what he rang for, then the next one he has not said. In an alarm, and when nothing is left, he has no time to talk.
    private CodecLine NextLine()
    {
        if (waiting.Count > 0 && !mission.alarm.isAlert) return waiting[waiting.Count - 1];
        CodecLine noTime = null;
        foreach (CodecLine line in lines)
        {
            if (line.moment == CodecMoment.NoTimeToTalk) noTime = line;
            else if (!line.isTold && !mission.alarm.isAlert) return line;
        }
        return noTime;
    }

    private void Say(CodecLine line)
    {
        timer = 0f;
        state = CodecState.Talking;
        if (line == null)
        {
            briefingScreen.Stop();
            return;
        }
        line.isTold = true;
        waiting.Remove(line);
        callsMissed = waiting.Count;
        briefingScreen.Play(line.talk, line.voice, BriefingEnd.WaitsForKey);
    }

    // ---------- Text ----------

    private void OnGUI()
    {
        if (ringLeft <= 0f || AudioListener.pause || Mathf.Repeat(ringLeft, 1f) < 0.25f) return; // it blinks

        if (style == null) style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter };
        style.fontSize = ringFontSize;
        Rect place = new Rect(0f, ringHeight, Screen.width, ringFontSize * 2f);
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(place.x + 2f, place.y + 2f, place.width, place.height), ringText, style);
        style.normal.textColor = ringColor;
        GUI.Label(place, ringText, style);
    }
}
