using System.Collections.Generic;
using System.IO;
using CrabSystem;
using TMPro;
using UnityEditor;
using UnityEngine;

// Tools > Crab > VFX > Build Water Bay. A 2x2 "Water" Bay for Crxb's pick of the anime water sphere shield
// (Crab/WaterSphere): four signed spheres in a row, each with its own material M_WaterSphere_<take>, made once from
// the shader defaults plus the take's tweak (later tuning kept). The spheres sit low so they cut the floor and show
// the foam band. Re-running rebuilds the stands; the Bay goes on the free 2x2 spot nearest the Zoo layout's aim.

public static class WaterBayBuilder
{
    private const string Root = "Assets/_Staging/WaterMagic";
    private const string DataFolder = Root + "/Data";
    private const string LayoutPath = "Assets/Database/Facility/FacilityLayout_Zoo.asset";
    private const string ShaderName = "Crab/WaterSphere";
    private const string GroupName = "WaterStands";
    private const float Radius = 1.6f;
    private const float Sink = 0.5f;
    private const float ShellScale = 1.12f;
    private const float StandRow = 22f;
    private const float SignRow = 16f;
    private const float SignSize = 2.2f;
    private const float SignWidth = 8f;
    private static readonly Color SignColour = new Color(0.15f, 0.15f, 0.15f);

    private struct Take
    {
        public string name;
        public float x;
        public string sign;
        public System.Action<Material> tweak;
        public System.Action<Material> shell;  // optional outer lines-only layer
    }

    private static readonly Take[] Takes =
    {
        new Take { name = "Smooth", x = 8f, tweak = null,
            sign = "<b>1  Smooth</b>\nGem cell lines on the sphere,\nslight twist, smooth spin" },
        new Take { name = "On2s", x = 16f, tweak = MakeOnTwos,
            sign = "<b>2  On 2s</b>\nAs 1, spin and wobble\nheld at 12 fps" },
        new Take { name = "On3sSwirl", x = 24f, tweak = MakeSwirl, shell = MakeSwirlShell,
            sign = "<b>3  On 3s swirl</b>\nBigger cells, thicker lines, stronger twist,\nwhite outer swirl spinning faster, 8 fps" },
        new Take { name = "TwoLayers", x = 32f, tweak = MakeTwoLayers,
            sign = "<b>4  Two layers</b>\nAs 2, plus small cells\ncounter-spinning" }
    };

    [MenuItem("Tools/Crab/VFX/Build Water Bay")]
    public static void Build()
    {
        Directory.CreateDirectory(DataFolder);
        AssetDatabase.Refresh();

        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[WaterBayBuilder] No FacilityLayout at {LayoutPath}. Run Tools > Crab > Facility > Make Starter Bays first.");
            return;
        }

        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError($"[WaterBayBuilder] No shader {ShaderName}. Check the Console for its compile errors.");
            return;
        }

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = "Water",
            tests = "Anime water magic, first piece: a water sphere shield with the gem's cell lines as highlights, twisting and spinning. Four takes side by side.",
            span = new Vector2Int(2, 2),
            depth = 3,
            ramp = true,
            colour = new Color(0.45f, 0.70f, 0.92f)
        }, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(GroupName).transform;
        group.SetParent(contents, false);
        float floor = layout.floorHeight;

        foreach (Take take in Takes)
        {
            MakeSign(take.sign, group, new Vector3(take.x, floor + 1.2f, SignRow));
            Transform sphere = MakeSphere(take, MaterialFor(take.name, take.x, take.tweak, shader), group, floor);
            MakeShell(take, sphere, shader);
        }

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        bool placed = Place(bay, layout);
        Debug.Log("[WaterBayBuilder] Done. " + (placed ? "Press Apply (or Rebuild All) in Dashboard > Play > Facility." : "No free 2 x 2 spot: place the Water Bay from the Facility tab."), bay);
    }

    private static void MakeOnTwos(Material material)
    {
        material.SetFloat("_StepRate", 12f);
    }

    private static void MakeSwirl(Material material)
    {
        material.SetFloat("_StepRate", 8f);
        material.SetFloat("_LineScale", 1.25f);
        material.SetFloat("_LineSmooth", 0.14f);
        material.SetFloat("_Twist", 0.35f);
        material.SetFloat("_Spin", 0.11f);
    }

    // The outer swirl round take 3: white lines only, no body, rim or glint, a touch larger, spinning faster.
    private static void MakeSwirlShell(Material material)
    {
        material.SetFloat("_Opacity", 0f);
        material.SetFloat("_RimOpacity", 0f);
        material.SetFloat("_GlintSize", 1f);
        material.SetFloat("_FoamWidth", 0f);
        material.SetColor("_LineColor", Color.white);
        material.SetFloat("_LineShade", 0.25f);
        material.SetFloat("_LineScale", 1.4f);
        material.SetFloat("_LineSmooth", 0.1f);
        material.SetFloat("_Twist", 0.45f);
        material.SetFloat("_Spin", 0.3f);
        material.SetFloat("_StepRate", 8f);
        material.SetFloat("_Wobble", 0.02f);
        material.SetFloat("_BackFade", 0.5f);
        material.SetFloat("_Brightness", 1.3f);
        material.renderQueue = 3001;  // after the sphere it wraps: they share a centre, so distance sorting can't order them
    }

    private static void MakeTwoLayers(Material material)
    {
        material.SetFloat("_StepRate", 12f);
        material.SetFloat("_Layer2", 0.7f);
    }

    private static Material MaterialFor(string name, float seed, System.Action<Material> tweak, Shader shader)
    {
        string path = $"{DataFolder}/M_WaterSphere_{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = new Material(shader);
        material.SetFloat("_Seed", seed);
        tweak?.Invoke(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void MakeShell(Take take, Transform sphere, Shader shader)
    {
        if (take.shell == null) return;

        GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shell.name = "Shell";
        Object.DestroyImmediate(shell.GetComponent<Collider>());
        shell.transform.SetParent(sphere, false);
        shell.transform.localScale = Vector3.one * ShellScale;
        MeshRenderer renderer = shell.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = MaterialFor($"{take.name}_Shell", take.x + 101f, take.shell, shader);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static Transform MakeSphere(Take take, Material material, Transform parent, float floor)
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = $"WaterSphere_{take.name}";
        Object.DestroyImmediate(sphere.GetComponent<Collider>());
        sphere.transform.SetParent(parent, false);
        sphere.transform.localPosition = new Vector3(take.x, floor + Radius - Sink, StandRow);
        sphere.transform.localScale = Vector3.one * Radius * 2f;
        MeshRenderer renderer = sphere.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return sphere.transform;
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
