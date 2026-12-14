using System;
using System.Collections.Generic;
using CrabSystem;
using UnityEngine;
using static L;

// The element designs: every element gets two takes each of a projectile, an AOE and a buff, built from the layers in
// ElementLayers. This file holds the palettes, the three skeletons (shot, aura, blast) and the shared recipes; each
// element's designs live in its own ElementDesigns.<Element>.cs.
//
// Stand geometry: a shot flies along +X from the caster's hand (Muzzle) to a dummy Range metres away; AOEs sit on the
// floor at the stand; auras sit on a dummy at the stand. Timing: 24 fps frames (F), impacts on 1s, bodies on 2s,
// lingering zones and auras on 3s (ElementFX.stepRate).

public static partial class ElementDesigns
{
    public const float Range = 10f;
    public static readonly Vector3 Muzzle = new Vector3(0.6f, 1.35f, 0f);
    public static readonly Vector3 Hit = new Vector3(Range - 0.45f, 1.15f, 0f);
    public const float Chest = 1.05f;

    public enum Kind { Shot, Blast, Aura }

    public struct Design
    {
        public string title;
        public string sign;
        public Kind kind;
        public Action<Fx> build;
    }

    // A property, not a field: the palettes and design lists live in other files of this partial class, and static
    // field initialisers across files run in no fixed order.
    public static List<(ElementPalette palette, Design[] designs)> All => new List<(ElementPalette, Design[])>
    {
        (Water, WaterDesigns), (Ice, IceDesigns), (Lightning, LightningDesigns), (Fire, FireDesigns), (Wind, WindDesigns),
        (Earth, EarthDesigns), (Growth, GrowthDesigns), (Shadow, ShadowDesigns), (Holy, HolyDesigns), (Rot, RotDesigns)
    };

    private static Design D(Kind kind, string title, string sign, Action<Fx> build) =>
        new Design { kind = kind, title = title, sign = sign, build = build };

    private static Color C(float r, float g, float b) => new Color(r, g, b, 1f);
    private static Tones T(Color dark, Color mid, Color bright, float glow = 1f) => new Tones(dark, mid, bright, glow);

    // ---------- Palettes ----------

    public static readonly ElementPalette Water = new ElementPalette
    {
        name = "Water", light = C(0.4f, 0.7f, 1f),
        main = T(C(0.07f, 0.27f, 0.62f), C(0.16f, 0.55f, 0.95f), C(0.78f, 0.95f, 1f)),
        core = T(C(0.3f, 0.7f, 1f), C(0.7f, 0.95f, 1f), C(1f, 1f, 1f), 1.6f),
        accent = T(C(0.55f, 0.75f, 0.92f), C(0.86f, 0.96f, 1f), C(1f, 1f, 1f)),
        mist = T(C(0.5f, 0.68f, 0.85f), C(0.72f, 0.86f, 0.96f), C(0.92f, 0.98f, 1f))
    };

    public static readonly ElementPalette Ice = new ElementPalette
    {
        name = "Ice", light = C(0.55f, 0.85f, 1f),
        main = T(C(0.2f, 0.42f, 0.75f), C(0.52f, 0.82f, 1f), C(0.93f, 1f, 1f)),
        core = T(C(0.4f, 0.85f, 1f), C(0.75f, 1f, 1f), C(1f, 1f, 1f), 2f),
        accent = T(C(0.12f, 0.25f, 0.55f), C(0.3f, 0.55f, 0.85f), C(0.7f, 0.9f, 1f)),
        mist = T(C(0.62f, 0.78f, 0.92f), C(0.84f, 0.94f, 1f), C(1f, 1f, 1f))
    };

    public static readonly ElementPalette Lightning = new ElementPalette
    {
        name = "Lightning", light = C(0.6f, 0.7f, 1f),
        main = T(C(0.32f, 0.2f, 0.85f), C(0.45f, 0.62f, 1f), C(0.92f, 0.96f, 1f), 2.5f),
        core = T(C(0.5f, 0.6f, 1f), C(0.85f, 0.92f, 1f), C(1f, 1f, 1f), 3f),
        accent = T(C(0.85f, 0.6f, 0.1f), C(1f, 0.88f, 0.3f), C(1f, 1f, 0.85f), 2.5f),
        mist = T(C(0.16f, 0.16f, 0.26f), C(0.32f, 0.32f, 0.45f), C(0.55f, 0.55f, 0.7f))
    };

    public static readonly ElementPalette Fire = new ElementPalette
    {
        name = "Fire", light = C(1f, 0.55f, 0.2f),
        main = T(C(0.62f, 0.1f, 0.03f), C(1f, 0.42f, 0.05f), C(1f, 0.88f, 0.35f), 2f),
        core = T(C(1f, 0.55f, 0.1f), C(1f, 0.88f, 0.45f), C(1f, 1f, 0.9f), 3f),
        accent = T(C(0.75f, 0.2f, 0.02f), C(1f, 0.6f, 0.1f), C(1f, 0.95f, 0.6f), 2.5f),
        mist = T(C(0.12f, 0.1f, 0.1f), C(0.3f, 0.27f, 0.27f), C(0.52f, 0.48f, 0.46f))
    };

    public static readonly ElementPalette Wind = new ElementPalette
    {
        name = "Wind", light = C(0.75f, 1f, 0.9f),
        main = T(C(0.42f, 0.72f, 0.66f), C(0.74f, 0.95f, 0.89f), C(1f, 1f, 1f)),
        core = T(C(0.6f, 0.9f, 0.85f), C(0.9f, 1f, 0.97f), C(1f, 1f, 1f), 1.4f),
        accent = T(C(0.22f, 0.48f, 0.14f), C(0.45f, 0.72f, 0.25f), C(0.78f, 0.92f, 0.42f)),
        mist = T(C(0.55f, 0.5f, 0.42f), C(0.76f, 0.71f, 0.61f), C(0.92f, 0.89f, 0.82f))
    };

    public static readonly ElementPalette Earth = new ElementPalette
    {
        name = "Earth", light = C(1f, 0.7f, 0.35f),
        main = T(C(0.26f, 0.18f, 0.12f), C(0.5f, 0.37f, 0.25f), C(0.74f, 0.62f, 0.44f)),
        core = T(C(0.85f, 0.35f, 0.08f), C(1f, 0.7f, 0.2f), C(1f, 0.95f, 0.6f), 2f),
        accent = T(C(0.36f, 0.34f, 0.3f), C(0.55f, 0.53f, 0.48f), C(0.78f, 0.76f, 0.7f)),
        mist = T(C(0.5f, 0.42f, 0.32f), C(0.73f, 0.65f, 0.53f), C(0.91f, 0.86f, 0.74f))
    };

    public static readonly ElementPalette Growth = new ElementPalette
    {
        name = "Growth", light = C(0.6f, 1f, 0.5f),
        main = T(C(0.1f, 0.38f, 0.14f), C(0.3f, 0.7f, 0.22f), C(0.75f, 0.98f, 0.45f)),
        core = T(C(0.5f, 0.9f, 0.4f), C(0.82f, 1f, 0.62f), C(1f, 1f, 0.88f), 2f),
        accent = T(C(0.85f, 0.4f, 0.55f), C(1f, 0.7f, 0.8f), C(1f, 0.95f, 0.97f)),
        mist = T(C(0.17f, 0.26f, 0.1f), C(0.33f, 0.47f, 0.17f), C(0.52f, 0.68f, 0.28f))
    };

    public static readonly ElementPalette Shadow = new ElementPalette
    {
        name = "Shadow", light = C(0.6f, 0.3f, 1f),
        main = T(C(0.03f, 0.01f, 0.06f), C(0.16f, 0.06f, 0.28f), C(0.45f, 0.25f, 0.75f)),
        core = T(C(0.45f, 0.08f, 0.5f), C(0.8f, 0.25f, 0.85f), C(1f, 0.65f, 1f), 2.2f),
        accent = T(C(0.0f, 0.0f, 0.0f), C(0.06f, 0.03f, 0.1f), C(0.2f, 0.1f, 0.3f)),
        mist = T(C(0.08f, 0.05f, 0.12f), C(0.2f, 0.14f, 0.3f), C(0.38f, 0.3f, 0.5f))
    };

    public static readonly ElementPalette Holy = new ElementPalette
    {
        name = "Holy", light = C(1f, 0.9f, 0.6f),
        main = T(C(0.9f, 0.58f, 0.15f), C(1f, 0.85f, 0.4f), C(1f, 1f, 0.88f), 2f),
        core = T(C(1f, 0.88f, 0.55f), C(1f, 1f, 0.82f), C(1f, 1f, 1f), 3f),
        accent = T(C(0.55f, 0.7f, 1f), C(0.8f, 0.9f, 1f), C(1f, 1f, 1f), 1.5f),
        mist = T(C(0.92f, 0.82f, 0.6f), C(1f, 0.95f, 0.82f), C(1f, 1f, 0.96f))
    };

    public static readonly ElementPalette Rot = new ElementPalette
    {
        name = "Rot", light = C(0.6f, 1f, 0.2f),
        main = T(C(0.2f, 0.32f, 0.04f), C(0.45f, 0.7f, 0.1f), C(0.82f, 1f, 0.35f)),
        core = T(C(0.5f, 0.9f, 0.1f), C(0.8f, 1f, 0.3f), C(1f, 1f, 0.7f), 2f),
        accent = T(C(0.18f, 0.08f, 0.22f), C(0.38f, 0.18f, 0.42f), C(0.6f, 0.4f, 0.62f)),
        mist = T(C(0.22f, 0.26f, 0.1f), C(0.38f, 0.45f, 0.18f), C(0.58f, 0.66f, 0.3f))
    };

    // ---------- Skeletons ----------

    public sealed class Shot
    {
        public Transform muzzle, body, core, trail, impact, residue;
        public float launch, arrive;
    }

    // Muzzle flash, then the body flies to the dummy (core in body space, trail left in the world), then the impact
    // facing back at the caster and a residue on the floor below it. The light rides the body.
    public static Shot MakeShot(Fx f, float speed, float muzzleFlash = 3f, float impactFlash = 7f, float launch = 3f / 24f)
    {
        var s = new Shot { launch = launch };
        s.muzzle = f.Part("Muzzle", Muzzle);
        s.muzzle.localRotation = Quaternion.LookRotation(Vector3.right);
        s.body = f.Part("Body", Muzzle);
        s.core = f.Part("Core", Vector3.zero, s.body);
        s.trail = f.Part("Trail", Vector3.zero, s.body);
        s.impact = f.Part("Impact", Hit);
        s.impact.localRotation = Quaternion.LookRotation(Vector3.left);
        s.residue = f.Part("Residue", new Vector3(Hit.x, 0.03f, 0f));

        f.fx.body = s.body;
        f.fx.travelFrom = Muzzle + Vector3.right * 0.3f;
        f.fx.travelTo = Hit;
        float travel = (Hit - f.fx.travelFrom).magnitude / speed;
        s.arrive = launch + travel;
        f.Lamp(s.body);

        f.At(0f, CueAction.Play, s.muzzle).At(0f, CueAction.Flash, null, muzzleFlash)
         .At(launch, CueAction.Play, s.core).At(launch, CueAction.Play, s.trail).At(launch, CueAction.Travel, null, travel)
         .At(launch, CueAction.Glow, null, 1.2f)
         .At(s.arrive, CueAction.Clear, s.core).At(s.arrive, CueAction.StopEmitting, s.trail)
         .At(s.arrive, CueAction.Play, s.impact).At(s.arrive, CueAction.Flash, null, impactFlash).At(s.arrive, CueAction.Glow, null, 0f)
         .At(s.arrive + F(2), CueAction.Play, s.residue);
        f.Loop(s.arrive + 2.4f);
        return s;
    }

    public sealed class Aura
    {
        public Transform apply, loop, expire;
        public float hold;
    }

    // Apply burst, a loop that runs while the buff holds, an expire burst. On 3s while it holds.
    public static Aura MakeAura(Fx f, float hold = 3.2f, float glow = 1.4f)
    {
        var a = new Aura { hold = hold };
        a.apply = f.Part("Apply", Vector3.zero);
        a.loop = f.Part("Loop", Vector3.zero);
        a.expire = f.Part("Expire", Vector3.zero);
        f.Lamp(f.Part("LightAt", Vector3.up * Chest), 5f);
        f.At(0f, CueAction.Play, a.apply).At(0f, CueAction.Flash, null, 4f)
         .At(F(4), CueAction.Play, a.loop).At(F(4), CueAction.Glow, null, glow)
         .At(hold, CueAction.StopEmitting, a.loop).At(hold, CueAction.Play, a.expire)
         .At(hold, CueAction.Glow, null, 0f).At(hold, CueAction.Flash, null, 2f);
        f.Loop(hold + 1.8f, 8f);
        return a;
    }

    // An AOE's light at waist height; designs write their own cues.
    public static Transform MakeBlast(Fx f, float loopEvery, float stepRate = 12f)
    {
        f.Lamp(f.Part("LightAt", Vector3.up * 1.2f), 9f);
        f.Loop(loopEvery, stepRate);
        return f.root;
    }

    // ---------- Shared recipes ----------

    // A 4-point star on 1s: big first drawing, gone in 4 frames. The impact frame in world space.
    public static L Flash(Fx f, Transform at, Tones tones, float size, int frames = 4) =>
        new L(at, "Flash", f.M("Flash", tones, Look.Glow(ElementArt.Star)))
            .Burst(1).Life(F(frames)).Size(size).Rot(0f, 45f).SizeOver(0f, 0.7f, 0.2f, 1.25f, 1f, 0.4f).Fade(0f, 1f, 1f, 0.35f).Order(-2f);

    // The spiky burst shape behind the star, one frame longer.
    public static L Spikes(Fx f, Transform at, Tones tones, float size) =>
        new L(at, "Spikes", f.M("Burst", tones, Look.Glow(ElementArt.Burst)))
            .Burst(1).Life(F(5)).Size(size).Rot(0f, 360f).SizeOver(0f, 0.4f, 0.25f, 1.1f, 1f, 1f).Fade(0f, 1f, 1f, 0.2f).Order(-1f);

    // Expanding mesh ring that thins out. Flat on the ground, or standing in the part's XY plane facing its +Z.
    public static L Shockwave(Fx f, Transform at, Tones tones, float size, float life, bool standing = false, string key = "Ring") =>
        new L(at, "Shockwave", f.M(key, tones, Look.Band(ElementArt.BandV)))
            .Mesh(ElementArt.Ring).Rot3(standing ? new Vector3(90f, 0f, 0f) : Vector3.zero).Burst(1).Life(life).Size(size)
            .SizeOver(0f, 0.15f, 0.35f, 0.8f, 1f, 1f).Fade(0f, 1f, 0.5f, 0.8f, 1f, 0f);

    // Stretched streaks out of a point: brake hard, fall, dim.
    public static L Sparks(Fx f, Transform at, Tones tones, int count, float speed, float life, float gravity = 1f, string key = "Spark") =>
        new L(at, "Sparks", f.M(key, tones, Look.Glow(ElementArt.Streak)))
            .Stretch(1.6f, 0.06f).Sphere(0.1f).Burst(count).Speed(speed * 0.5f, speed).Life(life * 0.6f, life).Size(0.12f, 0.22f)
            .Gravity(gravity).Brake(speed * 0.2f, 0.12f).Fade(0f, 1f, 0.6f, 0.8f, 1f, 0f);

    // Toon balls blown out and braked (Cartoon FX's WW explosion), shading rolling across, dissolving out.
    public static L Balls(Fx f, Transform at, Tones tones, int count, float speed, float size, float life, string key = "Ball", Texture2D shape = null) =>
        new L(at, "Balls", f.M(key, tones, Look.Ball(shape ?? ElementArt.Puff)))
            .Sphere(0.2f).Burst(count).Speed(speed * 0.6f, speed).Brake(0.4f, 0.22f).Life(life * 0.7f, life).Size(size * 0.6f, size)
            .Rot(0f, 360f).SizeOver(0f, 0.3f, 0.12f, 1.1f, 0.5f, 1f, 1f, 0.75f).Sweep(0f, 0f, 1f, 0.9f).Dissolve(0f, 0f, 0.55f, 0f, 1f, 1f);

    // Ground mark that eats itself from the middle out.
    public static L Decal(Fx f, Transform at, Texture2D texture, Tones tones, float size, float life, string key) =>
        new L(at, "Decal", f.M(key, tones, Look.Ground(texture)))
            .Flat().Burst(1).Life(life).Size(size).Rot(0f, 360f).SizeOver(0f, 0.5f, 0.08f, 1f, 1f, 1f)
            .Band(0f, 1f, 0.55f, 1f, 1f, 0.06f).Dissolve(0f, 0f, 0.55f, 0f, 1f, 0.85f).Order(10f);

    // Small rising glow dots.
    public static L Motes(Fx f, Transform at, Tones tones, float rate, float radius, float rise, float life, string key = "Mote", Texture2D shape = null) =>
        new L(at, "Motes", f.M(key, tones, Look.Glow(shape ?? ElementArt.Orb)))
            .Dur(1f, true).Rate(rate).Sphere(radius).Vel(Vector3.up * rise).Speed(0f, 0.3f).Life(life * 0.6f, life).Size(0.06f, 0.14f)
            .Wobble(0.4f, 0.8f).Fade(0f, 0.2f, 0.15f, 1f, 1f, 0f);

    // Puffs left behind along a flight: shrink away with a hard edge.
    public static L Puffs(Fx f, Transform at, Tones tones, float perMetre, float size, float life, string key = "Puff", Texture2D shape = null) =>
        new L(at, "Puffs", f.M(key, tones, Look.Ball(shape ?? ElementArt.Orb)))
            .Dur(1f, true).RateDist(perMetre).Sphere(0.08f).Speed(0f, 0.4f).Life(life * 0.6f, life).Size(size * 0.6f, size)
            .SizeOver(0f, 1f, 1f, 0.35f).Fade(0f, 1f, 1f, 0f).Sweep(0f, 0.1f, 1f, 0.8f);

    // Chunks (rocks, ice) thrown out, tumbling, bouncing on the floor, shrinking out.
    public static L Chunks(Fx f, Transform at, Tones tones, Mesh[] meshes, int count, float speed, float size, float life, string key) =>
        new L(at, "Chunks", f.M(key, tones, Look.Facet(ElementArt.Flat)))
            .Meshes(meshes).Sphere(0.15f).Burst(count).Speed(speed * 0.5f, speed).Life(life * 0.7f, life).Size(size * 0.5f, size)
            .Rot3(Vector3.zero, Vector3.one * 360f).Spin3(new Vector3(400f, 300f, 200f)).Gravity(1.6f).Collide(0.35f, 0.4f)
            .SizeOver(0f, 1f, 0.8f, 1f, 1f, 0f);

    // A ribbon left behind a moving part (TrailRenderer), toon-cut across its width, tapering to nothing.
    public static TrailRenderer Ribbon(Fx f, Transform at, Tones tones, float width, float time, string key = "Ribbon", Texture2D shape = null)
    {
        var trail = new GameObject("Ribbon").AddComponent<TrailRenderer>();
        trail.transform.SetParent(at, false);
        trail.sharedMaterial = f.M(key, tones, Look.Toon(shape ?? ElementArt.BandV).Lines());
        trail.time = time;
        trail.widthMultiplier = width;
        trail.widthCurve = Curve(0f, 1f, 0.6f, 0.6f, 1f, 0f);
        trail.minVertexDistance = 0.08f;
        trail.alignment = LineAlignment.View;
        trail.textureMode = LineTextureMode.Stretch;
        trail.numCapVertices = 2;
        trail.emitting = false;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0.2f, 1f) });
        trail.colorGradient = gradient;
        return trail;
    }

    public static ElementBolt Bolt(Fx f, Transform at, Vector3 from, Vector3 to, Tones tones, float width, float life, int branches = 3, string key = "Bolt")
    {
        var go = new GameObject("Bolt");
        go.transform.SetParent(at, false);
        go.SetActive(false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = f.M(key, tones, Look.Glow(ElementArt.BandV).Lines());
        line.textureMode = LineTextureMode.Stretch;
        line.alignment = LineAlignment.View;
        line.numCapVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.widthCurve = Curve(0f, 0.4f, 0.15f, 1f, 0.85f, 1f, 1f, 0.3f);
        var bolt = go.AddComponent<ElementBolt>();
        bolt.from = from;
        bolt.to = to;
        bolt.width = width;
        bolt.life = life;
        bolt.branches = branches;
        return bolt;
    }
}
