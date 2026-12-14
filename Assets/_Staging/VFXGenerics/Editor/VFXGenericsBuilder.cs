using FXMeshGeneratorPro.UnityEdition;
using UnityEditor;
using UnityEngine;

// Tools > Crab > VFX > Build VFX Generics. Makes the Database/VFX/Generics library folders, then writes the generic
// VFX meshes (FX Mesh Generator Pro shapes plus our own lathe shapes) and the base masks and toon ramps.
// Re-running overwrites every generated asset in place, so GUIDs and material references survive; hand tweaks to a
// generated mesh are lost, so save a tweaked copy under a new name. Calls FXMMeshBuilder (internal) directly, which
// only works while FXMeshGeneratorPro and this folder both compile into Assembly-CSharp-Editor (no asmdef on either).
// Catalogue: VFX_Generics_Catalogue.md (project files).

public static class VFXGenericsBuilder
{
    private const string Root = "Assets/Database/VFX/Generics";
    private const string MeshRoot = Root + "/Meshes";
    private const string MaterialRoot = Root + "/Materials";
    private const string ShaderName = "Crab/VFXGeneric";
    private const string NoisePath = "Assets/ThirdParty/Feel/MMTools/Accessories/MMVFX/MMNoise/MMPerlinNoise.png";

    private static readonly string[] Folders =
    {
        "Meshes/Slash", "Meshes/Ring", "Meshes/Disc", "Meshes/Dome", "Meshes/Beam", "Meshes/Swirl", "Meshes/Volume",
        "Textures/Noise", "Textures/Masks", "Textures/Gradients", "Textures/Ramps", "Textures/Flipbooks",
        "Textures/Distortion", "Textures/Trails", "Textures/Patterns",
        "Shaders", "Materials", "Prefabs"
    };

    // Zero on any number means "keep the generator's default".
    private struct ShapeRecipe
    {
        public string name;
        public string folder;
        public FXMMeshType type;
        public FXMAlphaMode alpha;
        public float radius;
        public float width;
        public float length;
        public float height;
        public float arc;
        public float turns;
        public float inner;
        public float endRadius;
        public float rootScale;
        public float tipScale;
        public float beamEnd;
        public float beamCore;
        public float broken;
        public float jitter;
        public float tilingV;
        public int segments;
        public int widthSegments;
        public bool crossTilt;
    }

    private static readonly ShapeRecipe[] Shapes =
    {
        new ShapeRecipe { name = "Slash_Arc90", folder = "Slash", type = FXMMeshType.Slash, alpha = FXMAlphaMode.TipFade,
            radius = 1.5f, width = 0.5f, arc = 90, rootScale = 1f, tipScale = 0.25f, segments = 32, widthSegments = 4, tilingV = 1.5f },
        new ShapeRecipe { name = "Slash_Arc160_Crescent", folder = "Slash", type = FXMMeshType.Slash, alpha = FXMAlphaMode.TipFade,
            radius = 1.2f, width = 0.6f, arc = 160, segments = 48, widthSegments = 4, tilingV = 1.5f },
        new ShapeRecipe { name = "Slash_Arc270_Spin", folder = "Slash", type = FXMMeshType.Slash, alpha = FXMAlphaMode.TipFade,
            radius = 1.6f, width = 0.45f, arc = 270, rootScale = 0.3f, tipScale = 1f, segments = 64, widthSegments = 4, tilingV = 2f },
        new ShapeRecipe { name = "Slash_Arc120_Thin", folder = "Slash", type = FXMMeshType.Slash, alpha = FXMAlphaMode.TipFade,
            radius = 1.4f, width = 0.15f, arc = 120, rootScale = 1f, tipScale = 0.1f, segments = 40, widthSegments = 2, tilingV = 1.5f },

        new ShapeRecipe { name = "Ring_Thin", folder = "Ring", type = FXMMeshType.Ring, alpha = FXMAlphaMode.EdgeU,
            radius = 1f, width = 0.08f, segments = 64, widthSegments = 2 },
        new ShapeRecipe { name = "Ring_Thick", folder = "Ring", type = FXMMeshType.Ring, alpha = FXMAlphaMode.EdgeU,
            radius = 1f, width = 0.4f, segments = 64, widthSegments = 4 },
        new ShapeRecipe { name = "Ring_Broken", folder = "Ring", type = FXMMeshType.Ring, alpha = FXMAlphaMode.EdgeU,
            radius = 1f, width = 0.25f, broken = 0.35f, jitter = 0.3f, segments = 48, widthSegments = 4 },
        new ShapeRecipe { name = "Ring_Half", folder = "Ring", type = FXMMeshType.Ring, alpha = FXMAlphaMode.EdgeFade,
            radius = 1f, width = 0.25f, arc = 180, segments = 32, widthSegments = 4 },

        new ShapeRecipe { name = "Disc_Full", folder = "Disc", type = FXMMeshType.Disc, alpha = FXMAlphaMode.WidthUReverse,
            radius = 1f, segments = 48, widthSegments = 4 },
        new ShapeRecipe { name = "Disc_Hole", folder = "Disc", type = FXMMeshType.Disc, alpha = FXMAlphaMode.EdgeU,
            radius = 1f, inner = 0.45f, segments = 48, widthSegments = 4 },
        new ShapeRecipe { name = "Disc_Fan90", folder = "Disc", type = FXMMeshType.Disc, alpha = FXMAlphaMode.WidthUReverse,
            radius = 2f, arc = 90, segments = 24, widthSegments = 6 },

        new ShapeRecipe { name = "Dome_Hemisphere", folder = "Dome", type = FXMMeshType.Dome, alpha = FXMAlphaMode.RootFade,
            radius = 1f, height = 1f, segments = 32, widthSegments = 12 },
        new ShapeRecipe { name = "Dome_Shallow", folder = "Dome", type = FXMMeshType.Dome, alpha = FXMAlphaMode.RootFade,
            radius = 1f, height = 0.4f, segments = 32, widthSegments = 8 },
        new ShapeRecipe { name = "Dome_Tall", folder = "Dome", type = FXMMeshType.Dome, alpha = FXMAlphaMode.RootFade,
            radius = 0.6f, height = 2f, segments = 24, widthSegments = 12 },
        new ShapeRecipe { name = "Dome_HalfShield", folder = "Dome", type = FXMMeshType.HalfDome, alpha = FXMAlphaMode.EdgeFade,
            radius = 1.2f, height = 1.2f, arc = 180, segments = 24, widthSegments = 12 },

        new ShapeRecipe { name = "Beam_Strip", folder = "Beam", type = FXMMeshType.Beam, alpha = FXMAlphaMode.EdgeU,
            length = 4f, width = 0.5f, segments = 16, widthSegments = 4, tilingV = 2f },
        new ShapeRecipe { name = "Beam_Needle", folder = "Beam", type = FXMMeshType.Beam, alpha = FXMAlphaMode.TipFade,
            length = 3f, width = 0.3f, beamEnd = 0.05f, segments = 16, widthSegments = 2 },
        new ShapeRecipe { name = "Beam_Bulge", folder = "Beam", type = FXMMeshType.Beam, alpha = FXMAlphaMode.CornerFade,
            length = 2f, width = 0.3f, beamCore = 2.5f, segments = 24, widthSegments = 4 },

        new ShapeRecipe { name = "Swirl_Tornado", folder = "Swirl", type = FXMMeshType.Helix, alpha = FXMAlphaMode.TipFade,
            radius = 0.5f, endRadius = 1.2f, height = 2.4f, width = 0.18f, turns = 3f, segments = 96, widthSegments = 2, tilingV = 3f },
        new ShapeRecipe { name = "Swirl_Tight", folder = "Swirl", type = FXMMeshType.Helix, alpha = FXMAlphaMode.TipFade,
            radius = 0.35f, height = 2f, width = 0.1f, turns = 5f, segments = 128, widthSegments = 2, tilingV = 4f },
        new ShapeRecipe { name = "Swirl_Cross", folder = "Swirl", type = FXMMeshType.CrossHelix, alpha = FXMAlphaMode.TipFade,
            radius = 0.5f, height = 2.25f, width = 0.14f, turns = 2.75f, segments = 96, widthSegments = 2, tilingV = 3f, crossTilt = true },
        new ShapeRecipe { name = "Swirl_FlatVortex", folder = "Swirl", type = FXMMeshType.Helix, alpha = FXMAlphaMode.TipFade,
            radius = 0.15f, endRadius = 1.5f, height = 0.05f, width = 0.3f, turns = 2f, segments = 96, widthSegments = 2, tilingV = 2f }
    };

    private static readonly LatheRecipe[] Lathes =
    {
        new LatheRecipe { name = "Cylinder_Open", bottom = 0.5f, top = 0.5f, height = 2f, sides = 24, rings = 4, fade = LatheFade.Ends },
        new LatheRecipe { name = "Cylinder_WideLow", bottom = 1f, top = 1f, height = 0.5f, sides = 32, rings = 2, fade = LatheFade.Top },
        new LatheRecipe { name = "Cone_Point", bottom = 1f, top = 0f, height = 2f, sides = 24, rings = 6, fade = LatheFade.None },
        new LatheRecipe { name = "Cone_Funnel", bottom = 0.2f, top = 1.2f, height = 1.5f, sides = 24, rings = 6, fade = LatheFade.Top },
        new LatheRecipe { name = "Cone_FlatBurst", bottom = 0.1f, top = 1.5f, height = 0.3f, sides = 32, rings = 3, fade = LatheFade.Top },
        new LatheRecipe { name = "Tube_Bulge", bottom = 0.4f, top = 0.4f, bulge = 0.4f, height = 2f, sides = 24, rings = 12, fade = LatheFade.Ends },
        new LatheRecipe { name = "Sphere", bottom = 0.5f, height = 1f, round = true, sides = 32, rings = 16, fade = LatheFade.None },
        new LatheRecipe { name = "Sphere_LowPoly", bottom = 0.5f, height = 1f, round = true, sides = 8, rings = 6, fade = LatheFade.None }
    };

    // Starters for Crab/VFXGeneric. Made only when missing, so tuning done in the inspector survives a rebuild.
    // A colour with alpha 0 keeps the shader's default (warm fire tones).
    private struct MaterialRecipe
    {
        public string name;
        public string shape;
        public Vector4 scroll;
        public float distort;
        public float dissolve;
        public float fresnel;
        public float softness;
        public bool additive;
        public Color dark;
        public Color mid;
        public Color bright;
    }

    private static readonly MaterialRecipe[] Materials =
    {
        new MaterialRecipe { name = "Toon" },
        new MaterialRecipe { name = "Slash", scroll = new Vector4(0, -1.5f, 0, -0.6f), distort = 0.15f },
        new MaterialRecipe { name = "Additive", additive = true, softness = 0.15f },
        new MaterialRecipe { name = "Dissolve", dissolve = 0.35f, scroll = new Vector4(0, 0, 0.1f, 0.2f) },
        new MaterialRecipe { name = "Shield", fresnel = 1f, scroll = new Vector4(0, 0, 0, 0.15f),
            dark = new Color(0.1f, 0.3f, 0.8f, 1), mid = new Color(0.4f, 0.9f, 2f, 1), bright = new Color(1.5f, 2.5f, 3f, 1) },
        new MaterialRecipe { name = "ImpactStar", shape = "Masks/T_Mask_Star4", additive = true }
    };

    [MenuItem("Tools/Crab/VFX/Build VFX Generics")]
    public static void Build()
    {
        foreach (string folder in Folders)
        {
            EnsureFolder(Root + "/" + folder);
        }

        foreach (ShapeRecipe recipe in Shapes)
        {
            SaveMesh(FXMMeshBuilder.Build(Settings(recipe)), recipe.folder, recipe.name);
        }

        foreach (LatheRecipe recipe in Lathes)
        {
            SaveMesh(LatheMeshBuilder.Build(recipe), "Volume", recipe.name);
        }

        int textures = VFXGenericTextures.Build(Root + "/Textures");

        foreach (MaterialRecipe recipe in Materials)
        {
            CreateMaterial(recipe);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"VFX Generics: {Shapes.Length + Lathes.Length} meshes, {textures} textures, {Materials.Length} materials in {Root}");
    }

    private static FXMSettings Settings(ShapeRecipe r)
    {
        FXMSettings s = FXMSettings.Default();
        s.meshName = "Mesh_" + r.name;
        s.meshType = r.type;
        s.alphaMode = r.alpha;
        s.radius = Or(r.radius, s.radius);
        s.width = Or(r.width, s.width);
        s.length = Or(r.length, s.length);
        s.height = Or(r.height, s.height);
        s.arcAngle = Or(r.arc, r.type == FXMMeshType.Ring || r.type == FXMMeshType.Disc ? 360f : s.arcAngle);
        s.turns = Or(r.turns, s.turns);
        s.innerRadiusRatio = r.inner;
        s.helixRadius2 = r.endRadius;
        s.helixCrossRotation = r.crossTilt ? 90f : 0f;
        s.slashRootScale = Or(r.rootScale, s.slashRootScale);
        s.slashTipScale = Or(r.tipScale, s.slashTipScale);
        s.beamEndWidth = Or(r.beamEnd, s.beamEndWidth);
        s.beamCoreWidth = Or(r.beamCore, s.beamCoreWidth);
        s.brokenAmount = r.broken;
        s.edgeJitter = r.jitter;
        s.uvTilingV = Or(r.tilingV, s.uvTilingV);
        s.segments = r.segments > 0 ? r.segments : s.segments;
        s.widthSegments = r.widthSegments > 0 ? r.widthSegments : s.widthSegments;
        s.alphaPower = 1f;
        return s;
    }

    private static float Or(float value, float fallback)
    {
        return value > 0f ? value : fallback;
    }

    private static void SaveMesh(Mesh mesh, string folder, string name)
    {
        string path = $"{MeshRoot}/{folder}/Mesh_{name}.asset";
        mesh.name = "Mesh_" + name;
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return;
        }

        EditorUtility.CopySerialized(mesh, existing);
        Object.DestroyImmediate(mesh);
        EditorUtility.SetDirty(existing);
    }

    private static void CreateMaterial(MaterialRecipe recipe)
    {
        string path = $"{MaterialRoot}/M_VFX_Generic_{recipe.name}.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
        {
            return;
        }

        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError($"VFX Generics: shader {ShaderName} not found, materials skipped");
            return;
        }

        var material = new Material(shader);
        material.SetTexture("_NoiseTex", AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath));
        material.SetTexture("_MainTex", string.IsNullOrEmpty(recipe.shape) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{recipe.shape}.png"));
        material.SetVector("_Scroll", recipe.scroll);
        material.SetFloat("_Distort", recipe.distort);
        material.SetFloat("_Dissolve", recipe.dissolve);
        material.SetFloat("_Fresnel", recipe.fresnel);
        material.SetVector("_Steps", new Vector4(0.1f, 0.4f, 0.75f, recipe.softness));
        material.SetFloat("_DstBlend", (float)(recipe.additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        SetColour(material, "_ColorDark", recipe.dark);
        SetColour(material, "_ColorMid", recipe.mid);
        SetColour(material, "_ColorBright", recipe.bright);
        AssetDatabase.CreateAsset(material, path);
    }

    private static void SetColour(Material material, string property, Color colour)
    {
        if (colour.a <= 0f)
        {
            return;
        }
        material.SetColor(property, colour);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }
}
