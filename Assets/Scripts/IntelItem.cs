using UnityEngine;

public enum IntelState
{
    Waiting,
    Collected,
    Burnt
}

/// <summary>A document. Bond takes it with E (PlayerPickUp); the AlarmSystem burns it during the countdown.</summary>
public class IntelItem : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Görünen obje. Toplanınca ya da yanınca kapanır.")]
    public GameObject visual;
    [Tooltip("Boşsa yanarken yazı çıkmaz.")]
    public ComicWords comicWords;

    public string burnWord = "FWOOSH!";

    [Header("State (oyun sırasında izlemek için)")]
    public IntelState state = IntelState.Waiting;

    private void Start()
    {
        if (visual == null) Debug.LogWarning("IntelItem: Visual Inspector'dan atanmalı, yoksa belge toplanınca kaybolmaz.", this);
    }

    public void Collect()
    {
        state = IntelState.Collected;
        if (visual != null) visual.SetActive(false);
    }

    /// <summary>Returns false when Bond already has it.</summary>
    public bool Burn()
    {
        if (state != IntelState.Waiting) return false;
        state = IntelState.Burnt;
        if (visual != null) visual.SetActive(false);
        if (comicWords != null) comicWords.Show(burnWord, transform.position + Vector3.up * 0.5f);
        return true;
    }

    public void ResetItem()
    {
        state = IntelState.Waiting;
        if (visual != null) visual.SetActive(true);
    }
}
