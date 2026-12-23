using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One sound with several recordings (01, 02, 03, 04), like Valve's sound scripts in Half-Life 2 and Team Fortress 2:
/// a random one plays, none comes again before the others have played, and pitch and volume change a little every time.
/// </summary>
[Serializable]
public class SoundSet
{
    [Tooltip("Aynı sesin numaralı kayıtları. Rastgele biri çalar, hepsi çalmadan aynısı tekrar gelmez.")]
    public List<AudioClip> clips = new List<AudioClip>();
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("Her çalışta sesin yüksekliği rastgele bu iki sayı arasıyla çarpılır.")]
    public Vector2 volumeRange = new Vector2(0.9f, 1f);
    [Tooltip("Her çalışta sesin tonu rastgele bu iki sayı arasında olur. 1 = kaydın kendisi. Valve'ın 95-105 aralığı = 0.95-1.05.")]
    public Vector2 pitchRange = new Vector2(0.95f, 1.05f);
    [Tooltip("Adımlar için: 1. ve 3. kayıt sol ayak, 2. ve 4. kayıt sağ ayak. Ayaklar sırayla çalar.")]
    public bool leftAndRight;

    private List<int> played = new List<int>();
    private List<int> choices = new List<int>();
    private int last = -1;
    private int foot;

    /// <summary>The next recording, or null when the list is empty.</summary>
    public AudioClip Next()
    {
        bool feet = leftAndRight && clips.Count > 1;
        if (feet) foot = 1 - foot;

        FindChoices(feet);
        if (choices.Count == 0)
        {
            // All of them (of this foot) have played: start again, but not with the last one.
            for (int i = played.Count - 1; i >= 0; i--)
            {
                if (!feet || played[i] % 2 == foot) played.RemoveAt(i);
            }
            FindChoices(feet);
            if (choices.Count > 1) choices.Remove(last);
        }
        if (choices.Count == 0) return null;

        last = choices[UnityEngine.Random.Range(0, choices.Count)];
        played.Add(last);
        return clips[last];
    }

    private void FindChoices(bool feet)
    {
        choices.Clear();
        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i] != null && !played.Contains(i) && (!feet || i % 2 == foot)) choices.Add(i);
        }
    }
}
