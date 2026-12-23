using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class GuardLine
{
    [Tooltip("Konuşan: Guards listesindeki sırası (0 = ilk asker).")]
    public int guard;
    [TextArea(1, 3)] public string text = "";
}

[System.Serializable]
public class GuardTalk
{
    public List<GuardLine> lines = new List<GuardLine>();
}

/// <summary>
/// Two (or more) soldiers who talk when they are close to each other and nothing is wrong. They stop, face each other,
/// say the lines one after another and go on with their patrol. The next time they say the next talk of the list.
/// Every reference is assigned in the Inspector.
/// </summary>
public class GuardConversation : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Konuşan askerler.")]
    public List<EnemyGuard> guards = new List<EnemyGuard>();
    public SubtitleScreen subtitles;
    public AlarmSystem alarm;

    [Header("Talks (burayı doldur)")]
    [Tooltip("Askerlerin alt yazıdaki adları, Guards ile aynı sırada. Boşsa 'Asker'.")]
    public List<string> speakerNames = new List<string>();
    [Tooltip("Her buluşmada sıradaki konuşma geçer.")]
    public List<GuardTalk> talks = new List<GuardTalk>();

    [Header("Timing")]
    [Tooltip("Birbirlerine bu kadar yaklaşınca konuşurlar (metre).")]
    public float meetDistance = 4f;
    [Tooltip("Bir harfin okunma süresi (saniye).")]
    public float secondsPerLetter = 0.065f;
    [Tooltip("En kısa satırın süresi (saniye).")]
    public float shortestLine = 1.8f;
    [Tooltip("İki konuşma arasındaki süre (saniye).")]
    public float pauseBetweenTalks = 20f;

    [Header("State (oyun sırasında izlemek için)")]
    public bool isTalking;
    public int talkIndex;
    public int lineIndex;

    private float timer;

    private void Start()
    {
        if (guards.Count >= 2 && !guards.Contains(null) && subtitles != null && alarm != null && talks.Count > 0) return;
        Debug.LogWarning("GuardConversation: en az iki asker, Subtitles, Alarm ve bir konuşma Inspector'dan atanmalı. Konuşmazlar.", this);
        enabled = false;
    }

    private void Update()
    {
        timer -= Time.deltaTime;
        if (isTalking)
        {
            // Anything wrong (a soldier noticed something, alarm, mission over): the talk stops.
            foreach (EnemyGuard guard in guards)
            {
                if (guard.state == GuardState.Talking && alarm.isRunning && !alarm.isAlert && !alarm.isWatchOut) continue;
                StopTalk();
                return;
            }
            if (timer > 0f) return;
            lineIndex++;
            if (lineIndex < talks[talkIndex].lines.Count)
            {
                SayLine();
                return;
            }
            StopTalk();
            talkIndex = (talkIndex + 1) % talks.Count;
            return;
        }

        if (timer > 0f || !alarm.isRunning || alarm.isAlert || talks[talkIndex].lines.Count == 0) return;
        for (int i = 0; i < guards.Count; i++)
        {
            if (!guards[i].IsCalm) return;
            if (Vector3.Distance(guards[0].transform.position, guards[i].transform.position) > meetDistance) return;
        }

        isTalking = true;
        lineIndex = 0;
        for (int i = 0; i < guards.Count; i++) guards[i].Talk(guards[i == 0 ? 1 : 0].transform);
        SayLine();
    }

    private void SayLine()
    {
        GuardLine line = talks[talkIndex].lines[lineIndex];
        int speaker = Mathf.Clamp(line.guard, 0, guards.Count - 1);
        string speakerName = speaker < speakerNames.Count ? speakerNames[speaker] : "Asker";
        timer = Mathf.Max(shortestLine, line.text.Length * secondsPerLetter);
        foreach (EnemyGuard guard in guards) subtitles.Clear(guard.transform);
        subtitles.Show(speakerName, line.text, guards[speaker].transform, timer);
    }

    private void StopTalk()
    {
        isTalking = false;
        timer = pauseBetweenTalks;
        foreach (EnemyGuard guard in guards)
        {
            guard.Talk(null);
            if (!alarm.isAlert) subtitles.Clear(guard.transform); // on alert the shout stays
        }
    }
}
