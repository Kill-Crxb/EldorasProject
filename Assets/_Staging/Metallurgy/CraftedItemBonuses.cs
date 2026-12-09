using System.Collections.Generic;
using CrabSystem;
using CrabSystem.Progression;
using UnityEngine;

// What a crafted copy adds while equipped: its material's latent power at the copy's rank when imbued Active, and the
// stats and rewards of every item set into it (reinforcement, underlay, trinket). Registered with ItemBonusSources so
// EquipmentSystem applies and removes it with the item.

public class CraftedItemBonuses : IItemBonusSource
{
    private static readonly CraftedItemBonuses source = new CraftedItemBonuses();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Register() => ItemBonusSources.Register(source);

    public void Collect(ItemInstance item, List<ItemStatBonus> stats, List<Reward> rewards)
    {
        if (item?.craft == null || !item.craft.IsCrafted) return;

        CollectLatentPower(item.craft, rewards);
        foreach (ItemAttachment attachment in item.craft.attachments)
            CollectAttachment(attachment, stats, rewards);
    }

    private static void CollectLatentPower(ItemCraftData craft, List<Reward> rewards)
    {
        if (craft.imbue != ImbueMode.Active) return;
        MaterialDefinition material = MaterialDatabase.Get(craft.materialId);
        PowerRank rank = material?.latentPower.AtRank(craft.latentRank);
        if (rank != null) rewards.AddRange(rank.active);
    }

    private static void CollectAttachment(ItemAttachment attachment, List<ItemStatBonus> stats, List<Reward> rewards)
    {
        ItemDefinition part = ItemManager.GetDefinition(attachment.definitionId);
        if (part == null) return;
        stats.AddRange(part.stats);
        rewards.AddRange(part.rewards);
    }
}
