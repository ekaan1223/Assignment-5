using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Puts the character on one knee with a hand on his ear while he listens to a briefing. The character has no animations,
/// so the pose is a list of bone angles. Every bone is assigned in the Inspector.
/// </summary>
public class KneelPose : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Kalça kemiği. Eğilince aşağı iner.")]
    public Transform hips;
    [Tooltip("Pozda dönen kemikler.")]
    public List<Transform> bones = new List<Transform>();
    [Tooltip("Her kemiğin eğilmiş haldeki yerel açısı. Sırası Bones listesiyle aynı.")]
    public List<Vector3> kneelAngles = new List<Vector3>();

    [Header("Pose")]
    [Tooltip("Kalçanın eğilince indiği mesafe (metre).")]
    public float hipsDrop = 0.38f;
    [Tooltip("Eğilme ve kalkma süresi (saniye).")]
    public float blendTime = 0.6f;

    [Header("State (oyun sırasında izlemek için)")]
    public bool isKneeling;
    [Tooltip("0 = ayakta, 1 = eğilmiş.")]
    public float amount;

    private Quaternion[] standRotations;
    private Vector3 standHips;

    private void Start()
    {
        if (hips == null || bones.Count == 0 || bones.Count != kneelAngles.Count)
        {
            Debug.LogWarning("KneelPose: Hips, Bones ve Kneel Angles Inspector'dan doldurulmalı. Karakter eğilmez.", this);
            enabled = false;
            return;
        }

        standHips = hips.localPosition;
        standRotations = new Quaternion[bones.Count];
        for (int i = 0; i < bones.Count; i++) standRotations[i] = bones[i].localRotation;
    }

    private void LateUpdate()
    {
        if (!isKneeling && amount <= 0f) return;

        amount = Mathf.MoveTowards(amount, isKneeling ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, blendTime));
        float t = Mathf.SmoothStep(0f, 1f, amount);
        for (int i = 0; i < bones.Count; i++)
        {
            bones[i].localRotation = Quaternion.Slerp(standRotations[i], Quaternion.Euler(kneelAngles[i]), t);
        }
        hips.localPosition = standHips + hips.parent.InverseTransformVector(Vector3.down * hipsDrop) * t;
    }
}
