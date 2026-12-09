using System;
using System.Collections.Generic;
using CrabSystem.Progression;

// A material's latent power. The material sets which power, the copy's rank (0–3) sets how strong; rank 0 is dormant
// and has no entry. Each rank is authored on its own, so a power can change as it climbs (iron: Force low, Body high).
// Active rewards go straight to the wearer; passive adds a flat amount to enchantments with the tag, never a multiplier.
// Ranks step flat numbers or die sizes; rank n is priced at about n MP.

[Serializable]
public class LatentPower
{
    public string powerId = "";
    public PowerRank[] ranks = new PowerRank[3];

    public bool HasPower => !string.IsNullOrEmpty(powerId);

    public PowerRank AtRank(int rank)
    {
        if (!HasPower || ranks == null || rank < 1 || rank > ranks.Length) return null;
        return ranks[rank - 1];
    }
}

[Serializable]
public class PowerRank
{
    public List<Reward> active = new List<Reward>();
    public string passiveTag = "";
    public int passiveAmount;
}
