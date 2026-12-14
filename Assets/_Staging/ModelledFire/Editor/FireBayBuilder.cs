using System.IO;
using CrabSystem;
using TMPro;
using UnityEditor;
using UnityEngine;

// Tools > Crab > VFX > Build Fire Bay. Writes the fire material, the Sun and Wrath profiles, two ready prefabs, and a
// 1x1 "Fire" Bay holding four stands side by side, one per approach, each with a sign. Place the Bay from
// Dashboard > Play > Facility. Re-running rebuilds the stands; profiles that already exist keep their tuning.
//
// Tools > Crab > VFX > Build Fire Paths Bay makes a 2x2 "Fire Paths" Bay: the same four approaches as columns,
// each travelling a line, a curve and a circle (FirePath), one row per path. Build Fire Volume Bay shows the projected
// volume fire (VolumeFire, take E): a still flame, a lobbed arc and a large and a small fireball.

public static class FireBayBuilder
{
    private const string Root = "Assets/_Staging/ModelledFire";
    private const string DataFolder = Root + "/Data";
    private const string PrefabFolder = Root + "/Prefabs";
    private const string MaterialPath = Root + "/Fire_Modelled.mat";
    private const string ShaderName = "Crab/ModelledFire";
    private const string LayoutPath = "Assets/Database/Facility/FacilityLayout_Zoo.asset";
    private const string BayName = "Fire";
    private const string StandsName = "FireStands";

    private const float StandZ = 13f;
    private const float FloorTop = 1f;
    private const float FireWidth = 1.2f;
    private const float FireHeight = 2f;

    private const string VolumeMaterialPath = Root + "/Fire_ModelledVolume.mat";
    private const string VolumeShaderName = "Crab/ModelledFireVolume";
    private const string SphereShaderName = "Crab/FlameSphere";
    private const string RaymarchMaterialPath = Root + "/Fire_ModelledRaymarch.mat";
    private const string RaymarchShaderName = "Crab/ModelledFireRaymarch";
    private const string SplatPath = Root + "/Shaders/FireVolume.compute";
    private const string VolumeGroupName = "FireVolume";
    private const string BurnTexturePath = "Assets/Database/VFX/Generics/Textures/Noise/T_Noise_Coyote07_0117.tga";
    private const float ColumnSignSize = 2.2f;
    private const float RowSignSize = 1.8f;
    private const float PathHeight = 1.5f;
    private const float MovingFireWidth = 0.9f;
    private const float MovingFireHeight = 1.5f;
    private const float SignRowZ = 7f;
    private const float RowSignX = 3.5f;

    private struct Shot
    {
        public string label;
        public FlameProfile profile;
        public float height;
        public VolumeFire.Style style;
        public bool castLight;
        public bool moves;
        public FirePath.Shape shape;
        public float speed;
        public float length;
        public float bend;
        public float x;
        public float y;
        public float z;
    }

    private struct Row
    {
        public string label;
        public bool moves;
        public FirePath.Shape shape;
        public float z;
    }

    private static readonly Row[] PathRows =
    {
        new Row { label = "Line", moves = true, shape = FirePath.Shape.Line, z = 12 },
        new Row { label = "Curve", moves = true, shape = FirePath.Shape.Curve, z = 20 },
        new Row { label = "Circle", moves = true, shape = FirePath.Shape.Circle, z = 31 }
    };

    private static readonly Color SignColour = new Color(0.15f, 0.15f, 0.15f);

    private struct Stand
    {
        public float x;
        public string sign;
        public FlameProfile profile;
        public ModelledFire.Source source;
        public bool volume;
        public VolumeFire.Style style;
    }

    [MenuItem("Tools/Crab/VFX/Build Fire Bay")]
    public static void Build()
    {
        Material material = Setup(out FlameProfile sun, out FlameProfile wrath);

        Stand[] stands =
        {
            new Stand { x = 4, profile = sun, source = ModelledFire.Source.Live,
                sign = "<b>A  Live rig</b>\nCPU circles + erasers, uploaded every frame\nEvery fire unique; CPU cost per fire\nProfile: Fire_Sun" },
            new Stand { x = 8, profile = sun, source = ModelledFire.Source.Flipbook,
                sign = "<b>B  Runtime flipbook</b> (Trümpler)\nRig baked once into 8x4 frames, shared\nCheapest per fire; loops without a seam\nProfile: Fire_Sun" },
            new Stand { x = 12, profile = sun, source = ModelledFire.Source.Procedural,
                sign = "<b>C  Procedural shader</b>\nCircles worked out in the shader from time\nNo CPU, no texture; most pixel work\nProfile: Fire_Sun" },
            new Stand { x = 16, profile = wrath, source = ModelledFire.Source.Flipbook,
                sign = "<b>D  Flipbook, pixelated</b>\nAs B, Wrath ramp, 20 pixel cells\nPixelation is per profile, 0 = off\nProfile: Fire_Wrath" }
        };

        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[FireBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = BayName,
            tests = "Modelled fire (Trümpler, Sketch 20): live rig, runtime flipbook, procedural shader and a pixelated Wrath flipbook. Select a fire to tune its profile in play.",
            span = Vector2Int.one,
            depth = 3,
            ramp = true,
            colour = new Color(1f, 0.55f, 0.2f)
        }, layout);

        FillBay(bay, layout, stands, material);
        AssetDatabase.SaveAssets();
        Debug.Log("[FireBayBuilder] Done. Place the Fire Bay in Dashboard > Play > Facility, then press Play.");
    }

    // Fire in motion: a 2x2 Bay, one column per card approach (A-D, as in the Fire Bay) and one row per path.
    [MenuItem("Tools/Crab/VFX/Build Fire Paths Bay")]
    public static void BuildPaths()
    {
        Material material = Setup(out FlameProfile sun, out FlameProfile wrath);
        Stand[] columns =
        {
            new Stand { x = 10, profile = sun, source = ModelledFire.Source.Live, sign = "<b>A  Live</b>" },
            new Stand { x = 18, profile = sun, source = ModelledFire.Source.Flipbook, sign = "<b>B  Flipbook</b>" },
            new Stand { x = 26, profile = sun, source = ModelledFire.Source.Procedural, sign = "<b>C  Procedural</b>" },
            new Stand { x = 34, profile = wrath, source = ModelledFire.Source.Flipbook, sign = "<b>D  Wrath, pixelated</b>" }
        };

        BuildMotionBay("Fire Paths", "FirePaths", new Color(1f, 0.42f, 0.15f),
            "Modelled fire on the move: the four Fire Bay card approaches travelling in a line, a curve and a circle.",
            columns, PathRows, material, null);
    }

    // Projected fire (take E, the pick): a still flame and three projectiles, a lobbed arc and two fireballs, one
    // large and one small, each in its own lane across the Bay. Each projected still flame and fireball has a "burn
    // texture" twin beside it: the same profile copied, burning with a VFX Generics noise instead of value noise. The lit
    // still flame and each fireball also have a "retimed" twin (skill anime-animation-timing): the flame's shape and
    // light held on 2s, the head still following its projectile smoothly, the death burst snapping out on 1s.
    [MenuItem("Tools/Crab/VFX/Build Fire Volume Bay")]
    public static void BuildVolume()
    {
        Setup(out FlameProfile sun, out _);
        FlameProfile fireball = Profile("Fire_Fireball", MakeFireball);
        FlameProfile sunBurn = BurnTwin(sun, "Fire_Sun_Burn");
        FlameProfile fireballBurn = BurnTwin(fireball, "Fire_Fireball_Burn");
        FlameProfile sunRetimed = RetimedTwin(sun, "Fire_Sun_Retimed");
        FlameProfile fireballRetimed = RetimedTwin(fireball, "Fire_Fireball_Retimed");
        Material volumeMaterial = SaveMaterial(VolumeMaterialPath, VolumeShaderName);
        Material raymarchMaterial = SaveMaterial(RaymarchMaterialPath, RaymarchShaderName);

        Shot[] shots =
        {
            new Shot { label = "Projected, no light", profile = sun, height = 1.5f, x = 9, y = 0, z = 9 },
            new Shot { label = "Projected, lit, retimed", profile = sunRetimed, height = 1.5f, castLight = true, x = 14, y = 0, z = 9 },
            new Shot { label = "Projected, lit", profile = sun, height = 1.5f, castLight = true, x = 19, y = 0, z = 9 },
            new Shot { label = "Projected, lit, burn texture", profile = sunBurn, height = 1.5f, castLight = true, x = 24, y = 0, z = 9 },
            new Shot { label = "Real 3D, lit", profile = sun, height = 1.5f, style = VolumeFire.Style.Raymarched, castLight = true, x = 29, y = 0, z = 9 },
            new Shot { label = "Arc", profile = fireball, height = 0.9f, castLight = true, moves = true, shape = FirePath.Shape.Arc, speed = 11, length = 28, bend = 6, x = 20, y = 1, z = 14 },
            new Shot { label = "Arc, retimed", profile = fireballRetimed, height = 0.9f, castLight = true, moves = true, shape = FirePath.Shape.Arc, speed = 11, length = 28, bend = 6, x = 20, y = 1, z = 17 },
            new Shot { label = "Large fireball", profile = fireball, height = 1.6f, castLight = true, moves = true, shape = FirePath.Shape.Line, speed = 9, length = 28, x = 20, y = 1.6f, z = 20 },
            new Shot { label = "Large, burn texture", profile = fireballBurn, height = 1.6f, castLight = true, moves = true, shape = FirePath.Shape.Line, speed = 9, length = 28, x = 20, y = 1.6f, z = 23 },
            new Shot { label = "Large, real 3D", profile = fireball, height = 1.6f, style = VolumeFire.Style.Raymarched, castLight = true, moves = true, shape = FirePath.Shape.Line, speed = 9, length = 28, x = 20, y = 1.6f, z = 26 },
            new Shot { label = "Large, retimed", profile = fireballRetimed, height = 1.6f, castLight = true, moves = true, shape = FirePath.Shape.Line, speed = 9, length = 28, x = 20, y = 1.6f, z = 29 },
            new Shot { label = "Small fireball", profile = fireball, height = 0.6f, castLight = true, moves = true, shape = FirePath.Shape.Line, speed = 16, length = 28, x = 20, y = 1.2f, z = 32 },
            new Shot { label = "Small, burn texture", profile = fireballBurn, height = 0.6f, castLight = true, moves = true, shape = FirePath.Shape.Line, speed = 16, length = 28, x = 20, y = 1.2f, z = 35 },
            new Shot { label = "Small, retimed", profile = fireballRetimed, height = 0.6f, castLight = true, moves = true, shape = FirePath.Shape.Line, speed = 16, length = 28, x = 20, y = 1.2f, z = 37.5f }
        };

        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[FireBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = "Fire Volume",
            tests = "Volume fire: projected and real 3D (raymarched) flames, a lobbed arc and a large and a small fireball.",
            span = new Vector2Int(2, 2),
            depth = 3,
            ramp = true,
            colour = new Color(1f, 0.3f, 0.1f)
        }, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(VolumeGroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(VolumeGroupName).transform;
        group.SetParent(contents, false);
        foreach (Shot shot in shots)
            MakeShot(shot, group, volumeMaterial, raymarchMaterial);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[FireBayBuilder] Done. Place the Fire Volume Bay in Dashboard > Play > Facility, then press Play.");
    }

    // A still fire is signed in front of it; a moving one at the start of its lane.
    private static void MakeShot(Shot shot, Transform parent, Material projectedMaterial, Material raymarchMaterial)
    {
        Vector3 signAt = shot.moves ? new Vector3(RowSignX, FloorTop + 1.2f, shot.z) : new Vector3(shot.x, FloorTop + 0.4f, shot.z - 2.5f);
        MakeSign($"<b>{shot.label}</b>", parent, signAt, 4f, RowSignSize);

        var holder = new GameObject(shot.label).transform;
        holder.SetParent(parent, false);
        holder.localPosition = new Vector3(shot.x, FloorTop + shot.y, shot.z);

        Material material = shot.style == VolumeFire.Style.Raymarched ? raymarchMaterial : projectedMaterial;
        GameObject fire = MakeVolumeFire(shot.profile, shot.style, material, shot.height);
        fire.transform.SetParent(holder, false);
        var lit = new SerializedObject(fire.GetComponent<VolumeFire>());
        lit.FindProperty("castLight").boolValue = shot.castLight;
        lit.ApplyModifiedPropertiesWithoutUndo();
        if (!shot.moves) return;

        var serialized = new SerializedObject(holder.gameObject.AddComponent<FirePath>());
        serialized.FindProperty("shape").enumValueIndex = (int)shot.shape;
        serialized.FindProperty("speed").floatValue = shot.speed;
        serialized.FindProperty("length").floatValue = shot.length;
        serialized.FindProperty("bend").floatValue = shot.bend;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // A fireball: circles born at the centre rather than at a base, big and short-lived, rising little, swept hard
    // by the wind so the head stays round and the tail streams.
    private static void MakeFireball(FlameProfile profile)
    {
        profile.baseHeight = 0f;
        profile.spawnRate = 45;
        profile.lifetime = 0.45f;
        profile.riseSpeed = 0.3f;
        profile.startRadius = new Vector2(0.35f, 0.5f);
        profile.endRadius = 0.05f;
        profile.spread = 0.2f;
        profile.sway = 0.05f;
        profile.eraserRate = 6;
        profile.eraserHeight = 0.05f;
        profile.eraserJitter = 0.3f;
        profile.eraserRise = 0.6f;
        profile.wind = 0.9f;
        profile.windDrag = 1.5f;
        profile.buoyancy = 1.5f;
        profile.spawnPerMetre = 10;
        profile.emberRate = 10;
    }

    private static void BuildMotionBay(string bayName, string groupName, Color colour, string tests, Stand[] columns, Row[] rows, Material cardMaterial, Material volumeMaterial)
    {
        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[FireBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = bayName,
            tests = tests,
            span = new Vector2Int(2, 2),
            depth = 3,
            ramp = true,
            colour = colour
        }, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(groupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(groupName).transform;
        group.SetParent(contents, false);

        foreach (Stand column in columns)
            MakeSign(column.sign, group, new Vector3(column.x, FloorTop + 1.2f, SignRowZ), 7f, ColumnSignSize);

        foreach (Row row in rows)
        {
            MakeSign($"<b>{row.label}</b>", group, new Vector3(RowSignX, FloorTop + 1.2f, row.z), 4f, RowSignSize);
            foreach (Stand column in columns)
                MakeMover(column, row, group, cardMaterial, volumeMaterial);
        }

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[FireBayBuilder] Done. Place the {bayName} Bay in Dashboard > Play > Facility, then press Play.");
    }

    private static void MakeMover(Stand column, Row row, Transform parent, Material cardMaterial, Material volumeMaterial)
    {
        var holder = new GameObject($"{row.label}_{column.x}").transform;
        holder.SetParent(parent, false);
        // A volume fire's origin is its base; a card's pivot is its middle.
        float lift = column.volume ? PathHeight - MovingFireHeight * 0.5f : PathHeight;
        holder.localPosition = new Vector3(column.x, FloorTop + lift, row.z);

        GameObject fire = column.volume
            ? MakeVolumeFire(column.profile, column.style, volumeMaterial, MovingFireHeight)
            : MakeFire("Fire", column.profile, column.source, cardMaterial);
        fire.transform.SetParent(holder, false);
        if (!column.volume) fire.transform.localScale = new Vector3(MovingFireWidth, MovingFireHeight, 1f);
        if (!row.moves) return;

        var serialized = new SerializedObject(holder.gameObject.AddComponent<FirePath>());
        serialized.FindProperty("shape").enumValueIndex = (int)row.shape;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject MakeVolumeFire(FlameProfile profile, VolumeFire.Style style, Material volumeMaterial, float height)
    {
        var fire = new GameObject("VolumeFire");
        var serialized = new SerializedObject(fire.AddComponent<VolumeFire>());
        serialized.FindProperty("profile").objectReferenceValue = profile;
        serialized.FindProperty("style").enumValueIndex = (int)style;
        serialized.FindProperty("height").floatValue = height;
        serialized.FindProperty("sphereMesh").objectReferenceValue = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        serialized.FindProperty("sphereShader").objectReferenceValue = Shader.Find(SphereShaderName);

        serialized.FindProperty("splat").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ComputeShader>(SplatPath);
        if (style != VolumeFire.Style.Spheres)
            serialized.FindProperty("surface").objectReferenceValue = MakeSurface(fire.transform, style, volumeMaterial);

        serialized.ApplyModifiedPropertiesWithoutUndo();
        return fire;
    }

    // Projected draws on a camera-facing quad; Raymarched marches inside a box.
    private static MeshRenderer MakeSurface(Transform fire, VolumeFire.Style style, Material material)
    {
        bool box = style == VolumeFire.Style.Raymarched;
        var surface = new GameObject(box ? "Box" : "Card");
        surface.transform.SetParent(fire, false);
        surface.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(box ? "Cube.fbx" : "Quad.fbx");
        MeshRenderer renderer = surface.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    private static Material Setup(out FlameProfile sun, out FlameProfile wrath)
    {
        Directory.CreateDirectory(DataFolder);
        Directory.CreateDirectory(PrefabFolder);
        AssetDatabase.Refresh();

        Material material = SaveMaterial(MaterialPath, ShaderName);
        sun = Profile("Fire_Sun", null);
        wrath = Profile("Fire_Wrath", MakeWrath);
        SaveFirePrefab("VFX_Fire_Sun", sun, material);
        SaveFirePrefab("VFX_Fire_Wrath", wrath, material);
        return material;
    }

    private static Material SaveMaterial(string path, string shaderName)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = new Material(Shader.Find(shaderName));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // A copy of a profile (with its current tuning) that burns with BurnTexturePath. Made once; later tuning kept.
    private static FlameProfile BurnTwin(FlameProfile source, string name)
    {
        string path = $"{DataFolder}/{name}.asset";
        FlameProfile twin = AssetDatabase.LoadAssetAtPath<FlameProfile>(path);
        if (twin != null) return twin;

        twin = Object.Instantiate(source);
        twin.burnTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(BurnTexturePath);
        if (twin.burnTexture == null) Debug.LogError($"[FireBayBuilder] No burn texture at {BurnTexturePath}");
        AssetDatabase.CreateAsset(twin, path);
        return twin;
    }

    // A copy of a profile (with its current tuning) on the anime timesheet: shape and light on 2s, the death burst on 1s
    // for its first 5 frames. Made once; later tuning kept.
    private static FlameProfile RetimedTwin(FlameProfile source, string name)
    {
        string path = $"{DataFolder}/{name}.asset";
        FlameProfile twin = AssetDatabase.LoadAssetAtPath<FlameProfile>(path);
        if (twin != null) return twin;

        twin = Object.Instantiate(source);
        twin.frameRate = 12;
        twin.burstFrameRate = 24;
        twin.burstHold = 5f / 24f;
        AssetDatabase.CreateAsset(twin, path);
        return twin;
    }

    private static FlameProfile Profile(string name, System.Action<FlameProfile> shape)
    {
        string path = $"{DataFolder}/{name}.asset";
        FlameProfile profile = AssetDatabase.LoadAssetAtPath<FlameProfile>(path);
        if (profile != null) return profile;

        profile = ScriptableObject.CreateInstance<FlameProfile>();
        shape?.Invoke(profile);
        AssetDatabase.CreateAsset(profile, path);
        return profile;
    }

    // Demonic fire: dark ramp, a hot pink-white core, more cut-outs so it reads ragged. A first guess (D02 is WIP).
    private static void MakeWrath(FlameProfile profile)
    {
        profile.coreColor = new Color(1f, 0.7f, 0.75f);
        profile.bodyColor = new Color(0.72f, 0.06f, 0.12f);
        profile.rimColor = new Color(0.16f, 0.02f, 0.07f);
        profile.eraserRate = 16;
        profile.eraseStrength = 2f;
        profile.sway = 0.1f;
        profile.pixelCells = 20;
    }

    private static void SaveFirePrefab(string name, FlameProfile profile, Material material)
    {
        GameObject fire = MakeFire(name, profile, ModelledFire.Source.Flipbook, material);
        PrefabUtility.SaveAsPrefabAsset(fire, $"{PrefabFolder}/{name}.prefab");
        Object.DestroyImmediate(fire);
    }

    private static GameObject MakeFire(string name, FlameProfile profile, ModelledFire.Source source, Material material)
    {
        var fire = new GameObject(name);
        fire.transform.localScale = new Vector3(FireWidth, FireHeight, 1f);
        fire.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

        MeshRenderer renderer = fire.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        var serialized = new SerializedObject(fire.AddComponent<ModelledFire>());
        serialized.FindProperty("profile").objectReferenceValue = profile;
        serialized.FindProperty("source").enumValueIndex = (int)source;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return fire;
    }

    private static void FillBay(BayDefinition bay, FacilityLayout layout, Stand[] stands, Material material)
    {
        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;

        Transform old = contents.Find(StandsName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(StandsName).transform;
        group.SetParent(contents, false);
        foreach (Stand stand in stands)
            MakeStand(stand, group, layout.wallMaterial, material);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void MakeStand(Stand stand, Transform parent, Material pedestalMaterial, Material fireMaterial)
    {
        var holder = new GameObject($"Stand_{stand.source}_{stand.profile.name}").transform;
        holder.SetParent(parent, false);
        holder.localPosition = new Vector3(stand.x, FloorTop, StandZ);

        GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pedestal.name = "Pedestal";
        pedestal.transform.SetParent(holder, false);
        pedestal.transform.localPosition = new Vector3(0, 0.5f, 0);
        pedestal.GetComponent<MeshRenderer>().sharedMaterial = pedestalMaterial;

        GameObject fire = MakeFire("Fire", stand.profile, stand.source, fireMaterial);
        fire.transform.SetParent(holder, false);
        fire.transform.localPosition = new Vector3(0, 1f + FireHeight * 0.5f, 0);

        MakeSign(stand.sign, holder, new Vector3(0, 0.5f, -0.52f), 3.6f, 1.6f);
    }

    private static void MakeSign(string text, Transform parent, Vector3 localPosition, float width, float fontSize)
    {
        var sign = new GameObject("Sign").AddComponent<TextMeshPro>();
        sign.transform.SetParent(parent, false);
        sign.transform.localPosition = localPosition;
        sign.rectTransform.sizeDelta = new Vector2(width, 1f);
        sign.fontSize = fontSize;
        sign.color = SignColour;
        sign.alignment = TextAlignmentOptions.Center;
        sign.text = text;
    }
}
