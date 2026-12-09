using System;
using System.Collections.Generic;
using UnityEngine;

// An ordered list of steps: "metal_piece" (Smelt → Forge bar → Forge item → Quench → Temper → Extra → Finish),
// "alloy", one per jewellery type. A default step only advances the item; unlocked variants modify, trade or replace a
// value. Where variants come from is left blank: unlockFact empty means no gate yet.

public enum StepEffect
{
    Modify,
    Trade,
    Replace,
    RaiseRank
}

public enum StepTarget
{
    Property,
    Quality,
    LatentRank
}

[CreateAssetMenu(fileName = "CraftProcess_", menuName = "Crafting/Craft Process")]
public class CraftProcess : ScriptableObject
{
    public string processId;
    public string displayName;
    public List<CraftStep> steps = new List<CraftStep>();
}

[Serializable]
public class CraftStep
{
    public string stepId;
    public string displayName;
    public bool optional;
    public List<StepVariant> variants = new List<StepVariant>();
}

[Serializable]
public class StepVariant
{
    public string variantId;
    public string displayName;
    public StepEffect effect;
    public StepTarget target;
    [Tooltip("Property targets only.")]
    public MaterialPropertyKind property;
    [Tooltip("Trade only: the property that pays.")]
    public MaterialPropertyKind tradeFrom;
    public int amount;
    [CrabSystem.IdRef(CrabSystem.IdKind.Fact)] public string unlockFact = "";
}
