using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// The three volumes of the options in the pause menu: effects, voices and music. Every Audio Source plays through a group of
/// the mixer (its Output field), so moving a slider changes all of them at once. The values are kept after the game is closed.
/// </summary>
public class SoundOptions : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("AM_Game_01a. Grupları: Effects, Voice, Music. Yeni bir Audio Source'un Output alanına bunlardan biri atanmalı.")]
    public AudioMixer mixer;

    [Header("Mixer parameters (AM_Game_01a'daki isimlerle aynı)")]
    public string effectsParameter = "EffectsVolume";
    public string voiceParameter = "VoiceVolume";
    public string musicParameter = "MusicVolume";

    [Header("Volumes (oyuncu değiştirmediyse bunlar, 0 = sessiz, 1 = tam)")]
    [Range(0f, 1f)] public float effects = 1f;
    [Range(0f, 1f)] public float voice = 1f;
    [Range(0f, 1f)] public float music = 1f;

    // In Start: Unity ignores mixer values that are set in Awake.
    private void Start()
    {
        if (mixer == null)
        {
            Debug.LogWarning("SoundOptions: Mixer boş, ses ayarları çalışmaz.", this);
            return;
        }
        effects = PlayerPrefs.GetFloat(effectsParameter, effects);
        voice = PlayerPrefs.GetFloat(voiceParameter, voice);
        music = PlayerPrefs.GetFloat(musicParameter, music);
        Apply();
    }

    /// <summary>0 = effects, 1 = voice, 2 = music.</summary>
    public float Get(int number)
    {
        return number == 0 ? effects : number == 1 ? voice : music;
    }

    /// <summary>0 = effects, 1 = voice, 2 = music. The sound changes at once.</summary>
    public void Set(int number, float value)
    {
        value = Mathf.Clamp01(value);
        if (number == 0) effects = value;
        else if (number == 1) voice = value;
        else music = value;
        Apply();
    }

    public void Save()
    {
        PlayerPrefs.SetFloat(effectsParameter, effects);
        PlayerPrefs.SetFloat(voiceParameter, voice);
        PlayerPrefs.SetFloat(musicParameter, music);
        PlayerPrefs.Save();
    }

    private void Apply()
    {
        if (mixer == null) return;
        mixer.SetFloat(effectsParameter, ToDecibel(effects));
        mixer.SetFloat(voiceParameter, ToDecibel(voice));
        mixer.SetFloat(musicParameter, ToDecibel(music));
    }

    private float ToDecibel(float value)
    {
        return value > 0.0001f ? Mathf.Log10(value) * 20f : -80f;
    }
}
