using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CrabSystem;
using CrabSystem.Progression;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

// Dashboard > Content > Talent Nodes. Staging: graduates into CrabSystem/Editor/Dashboard with the Talents tab.
// Design: Talent_Node_Wizard.md (12 Dec 2026), following the class-feature rework in Talent_Trees.md §0.
//
// Makes and edits talent nodes; placing them stays on the tree canvas (Tools > CrabSystem > Talent Wizard).
//   Left:   the trees and their nodes. New starts an empty form.
//   Middle: id, name, description, rewards, icon, checks and Create / Save. Every node is 1 point, 1 rank.
//   Right:  feats, stats and cross stats (X per Y) no node uses yet, "X of Y unused". Click one to add it as a reward;
//           new rewards are made in the tree file on Create with a starting amount to tune in the inspector.
//   Bottom: icons from a folder (default Database/Unplaced/Icons), every icon variant, and the variant controls.
//           The strip shows one folder level at a time: subfolders first, each named and showing its first icon, then
//           that folder's own icons. Click a folder to open it, Up to go back. Only the open level is loaded, because
//           an icon pack can hold ten thousand images.
// On Create the picked icon is moved (GUID kept) to <tree folder>/Icons/Icon_<nodeId> and imported as a sprite. A new
// node is placed in the tree on a spare grid spot for the canvas to arrange.

public class TalentNodesTab : IDashboardTab, IDisposable
{
    public string Title => "Talent Nodes";
    public DashboardGroup Group => DashboardGroup.Content;
    public int Order => 3;

    public const string UnplacedFolder = "Assets/Database/Unplaced";
    public const string UnplacedIcons = UnplacedFolder + "/Icons";
    public const string UnplacedSounds = UnplacedFolder + "/Sounds";

    const string FolderPref = "CrabDashboard.TalentNodes.IconFolder";
    const string TreePref = "CrabDashboard.TalentNodes.Tree";
    const int StatRewardsPerTree = 2;
    const int ThumbSize = 52;
    const int FolderThumbWidth = 96;
    const int CaptionHeight = 28;
    const int PreviewSize = 96;
    const int GridColumns = 6;
    const float GridStep = 80f;
    const float NewBonusAmount = 1f;
    const float NewScalingPerPoint = 0.5f;

    static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg", ".tga", ".psd" };
    static readonly Color SelectedColour = new Color(0.31f, 0.55f, 0.86f);

    enum UnusedKind { Feats, Stats, Cross }

    class RewardPick
    {
        public Reward reward;
        public FeatDefinition feat;
        public string stat;
        public string source;
        public string target;
        public string label;
    }

    DashboardContext context;
    TalentContentScan scan;

    TalentTree tree;
    TalentNode node;
    string nodeId = "";
    string displayName = "";
    string description = "";
    bool idTyped;
    Object pickedIcon;
    readonly List<RewardPick> picks = new List<RewardPick>();

    UnusedKind unusedKind = UnusedKind.Feats;
    bool showUsed;
    string nodeFilter = "";
    string iconFilter = "";
    string browseFolder;
    bool hideUsedIcons;

    IconVariant draftVariant;
    Texture2D previewTexture;

    VisualElement nodeList;
    TextField idField;
    Label folderLabel;
    VisualElement variantFields;
    VisualElement form;
    VisualElement unused;
    VisualElement iconStrip;
    VisualElement variantStrip;
    Image beforeImage;
    Image afterImage;

    string IconFolder => EditorPrefs.GetString(FolderPref, UnplacedIcons);
    string BrowseFolder => string.IsNullOrEmpty(browseFolder) || !AssetDatabase.IsValidFolder(browseFolder) ? IconFolder : browseFolder;
    Button upButton;

    public VisualElement Build(DashboardContext dashboard)
    {
        context = dashboard;
        CrabWizardGUI.EnsureFolder(UnplacedIcons);
        CrabWizardGUI.EnsureFolder(UnplacedSounds);

        draftVariant = ScriptableObject.CreateInstance<IconVariant>();
        draftVariant.hideFlags = HideFlags.HideAndDontSave;

        nodeList = new ScrollView { style = { width = 200 } };
        form = new ScrollView { style = { flexGrow = 1 } };
        unused = new ScrollView { style = { flexGrow = 1 } };

        var root = new VisualElement { style = { flexGrow = 1 } };
        root.Add(DashboardLayout.Columns(nodeList, form, unused));
        root.Add(BottomPanel());

        Rescan();
        tree = scan.trees.FirstOrDefault(t => AssetDatabase.GetAssetPath(t) == EditorPrefs.GetString(TreePref, "")) ?? scan.trees.FirstOrDefault();
        StartNew();
        return root;
    }

    public void Dispose()
    {
        if (previewTexture != null) Object.DestroyImmediate(previewTexture);
        if (draftVariant != null) Object.DestroyImmediate(draftVariant);
    }

    // ── Scan and redraw ───────────────────────────────────────────────────────

    void Rescan()
    {
        scan = TalentContentScan.Run();
    }

    void RedrawAll()
    {
        RedrawNodeList();
        RedrawForm();
        RedrawUnused();
        RedrawIcons();
        RedrawPreview();
    }

    // ── Left: trees and nodes ─────────────────────────────────────────────────

    void RedrawNodeList()
    {
        nodeList.Clear();
        nodeList.Add(DashboardLayout.Heading("Nodes"));

        if (scan.trees.Count == 0)
        {
            nodeList.Add(DashboardLayout.Note("No talent trees. Make one in Tools > CrabSystem > Talent Wizard."));
            return;
        }

        var treeField = new PopupField<TalentTree>(scan.trees, tree, TreeLabel, TreeLabel);
        treeField.RegisterValueChangedCallback(evt => SelectTree(evt.newValue));
        nodeList.Add(treeField);

        var search = new ToolbarSearchField { value = nodeFilter, style = { width = StyleKeyword.Auto } };
        search.RegisterValueChangedCallback(evt => { nodeFilter = evt.newValue; RedrawNodeList(); });
        nodeList.Add(search);

        foreach (TalentNodeEntry entry in scan.nodes.Where(e => e.tree == tree && Matches(e.node.Label, nodeFilter)))
            nodeList.Add(NodeButton(entry.node));

        nodeList.Add(new Button(StartNew) { text = "+ New node", style = { marginTop = 8 } });
    }

    Button NodeButton(TalentNode listed)
    {
        var button = new Button(() => Load(listed)) { text = listed.Label };
        button.AddToClassList("rail-tab");
        button.EnableInClassList("selected", listed == node);
        return button;
    }

    void SelectTree(TalentTree picked)
    {
        tree = picked;
        EditorPrefs.SetString(TreePref, AssetDatabase.GetAssetPath(tree));
        StartNew();
    }

    void StartNew()
    {
        node = null;
        nodeId = "";
        displayName = "";
        description = "";
        idTyped = false;
        pickedIcon = null;
        picks.Clear();
        RedrawAll();
    }

    void Load(TalentNode picked)
    {
        node = picked;
        nodeId = picked.nodeId;
        displayName = picked.displayName;
        description = picked.description;
        idTyped = true;
        pickedIcon = picked.icon;
        picks.Clear();
        foreach (Reward reward in picked.rewards.Where(r => r != null))
            picks.Add(new RewardPick { reward = reward, label = reward.DisplayName });
        RedrawAll();
    }

    // ── Middle: the form ──────────────────────────────────────────────────────

    void RedrawForm()
    {
        form.Clear();
        form.Add(DashboardLayout.Heading(node == null ? "New node" : $"Edit {node.Label}"));
        if (tree == null) return;

        form.Add(DashboardLayout.Note(tree.isLibrary ? $"Tree: {tree.Label} (generic, placed into other trees by reference)" : $"Tree: {tree.Label}"));

        var nameField = new TextField("Name") { value = displayName };
        nameField.RegisterValueChangedCallback(evt => NameChanged(evt.newValue));
        form.Add(nameField);

        idField = new TextField("Id") { value = nodeId };
        idField.RegisterValueChangedCallback(evt => { nodeId = evt.newValue; idTyped = true; RedrawChecks(); });
        form.Add(idField);

        var descriptionField = new TextField("Description") { value = description, multiline = true };
        descriptionField.style.minHeight = 48;
        descriptionField.RegisterValueChangedCallback(evt => description = evt.newValue);
        form.Add(descriptionField);

        form.Add(DashboardLayout.Heading("Rewards"));
        if (picks.Count == 0) form.Add(DashboardLayout.Note("None yet. Click a feat, stat or cross stat on the right."));
        foreach (RewardPick pick in picks.ToList())
            form.Add(PickRow(pick));

        form.Add(DashboardLayout.Heading("Icon"));
        form.Add(IconRow());

        var checks = new VisualElement { name = "checks" };
        form.Add(checks);
        RedrawChecks();
    }

    void NameChanged(string value)
    {
        displayName = value;
        if (idTyped || tree == null)
        {
            RedrawChecks();
            return;
        }

        // The id follows the name until it's typed. Only the id field is touched, so the name keeps focus.
        nodeId = $"{tree.treeId}_{CrabWizardGUI.ToItemId(value)}";
        idField.SetValueWithoutNotify(nodeId);
        RedrawChecks();
    }

    VisualElement PickRow(RewardPick pick)
    {
        var row = WizardTab.Row();
        row.Add(new Button(() => { picks.Remove(pick); RedrawForm(); RedrawUnused(); }) { text = "✕" });
        row.Add(new Label(pick.reward == null ? $"{pick.label}  (new)" : pick.label));
        return row;
    }

    VisualElement IconRow()
    {
        var row = WizardTab.Row();
        var image = new Image { image = IconTexture(pickedIcon), style = { width = PreviewSize, height = PreviewSize } };
        row.Add(image);
        row.Add(new Label(pickedIcon == null ? "Pick one from the strip below." : AssetDatabase.GetAssetPath(pickedIcon)) { style = { whiteSpace = WhiteSpace.Normal, flexShrink = 1 } });
        return row;
    }

    void RedrawChecks()
    {
        VisualElement checks = form.Q("checks");
        if (checks == null) return;
        checks.Clear();

        var issues = new List<WizardIssue>();
        CollectIssues(issues);

        checks.Add(DashboardLayout.Heading("Checks"));
        if (issues.Count == 0) checks.Add(DashboardLayout.Note("Ready."));
        foreach (WizardIssue issue in issues)
            checks.Add(WizardTab.IssueLabel(issue));

        checks.Add(DashboardLayout.Heading("Will do"));
        foreach (string line in PlanLines())
            checks.Add(DashboardLayout.Note(line));

        var write = new Button(Write) { text = node == null ? "Create" : "Save" };
        write.SetEnabled(!issues.Any(i => i.error));
        checks.Add(write);
    }

    void CollectIssues(List<WizardIssue> issues)
    {
        if (tree == null) WizardTab.Error(issues, "Pick a tree.");
        if (string.IsNullOrWhiteSpace(nodeId)) WizardTab.Error(issues, "The node needs an id.");
        if (string.IsNullOrWhiteSpace(displayName)) WizardTab.Warn(issues, "No name: the id is shown instead.");

        TalentNodeEntry clash = scan.nodes.FirstOrDefault(e => e.node != node && e.node.nodeId == nodeId);
        if (clash != null) WizardTab.Error(issues, $"Id '{nodeId}' is already {clash.node.Label} in {clash.tree.Label}.");

        if (pickedIcon == null) WizardTab.Warn(issues, "No icon.");
        TalentNodeEntry iconTwin = IconUser(pickedIcon);
        if (iconTwin != null && iconTwin.node != node) WizardTab.Warn(issues, $"{iconTwin.node.Label} ({iconTwin.tree.Label}) already uses this icon.");

        int statRewards = tree != null ? scan.StatRewardCount(tree) + NewStatPicks() : 0;
        if (statRewards > StatRewardsPerTree) WizardTab.Warn(issues, $"{tree.Label} would have {statRewards} stat rewards; a couple per tree at most (Talent_Trees §0).");
    }

    List<string> PlanLines()
    {
        var lines = new List<string>();
        if (tree == null) return lines;

        lines.Add(node == null ? $"Add node '{nodeId}' to {tree.Label} (1 point, 1 rank) and place it for the canvas." : $"Update '{nodeId}' in {tree.Label}.");
        foreach (RewardPick pick in picks.Where(p => p.reward == null))
            lines.Add($"Make reward: {pick.label}.");
        if (IconNeedsMove()) lines.Add($"Move icon to {IconDestination()}.");
        return lines;
    }

    int NewStatPicks() => picks.Count(p => p.reward == null && (p.stat != null || p.source != null));

    // ── Right: unused feats, stats and cross stats ────────────────────────────

    void RedrawUnused()
    {
        unused.Clear();
        unused.Add(DashboardLayout.Heading("Unused"));

        var tabs = WizardTab.Row();
        foreach (UnusedKind kind in Enum.GetValues(typeof(UnusedKind)))
        {
            UnusedKind captured = kind;
            var button = new Button(() => { unusedKind = captured; RedrawUnused(); }) { text = kind.ToString() };
            if (kind == unusedKind) button.style.backgroundColor = SelectedColour;
            tabs.Add(button);
        }
        unused.Add(tabs);

        List<ContentUse> uses = UsesOf(unusedKind);
        int free = uses.Count(u => u.usedBy.Count == 0);
        unused.Add(new Label($"{free} of {uses.Count} unused") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 4 } });

        var toggle = new Toggle("Show used") { value = showUsed };
        toggle.RegisterValueChangedCallback(evt => { showUsed = evt.newValue; RedrawUnused(); });
        unused.Add(toggle);

        if (unusedKind == UnusedKind.Cross && scan.coreStats.Count == 0)
            unused.Add(DashboardLayout.Note("No derivation table found, so there are no core stats to cross."));

        foreach (ContentUse use in uses.Where(u => showUsed || u.usedBy.Count == 0))
            unused.Add(UseRow(use));
    }

    List<ContentUse> UsesOf(UnusedKind kind)
    {
        if (kind == UnusedKind.Feats) return scan.feats;
        if (kind == UnusedKind.Stats) return scan.stats;
        return scan.cross;
    }

    VisualElement UseRow(ContentUse use)
    {
        var column = new VisualElement { style = { marginBottom = 2 } };
        var button = new Button(() => AddPick(use)) { text = use.label, tooltip = "Add to this node" };
        button.style.unityTextAlign = TextAnchor.MiddleLeft;
        button.SetEnabled(!IsPicked(use));
        column.Add(button);

        if (use.usedBy.Count > 0)
            column.Add(DashboardLayout.Note("Used by " + string.Join(", ", use.usedBy)));
        return column;
    }

    bool IsPicked(ContentUse use)
    {
        if (unusedKind == UnusedKind.Feats) return picks.Any(p => p.feat == use.asset || TalentContentScan.FeatOf(p.reward) == use.key);
        if (unusedKind == UnusedKind.Stats) return picks.Any(p => p.stat == use.key || TalentContentScan.StatTargetsOf(p.reward).Contains(use.key));
        return picks.Any(p => p.source != null && TalentContentScan.CrossKey(p.source, p.target) == use.key);
    }

    void AddPick(ContentUse use)
    {
        if (unusedKind == UnusedKind.Feats) picks.Add(new RewardPick { feat = (FeatDefinition)use.asset, label = $"Grants {use.label}" });
        if (unusedKind == UnusedKind.Stats) picks.Add(new RewardPick { stat = use.key, label = $"+{NewBonusAmount} {use.label}" });
        if (unusedKind == UnusedKind.Cross)
        {
            string[] ends = use.key.Split('>');
            picks.Add(new RewardPick { source = ends[0], target = ends[1], label = $"+{NewScalingPerPoint} {use.label}" });
        }

        RedrawForm();
        RedrawUnused();
    }

    // ── Bottom: icon strip, variants and variant controls ─────────────────────

    VisualElement BottomPanel()
    {
        var panel = new VisualElement { style = { flexShrink = 0, marginTop = 4, paddingLeft = 6, paddingRight = 6, paddingTop = 4, paddingBottom = 4 } };
        panel.AddToClassList("pane");

        var header = WizardTab.Row();
        header.Add(new Label("Icons") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginRight = 8 } });
        folderLabel = new Label(IconFolder) { style = { marginRight = 6 } };
        header.Add(folderLabel);
        upButton = new Button(BrowseUp) { text = "Up" };
        header.Add(upButton);
        header.Add(new Button(PickIconFolder) { text = "Folder…" });
        header.Add(new Button(() => { Rescan(); RedrawAll(); }) { text = "Refresh" });

        var search = new ToolbarSearchField { style = { width = 160 } };
        search.RegisterValueChangedCallback(evt => { iconFilter = evt.newValue; RedrawIcons(); });
        header.Add(search);

        var hide = new Toggle("Hide used") { value = hideUsedIcons };
        hide.RegisterValueChangedCallback(evt => { hideUsedIcons = evt.newValue; RedrawIcons(); });
        header.Add(hide);
        panel.Add(header);

        iconStrip = Strip();
        panel.Add(iconStrip.parent);
        panel.Add(new Label("Variants") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 4 } });
        variantStrip = Strip();
        panel.Add(variantStrip.parent);
        panel.Add(VariantControls());
        return panel;
    }

    // A horizontal scroller; returns its content row (the scroller is its parent).
    static VisualElement Strip()
    {
        var scroller = new ScrollView(ScrollViewMode.Horizontal) { style = { height = ThumbSize + CaptionHeight + 18 } };
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row } };
        scroller.Add(row);
        return row;
    }

    void PickIconFolder()
    {
        string absolute = EditorUtility.OpenFolderPanel("Icon folder", IconFolder, "");
        if (string.IsNullOrEmpty(absolute)) return;

        string dataPath = Application.dataPath.Replace('\\', '/');
        absolute = absolute.Replace('\\', '/');
        if (!absolute.StartsWith(dataPath))
        {
            context.Log("Talent Nodes: the icon folder has to be inside Assets.");
            return;
        }

        EditorPrefs.SetString(FolderPref, "Assets" + absolute.Substring(dataPath.Length));
        Browse(IconFolder);
    }

    void Browse(string folder)
    {
        browseFolder = folder;
        RedrawIcons();
    }

    void BrowseUp()
    {
        if (BrowseFolder == IconFolder) return;
        Browse(Path.GetDirectoryName(BrowseFolder).Replace('\\', '/'));
    }

    void RedrawIcons()
    {
        if (iconStrip == null) return;
        iconStrip.Clear();
        variantStrip.Clear();
        folderLabel.text = BrowseFolder;
        upButton.SetEnabled(BrowseFolder != IconFolder);

        foreach (string folder in SubFolders(BrowseFolder).Where(f => Matches(Path.GetFileName(f), iconFilter)))
        {
            string captured = folder;
            iconStrip.Add(Thumb(LoadIcon(FirstImage(folder)), folder, false, () => Browse(captured), Path.GetFileName(folder)));
        }

        foreach (string path in Images(BrowseFolder).Where(p => Matches(Path.GetFileName(p), iconFilter)))
        {
            Object icon = LoadIcon(path);
            bool used = IconUser(icon) != null;
            if (used && hideUsedIcons) continue;
            iconStrip.Add(Thumb(icon, path, used, () => PickIcon(icon)));
        }

        foreach (IconVariant variant in AssetFinder.LoadAll<IconVariant>().Where(v => v.baked != null && Matches(v.name, iconFilter)))
        {
            IconVariant captured = variant;
            variantStrip.Add(Thumb(variant.baked, AssetDatabase.GetAssetPath(variant), IconUser(variant.baked) != null, () => PickVariant(captured)));
        }
    }

    // One level of a folder, read from disk so nothing below it is touched. Paths are Assets-relative.
    static List<string> SubFolders(string folder)
    {
        return Directory.GetDirectories(folder).Select(d => d.Replace('\\', '/')).OrderBy(d => d).ToList();
    }

    static List<string> Images(string folder)
    {
        return Directory.GetFiles(folder)
            .Where(f => ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Select(f => f.Replace('\\', '/'))
            .OrderBy(f => f)
            .ToList();
    }

    // The folder's own first image, else its first subfolder's, and so on down.
    static string FirstImage(string folder)
    {
        string own = Images(folder).FirstOrDefault();
        if (own != null) return own;

        foreach (string sub in SubFolders(folder))
        {
            string found = FirstImage(sub);
            if (found != null) return found;
        }
        return null;
    }

    static Object LoadIcon(string path)
    {
        if (path == null) return null;
        return AssetDatabase.LoadAssetAtPath<Sprite>(path) ?? (Object)AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    VisualElement Thumb(Object icon, string path, bool used, Action click, string caption = null)
    {
        var button = new Button(click) { tooltip = Path.GetFileName(path) };
        button.style.width = caption == null ? ThumbSize : FolderThumbWidth;
        button.style.height = caption == null ? ThumbSize : ThumbSize + CaptionHeight;
        button.style.flexDirection = FlexDirection.Column;
        button.style.paddingLeft = 2;
        button.style.paddingRight = 2;
        button.style.opacity = used ? 0.4f : 1f;
        if (caption == null && icon == pickedIcon) CardStyle.Outline(button, SelectedColour, 2);
        button.Add(new Image { image = IconTexture(icon), style = { flexGrow = 1 } });
        if (caption != null)
            button.Add(new Label(caption) { style = { whiteSpace = WhiteSpace.Normal, fontSize = 10, unityTextAlign = TextAnchor.MiddleCenter, height = CaptionHeight } });
        return button;
    }

    void PickIcon(Object icon)
    {
        pickedIcon = icon;
        draftVariant.source = icon as Sprite;
        RedrawForm();
        RedrawIcons();
        RedrawPreview();
    }

    void PickVariant(IconVariant variant)
    {
        EditorUtility.CopySerialized(variant, draftVariant);
        draftVariant.hideFlags = HideFlags.HideAndDontSave;
        pickedIcon = variant.baked;
        RedrawForm();
        RedrawIcons();
        RedrawVariantFields();
        RedrawPreview();
    }

    VisualElement VariantControls()
    {
        var row = WizardTab.Row();
        row.style.marginTop = 4;

        beforeImage = new Image { style = { width = PreviewSize, height = PreviewSize } };
        afterImage = new Image { style = { width = PreviewSize, height = PreviewSize, marginRight = 8 } };
        row.Add(beforeImage);
        row.Add(afterImage);

        variantFields = new VisualElement { style = { flexGrow = 1, minWidth = 300 } };
        row.Add(variantFields);

        var buttons = new VisualElement();
        buttons.Add(new Button(SaveVariant) { text = "Save variant" });
        buttons.Add(new Button(RebakeAll) { text = "Rebake all" });
        buttons.Add(new Button(ResetVariant) { text = "Reset" });
        row.Add(buttons);

        RedrawVariantFields();
        return row;
    }

    // Bound to the draft, so each slider writes straight into it and the preview follows.
    void RedrawVariantFields()
    {
        variantFields.Clear();
        var serialized = new SerializedObject(draftVariant);
        foreach (string property in new[] { "suffix", "hue", "saturation", "brightness", "contrast", "tint", "tintStrength" })
        {
            var field = new PropertyField(serialized.FindProperty(property));
            field.RegisterValueChangeCallback(evt => RedrawPreview());
            variantFields.Add(field);
        }
        variantFields.Bind(serialized);
    }

    void ResetVariant()
    {
        Sprite source = draftVariant.source;
        Object.DestroyImmediate(draftVariant);
        draftVariant = ScriptableObject.CreateInstance<IconVariant>();
        draftVariant.hideFlags = HideFlags.HideAndDontSave;
        draftVariant.source = source;
        RedrawVariantFields();
        RedrawPreview();
    }

    void RedrawPreview()
    {
        if (afterImage == null) return;
        if (previewTexture != null) Object.DestroyImmediate(previewTexture);

        previewTexture = IconBaker.Preview(draftVariant);
        beforeImage.image = IconTexture(draftVariant.source);
        afterImage.image = previewTexture;
    }

    void SaveVariant()
    {
        Sprite source = draftVariant.source;
        if (source == null || IsUnplaced(source))
        {
            context.Log("Talent Nodes: variants are made from an icon already in the database. Create the node first, then pick its icon.");
            return;
        }

        if (string.IsNullOrWhiteSpace(draftVariant.suffix))
        {
            context.Log("Talent Nodes: give the variant a suffix, e.g. Up1 or Fire.");
            return;
        }

        string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(source)).Replace('\\', '/');
        string stem = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(source)).Replace("Icon_", "");
        string path = $"{folder}/IconVariant_{stem}_{CrabWizardGUI.ToAssetName(draftVariant.suffix)}.asset";

        IconVariant variant = AssetDatabase.LoadAssetAtPath<IconVariant>(path);
        if (variant == null)
        {
            variant = ScriptableObject.CreateInstance<IconVariant>();
            AssetDatabase.CreateAsset(variant, path);
        }

        Sprite baked = variant.baked;
        EditorUtility.CopySerialized(draftVariant, variant);
        variant.hideFlags = HideFlags.None;
        variant.baked = baked;
        IconBaker.Bake(variant);
        AssetDatabase.SaveAssets();

        context.Log($"Talent Nodes: saved {path}.");
        Rescan();
        RedrawIcons();
    }

    void RebakeAll()
    {
        List<IconVariant> variants = AssetFinder.LoadAll<IconVariant>();
        foreach (IconVariant variant in variants)
            IconBaker.Bake(variant);

        AssetDatabase.SaveAssets();
        context.Log($"Talent Nodes: rebaked {variants.Count} icon variants.");
        RedrawIcons();
    }

    // ── Write ─────────────────────────────────────────────────────────────────

    void Write()
    {
        var issues = new List<WizardIssue>();
        CollectIssues(issues);
        if (issues.Any(i => i.error)) return;

        bool created = node == null;
        if (created) node = NewNode();

        Undo.RecordObject(node, created ? "Create talent node" : "Save talent node");
        node.nodeId = nodeId.Trim();
        node.name = node.nodeId;
        node.displayName = displayName.Trim();
        node.description = description;
        node.maxRank = 1;
        node.costPerRank = 1;
        node.icon = MoveIcon();
        node.rewards = WriteRewards();
        EditorUtility.SetDirty(node);
        EditorUtility.SetDirty(tree);
        AssetDatabase.SaveAssets();

        context.Log($"Talent Nodes: {(created ? "created" : "saved")} {node.nodeId} in {tree.Label}.");
        TalentNode written = node;
        Rescan();
        Load(written);
    }

    TalentNode NewNode()
    {
        Undo.RecordObject(tree, "Create talent node");
        TalentNode created = ScriptableObject.CreateInstance<TalentNode>();
        AssetDatabase.AddObjectToAsset(created, tree);
        Undo.RegisterCreatedObjectUndo(created, "Create talent node");

        int index = tree.placements.Count;
        tree.placements.Add(new TalentPlacement
        {
            node = created,
            position = new Vector2(index % GridColumns * GridStep, index / GridColumns * GridStep),
            isEntry = index == 0
        });
        return created;
    }

    List<Reward> WriteRewards()
    {
        var rewards = new List<Reward>();
        foreach (RewardPick pick in picks)
            rewards.Add(pick.reward != null ? pick.reward : MakeReward(pick));

        foreach (Reward dropped in node.rewards.Where(r => r != null && !rewards.Contains(r) && IsOwnedByTree(r) && !UsedElsewhere(r)).ToList())
            Undo.DestroyObjectImmediate(dropped);
        return rewards;
    }

    Reward MakeReward(RewardPick pick)
    {
        Reward reward = NewRewardOf(pick);
        reward.name = $"{nodeId}_{reward.GetType().Name}";
        AssetDatabase.AddObjectToAsset(reward, tree);
        Undo.RegisterCreatedObjectUndo(reward, "Create talent reward");

        var serialized = new SerializedObject(reward);
        if (pick.feat != null) serialized.FindProperty("feat").objectReferenceValue = pick.feat;
        if (pick.stat != null) SetIds(serialized.FindProperty("targetStatIds"), pick.stat);
        if (pick.stat != null) serialized.FindProperty("amount").floatValue = NewBonusAmount;
        if (pick.source != null) serialized.FindProperty("sourceStatId").stringValue = pick.source;
        if (pick.source != null) SetIds(serialized.FindProperty("targetStatIds"), pick.target);
        if (pick.source != null) serialized.FindProperty("perPoint").floatValue = NewScalingPerPoint;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return reward;
    }

    static Reward NewRewardOf(RewardPick pick)
    {
        if (pick.feat != null) return ScriptableObject.CreateInstance<GrantFeatReward>();
        if (pick.stat != null) return ScriptableObject.CreateInstance<StatBonusReward>();
        return ScriptableObject.CreateInstance<StatScalingReward>();
    }

    static void SetIds(SerializedProperty array, string id)
    {
        array.arraySize = 1;
        array.GetArrayElementAtIndex(0).stringValue = id;
    }

    bool IsOwnedByTree(Object asset) => AssetDatabase.GetAssetPath(asset) == AssetDatabase.GetAssetPath(tree);

    bool UsedElsewhere(Reward reward) => scan.nodes.Any(e => e.node != node && e.node.rewards.Contains(reward));

    // ── Icon move ─────────────────────────────────────────────────────────────

    // Icons still in the strip's folder, Unplaced or staging move into the tree; anything already placed stays put.
    bool IconNeedsMove()
    {
        if (pickedIcon == null) return false;
        string path = AssetDatabase.GetAssetPath(pickedIcon);
        return path.StartsWith(IconFolder + "/") || IsUnplaced(pickedIcon) || path.StartsWith("Assets/_Staging/");
    }

    static bool IsUnplaced(Object icon) => AssetDatabase.GetAssetPath(icon).StartsWith(UnplacedFolder + "/");

    string IconDestination()
    {
        string treeFolder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(tree)).Replace('\\', '/');
        string extension = Path.GetExtension(AssetDatabase.GetAssetPath(pickedIcon));
        return $"{treeFolder}/Icons/Icon_{CrabWizardGUI.ToAssetName(nodeId.Trim())}{extension}";
    }

    Sprite MoveIcon()
    {
        if (pickedIcon == null) return null;

        string path = AssetDatabase.GetAssetPath(pickedIcon);
        if (IconNeedsMove()) path = MoveInto(path, IconDestination());

        IconBaker.MakeSprite(path);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    string MoveInto(string from, string to)
    {
        CrabWizardGUI.EnsureFolder(Path.GetDirectoryName(to).Replace('\\', '/'));
        to = AssetDatabase.GenerateUniqueAssetPath(to);

        string error = AssetDatabase.MoveAsset(from, to);
        if (!string.IsNullOrEmpty(error))
        {
            Debug.LogError($"[TalentNodesTab] Couldn't move {from} to {to}: {error}");
            return from;
        }

        context.Log($"Talent Nodes: moved {from} to {to}.");
        return to;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    TalentNodeEntry IconUser(Object icon)
    {
        if (icon == null) return null;
        string path = AssetDatabase.GetAssetPath(icon);
        return scan.nodes.FirstOrDefault(e => e.node.icon != null && AssetDatabase.GetAssetPath(e.node.icon) == path);
    }

    static Texture IconTexture(Object icon)
    {
        if (icon is Sprite sprite) return sprite.texture;
        return icon as Texture;
    }

    static string TreeLabel(TalentTree listed) => listed == null ? "None" : listed.isLibrary ? $"{listed.Label} (library)" : listed.Label;

    static bool Matches(string text, string filter) => string.IsNullOrEmpty(filter) || (text ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
}
