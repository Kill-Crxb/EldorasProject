using System.Collections.Generic;
using CrabSystem;
using TMPro;
using UnityEditor;
using UnityEngine;

// Tools > Crab > VFX > Build Blade Edge Bay. A 1x1 "Blade Edges" Bay: six takes on the metal shader's edge grind
// (Crab/MetalStylised, Edge Grind section), each on a steel longsword. Front row stands still, angled a little to the
// light; the back row turns slowly in Play so the band's light catch shows. Signs in front.
//
// The longsword's blade is baked once per run (BladeEdgeBake) into _Staging/Metal/EdgeGrind/. Take materials
// M_Edge_<name> there are copies of Metal_Stylised_Steel with the take's edge settings, made once, so later tuning in
// the Inspector is kept; delete one to remake it. Guard and pommel wear Iron, the handle the brown leather wrap.
//
// Back wall (15 Dec, Crxb picked take 1, Honed): one turning longsword per metal in _Staging/Metal/Materials, each
// with a small name plate. Their blade materials M_Edge_Honed_<metal> (EdgeGrind/Honed/) are remade every run: the
// metal's own material plus the edge settings of M_Edge_Honed, so tuning either one and rebuilding carries through.

public static class BladeEdgeBayBuilder
{
    private const string ModelPath = "Assets/Longsword.fbx";
    private const string LayoutPath = "Assets/Database/Facility/FacilityLayout_Zoo.asset";
    private const string SteelPath = "Assets/_Staging/Metal/Materials/Metal_Stylised_Steel.mat";
    private const string IronPath = "Assets/_Staging/Metal/Materials/Metal_Stylised_Iron.mat";
    private const string LeatherPath = "Assets/_Staging/Leather/Materials/Leather_Wrap_Longsword.mat";
    private const string ShaderName = "Crab/MetalStylised";
    private const string GroupName = "BladeEdgeStands";
    private const string HandleRole = "handle";

    private const float SwordScale = 2f;
    private const float SwordHeight = 1.6f;   // blade centre above the floor
    private const float FirstColumn = 2.5f;
    private const float ColumnGap = 3f;
    private const float FrontRow = 8f;
    private const float BackRow = 12f;
    private const float FrontYaw = 25f;
    private const float SpinSpeed = 20f;      // degrees a second
    private const float SignRow = 5f;
    private const string MetalFolder = "Assets/_Staging/Metal/Materials";
    private const string MetalPrefix = "Metal_Stylised_";
    private const string HonedFolder = BladeEdgeBake.Folder + "/Honed";
    private const float WallRow = 18f;
    private const float WallLeft = 1f;
    private const float WallRight = 19f;
    private const float PlateRow = 17f;
    private const float PlateSize = 0.9f;
    private const float PlateWidth = 0.75f;

    // Every property of the Edge Grind section, copied from the picked take onto each metal.
    private static readonly string[] EdgeFloats =
        { "_EdgeGrind", "_EdgeSides", "_EdgeWidth", "_EdgeSoftness", "_EdgeBevel", "_EdgeGlint", "_EdgeLineWidth", "_EdgeMicro", "_EdgeWave", "_EdgeWaveScale" };
    private static readonly string[] EdgeColours = { "_EdgeTint", "_EdgeLineColor" };
    private const float SignSize = 2f;
    private const float SignWidth = 3f;
    private static readonly Color SignColour = new Color(0.15f, 0.15f, 0.15f);

    private struct Take
    {
        public string name;
        public string sign;
        public System.Action<Material> look;
    }

    private static readonly Take[] Takes =
    {
        new Take { name = "Honed", look = Honed, sign = "<b>1  Honed</b>\nA lighter band,\nhard border" },
        new Take { name = "GrindLine", look = GrindLine, sign = "<b>2  Grind line</b>\nJust a bright line\nwhere the grind starts" },
        new Take { name = "Bevel", look = Bevel, sign = "<b>3  Bevel</b>\nThe band tips to the edge,\nshades as its own facet" },
        new Take { name = "BevelGlint", look = BevelGlint, sign = "<b>4  Bevel + glint</b>\nTipped band, the glint\nflares on the edge" },
        new Take { name = "Hamon", look = Hamon, sign = "<b>5  Hamon</b>\nFrosted wavy band,\nwave set by the seed" },
        new Take { name = "TwoStep", look = TwoStep, sign = "<b>6  Two step</b>\nDark grind, bright\nmicro edge" },
    };

    [MenuItem("Tools/Crab/VFX/Build Blade Edge Bay")]
    public static void Build()
    {
        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[BladeEdgeBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        if (Shader.Find(ShaderName) == null)
        {
            Debug.LogError($"[BladeEdgeBayBuilder] {ShaderName} not found. Check the Console for shader compile errors.");
            return;
        }

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        Material steel = AssetDatabase.LoadAssetAtPath<Material>(SteelPath);
        Material iron = AssetDatabase.LoadAssetAtPath<Material>(IronPath);
        Material leather = AssetDatabase.LoadAssetAtPath<Material>(LeatherPath);
        if (model == null || steel == null || iron == null)
        {
            Debug.LogError($"[BladeEdgeBayBuilder] Needs {ModelPath}, {SteelPath} and {IronPath} (Tools > Metal > Set Up Metal Materials).");
            return;
        }

        Renderer source = model.GetComponentInChildren<Renderer>(true);
        Mesh sourceMesh = LeatherWrapTool.MeshOf(source);
        int bladeSlot = BladeEdgeBake.BladeSlot(source, sourceMesh);
        if (bladeSlot < 0)
        {
            Debug.LogError($"[BladeEdgeBayBuilder] {ModelPath} has no slot with the role '{BladeEdgeBake.BladeRole}'.", model);
            return;
        }

        Mesh baked = BladeEdgeBake.SaveMesh(BladeEdgeBake.Bake(sourceMesh, bladeSlot));
        if (baked == null) return;

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = "Blade Edges",
            tests = "The metal shader's edge grind: six takes on a steel longsword, a band drawn in from the blade's outline in its own space. Front row still, back row turning.",
            span = new Vector2Int(1, 1),
            depth = 2,
            ramp = true,
            colour = new Color(0.62f, 0.66f, 0.72f)
        }, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(GroupName).transform;
        group.SetParent(contents, false);
        float floor = layout.floorHeight;

        for (int i = 0; i < Takes.Length; i++)
        {
            Material blade = MaterialFor(Takes[i], steel, i + 1);
            var slots = new Dictionary<string, Material> { { BladeEdgeBake.BladeRole, blade }, { HandleRole, leather } };
            float x = FirstColumn + i * ColumnGap;

            MakeSword($"{Takes[i].name}_Still", model, sourceMesh, baked, bladeSlot, slots, iron, group,
                new Vector3(x, floor + SwordHeight, FrontRow), FrontYaw, false);
            MakeSword($"{Takes[i].name}_Turning", model, sourceMesh, baked, bladeSlot, slots, iron, group,
                new Vector3(x, floor + SwordHeight, BackRow), 0f, true);
            MakeSign(Takes[i].sign, group, new Vector3(x, floor + 0.5f, SignRow));
        }

        MakeWall(MaterialFor(Takes[0], steel, 1), model, sourceMesh, baked, bladeSlot, leather, iron, group, floor);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        bool placed = Place(bay, layout);
        Debug.Log(placed
            ? "[BladeEdgeBayBuilder] Done. Press Apply (or Rebuild All) in Dashboard > Play > Facility, then Play to see the back row turn."
            : "[BladeEdgeBayBuilder] Built, but no free 1x1 spot on the Zoo layout: place the Blade Edges Bay from the Facility tab.", bay);
    }

    // ---- Takes (widths are fractions of the blade's widest half-width) ----

    private static void EdgeOn(Material m, float width)
    {
        m.SetFloat("_EdgeGrind", 1f);
        m.EnableKeyword("_EDGE_GRIND");
        m.SetFloat("_EdgeWidth", width);
        m.SetColor("_EdgeTint", Color.white);
    }

    private static void Honed(Material m)
    {
        EdgeOn(m, 0.3f);
        m.SetColor("_EdgeTint", new Color(1.35f, 1.37f, 1.4f));
    }

    private static void GrindLine(Material m)
    {
        EdgeOn(m, 0.32f);
        m.SetFloat("_EdgeLineWidth", 0.06f);
    }

    private static void Bevel(Material m)
    {
        EdgeOn(m, 0.3f);
        m.SetFloat("_EdgeBevel", 0.8f);
    }

    private static void BevelGlint(Material m)
    {
        EdgeOn(m, 0.3f);
        m.SetFloat("_EdgeBevel", 0.6f);
        m.SetColor("_EdgeTint", new Color(1.15f, 1.15f, 1.18f));
        m.SetFloat("_EdgeGlint", 3f);
    }

    private static void Hamon(Material m)
    {
        EdgeOn(m, 0.38f);
        m.SetColor("_EdgeTint", new Color(1.45f, 1.47f, 1.5f));
        m.SetFloat("_EdgeWave", 0.15f);
        m.SetFloat("_EdgeWaveScale", 0.5f);
        m.SetFloat("_EdgeSoftness", 0.02f);
        m.SetFloat("_EdgeLineWidth", 0.035f);
    }

    private static void TwoStep(Material m)
    {
        EdgeOn(m, 0.32f);
        m.SetColor("_EdgeTint", new Color(0.72f, 0.73f, 0.76f));
        m.SetFloat("_EdgeMicro", 0.07f);
    }

    // ---- Swords ----

    private static void MakeSword(string name, GameObject model, Mesh sourceMesh, Mesh baked, int bladeSlot, Dictionary<string, Material> slots,
        Material other, Transform parent, Vector3 at, float yaw, bool turning)
    {
        var stand = new GameObject(name).transform;
        stand.SetParent(parent, false);
        stand.localPosition = at;

        var copy = (GameObject)Object.Instantiate(model, stand);
        copy.name = "Model";
        Renderer authored = model.GetComponentInChildren<Renderer>(true);

        foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(true))
        {
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh != sourceMesh) continue;
            filter.sharedMesh = baked;

            Material[] materials = authored.sharedMaterials;
            var chosen = new Material[materials.Length];
            for (int slot = 0; slot < materials.Length; slot++)
            {
                string role = ItemLook.RoleOf(renderer, slot, materials[slot]);
                chosen[slot] = role != null && slots.TryGetValue(role, out Material m) && m != null ? m : other;
            }
            renderer.sharedMaterials = chosen;
            Stand(stand, copy.transform, renderer, baked, bladeSlot);
        }

        stand.localRotation = Quaternion.Euler(0f, yaw, 0f);
        if (turning)
        {
            var spin = new SerializedObject(stand.gameObject.AddComponent<SimpleRotator>());
            spin.FindProperty("rotationY").floatValue = SpinSpeed;
            spin.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // Blade up, a flat face toward the signs, scaled up, the blade's middle on the stand's origin.
    private static void Stand(Transform stand, Transform model, Renderer renderer, Mesh mesh, int blade)
    {
        Bounds bladeBounds = mesh.GetSubMesh(blade).bounds;
        Vector3 size = bladeBounds.size;

        int longest = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
        int thinnest = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
        Vector3 along = Unit(longest) * Mathf.Sign(bladeBounds.center[longest] - mesh.bounds.center[longest] + 1e-6f);
        Vector3 thick = Unit(thinnest);

        Transform meshTransform = renderer.transform;
        Vector3 alongInStand = stand.InverseTransformDirection(meshTransform.TransformDirection(along));
        Vector3 thickInStand = stand.InverseTransformDirection(meshTransform.TransformDirection(thick));

        Quaternion turn = Quaternion.LookRotation(Vector3.back, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(thickInStand, alongInStand));
        model.localRotation = turn * model.localRotation;
        model.localScale *= SwordScale;

        Vector3 middle = stand.InverseTransformPoint(meshTransform.TransformPoint(bladeBounds.center));
        model.localPosition -= middle;
    }

    private static Vector3 Unit(int axis) => axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;

    // ---- Back wall: the picked take on every metal ----

    private static void MakeWall(Material honed, GameObject model, Mesh sourceMesh, Mesh baked, int bladeSlot, Material leather,
        Material iron, Transform group, float floor)
    {
        var metals = new List<Material>();
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { MetalFolder }))
        {
            Material metal = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (metal != null && metal.name.StartsWith(MetalPrefix) && metal.shader == honed.shader) metals.Add(metal);
        }
        metals.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        if (metals.Count == 0) { Debug.LogError($"[BladeEdgeBayBuilder] No {MetalPrefix}* materials in {MetalFolder}."); return; }

        System.IO.Directory.CreateDirectory(HonedFolder);
        float gap = metals.Count > 1 ? (WallRight - WallLeft) / (metals.Count - 1) : 0f;
        for (int i = 0; i < metals.Count; i++)
        {
            string metalName = metals[i].name.Substring(MetalPrefix.Length);
            Material blade = HonedFor(metals[i], metalName, honed);
            var slots = new Dictionary<string, Material> { { BladeEdgeBake.BladeRole, blade }, { HandleRole, leather } };
            float x = metals.Count > 1 ? WallLeft + i * gap : (WallLeft + WallRight) * 0.5f;

            MakeSword($"Honed_{metalName}", model, sourceMesh, baked, bladeSlot, slots, iron, group,
                new Vector3(x, floor + SwordHeight, WallRow), 0f, true);
            MakePlate(metalName, group, new Vector3(x, floor + 0.3f, PlateRow));
        }
    }

    // The metal's material with the picked take's edge, overwritten in place so the swords keep their reference.
    private static Material HonedFor(Material metal, string metalName, Material honed)
    {
        string path = $"{HonedFolder}/M_Edge_Honed_{metalName}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = material == null;
        if (isNew) material = new Material(metal);
        else material.CopyPropertiesFromMaterial(metal);

        foreach (string property in EdgeFloats) material.SetFloat(property, honed.GetFloat(property));
        foreach (string property in EdgeColours) material.SetColor(property, honed.GetColor(property));
        if (honed.IsKeywordEnabled("_EDGE_GRIND")) material.EnableKeyword("_EDGE_GRIND");
        else material.DisableKeyword("_EDGE_GRIND");
        material.name = $"M_Edge_Honed_{metalName}";

        if (isNew) AssetDatabase.CreateAsset(material, path);
        else EditorUtility.SetDirty(material);
        return material;
    }

    private static void MakePlate(string text, Transform parent, Vector3 localPosition)
    {
        var plate = new GameObject("Plate").AddComponent<TextMeshPro>();
        plate.transform.SetParent(parent, false);
        plate.transform.localPosition = localPosition;
        plate.rectTransform.sizeDelta = new Vector2(PlateWidth, 0.4f);
        plate.fontSize = PlateSize;
        plate.enableAutoSizing = true;
        plate.fontSizeMin = 0.4f;
        plate.fontSizeMax = PlateSize;
        plate.color = SignColour;
        plate.alignment = TextAlignmentOptions.Center;
        plate.text = text;
    }

    // ---- Assets ----

    private static Material MaterialFor(Take take, Material steel, int seed)
    {
        string path = $"{BladeEdgeBake.Folder}/M_Edge_{take.name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = new Material(steel) { name = $"M_Edge_{take.name}" };
        material.SetFloat("_PreviewSeed", seed);
        take.look(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void MakeSign(string text, Transform parent, Vector3 localPosition)
    {
        var sign = new GameObject("Sign").AddComponent<TextMeshPro>();
        sign.transform.SetParent(parent, false);
        sign.transform.localPosition = localPosition;
        sign.rectTransform.sizeDelta = new Vector2(SignWidth, 1f);
        sign.fontSize = SignSize;
        sign.color = SignColour;
        sign.alignment = TextAlignmentOptions.Center;
        sign.text = text;
    }

    // On the free spot nearest the layout's aim (FacilityEdits.PlaceFree). Already placed or shelved: left alone.
    private static bool Place(BayDefinition bay, FacilityLayout layout) => FacilityEdits.PlaceFree(bay, layout);
}
