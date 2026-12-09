using System;
using System.Collections.Generic;
using UnityEngine;

// The shared numbers of the material system: the rarity budget, what each use needs, the six craft quality levels and
// the material grades. One asset, Resources/MaterialDatabase/MaterialRules. Metallurgy_Design.md.

public enum MaterialUse
{
    Edged,
    Blunt,
    Armour,
    Jewellery
}

[CreateAssetMenu(fileName = "MaterialRules", menuName = "Crafting/Material Rules")]
public class MaterialRules : ScriptableObject
{
    [Header("Rarity")]
    [Tooltip("Budget = this + rarity, so Common (1) spends 15 and Legendary (6) spends 20.")]
    public int budgetBase = 14;
    public string[] rarityNames = { "Common", "Uncommon", "Scarce", "Rare", "Precious", "Legendary" };

    [Tooltip("An alloy's rarity is its rarest input + 1, capped here so rarity 6 stays for natural metals.")]
    public int alloyRarityCap = 5;

    [Header("Uses")]
    public int edgedMinEdge = 4;
    public int bluntMinImpact = 4;
    public int armourMinDurability = 4;

    [Header("Craft quality (crafter skill sets the level)")]
    public List<QualityLevel> quality = new List<QualityLevel>();

    [Header("Material grade (per copy; caps the latent rank)")]
    public List<GradeLevel> grades = new List<GradeLevel>();

    public int Budget(MaterialDefinition material) => budgetBase + material.rarity;

    public string RarityName(int rarity)
    {
        if (rarity < 1 || rarity > rarityNames.Length) return rarity.ToString();
        return rarityNames[rarity - 1];
    }

    public bool CanMake(MaterialProperties properties, MaterialUse use)
    {
        if (use == MaterialUse.Edged) return properties.edge >= edgedMinEdge;
        if (use == MaterialUse.Blunt) return properties.impact >= bluntMinImpact;
        if (use == MaterialUse.Armour) return properties.durability >= armourMinDurability;
        return true;
    }

    public QualityLevel Quality(int level)
    {
        if (quality.Count == 0) return null;
        return quality[Mathf.Clamp(level, 1, quality.Count) - 1];
    }

    public GradeLevel Grade(int grade)
    {
        if (grades.Count == 0) return null;
        return grades[Mathf.Clamp(grade, 1, grades.Count) - 1];
    }
}

[Serializable]
public class QualityLevel
{
    public string name;
    [Tooltip("Sell value only. Never touches combat stats.")]
    public int valueMultiplier = 1;
    [Range(0, 3)] public int latentRank;
}

[Serializable]
public class GradeLevel
{
    public string name;
    [Range(0, 3)] public int maxLatentRank;
}
