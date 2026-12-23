using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum CodecState { Closed, Calling, Talking }

/// <summary>When M says a line by himself.</summary>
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
    [Tooltip("Kendiliğinden söylemez. Alarm varken ya da söyleyecek başka şey kalmayınca M'ye basılırsa söyler.")] NoTimeToTalk
}

[System.Serializable]
public class CodecLine
{
    public CodecMoment moment;
    [Tooltip("Yazılar ve fotoğraflar. Lines'taki her eleman ayrı bir ekran.")]
    public Briefing talk = new Briefing();
    [Tooltip("M'in sesi. Boşsa sadece yazı çıkar.")]
    public AudioClip voice;
    [Tooltip("Açık: bu oyunda söylendi.")]
    public bool isTold;
}

/// <summary>
/// M gives tips over the radio while the mission runs, each one once, at the moment it is about. It uses the same talking box as the
/// briefings (BriefingScreen), and the game goes on meanwhile. Bond can also call him with M: he says the next line he has not said yet.
/// M again, or the skip key of the briefings, ends the talk. Every reference is assigned in the Inspector.
/// </summary>
public class CodecScreen : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public GameAudio sounds;
    [Tooltip("Sadece görev sürerken konuşulur (inişteki brief bittikten sonra). Bond, silahlar ve askerler de buradan okunur.")]
    public MissionManager mission;
    [Tooltip("Konuşma kutusu: briflerin kullandığı Briefing Screen.")]
    public BriefingScreen briefingScreen;

    [Header("Talks (burayı doldur)")]
    [Tooltip("M'in konuşmaları. Her birinin kendi ses kutusu (Voice) var. M'ye basınca bu sırayla gelir.")]
    public List<CodecLine> lines = new List<CodecLine>();
    public string speaker = "M";
    public string callingText = "CALLING...";
    [Tooltip("Ararken karede duran fotoğraf.")]
    public Texture callingPhoto;

    [Header("Key and timing (saniye)")]
    public Key callKey = Key.M;
    [Tooltip("M açana kadar geçen en kısa süre. Çağrı sesi daha uzunsa o bitene kadar beklenir.")]
    public float callTime = 1.2f;
    [Tooltip("Görevin başındaki ilk cümle bu kadar saniye sonra.")]
    public float startTime = 2f;
    [Tooltip("Görevin başındaki ikinci cümle (After Start) bu kadar saniye sonra.")]
    public float afterStartTime = 25f;
    [Tooltip("Sakin zaman cümlesi en erken bu kadar saniye sonra.")]
    public float quietTime = 150f;
    [Tooltip("M kendiliğinden konuşunca iki konuşma arası en az bu kadar.")]
    public float pauseBetween = 12f;

    [Header("Distances (metre)")]
    public float nearDistance = 25f;
    public float veryNearDistance = 14f;

    [Header("State (oyun sırasında izlemek için)")]
    public CodecState state = CodecState.Closed;
    public float timer;
    public float length;
    [Tooltip("Görevin başından beri geçen süre.")]
    public float missionTime;
    [Tooltip("M'in kendiliğinden konuşabilmesine kalan süre.")]
    public float pauseLeft;
    [Tooltip("En yakın ayakta askerin uzaklığı.")]
    public float soldierDistance;

    private readonly Briefing calling = new Briefing();

    private void Start()
    {
        if (sounds == null || mission == null || briefingScreen == null)
        {
            Debug.LogWarning("CodecScreen: Sounds, Mission ve Briefing Screen Inspector'dan atanmalı. M konuşmaz.", this);
            enabled = false;
            return;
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
        if (AudioListener.pause || Time.timeScale == 0f) return; // the pause menu or the map is open

        bool running = mission.state == MissionState.Running && mission.alarm.isRunning; // not in the scene of the truck
        if (running) missionTime += Time.deltaTime;
        if (state != CodecState.Closed && (!running || !briefingScreen.isPlaying)) // over, skipped, or the mission has ended
        {
            if (!running) briefingScreen.Stop();
            state = CodecState.Closed;
            pauseLeft = pauseBetween;
        }
        if (!running) return;

        bool pressed = Keyboard.current != null && Keyboard.current[callKey].wasPressedThisFrame;
        if (state == CodecState.Closed)
        {
            pauseLeft = briefingScreen.isPlaying ? pauseBetween : Mathf.Max(0f, pauseLeft - Time.deltaTime);
            if (briefingScreen.isPlaying) return; // another talk has the box
            if (pressed) Call();
            else if (pauseLeft <= 0f && !mission.alarm.isAlert) SpeakAtMoment();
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

    // ---------- M speaks by himself ----------

    private void SpeakAtMoment()
    {
        soldierDistance = NearestSoldier();
        foreach (CodecLine line in lines)
        {
            if (line.isTold || !IsNow(line.moment)) continue;
            Say(line);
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
            case CodecMoment.HostageCarried: return mission.pickUp.carried != null;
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
        if (briefingScreen.Play(calling, sounds.codecCall)) state = CodecState.Calling;
    }

    // The next one he has not said. In an alarm, and when nothing is left, he has no time to talk.
    private CodecLine NextLine()
    {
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
        briefingScreen.Play(line.talk, line.voice);
    }
}
