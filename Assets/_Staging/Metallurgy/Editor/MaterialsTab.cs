using System.Collections.Generic;
using CrabSystem;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

// Dashboard > Content > Materials. Every material with its rarity, budget, ranks and what it can make, and the checks
// that keep the system honest: ranks must spend exactly budgetBase + rarity, an alloy's rarity must be its rarest
// input + 1 (capped), and every material id must be unique. Staging: graduates with Metallurgy.

public class MaterialsTab : IDashboardTab
{
    public string Title => "Materials";
    public DashboardGroup Group => DashboardGroup.Content;
    public int Order => 20;

    private readonly List<MaterialDefinition> materials = new List<MaterialDefinition>();
    private MaterialRules rules;
    private DashboardIssueList issues;
    private Vector2 scroll;

    public VisualElement Build(DashboardContext context)
    {
        var list = new VisualElement();
        list.Add(DashboardLayout.Heading("Materials"));
        list.Add(new Button(Refresh) { text = "Refresh" });

        var table = new IMGUIContainer(DrawTable);
        table.AddToClassList("imgui-host");

        var checks = new VisualElement();
        checks.Add(DashboardLayout.Heading("Checks"));
        issues = new DashboardIssueList();
        checks.Add(issues);

        Refresh();
        return DashboardLayout.Columns(list, table, checks);
    }

    private void Refresh()
    {
        materials.Clear();
        rules = null;
        foreach (string guid in AssetDatabase.FindAssets("t:MaterialDefinition"))
            materials.Add(AssetDatabase.LoadAssetAtPath<MaterialDefinition>(AssetDatabase.GUIDToAssetPath(guid)));
        materials.Sort(CompareMaterials);

        string[] found = AssetDatabase.FindAssets("t:MaterialRules");
        if (found.Length > 0) rules = AssetDatabase.LoadAssetAtPath<MaterialRules>(AssetDatabase.GUIDToAssetPath(found[0]));

        issues?.Show(Check());
    }

    private static int CompareMaterials(MaterialDefinition a, MaterialDefinition b)
    {
        int byFamily = a.family.CompareTo(b.family);
        if (byFamily != 0) return byFamily;
        int byAlloy = a.IsAlloy.CompareTo(b.IsAlloy);
        if (byAlloy != 0) return byAlloy;
        int byRarity = a.rarity.CompareTo(b.rarity);
        return byRarity != 0 ? byRarity : string.CompareOrdinal(a.materialId, b.materialId);
    }

    private void DrawTable()
    {
        if (rules == null)
        {
            EditorGUILayout.HelpBox("No MaterialRules asset found.", MessageType.Error);
            return;
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        DrawRow("Material", "Rarity", "Bud", "Dur", "Bea", "Mag", "Edge", "Imp", "Wt", "Can make", true);
        foreach (MaterialDefinition material in materials)
        {
            if (material == null) continue;
            MaterialProperties p = material.properties;
            DrawRow(material.displayName, rules.RarityName(material.rarity), material.BudgetSpent + "/" + rules.Budget(material),
                    p.durability.ToString(), p.beauty.ToString(), p.magicalPotential.ToString(), p.edge.ToString(),
                    p.impact.ToString(), p.weight.ToString(), Uses(material), false);
        }
        EditorGUILayout.EndScrollView();
    }

    private static void DrawRow(string name, string rarity, string budget, string dur, string bea, string mag, string edge,
                                string imp, string wt, string uses, bool bold)
    {
        GUIStyle style = bold ? EditorStyles.boldLabel : EditorStyles.label;
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label(name, style, GUILayout.Width(120));
        GUILayout.Label(rarity, style, GUILayout.Width(80));
        GUILayout.Label(budget, style, GUILayout.Width(45));
        GUILayout.Label(dur, style, GUILayout.Width(32));
        GUILayout.Label(bea, style, GUILayout.Width(32));
        GUILayout.Label(mag, style, GUILayout.Width(32));
        GUILayout.Label(edge, style, GUILayout.Width(36));
        GUILayout.Label(imp, style, GUILayout.Width(32));
        GUILayout.Label(wt, style, GUILayout.Width(28));
        GUILayout.Label(uses, style);
        EditorGUILayout.EndHorizontal();
    }

    private string Uses(MaterialDefinition material)
    {
        if (material.consumable) return "consumed";
        var uses = new List<string>();
        if (rules.CanMake(material.properties, MaterialUse.Edged)) uses.Add("edged");
        if (rules.CanMake(material.properties, MaterialUse.Blunt)) uses.Add("blunt");
        if (rules.CanMake(material.properties, MaterialUse.Armour)) uses.Add("armour");
        uses.Add("jewellery");
        return string.Join(", ", uses);
    }

    private List<DashboardIssue> Check()
    {
        var found = new List<DashboardIssue>();
        if (rules == null)
        {
            found.Add(Issue(IssueSeverity.Error, "No MaterialRules asset", null));
            return found;
        }

        var ids = new HashSet<string>();
        foreach (MaterialDefinition material in materials)
        {
            if (material == null) continue;
            if (string.IsNullOrEmpty(material.materialId))
                found.Add(Issue(IssueSeverity.Error, "No materialId", material));
            else if (!ids.Add(material.materialId))
                found.Add(Issue(IssueSeverity.Error, $"Duplicate materialId '{material.materialId}'", material));

            if (material.consumable) continue;
            CheckBudget(material, found);
            CheckAlloyRarity(material, found);
        }
        return found;
    }

    private void CheckBudget(MaterialDefinition material, List<DashboardIssue> found)
    {
        int budget = rules.Budget(material);
        if (material.BudgetSpent == budget) return;
        found.Add(Issue(IssueSeverity.Error,
            $"{material.displayName} spends {material.BudgetSpent}, budget is {budget} (rarity {material.rarity})", material));
    }

    private void CheckAlloyRarity(MaterialDefinition material, List<DashboardIssue> found)
    {
        if (!material.IsAlloy) return;
        int rarest = 0;
        foreach (AlloyInput input in material.alloyOf)
        {
            if (input.material == null || input.material.consumable) continue;
            rarest = Mathf.Max(rarest, input.material.rarity);
        }
        int expected = Mathf.Min(rarest + 1, rules.alloyRarityCap);
        if (material.rarity == expected) return;
        found.Add(Issue(IssueSeverity.Warning,
            $"{material.displayName} is rarity {material.rarity}; its inputs make it {expected}", material));
    }

    private static DashboardIssue Issue(IssueSeverity severity, string message, Object asset)
    {
        return new DashboardIssue
        {
            Severity = severity,
            Category = "Materials",
            Message = message,
            Path = asset != null ? AssetDatabase.GetAssetPath(asset) : null
        };
    }
}
