using System;
using System.Collections.Generic;
using System.Linq;
using CrabSystem;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

// Database > Items, under the item's inspector: the pieces its look shows on a model, and how the creation sliders shape
// them. Each slider step lists the shape keys it pushes on the piece, beside what it pushes on the body. A piece made for
// some steps (a variant) lists the steps it shows on. Edits go straight to the model prefab's ModelAppearance, with undo;
// Match body redoes what Item Setup wrote (the body's keys copied by name). Preview puts the stage on chosen slider steps.
// Staging: graduates with DatabaseTab.

public class PieceShapes
{
    private class Piece
    {
        public SkinnedMeshRenderer renderer;
        public int variant = -1;
    }

    private const float StepWidth = 40f;
    private const float WeightWidth = 50f;
    private const float AddedWeight = 100f;

    private static readonly Color WarningColour = new Color(0.95f, 0.7f, 0.3f);
    private static readonly Color HintColour = new Color(0.6f, 0.6f, 0.6f);

    public VisualElement Element { get; } = new VisualElement();
    public ItemDefinition Item { get; private set; }
    public GameObject Model { get; private set; }
    public List<AppearanceChoice> Looks { get; } = new List<AppearanceChoice>();

    private readonly Action changed;
    private readonly HashSet<string> open = new HashSet<string>();
    private List<GameObject> wearers = new List<GameObject>();
    private SerializedObject appearance;
    private SerializedProperty groups;
    private SkinnedMeshRenderer body;

    public PieceShapes(Action changed)
    {
        this.changed = changed;
    }

    // Models are the ones carrying the item's look group; the first is shown until another is picked.
    public void Show(ItemDefinition item, List<GameObject> models)
    {
        Item = item;
        wearers = models;
        Model = models.FirstOrDefault();
        Looks.Clear();
        Rebuild();
    }

    private void Rebuild()
    {
        Element.Clear();
        if (Item == null || Model == null || string.IsNullOrEmpty(Item.appearanceGroup)) return;

        appearance = new SerializedObject(Model.GetComponent<ModelAppearance>());
        groups = appearance.FindProperty("groups");
        body = Model.GetComponentInChildren<SkinnedMeshRenderer>(true);

        Element.Add(DashboardLayout.Heading("Pieces"));
        Element.Add(ModelPicker());
        Element.Add(PreviewSteps());

        var option = Find(Find(groups, "groupId", Item.appearanceGroup)?.FindPropertyRelative("options"), "optionId", Item.appearanceOption);
        if (option == null)
        {
            Element.Add(Hint($"{Model.name} has no {Item.appearanceOption} in {Item.appearanceGroup}.", WarningColour));
            return;
        }

        foreach (var piece in Pieces(option))
            Element.Add(PieceView(piece, option));
    }

    // ── Model and preview ─────────────────────────────────────────────────────

    private VisualElement ModelPicker()
    {
        var picker = new PopupField<GameObject>("Model", wearers, Model, m => m.name, m => m.name);
        picker.RegisterValueChangedCallback(PickModel);
        return picker;
    }

    private void PickModel(ChangeEvent<GameObject> e)
    {
        Model = e.newValue;
        Looks.Clear();
        Rebuild();
        changed();
    }

    private VisualElement PreviewSteps()
    {
        var fold = Fold("Preview steps", "preview");
        foreach (var group in Sliders())
        {
            string groupId = group.FindPropertyRelative("groupId").stringValue;
            var steps = OptionIds(group);
            string picked = Looks.Where(l => l.groupId == groupId).Select(l => l.optionId).FirstOrDefault() ?? steps.FirstOrDefault();
            var pick = new PopupField<string>(DisplayName(group), steps, picked);
            pick.RegisterValueChangedCallback(e => Preview(groupId, e.newValue));
            fold.Add(pick);
        }

        return fold;
    }

    private void Preview(string groupId, string step)
    {
        Looks.RemoveAll(l => l.groupId == groupId);
        Looks.Add(new AppearanceChoice { groupId = groupId, optionId = step });
        changed();
    }

    // ── Pieces ────────────────────────────────────────────────────────────────

    private static List<Piece> Pieces(SerializedProperty option)
    {
        var pieces = new List<Piece>();
        AddPieces(pieces, option.FindPropertyRelative("show"), -1);

        var variants = option.FindPropertyRelative("variants");
        for (int v = 0; v < variants.arraySize; v++)
            AddPieces(pieces, variants.GetArrayElementAtIndex(v).FindPropertyRelative("show"), v);

        return pieces;
    }

    private static void AddPieces(List<Piece> pieces, SerializedProperty shown, int variant)
    {
        for (int i = 0; i < shown.arraySize; i++)
        {
            var shownObject = shown.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
            if (shownObject == null) continue;

            foreach (var renderer in shownObject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                pieces.Add(new Piece { renderer = renderer, variant = variant });
        }
    }

    private VisualElement PieceView(Piece piece, SerializedProperty option)
    {
        var view = Fold(piece.renderer.name, piece.renderer.name);
        var mesh = piece.renderer.sharedMesh;
        if (mesh == null)
        {
            view.Add(Hint("No mesh.", WarningColour));
            return view;
        }

        view.Add(ShownOn(piece, option));
        var keys = Keys(mesh);
        if (keys.Count == 0)
        {
            view.Add(Hint("No shape keys on this mesh, so it won't follow the sliders.", WarningColour));
            return view;
        }

        AddWarnings(view, piece.renderer, keys);
        view.Add(new Button(() => MatchBody(piece.renderer)) { text = "Match body" });
        foreach (var group in Sliders())
            view.Add(SliderView(group, piece.renderer, keys));

        return view;
    }

    private VisualElement ShownOn(Piece piece, SerializedProperty option)
    {
        if (piece.variant < 0) return Hint("Shown on every step.", HintColour);

        var variant = option.FindPropertyRelative("variants").GetArrayElementAtIndex(piece.variant);
        string groupId = variant.FindPropertyRelative("groupId").stringValue;
        var group = Find(groups, "groupId", groupId);
        if (group == null) return Hint($"Fits {groupId}, which {Model.name} doesn't have.", WarningColour);

        var steps = variant.FindPropertyRelative("optionIds");
        var row = Row();
        row.Add(new Label($"Shown on {DisplayName(group)}:"));
        foreach (string step in OptionIds(group))
        {
            var toggle = new Toggle { text = step, value = IndexOf(steps, step) >= 0 };
            toggle.RegisterValueChangedCallback(e => SetStep(steps, step, e.newValue));
            row.Add(toggle);
        }

        return row;
    }

    // Keys the body's sliders push that the piece lacks clip through it; keys no slider drives never move.
    private void AddWarnings(VisualElement view, SkinnedMeshRenderer renderer, List<string> keys)
    {
        var missing = SliderKeys(body).Where(k => !keys.Contains(k)).ToList();
        var driven = SliderKeys(renderer);
        var unused = keys.Where(k => !driven.Contains(k)).ToList();

        if (missing.Count > 0) view.Add(Hint($"Missing the body's keys: {string.Join(", ", missing)}", WarningColour));
        if (unused.Count > 0) view.Add(Hint($"Keys no slider drives: {string.Join(", ", unused)}", HintColour));
    }

    private VisualElement SliderView(SerializedProperty group, SkinnedMeshRenderer renderer, List<string> keys)
    {
        var view = Fold(DisplayName(group), renderer.name + "/" + group.FindPropertyRelative("groupId").stringValue);
        var options = group.FindPropertyRelative("options");
        for (int o = 0; o < options.arraySize; o++)
            view.Add(StepRow(options.GetArrayElementAtIndex(o), renderer, keys));

        return view;
    }

    private VisualElement StepRow(SerializedProperty option, SkinnedMeshRenderer renderer, List<string> keys)
    {
        var row = Row();
        row.style.alignItems = Align.FlexStart;
        row.Add(new Label(option.FindPropertyRelative("optionId").stringValue) { style = { width = StepWidth } });

        var entries = new VisualElement { style = { flexGrow = 1 } };
        var shapes = option.FindPropertyRelative("shapes");
        entries.Add(Hint("Body: " + BodyShapes(shapes), HintColour));
        for (int i = 0; i < shapes.arraySize; i++)
            if (Renderer(shapes.GetArrayElementAtIndex(i)) == renderer) entries.Add(EntryRow(shapes, i, keys));

        entries.Add(new Button(() => AddEntry(shapes, renderer, keys)) { text = "+", style = { alignSelf = Align.FlexStart } });
        row.Add(entries);
        return row;
    }

    private VisualElement EntryRow(SerializedProperty shapes, int index, List<string> keys)
    {
        var entry = shapes.GetArrayElementAtIndex(index);
        var shape = entry.FindPropertyRelative("shape");
        var weight = entry.FindPropertyRelative("weight");
        bool known = keys.Contains(shape.stringValue);

        var key = new PopupField<string>(known ? keys : keys.Append(shape.stringValue).ToList(), shape.stringValue) { style = { flexGrow = 1 } };
        if (!known) key.style.color = WarningColour;
        key.RegisterValueChangedCallback(e => SetKey(shape, e.newValue));

        var amount = new FloatField { value = weight.floatValue, isDelayed = true, style = { width = WeightWidth } };
        amount.RegisterValueChangedCallback(e => SetWeight(weight, e.newValue));

        var row = Row();
        row.Add(key);
        row.Add(amount);
        row.Add(new Button(() => RemoveEntry(shapes, index)) { text = "×" });
        return row;
    }

    // ── Edits ─────────────────────────────────────────────────────────────────

    private void SetStep(SerializedProperty steps, string step, bool on)
    {
        int index = IndexOf(steps, step);
        if (on && index < 0)
        {
            steps.arraySize++;
            steps.GetArrayElementAtIndex(steps.arraySize - 1).stringValue = step;
        }

        if (!on && index >= 0) steps.DeleteArrayElementAtIndex(index);
        Save();
    }

    private void SetKey(SerializedProperty shape, string key)
    {
        shape.stringValue = key;
        Save();
        Rebuild();
    }

    private void SetWeight(SerializedProperty weight, float value)
    {
        weight.floatValue = value;
        Save();
    }

    // The first of the piece's keys this step doesn't push on it yet.
    private void AddEntry(SerializedProperty shapes, SkinnedMeshRenderer renderer, List<string> keys)
    {
        var used = new List<string>();
        for (int i = 0; i < shapes.arraySize; i++)
            if (Renderer(shapes.GetArrayElementAtIndex(i)) == renderer) used.Add(shapes.GetArrayElementAtIndex(i).FindPropertyRelative("shape").stringValue);

        shapes.arraySize++;
        var added = shapes.GetArrayElementAtIndex(shapes.arraySize - 1);
        added.FindPropertyRelative("renderer").objectReferenceValue = renderer;
        added.FindPropertyRelative("shape").stringValue = keys.FirstOrDefault(k => !used.Contains(k)) ?? keys[0];
        added.FindPropertyRelative("weight").floatValue = AddedWeight;
        Save();
        Rebuild();
    }

    private void RemoveEntry(SerializedProperty shapes, int index)
    {
        shapes.DeleteArrayElementAtIndex(index);
        Save();
        Rebuild();
    }

    // Drops the piece's slider entries, then copies the body's keys onto it by name, as Item Setup does.
    private void MatchBody(SkinnedMeshRenderer renderer)
    {
        foreach (var group in Sliders())
        {
            var options = group.FindPropertyRelative("options");
            for (int o = 0; o < options.arraySize; o++)
                RemoveRenderer(options.GetArrayElementAtIndex(o).FindPropertyRelative("shapes"), renderer);
        }

        ClothingSetup.FollowBodyShapes(groups, new List<SkinnedMeshRenderer> { renderer });
        Save();
        Rebuild();
    }

    private static void RemoveRenderer(SerializedProperty shapes, SkinnedMeshRenderer renderer)
    {
        for (int i = shapes.arraySize - 1; i >= 0; i--)
            if (Renderer(shapes.GetArrayElementAtIndex(i)) == renderer) shapes.DeleteArrayElementAtIndex(i);
    }

    private void Save()
    {
        appearance.ApplyModifiedProperties();
        AssetDatabase.SaveAssetIfDirty(Model);
        changed();
    }

    // ── Lookups ───────────────────────────────────────────────────────────────

    private List<SerializedProperty> Sliders()
    {
        var sliders = new List<SerializedProperty>();
        for (int g = 0; g < groups.arraySize; g++)
        {
            var group = groups.GetArrayElementAtIndex(g);
            if (group.FindPropertyRelative("chosenAtCreation").boolValue && group.FindPropertyRelative("slider").boolValue) sliders.Add(group);
        }

        return sliders;
    }

    // Every key the sliders push on a renderer.
    private List<string> SliderKeys(SkinnedMeshRenderer renderer)
    {
        var keys = new List<string>();
        foreach (var group in Sliders())
        {
            var options = group.FindPropertyRelative("options");
            for (int o = 0; o < options.arraySize; o++)
                AddKeys(keys, options.GetArrayElementAtIndex(o).FindPropertyRelative("shapes"), renderer);
        }

        return keys;
    }

    private static void AddKeys(List<string> keys, SerializedProperty shapes, SkinnedMeshRenderer renderer)
    {
        for (int i = 0; i < shapes.arraySize; i++)
        {
            var entry = shapes.GetArrayElementAtIndex(i);
            string shape = entry.FindPropertyRelative("shape").stringValue;
            if (Renderer(entry) == renderer && !keys.Contains(shape)) keys.Add(shape);
        }
    }

    private string BodyShapes(SerializedProperty shapes)
    {
        var pushed = new List<string>();
        for (int i = 0; i < shapes.arraySize; i++)
        {
            var entry = shapes.GetArrayElementAtIndex(i);
            if (Renderer(entry) == body) pushed.Add($"{entry.FindPropertyRelative("shape").stringValue} {entry.FindPropertyRelative("weight").floatValue:0.#}");
        }

        return pushed.Count == 0 ? "nothing" : string.Join(", ", pushed);
    }

    private static List<string> Keys(Mesh mesh)
    {
        var keys = new List<string>();
        for (int i = 0; i < mesh.blendShapeCount; i++)
            keys.Add(mesh.GetBlendShapeName(i));

        return keys;
    }

    private static List<string> OptionIds(SerializedProperty group)
    {
        var ids = new List<string>();
        var options = group.FindPropertyRelative("options");
        for (int o = 0; o < options.arraySize; o++)
            ids.Add(options.GetArrayElementAtIndex(o).FindPropertyRelative("optionId").stringValue);

        return ids;
    }

    private static SkinnedMeshRenderer Renderer(SerializedProperty entry)
    {
        return entry.FindPropertyRelative("renderer").objectReferenceValue as SkinnedMeshRenderer;
    }

    private static string DisplayName(SerializedProperty group)
    {
        return group.FindPropertyRelative("displayName").stringValue;
    }

    private static SerializedProperty Find(SerializedProperty array, string idField, string id)
    {
        if (array == null) return null;

        for (int i = 0; i < array.arraySize; i++)
            if (array.GetArrayElementAtIndex(i).FindPropertyRelative(idField).stringValue == id) return array.GetArrayElementAtIndex(i);

        return null;
    }

    private static int IndexOf(SerializedProperty strings, string value)
    {
        for (int i = 0; i < strings.arraySize; i++)
            if (strings.GetArrayElementAtIndex(i).stringValue == value) return i;

        return -1;
    }

    // ── Layout ────────────────────────────────────────────────────────────────

    // Foldouts stay as they were across rebuilds. Child toggles send the same change event, so only the foldout's own counts.
    private Foldout Fold(string text, string key)
    {
        var fold = new Foldout { text = text, value = open.Contains(key) };
        fold.RegisterValueChangedCallback(e => Remember(e, fold, key));
        return fold;
    }

    private void Remember(ChangeEvent<bool> e, Foldout fold, string key)
    {
        if (e.target != fold) return;

        if (e.newValue) open.Add(key);
        else open.Remove(key);
    }

    private static VisualElement Row()
    {
        return new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
    }

    private static Label Hint(string text, Color colour)
    {
        return new Label(text) { style = { color = colour, whiteSpace = WhiteSpace.Normal } };
    }
}
