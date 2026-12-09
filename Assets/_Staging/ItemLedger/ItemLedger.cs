using System.Collections.Generic;
using System.IO;
using CrabSystem;
using UnityEngine;

// The world's record of every item copy, with provenance on top for items that opt in (ItemDefinition.provenance).
// One manager for all items: a commodity is just an entry with no history that's dropped when it's gone.
// Provenance_Design.md.
//
// It hooks nothing. Every censusSeconds it reads every live InventorySystem and EquipmentSystem and diffs against
// the last read, so a new copy, a copy that changed hands and a copy that went missing all come out of one compare.
// A copy missing for lostAfterSeconds is gone (the grace covers drags between grids): a commodity's entry is dropped,
// a tracked copy goes to Limbo with its record and history. A tracked copy whose holder was a player who has left is
// Offline, not lost.
//
// maxInWorld: a tracked copy first seen while its definition is at the cap is taken straight back out of the world,
// so nothing makes a new copy while the count is full. Limbo copies come back only through Give, which reuses them.
//
// Server side: a manager under Manager_Brain, saved to its own world file because world state has no home yet
// (AR17). Only tracked entries are saved; the rest is rebuilt by the next census. Timers run on unscaled time:
// there's no brain clock on a manager, and the census shouldn't stop when the game pauses.

public class ItemLedger : MonoBehaviour, IUpdatableManager
{
    public const string FileName = "item_ledger.json";

    [SerializeField] private float censusSeconds = 1f;
    [SerializeField] private float lostAfterSeconds = 3f;
    [SerializeField] private float saveSeconds = 10f;
    [Tooltip("History kept per tracked copy. The origin (first event) is always kept.")]
    [SerializeField] private int historyCap = 32;

    public string ManagerName => "Item Ledger";
    public int InitializationPriority => 30;
    public bool IsEnabled => enabled;
    public bool IsInitialized { get; private set; }

    private readonly Dictionary<string, ItemLedgerEntry> entries = new Dictionary<string, ItemLedgerEntry>();
    private readonly HashSet<string> seen = new HashSet<string>();
    private readonly List<string> gone = new List<string>();
    private readonly List<string> duplicates = new List<string>();

    private SaveManager saves;
    private float nextCensus;
    private float nextSave;
    private bool dirty;

    public IReadOnlyCollection<ItemLedgerEntry> Entries => entries.Values;

    // Instance ids seen in two places in the last census: a dupe.
    public IReadOnlyList<string> Duplicates => duplicates;

    public static string FilePath => Path.Combine(Application.persistentDataPath, "World", FileName);

    public void Initialize()
    {
        if (IsInitialized) return;
        Load();
        IsInitialized = true;
    }

    public void LateInitialize()
    {
        saves = ManagerBrain.Instance.GetManager<SaveManager>();
    }

    public void Shutdown()
    {
        if (dirty) Save();
    }

    public ValidationResult Validate()
    {
        var result = ValidationResult.Success();
        result.Info.Add($"{entries.Count} item copies on the ledger");
        return result;
    }

    public void UpdateManager()
    {
        float now = Time.unscaledTime;
        if (now >= nextCensus)
        {
            nextCensus = now + censusSeconds;
            Census(now);
        }

        if (!dirty || now < nextSave) return;
        nextSave = now + saveSeconds;
        Save();
    }

    public ItemLedgerEntry Get(string instanceId)
    {
        if (string.IsNullOrEmpty(instanceId)) return null;
        return entries.GetValueOrDefault(instanceId);
    }

    public int LiveCount(string definitionId)
    {
        int count = 0;
        foreach (var entry in entries.Values)
            if (entry.tracked && entry.InWorld && entry.DefinitionId == definitionId) count++;
        return count;
    }

    // ── Census ────────────────────────────────────────────────────────────

    public void Census() => Census(Time.unscaledTime);

    private void Census(float now)
    {
        seen.Clear();
        duplicates.Clear();

        foreach (var inventory in FindObjectsByType<InventorySystem>(FindObjectsSortMode.None))
            foreach (var item in inventory.GetAllItems())
                See(item, inventory.Brain, ItemPlace.Inventory, "", now);

        foreach (var equipment in FindObjectsByType<EquipmentSystem>(FindObjectsSortMode.None))
            foreach (var pair in equipment.GetAllEquippedItems())
                See(pair.Value, equipment.Brain, ItemPlace.Equipped, pair.Key, now);

        Sweep(now);
    }

    private void See(ItemInstance item, ControllerBrain brain, ItemPlace place, string slotId, float now)
    {
        if (item == null || brain == null || item.Definition == null) return;

        if (!seen.Add(item.instanceId))
        {
            duplicates.Add(item.instanceId);
            return;
        }

        if (!entries.TryGetValue(item.instanceId, out var entry))
        {
            Arrive(item, brain, place, slotId);
            return;
        }

        entry.missingSince = -1f;
        entry.record.CopyFrom(item);
        if (entry.holder == brain && entry.place == place && entry.slotId == slotId) return;

        Move(entry, brain, place, slotId);
    }

    private void Arrive(ItemInstance item, ControllerBrain brain, ItemPlace place, string slotId)
    {
        ItemDefinition definition = item.Definition;
        bool tracked = definition.provenance;

        if (tracked && AtCap(definition))
        {
            RemoveFromHolder(brain, item.instanceId, place, slotId);
            Debug.LogError($"[ItemLedger] {definition.displayName} is at its cap ({definition.maxInWorld}); took a new copy back from {brain.name}.", brain);
            return;
        }

        var entry = new ItemLedgerEntry { record = ItemRecord.From(item), tracked = tracked };
        SetHolder(entry, brain, place, slotId);
        entries[item.instanceId] = entry;
        if (!tracked) return;

        Log(entry, ItemEventKind.Created, $"with {entry.holderName}");
    }

    private void Move(ItemLedgerEntry entry, ControllerBrain brain, ItemPlace place, string slotId)
    {
        string from = entry.holderName;
        bool fromLimbo = !entry.InWorld;
        bool looted = entry.holder != null && entry.holder.Health != null && !entry.holder.Health.IsAlive();
        bool newHolder = entry.holderId != HolderId(brain);

        SetHolder(entry, brain, place, slotId);
        if (!entry.tracked) return;

        dirty = true;
        if (fromLimbo) Log(entry, ItemEventKind.Recovered, $"by {entry.holderName}");
        else if (newHolder) Log(entry, looted ? ItemEventKind.Looted : ItemEventKind.Moved, $"{from} → {entry.holderName}");
    }

    private void Sweep(float now)
    {
        gone.Clear();

        foreach (var entry in entries.Values)
        {
            if (seen.Contains(entry.InstanceId)) continue;
            if (entry.place == ItemPlace.Offline || !entry.InWorld) continue;

            if (entry.holderIsPlayer && entry.holder == null)
            {
                entry.place = ItemPlace.Offline;
                dirty |= entry.tracked;
                continue;
            }

            if (entry.missingSince < 0f) entry.missingSince = now;
            if (now - entry.missingSince < lostAfterSeconds) continue;

            if (entry.tracked) Lose(entry, $"gone from {entry.holderName}");
            else gone.Add(entry.InstanceId);
        }

        foreach (string id in gone) entries.Remove(id);
    }

    private bool AtCap(ItemDefinition definition)
    {
        if (definition.maxInWorld <= 0) return false;
        return LiveCount(definition.itemId) >= definition.maxInWorld;
    }

    // ── GM actions ────────────────────────────────────────────────────────

    // Puts a Limbo or Pending copy into a live character's inventory: the same copy, with its id and history.
    public bool Give(string instanceId, ControllerBrain target)
    {
        ItemLedgerEntry entry = Get(instanceId);
        if (entry == null || entry.InWorld || target == null || target.Inventory == null) return false;

        entry.record.gridX = -1;
        entry.record.gridY = -1;
        ItemInstance item = entry.record.ToInstance();
        if (item == null || !target.Inventory.AddItem(item)) return false;

        SetHolder(entry, target, ItemPlace.Inventory, "");
        Log(entry, ItemEventKind.Placed, $"given to {entry.holderName}");
        return true;
    }

    // Marks a Limbo copy as placed somewhere that can't take a specific copy yet (a loot table, a zone node's named
    // spawn, a quest reward, vendor stock). It stays out of the world until something gives it out.
    public bool MarkPending(string instanceId, string where)
    {
        ItemLedgerEntry entry = Get(instanceId);
        if (entry == null || !entry.tracked || entry.place != ItemPlace.Limbo) return false;

        entry.place = ItemPlace.Pending;
        Log(entry, ItemEventKind.Placed, where);
        return true;
    }

    // Takes a tracked copy out of the world, from whoever holds it, into Limbo.
    public bool SendToLimbo(string instanceId)
    {
        ItemLedgerEntry entry = Get(instanceId);
        if (entry == null || !entry.tracked || entry.place == ItemPlace.Limbo) return false;

        if (entry.holder != null) RemoveFromHolder(entry.holder, instanceId, entry.place, entry.slotId);
        Lose(entry, entry.place == ItemPlace.Pending ? "placement withdrawn" : $"taken from {entry.holderName} by GM");
        return true;
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    private static void RemoveFromHolder(ControllerBrain brain, string instanceId, ItemPlace place, string slotId)
    {
        if (place == ItemPlace.Inventory)
        {
            brain.Inventory?.RemoveItem(instanceId);
            return;
        }

        var equipment = brain.GetModule<EquipmentSystem>();
        if (equipment == null) return;
        equipment.UnequipItem(equipment.GetSlotDefinition(slotId));
    }

    private void Lose(ItemLedgerEntry entry, string why)
    {
        entry.place = ItemPlace.Limbo;
        entry.holder = null;
        entry.holderId = "";
        entry.holderName = "";
        entry.holderIsPlayer = false;
        entry.slotId = "";
        Log(entry, ItemEventKind.Lost, why);
    }

    private void SetHolder(ItemLedgerEntry entry, ControllerBrain brain, ItemPlace place, string slotId)
    {
        entry.holder = brain;
        entry.holderId = HolderId(brain);
        entry.holderName = HolderName(brain);
        entry.holderIsPlayer = brain.IsPlayer;
        entry.place = place;
        entry.slotId = slotId;
        entry.missingSince = -1f;
    }

    // Players by character id, so a copy finds its holder again after a reload. NPCs by entity id plus the object,
    // since scene NPCs can share an entity id (B19) and NPC state isn't saved yet.
    private string HolderId(ControllerBrain brain)
    {
        if (brain.IsPlayer && saves != null && saves.HasActiveCharacter) return "player:" + saves.ActiveCharacterId;

        string entityId = brain.Identity != null ? brain.Identity.EntityId : "";
        return $"npc:{entityId}:{brain.GetEntityId()}";
    }

    private static string HolderName(ControllerBrain brain)
    {
        string name = brain.Identity != null ? brain.Identity.DisplayName : "";
        return string.IsNullOrEmpty(name) ? brain.EntityName : name;
    }

    private void Log(ItemLedgerEntry entry, ItemEventKind kind, string detail)
    {
        entry.history.Add(new ItemEvent
        {
            kind = kind,
            detail = detail,
            time = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        });

        if (entry.history.Count > historyCap) entry.history.RemoveAt(1);
        dirty = true;
    }

    // ── Save ──────────────────────────────────────────────────────────────

    private void Save()
    {
        var save = new ItemLedgerSave();
        foreach (var entry in entries.Values)
            if (entry.tracked) save.entries.Add(entry);

        Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
        File.WriteAllText(FilePath, JsonUtility.ToJson(save, true));
        dirty = false;
    }

    private void Load()
    {
        entries.Clear();
        ItemLedgerSave save = ReadFile();
        if (save == null) return;

        foreach (var entry in save.entries)
        {
            if (entry?.record == null || string.IsNullOrEmpty(entry.InstanceId)) continue;
            if (entry.InWorld && entry.holderIsPlayer) entry.place = ItemPlace.Offline;
            entries[entry.InstanceId] = entry;
        }
    }

    // Also read by the dashboard tab outside play.
    public static ItemLedgerSave ReadFile()
    {
        if (!File.Exists(FilePath)) return null;
        return JsonUtility.FromJson<ItemLedgerSave>(File.ReadAllText(FilePath));
    }
}
