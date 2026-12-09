using System.Collections.Generic;
using System.Linq;
using CrabSystem;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

// Dashboard > Play > Item Ledger. Staging: graduates with ItemLedger. Provenance_Design.md §6.
//
// Every copy the ledger knows, filtered All / Tracked / In world / Limbo, tracked first. Pick one for its holder,
// place and history. In play it reads the live ledger every second and offers the GM actions (Send to Limbo, Give to
// the picked character or the player, Mark placed); outside play it reads the saved world file, read-only, so Limbo
// can be reviewed without running the game.
//
// Checks: a definition with more live copies than maxInWorld or an id seen twice is an error; a copy in Limbo, or a
// cap on an item that isn't tracked, is a warning. Setup adds the ledger to Manager_Brain, the panel to Debugtools
// and makes the dev item, whichever is missing.

public class ItemLedgerTab : IDashboardTab
{
    private enum Filter { All, Tracked, InWorld, Limbo }

    private const string DevItemId = "keepers_ledger";
    private const string DevItemFolder = "Assets/Database/Resources/ItemDatabase/Dev";

    public string Title => "Item Ledger";
    public DashboardGroup Group => DashboardGroup.Play;
    public int Order => 2;

    private DashboardContext context;
    private readonly List<ItemLedgerEntry> rows = new List<ItemLedgerEntry>();
    private readonly List<ItemLedgerEntry> all = new List<ItemLedgerEntry>();
    private readonly Dictionary<string, ItemDefinition> definitions = new Dictionary<string, ItemDefinition>();
    private Filter filter = Filter.Tracked;
    private string picked = "";
    private ListView list;
    private Label source;
    private VisualElement detail;
    private VisualElement setup;
    private DashboardIssueList issues;
    private ObjectField target;
    private TextField pendingNote;

    public VisualElement Build(DashboardContext dashboard)
    {
        context = dashboard;

        var left = new VisualElement();
        left.Add(DashboardLayout.Heading("Item copies"));
        var filterField = new EnumField("Show", filter);
        filterField.RegisterValueChangedCallback(e => { filter = (Filter)e.newValue; Refresh(); });
        left.Add(filterField);
        source = DashboardLayout.Note("");
        left.Add(source);

        list = new ListView(rows, 20, () => new Label(), BindRow);
        list.style.flexGrow = 1;
        list.selectionChanged += OnPicked;
        left.Add(list);

        detail = new VisualElement();
        var editor = new VisualElement();
        editor.Add(DashboardLayout.Heading("Copy"));
        editor.Add(detail);

        var checks = new VisualElement();
        setup = new VisualElement();
        checks.Add(DashboardLayout.Heading("Setup"));
        checks.Add(setup);
        checks.Add(DashboardLayout.Heading("Checks"));
        issues = new DashboardIssueList();
        checks.Add(issues);

        VisualElement root = DashboardLayout.Columns(left, editor, checks);
        root.schedule.Execute(Tick).Every(1000);
        Refresh();
        return root;
    }

    private static ItemLedger Live =>
        Application.isPlaying && ManagerBrain.Instance != null ? ManagerBrain.Instance.GetManager<ItemLedger>() : null;

    private void Tick()
    {
        if (Live != null) RefreshEntries();
    }

    private void Refresh()
    {
        definitions.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:ItemDefinition"))
        {
            var definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (definition != null && !string.IsNullOrEmpty(definition.itemId)) definitions[definition.itemId] = definition;
        }
        RefreshEntries();
    }

    private void RefreshEntries()
    {
        all.Clear();
        ItemLedger ledger = Live;
        if (ledger != null)
        {
            all.AddRange(ledger.Entries);
            source.text = "Live ledger (play).";
        }
        else
        {
            ItemLedgerSave save = ItemLedger.ReadFile();
            if (save != null) all.AddRange(save.entries);
            source.text = save != null ? $"Saved world file, read-only: {ItemLedger.FilePath}" : "No saved ledger yet. Play to start one.";
        }

        rows.Clear();
        rows.AddRange(all.Where(Shows));
        rows.Sort(Compare);
        list.RefreshItems();

        ShowDetail();
        ShowSetup();
        issues.Show(Checks(ledger));
    }

    private bool Shows(ItemLedgerEntry entry)
    {
        if (filter == Filter.Tracked) return entry.tracked;
        if (filter == Filter.InWorld) return entry.InWorld;
        if (filter == Filter.Limbo) return !entry.InWorld;
        return true;
    }

    private static int Compare(ItemLedgerEntry a, ItemLedgerEntry b)
    {
        if (a.tracked != b.tracked) return a.tracked ? -1 : 1;
        int byName = string.CompareOrdinal(a.DefinitionId, b.DefinitionId);
        return byName != 0 ? byName : string.CompareOrdinal(a.holderName, b.holderName);
    }

    private void BindRow(VisualElement element, int index)
    {
        ItemLedgerEntry entry = rows[index];
        string mark = entry.tracked ? "◆ " : "   ";
        string where = entry.InWorld ? $"{entry.place} · {entry.holderName}" : entry.place.ToString();
        ((Label)element).text = $"{mark}{ItemName(entry.DefinitionId)} — {where}";
    }

    private void OnPicked(IEnumerable<object> selection)
    {
        var entry = selection.FirstOrDefault() as ItemLedgerEntry;
        picked = entry != null ? entry.InstanceId : "";
        ShowDetail();
    }

    // ── Detail ────────────────────────────────────────────────────────────

    private void ShowDetail()
    {
        detail.Clear();
        ItemLedgerEntry entry = all.FirstOrDefault(e => e.InstanceId == picked);
        if (entry == null)
        {
            detail.Add(DashboardLayout.Note("Pick a copy."));
            return;
        }

        ItemDefinition definition = Definition(entry.DefinitionId);
        detail.Add(new Label($"{ItemName(entry.DefinitionId)}  ({entry.DefinitionId})"));
        detail.Add(new Label($"Instance {entry.InstanceId}"));
        detail.Add(new Label(entry.tracked ? $"Tracked · {CapText(definition, entry.DefinitionId)}" : "Commodity (not tracked)"));
        detail.Add(new Label($"Place: {entry.place}{(string.IsNullOrEmpty(entry.slotId) ? "" : $" ({entry.slotId})")}"));
        detail.Add(new Label($"Holder: {(string.IsNullOrEmpty(entry.holderName) ? "—" : entry.holderName)}  {entry.holderId}"));
        detail.Add(new Label($"Stack {entry.record.stackCount} · durability {entry.record.durability:0} · {entry.record.rarity}"));

        detail.Add(DashboardLayout.Heading("History"));
        foreach (var e in entry.history)
            detail.Add(new Label($"{System.DateTimeOffset.FromUnixTimeSeconds(e.time).ToLocalTime():dd MMM HH:mm}   {e.kind}   {e.detail}"));

        if (entry.tracked && Live != null) AddActions(entry);
    }

    private string CapText(ItemDefinition definition, string definitionId)
    {
        int live = all.Count(e => e.tracked && e.InWorld && e.DefinitionId == definitionId);
        if (definition == null || definition.maxInWorld <= 0) return $"{live} in world, no cap";
        return $"{live}/{definition.maxInWorld} in world";
    }

    private void AddActions(ItemLedgerEntry entry)
    {
        detail.Add(DashboardLayout.Heading("Actions"));

        if (entry.place != ItemPlace.Limbo)
            detail.Add(new Button(() => Act(Live.SendToLimbo(entry.InstanceId), "Sent to Limbo")) { text = "Send to Limbo" });

        if (entry.InWorld) return;

        target = new ObjectField("Give to") { objectType = typeof(ControllerBrain), allowSceneObjects = true };
        detail.Add(target);
        detail.Add(new Button(() => Act(Live.Give(entry.InstanceId, GiveTarget()), "Given")) { text = "Give (empty = player)" });

        if (entry.place != ItemPlace.Limbo) return;

        pendingNote = new TextField("Placed at") { value = "loot table: " };
        detail.Add(pendingNote);
        detail.Add(new Button(() => Act(Live.MarkPending(entry.InstanceId, pendingNote.value), "Marked placed")) { text = "Mark placed" });
    }

    private ControllerBrain GiveTarget()
    {
        if (target.value is ControllerBrain brain) return brain;
        SaveManager saves = ManagerBrain.Instance.GetManager<SaveManager>();
        return saves != null ? saves.PlayerBrain : null;
    }

    private void Act(bool done, string what)
    {
        context.Log(done ? $"Item Ledger: {what}." : $"Item Ledger: couldn't do that ({what}).");
        Refresh();
    }

    // ── Checks ────────────────────────────────────────────────────────────

    private List<DashboardIssue> Checks(ItemLedger ledger)
    {
        var found = new List<DashboardIssue>();

        foreach (ItemDefinition definition in definitions.Values)
        {
            string path = AssetDatabase.GetAssetPath(definition);
            if (!definition.provenance && definition.maxInWorld > 0)
                found.Add(Issue(IssueSeverity.Warning, $"{definition.displayName}: has a cap but provenance is off, so the cap does nothing.", path));

            if (!definition.provenance || definition.maxInWorld <= 0) continue;
            int live = all.Count(e => e.tracked && e.InWorld && e.DefinitionId == definition.itemId);
            if (live > definition.maxInWorld)
                found.Add(Issue(IssueSeverity.Error, $"{definition.displayName}: {live} copies in the world, cap {definition.maxInWorld}.", path));
        }

        foreach (var entry in all.Where(e => e.place == ItemPlace.Limbo))
            found.Add(Issue(IssueSeverity.Warning, $"{ItemName(entry.DefinitionId)} ({entry.InstanceId.Substring(0, 8)}) is in Limbo.", ""));

        if (ledger == null) return found;
        foreach (string id in ledger.Duplicates)
            found.Add(Issue(IssueSeverity.Error, $"Instance {id} is held in two places at once (dupe).", ""));
        return found;
    }

    private static DashboardIssue Issue(IssueSeverity severity, string message, string path)
        => new DashboardIssue { Severity = severity, Category = "Item Ledger", Message = message, Path = path };

    // ── Setup ─────────────────────────────────────────────────────────────

    private void ShowSetup()
    {
        setup.Clear();
        GameObject managers = FindPrefab<ManagerBrain>("Manager_Brain");
        GameObject debugTools = FindPrefab<Transform>("Debugtools");

        bool hasLedger = managers != null && managers.GetComponentInChildren<ItemLedger>(true) != null;
        bool hasPanel = debugTools != null && debugTools.GetComponentInChildren<ItemLedgerPanel>(true) != null;
        bool hasItem = Definition(DevItemId) != null;

        if (hasLedger && hasPanel && hasItem)
        {
            setup.Add(DashboardLayout.Note($"Ledger on {managers.name}, panel on {debugTools.name}, dev item '{DevItemId}'. F4 in play while holding it."));
            return;
        }

        if (!hasLedger && managers != null) setup.Add(new Button(() => AddTo<ItemLedger>(managers)) { text = $"Add Item Ledger to {managers.name}" });
        if (!hasPanel && debugTools != null) setup.Add(new Button(() => AddTo<ItemLedgerPanel>(debugTools)) { text = $"Add panel to {debugTools.name}" });
        if (!hasItem) setup.Add(new Button(MakeDevItem) { text = "Make the dev item (Keeper's Ledger)" });
        if (managers == null || debugTools == null) setup.Add(DashboardLayout.Note("Couldn't find the game's Manager_Brain or Debugtools prefab under Assets."));
    }

    // The game's variant, not the package base.
    private static GameObject FindPrefab<T>(string name) where T : Component
    {
        foreach (string guid in AssetDatabase.FindAssets($"{name} t:Prefab", new[] { "Assets" }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab != null && prefab.GetComponentInChildren<T>(true) != null) return prefab;
        }
        return null;
    }

    private void AddTo<T>(GameObject prefab) where T : Component
    {
        string path = AssetDatabase.GetAssetPath(prefab);
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        contents.AddComponent<T>();
        PrefabUtility.SaveAsPrefabAsset(contents, path);
        PrefabUtility.UnloadPrefabContents(contents);
        context.Log($"Item Ledger: added {typeof(T).Name} to {path}.");
        Refresh();
    }

    // The dev item is itself a tracked unique, so it's also the first test of the cap.
    private void MakeDevItem()
    {
        var item = ScriptableObject.CreateInstance<ItemDefinition>();
        item.itemId = DevItemId;
        item.displayName = "Keeper's Ledger";
        item.description = "Every hand an item has passed through, written in a script that keeps rewriting itself.";
        item.category = FindAsset<ItemCategory>("Catagory_Material");
        item.subType = FindAsset<ItemSubType>("SubType_Gem");
        item.maxStackSize = 1;
        item.isTradeable = false;
        item.dropsOnDeath = false;
        item.provenance = true;
        item.maxInWorld = 1;
        item.tags.Add("dev");

        if (!AssetDatabase.IsValidFolder(DevItemFolder)) AssetDatabase.CreateFolder("Assets/Database/Resources/ItemDatabase", "Dev");
        string path = $"{DevItemFolder}/Item_KeepersLedger.asset";
        AssetDatabase.CreateAsset(item, path);
        AssetDatabase.SaveAssets();
        context.Log($"Item Ledger: made {path}. Give it with the UI Workbench's Add Item (id '{DevItemId}').");
        Refresh();
    }

    private static T FindAsset<T>(string name) where T : Object
    {
        string guid = AssetDatabase.FindAssets($"{name} t:{typeof(T).Name}").FirstOrDefault();
        return guid == null ? null : AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    private ItemDefinition Definition(string itemId) => definitions.GetValueOrDefault(itemId ?? "");

    private string ItemName(string itemId)
    {
        ItemDefinition definition = Definition(itemId);
        return definition != null ? definition.displayName : itemId;
    }
}
