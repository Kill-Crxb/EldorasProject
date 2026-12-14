using System.Collections.Generic;
using System.Linq;
using CrabSystem;
using CrabSystem.Progression;
using CrabSystem.Stats;
using UnityEditor;
using UnityEngine;

// Every talent node in the project and what their rewards use: feats, stats and cross stats (X per Y), for the node
// wizard's unused list (Talent_Node_Wizard.md §6). A node belongs to the tree file it lives in, so a generic placed in
// several trees counts once.
//   Feats: every FeatDefinition; used when a node holds a GrantFeatReward for it.
//   Stats: every stat id in every StatSchema; used when a node's Stat Bonus or Stat Rate reward targets it.
//   Cross: every core stat (a derivation table source) per every other core stat; used when a node's StatScalingReward
//          pays that target per that source.

public class TalentNodeEntry
{
    public TalentNode node;
    public TalentTree tree;
}

public class ContentUse
{
    public string key;
    public string label;
    public Object asset;
    public readonly List<string> usedBy = new List<string>();
}

public class TalentContentScan
{
    public readonly List<TalentTree> trees = new List<TalentTree>();
    public readonly List<TalentNodeEntry> nodes = new List<TalentNodeEntry>();
    public readonly List<ContentUse> feats = new List<ContentUse>();
    public readonly List<ContentUse> stats = new List<ContentUse>();
    public readonly List<ContentUse> cross = new List<ContentUse>();
    public readonly List<string> coreStats = new List<string>();
    readonly Dictionary<string, string> statNames = new Dictionary<string, string>();

    public static string CrossKey(string source, string target) => $"{source}>{target}";

    public static TalentContentScan Run()
    {
        var scan = new TalentContentScan();
        scan.ReadNodes();
        scan.ReadFeats();
        scan.ReadStats();
        scan.ReadCross();

        foreach (TalentNodeEntry entry in scan.nodes)
            scan.MarkUses(entry);
        return scan;
    }

    public TalentNodeEntry Find(TalentNode node) => nodes.FirstOrDefault(e => e.node == node);

    public int StatRewardCount(TalentTree tree)
    {
        int count = 0;
        foreach (TalentNodeEntry entry in nodes.Where(e => e.tree == tree))
            count += entry.node.rewards.Count(r => r is StatBonusReward || r is StatRateReward || r is StatScalingReward);
        return count;
    }

    public static string FeatOf(Reward reward)
    {
        if (!(reward is GrantFeatReward)) return null;
        var feat = new SerializedObject(reward).FindProperty("feat").objectReferenceValue as FeatDefinition;
        return feat != null ? feat.featId : null;
    }

    public static List<string> StatTargetsOf(Reward reward)
    {
        var targets = new List<string>();
        if (!(reward is StatBonusReward || reward is StatRateReward)) return targets;

        SerializedProperty ids = new SerializedObject(reward).FindProperty("targetStatIds");
        for (int i = 0; i < ids.arraySize; i++)
            targets.Add(ids.GetArrayElementAtIndex(i).stringValue);
        return targets;
    }

    void ReadNodes()
    {
        trees.AddRange(AssetFinder.LoadAll<TalentTree>());
        foreach (TalentTree tree in trees)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(tree)))
            {
                if (asset is TalentNode node) nodes.Add(new TalentNodeEntry { node = node, tree = tree });
            }
        }
    }

    void ReadFeats()
    {
        foreach (FeatDefinition feat in AssetFinder.LoadAll<FeatDefinition>())
            feats.Add(new ContentUse { key = feat.featId, label = feat.displayName, asset = feat });
    }

    void ReadStats()
    {
        foreach (StatSchema schema in AssetFinder.LoadAll<StatSchema>())
        {
            foreach (StatEntry entry in schema.Entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.id) || stats.Any(s => s.key == entry.id)) continue;
                stats.Add(new ContentUse { key = entry.id, label = $"{entry.displayName}  ({entry.id})" });
                statNames[entry.id] = entry.displayName;
            }
        }
    }

    void ReadCross()
    {
        foreach (StatDerivationTable table in AssetFinder.LoadAll<StatDerivationTable>())
        {
            foreach (StatDerivation derivation in table.Derivations)
            {
                if (derivation == null || coreStats.Contains(derivation.sourceStatId)) continue;
                coreStats.Add(derivation.sourceStatId);
            }
        }

        foreach (string source in coreStats)
        {
            foreach (string target in coreStats.Where(t => t != source))
                cross.Add(new ContentUse { key = CrossKey(source, target), label = $"{StatLabel(target)} per {StatLabel(source)}" });
        }
    }

    string StatLabel(string id) => statNames.TryGetValue(id, out string label) && !string.IsNullOrEmpty(label) ? label : id;

    void MarkUses(TalentNodeEntry entry)
    {
        string user = $"{entry.node.Label} ({entry.tree.Label})";
        foreach (Reward reward in entry.node.rewards.Where(r => r != null))
        {
            Mark(feats, FeatOf(reward), user);
            foreach (string target in StatTargetsOf(reward))
                Mark(stats, target, user);

            if (!(reward is StatScalingReward scaling) || scaling.TargetStatIds == null) continue;
            foreach (string target in scaling.TargetStatIds)
                Mark(cross, CrossKey(scaling.SourceStatId, target), user);
        }
    }

    static void Mark(List<ContentUse> uses, string key, string user)
    {
        if (string.IsNullOrEmpty(key)) return;
        ContentUse use = uses.FirstOrDefault(u => u.key == key);
        if (use != null && !use.usedBy.Contains(user)) use.usedBy.Add(user);
    }
}
