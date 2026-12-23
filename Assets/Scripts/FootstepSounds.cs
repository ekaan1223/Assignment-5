using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bond's footsteps, like in Half-Life 2: the ground decides the sound, the feet take turns, running is loud and crouching is quiet.
/// Also the landing after a jump and the climb onto a ledge. The sounds themselves are in GameAudio.
/// </summary>
public class FootstepSounds : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public PlayerController player;
    public CharacterController controller;
    public PlayerInteraction interaction;
    [Tooltip("Sahnedeki GameAudio objesi. Sesler orada: Footsteps And Climbing.")]
    public GameAudio sounds;

    [Header("Ground")]
    [Tooltip("Metal zeminler (uçak). Bunların altındaki her şeyde metal adım çalar. Arazi ve ağaçlar toprak, geri kalan her şey taş.")]
    public List<Transform> metalGrounds = new List<Transform>();
    public LayerMask groundLayers = ~0;

    [Header("Steps")]
    [Tooltip("Yürürken iki adım arası (metre).")]
    public float walkStep = 1.5f;
    [Tooltip("Koşarken iki adım arası (metre).")]
    public float runStep = 1.9f;
    [Tooltip("Eğilirken iki adım arası (metre).")]
    public float crouchStep = 1f;
    [Range(0f, 1f)] public float walkLoudness = 0.5f;
    [Range(0f, 1f)] public float runLoudness = 1f;
    [Range(0f, 1f)] public float crouchLoudness = 0.2f;
    [Tooltip("Havada en az bu kadar kalınca yere inişte de adım sesi çıkar (saniye).")]
    public float landAirTime = 0.3f;

    private RaycastHit[] hits = new RaycastHit[16];
    private float distance;
    private float airTime;
    private bool wasClimbing;

    private void Start()
    {
        if (player != null && controller != null && interaction != null && sounds != null) return;

        Debug.LogWarning("FootstepSounds: Player, Controller, Interaction ve Sounds Inspector'dan atanmalı. Adım sesi çalmaz.", this);
        enabled = false;
    }

    private void Update()
    {
        bool climbing = interaction.state == InteractionState.Climbing;
        if (climbing && !wasClimbing) sounds.PlayClimb();
        wasClimbing = climbing;

        if (!player.canMove || !controller.enabled)
        {
            distance = 0f;
            airTime = 0f;
            return;
        }
        if (!controller.isGrounded)
        {
            airTime += Time.deltaTime;
            return;
        }
        if (airTime > landAirTime)
        {
            Step(runLoudness);
            distance = 0f;
        }
        airTime = 0f;

        Vector3 velocity = controller.velocity;
        velocity.y = 0f;
        if (velocity.magnitude < 0.3f)
        {
            distance = 0f;
            return;
        }

        float length = player.isCrouching ? crouchStep : player.isSprinting ? runStep : walkStep;
        distance += velocity.magnitude * Time.deltaTime;
        if (distance < length) return;

        distance = 0f;
        Step(player.isCrouching ? crouchLoudness : player.isSprinting ? runLoudness : walkLoudness);
    }

    private void Step(float loudness)
    {
        Collider ground = FindGround();
        if (ground == null) return;

        if (IsMetal(ground.transform)) sounds.PlayStep(sounds.metalSteps, loudness);
        else if (ground is TerrainCollider || (interaction.forest != null && ground.transform.IsChildOf(interaction.forest))) sounds.PlayStep(sounds.dirtSteps, loudness);
        else sounds.PlayStep(sounds.stoneSteps, loudness);
    }

    private Collider FindGround()
    {
        int count = Physics.RaycastNonAlloc(transform.position + Vector3.up * 0.4f, Vector3.down, hits, 1f, groundLayers, QueryTriggerInteraction.Ignore);
        Collider ground = null;
        float nearest = Mathf.Infinity;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].distance >= nearest || hits[i].transform.IsChildOf(transform)) continue;
            nearest = hits[i].distance;
            ground = hits[i].collider;
        }
        return ground;
    }

    private bool IsMetal(Transform ground)
    {
        foreach (Transform metal in metalGrounds)
        {
            if (metal != null && ground.IsChildOf(metal)) return true;
        }
        return false;
    }
}
