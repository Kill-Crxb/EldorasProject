using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using CrabSystem;

// Tools > Crab > Dev > Build Developer NPC
//
// The Developer: a character Crxb plays as by possession (GM10, Game_Master_Tools.md) and the holder of the dev
// items. Built as a Base_PC variant (same movement, moveset, hotbar and guard as the player) with an NPC brain and
// a PossessableBody instead of AI, so it stands idle until the player takes it over (Ctrl+F3 from anywhere, or F3 aiming at it; PossessionHotkey).
//
// Also puts a PossessionModule on Base_PC, the player's side of the swap; it is player-only, so NPC variants
// decline it. Re-running rebuilds the variant in place; scene instances keep their link.
public static class DeveloperNpcBuilder
{
    private const string BasePcPath = "Assets/Database/Characters/PlayerCharacter/Base_PC.prefab";
    private const string OutFolder = "Assets/Database/Characters/Developer";
    private const string OutPath = OutFolder + "/Developer_NPC.prefab";
    private const string ArchetypePath = OutFolder + "/Developer-Archetype.asset";
    private const string ArchetypeSourcePath = "Assets/Database/Characters/Mirror/Mirror-Archetype.asset";
    private const string FactionPath = "Assets/Database/Factions/Fac_Elves.asset";
    private const string EntityId = "developer";
    private const string WeaponId = "katana_girl_blade_a";
    private const string OffHandSlot = "offwep";
    private const string PrayerBeadsInstanceId = "developer-celestial-prayer-beads";

    [MenuItem("Tools/Crab/Dev/Build Developer NPC")]
    private static void Build()
    {
        if (!AddPossessionToBasePc()) return;

        NPCArchetype archetype = EnsureArchetype();
        if (archetype == null) return;

        var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePcPath);
        var root = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        root.name = "Developer_NPC";

        ControllerBrain brain = root.GetComponentInChildren<ControllerBrain>(true);
        Write(brain, "entityType", p => p.intValue = (int)EntityType.NPC);
        DisablePlayerView(root);
        EnsureChild<PossessableBody>(brain, "Possessable");
        ArmWeapon(root);
        HoldPrayerBeads(root);

        var config = root.GetComponent<PersistentNPCConfigurator>();
        if (config == null) config = root.AddComponent<PersistentNPCConfigurator>();
        Write(config, "entityId", p => p.stringValue = EntityId);
        Write(config, "archetype", p => p.objectReferenceValue = archetype);
        Write(config, "brain", p => p.objectReferenceValue = brain);

        PrefabUtility.SaveAsPrefabAsset(root, OutPath);
        Object.DestroyImmediate(root);

        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(OutPath);
        Debug.Log($"[DeveloperNpcBuilder] Built {OutPath}. Drag it into the Commons, and a PossessionHotkey into the scene (Ctrl+F3).");
    }

    private static bool AddPossessionToBasePc()
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(BasePcPath);
        ControllerBrain brain = contents.GetComponentInChildren<ControllerBrain>(true);
        if (brain == null)
        {
            Debug.LogError($"[DeveloperNpcBuilder] No ControllerBrain in {BasePcPath}.");
            PrefabUtility.UnloadPrefabContents(contents);
            return false;
        }

        bool added = brain.GetComponentInChildren<PossessionModule>(true) == null;
        if (added) EnsureChild<PossessionModule>(brain, "Possession");
        if (added) PrefabUtility.SaveAsPrefabAsset(contents, BasePcPath);
        PrefabUtility.UnloadPrefabContents(contents);
        return true;
    }

    private static NPCArchetype EnsureArchetype()
    {
        var existing = AssetDatabase.LoadAssetAtPath<NPCArchetype>(ArchetypePath);
        if (existing != null) return existing;

        if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/Database/Characters", "Developer");
        if (!AssetDatabase.CopyAsset(ArchetypeSourcePath, ArchetypePath))
        {
            Debug.LogError($"[DeveloperNpcBuilder] Couldn't copy {ArchetypeSourcePath}.");
            return null;
        }

        var archetype = AssetDatabase.LoadAssetAtPath<NPCArchetype>(ArchetypePath);
        var faction = AssetDatabase.LoadAssetAtPath<Object>(FactionPath);
        Write(archetype, "archetypeId", p => p.stringValue = EntityId);
        Write(archetype, "archetypeName", p => p.stringValue = "The Developer");
        Write(archetype, "faction", p => p.objectReferenceValue = faction);
        AssetDatabase.SaveAssets();
        return archetype;
    }

    // An NPC has no save to bring a weapon, so the first equipped slot carries one (as the Mirror NPC's does).
    private static void ArmWeapon(GameObject root)
    {
        var equipment = root.GetComponentInChildren<EquipmentSystem>(true);
        if (equipment == null) return;

        var so = new SerializedObject(equipment);
        SerializedProperty id = so.FindProperty("equippedItems.Array.data[0].item.definitionId");
        if (id == null) return;
        id.stringValue = WeaponId;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // The Celestial Prayer Beads float round the left hand (the offwep slot). Built by Tools > Crab > Dev > Build
    // Celestial Prayer Beads; skipped until then. A new slot entry copies the last one, then takes the beads' ids.
    private static void HoldPrayerBeads(GameObject root)
    {
        var equipment = root.GetComponentInChildren<EquipmentSystem>(true);
        if (equipment == null) return;
        if (AssetDatabase.LoadAssetAtPath<ItemDefinition>(PrayerBeadsBuilder.ItemPath) == null)
        {
            Debug.LogWarning("[DeveloperNpcBuilder] No prayer beads item yet; run Tools > Crab > Dev > Build Celestial Prayer Beads first.");
            return;
        }

        var so = new SerializedObject(equipment);
        SerializedProperty slots = so.FindProperty("equippedItems");
        if (slots == null || slots.arraySize == 0) return;

        int index = FindSlot(slots, OffHandSlot);
        if (index < 0) index = slots.arraySize++;

        SerializedProperty entry = slots.GetArrayElementAtIndex(index);
        entry.FindPropertyRelative("slotId").stringValue = OffHandSlot;
        entry.FindPropertyRelative("item.definitionId").stringValue = PrayerBeadsBuilder.ItemId;
        entry.FindPropertyRelative("item.instanceId").stringValue = PrayerBeadsInstanceId;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static int FindSlot(SerializedProperty slots, string slotId)
    {
        for (int i = 0; i < slots.arraySize; i++)
            if (slots.GetArrayElementAtIndex(i).FindPropertyRelative("slotId").stringValue == slotId) return i;
        return -1;
    }

    // Base_PC's camera rig, listener and post-process volumes stay on the variant switched off.
    private static void DisablePlayerView(GameObject root)
    {
        foreach (var cam in root.GetComponentsInChildren<Camera>(true)) cam.gameObject.SetActive(false);
        foreach (var listener in root.GetComponentsInChildren<AudioListener>(true)) listener.gameObject.SetActive(false);
        foreach (var volume in root.GetComponentsInChildren<Volume>(true)) volume.gameObject.SetActive(false);
    }

    private static T EnsureChild<T>(ControllerBrain brain, string name) where T : Component
    {
        var existing = brain.GetComponentInChildren<T>(true);
        if (existing != null) return existing;

        var child = new GameObject(name);
        child.transform.SetParent(brain.transform, false);
        return child.AddComponent<T>();
    }

    private static void Write(Object target, string field, System.Action<SerializedProperty> write)
    {
        var so = new SerializedObject(target);
        SerializedProperty prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogWarning($"[DeveloperNpcBuilder] {target.GetType().Name} has no field '{field}'.");
            return;
        }
        write(prop);
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
