using System.Collections.Generic;
using System.IO;
using CrabSystem;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Tools > Crab > VFX > Build Anime FX Bay. A 2x2 "Anime FX" Bay for Crxb's pick: eight stands, each KatanaGirl
// attacking a training dummy (or dodging, stand 5) on a loop with one of the anime effects firing from her clip's
// Strike event, cycling its takes one move at a time; the stand's label names the take showing. Walk up to a stand
// to run it: only the stand nearest the camera plays, so screen effects never overlap.
//
//   1 Impact frames   2 Focus and speed lines   3 Hit sparks   4 Dust and debris
//   5 Afterimages     6 Colour washes           7 Punch-ins    8 All together (take n of each)
//
// Also adds AnimeScreenFeature to PC_Renderer if it is missing, makes the spark, chip and ghost materials and the
// dust profiles in _Staging/AnimeFX/Data (made once, later tuning kept), and slots the Bay into the Zoo layout at a
// free cell. Re-running rebuilds the stands. Then Rebuild All in Dashboard > Play > Facility and press Play.

public static class AnimeFXBayBuilder
{
    private const string Root = "Assets/_Staging/AnimeFX";
    private const string DataFolder = Root + "/Data";
    private const string LayoutPath = "Assets/Database/Facility/FacilityLayout_Zoo.asset";
    private const string RendererPath = "Assets/Settings/PC_Renderer.asset";
    private const string ModelPath = "Assets/Database/Characters/KatanaGirl/KatanaGirl_Model.prefab";
    private const string DummyPath = "Assets/Database/Characters/TargetDummy/training_dummy.fbx";
    private const string DummyMaterialPath = "Assets/Database/Characters/TargetDummy/TargetDummyFT.mat";
    private const string ClipFolder = "Assets/Database/Animation/Humanoid/Animations/";
    private const string Masks = "Assets/Database/VFX/Generics/Textures/_ToonCandidates/Masks/";
    private const string Trails = "Assets/Database/VFX/Generics/Textures/_ToonCandidates/Trails/";
    private const string NoisePath = "Assets/Database/VFX/Generics/Textures/Noise/T_Noise_Coyote07_0117.tga";
    private const string GroupName = "AnimeStands";
    private const string BayName = "Anime FX";
    private static readonly Vector2Int PreferredCell = new Vector2Int(14, 9);

    private const float FloorTop = 1f;
    private const float Reach = 1.0f;
    private const float SignSize = 2.2f;
    private const float SignWidth = 9f;
    private const float SignBack = 6f;
    private static readonly Color SignColour = new Color(0.15f, 0.15f, 0.15f);

    private delegate AnimeEffect[] Fit(GameObject stand);

    private struct Stand
    {
        public string title;
        public string about;
        public Vector2 at;
        public bool dodge;
        public Fit tested;
        public Fit context;
    }

    private static readonly Stand[] Stands =
    {
        new Stand { title = "1  Impact frames", at = new Vector2(6, 14), tested = s => One(AddImpact(s)), context = s => One(AddSpark(s)),
            about = "Ink and inverted drawings on 1s at the Strike,\nthen a hard cut to colour. A: ink  B: ink and\nnegative flicker  C: invert into red  D: white, ink" },
        new Stand { title = "2  Focus and speed lines", at = new Vector2(15.5f, 14), tested = s => One(AddLines(s)), context = s => One(AddSpark(s)),
            about = "Lines re-drawn every hold. A: focus, white, on 2s\nB: focus, black, on 3s, closing in\nC: speed lines behind the fighters" },
        new Stand { title = "3  Hit sparks", at = new Vector2(25, 14), tested = s => One(AddSpark(s)), context = s => None(),
            about = "Star on 1s, ring and shards on 2s, cut not faded.\nA: burst star  B: cross glint\nC: crescent cut along the swing" },
        new Stand { title = "4  Dust and debris", at = new Vector2(34.5f, 14), tested = s => One(AddDust(s)), context = s => One(AddSpark(s)),
            about = "The smoke tech as dust, chips on arcs.\nA: dust puff  B: dust and chips\nC: heavy slam on 3s" },
        new Stand { title = "5  Afterimages", at = new Vector2(6, 30), dodge = true, tested = s => One(AddGhosts(s)), context = s => One(AddDust(s)),
            about = "Ghost poses baked on the hold while she dodges.\nA: cyan trail on 2s  B: multiples on 1s\nC: colour cycle on 3s" },
        new Stand { title = "6  Colour washes", at = new Vector2(15.5f, 30), tested = s => One(AddWash(s)), context = s => One(AddSpark(s)),
            about = "The background floods, the fighters keep colour.\nA: red, cut  B: duotone stepping out on 3s\nC: radial burst on 2s" },
        new Stand { title = "7  Punch-ins", at = new Vector2(25, 30), tested = s => One(AddPunch(s)), context = s => One(AddSpark(s)),
            about = "A digital zoom on the frame, no camera writer.\nA: snap in, step out  B: push in on 2s, cut\nC: punch with knocks on 1s" },
        new Stand { title = "8  All together", at = new Vector2(34.5f, 30), tested = AddAll, context = s => None(),
            about = "Take n of every hit effect at once:\nspark, impact frame, lines, dust, wash, punch-in" }
    };

    [MenuItem("Tools/Crab/VFX/Build Anime FX Bay")]
    public static void Build()
    {
        Directory.CreateDirectory(DataFolder);
        AssetDatabase.Refresh();

        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[AnimeFXBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
        {
            Debug.LogError($"[AnimeFXBayBuilder] No model at {ModelPath}.");
            return;
        }

        AddScreenFeature();
        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = BayName,
            tests = "Anime hit effects from a model attacking and dodging: impact frames, lines, sparks, dust, afterimages, washes and punch-ins, each with takes.",
            span = new Vector2Int(2, 2),
            depth = 3,
            ramp = true,
            colour = new Color(0.62f, 0.55f, 0.85f)
        }, layout);
        Slot(bay, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(GroupName).transform;
        group.SetParent(contents, false);
        foreach (Stand stand in Stands)
            MakeStand(stand, model, group);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[AnimeFXBayBuilder] Done. Rebuild All in Dashboard > Play > Facility, press Play and walk up to a stand.");
    }

    private static void MakeStand(Stand spec, GameObject modelAsset, Transform parent)
    {
        var stand = new GameObject(spec.title.Substring(3));
        stand.transform.SetParent(parent, false);
        stand.transform.localPosition = new Vector3(spec.at.x, FloorTop, spec.at.y);

        var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, stand.transform);
        model.transform.localPosition = spec.dodge ? Vector3.zero : Vector3.left * Reach;
        model.transform.localRotation = Quaternion.Euler(0f, spec.dodge ? 180f : 90f, 0f);
        Transform dummy = spec.dodge ? null : MakeDummy(stand.transform);

        TextMeshPro label = MakeText(spec.title, stand.transform, new Vector3(0f, 3.1f, 0f), 2.6f);
        MakeText($"<b>{spec.title}</b>\n{spec.about}", parent, new Vector3(spec.at.x, FloorTop + 1.2f, spec.at.y - SignBack), SignSize);

        AnimeStand runner = stand.AddComponent<AnimeStand>();
        runner.Setup(spec.title, model.GetComponentInChildren<Animator>(), dummy, spec.dodge ? DodgeMoves() : AttackMoves(spec.title),
            spec.tested(stand), spec.context(stand), label);
    }

    private static Transform MakeDummy(Transform stand)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(DummyPath);
        if (asset == null)
        {
            Debug.LogError($"[AnimeFXBayBuilder] No dummy at {DummyPath}.");
            return null;
        }

        var dummy = (GameObject)PrefabUtility.InstantiatePrefab(asset, stand);
        dummy.name = "Dummy";
        dummy.transform.localPosition = Vector3.right * Reach;
        dummy.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
        Material look = AssetDatabase.LoadAssetAtPath<Material>(DummyMaterialPath);
        foreach (Renderer renderer in dummy.GetComponentsInChildren<Renderer>())
            Dress(renderer, look);
        return dummy.transform;
    }

    private static void Dress(Renderer renderer, Material look)
    {
        if (look == null) return;

        var materials = new Material[renderer.sharedMaterials.Length];
        for (int i = 0; i < materials.Length; i++)
            materials[i] = look;
        renderer.sharedMaterials = materials;
    }

    // ---------- Moves ----------

    private static AnimeStand.Move[] AttackMoves(string title)
    {
        AnimeStand.Move light = Attack("BasicAttack1", 0.3f, 10);
        AnimeStand.Move cleave = Attack("CleaveAttack", 0.5f, 12);
        AnimeStand.Move slam = Attack("SlamAttack", 1f, 16);
        if (title.StartsWith("4")) return new[] { slam, cleave };
        return new[] { light, slam, cleave };
    }

    private static AnimeStand.Move[] DodgeMoves()
    {
        AnimeStand.Move dodge = Attack("Dodge", 0.4f, 0);
        dodge.dodge = true;
        return new[] { dodge };
    }

    private static AnimeStand.Move Attack(string clip, float strength, int hitStop)
    {
        AnimationClip found = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{ClipFolder}{clip}.anim");
        if (found == null) Debug.LogError($"[AnimeFXBayBuilder] No clip {ClipFolder}{clip}.anim");
        return new AnimeStand.Move { clip = found, strength = strength, hitStop = hitStop };
    }

    // ---------- Effects and their takes ----------

    private static AnimeEffect[] One(AnimeEffect effect) => new[] { effect };
    private static AnimeEffect[] None() => new AnimeEffect[0];

    private static AnimeEffect[] AddAll(GameObject stand) =>
        new[] { AddImpact(stand), AddLines(stand), AddSpark(stand), AddDust(stand), AddWash(stand), AddPunch(stand) };

    private static AnimeEffect AddImpact(GameObject stand)
    {
        ImpactFrame effect = stand.AddComponent<ImpactFrame>();
        effect.SetTakes(new[]
        {
            new ImpactFrame.Take { name = "ink, 2 drawings on 1s", sheet = "KK", rate = 24 },
            new ImpactFrame.Take { name = "ink and negative flicker on 1s", sheet = "KNKN", rate = 24 },
            new ImpactFrame.Take { name = "invert into red on 1s", sheet = "IIRR", rate = 24 },
            new ImpactFrame.Take { name = "white flash, then ink, on 2s", sheet = "WK", rate = 12 }
        });
        return effect;
    }

    private static AnimeEffect AddLines(GameObject stand)
    {
        SpeedLines effect = stand.AddComponent<SpeedLines>();
        effect.SetTakes(new[]
        {
            new SpeedLines.Take { name = "focus, white, on 2s, opening", look = LinesLook.Focus, colour = Color.white, count = 100, inner = new Vector2(0.15f, 0.45f), rate = 12, holds = 6 },
            new SpeedLines.Take { name = "focus, black, on 3s, closing", look = LinesLook.Focus, colour = new Color(0.05f, 0.05f, 0.08f), count = 70, inner = new Vector2(0.5f, 0.25f), rate = 8, holds = 4 },
            new SpeedLines.Take { name = "speed lines behind, on 2s", look = LinesLook.Speed, colour = Color.white, count = 45, rate = 12, holds = 5, behind = true }
        });
        return effect;
    }

    private static AnimeEffect AddSpark(GameObject stand)
    {
        HitSpark effect = stand.AddComponent<HitSpark>();
        SetMaterial(effect, "material", SparkMaterial());
        effect.SetTakes(new[]
        {
            new HitSpark.Take
            {
                name = "burst star", star = Texture($"{Masks}T_Mask_ToonBurst_01.png"), starDrawings = 2, starSize = 1.6f,
                ring = Texture($"{Masks}T_Mask_SoftRing_Toon.png"), ringHolds = 4, ringSize = 2.4f,
                shard = Texture($"{Masks}T_Mask_ToonSparkle_01.png"), shards = 5, shardSpeed = new Vector2(5, 9), shardAlong = 0.4f, shardHolds = 4
            },
            new HitSpark.Take
            {
                name = "cross glint", star = Texture($"{Masks}T_Mask_ToonSparkle_01.png"), starDrawings = 3, starSize = 2.4f,
                ring = Texture($"{Masks}T_Mask_Star_03_Toon.png"), ringHolds = 3, ringSize = 2f, shards = 0,
                bright = new Color(2.5f, 3f, 3.2f), mid = new Color(0.6f, 1.6f, 2.2f), dark = new Color(0.1f, 0.4f, 0.9f)
            },
            new HitSpark.Take
            {
                name = "crescent cut", star = Texture($"{Trails}T_Trail_ToonCrescent_01.png"), starDrawings = 2, starSize = 2.2f, starAlong = true,
                ringHolds = 0, shard = Texture($"{Masks}T_Mask_ToonSparkle_01.png"), shards = 8, shardSpeed = new Vector2(7, 12), shardAlong = 0.85f, shardHolds = 3,
                bright = new Color(3f, 2.6f, 2.6f), mid = new Color(2f, 0.3f, 0.25f), dark = new Color(0.6f, 0.05f, 0.08f)
            }
        });
        return effect;
    }

    private static AnimeEffect AddDust(GameObject stand)
    {
        AnimeExplosion small = MakePuff(stand.transform, "DustSmall", DustProfile("Dust_Small", false));
        AnimeExplosion big = MakePuff(stand.transform, "DustBig", DustProfile("Dust_Big", true));
        DustPuff effect = stand.AddComponent<DustPuff>();
        SetMaterial(effect, "chipMaterial", ChipMaterial());
        effect.SetTakes(new[]
        {
            new DustPuff.Take { name = "dust puff", puff = small, chips = 0 },
            new DustPuff.Take { name = "dust and chips", puff = small, chips = 8, chipSpeed = new Vector2(3, 6), rate = 12, chipHolds = 8 },
            new DustPuff.Take { name = "heavy slam on 3s", puff = big, chips = 14, chipSpeed = new Vector2(4, 8), chipSize = new Vector2(0.08f, 0.2f), rate = 8, chipHolds = 6 }
        });
        return effect;
    }

    private static AnimeEffect AddGhosts(GameObject stand)
    {
        Afterimage effect = stand.AddComponent<Afterimage>();
        SetMaterial(effect, "material", GhostMaterial());
        effect.SetTakes(new[]
        {
            new Afterimage.Take { name = "cyan trail on 2s", record = 0.35f, spawnRate = 12, holds = 3, fadeRate = 12 },
            new Afterimage.Take
            {
                name = "multiples on 1s", record = 0.15f, spawnRate = 24, holds = 2, fadeRate = 24,
                colours = new[] { new Color(1.4f, 1.4f, 1.5f) }, rim = new Color(2.5f, 2.5f, 2.5f)
            },
            new Afterimage.Take
            {
                name = "colour cycle on 3s", record = 0.45f, spawnRate = 8, holds = 4, fadeRate = 8, rim = new Color(2.2f, 2.2f, 2.2f),
                colours = new[] { new Color(1.4f, 0.2f, 1.2f), new Color(0.2f, 1.2f, 1.4f), new Color(1.5f, 1.3f, 0.2f) }
            }
        });
        return effect;
    }

    private static AnimeEffect AddWash(GameObject stand)
    {
        ColourWash effect = stand.AddComponent<ColourWash>();
        effect.SetTakes(new[]
        {
            new ColourWash.Take { name = "red, cut on 2s", look = WashLook.Flat, colour = new Color(0.85f, 0.06f, 0.1f), amount = new Vector2(1, 1), rate = 12, holds = 4 },
            new ColourWash.Take
            {
                name = "duotone stepping out on 3s", look = WashLook.Duotone, colour = new Color(1f, 0.55f, 0.15f), colourB = new Color(0.1f, 0.08f, 0.25f),
                amount = new Vector2(1f, 0.35f), rate = 8, holds = 5
            },
            new ColourWash.Take
            {
                name = "radial burst on 2s", look = WashLook.Radial, colour = new Color(1f, 0.9f, 0.4f), colourB = new Color(0.25f, 0.05f, 0.35f),
                radius = new Vector2(0.05f, 1.3f), amount = new Vector2(1, 1), rate = 12, holds = 6
            }
        });
        return effect;
    }

    private static AnimeEffect AddPunch(GameObject stand)
    {
        PunchIn effect = stand.AddComponent<PunchIn>();
        effect.SetTakes(new[]
        {
            new PunchIn.Take { name = "snap in, step out on 2s", zooms = new[] { 1.3f, 1.3f, 1.18f, 1.08f }, rate = 12, follow = 0.6f },
            new PunchIn.Take { name = "push in on 2s, cut", zooms = new[] { 1.08f, 1.16f, 1.24f, 1.24f, 1.24f }, rate = 12, follow = 0.5f },
            new PunchIn.Take { name = "punch with knocks on 1s", zooms = new[] { 1.22f, 1.22f, 1.2f, 1.2f, 1.16f, 1.16f, 1.1f, 1.1f, 1.05f }, rate = 24, follow = 0.7f, shake = 0.012f }
        });
        return effect;
    }

    private static void SetMaterial(Object effect, string field, Material material)
    {
        var serialized = new SerializedObject(effect);
        serialized.FindProperty(field).objectReferenceValue = material;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Texture2D Texture(string path)
    {
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null) Debug.LogError($"[AnimeFXBayBuilder] No texture at {path}");
        return texture;
    }

    // ---------- Dust: the explosion tech, made dusty ----------

    private static AnimeExplosion MakePuff(Transform stand, string name, ExplosionProfile profile)
    {
        var puff = new GameObject(name);
        puff.transform.SetParent(stand, false);
        var serialized = new SerializedObject(puff.AddComponent<AnimeExplosion>());
        serialized.FindProperty("profile").objectReferenceValue = profile;
        serialized.FindProperty("sphereShader").objectReferenceValue = Shader.Find("Crab/ExplosionSphere");
        serialized.FindProperty("burstOnEnable").boolValue = false;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return puff.GetComponent<AnimeExplosion>();
    }

    // Low, wide and quick, no fire: the fire tones are the dust tones, so the cooling never shows.
    private static ExplosionProfile DustProfile(string name, bool big)
    {
        string path = $"{DataFolder}/{name}.asset";
        ExplosionProfile profile = AssetDatabase.LoadAssetAtPath<ExplosionProfile>(path);
        if (profile != null) return profile;

        profile = ScriptableObject.CreateInstance<ExplosionProfile>();
        profile.carveTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath);
        profile.height = big ? 0.25f : 0.15f;
        profile.satellites = big ? 14 : 7;
        profile.blastSpeed = big ? new Vector2(4, 7) : new Vector2(2.5f, 4.5f);
        profile.upBias = 0.15f;
        profile.drag = 6;
        profile.radius = big ? new Vector2(0.5f, 0.6f) : new Vector2(0.28f, 0.34f);
        profile.blastTime = 0.12f;
        profile.settleTime = 0.3f;
        profile.smokeGrowth = 1.5f;
        profile.coolStart = 0;
        profile.coolTime = 0.1f;
        profile.duration = big ? 1.6f : 1.1f;
        profile.fadeOut = 0.5f;
        profile.riseSpeed = 0.4f;
        profile.wind = Vector3.zero;
        profile.interval = 0;
        profile.carve = 0;
        profile.shadowShift = 0;
        profile.crust = 0;
        profile.pocketGlow = 0;
        profile.glow = 1;
        profile.timing.Set(24, big ? 8 : 12, 8, 6);
        profile.timing.bodyAt = 0.15f;
        profile.timing.fadeAt = 0.5f;
        profile.timing.endAt = 0.8f;
        DustTones(profile);
        AssetDatabase.CreateAsset(profile, path);
        return profile;
    }

    private static void DustTones(ExplosionProfile profile)
    {
        profile.smokeLight = new Color(0.82f, 0.76f, 0.66f);
        profile.smokeMid = new Color(0.66f, 0.6f, 0.52f);
        profile.smokeShadow = new Color(0.5f, 0.44f, 0.38f);
        profile.smokeDeep = new Color(0.36f, 0.31f, 0.27f);
        profile.fireLight = profile.smokeLight;
        profile.fireMid = profile.smokeMid;
        profile.fireShadow = profile.smokeShadow;
        profile.fireDeep = profile.smokeDeep;
    }

    // ---------- Materials ----------

    private static Material SparkMaterial()
    {
        Material material = LoadOrMakeMaterial("M_AnimeSpark", "Crab/VFXGeneric");
        if (material == null) return null;

        material.SetTexture("_NoiseTex", AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath));
        material.SetFloat("_SrcBlend", 5);
        material.SetFloat("_DstBlend", 10);
        return material;
    }

    private static Material ChipMaterial()
    {
        Material material = LoadOrMakeMaterial("M_AnimeChip", "Crab/VFXGeneric");
        if (material == null) return null;

        material.SetFloat("_SrcBlend", 1);
        material.SetFloat("_DstBlend", 0);
        material.SetFloat("_Cull", 2);
        return material;
    }

    private static Material GhostMaterial() => LoadOrMakeMaterial("M_AnimeGhost", "Crab/AnimeGhost");

    private static Material LoadOrMakeMaterial(string name, string shaderName)
    {
        string path = $"{DataFolder}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError($"[AnimeFXBayBuilder] No shader {shaderName}.");
            return null;
        }

        material = new Material(shader);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ---------- Renderer feature and layout ----------

    // Adds the feature the way the URP renderer inspector does: a sub-asset, listed with its local id in the map.
    private static void AddScreenFeature()
    {
        var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (data == null)
        {
            Debug.LogError($"[AnimeFXBayBuilder] No renderer at {RendererPath}: add Anime Screen Feature by hand.");
            return;
        }

        if (data.rendererFeatures.Exists(f => f is AnimeScreenFeature)) return;

        var feature = ScriptableObject.CreateInstance<AnimeScreenFeature>();
        feature.name = "AnimeScreenFeature";
        var featureSerialized = new SerializedObject(feature);
        featureSerialized.FindProperty("shader").objectReferenceValue = Shader.Find("Hidden/Crab/AnimeScreen");
        featureSerialized.ApplyModifiedPropertiesWithoutUndo();

        AssetDatabase.AddObjectToAsset(feature, data);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);

        var serialized = new SerializedObject(data);
        Append(serialized.FindProperty("m_RendererFeatures")).objectReferenceValue = feature;
        Append(serialized.FindProperty("m_RendererFeatureMap")).longValue = localId;
        serialized.ApplyModifiedProperties();
        data.SetDirty();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        Debug.Log("[AnimeFXBayBuilder] Added AnimeScreenFeature to PC_Renderer.");
    }

    private static SerializedProperty Append(SerializedProperty array)
    {
        array.arraySize++;
        return array.GetArrayElementAtIndex(array.arraySize - 1);
    }

    // Puts the Bay in the Zoo on the free spot nearest the preferred cell, if it isn't placed or shelved yet.
    private static void Slot(BayDefinition bay, FacilityLayout layout)
    {
        if (!FacilityEdits.PlaceFree(bay, layout, PreferredCell))
            Debug.LogWarning($"[AnimeFXBayBuilder] No free spot for the {BayName} Bay: place it in Dashboard > Play > Facility.");
    }

    private static TextMeshPro MakeText(string text, Transform parent, Vector3 localPosition, float size)
    {
        var sign = new GameObject("Sign").AddComponent<TextMeshPro>();
        sign.transform.SetParent(parent, false);
        sign.transform.localPosition = localPosition;
        sign.rectTransform.sizeDelta = new Vector2(SignWidth, 1f);
        sign.fontSize = size;
        sign.color = SignColour;
        sign.alignment = TextAlignmentOptions.Center;
        sign.text = text;
        return sign;
    }
}
