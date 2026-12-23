using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum CodecState { Closed, Calling, Talking }

/// <summary>
/// M: Bond calls M over the radio. It uses the same talking box as the briefings (BriefingScreen), and the game goes on meanwhile.
/// M answers with one of the recordings in GameAudio > M CODEC: random, and none comes again before all the others have played.
/// M again, or the skip key of the briefings, ends the talk. Every reference is assigned in the Inspector.
/// </summary>
public class CodecScreen : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public GameAudio sounds;
    [Tooltip("Sadece görev sürerken konuşulur (inişteki brief bittikten sonra).")]
    public MissionManager mission;
    [Tooltip("Konuşma kutusu: briflerin kullandığı Briefing Screen.")]
    public BriefingScreen briefingScreen;

    [Header("Talk (burayı doldur)")]
    [Tooltip("Kutuda görünen isim ve fotoğraflar. Yazıları Lines'a değil, aşağıdaki Talk Texts'e yaz.")]
    public Briefing talk = new Briefing();
    [Tooltip("Kayıtların yazıları. Sırası GameAudio > M CODEC > Radio Talks > Clips ile aynı: Element 0 ilk kaydın yazısı.")]
    [TextArea(2, 5)] public List<string> talkTexts = new List<string>();
    public string callingText = "CALLING...";
    [Tooltip("Kayıt listesi boşken çıkan yazı.")]
    public string noAnswerText = "NO ANSWER";

    [Header("Key and timing (saniye)")]
    public Key callKey = Key.M;
    [Tooltip("M açana kadar geçen en kısa süre. Çağrı sesi daha uzunsa o bitene kadar beklenir.")]
    public float callTime = 1.2f;

    [Header("State (oyun sırasında izlemek için)")]
    public CodecState state = CodecState.Closed;
    public float timer;
    public float length;

    private void Start()
    {
        if (sounds == null || mission == null || briefingScreen == null)
        {
            Debug.LogWarning("CodecScreen: Sounds, Mission ve Briefing Screen Inspector'dan atanmalı. M çalışmaz.", this);
            enabled = false;
            return;
        }
        if (sounds.radioTalks.clips.Count == 0) Debug.LogWarning("CodecScreen: GameAudio > M CODEC > Radio Talks boş, M cevap vermez.", this);
    }

    private void Update()
    {
        if (AudioListener.pause || Time.timeScale == 0f) return; // the pause menu or the map is open

        bool pressed = Keyboard.current != null && Keyboard.current[callKey].wasPressedThisFrame;
        if (state == CodecState.Closed)
        {
            if (pressed && mission.state == MissionState.Running && !briefingScreen.isPlaying) Call();
            return;
        }
        if (pressed) briefingScreen.Stop();
        if (!briefingScreen.isPlaying) // over, skipped or ended with M
        {
            state = CodecState.Closed;
            return;
        }

        timer += Time.unscaledDeltaTime; // the voice does not slow down in slow motion
        if (state == CodecState.Calling && timer > length) Answer();
    }

    private void Call()
    {
        timer = 0f;
        length = callTime;
        if (sounds.codecCall != null) length = Mathf.Max(length, sounds.codecCall.length);
        if (Show(callingText, sounds.codecCall)) state = CodecState.Calling;
    }

    private void Answer()
    {
        AudioClip voice = sounds.radioTalks.Next();
        string text = noAnswerText;
        if (voice != null)
        {
            int number = sounds.radioTalks.clips.IndexOf(voice);
            text = number < talkTexts.Count ? talkTexts[number] : "";
        }
        state = CodecState.Talking;
        if (!Show(text, voice)) briefingScreen.Stop();
    }

    private bool Show(string text, AudioClip voice)
    {
        talk.lines.Clear();
        if (text != "") talk.lines.Add(text);
        return briefingScreen.Play(talk, voice);
    }
}
