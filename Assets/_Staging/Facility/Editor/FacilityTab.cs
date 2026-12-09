using System.Collections.Generic;
using CrabSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

// Dashboard > Play > Facility. Staging: graduates with the Facility.
//
// The open scene's Facility as a map (FacilityMap): click a cell, then Place a Bay there, or Turn or Remove the Bay
// on it. In edit mode changes go to the layout asset (undoable); in play they go to the live Facility's slots, so
// the asset is never written in play. Either way the Facility applies only what changed: other Bays keep their
// contents. Turning or removing a Bay with scene edits not saved to its prefab asks first. A Play tab, so it stays
// open while playing.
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

    private DashboardContext context;
    private Facility facility;
    private FacilityMap map;
    private PopupField<BayDefinition> bayPicker;
    private Label info;
    private VisualElement facilitySettings;
    private VisualElement baySettings;
    private Vector2Int picked;
    private FacilityStarterBuilder.BaySpec draft = new FacilityStarterBuilder.BaySpec
    {
        name = "", tests = "", span = new Vector2Int(2, 2), depth = 6, ramp = true, colour = new Color(0.6f, 0.7f, 0.85f)
    };

    private static readonly string[] LayoutFields =
        { "mapSize", "cellSize", "floorHeight", "rimWidth", "headroom", "wallMaterial", "floorMaterial", "terrainMaterial", "wallLayer" };

    private static readonly string[] BayFields =
        { "displayName", "bayId", "tests", "span", "depth", "ramp", "terrain", "terrainHeight", "colour", "prefab" };

    private List<BaySlot> Slots => Application.isPlaying ? facility.Slots : facility.Layout.slots;

    public VisualElement Build(DashboardContext dashboard)
    {
        context = dashboard;
        var root = new ScrollView();
        root.style.paddingLeft = 8;
        root.style.paddingTop = 8;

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
        bar.Add(new Button(() => Apply("Applied the layout.")) { text = "Apply" });
        bar.Add(new Button(RebuildAll) { text = "Rebuild All" });
        left.Add(bar);

        map = new FacilityMap();
        map.CellClicked += Pick;
        left.Add(map);

        info = new Label();
        info.style.marginTop = 6;
        info.style.maxWidth = 600;
        info.style.whiteSpace = WhiteSpace.Normal;
        left.Add(info);

        facilitySettings = new VisualElement();
        baySettings = new VisualElement();
        right.Add(facilitySettings);
        right.Add(baySettings);

        VisualElement edit = Row();
        bayPicker = new PopupField<BayDefinition>("Bay", Bays(), 0, BayName, BayName);
        bayPicker.style.minWidth = 260;
        edit.Add(bayPicker);
        edit.Add(new Button(Place) { text = "Place" });
        edit.Add(new Button(Turn) { text = "Turn" });
        edit.Add(new Button(Remove) { text = "Remove" });
        left.Add(edit);

        Refresh();
        return root;
    }

    private static VisualElement Row()
    {
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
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

    private void Refresh()
    {
        facility = Object.FindAnyObjectByType<Facility>();
        bayPicker.choices = Bays();
        if (bayPicker.value == null) bayPicker.index = 0;
        Redraw();
        ShowFacilitySettings();
        ShowBaySettings();
    }

    private void Redraw()
    {
        if (facility == null || facility.Layout == null)
        {
            map.Clear();
            info.text = NoFacility;
            return;
        }
        bool empty = SlotAt(picked) < 0;
        RectInt ghost = empty ? new RectInt(picked, draft.span) : default;
        map.Show(facility.Layout.mapSize, Slots, picked, ghost, empty && Fits(ghost, -1));
        info.text = Describe(picked);
    }

    private string Describe(Vector2Int cell)
    {
        int index = SlotAt(cell);
        if (index < 0) return $"{FacilityMap.CellName(cell)}: empty";

        BaySlot slot = Slots[index];
        return $"{FacilityMap.RangeName(slot.Cells)}: {slot.bay.displayName}, {slot.bay.depth} m deep, turned {slot.turns * 90}°. {slot.bay.tests}";
    }

    private void Pick(Vector2Int cell)
    {
        picked = cell;
        Redraw();
        ShowBaySettings();
    }

    private void ShowFacilitySettings()
    {
        facilitySettings.Clear();
        if (facility == null || facility.Layout == null) return;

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
        if (facility == null || facility.Layout == null) return;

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
        if (facility == null || facility.Layout == null) return;

        string problem = DraftProblem();
        if (problem == null && place && !Fits(new RectInt(picked, draft.span), -1))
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

        Record();
        Slots.Add(new BaySlot { bay = bay, cell = picked });
        Apply($"Created {bay.displayName} and placed it at {FacilityMap.CellName(picked)}.");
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

    private int SlotAt(Vector2Int cell)
    {
        for (int i = 0; i < Slots.Count; i++)
            if (Slots[i].bay != null && Slots[i].Cells.Contains(cell)) return i;
        return -1;
    }

    private bool Fits(RectInt cells, int ignore)
    {
        Vector2Int size = facility.Layout.mapSize;
        if (cells.xMin < 0 || cells.yMin < 0 || cells.xMax > size.x || cells.yMax > size.y) return false;

        for (int i = 0; i < Slots.Count; i++)
            if (i != ignore && Slots[i].bay != null && Slots[i].Cells.Overlaps(cells)) return false;
        return true;
    }

    private void Place()
    {
        if (facility == null || bayPicker.value == null) return;

        var slot = new BaySlot { bay = bayPicker.value, cell = picked };
        if (!Fits(slot.Cells, -1))
        {
            context.Log($"{slot.bay.displayName} doesn't fit at {FacilityMap.RangeName(slot.Cells)}: off the map or over another Bay.");
            return;
        }

        Record();
        Slots.Add(slot);
        Apply($"Placed {slot.bay.displayName} at {FacilityMap.RangeName(slot.Cells)}.");
    }

    private void Turn()
    {
        int index = facility == null ? -1 : SlotAt(picked);
        if (index < 0) return;

        BaySlot slot = Slots[index];
        if (slot.bay.terrain)
        {
            context.Log($"{slot.bay.displayName} is a terrain Bay, which can't turn.");
            return;
        }
        if (!ConfirmLoss(picked)) return;

        Record();
        slot.turns = (slot.turns + 1) & 3;
        if (!Fits(slot.Cells, index))
        {
            slot.turns = (slot.turns + 3) & 3;
            context.Log($"{slot.bay.displayName} doesn't fit turned: off the map or over another Bay.");
            return;
        }
        Apply($"Turned {slot.bay.displayName} to {slot.turns * 90}°.");
    }

    private void Remove()
    {
        int index = facility == null ? -1 : SlotAt(picked);
        if (index < 0) return;

        string name = Slots[index].bay.displayName;
        if (!ConfirmLoss(picked)) return;
        Record();
        Slots.RemoveAt(index);
        Apply($"Removed {name}.");
    }

    private void RebuildAll()
    {
        if (facility == null) return;
        if (!Application.isPlaying) facility.Build();
        facility.RebuildAll();
        context.Log("Set every Bay up again.");
    }

    // Asked before a Bay is replaced or removed in edit mode: scene edits not yet saved to its prefab would be lost.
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

    private void Record()
    {
        if (!Application.isPlaying) Undo.RecordObject(facility.Layout, "Edit Facility Layout");
    }

    private void Apply(string message)
    {
        if (facility == null) return;
        if (Application.isPlaying)
        {
            facility.Apply(false);
        }
        else
        {
            EditorUtility.SetDirty(facility.Layout);
            facility.Build();
            EditorSceneManager.MarkSceneDirty(facility.gameObject.scene);
        }
        context.Log(message);
        Redraw();
        ShowBaySettings();
    }
}
