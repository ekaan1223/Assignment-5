using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only helper (never runs in the game). Whenever the Hierarchy changes in the editor
/// (an object is added, copied, deleted or renamed), it refills the visible lists on PlayerInteraction:
/// Hiding Spots (name has "HidingSpot"), Holding Points (name has "HoldingPoint") and Hide Points (every HidePoint).
/// It also refills the Spy Vision groups on the Main Camera from each group's "Auto Fill Names".
/// So a new HidePoint works right away, and the game code still only reads what is shown in the Inspector.
/// Turn it off from the menu: POW > Auto Fill Spot Lists.
/// </summary>
[InitializeOnLoad]
public static class AutoSpotLists
{
    static string menuPath = "POW/Auto Fill Spot Lists";
    static string prefKey = "POW_AutoFillSpotLists";
    static bool refreshQueued;

    static AutoSpotLists()
    {
        EditorApplication.hierarchyChanged += QueueRefresh;
    }

    [MenuItem("POW/Auto Fill Spot Lists")]
    static void Toggle()
    {
        EditorPrefs.SetBool(prefKey, !EditorPrefs.GetBool(prefKey, true));
        QueueRefresh();
    }

    [MenuItem("POW/Auto Fill Spot Lists", true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked(menuPath, EditorPrefs.GetBool(prefKey, true));
        return true;
    }

    static void QueueRefresh()
    {
        // Wait until the editor is idle, so many changes in a row cause only one refresh.
        if (refreshQueued) return;
        refreshQueued = true;
        EditorApplication.delayCall += Refresh;
    }

    static void Refresh()
    {
        refreshQueued = false;
        if (!EditorPrefs.GetBool(prefKey, true)) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        foreach (PlayerInteraction interaction in Object.FindObjectsByType<PlayerInteraction>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            FillLists(interaction);
        }
        foreach (SpyVision spy in Object.FindObjectsByType<SpyVision>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            FillSpyGroups(spy);
        }
    }

    /// <summary>Refills the three lists. Returns true when something changed.</summary>
    public static bool FillLists(PlayerInteraction interaction)
    {
        List<Collider> hiding = new List<Collider>();
        List<Collider> holding = new List<Collider>();
        foreach (Collider col in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            if (col.gameObject.scene != interaction.gameObject.scene) continue;
            string name = col.name.Replace(" ", "").ToLowerInvariant();
            if (name.Contains("hidingspot")) hiding.Add(col);
            else if (name.Contains("holdingpoint")) holding.Add(col);
        }

        List<HidePoint> points = new List<HidePoint>();
        foreach (HidePoint point in Object.FindObjectsByType<HidePoint>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            if (point.gameObject.scene == interaction.gameObject.scene) points.Add(point);
        }

        // Stable order (by place in the Hierarchy), so the lists do not change every time Unity opens.
        hiding.Sort((x, y) => string.CompareOrdinal(HierarchyKey(x.transform), HierarchyKey(y.transform)));
        holding.Sort((x, y) => string.CompareOrdinal(HierarchyKey(x.transform), HierarchyKey(y.transform)));
        points.Sort((x, y) => string.CompareOrdinal(HierarchyKey(x.transform), HierarchyKey(y.transform)));

        if (SameList(hiding, interaction.hidingSpots) && SameList(holding, interaction.holdingPoints) && SameList(points, interaction.hidePoints))
        {
            return false;
        }

        Undo.RecordObject(interaction, "Fill spot lists");
        interaction.hidingSpots = hiding;
        interaction.holdingPoints = holding;
        interaction.hidePoints = points;
        EditorUtility.SetDirty(interaction);
        EditorSceneManager.MarkSceneDirty(interaction.gameObject.scene);
        Debug.Log("POW: spot lists updated (" + hiding.Count + " hiding spots, " + holding.Count + " holding points, " + points.Count + " hide points).", interaction);
        return true;
    }

    /// <summary>
    /// Refills every spy vision group that has "Auto Fill Names". An object matches when its own name, or the name of the
    /// prefab it belongs to, has one of the words. The first matching group wins. Groups without names are left alone.
    /// Everything under a Hostage counts as "Hostage" and everything under an IntelItem as "ValuableInfo", whatever model is there. A carried thing (typewriter) counts as intel.
    /// </summary>
    public static bool FillSpyGroups(SpyVision spy)
    {
        List<List<Renderer>> found = new List<List<Renderer>>();
        List<string[]> words = new List<string[]>();
        foreach (SpyGroup group in spy.groups)
        {
            found.Add(new List<Renderer>());
            words.Add(group.autoFillNames.Replace(" ", "").ToLowerInvariant().Split(new char[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
        }

        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            if (r.gameObject.scene != spy.gameObject.scene) continue;
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            if (spy.playerRenderers.Contains(r)) continue; // the character and the gun in his hand have their own color
            string name = r.name.Replace(" ", "").ToLowerInvariant();
            if (name.Contains("vision")) continue; // the enemies' view cones
            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(r);
            if (root != null) name += "|" + root.name.Replace(" ", "").ToLowerInvariant();
            Hostage hostage = r.GetComponentInParent<Hostage>(true);
            if (hostage != null) name += hostage.isThing ? "|valuableinfo" : "|hostage"; // the typewriter is intel
            if (r.GetComponentInParent<IntelItem>(true) != null) name += "|valuableinfo";

            for (int i = 0; i < words.Count; i++)
            {
                if (!System.Array.Exists(words[i], word => name.Contains(word))) continue;
                found[i].Add(r);
                break;
            }
        }

        bool changed = false;
        for (int i = 0; i < spy.groups.Count; i++)
        {
            if (words[i].Length == 0) continue;
            found[i].Sort((x, y) => string.CompareOrdinal(HierarchyKey(x.transform), HierarchyKey(y.transform)));
            if (SameList(found[i], spy.groups[i].renderers)) continue;
            if (!changed) Undo.RecordObject(spy, "Fill spy vision groups");
            spy.groups[i].renderers = found[i];
            changed = true;
        }
        if (!changed) return false;

        EditorUtility.SetDirty(spy);
        EditorSceneManager.MarkSceneDirty(spy.gameObject.scene);
        return true;
    }

    static string HierarchyKey(Transform t)
    {
        string key = "";
        while (t != null)
        {
            key = t.GetSiblingIndex().ToString("D5") + "/" + key;
            t = t.parent;
        }
        return key;
    }

    static bool SameList<T>(List<T> a, List<T> b) where T : Object
    {
        if (b == null || a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i] != b[i]) return false;
        }
        return true;
    }
}
