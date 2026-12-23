using UnityEngine;

/// <summary>
/// Shows an object when the skydive is over. The parachute hangs in the oak only after Mr. Bond has landed with it.
/// Nothing is found or added by code: both references are assigned in the Inspector.
/// </summary>
public class ShowAfterLanding : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Sahnedeki Skydive Intro.")]
    public SkydiveIntro skydive;
    [Tooltip("İnince görünecek obje. Sahnede kapalı dursun.")]
    public GameObject shownObject;

    private void Start()
    {
        if (skydive != null && shownObject != null) return;

        Debug.LogError("ShowAfterLanding: Skydive ve Shown Object Inspector'dan atanmalı.", this);
        enabled = false;
    }

    private void Update()
    {
        if (skydive.state != SkydiveState.Landed && skydive.state != SkydiveState.LandingBriefing) return;

        shownObject.SetActive(true);
        enabled = false;
    }
}
