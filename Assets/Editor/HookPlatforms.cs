using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only helper: POW > Fill Hook Platforms. Fills the visible list "Platforms" on PlayerInteraction with every collider
/// that has a high edge Bond can stand on: beams, the gallery, roofs, wall tops, rocks, the wreck.
/// Run it again after you add, move or delete something high. Purple spots and trees have their own lists.
/// It also redraws the thin lines on those edges in spy vision (POW > Fill Climb Edges).
/// POW > Setup Intel Hook puts IntelHook on the Player and fills its fields and the Body of every document.
/// </summary>
public static class HookPlatforms
{
    const float Drop = 1.5f;    // an edge counts when the floor next to it is this much lower
    const float Headroom = 1.6f;

    [MenuItem("POW/Fill Hook Platforms")]
    public static void Run()
    {
        PlayerInteraction interaction = Object.FindFirstObjectByType<PlayerInteraction>(FindObjectsInactive.Include);
        if (interaction == null) { Debug.LogWarning("POW: no PlayerInteraction in the scene."); return; }
        Physics.SyncTransforms();

        List<Collider> found = new List<Collider>();
        foreach (Collider shape in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
        {
            if (shape.enabled && !IsLeftOut(shape, interaction) && HasHighEdge(shape)) found.Add(shape);
        }
        found = found.OrderBy(c => c.name, System.StringComparer.Ordinal).ThenBy(c => c.transform.position.x).ToList();

        Undo.RecordObject(interaction, "Fill hook platforms");
        interaction.platforms = found;
        EditorUtility.SetDirty(interaction);
        EditorSceneManager.MarkSceneDirty(interaction.gameObject.scene);
        Debug.Log("POW: hook platforms filled (" + found.Count + "): " + string.Join(", ", found.Select(c => c.name)), interaction);
        SpyClimbEdges.Run(); // the thin lines in spy vision follow this list
    }

    [MenuItem("POW/Setup Intel Hook")]
    public static void SetupIntelHook()
    {
        PlayerInteraction interaction = Object.FindFirstObjectByType<PlayerInteraction>(FindObjectsInactive.Include);
        PlayerPickUp pickUp = Object.FindFirstObjectByType<PlayerPickUp>(FindObjectsInactive.Include);
        if (interaction == null || pickUp == null) { Debug.LogWarning("POW: no PlayerInteraction or PlayerPickUp in the scene. Run POW > Setup Enemies And Mission first."); return; }

        IntelHook hook = interaction.GetComponent<IntelHook>();
        if (hook == null) hook = Undo.AddComponent<IntelHook>(interaction.gameObject);
        Undo.RecordObject(hook, "Setup intel hook");
        hook.player = interaction.player;
        hook.interaction = interaction;
        hook.viewCamera = interaction.viewCamera;
        hook.alarm = pickUp.alarm;
        hook.pickUp = pickUp;
        hook.gasTank = interaction.gasTank;
        hook.sounds = interaction.sounds;
        hook.comicWords = interaction.comicWords;
        EditorUtility.SetDirty(hook);

        PauseMenu pause = Object.FindFirstObjectByType<PauseMenu>(FindObjectsInactive.Include);
        if (pause != null && !pause.turnOffWhilePaused.Contains(hook))
        {
            Undo.RecordObject(pause, "Setup intel hook");
            pause.turnOffWhilePaused.Add(hook);
            EditorUtility.SetDirty(pause);
        }

        int bodies = 0;
        foreach (IntelItem item in Object.FindObjectsByType<IntelItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (item.body == null)
            {
                Undo.RecordObject(item, "Setup intel hook");
                item.body = item.GetComponent<Collider>();
                EditorUtility.SetDirty(item);
            }
            if (item.body != null) bodies++;
        }
        EditorSceneManager.MarkSceneDirty(interaction.gameObject.scene);
        Debug.Log("POW: intel hook ready, documents with a body: " + bodies, hook);
    }

    static bool IsLeftOut(Collider shape, PlayerInteraction interaction)
    {
        if (shape.isTrigger || shape is TerrainCollider || shape is CharacterController) return true;
        if (shape.gameObject.scene != interaction.gameObject.scene) return true;
        if (interaction.hidingSpots.Contains(shape) || interaction.holdingPoints.Contains(shape)) return true;
        if (interaction.forest != null && shape.transform.IsChildOf(interaction.forest)) return true;
        if (shape.transform.IsChildOf(interaction.transform)) return true;
        if (shape.transform.root.name == "EscapeTunnel") return true; // he walks there, the hook has nothing to hold on to
        return shape.GetComponentInParent<EnemyGuard>(true) || shape.GetComponentInParent<Hostage>(true) || shape.GetComponentInParent<IntelItem>(true)
            || shape.GetComponentInParent<KeyPickup>(true) || shape.GetComponentInParent<LockedGate>(true) || shape.GetComponentInParent<SkydiveIntro>(true);
    }

    static bool HasHighEdge(Collider shape)
    {
        // A lamp or a flag on the wall is no place to stand on.
        Bounds box = shape.bounds;
        if (Mathf.Max(box.size.x, box.size.z) < 0.8f || Mathf.Min(box.size.x, box.size.z) < 0.18f) return false;
        int nx = Mathf.Clamp(Mathf.CeilToInt(box.size.x / 0.75f) + 2, 3, 80);
        int nz = Mathf.Clamp(Mathf.CeilToInt(box.size.z / 0.75f) + 2, 3, 80);
        for (int i = 0; i < nx; i++)
        {
            for (int k = 0; k < nz; k++)
            {
                // From above down through the whole shape, so a floor under a roof of the same mesh counts too.
                Vector3 from = new Vector3(Mathf.Lerp(box.min.x + 0.05f, box.max.x - 0.05f, i / (nx - 1f)), box.max.y + 0.1f, Mathf.Lerp(box.min.z + 0.05f, box.max.z - 0.05f, k / (nz - 1f)));
                for (int layer = 0; layer < 6; layer++)
                {
                    RaycastHit top;
                    if (!shape.Raycast(new Ray(from, Vector3.down), out top, from.y - box.min.y + 0.1f)) break;
                    from.y = top.point.y - 0.05f;
                    if (top.normal.y > 0.5f && IsHighEdge(top.point)) return true;
                }
            }
        }
        return false;
    }

    static bool IsHighEdge(Vector3 point)
    {
        if (Physics.CheckCapsule(point + Vector3.up * 0.35f, point + Vector3.up * (Headroom - 0.2f), 0.2f, ~0, QueryTriggerInteraction.Ignore)) return false;
        for (int a = 0; a < 360; a += 45)
        {
            Vector3 side = point + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 0.9f + Vector3.up * 0.3f;
            if (Physics.CheckSphere(side, 0.1f, ~0, QueryTriggerInteraction.Ignore)) continue; // inside a wall
            if (!Physics.Raycast(side, Vector3.down, Drop + 0.3f, ~0, QueryTriggerInteraction.Ignore)) return true;
        }
        return false;
    }
}
