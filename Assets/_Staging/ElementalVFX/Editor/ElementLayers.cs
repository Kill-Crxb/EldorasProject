using System.Collections.Generic;
using System.IO;
using CrabSystem;
using UnityEditor;
using UnityEngine;

// The parts bin the element designs are written in. Tones = one element's three flat colours; Looks = how a material
// cuts and lights a shape (Crab/ElementFX); L = one particle layer, configured by chained calls; Fx = one effect under
// construction (its parts, cues, travel and light). Every layer does one job (Cartoon FX 2 lesson); every effect is a
// handful of layers on a timesheet in 24 fps frames.

public sealed class Tones
{
    public Color dark, mid, bright;
    public float glow = 1f;

    public Tones(Color dark, Color mid, Color bright, float glow = 1f)
    {
        this.dark = dark;
        this.mid = mid;
        this.bright = bright;
        this.glow = glow;
    }

    public static Color C(float r, float g, float b) => new Color(r, g, b, 1f);
}

public struct Look
{
    public Texture2D shape;
    public Texture2D noise;
    public float noiseScale;
    public Vector4 scroll;
    public float distort;
    public bool additive;
    public int lit;
    public float litAmount;
    public float rim;
    public Vector3 dissolveMap;
    public float edgeWidth;
    public bool doubleDissolve;
    public float sweepDepth;
    public bool zWrite;
    public float opacity;
    public Vector4 steps;
    public bool particles;

    private static Look Base(Texture2D shape) => new Look
    {
        shape = shape, noise = ElementArt.CellNoise, noiseScale = 1f, litAmount = 1f,
        dissolveMap = new Vector3(0.6f, 0.4f, 0f), edgeWidth = 0.06f, sweepDepth = 0.4f, opacity = 1f,
        steps = new Vector4(0.12f, 0.35f, 0.7f, 1f), particles = true
    };

    // Flat value bands, alpha blended: the everyday look.
    public static Look Toon(Texture2D shape) => Base(shape);

    // A toon ball: the billboard lit as a sphere by the main light (smoke, foam, cloud, orbs).
    public static Look Ball(Texture2D shape)
    {
        Look look = Base(shape);
        look.lit = 2;
        look.litAmount = 0.85f;
        look.noise = ElementArt.CloudNoise;
        return look;
    }

    // Additive and HDR: only for the one hot layer of an effect (cores, sparks, flashes).
    public static Look Glow(Texture2D shape)
    {
        Look look = Base(shape);
        look.additive = true;
        look.steps = new Vector4(0.1f, 0.3f, 0.6f, 1f);
        return look;
    }

    // Solid faceted mesh (crystals, rocks, spikes): lit by face, hard rim, writes depth so shards sort.
    public static Look Facet(Texture2D shape)
    {
        Look look = Base(shape);
        look.lit = 1;
        look.rim = 0.22f;
        look.zWrite = true;
        look.dissolveMap = new Vector3(1f, 0f, 0f);
        return look;
    }

    // Ground marks: puddles, cracks, runes, scorches; they eat themselves from the middle out.
    public static Look Ground(Texture2D shape)
    {
        Look look = Base(shape);
        look.doubleDissolve = true;
        look.dissolveMap = new Vector3(0.5f, 0.5f, 0f);
        return look;
    }

    // A mesh profile (rings, helices, cylinders, crescents): the texture gives the band, V carries the flow.
    public static Look Band(Texture2D shape, float scrollV = 0f)
    {
        Look look = Base(shape);
        look.scroll = new Vector4(0f, scrollV, 0f, scrollV * 0.5f);
        look.dissolveMap = new Vector3(0.7f, 0f, 0.3f);
        return look;
    }

    // Grows in along V (vines, roots): Custom1.x cuts by V, a little noise for a ragged tip.
    public static Look Grow(Texture2D shape)
    {
        Look look = Base(shape);
        look.dissolveMap = new Vector3(0.15f, 0f, 0.85f);
        look.edgeWidth = 0.03f;
        return look;
    }

    public Look Lines() { particles = false; return this; }
    public Look Opacity(float value) { opacity = value; return this; }
    public Look Steps(float cut, float mid, float bright) { steps = new Vector4(cut, mid, bright, steps.w); return this; }
    public Look Rim(float width) { rim = width; return this; }
    public Look Scroll(Vector4 value) { scroll = value; return this; }
    public Look Distort(float amount, float scale = 1f) { distort = amount; noiseScale = scale; return this; }
    public Look Additive() { additive = true; return this; }
}

public sealed class ElementPalette
{
    public string name;
    public Tones main, core, accent, mist;
    public Color light;
}

public static class ElementMaterials
{
    public const string Folder = "Assets/_Staging/ElementalVFX/Data/Materials";
    private static bool rebuild;
    private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
    private static readonly Dictionary<string, string> Signatures = new Dictionary<string, string>();

    public static void Begin(bool overwrite)
    {
        rebuild = overwrite;
        Cache.Clear();
        Signatures.Clear();
        Directory.CreateDirectory(Folder);
    }

    // One material per element and key, made once (inspector tuning kept) unless the art is rebuilt. A key asked for
    // again with other tones or another look gets its own numbered material instead of silently sharing the first.
    public static Material Get(string element, string key, Tones tones, Look look)
    {
        string signature = Signature(tones, look);
        string path = $"{Folder}/M_EFX_{element}_{key}.mat";
        for (int i = 2; Signatures.TryGetValue(path, out string seen) && seen != signature; i++)
            path = $"{Folder}/M_EFX_{element}_{key}{i}.mat";
        Signatures[path] = signature;
        if (Cache.TryGetValue(path, out Material cached)) return cached;
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null && !rebuild)
        {
            Cache[path] = material;
            return material;
        }

        bool created = material == null;
        if (created) material = new Material(Shader.Find("Crab/ElementFX"));
        material.SetTexture("_MainTex", look.shape);
        material.SetTexture("_NoiseTex", look.noise);
        material.SetFloat("_NoiseScale", look.noiseScale);
        material.SetVector("_Scroll", look.scroll);
        material.SetFloat("_Distort", look.distort);
        material.SetColor("_ColorDark", tones.dark);
        material.SetColor("_ColorMid", tones.mid);
        material.SetColor("_ColorBright", tones.bright);
        material.SetColor("_EdgeColor", tones.bright * Mathf.Max(1f, tones.glow));
        material.SetColor("_RimColor", Color.Lerp(tones.bright, Color.white, 0.5f));
        material.SetFloat("_Glow", tones.glow);
        material.SetVector("_Steps", look.steps);
        material.SetFloat("_Opacity", look.opacity);
        material.SetFloat("_Lit", look.lit);
        material.SetFloat("_LitAmount", look.litAmount);
        material.SetFloat("_Rim", look.rim);
        material.SetVector("_DissolveMap", look.dissolveMap);
        material.SetFloat("_EdgeWidth", look.edgeWidth);
        material.SetFloat("_DoubleDissolve", look.doubleDissolve ? 1f : 0f);
        material.SetFloat("_SweepDepth", look.sweepDepth);
        material.SetFloat("_UseCustom", look.particles ? 1f : 0f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)(look.additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        material.SetFloat("_ZWrite", look.zWrite ? 1f : 0f);
        material.renderQueue = look.zWrite ? 2999 : (look.additive ? 3010 : 3000);
        if (created) AssetDatabase.CreateAsset(material, path);
        else EditorUtility.SetDirty(material);
        Cache[path] = material;
        return material;
    }

    private static string Signature(Tones t, Look l) =>
        $"{t.dark}{t.mid}{t.bright}{t.glow}|{(l.shape ? l.shape.name : "")}|{(l.noise ? l.noise.name : "")}|{l.noiseScale}|{l.scroll}|{l.distort}|" +
        $"{l.additive}|{l.lit}|{l.litAmount}|{l.rim}|{l.dissolveMap}|{l.edgeWidth}|{l.doubleDissolve}|{l.sweepDepth}|{l.zWrite}|{l.opacity}|{l.steps}|{l.particles}";
}

// One particle layer. Starts as a single still billboard at the parent, world space, no emission; each call adds one
// behaviour. Sizes in metres, times in seconds (F(n) = n frames at 24 fps), angles in degrees.
public sealed class L
{
    public readonly ParticleSystem system;
    private readonly ParticleSystemRenderer render;
    private readonly List<ParticleSystem.Burst> bursts = new List<ParticleSystem.Burst>();

    private static readonly List<ParticleSystemVertexStream> Streams = new List<ParticleSystemVertexStream>
    {
        ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
        ParticleSystemVertexStream.UV, ParticleSystemVertexStream.Custom1XYZW
    };

    public static float F(float frames) => frames / 24f;

    public L(Transform parent, string name, Material material, Vector3 position = default)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        system = go.AddComponent<ParticleSystem>();
        render = go.GetComponent<ParticleSystemRenderer>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = system.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = 0.5f;
        main.startSpeed = 0f;
        main.startSize = 1f;
        main.startColor = Color.white;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 400;

        var emission = system.emission;
        emission.rateOverTime = 0f;
        var shape = system.shape;
        shape.enabled = false;

        var custom = system.customData;
        custom.enabled = true;
        custom.SetMode(ParticleSystemCustomData.Custom1, ParticleSystemCustomDataMode.Vector);
        custom.SetVectorComponentCount(ParticleSystemCustomData.Custom1, 4);
        custom.SetVector(ParticleSystemCustomData.Custom1, 0, 0f);
        custom.SetVector(ParticleSystemCustomData.Custom1, 1, 0f);
        custom.SetVector(ParticleSystemCustomData.Custom1, 2, 0f);
        custom.SetVector(ParticleSystemCustomData.Custom1, 3, new ParticleSystem.MinMaxCurve(0f, 1f));

        render.renderMode = ParticleSystemRenderMode.Billboard;
        render.sharedMaterial = material;
        render.SetActiveVertexStreams(Streams);
        render.maxParticleSize = 4f;
        render.minParticleSize = 0f;
        render.sortMode = ParticleSystemSortMode.Distance;
        render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        render.receiveShadows = false;
        render.alignment = ParticleSystemRenderSpace.View;
    }

    public GameObject Go => system.gameObject;

    // ---- main ----
    public L Dur(float seconds, bool loop = false) { var m = system.main; m.duration = seconds; m.loop = loop; return this; }
    public L Life(float a, float b = -1f) { var m = system.main; m.startLifetime = Range(a, b); return this; }
    public L Size(float a, float b = -1f) { var m = system.main; m.startSize = Range(a, b); return this; }
    public L Size3(Vector3 size) { var m = system.main; m.startSize3D = true; m.startSizeX = size.x; m.startSizeY = size.y; m.startSizeZ = size.z; return this; }
    public L Speed(float a, float b = -1f) { var m = system.main; m.startSpeed = Range(a, b); return this; }
    public L Delay(float a, float b = -1f) { var m = system.main; m.startDelay = Range(a, b); return this; }
    public L Gravity(float g) { var m = system.main; m.gravityModifier = g; return this; }
    public L Local() { var m = system.main; m.simulationSpace = ParticleSystemSimulationSpace.Local; return this; }
    public L Max(int count) { var m = system.main; m.maxParticles = count; return this; }
    public L Tint(Color colour) { var m = system.main; m.startColor = colour; return this; }
    public L Tint(Color a, Color b) { var m = system.main; m.startColor = new ParticleSystem.MinMaxGradient(a, b); return this; }

    public L Rot(float a, float b = -1f)
    {
        var m = system.main;
        m.startRotation = b < 0f ? a * Mathf.Deg2Rad : new ParticleSystem.MinMaxCurve(a * Mathf.Deg2Rad, b * Mathf.Deg2Rad);
        return this;
    }

    public L Rot3(Vector3 a, Vector3 b)
    {
        var m = system.main;
        m.startRotation3D = true;
        m.startRotationX = new ParticleSystem.MinMaxCurve(a.x * Mathf.Deg2Rad, b.x * Mathf.Deg2Rad);
        m.startRotationY = new ParticleSystem.MinMaxCurve(a.y * Mathf.Deg2Rad, b.y * Mathf.Deg2Rad);
        m.startRotationZ = new ParticleSystem.MinMaxCurve(a.z * Mathf.Deg2Rad, b.z * Mathf.Deg2Rad);
        return this;
    }

    public L Rot3(Vector3 fixedDegrees) => Rot3(fixedDegrees, fixedDegrees);

    // ---- emission ----
    public L Burst(int count, float at = 0f, int cycles = 1, float every = 0.05f)
    {
        bursts.Add(new ParticleSystem.Burst(at, new ParticleSystem.MinMaxCurve(count), cycles, every));
        var e = system.emission;
        e.SetBursts(bursts.ToArray());
        return this;
    }

    public L Rate(float perSecond) { var e = system.emission; e.rateOverTime = perSecond; return this; }
    public L RateDist(float perMetre) { var e = system.emission; e.rateOverDistance = perMetre; return this; }

    // ---- shape ----
    private ParticleSystem.ShapeModule Shape(ParticleSystemShapeType type)
    {
        var s = system.shape;
        s.enabled = true;
        s.shapeType = type;
        return s;
    }

    public L Sphere(float radius, float thickness = 1f) { var s = Shape(ParticleSystemShapeType.Sphere); s.radius = radius; s.radiusThickness = thickness; return this; }
    public L Hemi(float radius, float thickness = 1f) { var s = Shape(ParticleSystemShapeType.Hemisphere); s.radius = radius; s.radiusThickness = thickness; s.rotation = new Vector3(-90f, 0f, 0f); return this; }
    public L Cone(float angle, float radius, Vector3 euler = default) { var s = Shape(ParticleSystemShapeType.Cone); s.angle = angle; s.radius = Mathf.Max(radius, 0.0001f); s.rotation = euler; return this; }
    public L Up(float angle, float radius = 0.01f) => Cone(angle, radius, new Vector3(-90f, 0f, 0f));
    public L Box(Vector3 size) { var s = Shape(ParticleSystemShapeType.Box); s.scale = size; return this; }

    // Flat circle on the ground, emitting outward along it; edge = 1 emits only from the rim.
    public L Ring(float radius, float edge = 0f, bool loopArc = false, float arcSpeed = 1f)
    {
        var s = Shape(ParticleSystemShapeType.Circle);
        s.radius = radius;
        s.radiusThickness = 1f - edge;
        s.rotation = new Vector3(-90f, 0f, 0f);
        if (loopArc)
        {
            s.arcMode = ParticleSystemShapeMultiModeValue.Loop;
            s.arcSpeed = arcSpeed;
        }
        return this;
    }

    public L ShapeScale(Vector3 scale) { var s = system.shape; s.scale = scale; return this; }
    public L ShapeAt(Vector3 position) { var s = system.shape; s.position = position; return this; }
    public L ShapeTurn(Vector3 euler) { var s = system.shape; s.rotation = euler; return this; }
    public L AlignToDirection() { var s = system.shape; s.alignToDirection = true; return this; }
    public L Scatter(float amount) { var s = system.shape; s.randomDirectionAmount = amount; return this; }

    // ---- over life ----
    public L SizeOver(params float[] timeValue) { var s = system.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1f, Curve(timeValue)); return this; }

    // Separate axes: z follows x unless given (round meshes keep round while y squashes or stretches).
    public L SizeXY(float[] x, float[] y, float[] z = null)
    {
        var s = system.sizeOverLifetime;
        s.enabled = true;
        s.separateAxes = true;
        s.x = new ParticleSystem.MinMaxCurve(1f, Curve(x));
        s.y = new ParticleSystem.MinMaxCurve(1f, Curve(y));
        s.z = new ParticleSystem.MinMaxCurve(1f, Curve(z ?? x));
        return this;
    }

    // Pop: 0 to 118% in the first tenth, settle to 100%, hold, shrink out. The anime appear-hold-vanish.
    public L Pop(float shrinkFrom = 0.7f) => SizeOver(0f, 0f, 0.1f, 1.18f, 0.2f, 1f, shrinkFrom, 1f, 1f, 0f);
    public L Swell(float from = 0.3f) => SizeOver(0f, from, 0.25f, 0.9f, 1f, 1.05f);
    public L Shrink() => SizeOver(0f, 1f, 1f, 0f);

    // Alpha over life: with Crab/ElementFX alpha shrinks the shape with a hard edge rather than fading it.
    public L Fade(params float[] timeAlpha)
    {
        var c = system.colorOverLifetime;
        c.enabled = true;
        var gradient = new Gradient();
        var alphas = new GradientAlphaKey[timeAlpha.Length / 2];
        for (int i = 0; i < alphas.Length; i++) alphas[i] = new GradientAlphaKey(timeAlpha[i * 2 + 1], timeAlpha[i * 2]);
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alphas);
        c.color = gradient;
        return this;
    }

    // Colour over life (alpha 1), for tints that cool or darken: pairs of (time, colour).
    public L Shift(params (float t, Color c)[] keys)
    {
        var c = system.colorOverLifetime;
        c.enabled = true;
        var gradient = new Gradient();
        var colours = new GradientColorKey[keys.Length];
        for (int i = 0; i < keys.Length; i++) colours[i] = new GradientColorKey(keys[i].c, keys[i].t);
        gradient.SetKeys(colours, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        c.color = gradient;
        return this;
    }

    public L Dissolve(params float[] timeValue) => CustomCurve(0, timeValue);
    public L Band(params float[] timeValue) => CustomCurve(1, timeValue);
    public L Sweep(params float[] timeValue) => CustomCurve(2, timeValue);

    private L CustomCurve(int component, float[] timeValue)
    {
        var custom = system.customData;
        custom.SetVector(ParticleSystemCustomData.Custom1, component, new ParticleSystem.MinMaxCurve(1f, Curve(timeValue)));
        return this;
    }

    public L Spin(float a, float b = -1f)
    {
        var r = system.rotationOverLifetime;
        r.enabled = true;
        r.z = b < 0f ? a * Mathf.Deg2Rad : new ParticleSystem.MinMaxCurve(a * Mathf.Deg2Rad, b * Mathf.Deg2Rad);
        return this;
    }

    public L Spin3(Vector3 degPerSecond)
    {
        var r = system.rotationOverLifetime;
        r.enabled = true;
        r.separateAxes = true;
        r.x = degPerSecond.x * Mathf.Deg2Rad;
        r.y = degPerSecond.y * Mathf.Deg2Rad;
        r.z = degPerSecond.z * Mathf.Deg2Rad;
        return this;
    }

    // Burst then brake (Cartoon FX's explosions): speed is clamped toward `limit`, `dampen` per frame.
    public L Brake(float limit, float dampen = 0.15f)
    {
        var l = system.limitVelocityOverLifetime;
        l.enabled = true;
        l.limit = limit;
        l.dampen = dampen;
        return this;
    }

    public L Drag(float drag)
    {
        var l = system.limitVelocityOverLifetime;
        l.enabled = true;
        l.limit = 1000f;
        l.drag = drag;
        return this;
    }

    public L Wobble(float strength, float frequency = 0.6f, float scroll = 0.4f)
    {
        var n = system.noise;
        n.enabled = true;
        n.strength = strength;
        n.frequency = frequency;
        n.scrollSpeed = scroll;
        n.damping = true;
        n.quality = ParticleSystemNoiseQuality.Medium;
        return this;
    }

    public L Vel(Vector3 v, bool local = false)
    {
        var o = VelocityModule(local);
        o.x = v.x;
        o.y = v.y;
        o.z = v.z;
        return this;
    }

    // Orbit round the system's axes (degrees per second becomes radians), with a radial push.
    public L Orbit(Vector3 degPerSecond, float radial = 0f)
    {
        var o = VelocityModule(true);
        o.x = 0f;
        o.y = 0f;
        o.z = 0f;
        o.orbitalX = degPerSecond.x * Mathf.Deg2Rad;
        o.orbitalY = degPerSecond.y * Mathf.Deg2Rad;
        o.orbitalZ = degPerSecond.z * Mathf.Deg2Rad;
        o.radial = radial;
        return this;
    }

    private ParticleSystem.VelocityOverLifetimeModule VelocityModule(bool local)
    {
        var o = system.velocityOverLifetime;
        o.enabled = true;
        o.space = local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
        return o;
    }

    public L Force(Vector3 f)
    {
        var o = system.forceOverLifetime;
        o.enabled = true;
        o.x = f.x;
        o.y = f.y;
        o.z = f.z;
        return this;
    }

    public L Collide(float bounce = 0.4f, float dampen = 0.3f, float lifeLoss = 0f)
    {
        var c = system.collision;
        c.enabled = true;
        c.type = ParticleSystemCollisionType.World;
        c.mode = ParticleSystemCollisionMode.Collision3D;
        c.quality = ParticleSystemCollisionQuality.High;
        c.bounce = bounce;
        c.dampen = dampen;
        c.lifetimeLoss = lifeLoss;
        c.radiusScale = 0.5f;
        c.enableDynamicColliders = true;
        return this;
    }

    // Child layer spawned per particle on death, collision or birth.
    public L Sub(L child, ParticleSystemSubEmitterType when, bool inheritColour = false)
    {
        child.Go.transform.SetParent(system.transform, false);
        var s = system.subEmitters;
        s.enabled = true;
        s.AddSubEmitter(child.system, when, inheritColour ? ParticleSystemSubEmitterProperties.InheritColor : ParticleSystemSubEmitterProperties.InheritNothing);
        return this;
    }

    public L Trail(Material material, float life, float width = 1f, float ratio = 1f)
    {
        var t = system.trails;
        t.enabled = true;
        t.mode = ParticleSystemTrailMode.PerParticle;
        t.ratio = ratio;
        t.lifetime = life;
        t.minVertexDistance = 0.05f;
        t.widthOverTrail = new ParticleSystem.MinMaxCurve(width, Curve(0f, 1f, 1f, 0f));
        t.dieWithParticles = true;
        t.sizeAffectsWidth = true;
        t.textureMode = ParticleSystemTrailTextureMode.Stretch;
        t.inheritParticleColor = true;
        render.trailMaterial = material;
        return this;
    }

    // ---- render ----
    public L Stretch(float lengthScale = 2f, float speedScale = 0.05f)
    {
        render.renderMode = ParticleSystemRenderMode.Stretch;
        render.lengthScale = lengthScale;
        render.velocityScale = speedScale;
        return this;
    }

    public L Flat() { render.renderMode = ParticleSystemRenderMode.HorizontalBillboard; return this; }
    public L Upright() { render.renderMode = ParticleSystemRenderMode.VerticalBillboard; return this; }

    public L Mesh(Mesh mesh, ParticleSystemRenderSpace align = ParticleSystemRenderSpace.Local)
    {
        render.renderMode = ParticleSystemRenderMode.Mesh;
        render.mesh = mesh;
        render.alignment = align;
        return this;
    }

    public L Meshes(Mesh[] meshes, ParticleSystemRenderSpace align = ParticleSystemRenderSpace.World)
    {
        render.renderMode = ParticleSystemRenderMode.Mesh;
        render.SetMeshes(meshes);
        render.alignment = align;
        return this;
    }

    public L Facing(ParticleSystemRenderSpace align) { render.alignment = align; return this; }
    public L Order(float fudge) { render.sortingFudge = fudge; return this; }

    public L Sheet(int x, int y)
    {
        var s = system.textureSheetAnimation;
        s.enabled = true;
        s.mode = ParticleSystemAnimationMode.Grid;
        s.numTilesX = x;
        s.numTilesY = y;
        s.animation = ParticleSystemAnimationType.WholeSheet;
        s.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f);
        s.cycleCount = 1;
        return this;
    }

    // ---- helpers ----
    private static ParticleSystem.MinMaxCurve Range(float a, float b) => b < 0f ? new ParticleSystem.MinMaxCurve(a) : new ParticleSystem.MinMaxCurve(a, b);

    public static AnimationCurve Curve(params float[] timeValue)
    {
        var keys = new Keyframe[timeValue.Length / 2];
        for (int i = 0; i < keys.Length; i++) keys[i] = new Keyframe(timeValue[i * 2], timeValue[i * 2 + 1]);
        var curve = new AnimationCurve(keys);
        for (int i = 0; i < keys.Length; i++) curve.SmoothTangents(i, 0f);
        return curve;
    }
}

// One effect under construction: the parts the cues drive, the cues themselves and the flight.
public sealed class Fx
{
    public readonly Transform root;
    public readonly ElementFX fx;
    public readonly ElementPalette p;
    private readonly List<ElementCue> cues = new List<ElementCue>();

    public Fx(Transform parent, string name, ElementPalette palette, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        root = go.transform;
        fx = go.AddComponent<ElementFX>();
        p = palette;
    }

    public Transform Part(string name, Vector3 position, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent != null ? parent : root, false);
        go.transform.localPosition = position;
        return go.transform;
    }

    public Fx At(float seconds, CueAction action, Transform part = null, float amount = 0f)
    {
        cues.Add(new ElementCue { at = seconds, action = action, part = part != null ? part.gameObject : null, amount = amount });
        return this;
    }

    public Material M(string key, Tones tones, Look look) => ElementMaterials.Get(p.name, key, tones, look);

    public Light Lamp(Transform parent, float range = 7f)
    {
        var light = new GameObject("Light").AddComponent<Light>();
        light.transform.SetParent(parent, false);
        light.type = LightType.Point;
        light.color = p.light;
        light.range = range;
        light.intensity = 0f;
        light.shadows = LightShadows.None;
        fx.glowLight = light;
        return light;
    }

    // The skeleton sets the loop and hold rate; designs add cues after it; the bay builder commits once at the end.
    public void Loop(float loopEvery, float stepRate = 12f)
    {
        fx.loopEvery = loopEvery;
        fx.stepRate = stepRate;
    }

    public void Commit() => fx.cues = cues.ToArray();
}
