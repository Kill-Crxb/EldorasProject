using System.Collections.Generic;
using CrabSystem;

// What the item ledger knows about one item copy. Every live copy has an entry while it's in the world; only
// provenance copies (ItemDefinition.provenance) keep history, outlive their holder and are saved.

public enum ItemPlace
{
    Inventory,
    Equipped,
    Offline,
    Limbo,
    Pending
}

public enum ItemEventKind
{
    Created,
    Moved,
    Looted,
    Lost,
    Placed,
    Recovered
}

[System.Serializable]
public class ItemEvent
{
    public ItemEventKind kind;
    public string detail;
    public long time;
}

[System.Serializable]
public class ItemLedgerEntry
{
    public ItemRecord record;
    public bool tracked;
    public ItemPlace place;
    public string holderId = "";
    public string holderName = "";
    public bool holderIsPlayer;
    public string slotId = "";
    public List<ItemEvent> history = new List<ItemEvent>();

    [System.NonSerialized] public ControllerBrain holder;
    [System.NonSerialized] public float missingSince = -1f;

    public string InstanceId => record.instanceId;
    public string DefinitionId => record.definitionId;

    // Limbo and Pending copies are out of the world: they don't count against maxInWorld.
    public bool InWorld => place != ItemPlace.Limbo && place != ItemPlace.Pending;
}

[System.Serializable]
public class ItemLedgerSave
{
    public int version = 1;
    public List<ItemLedgerEntry> entries = new List<ItemLedgerEntry>();
}
