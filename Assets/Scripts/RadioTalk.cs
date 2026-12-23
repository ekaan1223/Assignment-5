using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// B: Bond calls M. M answers with one of the recordings in GameAudio > M Radio, on the same screen as the briefings.
/// The recordings come in random order and none comes again before all the others have played.
/// Only during the mission, and never while M is already talking. Every reference is assigned in the Inspector.
/// </summary>
public class RadioTalk : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public GameAudio sounds;
    public BriefingScreen briefingScreen;
    [Tooltip("Sadece görev sürerken konuşulur (inişteki brief bittikten sonra).")]
    public MissionManager mission;

    [Header("Key")]
    public Key talkKey = Key.B;

    [Header("M'in ekranı")]
    [Tooltip("İsim, video ve resim. Lines boş kalabilir; yazılırsa her konuşmada aynı yazı çıkar.")]
    public Briefing screen = new Briefing();

    private void Start()
    {
        if (sounds == null || briefingScreen == null || mission == null)
        {
            Debug.LogWarning("RadioTalk: Sounds, Briefing Screen ve Mission Inspector'dan atanmalı. B çalışmaz.", this);
            enabled = false;
            return;
        }
        if (sounds.radioTalks.clips.Count == 0) Debug.LogWarning("RadioTalk: GameAudio > Radio Talks boş, B'ye basınca M konuşmaz.", this);
    }

    private void Update()
    {
        if (mission.state == MissionState.Running) briefingScreen.LoadVideo(screen.video); // does nothing when it already waits
        if (Keyboard.current == null || !Keyboard.current[talkKey].wasPressedThisFrame) return;
        if (mission.state != MissionState.Running || briefingScreen.isPlaying) return;

        AudioClip voice = sounds.radioTalks.Next();
        if (voice != null) briefingScreen.Play(screen, voice);
    }
}
