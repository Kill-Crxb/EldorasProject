using System;
using System.Collections.Generic;
using CrabSystem;
using CrabSystem.Progression;
using UnityEngine;

// Symbol × faction → rewards for trinkets such as holy symbols. Empty cells are allowed and mean no bonus; Crxb
// authors these over time. Not read in play yet.

[CreateAssetMenu(fileName = "TrinketBonusTable", menuName = "Crafting/Trinket Bonus Table")]
public class TrinketBonusTable : ScriptableObject
{
    public List<TrinketBonusRow> rows = new List<TrinketBonusRow>();

    public TrinketBonusRow Find(string symbolItemId, string factionId)
    {
        foreach (TrinketBonusRow row in rows)
            if (row.symbolItemId == symbolItemId && row.factionId == factionId) return row;
        return null;
    }
}

[Serializable]
public class TrinketBonusRow
{
    [IdRef(IdKind.Item)] public string symbolItemId = "";
    [IdRef(IdKind.Faction)] public string factionId = "";
    public List<Reward> rewards = new List<Reward>();
}
