using System.IO;
using CrabSystem;
using TMPro;
using UnityEditor;
using UnityEngine;

// Tools > Crab > VFX > Build Explosion Bay. A 2x4 "Explosion" Bay for Crxb's pick: four signed stands in the front half,
// each an AnimeExplosion with its own profile, Explosion_<take>, made from the defaults plus the take's tweak. All four
// carve and dissolve through the VFX Generics cellular noise T_Noise_Coyote07_0117. The back half holds each take
// retimed (Explosion_<take>_Retimed, skill anime-animation-timing) straight behind it: a 4-frame wind-up, a big first
// drawing, the blast on 1s with a spring overshoot, the body on 2s, the dissolve on 3s then 4s. Place the Bay from
// Dashboard > Play > Facility (Rebuild All after the span grew). Re-running rebuilds the stands; profiles that already
// exist keep their tuning. Select a profile asset in play to tune that stand live.

public static class ExplosionBayBuilder
{
    private const string Root = "Assets/_Staging/AnimeExplosion";
    private const string DataFolder = Root + "/Data";
    private const string LayoutPath = "Assets/Database/Facility/FacilityLayout_Zoo.asset";
    private const string SphereShaderName = "Crab/ExplosionSphere";
    private const string CarveTexturePath = "Assets/Database/VFX/Generics/Textures/Noise/T_Noise_Coyote07_0117.tga";
    private const string GroupName = "ExplosionStands";
    private const float RetimedRow = 40f;
    private const float WindUp = 4f / 24f;
    private const float FirstDrawing = 0.45f;
    private const float BlastEnds = 0.25f;

    private const float FloorTop = 1f;
    private const float SignSize = 2.2f;
    private const float SignWidth = 9f;
    private static readonly Color SignColour = new Color(0.15f, 0.15f, 0.15f);

    private struct Stand
    {
        public string name;
        public Vector2 at;
        public Vector2 signAt;
        public string sign;
        public System.Action<ExplosionProfile> tweak;
    }

    private static readonly Stand[] Stands =
    {
        new Stand { name = "Puff", at = new Vector2(10, 13), signAt = new Vector2(10, 4), tweak = MakePuff,
            sign = "<b>1  Puff</b>\nThe smoke tech, blasted: clean toon spheres\nWhole puffs cool to smoke, noise dissolve" },
        new Stand { name = "Carved", at = new Vector2(30, 13), signAt = new Vector2(30, 4), tweak = null,
            sign = "<b>2  Carved</b>\nGregory's look: noise pockets, shadows\nshifted to the light, smoke crusts over" },
        new Stand { name = "BigSmoke", at = new Vector2(10, 31), signAt = new Vector2(10, 22), tweak = MakeBigSmoke,
            sign = "<b>3  Big smoke</b>\nAs 2, flipbook timing: 16 puffs, longer fire,\nbig rising smoke, long fade (7 s)" },
        new Stand { name = "Snappy", at = new Vector2(30, 31), signAt = new Vector2(30, 22), tweak = MakeSnappy,
            sign = "<b>4  Snappy</b>\nAs 2, a game hit: harder blast, quick cool,\ngone in 2.2 s" }
    };

    [MenuItem("Tools/Crab/VFX/Build Explosion Bay")]
    public static void Build()
    {
        Directory.CreateDirectory(DataFolder);
        AssetDatabase.Refresh();

        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[ExplosionBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = "Explosion",
            tests = "Anime explosions from the smoke tech: a blast of sticky toon spheres cooling from fire to smoke and dissolving. Four takes, each with its retimed twin behind it.",
            span = new Vector2Int(2, 4),
            depth = 3,
            ramp = true,
            colour = new Color(0.78f, 0.58f, 0.48f)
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
            MakeSign(stand.sign, group, new Vector3(stand.signAt.x, FloorTop + 1.2f, stand.signAt.y));
            MakeExplosion(stand, group);
            MakeRetimed(stand, group);
        }

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[ExplosionBayBuilder] Done. Place the Explosion Bay in Dashboard > Play > Facility, then press Play.");
    }

    // The take's twin, behind it: its profile copied (made once, later tuning kept) and given the anime timesheet.
    private static void MakeRetimed(Stand stand, Transform parent)
    {
        ExplosionProfile source = Profile($"Explosion_{stand.name}", stand.tweak);
        ExplosionProfile retimed = Twin(source, $"Explosion_{stand.name}_Retimed");
        string title = stand.sign.Substring(0, stand.sign.IndexOf("</b>"));
        MakeSign($"{title}, retimed</b>\nWind-up, blast on 1s with spring overshoot,\nbody on 2s, dissolve on 3s then 4s", parent,
            new Vector3(stand.signAt.x, FloorTop + 1.2f, stand.signAt.y + RetimedRow));
        Place($"Explosion_{stand.name}_Retimed", retimed, new Vector2(stand.at.x, stand.at.y + RetimedRow), parent);
    }

    private static ExplosionProfile Twin(ExplosionProfile source, string name)
    {
        string path = $"{DataFolder}/{name}.asset";
        ExplosionProfile twin = AssetDatabase.LoadAssetAtPath<ExplosionProfile>(path);
        if (twin != null) return twin;

        twin = Object.Instantiate(source);
        Retime(twin);
        AssetDatabase.CreateAsset(twin, path);
        return twin;
    }

    // Crescendo, impulse, dissipation: the core pulls in for 4 frames on 1s, the eye jumps to a big first drawing, the
    // spring throws it past full size and back in a few held poses; the body slows onto 2s, the dissolve holds on 3s
    // and the last holds lengthen to 4s. The peak lands well inside the first quarter of the life.
    private static void Retime(ExplosionProfile profile)
    {
        profile.anticipation = WindUp;
        profile.blastStart = FirstDrawing;
        profile.springFrequency = 2.2f;
        profile.springDamping = 0.4f;
        profile.springResponse = 1.5f;
        profile.timing.Set(24, 12, 8, 6);
        profile.timing.bodyAt = BlastEnds / profile.duration;
        profile.timing.fadeAt = 1f - profile.fadeOut;
        profile.timing.endAt = 1f - profile.fadeOut * 0.4f;
    }

    private static void MakePuff(ExplosionProfile profile)
    {
        profile.carve = 0;
        profile.shadowShift = 0;
        profile.crust = 0;
        profile.pocketGlow = 0;
        profile.glow = 1.1f;
    }

    private static void MakeBigSmoke(ExplosionProfile profile)
    {
        profile.satellites = 16;
        profile.radius = new Vector2(1.5f, 1.7f);
        profile.coolStart = 0.9f;
        profile.coolTime = 1.8f;
        profile.smokeGrowth = 1.7f;
        profile.riseSpeed = 1.6f;
        profile.duration = 7;
        profile.fadeOut = 0.45f;
    }

    private static void MakeSnappy(ExplosionProfile profile)
    {
        profile.blastSpeed = new Vector2(7, 12);
        profile.drag = 8;
        profile.blastTime = 0.14f;
        profile.overshoot = 1.25f;
        profile.settleTime = 0.3f;
        profile.coolStart = 0.25f;
        profile.coolTime = 0.5f;
        profile.duration = 2.2f;
        profile.fadeOut = 0.45f;
        profile.interval = 1;
    }

    private static void MakeExplosion(Stand stand, Transform parent)
    {
        Place($"Explosion_{stand.name}", Profile($"Explosion_{stand.name}", stand.tweak), stand.at, parent);
    }

    private static void Place(string name, ExplosionProfile profile, Vector2 at, Transform parent)
    {
        var explosion = new GameObject(name);
        explosion.transform.SetParent(parent, false);
        explosion.transform.localPosition = new Vector3(at.x, FloorTop, at.y);

        var serialized = new SerializedObject(explosion.AddComponent<AnimeExplosion>());
        serialized.FindProperty("profile").objectReferenceValue = profile;
        serialized.FindProperty("sphereShader").objectReferenceValue = Shader.Find(SphereShaderName);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static ExplosionProfile Profile(string name, System.Action<ExplosionProfile> tweak)
    {
        string path = $"{DataFolder}/{name}.asset";
        ExplosionProfile profile = AssetDatabase.LoadAssetAtPath<ExplosionProfile>(path);
        if (profile != null) return profile;

        profile = ScriptableObject.CreateInstance<ExplosionProfile>();
        profile.carveTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(CarveTexturePath);
        if (profile.carveTexture == null) Debug.LogError($"[ExplosionBayBuilder] No carve texture at {CarveTexturePath}");
        tweak?.Invoke(profile);
        AssetDatabase.CreateAsset(profile, path);
        return profile;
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
}
