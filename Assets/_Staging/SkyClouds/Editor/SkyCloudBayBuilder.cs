using System.Collections.Generic;
using System.IO;
using CrabSystem;
using TMPro;
using UnityEditor;
using UnityEngine;

// Tools > Crab > VFX > Build Sky Cloud Bay. A small 1x1 "Sky Clouds" Bay: the SkyClouds layer (Cumulus by default) and a
// row of five pads, each a trigger that swaps the sky to its take; the last clears it. The sky keeps the last take
// outside the Bay. Looks (SmokeProfile) and takes (SkyCloudProfile) are made once in _Staging/SkyClouds/Data; later
// tuning is kept. Goes on the free 1x1 spot nearest the Zoo layout's aim; then Dashboard > Play > Facility > Apply.

public static class SkyCloudBayBuilder
{
    private const string DataFolder = "Assets/_Staging/SkyClouds/Data";
    private const string LayoutPath = "Assets/Database/Facility/FacilityLayout_Zoo.asset";
    private const string FadeTexturePath = "Assets/Database/VFX/Generics/Textures/Noise/T_Noise_Coyote00_0155.tga";
    private const string GroupName = "SkyCloudPads";
    private const float FloorTop = 1f;
    private const float PadSize = 3f;
    private static readonly Color SignColour = new Color(0.15f, 0.15f, 0.15f);

    // ElementDesigns.Boom.mist, the explosions' smoke tones (as the hybrid smoke).
    private static readonly Color MistLight = new Color(0.37f, 0.34f, 0.35f);
    private static readonly Color MistMid = new Color(0.21f, 0.19f, 0.21f);
    private static readonly Color MistShadow = new Color(0.09f, 0.08f, 0.09f);

    [MenuItem("Tools/Crab/VFX/Build Sky Cloud Bay")]
    public static void Build()
    {
        Directory.CreateDirectory(DataFolder);
        AssetDatabase.Refresh();

        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[SkyCloudBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        SmokeProfile white = Look("SkyLook_Cumulus", MakeWhite);
        SmokeProfile mist = Look("SkyLook_Mist", MakeMist);
        SkyCloudProfile cumulus = Take("SkyClouds_Cumulus", white, null);
        SkyCloudProfile mistTake = Take("SkyClouds_Mist", mist, null);
        SkyCloudProfile giants = Take("SkyClouds_Giants", white, MakeGiants);
        SkyCloudProfile flock = Take("SkyClouds_Flock", white, MakeFlock);

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = "Sky Clouds",
            tests = "Sky clouds from the anime smoke's spheres: big slow puffs on a plane overhead. Step on a pad to swap the sky; it stays outside the Bay.",
            span = new Vector2Int(1, 1),
            depth = 2,
            ramp = true,
            colour = new Color(0.62f, 0.74f, 0.9f)
        }, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(GroupName).transform;
        group.SetParent(contents, false);
        MakeSky(group, cumulus);
        MakePad(group, 2.5f, cumulus, "<b>1  Cumulus</b>\nWhite anime\nheaps and banks");
        MakePad(group, 6.25f, mistTake, "<b>2  Mist</b>\nThe hybrid smoke's\ntones in the sky");
        MakePad(group, 10f, giants, "<b>3  Giants</b>\nA few massive banks,\nvery slow");
        MakePad(group, 13.75f, flock, "<b>4  Flock</b>\nMany small puffs,\nhigher and quicker");
        MakePad(group, 17.5f, null, "<b>5  Clear</b>\nNo clouds");

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        bool placed = Place(bay, layout);
        AssetDatabase.SaveAssets();
        Debug.Log(placed
            ? "[SkyCloudBayBuilder] Done. Press Apply (or Rebuild All) in Dashboard > Play > Facility, then Play. Step on a pad to swap the sky."
            : "[SkyCloudBayBuilder] Built, but no free 1x1 spot on the Zoo layout: place the Sky Clouds Bay by hand.");
    }

    // The hybrid smoke's look at sky scale: the anime dissolve through the cloud noise, no shadow pockets, no fog shell,
    // no lines, merge widened to suit 15-20 m spheres, the surface bumps kept tiny so the toon bands stay clean.
    private static void MakeSkyLook(SmokeProfile look)
    {
        look.merge = 3f;
        look.noiseAmount = 0.02f;
        look.noiseCells = 1.3f;
        look.noiseShading = 0f;
        look.noiseChurn = 0.03f;
        look.outlines = false;
        look.fadeTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(FadeTexturePath);
        look.fadeTextureScale = 0.5f;
        look.animeDissolve = true;
        look.dissolveNoise = 0.6f;
        look.dissolveEdge = 0.06f;
        look.sweep = Vector2.zero; // no shadow pockets: they read as animal spots on big spheres
        look.lightStep = 0.4f;
        look.shadowStep = -0.3f;
        if (look.fadeTexture == null) Debug.LogError($"[SkyCloudBayBuilder] No fade texture at {FadeTexturePath}");
    }

    // The old Double's bright tones: white lit side, soft blue-grey shade.
    private static void MakeWhite(SmokeProfile look)
    {
        MakeSkyLook(look);
        look.lightColor = new Color(0.96f, 0.96f, 0.98f);
        look.midColor = new Color(0.78f, 0.8f, 0.88f);
        look.shadowColor = new Color(0.55f, 0.58f, 0.7f);
        look.dissolveEdgeColor = Color.white;
    }

    private static void MakeMist(SmokeProfile look)
    {
        MakeSkyLook(look);
        look.lightColor = MistLight;
        look.midColor = MistMid;
        look.shadowColor = MistShadow;
        look.dissolveEdgeColor = MistLight;
    }

    // Few, massive and slow: mostly long banks.
    private static void MakeGiants(SkyCloudProfile take)
    {
        take.clouds = 7;
        take.fieldRadius = 600;
        take.altitude = 180;
        take.bodyRadius = new Vector2(30, 42);
        take.shapeWeights = new Vector4(1, 4, 1, 0);
        take.bankBodies = new Vector2Int(3, 5);
        take.satellites = new Vector2Int(6, 12);
        take.wind = new Vector3(1.5f, 0, 0.5f);
        take.wobbleSpeed = 0.015f;
        take.dissolveTime = 10;
    }

    // Many small puffs, higher and quicker: mostly wisps and heaps.
    private static void MakeFlock(SkyCloudProfile take)
    {
        take.clouds = 32;
        take.altitude = 200;
        take.altitudeSpread = 40;
        take.bodyRadius = new Vector2(6, 11);
        take.shapeWeights = new Vector4(3, 1, 0, 3);
        take.satellites = new Vector2Int(2, 5);
        take.wind = new Vector3(6, 0, 2);
        take.wobbleSpeed = 0.06f;
        take.dissolveTime = 4;
    }

    private static SmokeProfile Look(string name, System.Action<SmokeProfile> make)
    {
        string path = $"{DataFolder}/{name}.asset";
        SmokeProfile look = AssetDatabase.LoadAssetAtPath<SmokeProfile>(path);
        if (look != null) return look;

        look = ScriptableObject.CreateInstance<SmokeProfile>();
        make(look);
        AssetDatabase.CreateAsset(look, path);
        return look;
    }

    private static SkyCloudProfile Take(string name, SmokeProfile look, System.Action<SkyCloudProfile> tweak)
    {
        string path = $"{DataFolder}/{name}.asset";
        SkyCloudProfile take = AssetDatabase.LoadAssetAtPath<SkyCloudProfile>(path);
        if (take != null) return take;

        take = ScriptableObject.CreateInstance<SkyCloudProfile>();
        take.look = look;
        tweak?.Invoke(take);
        AssetDatabase.CreateAsset(take, path);
        return take;
    }

    private static void MakeSky(Transform parent, SkyCloudProfile take)
    {
        var sky = new GameObject("SkyClouds");
        sky.transform.SetParent(parent, false);
        sky.transform.localPosition = new Vector3(10, FloorTop, 10);

        var serialized = new SerializedObject(sky.AddComponent<SkyClouds>());
        serialized.FindProperty("take").objectReferenceValue = take;
        serialized.FindProperty("sphereShader").objectReferenceValue = Shader.Find("Crab/SmokeSphere");
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // A flat marker slab, a trigger box over it, and a sign behind.
    private static void MakePad(Transform parent, float x, SkyCloudProfile take, string sign)
    {
        var pad = new GameObject(take != null ? $"Pad_{take.name}" : "Pad_Clear");
        pad.transform.SetParent(parent, false);
        pad.transform.localPosition = new Vector3(x, FloorTop, 10);

        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(slab.GetComponent<Collider>());
        slab.name = "Marker";
        slab.transform.SetParent(pad.transform, false);
        slab.transform.localPosition = new Vector3(0, 0.05f, 0);
        slab.transform.localScale = new Vector3(PadSize, 0.1f, PadSize);

        var box = pad.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0, 1.5f, 0);
        box.size = new Vector3(PadSize, 3f, PadSize);

        var serialized = new SerializedObject(pad.AddComponent<SkyCloudPad>());
        serialized.FindProperty("take").objectReferenceValue = take;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        var text = new GameObject("Sign").AddComponent<TextMeshPro>();
        text.transform.SetParent(pad.transform, false);
        text.transform.localPosition = new Vector3(0, 1.4f, 2.2f);
        text.rectTransform.sizeDelta = new Vector2(3.6f, 1f);
        text.fontSize = 1.6f;
        text.color = SignColour;
        text.alignment = TextAlignmentOptions.Center;
        text.text = sign;
    }

    // On the free spot nearest the layout's aim (FacilityEdits.PlaceFree). Already placed or shelved: left alone.
    private static bool Place(BayDefinition bay, FacilityLayout layout) => FacilityEdits.PlaceFree(bay, layout);
}
