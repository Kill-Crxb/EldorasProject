using System.Collections.Generic;
using UnityEngine;

// Read-only lookup over Resources/MaterialDatabase: materials by id, craft processes, step variants by id, and the
// one MaterialRules asset. Loaded on first use, cleared on play start.

public static class MaterialDatabase
{
    private const string Folder = "MaterialDatabase";

    private static readonly Dictionary<string, MaterialDefinition> materials = new Dictionary<string, MaterialDefinition>();
    private static readonly Dictionary<string, StepVariant> variants = new Dictionary<string, StepVariant>();
    private static readonly List<CraftProcess> processes = new List<CraftProcess>();
    private static MaterialRules rules;
    private static bool loaded;

    public static MaterialRules Rules
    {
        get
        {
            Load();
            return rules;
        }
    }

    public static IReadOnlyList<CraftProcess> Processes
    {
        get
        {
            Load();
            return processes;
        }
    }

    public static MaterialDefinition Get(string materialId)
    {
        Load();
        if (string.IsNullOrEmpty(materialId)) return null;
        materials.TryGetValue(materialId, out MaterialDefinition material);
        return material;
    }

    public static StepVariant Variant(string variantId)
    {
        Load();
        if (string.IsNullOrEmpty(variantId)) return null;
        variants.TryGetValue(variantId, out StepVariant variant);
        return variant;
    }

    public static CraftProcess Process(string processId)
    {
        Load();
        foreach (CraftProcess process in processes)
            if (process.processId == processId) return process;
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Clear()
    {
        materials.Clear();
        variants.Clear();
        processes.Clear();
        rules = null;
        loaded = false;
    }

    private static void Load()
    {
        if (loaded) return;
        loaded = true;

        foreach (MaterialDefinition material in Resources.LoadAll<MaterialDefinition>(Folder))
        {
            if (string.IsNullOrEmpty(material.materialId)) continue;
            if (materials.ContainsKey(material.materialId))
            {
                Debug.LogError($"[MaterialDatabase] Duplicate materialId '{material.materialId}'", material);
                continue;
            }
            materials[material.materialId] = material;
        }

        processes.AddRange(Resources.LoadAll<CraftProcess>(Folder));
        foreach (CraftProcess process in processes)
        {
            foreach (CraftStep step in process.steps)
            {
                foreach (StepVariant variant in step.variants)
                    if (!string.IsNullOrEmpty(variant.variantId)) variants[variant.variantId] = variant;
            }
        }

        MaterialRules[] found = Resources.LoadAll<MaterialRules>(Folder);
        if (found.Length > 0) rules = found[0];
        else Debug.LogError("[MaterialDatabase] No MaterialRules asset under Resources/" + Folder);
    }
}
