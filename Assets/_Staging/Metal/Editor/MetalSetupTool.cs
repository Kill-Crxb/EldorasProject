using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using CrabSystem;

// Tools → Metal → Set Up Metal Materials
// One Crab/MetalStylised material per metal in the MaterialDatabase (family Metal, not consumable), named after its
// asset: Material_PigIron → Metal_Stylised_PigIron, in _Staging/Metal/Materials. Colours come from the palette below,
// keyed by materialId; a metal with no row gets the steel look and an error, so a new metal or alloy is never missed.
// Palette rows whose id isn't a material (Damascus) are pattern samples and get a material too. Running it again
// resets them to the shader defaults plus the palette, so tweak the palette here rather than on the materials.
//
// Tools → Metal → Place Metal Test Wall
// Makes the materials, then a standing wall grid with one copy of the scene's sample sword (longsword_01) per metal:
// base metals then alloys, each by rarity, then the pattern samples. Each copy keeps the sample's rotation and scale,
// so pose the sample the way the swords should hang; the cell size comes from its bounds. The wall starts 1 m to the
// right of the sample, facing -Z. Each copy gets a GemLook per mesh renderer with a random seed. Colliders and
// rigidbodies are removed: the wall is for looking at.

public static class MetalSetupTool
{
    private const string Folder = "Assets/_Staging/Metal";
    private const string MaterialFolder = Folder + "/Materials";
    private const string FallbackId = "steel";

    private const string SampleName = "longsword_01";
    private const int WallColumns = 6;
    private const float CellGap = 0.1f;

    private enum Pattern { None, Cells, Damascus }

    // tint multiplies the reflection; sky and ground are what it reflects; light is the horizon line, stripes, rim and
    // sky overhead; etch multiplies the pattern; glow is the pattern's HDR glow (black = none).
    private struct MetalPalette
    {
        public string id;
        public string name;
        public Color tint;
        public Color sky;
        public Color ground;
        public Color light;
        public Pattern pattern;
        public Color etch;
        public Color glow;

        public MetalPalette(string id, string name, string tint, string sky, string ground, string light, Pattern pattern = Pattern.None, string etch = "#8C9098", string glow = "#000000")
        {
            this.id = id;
            this.name = name;
            this.tint = Hex(tint);
            this.sky = Hex(sky);
            this.ground = Hex(ground);
            this.light = Hex(light);
            this.pattern = pattern;
            this.etch = Hex(etch);
            this.glow = Hex(glow);
        }
    }

    private static readonly MetalPalette[] Palettes =
    {
        // Base metals
        new MetalPalette("iron", "Iron", "#B8B8BC", "#8C929C", "#2A2B30", "#E6EAF0"),
        new MetalPalette("copper", "Copper", "#F0A07A", "#F4B48C", "#5A2414", "#FFE0CC"),
        new MetalPalette("lead", "Lead", "#8A8E98", "#6E7480", "#24262C", "#B8BCC6"),
        new MetalPalette("tin", "Tin", "#D8DADE", "#B6BCC4", "#3A3C42", "#F4F6F8"),
        new MetalPalette("zinc", "Zinc", "#B4C0CC", "#9AAABA", "#2A3038", "#E8F0F8"),
        new MetalPalette("nickel", "Nickel", "#D6CFC0", "#C2BCAE", "#3A362E", "#F6F2E8"),
        new MetalPalette("bismuth", "Bismuth", "#E0C8E8", "#C49ADC", "#2E2444", "#B8F0FF", Pattern.Cells, "#7A6A9A"),
        new MetalPalette("silver", "Silver", "#FFFFFF", "#D6DCE6", "#4A4E58", "#FFFFFF"),
        new MetalPalette("gold", "Gold", "#FFD27A", "#FFE6A8", "#6A3A0C", "#FFF6D8"),
        new MetalPalette("platinum", "Platinum", "#E4E6EA", "#CCD2DA", "#50545C", "#FFFFFF"),
        new MetalPalette("aluminium", "Aluminium", "#E8ECF0", "#D0D8E2", "#5A606A", "#FFFFFF"),
        new MetalPalette("adamantine", "Adamantine", "#B8F0E0", "#7ED6C8", "#0E2A30", "#E8FFFA", Pattern.Cells, "#4E8C88", "#1A9A88"),

        // Alloys
        new MetalPalette("pig_iron", "PigIron", "#8C8884", "#76726E", "#22201E", "#C8C2BA"),
        new MetalPalette("steel", "Steel", "#FFFFFF", "#A4B0C0", "#22262E", "#FFFFFF"),
        new MetalPalette("bronze", "Bronze", "#D8A860", "#C89A5C", "#3E2A12", "#F6DEB0"),
        new MetalPalette("brass", "Brass", "#F2CC6A", "#F0D890", "#5A400E", "#FFF2C4"),
        new MetalPalette("bismuth_bronze", "BismuthBronze", "#E0A878", "#D49A78", "#3E2018", "#F8DCC8"),
        new MetalPalette("nickel_silver", "NickelSilver", "#E8E4D8", "#D2D0C4", "#46443C", "#FFFFF4"),
        new MetalPalette("billon", "Billon", "#C8B8A8", "#B4A898", "#3C3028", "#EEE4D8"),
        new MetalPalette("sterling_silver", "SterlingSilver", "#FFFFFF", "#E2E8F0", "#505662", "#FFFFFF"),
        new MetalPalette("electrum", "Electrum", "#F4E6A0", "#F2ECC0", "#5C5020", "#FFFCE8"),
        new MetalPalette("rose_gold", "RoseGold", "#F6B8A0", "#F8CCB8", "#6A3428", "#FFF0E8"),
        new MetalPalette("black_bronze", "BlackBronze", "#4A4040", "#5A4E4C", "#120E0E", "#C8A890"),

        // Pattern samples (not materials)
        new MetalPalette("damascus", "Damascus", "#FFFFFF", "#A4B0C0", "#22262E", "#FFFFFF", Pattern.Damascus, "#5E626C"),
    };

    [MenuItem("Tools/Metal/Set Up Metal Materials")]
    public static void SetUp()
    {
        List<Material> materials = MakeMaterials();
        if (materials == null) return;

        AssetDatabase.SaveAssets();
        Debug.Log($"[MetalSetupTool] {materials.Count} metal materials in {MaterialFolder}.");
    }

    [MenuItem("Tools/Metal/Place Metal Test Wall")]
    public static void PlaceTestWall()
    {
        GameObject sample = FindSample();
        if (sample == null)
        {
            Debug.LogError($"[MetalSetupTool] No '{SampleName}' in the open scene.");
            return;
        }

        List<Material> materials = MakeMaterials();
        if (materials == null) return;

        Bounds bounds = WorldBounds(sample);
        Vector3 pivotFromCentre = sample.transform.position - bounds.center;
        float cellWidth = bounds.size.x + CellGap;
        float cellHeight = bounds.size.y + CellGap;

        var root = new GameObject("Metal Test Wall");
        Undo.RegisterCreatedObjectUndo(root, "Place Metal Test Wall");
        root.transform.position = new Vector3(bounds.max.x + 1f, bounds.min.y, bounds.center.z);

        int rows = Mathf.CeilToInt(materials.Count / (float)WallColumns);
        for (int i = 0; i < materials.Count; i++)
        {
            int column = i % WallColumns;
            int row = rows - 1 - i / WallColumns;
            var centre = new Vector3((column + 0.5f) * cellWidth, (row + 0.5f) * cellHeight, 0f);
            PlaceSword(sample, root.transform, materials[i], root.transform.position + centre + pivotFromCentre);
        }

        Selection.activeGameObject = root;
        AssetDatabase.SaveAssets();
    }

    private static GameObject FindSample()
    {
        foreach (Transform candidate in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (candidate.name == SampleName) return candidate.gameObject;
        return null;
    }

    private static Bounds WorldBounds(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(target.transform.position, Vector3.one * 0.5f);

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers)
            bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    // A copy of the sample, kept linked to its model if the sample is a model or prefab instance.
    private static void PlaceSword(GameObject sample, Transform parent, Material material, Vector3 position)
    {
        GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(sample);
        GameObject sword = source != null ? (GameObject)PrefabUtility.InstantiatePrefab(source) : Object.Instantiate(sample);

        sword.name = material.name;
        sword.transform.SetParent(parent, true);
        sword.transform.SetPositionAndRotation(position, sample.transform.rotation);
        sword.transform.localScale = sample.transform.lossyScale;

        foreach (Collider collider in sword.GetComponentsInChildren<Collider>())
            Object.DestroyImmediate(collider);
        foreach (Rigidbody body in sword.GetComponentsInChildren<Rigidbody>())
            Object.DestroyImmediate(body);

        foreach (Renderer renderer in sword.GetComponentsInChildren<Renderer>())
            renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();

        foreach (MeshRenderer renderer in sword.GetComponentsInChildren<MeshRenderer>())
            renderer.gameObject.AddComponent<GemLook>().SetSeed((uint)Random.Range(1, 0xFFFFFF));
    }

    private static List<Material> MakeMaterials()
    {
        Shader shader = Shader.Find("Crab/MetalStylised");
        if (shader == null)
        {
            Debug.LogError("[MetalSetupTool] Crab/MetalStylised not found. Let it compile first.");
            return null;
        }

        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder(Folder, "Materials");

        List<MaterialDefinition> metals = FindMetals();
        var materials = new List<Material>();

        foreach (MaterialDefinition metal in metals)
        {
            MetalPalette palette = PaletteFor(metal);
            string name = metal.name.Replace("Material_", "");
            materials.Add(SaveMaterial(MakeMaterial(shader, palette), $"Metal_Stylised_{name}"));
        }

        foreach (MetalPalette sample in Palettes.Where(p => metals.All(m => m.materialId != p.id)))
            materials.Add(SaveMaterial(MakeMaterial(shader, sample), $"Metal_Stylised_{sample.name}"));

        return materials;
    }

    // Base metals before alloys, each by rarity, so the wall reads as the ledger does.
    private static List<MaterialDefinition> FindMetals()
    {
        return AssetDatabase.FindAssets("t:MaterialDefinition")
            .Select(guid => AssetDatabase.LoadAssetAtPath<MaterialDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(m => m != null && m.family == MaterialFamily.Metal && !m.consumable)
            .OrderBy(m => m.IsAlloy)
            .ThenBy(m => m.rarity)
            .ThenBy(m => m.materialId)
            .ToList();
    }

    private static MetalPalette PaletteFor(MaterialDefinition metal)
    {
        foreach (MetalPalette palette in Palettes)
            if (palette.id == metal.materialId) return palette;

        Debug.LogError($"[MetalSetupTool] No palette row for '{metal.materialId}'; using steel. Add one to MetalSetupTool.", metal);
        return Palettes.First(p => p.id == FallbackId);
    }

    private static Material MakeMaterial(Shader shader, MetalPalette palette)
    {
        var material = new Material(shader);
        material.SetColor("_BaseColor", palette.tint);
        material.SetColor("_SkyColor", palette.sky);
        material.SetColor("_SkyTopColor", palette.light);
        material.SetColor("_GroundColor", palette.ground);
        material.SetColor("_HorizonColor", palette.light);
        material.SetColor("_StripeColor", palette.light);
        material.SetColor("_RimColor", palette.light);
        material.SetColor("_PatternColor", palette.etch);
        material.SetColor("_PatternGlow", palette.glow);

        material.SetFloat("_Pattern", (float)palette.pattern);
        material.EnableKeyword("_PATTERN_" + palette.pattern.ToString().ToUpperInvariant());
        return material;
    }

    private static Material SaveMaterial(Material fresh, string materialName)
    {
        string path = $"{MaterialFolder}/{materialName}.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(fresh, path);
            return fresh;
        }

        existing.shader = fresh.shader;
        existing.CopyPropertiesFromMaterial(fresh);
        existing.shaderKeywords = fresh.shaderKeywords;
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color colour);
        return colour;
    }
}
