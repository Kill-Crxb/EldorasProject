using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CrabSystem;

// Tools → Crab → Weapons → Set Up Longswords
// Longswords of different makeups on one mesh, through item looks (Metal_Shader.md). The longsword's Blender
// material slots are named by role (Blade, Guard, Handle, Pomel), so every variant shares one prefab and only its
// item's look differs.
//
// Makes, only where missing, so a rerun keeps hand tweaks:
//   the leather materials (a brown spiral and a black cross-wrap), fitted to the handle slot (LeatherWrapTool)
//   the weapon prefab: an empty root with the model under it, like ShortSword. Pose the child to sit in the hand.
//   one item per row of Makeups, copied from the Forest Shortsword (its dice, category and facts), its look filled
//   from the row. An item that already has a look keeps it.
// The leather fit is always redone, since it follows the mesh.
//
// Tools → Crab → Weapons → Place Longswords In Scene
// One copy of the longsword prefab per makeup, standing in a row at the Scene view's focus point under a
// "Longsword Display" object, each wearing its item's look the way an equipped copy would (ItemLook.Apply). A rerun
// replaces the row. For looking at only: no item, pickup or collider logic.

public static class LongswordSetupTool
{
    private const string ModelPath = "Assets/Longsword.fbx";
    private const string LeatherFolder = "Assets/_Staging/Leather/Materials/";
    private const string MetalFolder = "Assets/_Staging/Metal/Materials/Metal_Stylised_";
    private const string WeaponFolder = "Assets/Database/Resources/ItemDatabase/Weapons/Bladed/";
    private const string PrefabPath = WeaponFolder + "Longsword.prefab";
    private const string BaseItemPath = WeaponFolder + "Item_IronSword.asset";
    private const string HandleRole = "handle";
    private const int Wraps = 10;

    private const string BrownSpiral = "Leather_Wrap_Longsword";
    private const string BlackCross = "Leather_Wrap_Longsword_Cross";

    private struct Makeup
    {
        public string asset, id, name, description, blade, guard, pommel, wrap;

        public Makeup(string asset, string id, string name, string description, string blade, string guard, string pommel, string wrap)
        {
            this.asset = asset; this.id = id; this.name = name; this.description = description;
            this.blade = blade; this.guard = guard; this.pommel = pommel; this.wrap = wrap;
        }
    }

    // Metals are Metal_Stylised_<name>; wraps are the leather material names above.
    private static readonly Makeup[] Makeups =
    {
        new Makeup("Item_Longsword", "longsword", "Longsword", "A steel longsword with a leather-wrapped grip.",
            "Steel", "Iron", "Iron", BrownSpiral),
        new Makeup("Item_Longsword_Iron", "longsword_iron", "Iron Longsword", "A plain iron longsword, a soldier's issue.",
            "Iron", "PigIron", "PigIron", BrownSpiral),
        new Makeup("Item_Longsword_Bronze", "longsword_bronze", "Bronze Longsword", "An old-pattern bronze blade with a gilded guard.",
            "Bronze", "Gold", "Gold", BlackCross),
        new Makeup("Item_Longsword_Damascus", "longsword_damascus", "Damascus Longsword", "Folded steel, its layers showing in the blade, set in black bronze.",
            "Damascus", "BlackBronze", "BlackBronze", BlackCross),
    };

    [MenuItem("Tools/Crab/Weapons/Set Up Longswords")]
    private static void SetUp()
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null) { Debug.LogError($"[LongswordSetupTool] No model at {ModelPath}."); return; }

        var wraps = new Dictionary<string, Material>
        {
            { BrownSpiral, Leather(BrownSpiral, false) },
            { BlackCross, Leather(BlackCross, true) },
        };
        foreach (Material wrap in wraps.Values) FitLeather(model, wrap);

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) prefab = BuildPrefab(model);

        int made = 0;
        foreach (Makeup makeup in Makeups)
            made += SetUpItem(makeup, prefab, wraps) ? 1 : 0;

        AssetDatabase.SaveAssets();
        Debug.Log($"[LongswordSetupTool] {made} new longsword item(s); {Makeups.Length} makeups in {WeaponFolder}.");
    }

    private const string DisplayName = "Longsword Display";
    private const float DisplaySpacing = 0.5f;

    [MenuItem("Tools/Crab/Weapons/Place Longswords In Scene")]
    private static void PlaceInScene()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) { Debug.LogError("[LongswordSetupTool] No longsword prefab yet; run Set Up Longswords first."); return; }

        GameObject old = GameObject.Find(DisplayName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        var display = new GameObject(DisplayName);
        Undo.RegisterCreatedObjectUndo(display, "Place longswords");
        SceneView view = SceneView.lastActiveSceneView;
        display.transform.position = view != null ? view.pivot : Vector3.zero;

        for (int i = 0; i < Makeups.Length; i++)
            PlaceOne(Makeups[i], prefab, display.transform, i);

        EditorSceneManager.MarkSceneDirty(display.scene);
        Selection.activeGameObject = display;
    }

    private static void PlaceOne(Makeup makeup, GameObject prefab, Transform display, int index)
    {
        ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(WeaponFolder + makeup.asset + ".asset");
        if (item == null) { Debug.LogError($"[LongswordSetupTool] No {makeup.asset}; run Set Up Longswords first."); return; }

        var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, display);
        copy.name = makeup.name;
        copy.transform.localPosition = Vector3.right * (index * DisplaySpacing);
        ItemLook.Apply(copy, item.look);

        // Materials set from script on a prefab instance are lost on save unless recorded as overrides.
        foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(true))
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
    }

    // A new cross-wrap is two black straps wound opposite ways; an existing material keeps its settings.
    private static Material Leather(string name, bool cross)
    {
        string path = LeatherFolder + name + ".mat";
        bool isNew = AssetDatabase.LoadAssetAtPath<Material>(path) == null;
        Material material = LeatherWrapTool.LoadOrCreate(path);
        if (material == null || !isNew || !cross) return material;

        material.SetFloat("_WrapMode", 1f);
        material.SetFloat("_WrapStarts", 2f);
        material.SetColor("_BaseColor", new Color(0.12f, 0.1f, 0.1f));
        material.SetColor("_HighlightColor", new Color(0.3f, 0.3f, 0.32f));
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void FitLeather(GameObject model, Material leather)
    {
        if (leather == null) return;

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = LeatherWrapTool.MeshOf(renderer);
            if (mesh == null) continue;

            Material[] authored = renderer.sharedMaterials;
            for (int slot = 0; slot < authored.Length && slot < mesh.subMeshCount; slot++)
            {
                if (ItemLook.RoleOf(renderer, slot, authored[slot]) != HandleRole) continue;
                LeatherWrapTool.Fit(leather, mesh, slot, Wraps);
                return;
            }
        }
        Debug.LogError($"[LongswordSetupTool] {ModelPath} has no slot with the role '{HandleRole}'; {leather.name} isn't fitted.", model);
    }

    private static GameObject BuildPrefab(GameObject model)
    {
        var root = new GameObject("Longsword");
        var child = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        child.name = "Model";

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // True when the item was made this run.
    private static bool SetUpItem(Makeup makeup, GameObject prefab, Dictionary<string, Material> wraps)
    {
        string path = WeaponFolder + makeup.asset + ".asset";
        ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
        bool isNew = item == null;
        if (isNew) item = BuildItem(path, makeup, prefab);
        if (item == null) return false;
        if (item.look != null && item.look.Length > 0) return isNew;

        wraps.TryGetValue(makeup.wrap, out Material wrap);
        var look = new List<MaterialRole>
        {
            Role("blade", Metal(makeup.blade)),
            Role("guard", Metal(makeup.guard)),
            Role("pomel", Metal(makeup.pommel)),
            Role(HandleRole, wrap),
        };
        look.RemoveAll(entry => entry.material == null);

        Undo.RecordObject(item, "Fill longsword look");
        item.look = look.ToArray();
        EditorUtility.SetDirty(item);
        return isNew;
    }

    private static ItemDefinition BuildItem(string path, Makeup makeup, GameObject prefab)
    {
        if (!AssetDatabase.CopyAsset(BaseItemPath, path))
        {
            Debug.LogError($"[LongswordSetupTool] Couldn't copy {BaseItemPath} to {path}.");
            return null;
        }

        ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
        item.itemId = makeup.id;
        item.displayName = makeup.name;
        item.description = makeup.description;
        item.worldPrefab = prefab;
        item.equippedPrefab = prefab;
        EditorUtility.SetDirty(item);
        return item;
    }

    private static Material Metal(string name)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MetalFolder + name + ".mat");
        if (material == null) Debug.LogError($"[LongswordSetupTool] No Metal_Stylised_{name}; run Tools → Metal → Set Up Metal Materials.");
        return material;
    }

    private static MaterialRole Role(string role, Material material) => new MaterialRole { role = role, material = material };
}
