using System.Collections.Generic;
using CrabSystem;
using TMPro;
using UnityEditor;
using UnityEngine;

// Tools > Crab > VFX > Build Elemental Bays. One 2x2 Bay per element ("Element Water", "Element Ice", ...), each with
// six signed stands: two projectile takes (front row, caster to dummy), two AOE takes (middle), two buff takes on
// dummies (back). Every stand is an ElementFX looping its timesheet. Re-running rebuilds the stands; textures, meshes
// and materials are made once (tuning kept). Rebuild Elemental Art also regenerates those. New Bays go on the first
// free 2x2 spots of the Zoo layout; then Dashboard > Play > Facility > Apply (or Rebuild All).

public static class ElementBayBuilder
{
    private const string LayoutPath = "Assets/Database/Facility/FacilityLayout_Zoo.asset";
    private const string DummyPath = "Assets/Database/Characters/TargetDummy/training_dummy.fbx";
    private const string DummyMaterialPath = "Assets/Database/Characters/TargetDummy/TargetDummyFT.mat";
    private const string GroupName = "ElementStands";
    private const float SignSize = 2.1f;
    private const float SignWidth = 10f;
    private static readonly Color SignColour = new Color(0.15f, 0.15f, 0.15f);

    private static readonly string[] TakeLabels = { "A", "B" };

    [MenuItem("Tools/Crab/VFX/Build Elemental Bays")]
    public static void Build() => Run(false);

    [MenuItem("Tools/Crab/VFX/Rebuild Elemental Art and Bays")]
    public static void Rebuild() => Run(true);

    private static void Run(bool overwriteArt)
    {
        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[ElementBayBuilder] No FacilityLayout at {LayoutPath}.");
            return;
        }
        if (Shader.Find("Crab/ElementFX") == null)
        {
            Debug.LogError("[ElementBayBuilder] No shader Crab/ElementFX. Check the Console for its compile errors.");
            return;
        }

        ElementArt.Begin(overwriteArt);
        ElementMaterials.Begin(overwriteArt);
        int built = 0, placed = 0;
        MakeArt();

        foreach ((ElementPalette palette, ElementDesigns.Design[] designs) in ElementDesigns.All)
        {
            if (designs.Length == 0) continue;
            BayDefinition bay = BuildBay(palette, designs, layout);
            built++;
            if (Place(bay, layout)) placed++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[ElementBayBuilder] Done: {built} element Bays ({placed} placed). Press Apply (or Rebuild All) in Dashboard > Play > Facility, then Play.");
    }

    // Every generated texture once up front, so a rebuild regenerates the set even where no design uses one yet.
    private static void MakeArt()
    {
        _ = new object[]
        {
            ElementArt.Orb, ElementArt.Puff, ElementArt.Splat, ElementArt.Streak, ElementArt.Shard, ElementArt.Spear, ElementArt.Star,
            ElementArt.Burst, ElementArt.RingTex, ElementArt.Tongue, ElementArt.Leaf, ElementArt.Petal, ElementArt.Snowflake,
            ElementArt.Bubble, ElementArt.BoltSheet, ElementArt.Crack, ElementArt.Rune, ElementArt.BandV, ElementArt.Stripes,
            ElementArt.Blade, ElementArt.Flat, ElementArt.Feather
        };
    }

    private static BayDefinition BuildBay(ElementPalette palette, ElementDesigns.Design[] designs, FacilityLayout layout)
    {
        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = $"Element {palette.name}",
            tests = $"{palette.name} magic: two takes each of a projectile (front), an AOE (middle) and a buff (back), looping. Pick a take per row.",
            span = new Vector2Int(2, 2),
            depth = 3,
            ramp = true,
            colour = Color.Lerp(palette.light, Color.white, 0.35f)
        }, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var group = new GameObject(GroupName).transform;
        group.SetParent(contents, false);
        float floor = layout.floorHeight;

        Sign($"<size=180%><b>{palette.name}</b></size>", group, new Vector3(20f, floor + 2.6f, 1.5f), 14f);
        var counts = new Dictionary<ElementDesigns.Kind, int>();
        foreach (ElementDesigns.Design design in designs)
        {
            counts.TryGetValue(design.kind, out int take);
            counts[design.kind] = take + 1;
            Stand(palette, design, take, group, floor);
        }

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return bay;
    }

    private static void Stand(ElementPalette palette, ElementDesigns.Design design, int take, Transform group, float floor)
    {
        string label = TakeLabels[Mathf.Min(take, TakeLabels.Length - 1)];
        Vector3 at;
        string kind;
        switch (design.kind)
        {
            case ElementDesigns.Kind.Shot:
                at = new Vector3(4f + take * 20f, floor, 8f);
                kind = "Projectile";
                Pedestal(group, at);
                Dummy(group, at + Vector3.right * ElementDesigns.Range, -90f);
                Sign(SignText(label, kind, design), group, new Vector3(at.x + ElementDesigns.Range * 0.5f, floor + 1.2f, 4f), SignWidth);
                break;
            case ElementDesigns.Kind.Blast:
                at = new Vector3(10f + take * 20f, floor, 21f);
                kind = "AOE";
                Sign(SignText(label, kind, design), group, new Vector3(at.x, floor + 1.2f, 15f), SignWidth);
                break;
            default:
                at = new Vector3(10f + take * 20f, floor, 33f);
                kind = "Buff";
                Dummy(group, at, 180f);
                Sign(SignText(label, kind, design), group, new Vector3(at.x, floor + 1.2f, 29f), SignWidth);
                break;
        }

        var fx = new Fx(group, $"{palette.name}_{design.title.Replace(" ", "")}", palette, at);
        design.build(fx);
        fx.Commit();
    }

    private static string SignText(string label, string kind, ElementDesigns.Design design) =>
        $"<b>{kind} {label}  {design.title}</b>\n{design.sign}";

    private static void Pedestal(Transform parent, Vector3 at)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = "Caster";
        Object.DestroyImmediate(block.GetComponent<Collider>());
        block.transform.SetParent(parent, false);
        block.transform.localPosition = at + new Vector3(0f, 0.55f, 0f);
        block.transform.localScale = new Vector3(0.5f, 1.1f, 0.5f);
        var layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout != null && layout.wallMaterial != null) block.GetComponent<MeshRenderer>().sharedMaterial = layout.wallMaterial;
    }

    // The training dummy, with a capsule so drops, shards and sparks hit it.
    private static void Dummy(Transform parent, Vector3 at, float facing)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(DummyPath);
        GameObject dummy = asset != null ? (GameObject)PrefabUtility.InstantiatePrefab(asset, parent) : GameObject.CreatePrimitive(PrimitiveType.Capsule);
        dummy.name = "Dummy";
        dummy.transform.SetParent(parent, false);
        dummy.transform.localPosition = asset != null ? at : at + Vector3.up;
        dummy.transform.localRotation = Quaternion.Euler(0f, facing, 0f);
        Material look = AssetDatabase.LoadAssetAtPath<Material>(DummyMaterialPath);
        if (asset != null && look != null)
            foreach (Renderer renderer in dummy.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = look;
                renderer.sharedMaterials = materials;
            }
        if (asset != null)
        {
            var capsule = dummy.AddComponent<CapsuleCollider>();
            capsule.center = Vector3.up;
            capsule.height = 2f;
            capsule.radius = 0.35f;
        }
    }

    private static void Sign(string text, Transform parent, Vector3 localPosition, float width)
    {
        var sign = new GameObject("Sign").AddComponent<TextMeshPro>();
        sign.transform.SetParent(parent, false);
        sign.transform.localPosition = localPosition;
        sign.rectTransform.sizeDelta = new Vector2(width, 1f);
        sign.fontSize = SignSize;
        sign.color = SignColour;
        sign.alignment = TextAlignmentOptions.Center;
        sign.text = text;
    }

    // On the free spot nearest the layout's aim (FacilityEdits.PlaceFree). Already placed or shelved: left alone.
    private static bool Place(BayDefinition bay, FacilityLayout layout) => FacilityEdits.PlaceFree(bay, layout);
}
