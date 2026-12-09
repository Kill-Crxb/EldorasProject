using System;
using System.Collections.Generic;
using CrabSystem;
using CrabSystem.Progression;
using UnityEngine;

// A crafting material: metal, gem, hide, horn, claw, herb, substance. Nothing is magical by kind; materials differ by
// property ranks, which spend a budget set by rarity (MaterialRules). Weight sits outside the budget, extra effects
// too. Loaded from Resources/MaterialDatabase. Metallurgy_Design.md.

public enum MaterialFamily
{
    Metal,
    Gem,
    Stone,
    Wood,
    Cloth,
    Leather,
    Hide,
    Horn,
    Claw,
    Herb,
    Substance,
    Spirit
}

[CreateAssetMenu(fileName = "Material_", menuName = "Crafting/Material")]
public class MaterialDefinition : ScriptableObject
{
    public string materialId;
    public string displayName;
    public MaterialFamily family;

    [Tooltip("1 Common … 6 Legendary. Budget = MaterialRules.budgetBase + rarity.")]
    [Range(1, 6)] public int rarity = 1;

    public MaterialProperties properties = new MaterialProperties();

    [Tooltip("Authored power the craft wakes. Empty powerId = no latent power.")]
    public LatentPower latentPower = new LatentPower();

    [Tooltip("Outside the budget.")]
    public List<Reward> extraEffects = new List<Reward>();

    [Tooltip("Alloys only: what the alloy process consumes. Empty = not an alloy.")]
    public List<AlloyInput> alloyOf = new List<AlloyInput>();

    [Tooltip("Flux, fuel: used up by a process, never the material of an item.")]
    public bool consumable;

    public bool IsAlloy => alloyOf != null && alloyOf.Count > 0;

    public int BudgetSpent => properties.durability + properties.beauty + properties.magicalPotential
                              + properties.edge + properties.impact;
}

// Every rank 1–6. Weight is outside the budget: being heavy is both a cost (load) and a benefit (blunt weapons).
[Serializable]
public class MaterialProperties
{
    [Range(1, 6)] public int durability = 1;
    [Tooltip("Sell value multiplier.")]
    [Range(1, 6)] public int beauty = 1;
    [Range(1, 6)] public int weight = 1;
    [Range(1, 6)] public int magicalPotential = 1;
    [Tooltip("Cutting. Qualifies edged weapons and sets how slowly they wear.")]
    [Range(1, 6)] public int edge = 1;
    [Tooltip("Mass behind a blow. Qualifies blunt weapons and sets how slowly they wear.")]
    [Range(1, 6)] public int impact = 1;

    public MaterialProperties Clone() => (MaterialProperties)MemberwiseClone();

    public int Get(MaterialPropertyKind property)
    {
        if (property == MaterialPropertyKind.Durability) return durability;
        if (property == MaterialPropertyKind.Beauty) return beauty;
        if (property == MaterialPropertyKind.Weight) return weight;
        if (property == MaterialPropertyKind.MagicalPotential) return magicalPotential;
        if (property == MaterialPropertyKind.Edge) return edge;
        return impact;
    }

    public void Set(MaterialPropertyKind property, int value)
    {
        value = Mathf.Clamp(value, 1, 6);
        if (property == MaterialPropertyKind.Durability) durability = value;
        else if (property == MaterialPropertyKind.Beauty) beauty = value;
        else if (property == MaterialPropertyKind.Weight) weight = value;
        else if (property == MaterialPropertyKind.MagicalPotential) magicalPotential = value;
        else if (property == MaterialPropertyKind.Edge) edge = value;
        else impact = value;
    }
}

public enum MaterialPropertyKind
{
    Durability,
    Beauty,
    Weight,
    MagicalPotential,
    Edge,
    Impact
}

[Serializable]
public class AlloyInput
{
    public MaterialDefinition material;
    [Min(1)] public int units = 1;
}
