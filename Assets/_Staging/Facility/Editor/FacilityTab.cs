using System.Collections.Generic;
using CrabSystem;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

// Dashboard > Play > Facility. Staging: graduates with the Facility.
//
// The open scene's Facility as a map (FacilityMap): click a cell, then Place a Bay there, or Turn or Remove the Bay
// on it. Drag a Bay to move it: the ghost follows, red where it won't fit, and dropping there does nothing. Drop it
// on another Bay to swap the two when both fit. A moved, turned or swapped Bay keeps its contents. The edits
// themselves live in FacilityEdits, shared with the Scene view handles: in edit mode they go to the layout asset
// (undoable), in play to the live Facility's slots, so the asset is never written in play. Removing or shelving a
// Bay with scene edits not saved to its prefab asks first. A Play tab, so it stays open while playing.
//
// Keys on the map once clicked: Delete then Enter removes the picked Bay (Esc cancels), R turns, H hides, L locks,
// S shelves, arrows nudge a cell. Lock keeps a Bay from being moved, turned, swapped, shelved or removed. Hide keeps
// its cells but switches it off in the scene. The shelf holds Bays taken off the map, ready to place again. Aim Here
// sets where Build X Bay menus place new Bays (the free spot nearest the yellow square).
//
// Below the map: every Bay with Jump (frame it in the Scene view) and Teleport (in play, onto its south rim), the
// shelf, and saved layouts (save the map and shelf under a name, load one back). The view row filters the map by
// group (BayDefinition.group) and can colour Bays by group instead of their own colour.
//
// New Bay: pick an empty cell and the right column offers a form instead (name, span in cells, depth, ramp,
// terrain, colour, tests). The map ghosts the footprint, red where it won't fit. Create makes the BayDefinition and
// its prefab through FacilityStarterBuilder.CreateBay; Create and Place also puts it on the picked cell.
//
// Settings on the right: the facility's (the layout asset and Build On Start), then the picked cell's Bay (its
// BayDefinition, shared by every slot that uses it) with Open Prefab and Save Bay. Settings edit the assets
// directly, in play too, and redraw the map; Rebuild All sets every Bay up again to show them in the scene. Each
// section is built when the pick changes, not on every edit, so typing keeps its focus.

public class FacilityTab : IDashboardTab
{
    public string Title => "Facility";
    public DashboardGroup Group => DashboardGroup.Play;
    public int Order => 1;

    private const string NoFacility = "No Facility with a layout in the open scene. Tools > Crab > Facility > Make Starter Bays adds one.";
    private const string AllGroups = "All groups";
    private const string Ungrouped = "(no group)";
    private const string Keys = "Keys on the map: Delete then Enter removes, Esc cancels, R turns, H hides, L locks, S shelves, arrows nudge.";
    private const float Dimmed = 0.3f;

    private DashboardContext context;
    private Facility facility;
    private FacilityMap map;
    private PopupField<BayDefinition> bayPicker;
    private PopupField<string> groupPicker;
    private Label info;
    private VisualElement facilitySettings;
    private VisualElement baySettings;
    private Foldout bayList;
    private Foldout shelfList;
    private Foldout savedList;
    private Vector2Int picked;
    private bool removeArmed;
    private bool colourByGroup;
    private string groupFilter = AllGroups;
    private string saveName = "";
    private FacilityStarterBuilder.BaySpec draft = new FacilityStarterBuilder.BaySpec
    {
        name = "", tests = "", span = new Vector2Int(2, 2), depth = 6, ramp = true, colour = new Color(0.6f, 0.7f, 0.85f)
    };

    private static readonly string[] LayoutFields =
        { "mapSize", "cellSize", "floorHeight", "rimWidth", "headroom", "wallMaterial", "floorMaterial", "rampMaterial", "terrainMaterial", "wallLayer", "aim" };

    private static readonly string[] BayFields =
        { "displayName", "bayId", "group", "tests", "span", "depth", "ramp", "terrain", "terrainHeight", "colour", "prefab" };

    private List<BaySlot> Slots => FacilityEdits.Slots(facility);

    private bool HasFacility => facility != null && facility.Layout != null;

    public VisualElement Build(DashboardContext dashboard)
    {
        context = dashboard;
        var root = new ScrollView();
        root.style.paddingLeft = 8;
        root.style.paddingTop = 8;
        root.RegisterCallback<AttachToPanelEvent>(e => FacilityEdits.Changed += OnChanged);
        root.RegisterCallback<DetachFromPanelEvent>(e => FacilityEdits.Changed -= OnChanged);

        VisualElement body = Row();
        var left = new VisualElement();
        var right = new VisualElement();
        right.style.width = 340;
        right.style.marginLeft = 16;
        body.Add(left);
        body.Add(right);
        root.Add(body);

        VisualElement bar = Row();
        bar.Add(new Button(Refresh) { text = "Refresh" });
        bar.Add(new Button(() => Commit("Applied the layout.")) { text = "Apply" });
        bar.Add(new Button(RebuildAll) { text = "Rebuild All" });
        left.Add(bar);

        VisualElement view = Row();
        groupPicker = new PopupField<string>("Show", new List<string> { AllGroups }, 0);
        groupPicker.style.minWidth = 220;
        groupPicker.RegisterValueChangedCallback(e => { groupFilter = e.newValue; Redraw(); });
        var byGroup = new Toggle("Colour by group") { value = colourByGroup };
        byGroup.RegisterValueChangedCallback(e => { colourByGroup = e.newValue; Redraw(); });
        view.Add(groupPicker);
        view.Add(byGroup);
        left.Add(view);

        map = new FacilityMap { Colour = MapColour, Caption = MapCaption };
        map.CellClicked += Pick;
        map.Dragging += OnDragging;
        map.Dropped += OnDropped;
        map.KeyPressed += OnKey;
        left.Add(map);

        info = new Label();
        info.style.marginTop = 6;
        info.style.maxWidth = 600;
        info.style.whiteSpace = WhiteSpace.Normal;
        left.Add(info);

        VisualElement edit = Row();
        bayPicker = new PopupField<BayDefinition>("Bay", Bays(), 0, BayName, BayName);
        bayPicker.style.minWidth = 260;
        edit.Add(bayPicker);
        edit.Add(new Button(Place) { text = "Place" });
        edit.Add(new Button(Turn) { text = "Turn" });
        edit.Add(new Button(Remove) { text = "Remove" });
        left.Add(edit);

        VisualElement flags = Row();
        flags.Add(new Button(() => ToggleLock(SlotAt(picked))) { text = "Lock" });
        flags.Add(new Button(() => ToggleHide(SlotAt(picked))) { text = "Hide" });
        flags.Add(new Button(() => Shelve(SlotAt(picked))) { text = "Shelve" });
        flags.Add(new Button(AimHere) { text = "Aim Here" });
        left.Add(flags);

        var keys = new Label(Keys);
        keys.style.whiteSpace = WhiteSpace.Normal;
        keys.style.maxWidth = 600;
        keys.style.opacity = 0.7f;
        left.Add(keys);

        bayList = new Foldout { text = "Bays", value = true };
        shelfList = new Foldout { text = "Shelf", value = true };
        savedList = new Foldout { text = "Saved layouts", value = false };
        left.Add(bayList);
        left.Add(shelfList);
        left.Add(savedList);

        facilitySettings = new VisualElement();
        baySettings = new VisualElement();
        right.Add(facilitySettings);
        right.Add(baySettings);

        Refresh();
        return root;
    }

    private static VisualElement Row()
    {
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.flexWrap = Wrap.Wrap;
        row.style.marginBottom = 6;
        return row;
    }

    private static List<BayDefinition> Bays()
    {
        var bays = new List<BayDefinition>();
        foreach (string guid in AssetDatabase.FindAssets("t:BayDefinition"))
            bays.Add(AssetDatabase.LoadAssetAtPath<BayDefinition>(AssetDatabase.GUIDToAssetPath(guid)));
        bays.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        if (bays.Count == 0) bays.Add(null);
        return bays;
    }

    private static string BayName(BayDefinition bay) => bay == null ? "(no Bays yet)" : bay.displayName;

    private static string GroupOf(BayDefinition bay) => string.IsNullOrWhiteSpace(bay.group) ? Ungrouped : bay.group.Trim();

    private List<string> Groups()
    {
        var groups = new List<string>();
        foreach (BayDefinition bay in Bays())
            if (bay != null && !groups.Contains(GroupOf(bay))) groups.Add(GroupOf(bay));
        groups.Sort(string.CompareOrdinal);
        groups.Insert(0, AllGroups);
        return groups;
    }

    // A steady hue per group name (FNV-1a), so a group keeps its colour between sessions.
    private static Color GroupColour(string group)
    {
        uint hash = 2166136261;
        foreach (char c in group) hash = (hash ^ c) * 16777619;
        return Color.HSVToRGB(hash % 360 / 360f, 0.45f, 0.85f);
    }

    private Color MapColour(BaySlot slot)
    {
        Color colour = colourByGroup ? GroupColour(GroupOf(slot.bay)) : slot.bay.colour;
        bool shown = groupFilter == AllGroups || GroupOf(slot.bay) == groupFilter;
        if (slot.hidden || !shown) colour.a = Dimmed;
        return colour;
    }

    private static string MapCaption(BaySlot slot)
    {
        string caption = $"{slot.bay.displayName}\n{FacilityMap.RangeName(slot.Cells)}";
        if (slot.locked) caption += "\nlocked";
        if (slot.hidden) caption += "\nhidden";
        return caption;
    }

    private void Refresh()
    {
        facility = Object.FindAnyObjectByType<Facility>();
        bayPicker.choices = Bays();
        if (bayPicker.value == null) bayPicker.index = 0;
        groupPicker.choices = Groups();
        if (!groupPicker.choices.Contains(groupFilter)) groupPicker.value = AllGroups;
        Redraw();
        ShowFacilitySettings();
        ShowBaySettings();
    }

    private void OnChanged()
    {
        if (!HasFacility) return;
        Redraw();
        ShowBaySettings();
    }

    private void Redraw()
    {
        if (!HasFacility)
        {
            map.Clear();
            info.text = NoFacility;
            bayList.Clear();
            shelfList.Clear();
            savedList.Clear();
            return;
        }
        bool empty = SlotAt(picked) < 0;
        RectInt ghost = empty ? new RectInt(picked, draft.span) : default;
        map.Aim = facility.Layout.aim;
        map.Show(facility.Layout.mapSize, Slots, picked, ghost, empty && FacilityEdits.Fits(facility, ghost));
        info.text = removeArmed ? RemovePrompt() : Describe(picked);
        ShowBayList();
        ShowShelf();
        ShowSaved();
    }

    private string Describe(Vector2Int cell)
    {
        int index = SlotAt(cell);
        if (index < 0) return $"{FacilityMap.CellName(cell)}: empty";

        BaySlot slot = Slots[index];
        string flags = (slot.locked ? " Locked." : "") + (slot.hidden ? " Hidden." : "");
        return $"{FacilityMap.RangeName(slot.Cells)}: {slot.bay.displayName}, {slot.bay.depth} m deep, turned {slot.turns * 90}°.{flags} {slot.bay.tests}";
    }

    private string RemovePrompt()
    {
        int index = SlotAt(picked);
        return index < 0 ? Describe(picked) : $"Remove {Slots[index].bay.displayName}? Enter removes it, Esc cancels.";
    }

    private void Pick(Vector2Int cell)
    {
        if (cell != picked) removeArmed = false;
        picked = cell;
        Redraw();
        ShowBaySettings();
    }

    private int SlotAt(Vector2Int cell) => FacilityEdits.SlotAt(Slots, cell);

    private void OnDragging(Vector2Int from, Vector2Int to)
    {
        int index = HasFacility ? SlotAt(from) : -1;
        if (index < 0) return;

        BaySlot slot = Slots[index];
        var ghost = new RectInt(slot.cell + to - from, slot.Cells.size);
        bool fits = !slot.locked && FacilityEdits.Fits(facility, ghost, index);
        int partner = fits ? -1 : FacilityEdits.SwapPartner(facility, index, to);
        if (partner >= 0) ghost = new RectInt(Slots[partner].cell, slot.Cells.size);

        map.Show(facility.Layout.mapSize, Slots, to, ghost, fits || partner >= 0);
        if (slot.locked) info.text = $"{slot.bay.displayName} is locked.";
        else if (fits) info.text = $"Move {slot.bay.displayName} to {FacilityMap.RangeName(ghost)}.";
        else if (partner >= 0) info.text = $"Swap {slot.bay.displayName} with {Slots[partner].bay.displayName}.";
        else info.text = $"{slot.bay.displayName} doesn't fit at {FacilityMap.RangeName(ghost)}: off the map or over another Bay.";
    }

    private void OnDropped(Vector2Int from, Vector2Int to)
    {
        int index = HasFacility ? SlotAt(from) : -1;
        if (index < 0) return;

        BaySlot slot = Slots[index];
        Vector2Int cell = slot.cell + to - from;
        if (!slot.locked && cell != slot.cell && FacilityEdits.Fits(facility, new RectInt(cell, slot.Cells.size), index))
        {
            picked = to;
            context.Log(FacilityEdits.Move(facility, index, cell));
            return;
        }

        int partner = FacilityEdits.SwapPartner(facility, index, to);
        if (partner >= 0)
        {
            picked = Slots[partner].cell;
            context.Log(FacilityEdits.Swap(facility, index, partner));
            return;
        }
        Redraw();
    }

    private void OnKey(KeyCode key, EventModifiers modifiers)
    {
        if (!HasFacility) return;
        int index = SlotAt(picked);

        switch (key)
        {
            case KeyCode.Delete:
            case KeyCode.Backspace:
                removeArmed = index >= 0;
                Redraw();
                return;
            case KeyCode.Return:
            case KeyCode.KeypadEnter:
                if (!removeArmed) return;
                removeArmed = false;
                Remove();
                return;
            case KeyCode.Escape:
                removeArmed = false;
                Redraw();
                return;
            case KeyCode.R: Turn(); return;
            case KeyCode.H: ToggleHide(index); return;
            case KeyCode.L: ToggleLock(index); return;
            case KeyCode.S: Shelve(index); return;
            case KeyCode.LeftArrow: Nudge(index, Vector2Int.left); return;
            case KeyCode.RightArrow: Nudge(index, Vector2Int.right); return;
            case KeyCode.UpArrow: Nudge(index, Vector2Int.up); return;
            case KeyCode.DownArrow: Nudge(index, Vector2Int.down); return;
        }
    }

    // Moves the picked Bay a cell, or the pick itself on an empty cell.
    private void Nudge(int index, Vector2Int step)
    {
        if (index < 0)
        {
            Pick(picked + step);
            return;
        }

        BaySlot slot = Slots[index];
        Vector2Int before = slot.cell;
        string result = FacilityEdits.Move(facility, index, before + step);
        if (slot.cell != before) picked += step;
        context.Log(result);
        Redraw();
    }

    private void ShowFacilitySettings()
    {
        facilitySettings.Clear();
        if (!HasFacility) return;

        facilitySettings.Add(Header("Facility"));
        var section = new VisualElement();
        var layoutObject = new SerializedObject(facility.Layout);
        foreach (string property in LayoutFields) Field(section, layoutObject, property);
        Field(section, new SerializedObject(facility), "buildOnStart");
        section.TrackSerializedObjectValue(layoutObject, OnSettingsChanged);
        facilitySettings.Add(section);
    }

    private void ShowBaySettings()
    {
        baySettings.Clear();
        if (!HasFacility) return;

        int index = SlotAt(picked);
        if (index < 0)
        {
            ShowNewBayForm();
            return;
        }

        BayDefinition bay = Slots[index].bay;
        baySettings.Add(Header($"Bay: {bay.displayName} ({FacilityMap.RangeName(Slots[index].Cells)})"));
        baySettings.Add(new Label("Shared by every slot that uses this Bay."));
        var section = new VisualElement();
        var bayObject = new SerializedObject(bay);
        foreach (string property in BayFields) Field(section, bayObject, property);
        VisualElement buttons = Row();
        buttons.Add(new Button(() => AssetDatabase.OpenAsset(bay.prefab)) { text = "Open Prefab" });
        buttons.Add(new Button(() => SaveBay(facility.BayAt(picked))) { text = "Save Bay" });
        section.Add(buttons);
        section.TrackSerializedObjectValue(bayObject, OnSettingsChanged);
        baySettings.Add(section);
    }

    private void ShowNewBayForm()
    {
        baySettings.Add(Header($"New Bay at {FacilityMap.CellName(picked)}"));
        baySettings.Add(new Label("Or pick an existing Bay on the left and Place it."));

        var name = new TextField("Name") { value = draft.name };
        name.RegisterValueChangedCallback(e => draft.name = e.newValue);
        var span = new Vector2IntField("Span (cells)") { value = draft.span };
        span.RegisterValueChangedCallback(e => { draft.span = Vector2Int.Max(Vector2Int.one, e.newValue); Redraw(); });
        var depth = new IntegerField("Depth (m)") { value = draft.depth };
        depth.RegisterValueChangedCallback(e => draft.depth = Mathf.Max(1, e.newValue));
        var ramp = new Toggle("Ramp") { value = draft.ramp };
        ramp.RegisterValueChangedCallback(e => draft.ramp = e.newValue);
        var terrain = new Toggle("Terrain") { value = draft.terrain };
        terrain.RegisterValueChangedCallback(e => draft.terrain = e.newValue);
        var colour = new ColorField("Colour") { value = draft.colour };
        colour.RegisterValueChangedCallback(e => { draft.colour = e.newValue; Redraw(); });
        var tests = new TextField("Tests") { value = draft.tests, multiline = true };
        tests.RegisterValueChangedCallback(e => draft.tests = e.newValue);

        baySettings.Add(name);
        baySettings.Add(span);
        baySettings.Add(depth);
        baySettings.Add(ramp);
        baySettings.Add(terrain);
        baySettings.Add(colour);
        baySettings.Add(tests);

        VisualElement buttons = Row();
        buttons.Add(new Button(() => CreateDraft(false)) { text = "Create" });
        buttons.Add(new Button(() => CreateDraft(true)) { text = "Create and Place" });
        baySettings.Add(buttons);
    }

    private void ShowBayList()
    {
        bayList.Clear();
        bayList.text = $"Bays ({Slots.Count})";

        var order = new List<int>();
        for (int i = 0; i < Slots.Count; i++)
            if (Slots[i].bay != null) order.Add(i);
        order.Sort((a, b) => string.CompareOrdinal(Slots[a].bay.displayName, Slots[b].bay.displayName));

        foreach (int index in order)
        {
            BaySlot slot = Slots[index];
            if (groupFilter != AllGroups && GroupOf(slot.bay) != groupFilter) continue;

            VisualElement row = Row();
            row.style.marginBottom = 1;
            row.style.alignItems = Align.Center;
            var name = new Button(() => Pick(slot.cell)) { text = $"{slot.bay.displayName}  {FacilityMap.RangeName(slot.Cells)}" };
            name.style.width = 260;
            name.style.unityTextAlign = TextAnchor.MiddleLeft;
            row.Add(name);
            row.Add(new Button(() => Jump(slot)) { text = "Jump" });
            var teleport = new Button(() => Teleport(slot)) { text = "Teleport" };
            teleport.SetEnabled(Application.isPlaying);
            row.Add(teleport);
            var locked = new Toggle("Lock") { value = slot.locked };
            locked.RegisterValueChangedCallback(e => ToggleLock(Slots.IndexOf(slot)));
            var hidden = new Toggle("Hide") { value = slot.hidden };
            hidden.RegisterValueChangedCallback(e => ToggleHide(Slots.IndexOf(slot)));
            Compact(locked);
            Compact(hidden);
            row.Add(locked);
            row.Add(hidden);
            bayList.Add(row);
        }
    }

    private static void Compact(Toggle toggle)
    {
        toggle.style.marginLeft = 8;
        toggle.labelElement.style.minWidth = 30;
    }

    private void ShowShelf()
    {
        shelfList.Clear();
        List<BaySlot> shelf = facility.Layout.shelf;
        shelfList.text = $"Shelf ({shelf.Count})";
        if (shelf.Count == 0)
        {
            shelfList.Add(new Label("Empty. Shelve takes the picked Bay off the map and keeps it here."));
            return;
        }

        for (int i = 0; i < shelf.Count; i++)
        {
            int index = i;
            BaySlot slot = shelf[i];
            VisualElement row = Row();
            row.style.marginBottom = 1;
            var name = new Label(slot.bay == null ? "(missing Bay)" : slot.bay.displayName);
            name.style.width = 260;
            row.Add(name);
            row.Add(new Button(() => Unshelve(index, false)) { text = $"Place at {FacilityMap.CellName(picked)}" });
            row.Add(new Button(() => Unshelve(index, true)) { text = "Place Free" });
            row.Add(new Button(() => Discard(index)) { text = "Discard" });
            shelfList.Add(row);
        }
    }

    private void ShowSaved()
    {
        savedList.Clear();
        List<SavedLayout> saved = facility.Layout.saved;
        savedList.text = $"Saved layouts ({saved.Count})";

        VisualElement save = Row();
        var name = new TextField("Name") { value = saveName };
        name.style.minWidth = 260;
        name.RegisterValueChangedCallback(e => saveName = e.newValue);
        save.Add(name);
        save.Add(new Button(SaveLayout) { text = "Save" });
        savedList.Add(save);

        for (int i = 0; i < saved.Count; i++)
        {
            int index = i;
            VisualElement row = Row();
            row.style.marginBottom = 1;
            var label = new Label($"{saved[i].name}  ({saved[i].slots.Count} Bays, {saved[i].shelf.Count} shelved)");
            label.style.width = 260;
            row.Add(label);
            row.Add(new Button(() => LoadLayout(index)) { text = "Load" });
            row.Add(new Button(() => DeleteLayout(index)) { text = "Delete" });
            savedList.Add(row);
        }
    }

    private string DraftProblem()
    {
        string name = draft.name.Trim();
        if (FacilityStarterBuilder.FileName(name).Length == 0) return "Give the new Bay a name (letters or digits).";
        if (FacilityStarterBuilder.BayExists(name)) return $"A Bay called {name} already exists.";
        if (draft.ramp && !Bay.RampFits(draft.span, draft.depth, facility.Layout))
            return $"No room for a {draft.depth} m switchback ramp in a {draft.span.x} x {draft.span.y} Bay; make it wider or shallower, or turn Ramp off.";
        return null;
    }

    private void CreateDraft(bool place)
    {
        if (!HasFacility) return;

        string problem = DraftProblem();
        if (problem == null && place && !FacilityEdits.Fits(facility, new RectInt(picked, draft.span)))
            problem = $"A {draft.span.x} x {draft.span.y} Bay doesn't fit at {FacilityMap.CellName(picked)}: off the map or over another Bay.";
        if (problem != null)
        {
            context.Log(problem);
            return;
        }

        BayDefinition bay = FacilityStarterBuilder.CreateBay(draft, facility.Layout);
        bayPicker.choices = Bays();
        bayPicker.value = bay;
        draft.name = "";

        if (!place)
        {
            context.Log($"Created {bay.displayName}. Pick a cell and Place it.");
            ShowBaySettings();
            return;
        }

        FacilityEdits.Record(facility, $"place {bay.displayName}");
        Slots.Add(new BaySlot { bay = bay, cell = picked });
        Commit($"Created {bay.displayName} and placed it at {FacilityMap.CellName(picked)}.");
    }

    private static Label Header(string text)
    {
        var label = new Label(text);
        label.style.unityFontStyleAndWeight = FontStyle.Bold;
        label.style.marginTop = 8;
        label.style.marginBottom = 4;
        return label;
    }

    private static void Field(VisualElement parent, SerializedObject target, string property)
    {
        var field = new PropertyField(target.FindProperty(property));
        field.Bind(target);
        parent.Add(field);
    }

    private void OnSettingsChanged(SerializedObject changed)
    {
        Redraw();
    }

    private void Place()
    {
        if (!HasFacility || bayPicker.value == null) return;

        var slot = new BaySlot { bay = bayPicker.value, cell = picked };
        if (!FacilityEdits.Fits(facility, slot.Cells))
        {
            context.Log($"{slot.bay.displayName} doesn't fit at {FacilityMap.RangeName(slot.Cells)}: off the map or over another Bay.");
            return;
        }

        FacilityEdits.Record(facility, $"place {slot.bay.displayName}");
        Slots.Add(slot);
        Commit($"Placed {slot.bay.displayName} at {FacilityMap.RangeName(slot.Cells)}.");
    }

    private void Turn()
    {
        int index = HasFacility ? SlotAt(picked) : -1;
        if (index < 0) return;

        BaySlot slot = Slots[index];
        if (Refused(slot)) return;
        if (slot.bay.terrain)
        {
            context.Log($"{slot.bay.displayName} is a terrain Bay, which can't turn.");
            return;
        }

        FacilityEdits.Record(facility, $"turn {slot.bay.displayName}");
        slot.turns = (slot.turns + 1) & 3;
        if (!FacilityEdits.Fits(facility, slot.Cells, index))
        {
            slot.turns = (slot.turns + 3) & 3;
            context.Log($"{slot.bay.displayName} doesn't fit turned: off the map or over another Bay.");
            return;
        }
        Commit($"Turned {slot.bay.displayName} to {slot.turns * 90}°.");
    }

    private void Remove()
    {
        int index = HasFacility ? SlotAt(picked) : -1;
        if (index < 0 || Refused(Slots[index])) return;

        string name = Slots[index].bay.displayName;
        if (!ConfirmLoss(picked)) return;
        FacilityEdits.Record(facility, $"remove {name}");
        Slots.RemoveAt(index);
        Commit($"Removed {name}.");
    }

    private bool Refused(BaySlot slot)
    {
        if (!slot.locked) return false;
        context.Log($"{slot.bay.displayName} is locked. Unlock it first (L, or Lock in the Bays list).");
        return true;
    }

    private void ToggleLock(int index)
    {
        if (!HasFacility || index < 0) return;
        BaySlot slot = Slots[index];
        FacilityEdits.Record(facility, $"lock {slot.bay.displayName}");
        slot.locked = !slot.locked;
        Commit(slot.locked ? $"Locked {slot.bay.displayName}." : $"Unlocked {slot.bay.displayName}.");
    }

    private void ToggleHide(int index)
    {
        if (!HasFacility || index < 0) return;
        BaySlot slot = Slots[index];
        FacilityEdits.Record(facility, $"hide {slot.bay.displayName}");
        slot.hidden = !slot.hidden;
        Commit(slot.hidden ? $"Hid {slot.bay.displayName}." : $"Showed {slot.bay.displayName}.");
    }

    private void AimHere()
    {
        if (!HasFacility) return;
        if (Application.isPlaying)
        {
            context.Log("Aim Here works in edit mode: it sets the layout asset.");
            return;
        }
        Undo.RecordObject(facility.Layout, $"{FacilityEdits.UndoPrefix}aim");
        facility.Layout.aim = picked;
        EditorUtility.SetDirty(facility.Layout);
        context.Log($"Build X Bay menus now place new Bays as near {FacilityMap.CellName(picked)} as they fit.");
        Redraw();
    }

    // The shelf lives on the layout asset, so it is an edit-mode tool.
    private bool ShelfInPlay()
    {
        if (!Application.isPlaying) return false;
        context.Log("The shelf works in edit mode.");
        return true;
    }

    private void Shelve(int index)
    {
        if (!HasFacility || index < 0 || ShelfInPlay()) return;
        BaySlot slot = Slots[index];
        if (Refused(slot) || !ConfirmLoss(slot.cell)) return;

        FacilityEdits.Record(facility, $"shelve {slot.bay.displayName}");
        Slots.RemoveAt(index);
        facility.Layout.shelf.Add(slot);
        Commit($"Shelved {slot.bay.displayName}.");
    }

    private void Unshelve(int index, bool free)
    {
        if (!HasFacility || ShelfInPlay()) return;
        BaySlot slot = facility.Layout.shelf[index];
        if (slot.bay == null)
        {
            context.Log("That shelf entry has lost its Bay; Discard it.");
            return;
        }

        FacilityEdits.Record(facility, $"unshelve {slot.bay.displayName}");
        facility.Layout.shelf.RemoveAt(index);
        if (!free) slot.cell = picked;
        else if (!FacilityEdits.FreeSpot(facility.Layout, slot.Cells.size, facility.Layout.aim, out slot.cell))
        {
            facility.Layout.shelf.Insert(index, slot);
            context.Log($"No free spot fits {slot.bay.displayName}.");
            return;
        }

        if (!FacilityEdits.Fits(facility, slot.Cells))
        {
            facility.Layout.shelf.Insert(index, slot);
            context.Log($"{slot.bay.displayName} doesn't fit at {FacilityMap.RangeName(slot.Cells)}: off the map or over another Bay.");
            return;
        }
        Slots.Add(slot);
        Commit($"Placed {slot.bay.displayName} at {FacilityMap.RangeName(slot.Cells)}.");
    }

    private void Discard(int index)
    {
        if (!HasFacility || ShelfInPlay()) return;
        BaySlot slot = facility.Layout.shelf[index];
        FacilityEdits.Record(facility, "discard a shelved Bay");
        facility.Layout.shelf.RemoveAt(index);
        Commit($"Took {(slot.bay == null ? "a missing Bay" : slot.bay.displayName)} off the shelf. Its BayDefinition and prefab are untouched.");
    }

    private void SaveLayout()
    {
        if (!HasFacility) return;
        if (Application.isPlaying)
        {
            context.Log("Saving a layout writes the layout asset, so it works in edit mode.");
            return;
        }
        string name = saveName.Trim();
        if (name.Length == 0)
        {
            context.Log("Give the layout a name.");
            return;
        }

        List<SavedLayout> saved = facility.Layout.saved;
        Undo.RecordObject(facility.Layout, $"{FacilityEdits.UndoPrefix}save layout {name}");
        saved.RemoveAll(s => s.name == name);
        saved.Add(new SavedLayout { name = name, slots = Copies(facility.Layout.slots), shelf = Copies(facility.Layout.shelf) });
        EditorUtility.SetDirty(facility.Layout);
        context.Log($"Saved the layout as {name}.");
        Redraw();
    }

    private void LoadLayout(int index)
    {
        if (!HasFacility) return;
        SavedLayout layout = facility.Layout.saved[index];

        foreach (BaySlot slot in Slots)
            if (slot.bay != null && !layout.slots.Exists(s => s.bay == slot.bay) && !ConfirmLoss(slot.cell)) return;

        FacilityEdits.Record(facility, $"load layout {layout.name}");
        Slots.Clear();
        Slots.AddRange(Copies(layout.slots));
        if (!Application.isPlaying) facility.Layout.shelf = Copies(layout.shelf);
        Commit($"Loaded {layout.name}.");
    }

    private void DeleteLayout(int index)
    {
        if (!HasFacility || Application.isPlaying) return;
        string name = facility.Layout.saved[index].name;
        Undo.RecordObject(facility.Layout, $"{FacilityEdits.UndoPrefix}delete layout {name}");
        facility.Layout.saved.RemoveAt(index);
        EditorUtility.SetDirty(facility.Layout);
        context.Log($"Deleted the saved layout {name}.");
        Redraw();
    }

    private static List<BaySlot> Copies(List<BaySlot> slots)
    {
        var copies = new List<BaySlot>();
        foreach (BaySlot slot in slots) copies.Add(slot.Copy());
        return copies;
    }

    private Bounds SlotBounds(BaySlot slot)
    {
        int cell = facility.Layout.cellSize;
        RectInt cells = slot.Cells;
        Vector3 centre = facility.transform.TransformPoint(new Vector3(cells.center.x * cell, -slot.bay.depth * 0.5f, cells.center.y * cell));
        return new Bounds(centre, new Vector3(cells.width * cell, slot.bay.depth, cells.height * cell));
    }

    private void Jump(BaySlot slot)
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null)
        {
            context.Log("Open a Scene view to jump to a Bay.");
            return;
        }
        view.Frame(SlotBounds(slot), false);
        picked = slot.cell;
        Redraw();
    }

    // Onto the middle of the Bay's south rim, a metre up: the walkway, clear of whatever is inside.
    private void Teleport(BaySlot slot)
    {
        ControllerBrain brain = PlayerBrainAccess.Driven();
        if (brain == null)
        {
            context.Log("No player to teleport.");
            return;
        }

        int cell = facility.Layout.cellSize;
        RectInt cells = slot.Cells;
        Vector3 point = facility.transform.TransformPoint(new Vector3(cells.center.x * cell, 1f, cells.yMin * cell + facility.Layout.rimWidth * 0.5f));
        CharacterMotor motor = brain.GetComponentInChildren<CharacterMotor>();
        if (motor != null) motor.Teleport(point);
        else brain.transform.position = point;
        context.Log($"Teleported to {slot.bay.displayName}.");
    }

    private void RebuildAll()
    {
        if (facility == null) return;
        if (!Application.isPlaying) facility.Build();
        facility.RebuildAll();
        context.Log("Set every Bay up again.");
    }

    // Asked before a Bay leaves the scene in edit mode: scene edits not yet saved to its prefab would be lost.
    private bool ConfirmLoss(Vector2Int cell)
    {
        Bay bay = facility.BayAt(cell);
        if (Application.isPlaying || bay == null || !PrefabUtility.HasPrefabInstanceAnyOverrides(bay.gameObject, false)) return true;

        int choice = EditorUtility.DisplayDialogComplex("Unsaved Bay",
            $"{bay.name} has scene changes that aren't saved to its prefab.", "Save and Continue", "Cancel", "Discard");
        if (choice == 1) return false;
        if (choice == 0) SaveBay(bay);
        return true;
    }

    private void SaveBay(Bay bay)
    {
        if (bay == null || Application.isPlaying || !PrefabUtility.IsPartOfPrefabInstance(bay.gameObject))
        {
            context.Log("Save Bay works on a placed Bay in edit mode.");
            return;
        }
        PrefabUtility.ApplyPrefabInstance(bay.gameObject, InteractionMode.UserAction);
        context.Log($"Saved {bay.name} to its prefab.");
    }

    private void Commit(string message)
    {
        if (facility == null) return;
        FacilityEdits.Commit(facility);
        context.Log(message);
    }
}
