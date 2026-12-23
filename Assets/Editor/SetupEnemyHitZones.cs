using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor-only: puts the hit zones on the bones of the soldier in the enemy prefab and fills the lists of his EnemyGuard.
/// Menu: POW > Setup Enemy Hit Zones. They are triggers: nobody walks into them and no other ray sees them.
/// A zone that is already there stays as it is, so sizes changed by hand are kept.
/// </summary>
public static class SetupEnemyHitZones
{
    static string prefabPath = "Assets/Prefabs/Characters/PF_Character_Enemy_01a.prefab";

    [MenuItem("POW/Setup Enemy Hit Zones")]
    public static void Run()
    {
        List<string> report = new List<string>();
        GameObject prefab = PrefabUtility.LoadPrefabContents(prefabPath);
        AddZones(prefab, report);
        PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
        PrefabUtility.UnloadPrefabContents(prefab);
        Debug.Log("POW enemy hit zones:\n" + string.Join("\n", report));
    }

    public static void AddZones(GameObject prefab, List<string> report)
    {
        EnemyGuard guard = prefab.GetComponent<EnemyGuard>();
        GuardAnimation animation = prefab.GetComponent<GuardAnimation>();
        if (guard == null || animation == null || animation.animator == null || !animation.animator.isHuman)
        {
            report.Add("BAD the soldier has no bones: run POW > Setup Enemy Model first");
            return;
        }
        Animator body = animation.animator;
        guard.headZones.Clear();
        guard.bodyZones.Clear();
        guard.limbZones.Clear();

        // The head with the helmet: a ball a little above the head bone.
        Transform head = body.GetBoneTransform(HumanBodyBones.Head);
        Vector3 up = Vector3.up * 0.1f;
        guard.headZones.Add(Zone("HitZone_Head", head, head.position + up, head.position + up, 0.15f));

        Transform hips = body.GetBoneTransform(HumanBodyBones.Hips);
        Transform neck = body.GetBoneTransform(HumanBodyBones.Neck);
        Transform chest = body.GetBoneTransform(HumanBodyBones.Chest);
        if (chest == null) chest = body.GetBoneTransform(HumanBodyBones.Spine);
        guard.bodyZones.Add(Zone("HitZone_Hips", hips, hips.position, chest.position, 0.17f));
        guard.bodyZones.Add(Zone("HitZone_Chest", chest, chest.position, neck.position - Vector3.up * 0.1f, 0.18f));

        Limb(guard, body, "ArmUpper_L", HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.07f);
        Limb(guard, body, "ArmUpper_R", HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.07f);
        Limb(guard, body, "ArmLower_L", HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.06f);
        Limb(guard, body, "ArmLower_R", HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.06f);
        Limb(guard, body, "LegUpper_L", HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.1f);
        Limb(guard, body, "LegUpper_R", HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.1f);
        Limb(guard, body, "LegLower_L", HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.08f);
        Limb(guard, body, "LegLower_R", HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.08f);
        EditorUtility.SetDirty(guard);
        report.Add("Zones: " + guard.headZones.Count + " head, " + guard.bodyZones.Count + " body, " + guard.limbZones.Count + " limbs");
    }

    static void Limb(EnemyGuard guard, Animator body, string name, HumanBodyBones from, HumanBodyBones to, float radius)
    {
        Transform bone = body.GetBoneTransform(from);
        guard.limbZones.Add(Zone("HitZone_" + name, bone, bone.position, body.GetBoneTransform(to).position, radius));
    }

    // A capsule from one place to the other. It hangs on the bone, so it moves with every clip.
    static Collider Zone(string name, Transform bone, Vector3 from, Vector3 to, float radius)
    {
        Transform old = bone.Find(name);
        if (old != null && old.TryGetComponent(out CapsuleCollider there)) return there;

        GameObject made = new GameObject(name);
        made.layer = bone.gameObject.layer;
        made.transform.SetParent(bone, false);
        Vector3 way = to - from;
        made.transform.position = (from + to) * 0.5f;
        made.transform.rotation = way.sqrMagnitude > 0.0001f ? Quaternion.FromToRotation(Vector3.up, way) : Quaternion.identity;
        CapsuleCollider capsule = made.AddComponent<CapsuleCollider>();
        capsule.isTrigger = true;
        capsule.direction = 1;
        capsule.radius = radius;
        capsule.height = way.magnitude + radius * 2f;
        return capsule;
    }
}
