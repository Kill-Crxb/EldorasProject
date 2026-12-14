using System.Collections.Generic;
using System.IO;
using CrabSystem;
using TMPro;
using UnityEditor;
using UnityEngine;

// Tools > Crab > VFX > Build Shield Variants Bay. A 2x3 "Shield Variants" Bay: the front row holds four Frieren-style
// hex barriers (Crab/HexShield on a HexSphereMesh, hit at random by HexShieldDemo); the three rows behind hold twelve
// Crab/WaterSphere variants (Darkness, Void, Holy, ...). Materials M_<name> in WaterMagic/Data/Variants are made once
// from the shader defaults plus the variant's look (later tuning kept); hex meshes are rebuilt each run. The Bay goes
// on the free 2x3 spot nearest the Zoo layout's aim.

public static class ShieldVariantsBayBuilder
{
    private const string DataFolder = "Assets/_Staging/WaterMagic/Data/Variants";
    private const string LayoutPath = "Assets/Database/Facility/FacilityLayout_Zoo.asset";
    private const string WaterShaderName = "Crab/WaterSphere";
    private const string HexShaderName = "Crab/HexShield";
    private const string GroupName = "ShieldStands";
    private const float WaterRadius = 1.6f;
    private const float WaterSink = 0.5f;
    private const float HexRadius = 2.2f;
    private const float HexLift = 0.6f;
    private const float Gap = 0.06f;
    private const float HexRow = 12f;
    private const float SignGap = 6.5f;
    private const float SignSize = 2.2f;
    private const float SignWidth = 8f;
    private static readonly float[] Columns = { 8f, 16f, 24f, 32f };
    private static readonly float[] WaterRows = { 27f, 39f, 51f };
    private static readonly Color SignColour = new Color(0.15f, 0.15f, 0.15f);

    private struct Variant
    {
        public string name;
        public string sign;
        public System.Action<Material> look;
    }

    private struct HexVariant
    {
        public string name;
        public string sign;
        public int frequency;
        public float cap;
        public float stepRate;
        public System.Action<Material> look;
    }

    private static readonly HexVariant[] Hexes =
    {
        new HexVariant { name = "Hex_Frieren", frequency = 5, cap = 180f, stepRate = 0f, look = null,
            sign = "<b>H1  Frieren barrier</b>\nClear hex panels, double border;\nhits light nearby cells, wave outward" },
        new HexVariant { name = "Hex_FrierenWall", frequency = 6, cap = 62f, stepRate = 12f, look = FrierenWall,
            sign = "<b>H2  Frieren wall</b>\nA curved hex wall, on 2s,\nhits in 3 flat steps" },
        new HexVariant { name = "Hex_Gold", frequency = 4, cap = 70f, stepRate = 12f, look = GoldHex,
            sign = "<b>H3  Gold wall</b>\nBig gold hexes, on 2s,\nhit cells pop outward" },
        new HexVariant { name = "Hex_Dark", frequency = 5, cap = 180f, stepRate = 8f, look = DarkHex,
            sign = "<b>H4  Dark barrier</b>\nBlack panels, violet borders,\non 3s, wide slow hits" }
    };

    private static readonly Variant[] Waters =
    {
        new Variant { name = "Water_Darkness", look = Darkness, sign = "<b>1  Darkness</b>\nBlack body, violet rim\nand lines, on 3s" },
        new Variant { name = "Water_Void", look = Void, sign = "<b>2  Void</b>\nInk black, white lines,\nno shading" },
        new Variant { name = "Water_Holy", look = Holy, sign = "<b>3  Holy</b>\nGold and white,\nbright for bloom" },
        new Variant { name = "Water_Poison", look = Poison, sign = "<b>4  Poison</b>\nAcid green, bubbling\nwobble" },
        new Variant { name = "Water_Blood", look = Blood, sign = "<b>5  Blood</b>\nThick red, slow" },
        new Variant { name = "Water_Ice", look = Ice, sign = "<b>6  Ice</b>\nPale and sharp, crack lines,\nbarely turning, on 3s" },
        new Variant { name = "Water_Fire", look = Fire, sign = "<b>7  Fire</b>\nOrange, fast twisting spin,\nbright, on 2s" },
        new Variant { name = "Water_Bubble", look = Bubble, sign = "<b>8  Bubble</b>\nNearly clear,\nrim and faint lines" },
        new Variant { name = "Water_Arcane", look = Arcane, sign = "<b>9  Arcane</b>\nMagenta, two layers,\non 2s" },
        new Variant { name = "Water_Storm", look = Storm, sign = "<b>10  Storm</b>\nDark blue, thin lines,\nfast swirl on 2s" },
        new Variant { name = "Water_Deep", look = Deep, sign = "<b>11  Deep ocean</b>\nDark, big slow cells" },
        new Variant { name = "Water_Spirit", look = Spirit, sign = "<b>12  Spirit</b>\nClear teal, two layers,\nglowing" }
    };

    [MenuItem("Tools/Crab/VFX/Build Shield Variants Bay")]
    public static void Build()
    {
        Directory.CreateDirectory(DataFolder);
        AssetDatabase.Refresh();

        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[ShieldVariantsBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        Shader water = Shader.Find(WaterShaderName);
        Shader hex = Shader.Find(HexShaderName);
        if (water == null || hex == null)
        {
            Debug.LogError($"[ShieldVariantsBayBuilder] Missing {WaterShaderName} or {HexShaderName}. Check the Console for compile errors.");
            return;
        }

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = "Shield Variants",
            tests = "Anime magic shields: four Frieren-style hex barriers reacting to random hits (front row), twelve water sphere variants behind.",
            span = new Vector2Int(2, 3),
            depth = 3,
            ramp = true,
            colour = new Color(0.55f, 0.50f, 0.85f)
        }, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(GroupName).transform;
        group.SetParent(contents, false);
        float floor = layout.floorHeight;

        for (int i = 0; i < Hexes.Length; i++)
            MakeHex(Hexes[i], hex, group, new Vector3(Columns[i], floor + HexRadius + HexLift, HexRow), floor);

        for (int i = 0; i < Waters.Length; i++)
            MakeWater(Waters[i], water, group, new Vector3(Columns[i % 4], floor + WaterRadius - WaterSink, WaterRows[i / 4]), floor);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        bool placed = Place(bay, layout);
        Debug.Log("[ShieldVariantsBayBuilder] Done. " + (placed ? "Press Apply (or Rebuild All) in Dashboard > Play > Facility, then Play to see the hits." : "No free 2 x 3 spot: place the Shield Variants Bay from the Facility tab."), bay);
    }

    private static void MakeHex(HexVariant variant, Shader shader, Transform parent, Vector3 at, float floor)
    {
        Mesh mesh = SaveMesh(variant.name, HexSphereMesh.Build(variant.frequency, variant.cap, Gap, Vector3.back));
        Material material = MaterialFor(variant.name, shader, variant.look);
        bool wall = variant.cap < 180f;
        if (wall) material.SetFloat("_BackFade", 1f);  // a wall looks the same from behind

        var shield = new GameObject(variant.name);
        shield.transform.SetParent(parent, false);
        shield.transform.localPosition = at;
        shield.transform.localScale = Vector3.one * HexRadius * 2f;
        shield.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = shield.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        MakeInside(mesh, material, shield.transform);

        var serialized = new SerializedObject(shield.AddComponent<HexShield>());
        serialized.FindProperty("stepRate").floatValue = variant.stepRate;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        var demo = new SerializedObject(shield.AddComponent<HexShieldDemo>());
        demo.FindProperty("faceCamera").boolValue = !wall;
        demo.ApplyModifiedPropertiesWithoutUndo();

        MakeSign(variant.sign, parent, new Vector3(at.x, floor + 1.2f, at.z - SignGap));
    }

    // The far-side panels: the same mesh again as a child sorted before the shield, so the far side always draws
    // first. HexShield tells it to keep only the panels facing away from the camera.
    private static void MakeInside(Mesh mesh, Material material, Transform shield)
    {
        var inside = new GameObject("Inside");
        inside.transform.SetParent(shield, false);
        inside.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = inside.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.sortingOrder = -1;
    }

    private static void MakeWater(Variant variant, Shader shader, Transform parent, Vector3 at, float floor)
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = variant.name;
        Object.DestroyImmediate(sphere.GetComponent<Collider>());
        sphere.transform.SetParent(parent, false);
        sphere.transform.localPosition = at;
        sphere.transform.localScale = Vector3.one * WaterRadius * 2f;
        MeshRenderer renderer = sphere.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = MaterialFor(variant.name, shader, variant.look);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        MakeSign(variant.sign, parent, new Vector3(at.x, floor + 1.2f, at.z - SignGap));
    }

    // ---- Hex looks ----

    private static void FrierenWall(Material m)
    {
        m.SetFloat("_HitBands", 3f);
        m.SetFloat("_HitRadius", 0.35f);
        m.SetFloat("_RimOpacity", 0f);
    }

    private static void GoldHex(Material m)
    {
        m.SetColor("_FillColor", new Color(1f, 0.82f, 0.35f));
        m.SetColor("_EdgeColor", new Color(1f, 0.9f, 0.5f));
        m.SetColor("_RimColor", new Color(1f, 0.85f, 0.4f));
        m.SetColor("_HitColor", new Color(1f, 0.97f, 0.8f));
        m.SetFloat("_FillOpacity", 0.15f);
        m.SetFloat("_Push", -0.08f);
        m.SetFloat("_HitBands", 2f);
        m.SetFloat("_RimOpacity", 0f);
        m.SetFloat("_Brightness", 1.5f);
    }

    private static void DarkHex(Material m)
    {
        m.SetColor("_FillColor", new Color(0.02f, 0f, 0.05f));
        m.SetColor("_EdgeColor", new Color(0.55f, 0.25f, 1f));
        m.SetColor("_RimColor", new Color(0.3f, 0.1f, 0.6f));
        m.SetColor("_HitColor", new Color(0.75f, 0.45f, 1f));
        m.SetFloat("_FillOpacity", 0.55f);
        m.SetFloat("_HitOpacity", 0.9f);
        m.SetFloat("_HitRadius", 0.7f);
        m.SetFloat("_RippleSpeed", 1.2f);
        m.SetFloat("_CellFade", 0.8f);
        m.SetFloat("_InnerLine", 0f);
        m.SetFloat("_Brightness", 1f);
    }

    // ---- Water looks ----

    private static void Colours(Material m, Color deep, Color body, Color shallow, Color rim, Color line)
    {
        m.SetColor("_DeepColor", deep);
        m.SetColor("_BodyColor", body);
        m.SetColor("_ShallowColor", shallow);
        m.SetColor("_RimColor", rim);
        m.SetColor("_LineColor", line);
    }

    private static void Darkness(Material m)
    {
        Colours(m, new Color(0f, 0f, 0f), new Color(0.02f, 0.01f, 0.04f), new Color(0.12f, 0.05f, 0.22f), new Color(0.40f, 0.18f, 0.80f), new Color(0.50f, 0.28f, 0.95f));
        m.SetColor("_GlintColor", new Color(0.6f, 0.4f, 1f));
        m.SetFloat("_Opacity", 0.85f);
        m.SetFloat("_LineShade", 0f);
        m.SetFloat("_StepRate", 8f);
        m.SetFloat("_Spin", -0.06f);
        m.SetFloat("_Layer2", 0.5f);
    }

    private static void Void(Material m)
    {
        Colours(m, Color.black, Color.black, Color.black, Color.white, Color.white);
        m.SetColor("_GlintColor", Color.black);
        m.SetFloat("_Opacity", 0.92f);
        m.SetFloat("_RimWidth", 0.1f);
        m.SetFloat("_LineShade", 0f);
        m.SetFloat("_LineSmooth", 0.04f);
        m.SetFloat("_StepRate", 12f);
    }

    private static void Holy(Material m)
    {
        Colours(m, new Color(0.85f, 0.5f, 0.1f), new Color(1f, 0.8f, 0.3f), new Color(1f, 0.95f, 0.7f), Color.white, Color.white);
        m.SetFloat("_Opacity", 0.35f);
        m.SetFloat("_Brightness", 1.6f);
        m.SetFloat("_Spin", 0.05f);
    }

    private static void Poison(Material m)
    {
        Colours(m, new Color(0.05f, 0.25f, 0.05f), new Color(0.25f, 0.7f, 0.1f), new Color(0.65f, 1f, 0.3f), new Color(0.8f, 1f, 0.5f), new Color(0.85f, 1f, 0.6f));
        m.SetFloat("_Wobble", 0.045f);
        m.SetFloat("_WobbleSpeed", 3f);
        m.SetFloat("_StepRate", 12f);
    }

    private static void Blood(Material m)
    {
        Colours(m, new Color(0.2f, 0f, 0.02f), new Color(0.55f, 0.02f, 0.05f), new Color(0.9f, 0.2f, 0.2f), new Color(1f, 0.5f, 0.5f), new Color(1f, 0.6f, 0.6f));
        m.SetFloat("_Opacity", 0.75f);
        m.SetFloat("_Spin", 0.03f);
        m.SetFloat("_WobbleSpeed", 0.8f);
    }

    private static void Ice(Material m)
    {
        Colours(m, new Color(0.35f, 0.55f, 0.75f), new Color(0.65f, 0.85f, 0.95f), new Color(0.92f, 0.98f, 1f), Color.white, Color.white);
        m.SetFloat("_Opacity", 0.6f);
        m.SetFloat("_LineSmooth", 0.05f);
        m.SetFloat("_Spin", 0.015f);
        m.SetFloat("_Twist", 0f);
        m.SetFloat("_Wobble", 0f);
        m.SetFloat("_StepRate", 8f);
    }

    private static void Fire(Material m)
    {
        Colours(m, new Color(0.6f, 0.05f, 0f), new Color(1f, 0.35f, 0.05f), new Color(1f, 0.8f, 0.3f), new Color(1f, 0.95f, 0.6f), new Color(1f, 1f, 0.7f));
        m.SetFloat("_Brightness", 1.5f);
        m.SetFloat("_Spin", 0.25f);
        m.SetFloat("_Twist", 0.5f);
        m.SetFloat("_Wobble", 0.05f);
        m.SetFloat("_WobbleSpeed", 4f);
        m.SetFloat("_StepRate", 12f);
    }

    private static void Bubble(Material m)
    {
        Colours(m, new Color(0.5f, 0.6f, 0.8f), new Color(0.7f, 0.85f, 1f), new Color(0.85f, 0.95f, 1f), Color.white, Color.white);
        m.SetFloat("_Opacity", 0.06f);
        m.SetFloat("_RimWidth", 0.15f);
        m.SetFloat("_RimOpacity", 0.5f);
        m.SetFloat("_LineOpacity", 0.5f);
        m.SetFloat("_LineScale", 1.2f);
        m.SetFloat("_BackFade", 0.3f);
    }

    private static void Arcane(Material m)
    {
        Colours(m, new Color(0.3f, 0.02f, 0.4f), new Color(0.7f, 0.15f, 0.9f), new Color(1f, 0.6f, 1f), new Color(1f, 0.8f, 1f), new Color(1f, 0.85f, 1f));
        m.SetFloat("_Layer2", 0.6f);
        m.SetFloat("_Brightness", 1.3f);
        m.SetFloat("_StepRate", 12f);
    }

    private static void Storm(Material m)
    {
        Colours(m, new Color(0.02f, 0.05f, 0.15f), new Color(0.1f, 0.2f, 0.4f), new Color(0.4f, 0.6f, 0.85f), new Color(0.7f, 0.85f, 1f), new Color(0.9f, 0.95f, 1f));
        m.SetFloat("_Opacity", 0.7f);
        m.SetFloat("_LineSmooth", 0.05f);
        m.SetFloat("_Spin", 0.4f);
        m.SetFloat("_Twist", 0.6f);
        m.SetFloat("_StepRate", 12f);
    }

    private static void Deep(Material m)
    {
        Colours(m, new Color(0f, 0.06f, 0.2f), new Color(0.02f, 0.2f, 0.45f), new Color(0.1f, 0.45f, 0.7f), new Color(0.4f, 0.75f, 0.95f), new Color(0.5f, 0.85f, 1f));
        m.SetFloat("_Opacity", 0.75f);
        m.SetFloat("_LineScale", 1f);
        m.SetFloat("_Spin", 0.03f);
    }

    private static void Spirit(Material m)
    {
        Colours(m, new Color(0f, 0.3f, 0.3f), new Color(0.1f, 0.7f, 0.6f), new Color(0.5f, 1f, 0.9f), new Color(0.7f, 1f, 0.95f), new Color(0.8f, 1f, 0.95f));
        m.SetFloat("_Opacity", 0.3f);
        m.SetFloat("_Layer2", 0.8f);
        m.SetFloat("_Brightness", 1.2f);
    }

    // ---- Assets ----

    private static Material MaterialFor(string name, Shader shader, System.Action<Material> look)
    {
        string path = $"{DataFolder}/M_{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = new Material(shader);
        material.SetFloat("_Seed", Mathf.Abs(name.GetHashCode() % 997) + 1);
        look?.Invoke(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // Overwrites the mesh in place, so the renderers that use it keep their reference.
    private static Mesh SaveMesh(string name, Mesh mesh)
    {
        string path = $"{DataFolder}/{name}_Mesh.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        EditorUtility.CopySerialized(mesh, existing);
        existing.name = $"{name}_Mesh";
        EditorUtility.SetDirty(existing);
        return existing;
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
