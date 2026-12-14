using System.IO;
using CrabSystem;
using TMPro;
using UnityEditor;
using UnityEngine;

// Tools > Crab > VFX > Build Smoke Bay. A 2x4 "Smoke" Bay for Crxb's pick: the double-size deployed smoke grenade,
// spheres in fog (AnimeSmoke B) with softer joins. Four signed stands in the front half, each a variant of it. Every
// stand has its own profile, Smoke_Big_<variant>, made from the grenade plus the variant's tweak. The back half holds
// each variant retimed (Smoke_Big_<variant>_Retimed, skill anime-animation-timing) straight behind it: the pop on 2s
// with a small overshoot, the body on 3s, the last holds on 4s as it comes loose. Place the Bay from Dashboard > Play >
// Facility (Rebuild All after the span grew). Re-running rebuilds the stands; profiles that already exist keep their
// tuning. Select a profile asset in play to tune that stand live.

public static partial class SmokeBayBuilder
{
    private const string Root = "Assets/_Staging/AnimeSmoke";
    private const string DataFolder = Root + "/Data";
    private const string LayoutPath = "Assets/Database/Facility/FacilityLayout_Zoo.asset";
    private const string SplatPath = "Assets/_Staging/ModelledFire/Shaders/FireVolume.compute";
    private const string SphereShaderName = "Crab/SmokeSphere";
    private const string GroupName = "SmokeStands";
    private const string FadeTexturePath = "Assets/Database/VFX/Generics/Textures/Noise/T_Noise_Coyote00_0155.tga";
    private const float RetimedRow = 40f;
    private const float PopOvershoot = 2f;

    private const float FloorTop = 1f;
    private const float SignSize = 2.2f;
    private const float SignWidth = 9f;
    private static readonly Color SignColour = new Color(0.15f, 0.15f, 0.15f);

    private const string FogMaterial = "Smoke_Fog";
    private const string FogShader = "Crab/SmokeFog";

    private struct Stand
    {
        public string name;
        public Vector2 at;
        public Vector2 signAt;
        public string sign;
        public System.Action<SmokeProfile> tweak;
    }

    private static readonly Stand[] Stands =
    {
        new Stand { name = "Double", at = new Vector2(10, 13), signAt = new Vector2(10, 4), tweak = null,
            sign = "<b>1  Double</b>\nThe pick: 3.2 m main body + 6 satellites\nMid ones on the ground, small ones stacked" },
        new Stand { name = "MoreSatellites", at = new Vector2(30, 13), signAt = new Vector2(30, 4), tweak = MakeMoreSatellites,
            sign = "<b>2  More satellites</b>\nAs 1, with 9 satellites" },
        new Stand { name = "Lazy", at = new Vector2(10, 31), signAt = new Vector2(10, 22), tweak = MakeLazy,
            sign = "<b>3  Lazy</b>\nGentler puff (0.9 s), longer settle (6 s)\nSlower roll (2-6 deg/s)" },
        new Stand { name = "LongFade", at = new Vector2(30, 31), signAt = new Vector2(30, 22), tweak = MakeLongFade,
            sign = "<b>4  Long fade</b>\nComes loose over the last 45%\nDrifts apart slower" }
    };

    [MenuItem("Tools/Crab/VFX/Build Smoke Bay")]
    public static void Build()
    {
        Directory.CreateDirectory(DataFolder);
        AssetDatabase.Refresh();

        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[SmokeBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = "Smoke",
            tests = "Big anime smoke grenade, spheres in fog with softer joins: a main body sunk in the ground, satellites settled round it, small ones stacked on top, coming loose and fading as it dies. Four variants, each with its retimed twin behind it.",
            span = new Vector2Int(2, 4),
            depth = 3,
            ramp = true,
            colour = new Color(0.62f, 0.64f, 0.72f)
        }, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(GroupName).transform;
        group.SetParent(contents, false);

        foreach (Stand stand in Stands)
        {
            MakeSign(stand.sign, group, new Vector3(stand.signAt.x, FloorTop + 1.2f, stand.signAt.y), SignWidth, SignSize);
            MakeSmoke(stand, group);
            MakeRetimed(stand, group);
        }

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[SmokeBayBuilder] Done. Place the Smoke Bay in Dashboard > Play > Facility, then press Play.");
    }

    // Tools > Crab > VFX > Build Smoke Fade Bay. The pick (Double) as it is, beside a copy that dies through a VFX
    // Generics noise texture instead of the dither: holes open through each puff in clean cells, rimmed in shadow.
    // Same profile otherwise, so the fade is the only difference. The copy is made once; later tuning is kept.
    [MenuItem("Tools/Crab/VFX/Build Smoke Fade Bay")]
    public static void BuildFade()
    {
        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[SmokeBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        SmokeProfile doubleProfile = Profile("Smoke_Big_Double", null);
        SmokeProfile noiseFade = FadeTwin(doubleProfile, "Smoke_Big_Double_NoiseFade");

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = "Smoke Fade",
            tests = "The Double smoke grenade dying two ways: the ordered dither (as now) beside a noise-texture dissolve.",
            span = new Vector2Int(2, 2),
            depth = 3,
            ramp = true,
            colour = new Color(0.55f, 0.58f, 0.70f)
        }, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(GroupName).transform;
        group.SetParent(contents, false);
        MakeSign("<b>Dither fade</b>\nDouble as it is", group, new Vector3(10, FloorTop + 1.2f, 8), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Double", at = new Vector2(10, 22) }, group, doubleProfile);
        MakeSign("<b>Noise fade</b>\nDouble, dying through T_Noise_Coyote00_0155", group, new Vector3(30, FloorTop + 1.2f, 8), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Double_NoiseFade", at = new Vector2(30, 22) }, group, noiseFade);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[SmokeBayBuilder] Done. Place the Smoke Fade Bay in Dashboard > Play > Facility, then press Play. The fade comes at the end of each 15 s deploy.");
    }

    // Tools > Crab > VFX > Build Smoke Pillar Bay. The drawn smoke pillar loop (a chain of puffs tweened up a column,
    // held on 3s) two ways, for Crxb's pick. 1 adds it to the Double as a plume rising out of the main body (the
    // feature); 2 to 4 are a pillar of its own made from the Double's look (the variant): standing, carried back and
    // forth so the column trails behind, and smooth instead of on 3s. The back half (2x4 Bay; Rebuild All after the span
    // grew) holds each stand retimed straight behind it: the plume on the cloud's timesheet, the pillars modulated (each
    // puff on 2s off the base, 3s up the column, 4s shrinking at the top), and the smooth one on 2s. Profiles are made
    // once; later tuning is kept.
    [MenuItem("Tools/Crab/VFX/Build Smoke Pillar Bay")]
    public static void BuildPillar()
    {
        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[SmokeBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        SmokeProfile doubleProfile = Profile("Smoke_Big_Double", null);
        SmokeProfile plume = Twin(doubleProfile, "Smoke_Big_Double_Plume", MakePlume);
        SmokeProfile pillar = Twin(doubleProfile, "Smoke_Pillar", MakePillar);
        SmokeProfile smooth = Twin(pillar, "Smoke_Pillar_Smooth", profile => profile.chainFrameRate = 0);
        SmokeProfile plumeRetimed = Twin(plume, "Smoke_Big_Double_Plume_Retimed", RetimePlume);
        SmokeProfile pillarRetimed = Twin(pillar, "Smoke_Pillar_Retimed", ModulateChain);
        SmokeProfile smoothRetimed = Twin(smooth, "Smoke_Pillar_Smooth_Retimed", profile => profile.chainFrameRate = 12);

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = "Smoke Pillar",
            tests = "The drawn smoke pillar loop: a chain of puffs rising and growing up a column, held on 3s. As a plume on the Double grenade, and as a pillar of its own (standing, trailing, smooth). Each with its retimed twin behind it.",
            span = new Vector2Int(2, 4),
            depth = 6,
            ramp = true,
            colour = new Color(0.58f, 0.60f, 0.72f)
        }, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(GroupName).transform;
        group.SetParent(contents, false);
        MakeSign("<b>1  Plume (feature)</b>\nThe Double, venting a pillar chain\nSmoke_Big_Double_Plume", group, new Vector3(10, FloorTop + 1.2f, 4), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Double_Plume", at = new Vector2(10, 13) }, group, plume);
        MakeSign("<b>2  Pillar (variant)</b>\n32 puffs zigzagging up, 14 s climb, on 3s\nSlow dither + break-up at the top", group, new Vector3(30, FloorTop + 1.2f, 4), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Pillar", at = new Vector2(30, 13) }, group, pillar);
        MakeSign("<b>3  Pillar, moving</b>\nAs 2, carried back and forth:\nthe column trails behind", group, new Vector3(10, FloorTop + 1.2f, 22), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Pillar_Trail", at = new Vector2(10, 31) }, group, pillar)
            .AddComponent<SmokeShuttle>();
        MakeSign("<b>4  Pillar, smooth</b>\nAs 2, not held on 3s\nSmoke_Pillar_Smooth", group, new Vector3(30, FloorTop + 1.2f, 22), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Pillar_Smooth", at = new Vector2(30, 31) }, group, smooth);

        float back = RetimedRow;
        MakeSign("<b>1  Plume, retimed</b>\nPop on 2s with overshoot, body on 3s,\nlast holds on 4s; the chain rides the same clock", group, new Vector3(10, FloorTop + 1.2f, 4 + back), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Double_Plume_Retimed", at = new Vector2(10, 13 + back) }, group, plumeRetimed);
        MakeSign("<b>2  Pillar, retimed</b>\nModulated: each puff on 2s off the base,\n3s up the column, 4s shrinking away", group, new Vector3(30, FloorTop + 1.2f, 4 + back), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Pillar_Retimed", at = new Vector2(30, 13 + back) }, group, pillarRetimed);
        MakeSign("<b>3  Pillar, moving, retimed</b>\nAs 2 retimed, carried back and forth", group, new Vector3(10, FloorTop + 1.2f, 22 + back), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Pillar_Trail_Retimed", at = new Vector2(10, 31 + back) }, group, pillarRetimed)
            .AddComponent<SmokeShuttle>();
        MakeSign("<b>4  Pillar, on 2s</b>\nAs 4, held on 2s instead of smooth", group, new Vector3(30, FloorTop + 1.2f, 22 + back), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Pillar_Smooth_Retimed", at = new Vector2(30, 31 + back) }, group, smoothRetimed);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[SmokeBayBuilder] Done. Place the Smoke Pillar Bay in Dashboard > Play > Facility, then press Play.");
    }

    // The Double venting a chain from its main body: it rises out of the top on each deploy and dies with the cloud.
    private static void MakePlume(SmokeProfile profile)
    {
        profile.chainLinks = 8;
        profile.chainHeight = 11;
        profile.chainTrip = 4;
        profile.chainRadius = new Vector2(1f, 2.4f);
    }

    // The Double's look with no cloud: no deploy, no stream, no bursts, only the chain. Thirty-two puffs packed up a tall,
    // upright column, each 32 degrees off the one below, of varied size and growth, left, right, left, each taking fourteen seconds to climb, then dying slowly like the clouds: the dither
    // and a break-up through the Generics noise together.
    private static void MakePillar(SmokeProfile profile)
    {
        profile.deploy = false;
        profile.spawnRate = 0;
        profile.burstCount = 0;
        profile.burstInterval = 0;
        profile.chainLinks = 32;
        profile.chainHeight = 24;
        profile.chainTrip = 14;
        profile.chainRadius = new Vector2(0.9f, 2.8f);
        profile.chainEase = 1.3f;
        profile.chainFadeTop = 0.12f;
        profile.chainDissolve = 0.45f;
        profile.chainSway = 0.3f;
        profile.chainJitter = 0.25f;
        profile.chainLean = Vector3.zero;
        profile.chainWaves = 2;
        profile.chainSwaySpeed = 0.08f;
        profile.chainAlternate = 32;
        profile.chainSizeVariance = 0.3f;
        profile.chainGrowthVariance = 0.6f;
        profile.fadeTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(FadeTexturePath);
    }

    // The variant's twin, behind it: its profile copied (made once, later tuning kept) and given the anime timesheet.
    private static void MakeRetimed(Stand stand, Transform parent)
    {
        SmokeProfile source = Profile($"Smoke_Big_{stand.name}", stand.tweak);
        SmokeProfile retimed = Twin(source, $"Smoke_Big_{stand.name}_Retimed", RetimeCloud);
        string title = stand.sign.Substring(0, stand.sign.IndexOf("</b>"));
        MakeSign($"{title}, retimed</b>\nPop on 2s with overshoot, body on 3s,\nlast holds on 4s as it comes loose", parent,
            new Vector3(stand.signAt.x, FloorTop + 1.2f, stand.signAt.y + RetimedRow), SignWidth, SignSize);
        MakeSmoke(new Stand { name = $"{stand.name}_Retimed", at = new Vector2(stand.at.x, stand.at.y + RetimedRow) }, parent, retimed);
    }

    // A deployed cloud's timesheet (rhythm): the fast puff on 2s, thrown a little past its share and back; the settle,
    // roll and drift on 3s; the last half of the dying fade on 4s, so it comes loose in fewer, longer holds. No shrink:
    // the fade itself is unchanged.
    private static void RetimeCloud(SmokeProfile profile)
    {
        profile.puffOvershoot = PopOvershoot;
        profile.timing.Set(12, 8, 8, 6);
        profile.timing.bodyAt = profile.puffTime / profile.duration;
        profile.timing.fadeAt = 1f - profile.fadeOut;
        profile.timing.endAt = 1f - profile.fadeOut * 0.5f;
    }

    // The plume rides the cloud's clock instead of holding on its own 3s, so the cloud and the column step together.
    private static void RetimePlume(SmokeProfile profile)
    {
        RetimeCloud(profile);
        profile.chainFrameRate = 0;
    }

    // Each link holds on the rate for its share of the trip: 2s while it pops off the base, 3s up the column, 4s as it
    // shrinks away at the top. One clock, so the 2s and 4s beats land together.
    private static void ModulateChain(SmokeProfile profile)
    {
        profile.chainTiming.Set(12, 8, 8, 6);
        profile.chainTiming.bodyAt = 0.15f;
        profile.chainTiming.fadeAt = 0.5f;
        profile.chainTiming.endAt = 1f - profile.chainFadeTop;
    }

    // A copy of a profile with a tweak, made once: if it already exists its tuning is kept.
    private static SmokeProfile Twin(SmokeProfile source, string name, System.Action<SmokeProfile> tweak)
    {
        string path = $"{DataFolder}/{name}.asset";
        SmokeProfile twin = AssetDatabase.LoadAssetAtPath<SmokeProfile>(path);
        if (twin != null) return twin;

        twin = Object.Instantiate(source);
        tweak(twin);
        AssetDatabase.CreateAsset(twin, path);
        return twin;
    }

    private static SmokeProfile FadeTwin(SmokeProfile source, string name)
    {
        return Twin(source, name, twin =>
        {
            twin.fadeTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(FadeTexturePath);
            if (twin.fadeTexture == null) Debug.LogError($"[SmokeBayBuilder] No fade texture at {FadeTexturePath}");
        });
    }

    // The pick, every stand's base: the double-size deployed smoke grenade with softer joins. A main body on the ground and
    // satellites round it, all puffing out together, held for fifteen seconds, then three seconds before it deploys
    // again.
    private static void MakeGrenade(SmokeProfile profile)
    {
        profile.deploy = true;
        profile.spawnRate = 0;
        profile.burstInterval = 3;
        profile.endRadius = new Vector2(3f, 3.4f);
        profile.fadeOut = 0.3f;
        profile.merge = 0.45f;
    }

    private static void MakeMoreSatellites(SmokeProfile profile)
    {
        profile.satellites = 9;
    }

    private static void MakeLazy(SmokeProfile profile)
    {
        profile.puffTime = 0.9f;
        profile.settleTime = 6;
        profile.rollSpeed = new Vector2(2, 6);
    }

    private static void MakeLongFade(SmokeProfile profile)
    {
        profile.fadeOut = 0.45f;
        profile.dissipate = 0.3f;
    }

    private static void MakeSmoke(Stand stand, Transform parent)
    {
        MakeSmoke(stand, parent, Profile($"Smoke_Big_{stand.name}", stand.tweak));
    }

    private static GameObject MakeSmoke(Stand stand, Transform parent, SmokeProfile profile)
    {
        var smoke = new GameObject($"Smoke_{stand.name}");
        smoke.transform.SetParent(parent, false);
        smoke.transform.localPosition = new Vector3(stand.at.x, FloorTop, stand.at.y);

        var serialized = new SerializedObject(smoke.AddComponent<AnimeSmoke>());
        serialized.FindProperty("profile").objectReferenceValue = profile;
        serialized.FindProperty("style").enumValueIndex = (int)AnimeSmoke.Style.SpheresInFog;
        serialized.FindProperty("sphereShader").objectReferenceValue = Shader.Find(SphereShaderName);
        serialized.FindProperty("splat").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ComputeShader>(SplatPath);
        serialized.FindProperty("surface").objectReferenceValue = MakeFogBox(smoke.transform);

        serialized.ApplyModifiedPropertiesWithoutUndo();
        return smoke;
    }

    private static MeshRenderer MakeFogBox(Transform smoke)
    {
        var surface = new GameObject("FogBox");
        surface.transform.SetParent(smoke, false);
        surface.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        MeshRenderer renderer = surface.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = SaveMaterial($"{Root}/{FogMaterial}.mat", FogShader);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    private static Material SaveMaterial(string path, string shaderName)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = new Material(Shader.Find(shaderName));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static SmokeProfile Profile(string name, System.Action<SmokeProfile> tweak)
    {
        string path = $"{DataFolder}/{name}.asset";
        SmokeProfile profile = AssetDatabase.LoadAssetAtPath<SmokeProfile>(path);
        if (profile != null) return profile;

        profile = ScriptableObject.CreateInstance<SmokeProfile>();
        MakeGrenade(profile);
        tweak?.Invoke(profile);
        AssetDatabase.CreateAsset(profile, path);
        return profile;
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
