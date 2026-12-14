using System.Collections.Generic;
using CrabSystem;
using UnityEditor;
using UnityEngine;

// Tools > Crab > VFX > Build Smoke Hybrid Bay. The old anime smoke's 3D form and lighting (lit sphere puffs, toon tones
// cut by the main light across the whole cloud) with the explosions' toon smoke look (ElementDesigns.Boom's mist tones,
// half-Lambert band split, and the Crab/ElementFX dissolve: eaten through the noise cells and from the silhouette in,
// a light edge band, shadow pockets creeping through the same cells). A 2x2 "Smoke Hybrid" Bay, four takes, smooth
// timing. Profiles Smoke_Hybrid_<take> are made once from the Double; later tuning is kept. Goes on the free 2x2 spot
// nearest the Zoo layout's aim; then Dashboard > Play > Facility > Apply.

public static partial class SmokeBayBuilder
{
    private const string CellTexturePath = "Assets/Database/VFX/Generics/Textures/Noise/T_Noise_Coyote07_0117.tga";

    // ElementDesigns.Boom.mist, the explosions' smoke tones.
    private static readonly Color MistLight = new Color(0.37f, 0.34f, 0.35f);
    private static readonly Color MistMid = new Color(0.21f, 0.19f, 0.21f);
    private static readonly Color MistShadow = new Color(0.09f, 0.08f, 0.09f);

    [MenuItem("Tools/Crab/VFX/Build Smoke Hybrid Bay")]
    public static void BuildHybrid()
    {
        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[SmokeBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        SmokeProfile doubleProfile = Profile("Smoke_Big_Double", null);
        SmokeProfile hybrid = Twin(doubleProfile, "Smoke_Hybrid_Double", MakeHybrid);
        SmokeProfile clean = Twin(hybrid, "Smoke_Hybrid_Clean", profile => profile.outlines = false);
        SmokeProfile bomb = Twin(hybrid, "Smoke_Hybrid_Bomb", MakeHybridBomb);
        SmokeProfile cells = Twin(hybrid, "Smoke_Hybrid_Cells", MakeHybridCells);

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = "Smoke Hybrid",
            tests = "The old smoke's lit 3D spheres with the explosion smoke's colours and dissolve. Four takes, smooth timing.",
            span = new Vector2Int(2, 2),
            depth = 3,
            ramp = true,
            colour = new Color(0.5f, 0.48f, 0.5f)
        }, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(GroupName).transform;
        group.SetParent(contents, false);

        MakeSign("<b>1  Hybrid</b>\nThe Double in the explosion smoke's tones,\nfog and lines, dissolving like the explosions", group, new Vector3(10, FloorTop + 1.2f, 4), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Hybrid_Double", at = new Vector2(10, 13) }, group, hybrid);
        MakeSign("<b>2  Hybrid, clean</b>\nAs 1 with no fog and no lines:\nclosest to the explosion smoke", group, new Vector3(30, FloorTop + 1.2f, 4), SignWidth, SignSize);
        MakeSpheres(new Stand { name = "Hybrid_Clean", at = new Vector2(30, 13) }, group, clean);
        MakeSign("<b>3  Hybrid bomb</b>\nA burst every 4 s: each puff rises,\ngrows and dissolves on its own", group, new Vector3(10, FloorTop + 1.2f, 22), SignWidth, SignSize);
        MakeSpheres(new Stand { name = "Hybrid_Bomb", at = new Vector2(10, 31) }, group, bomb);
        MakeSign("<b>4  Hybrid, cells</b>\nAs 1, dissolving through the fire's\ncell noise (Coyote07), puffs dying one by one", group, new Vector3(30, FloorTop + 1.2f, 22), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Hybrid_Cells", at = new Vector2(30, 31) }, group, cells);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        bool placed = Place(bay, layout);
        AssetDatabase.SaveAssets();
        Debug.Log(placed
            ? "[SmokeBayBuilder] Done. Press Apply (or Rebuild All) in Dashboard > Play > Facility, then Play. The dissolve comes at the end of each 15 s deploy."
            : "[SmokeBayBuilder] Built, but no free 2x2 spot on the Zoo layout: place the Smoke Hybrid Bay by hand.");
    }

    // Tools > Crab > VFX > Build Smoke Morph Bay. The Hybrid (take 1) four times with the puffs' shape morphed, so they
    // read less like perfect balls: broad slow lumps, a squash and stretch breathing along each puff's own turning axis,
    // both, and both stronger. A 2x2 "Smoke Morph" Bay on the free spot nearest the aim. Profiles Smoke_Hybrid_Morph_<take>, made
    // once from Smoke_Hybrid_Double; later tuning is kept.
    [MenuItem("Tools/Crab/VFX/Build Smoke Morph Bay")]
    public static void BuildMorph()
    {
        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[SmokeBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        SmokeProfile hybrid = Twin(Profile("Smoke_Big_Double", null), "Smoke_Hybrid_Double", MakeHybrid);
        SmokeProfile lumps = Twin(hybrid, "Smoke_Hybrid_Morph_Lumps", profile => Morph(profile, 0.12f, 0.8f, 0.06f, 0f));
        SmokeProfile squash = Twin(hybrid, "Smoke_Hybrid_Morph_Squash", profile => Morph(profile, 0f, 0.8f, 0.12f, 0.15f));
        SmokeProfile both = Twin(hybrid, "Smoke_Hybrid_Morph_Both", profile => Morph(profile, 0.1f, 0.8f, 0.08f, 0.12f));
        SmokeProfile bold = Twin(hybrid, "Smoke_Hybrid_Morph_Bold", profile => Morph(profile, 0.2f, 1.1f, 0.1f, 0.2f));

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = "Smoke Morph",
            tests = "The Hybrid smoke with procedurally morphed puffs (lumps, squash and stretch) so they read less uniform. Four takes, smooth timing.",
            span = new Vector2Int(2, 2),
            depth = 3,
            ramp = true,
            colour = new Color(0.52f, 0.48f, 0.52f)
        }, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(GroupName).transform;
        group.SetParent(contents, false);

        MakeSign("<b>1  Lumps</b>\nHybrid with broad slow lumps\n(0.12 radii, 0.8 cells)", group, new Vector3(10, FloorTop + 1.2f, 4), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Hybrid_Morph_Lumps", at = new Vector2(10, 13) }, group, lumps);
        MakeSign("<b>2  Squash</b>\nHybrid, each puff squashing and stretching\nalong its own turning axis (0.15)", group, new Vector3(30, FloorTop + 1.2f, 4), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Hybrid_Morph_Squash", at = new Vector2(30, 13) }, group, squash);
        MakeSign("<b>3  Both</b>\nLumps 0.1 + squash 0.12", group, new Vector3(10, FloorTop + 1.2f, 22), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Hybrid_Morph_Both", at = new Vector2(10, 31) }, group, both);
        MakeSign("<b>4  Bold</b>\nLumps 0.2 + squash 0.2,\nmore lobes", group, new Vector3(30, FloorTop + 1.2f, 22), SignWidth, SignSize);
        MakeSmoke(new Stand { name = "Hybrid_Morph_Bold", at = new Vector2(30, 31) }, group, bold);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        bool placed = Place(bay, layout);
        AssetDatabase.SaveAssets();
        Debug.Log(placed
            ? "[SmokeBayBuilder] Done. Press Apply (or Rebuild All) in Dashboard > Play > Facility, then Play."
            : "[SmokeBayBuilder] Built, but no free 2x2 spot on the Zoo layout: place the Smoke Morph Bay by hand.");
    }

    private static void Morph(SmokeProfile profile, float amount, float cells, float speed, float stretch)
    {
        profile.morphAmount = amount;
        profile.morphCells = cells;
        profile.morphSpeed = speed;
        profile.morphStretch = stretch;
    }

    // The Double's form and light, the explosion smoke's look: mist tones split like ElementFX's half-Lambert bands
    // (bright from 0.7, mid from 0.35, so light from facing 0.4 and shadow under -0.3), fog tinted to match, and the
    // anime dissolve through the cloud noise the explosion smoke uses, one repeat across a puff.
    private static void MakeHybrid(SmokeProfile profile)
    {
        profile.timing = new CrabSystem.FrameTiming();
        profile.puffOvershoot = 0;
        profile.lightColor = MistLight;
        profile.midColor = MistMid;
        profile.shadowColor = MistShadow;
        profile.lightStep = 0.4f;
        profile.shadowStep = -0.3f;
        profile.fogColor = new Color(0.3f, 0.28f, 0.29f);
        profile.fogOpacity = 0.6f;
        profile.fadeTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(FadeTexturePath);
        profile.fadeTextureScale = 0.5f;
        profile.animeDissolve = true;
        profile.dissolveNoise = 0.6f;
        profile.dissolveEdge = 0.06f;
        profile.dissolveEdgeColor = MistLight;
        profile.dissolveStagger = 0.5f;
        profile.sweep = Vector2.zero; // no shadow pockets: they read as animal spots on the big spheres
        profile.sweepDepth = 0.4f;
        if (profile.fadeTexture == null) Debug.LogError($"[SmokeBayBuilder] No fade texture at {FadeTexturePath}");
    }

    // Like the explosions' smoke balls: a burst thrown out, braked, rising and swelling, each puff dissolving over the
    // last 45% of its own life with the pockets growing all the while. No deploy, no stream.
    private static void MakeHybridBomb(SmokeProfile profile)
    {
        profile.deploy = false;
        profile.spawnRate = 0;
        profile.burstCount = 14;
        profile.burstSpeed = 3.5f;
        profile.burstInterval = 4;
        profile.lifetime = 3.6f;
        profile.lifeJitter = 0.3f;
        profile.startRadius = new Vector2(0.5f, 0.7f);
        profile.endRadius = new Vector2(1.6f, 2f);
        profile.growthPower = 2.5f;
        profile.riseSpeed = 1.2f;
        profile.drag = 2.2f;
        profile.cohesion = 0.3f;
        profile.dissolveFrom = 0.55f;
    }

    // The fire's cells (Gregory Oliveira's carve texture) for the dissolve, and the puffs dissolving more one after
    // another.
    private static void MakeHybridCells(SmokeProfile profile)
    {
        profile.fadeTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(CellTexturePath);
        profile.dissolveEdge = 0.08f;
        profile.dissolveStagger = 0.7f;
        if (profile.fadeTexture == null) Debug.LogError($"[SmokeBayBuilder] No cell texture at {CellTexturePath}");
    }

    // Spheres only, no fog box.
    private static void MakeSpheres(Stand stand, Transform parent, SmokeProfile profile)
    {
        var smoke = new GameObject($"Smoke_{stand.name}");
        smoke.transform.SetParent(parent, false);
        smoke.transform.localPosition = new Vector3(stand.at.x, FloorTop, stand.at.y);

        var serialized = new SerializedObject(smoke.AddComponent<AnimeSmoke>());
        serialized.FindProperty("profile").objectReferenceValue = profile;
        serialized.FindProperty("style").enumValueIndex = (int)AnimeSmoke.Style.Spheres;
        serialized.FindProperty("sphereShader").objectReferenceValue = Shader.Find(SphereShaderName);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // On the free spot nearest the layout's aim (FacilityEdits.PlaceFree). Already placed or shelved: left alone.
    private static bool Place(BayDefinition bay, FacilityLayout layout) => FacilityEdits.PlaceFree(bay, layout);
}
