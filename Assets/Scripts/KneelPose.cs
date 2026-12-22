using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Puts the character on one knee with a hand on his ear while he listens to a briefing. The character has no animations,
/// so the pose is a list of bone angles. Every bone is assigned in the Inspector.
/// With Blend From Animation it goes on top of the playing clip, so he kneels down from the animated pose.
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
    [Tooltip("Açık: poz, oynayan animasyonun üstüne biner; eğilme ve kalkma animasyondan yumuşak geçer. Kapalı: T duruşundan geçer. Animator oynamıyorsa kapalı olmalı.")]
    public bool blendFromAnimation;

    [Header("State (oyun sırasında izlemek için)")]
    public bool isKneeling;
    [Tooltip("0 = ayakta, 1 = eğilmiş.")]
    public float amount;

    private Quaternion[] standRotations;
    private Vector3 standHips;
    private Quaternion standHipsRotation;

    private void Start()
    {
        if (hips == null || bones.Count == 0 || bones.Count != kneelAngles.Count)
        {
            Debug.LogWarning("KneelPose: Hips, Bones ve Kneel Angles Inspector'dan doldurulmalı. Karakter eğilmez.", this);
            enabled = false;
            return;
        }

        standHips = hips.localPosition;
        standHipsRotation = hips.localRotation;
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
            // The Animator writes the bones again in every frame, so right now they hold the clip's pose.
            Quaternion from = blendFromAnimation ? bones[i].localRotation : standRotations[i];
            bones[i].localRotation = Quaternion.Slerp(from, Quaternion.Euler(kneelAngles[i]), t);
        }

        Vector3 drop = hips.parent.InverseTransformVector(Vector3.down * hipsDrop);
        if (blendFromAnimation)
        {
            hips.localPosition = Vector3.Lerp(hips.localPosition, standHips + drop, t);
            hips.localRotation = Quaternion.Slerp(hips.localRotation, standHipsRotation, t);
        }
        else
        {
            hips.localPosition = standHips + drop * t;
        }
    }
}
