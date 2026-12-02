using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CrabSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

// Dashboard > Play > Enemies. Staging: graduates with WizardTab.
//
// Enemies into the open scene by clicking where they go. The cards are every NPC prefab under Database/Characters (any
// prefab with a PersistentNPCConfigurator; the named NPCs in NPCs/ are left out, they're placed once) and every
// NPCSpawnConfig, grouped by folder. Pick a card, then click in the Scene view: Count enemies land within Radius of the
// click, dropped onto the ground and facing the camera. Shift-click keeps the card picked; Esc or clicking the card
// again drops it. Each enemy takes the next entity id the open scene doesn't use (slime_01, slime_02, ...).
// Edit mode: linked prefab instances, one undo per click, saved with the scene. Play mode: live spawns, gone when play
// stops. A Play tab, so the dashboard doesn't lock it while playing.

public class EnemiesTab : IDashboardTab, IDisposable
{
    public string Title => "Enemies";
    public DashboardGroup Group => DashboardGroup.Play;
    public int Order => 0;

    private class Entry
    {
        public string name;
        public string group;
        public GameObject prefab;
        public NPCSpawnConfig config;
        public Button card;
        public Image image;
    }

    private const string Root = "Assets/Database/Characters";
    private const string NamedFolder = Root + "/NPCs/";
    private const string ConfigGroup = "Spawn configs";
    private const int CardSize = 110;
    private const int PreviewEveryMs = 250;
    private const float GroundProbe = 50f;
    private const float RayLength = 1000f;

    private static readonly Color PickedColour = new Color(0.86f, 0.35f, 0.31f);

    private readonly List<Entry> entries = new List<Entry>();
    private DashboardContext context;
    private Entry picked;
    private string filter = "";
    private int count = 1;
    private float radius = 3f;
    private VisualElement grid;
    private Label status;

    public VisualElement Build(DashboardContext dashboard)
    {
        context = dashboard;
        grid = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
        var scroll = new ScrollView { style = { flexGrow = 1 } };
        scroll.Add(grid);

        var layout = DashboardLayout.Columns(Controls(), scroll, null);
        Load();
        FillGrid();
        layout.schedule.Execute(FillPreviews).Every(PreviewEveryMs);
        SceneView.duringSceneGui += OnSceneGUI;
        return layout;
    }

    public void Dispose()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
    }

    private VisualElement Controls()
    {
        var pane = new VisualElement();
        pane.Add(DashboardLayout.Heading("Place"));

        var countField = new IntegerField("Count") { value = count, isDelayed = true };
        countField.RegisterValueChangedCallback(e => count = Mathf.Max(1, e.newValue));
        pane.Add(countField);

        var radiusField = new FloatField("Radius (m)") { value = radius, isDelayed = true };
        radiusField.RegisterValueChangedCallback(e => radius = Mathf.Max(0f, e.newValue));
        pane.Add(radiusField);

        var search = new ToolbarSearchField { style = { marginTop = 10, width = StyleKeyword.Auto } };
        search.RegisterValueChangedCallback(e => { filter = e.newValue.Trim(); FillGrid(); });
        pane.Add(search);
        pane.Add(new Button(Refresh) { text = "Refresh" });

        status = DashboardLayout.Note("");
        pane.Add(status);
        pane.Add(DashboardLayout.Note("Pick a card, then click in the Scene view. Shift-click keeps placing, Esc stops. In play mode they spawn live and go when play stops."));
        ShowStatus();
        return pane;
    }

    private void Refresh()
    {
        SetPicked(null);
        Load();
        FillGrid();
    }

    private void Load()
    {
        entries.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Root }))
            AddPrefab(AssetDatabase.GUIDToAssetPath(guid));

        foreach (var config in AssetFinder.LoadAll<NPCSpawnConfig>().Where(c => c.IsValid()))
            entries.Add(new Entry { name = config.name, group = ConfigGroup, prefab = config.prefab, config = config });
    }

    private void AddPrefab(string path)
    {
        if (path.StartsWith(NamedFolder)) return;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null || prefab.GetComponentInChildren<PersistentNPCConfigurator>(true) == null) return;

        string group = Path.GetDirectoryName(path).Replace('\\', '/').Substring(Root.Length).TrimStart('/');
        entries.Add(new Entry { name = prefab.name, group = group == "" ? "Characters" : group, prefab = prefab });
    }

    private void FillGrid()
    {
        grid.Clear();
        var shown = entries.Where(e => filter == "" || e.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
        foreach (var group in shown.GroupBy(e => e.group).OrderBy(g => g.Key == ConfigGroup).ThenBy(g => g.Key))
        {
            grid.Add(new Label(group.Key) { style = { width = Length.Percent(100), unityFontStyleAndWeight = FontStyle.Bold, marginTop = 6 } });
            foreach (var entry in group.OrderBy(e => e.name))
                grid.Add(MakeCard(entry));
        }
    }

    private VisualElement MakeCard(Entry entry)
    {
        entry.card = new Button(() => SetPicked(entry == picked ? null : entry)) { style = { width = CardSize, height = CardSize + 22, marginLeft = 3, marginRight = 3, marginTop = 3, marginBottom = 3 } };
        entry.image = new Image { scaleMode = ScaleMode.ScaleToFit, style = { width = CardSize - 8, height = CardSize - 8 } };
        entry.card.Add(entry.image);
        entry.card.Add(new Label(entry.name) { style = { unityTextAlign = TextAnchor.MiddleCenter, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap } });
        Highlight(entry);
        return entry.card;
    }

    // AssetPreview renders in the background, so a card still waiting is asked again next tick. A prefab it can't
    // render gets Unity's mini thumbnail.
    private void FillPreviews()
    {
        foreach (var entry in entries)
        {
            if (entry.image == null || entry.image.image != null) continue;

            var texture = AssetPreview.GetAssetPreview(entry.prefab);
            if (texture == null && !AssetPreview.IsLoadingAssetPreviews()) texture = AssetPreview.GetMiniThumbnail(entry.prefab);
            entry.image.image = texture;
        }
    }

    private void SetPicked(Entry entry)
    {
        var previous = picked;
        picked = entry;
        if (previous != null) Highlight(previous);
        if (picked != null) Highlight(picked);
        ShowStatus();
        SceneView.RepaintAll();
    }

    private void Highlight(Entry entry)
    {
        if (entry.card == null) return;
        CardStyle.Outline(entry.card, entry == picked ? PickedColour : Color.clear, 2f);
    }

    private void ShowStatus()
    {
        if (status == null) return;
        status.text = picked == null ? "Nothing picked." : $"Placing {picked.name}. Click in the Scene view.";
    }

    // While a card is picked the Scene view's clicks are ours, not selection's.
    private void OnSceneGUI(SceneView view)
    {
        if (picked == null) return;

        var e = Event.current;
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
        {
            SetPicked(null);
            e.Use();
            return;
        }

        Vector3 point = Ground(HandleUtility.GUIPointToWorldRay(e.mousePosition));
        if (e.type == EventType.MouseMove) view.Repaint();
        if (e.type == EventType.Repaint) DrawCursor(point);
        if (e.type != EventType.MouseDown || e.button != 0 || e.alt) return;

        PlaceAround(point, view.camera.transform.position);
        if (!e.shift) SetPicked(null);
        e.Use();
    }

    private void DrawCursor(Vector3 point)
    {
        Handles.color = PickedColour;
        Handles.DrawWireDisc(point, Vector3.up, Mathf.Max(radius, 0.5f));
        Handles.Label(point + Vector3.up, count > 1 ? $"{picked.name} x{count}" : picked.name);
    }

    // The first collider the ray meets, or the y = 0 plane when there's none.
    private static Vector3 Ground(Ray ray)
    {
        if (Physics.Raycast(ray, out var hit, RayLength, ~0, QueryTriggerInteraction.Ignore)) return hit.point;

        new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance);
        return ray.GetPoint(distance);
    }

    private void PlaceAround(Vector3 centre, Vector3 cameraPosition)
    {
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        var taken = EntityIdsInScene();

        for (int i = 0; i < count; i++)
        {
            Vector2 offset = count == 1 ? Vector2.zero : UnityEngine.Random.insideUnitCircle * radius;
            Vector3 point = Ground(new Ray(centre + new Vector3(offset.x, GroundProbe, offset.y), Vector3.down));
            Place(point, Facing(point, cameraPosition), NextId(taken));
        }

        Undo.CollapseUndoOperations(undoGroup);
        Undo.SetCurrentGroupName($"Place {picked.name}");
        context.Log($"Enemies: placed {count} x {picked.name}{(Application.isPlaying ? " (live)" : "")}.");
    }

    private static Quaternion Facing(Vector3 point, Vector3 cameraPosition)
    {
        Vector3 toCamera = cameraPosition - point;
        toCamera.y = 0f;
        return toCamera.sqrMagnitude < 0.01f ? Quaternion.identity : Quaternion.LookRotation(toCamera);
    }

    // The configurator is set before its Start runs, so a live spawn configures with the new id too.
    private void Place(Vector3 position, Quaternion rotation, string entityId)
    {
        var instance = Application.isPlaying
            ? UnityEngine.Object.Instantiate(picked.prefab, position, rotation)
            : (GameObject)PrefabUtility.InstantiatePrefab(picked.prefab);
        instance.transform.SetPositionAndRotation(position, rotation);
        instance.name = $"{picked.name} ({entityId})";

        var configurator = instance.GetComponentInChildren<PersistentNPCConfigurator>(true) ?? instance.AddComponent<PersistentNPCConfigurator>();
        var form = new SerializedObject(configurator);
        form.FindProperty("entityId").stringValue = entityId;
        if (picked.config != null) UseConfig(form, picked.config);
        form.ApplyModifiedPropertiesWithoutUndo();

        if (Application.isPlaying) return;
        Undo.RegisterCreatedObjectUndo(instance, "Place enemy");
        EditorSceneManager.MarkSceneDirty(instance.scene);
    }

    // A spawn config's prefab (Base_NPC) carries no archetype, so the configurator takes the config's.
    private static void UseConfig(SerializedObject form, NPCSpawnConfig config)
    {
        form.FindProperty("archetype").objectReferenceValue = config.archetype;
        form.FindProperty("level").intValue = config.spawnLevel > 0 ? config.spawnLevel : config.archetype.baseLevel;
    }

    private static HashSet<string> EntityIdsInScene()
    {
        var ids = new HashSet<string>();
        foreach (var configurator in UnityEngine.Object.FindObjectsByType<PersistentNPCConfigurator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            ids.Add(EntityId(configurator));

        return ids;
    }

    // slime_01 -> the first slime_NN the scene doesn't use.
    private string NextId(HashSet<string> taken)
    {
        string stem = Regex.Replace(BaseId(), @"_\d+$", "");
        int n = 1;
        while (taken.Contains($"{stem}_{n:00}")) n++;

        string id = $"{stem}_{n:00}";
        taken.Add(id);
        return id;
    }

    private string BaseId()
    {
        string id = picked.config != null ? picked.config.spawnConfigId : EntityId(picked.prefab.GetComponentInChildren<PersistentNPCConfigurator>(true));
        return string.IsNullOrEmpty(id) ? picked.name.ToLower().Replace(' ', '_') : id;
    }

    private static string EntityId(PersistentNPCConfigurator configurator)
    {
        return new SerializedObject(configurator).FindProperty("entityId").stringValue;
    }
}
