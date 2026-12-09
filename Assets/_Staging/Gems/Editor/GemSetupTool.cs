using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using CrabSystem;

// Tools → Gems → Set Up Gem Looks
// 1. Makes two Crab/Gem materials per gem type in _Staging/Gems/Materials: Gem_<Type>_Back (far wall, queue 2998,
//    writes depth and stencil 64) and Gem_<Type> (near facets, queue 3000). Plus the two shared inside materials on
//    Crab/GemInterior (queue 2999): Gem_Inside_Cloud and Gem_Inside_Cracks. Running it again resets every one to the
//    shader defaults plus the palette below, so tweak the palette here rather than on the materials while in staging.
// 2. Every Gem_* renderer in the open scene gets [back, front] (one mesh drawn twice, back first): Gem_Ruby → Ruby and
//    so on; meshes not named after a type (cuts, rough, crystals) take the types in turn. Each gets a GemLook with a
//    random seed (kept if it has one). Clouding and cracks are parked for now: every gem is set clear with no inside
//    (the inside materials are still made; see AssignMaterials to bring them back).
// 3. The gem meshes' importer is set to flat normals (Calculate, smoothing angle 0): one tone per facet.
// 4. Every item tagged "gem" is set to stack size 1.
// Bakes the gem noise first if it isn't there. Skips gems already on Crab/GemStylised.
//
// Tools → Gems → Apply Stylised Look (Gemstones (1))
// The ported crystal look (Crab/GemStylised) on every Gem_* renderer under "Gemstones (1)" in Arena O6, or under the
// selected object if that isn't found. One Gem_Stylised_<Type> material per type from the palette below, the same
// type mapping as above, a GemLook seed kept or rolled, and the Crab/Gem inside switched off. Edge lines
// (Crab/GemEdges, Gem_Stylised_Edges_<Type>) on each gem, with Read/Write switched on for the models they're built from.

public static class GemSetupTool
{
    private const string MaterialFolder = "Assets/_Staging/Gems/Materials";

    // One row per gem type. deep / mid / light are the Crab/Gem facet colours. The rest is the Crab/GemStylised look
    // (the ported crystal, blue by design, hue about 0.62): hue shift to the type's colour, saturation, cell-line
    // scale, and how see-through it gets at its clearest.
    private struct GemPalette
    {
        public string name;
        public Color deep;
        public Color mid;
        public Color light;
        public float hueShift;
        public float saturation;
        public float lineScale;
        public float clearMax;

        public GemPalette(string name, string deep, string mid, string light, float hueShift, float saturation, float lineScale, float clearMax)
        {
            this.name = name;
            this.deep = Hex(deep);
            this.mid = Hex(mid);
            this.light = Hex(light);
            this.hueShift = hueShift;
            this.saturation = saturation;
            this.lineScale = lineScale;
            this.clearMax = clearMax;
        }
    }

    private static readonly GemPalette[] Palettes =
    {
        new GemPalette("Ruby", "#5A0718", "#D4143A", "#FF7A92", 0.35f, 1.1f, 2.5f, 0.6f),
        new GemPalette("Sapphire", "#0B1A66", "#2458E0", "#8CB8FF", 0f, 1f, 2.5f, 0.77f),
        new GemPalette("Emerald", "#064A28", "#14B060", "#7CF0AE", 0.76f, 1f, 3.5f, 0.55f),
        new GemPalette("Diamond", "#7C8CA8", "#D8E6F6", "#FFFFFF", 0f, 0.12f, 2f, 0.9f),
        new GemPalette("Amethyst", "#33105A", "#8A44D8", "#DAB0FF", 0.15f, 1f, 2.5f, 0.7f),
        new GemPalette("Aquamarine", "#0E5866", "#36C4D6", "#C2F8FC", 0.9f, 0.8f, 2f, 0.85f),
        new GemPalette("Citrine", "#6E3A06", "#F0A020", "#FFE896", 0.5f, 1f, 3f, 0.75f),
        new GemPalette("Topaz", "#5E2408", "#E8702E", "#FFC690", 0.45f, 1f, 3f, 0.7f),
    };

    private const int BackQueue = 2998;
    private const int InsideQueue = 2999;
    private const int FrontQueue = 3000;
    private const int StencilBit = 64;

    private struct GemMaterials
    {
        public Material back;
        public Material front;
    }

    [MenuItem("Tools/Gems/Set Up Gem Looks")]
    public static void SetUp()
    {
        Shader gemShader = Shader.Find("Crab/Gem");
        Shader insideShader = Shader.Find("Crab/GemInterior");
        if (gemShader == null || insideShader == null)
        {
            Debug.LogError("[GemSetupTool] Crab/Gem or Crab/GemInterior not found. Let them compile first.");
            return;
        }

        Texture3D noise = AssetDatabase.LoadAssetAtPath<Texture3D>(GemNoiseBaker.AssetPath);
        if (noise == null) noise = GemNoiseBaker.Bake();

        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/_Staging/Gems", "Materials");

        Dictionary<string, GemMaterials> materials = MakeGemMaterials(gemShader);
        Material cloud = MakeInsideMaterial(insideShader, noise, "Gem_Inside_Cloud", false);
        Material cracks = MakeInsideMaterial(insideShader, noise, "Gem_Inside_Cracks", true);

        List<MeshRenderer> gems = FindGemRenderers();
        int meshes = FlattenNormals(gems);
        AssignMaterials(gems, materials, cloud, cracks);
        int items = UnstackGemItems();

        AssetDatabase.SaveAssets();
        Debug.Log($"[GemSetupTool] {materials.Count} gem types, {gems.Count} gem renderers, {meshes} model files set to flat normals, {items} gem items set to stack 1.");
    }

    private static Dictionary<string, GemMaterials> MakeGemMaterials(Shader shader)
    {
        var result = new Dictionary<string, GemMaterials>();
        foreach (GemPalette palette in Palettes)
        {
            var back = new Material(shader);
            SetPalette(back, palette);
            back.SetFloat("_BackFace", 1f);
            back.SetFloat("_Opacity", 0.85f);
            back.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Front);
            back.SetFloat("_ZWrite", 1f);
            back.SetFloat("_StencilRef", StencilBit);
            back.SetFloat("_StencilPass", (float)UnityEngine.Rendering.StencilOp.Replace);
            back.SetShaderPassEnabled("ShadowCaster", false);
            back.renderQueue = BackQueue;

            var front = new Material(shader);
            SetPalette(front, palette);
            front.renderQueue = FrontQueue;

            result[palette.name] = new GemMaterials
            {
                back = SaveMaterial(back, $"Gem_{palette.name}_Back"),
                front = SaveMaterial(front, $"Gem_{palette.name}"),
            };
        }
        return result;
    }

    private static Material MakeInsideMaterial(Shader shader, Texture3D noise, string materialName, bool cracks)
    {
        var material = new Material(shader);
        material.SetTexture("_GemNoise", noise);
        material.SetFloat("_Cracks", cracks ? 1f : 0f);
        if (cracks) material.EnableKeyword("_GEM_CRACKS");
        material.renderQueue = InsideQueue;
        return SaveMaterial(material, materialName);
    }

    private static void SetPalette(Material material, GemPalette palette)
    {
        material.SetColor("_DeepColor", palette.deep);
        material.SetColor("_MidColor", palette.mid);
        material.SetColor("_LightColor", palette.light);
    }

    // New asset, or the existing one reset to this material (keeps its GUID, so scene references hold).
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
        existing.renderQueue = fresh.renderQueue;
        existing.SetShaderPassEnabled("ShadowCaster", fresh.GetShaderPassEnabled("ShadowCaster"));
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static List<MeshRenderer> FindGemRenderers()
    {
        return Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(r => r.gameObject.name.StartsWith("Gem_"))
            .Where(r => !IsStylised(r))
            .OrderBy(r => r.gameObject.name)
            .ToList();
    }

    private static bool IsStylised(MeshRenderer renderer)
    {
        Material material = renderer.sharedMaterial;
        return material != null && material.shader != null && material.shader.name == "Crab/GemStylised";
    }

    private static int FlattenNormals(List<MeshRenderer> gems)
    {
        var done = new HashSet<string>();
        foreach (MeshRenderer renderer in gems)
        {
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;

            string path = AssetDatabase.GetAssetPath(filter.sharedMesh);
            if (!done.Add(path)) continue;

            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) continue;
            if (importer.importNormals == ModelImporterNormals.Calculate && importer.normalSmoothingAngle == 0f) continue;

            importer.importNormals = ModelImporterNormals.Calculate;
            importer.normalSmoothingAngle = 0f;
            importer.SaveAndReimport();
        }
        return done.Count;
    }

    private static void AssignMaterials(List<MeshRenderer> gems, Dictionary<string, GemMaterials> materials, Material cloud, Material cracks)
    {
        int next = 0;
        foreach (MeshRenderer renderer in gems)
        {
            string gemType = NamedType(renderer.gameObject.name);
            if (gemType == null)
            {
                gemType = Palettes[next % Palettes.Length].name;
                next++;
            }

            // One submesh, two materials: Unity draws the last submesh once per extra material,
            // back first (queue 2998), front last (queue 3000).
            Undo.RecordObject(renderer, "Set Up Gem Looks");
            GemMaterials pair = materials[gemType];
            renderer.sharedMaterials = new[] { pair.back, pair.front };

            GemLook look = renderer.GetComponent<GemLook>();
            if (look == null) look = Undo.AddComponent<GemLook>(renderer.gameObject);
            if (look.Seed == 0u) look.SetSeed((uint)Random.Range(1, 0xFFFFFF));
            // Clouding and cracks are parked while the stylised look is worked on: every gem is clear and has no inside.
            // To bring them back: look.SetInsideMaterials(cloud, cracks); RollQuality(look);
            look.SetInsideMaterials(null, null);
            look.SetQuality(0, 0);
            EditorUtility.SetDirty(look);
        }
    }

    // A quarter each: clear, cloudy, cracked, cloudy and cracked.
    private static void RollQuality(GemLook look)
    {
        int roll = Random.Range(0, 4);
        int cloudiness = roll == 1 || roll == 3 ? Random.Range(5, 16) : 0;
        int cracks = roll == 2 || roll == 3 ? Random.Range(1, 4) : 0;
        look.SetQuality(cloudiness, cracks);
    }

    private static string NamedType(string objectName)
    {
        foreach (GemPalette palette in Palettes)
        {
            if (objectName == "Gem_" + palette.name) return palette.name;
        }
        return null;
    }

    [MenuItem("Tools/Gems/Apply Stylised Look (Gemstones (1))")]
    public static void ApplyStylisedLook()
    {
        Shader shader = Shader.Find("Crab/GemStylised");
        Shader edgeShader = Shader.Find("Crab/GemEdges");
        if (shader == null || edgeShader == null)
        {
            Debug.LogError("[GemSetupTool] Crab/GemStylised or Crab/GemEdges not found. Let them compile first.");
            return;
        }

        Transform root = FindStylisedRoot();
        if (root == null)
        {
            Debug.LogError("[GemSetupTool] No \"Gemstones (1)\" under Arena O6 in the open scene, and nothing selected.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/_Staging/Gems", "Materials");

        var materials = new Dictionary<string, Material>();
        var edgeMaterials = new Dictionary<string, Material>();
        foreach (GemPalette palette in Palettes)
        {
            materials[palette.name] = MakeStylisedMaterial(shader, palette);
            edgeMaterials[palette.name] = MakeEdgeMaterial(edgeShader, palette);
        }

        List<MeshRenderer> gems = root.GetComponentsInChildren<MeshRenderer>(true)
            .Where(r => r.gameObject.name.StartsWith("Gem_"))
            .OrderBy(r => r.gameObject.name)
            .ToList();
        MakeReadable(gems);

        int next = 0;
        foreach (MeshRenderer renderer in gems)
        {
            string gemType = NamedType(renderer.gameObject.name);
            if (gemType == null)
            {
                gemType = Palettes[next % Palettes.Length].name;
                next++;
            }

            Undo.RecordObject(renderer, "Apply Stylised Look");
            renderer.sharedMaterials = new[] { materials[gemType] };

            GemLook look = renderer.GetComponent<GemLook>();
            if (look == null) look = Undo.AddComponent<GemLook>(renderer.gameObject);
            if (look.Seed == 0u) look.SetSeed((uint)Random.Range(1, 0xFFFFFF));
            look.SetInsideMaterials(null, null);
            look.SetEdgeMaterial(edgeMaterials[gemType]);
            look.SetQuality(0, 0);
            EditorUtility.SetDirty(look);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[GemSetupTool] Stylised look on {gems.Count} gems under {root.name}.");
    }

    // "Gemstones (1)" with Arena O6 somewhere above it; the selection if there's none.
    private static Transform FindStylisedRoot()
    {
        foreach (Transform candidate in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (candidate.name != "Gemstones (1)") continue;

            for (Transform parent = candidate.parent; parent != null; parent = parent.parent)
            {
                if (parent.name == "Arena O6") return candidate;
            }
        }
        return Selection.activeTransform;
    }

    private static Material MakeStylisedMaterial(Shader shader, GemPalette palette)
    {
        var material = new Material(shader);
        material.SetFloat("_HueShift", palette.hueShift);
        material.SetFloat("_Saturation", palette.saturation);
        material.SetFloat("_LineScale", palette.lineScale);
        material.SetFloat("_ClearMax", palette.clearMax);
        return SaveMaterial(material, $"Gem_Stylised_{palette.name}");
    }

    private static Material MakeEdgeMaterial(Shader shader, GemPalette palette)
    {
        var material = new Material(shader);
        material.SetFloat("_HueShift", palette.hueShift);
        material.SetFloat("_Saturation", palette.saturation);
        return SaveMaterial(material, $"Gem_Stylised_Edges_{palette.name}");
    }

    // The edge lines are built from the gem mesh's triangles at runtime too, which needs Read/Write on the model.
    private static void MakeReadable(List<MeshRenderer> gems)
    {
        var done = new HashSet<string>();
        foreach (MeshRenderer renderer in gems)
        {
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;

            string path = AssetDatabase.GetAssetPath(filter.sharedMesh);
            if (!done.Add(path)) continue;

            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null || importer.isReadable) continue;

            importer.isReadable = true;
            importer.SaveAndReimport();
        }
    }

    // Tools → Gems → Place Stylised Comparison
    // The YouTuber's crystal mesh (StylisedCrystal.fbx, exported from crystal.blend) on the ported Crab/GemStylised,
    // placed 1.5 m to the right of the selected object (or at the scene origin), with a GemLook for its seed.
    [MenuItem("Tools/Gems/Place Stylised Comparison")]
    public static void PlaceStylisedComparison()
    {
        Shader shader = Shader.Find("Crab/GemStylised");
        Shader edgeShader = Shader.Find("Crab/GemEdges");
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Staging/Gems/StylisedCrystal.fbx");
        if (shader == null || edgeShader == null || model == null)
        {
            Debug.LogError("[GemSetupTool] Crab/GemStylised, Crab/GemEdges or StylisedCrystal.fbx not found. Let them import first.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/_Staging/Gems", "Materials");

        string path = $"{MaterialFolder}/Gem_Stylised.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }

        var crystal = (GameObject)PrefabUtility.InstantiatePrefab(model);
        Undo.RegisterCreatedObjectUndo(crystal, "Place Stylised Comparison");
        Transform anchor = Selection.activeTransform;
        crystal.transform.position = anchor != null ? anchor.position + Vector3.right * 1.5f : Vector3.zero;

        // His crystal is blue: the Sapphire row's edges (hue shift 0).
        Material edges = MakeEdgeMaterial(edgeShader, Palettes.First(p => p.name == "Sapphire"));
        List<MeshRenderer> renderers = crystal.GetComponentsInChildren<MeshRenderer>().ToList();
        MakeReadable(renderers);

        foreach (MeshRenderer renderer in renderers)
        {
            renderer.sharedMaterial = material;
            GemLook look = renderer.GetComponent<GemLook>();
            if (look == null) look = renderer.gameObject.AddComponent<GemLook>();
            look.SetSeed((uint)Random.Range(1, 0xFFFFFF));
            look.SetEdgeMaterial(edges);
        }

        Selection.activeGameObject = crystal;
        AssetDatabase.SaveAssets();
    }

    private static int UnstackGemItems()
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:ItemDefinition"))
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (item == null || !item.HasTag("gem")) continue;
            if (item.maxStackSize == 1) continue;

            Undo.RecordObject(item, "Unstack Gems");
            item.maxStackSize = 1;
            EditorUtility.SetDirty(item);
            count++;
        }
        return count;
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color colour);
        return colour;
    }
}
