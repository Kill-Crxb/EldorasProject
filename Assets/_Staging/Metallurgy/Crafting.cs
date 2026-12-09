using System.Collections.Generic;
using CrabSystem;
using UnityEngine;

// Making a copy and reading it back. A crafted item's stats are never authored: the item type sets the base (katana
// dice, heavy-chest AC and load), and the copy adds its material, the step variants used and the items set into it.
// Quality comes from the crafter's skill and sets the latent rank; the material grade caps it. Quality touches value
// and latent rank only. Metallurgy_Design.md.
//
// What a type can be made from is read from its tags: craft.edged, craft.blunt, craft.armour; no tag = jewellery,
// trinkets and anything else, which take every material.

public static class Crafting
{
    public const string TagEdged = "craft.edged";
    public const string TagBlunt = "craft.blunt";
    public const string TagArmour = "craft.armour";

    public static MaterialUse UseOf(ItemDefinition type)
    {
        if (type.HasTag(TagEdged)) return MaterialUse.Edged;
        if (type.HasTag(TagBlunt)) return MaterialUse.Blunt;
        if (type.HasTag(TagArmour)) return MaterialUse.Armour;
        return MaterialUse.Jewellery;
    }

    public static bool CanMake(ItemDefinition type, MaterialDefinition material)
    {
        MaterialRules rules = MaterialDatabase.Rules;
        if (rules == null || type == null || material == null || material.consumable) return false;
        return rules.CanMake(material.properties, UseOf(type));
    }

    // Quality is the crafter's level 1–6 for now; a profession skill sets it once professions exist.
    public static ItemInstance Make(ItemDefinition type, MaterialDefinition material, int grade, int quality,
                                    ImbueMode imbue, List<StepVariant> chosen, string crafterId)
    {
        MaterialRules rules = MaterialDatabase.Rules;
        if (rules == null) return null;
        if (!CanMake(type, material))
        {
            Debug.LogError($"[Crafting] {material?.materialId} can't make {type?.itemId}", type);
            return null;
        }

        ItemInstance item = ItemManager.CreateItem(type.itemId);
        if (item == null) return null;

        ItemCraftData craft = item.craft;
        craft.materialId = material.materialId;
        craft.materialGrade = Mathf.Clamp(grade, 1, Mathf.Max(1, rules.grades.Count));
        craft.quality = Mathf.Clamp(quality, 1, Mathf.Max(1, rules.quality.Count));
        craft.imbue = material.latentPower.HasPower ? imbue : ImbueMode.None;
        craft.crafterId = crafterId ?? "";

        int rankBonus = 0;
        foreach (StepVariant variant in chosen ?? new List<StepVariant>())
        {
            if (variant == null) continue;
            craft.steps.Add(variant.variantId);
            if (variant.target == StepTarget.Quality) craft.quality = ApplyEffect(variant, craft.quality);
            if (variant.target == StepTarget.LatentRank) rankBonus += variant.amount;
        }
        craft.quality = Mathf.Clamp(craft.quality, 1, Mathf.Max(1, rules.quality.Count));
        craft.latentRank = LatentRank(rules, craft, rankBonus);
        return item;
    }

    public static MaterialProperties Properties(ItemInstance item)
    {
        MaterialDefinition material = MaterialDatabase.Get(item?.craft?.materialId);
        if (material == null) return null;

        MaterialProperties properties = material.properties.Clone();
        foreach (string variantId in item.craft.steps)
        {
            StepVariant variant = MaterialDatabase.Variant(variantId);
            if (variant == null || variant.target != StepTarget.Property) continue;
            properties.Set(variant.property, ApplyEffect(variant, properties.Get(variant.property)));
            if (variant.effect == StepEffect.Trade)
                properties.Set(variant.tradeFrom, properties.Get(variant.tradeFrom) - variant.amount);
        }
        return properties;
    }

    // Base value × Beauty × quality multiplier, plus whatever is set into it.
    public static int Value(ItemInstance item)
    {
        if (item?.Definition == null) return 0;
        int value = item.Definition.baseValue;

        MaterialProperties properties = Properties(item);
        QualityLevel level = MaterialDatabase.Rules != null ? MaterialDatabase.Rules.Quality(item.craft.quality) : null;
        if (properties != null) value *= properties.beauty;
        if (level != null) value *= level.valueMultiplier;

        foreach (ItemAttachment attachment in item.craft.attachments)
        {
            ItemDefinition set = ItemManager.GetDefinition(attachment.definitionId);
            if (set != null) value += set.baseValue;
        }
        return value;
    }

    // Flat amount a passive imbue adds to enchantments carrying the tag. Read by enchanting once it exists.
    public static int PassiveBonus(ItemInstance item, string tag)
    {
        if (item?.craft == null || item.craft.imbue != ImbueMode.Passive) return 0;
        MaterialDefinition material = MaterialDatabase.Get(item.craft.materialId);
        PowerRank rank = material?.latentPower.AtRank(item.craft.latentRank);
        if (rank == null || rank.passiveTag != tag) return 0;
        return rank.passiveAmount;
    }

    public static bool Attach(ItemInstance host, string slotId, ItemInstance part)
    {
        if (host?.Definition == null || part == null) return false;
        if (!host.Definition.HasAttachmentSlot(slotId)) return false;

        host.craft.attachments.RemoveAll(a => a.slotId == slotId);
        host.craft.attachments.Add(new ItemAttachment
        {
            slotId = slotId,
            definitionId = part.definitionId,
            instanceId = part.instanceId
        });
        return true;
    }

    private static int LatentRank(MaterialRules rules, ItemCraftData craft, int rankBonus)
    {
        if (craft.imbue == ImbueMode.None) return 0;
        QualityLevel level = rules.Quality(craft.quality);
        GradeLevel grade = rules.Grade(craft.materialGrade);
        int rank = (level != null ? level.latentRank : 0) + rankBonus;
        int cap = grade != null ? grade.maxLatentRank : 0;
        return Mathf.Clamp(rank, 0, cap);
    }

    private static int ApplyEffect(StepVariant variant, int value)
    {
        if (variant.effect == StepEffect.Replace) return variant.amount;
        return value + variant.amount;
    }
}
