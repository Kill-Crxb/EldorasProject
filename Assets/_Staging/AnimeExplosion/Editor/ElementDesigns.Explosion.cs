using CrabSystem;
using UnityEngine;
using static L;

// Explosions rebuilt as particle shells on the elemental kit (Crab/ElementFX, ElementLayers), Cartoon FX 2 style: every
// layer does one job. Toon fire balls blown out and braked, their shading pocketed by the cellular noise (Coyote07_0117)
// and dissolving through the same cells (Gregory Oliveira's look), dark toon smoke balls behind them that outlive the
// fire, then a flash, spikes, sparks, rings and scorch. Smooth timing: no held frames (ElementFX stepRate 0, no 1s
// window). Built by ExplosionShellBayBuilder into the "Explosions" Bay; the elemental bays don't list these.
public static partial class ElementDesigns
{
    public static readonly ElementPalette Boom = new ElementPalette
    {
        name = "Explosion", light = C(1f, 0.6f, 0.25f),
        main = T(C(0.72f, 0.13f, 0.04f), C(1f, 0.46f, 0.06f), C(1f, 0.9f, 0.4f), 2f),
        core = T(C(1f, 0.72f, 0.25f), C(1f, 0.95f, 0.62f), C(1f, 1f, 0.95f), 3.5f),
        accent = T(C(0.85f, 0.25f, 0.03f), C(1f, 0.65f, 0.15f), C(1f, 0.95f, 0.6f), 2.5f),
        mist = T(C(0.09f, 0.08f, 0.09f), C(0.21f, 0.19f, 0.21f), C(0.37f, 0.34f, 0.35f))
    };

    private static readonly Tones BoomDust = T(C(0.4f, 0.34f, 0.28f), C(0.6f, 0.54f, 0.46f), C(0.8f, 0.76f, 0.68f));
    private static readonly Tones BoomRock = T(C(0.2f, 0.17f, 0.15f), C(0.36f, 0.32f, 0.29f), C(0.55f, 0.5f, 0.45f));

    public static Design[] ExplosionDesigns => new[]
    {
        D(Kind.Blast, "Toon Blast", "The classic: flash, fire balls blown out and braked,\ndark smoke rolling up behind, sparks, ring, scorch", ToonBlast),
        D(Kind.Blast, "Fire Cluster", "Gregory's look: a packed cluster of fire balls,\nshadow pockets growing in the cells, dissolving to smoke", FireCluster),
        D(Kind.Blast, "Billow", "The flipbook: a fireball that smoke swallows,\nfire glinting inside, two waves of smoke, long fade", Billow),
        D(Kind.Blast, "Ground Blast", "A pillar of fire balls and a smoke cap, dust ring\nrolling out low, rocks thrown, ring and scorch", GroundBlast),
        D(Kind.Blast, "Snappy", "A game hit at chest height: flash, a handful\nof fire balls, a puff of smoke, gone in a second", Snappy),
        D(Kind.Blast, "Big Bang", "Sparks suck in, then a white dome, rings, a big\nfire burst, a smoke ring on the floor and a rising column", BigBang)
    };

    // ---------- Layers ----------

    // A toon ball shaded by the cellular noise: the sweep pushes the cells down a tone (the pockets), the dissolve eats
    // through the same cells, with a hot edge.
    private static Look CellBall()
    {
        Look look = Look.Ball(ElementArt.Puff);
        look.noise = ElementArt.CellNoise;
        look.edgeWidth = 0.08f;
        look.sweepDepth = 0.45f;
        return look;
    }

    private static L BoomCore(Fx f, Transform at, float size, float life = 0.3f) =>
        new L(at, "Core", f.M("Core", f.p.core, Look.Glow(ElementArt.Orb))).Burst(1).Life(life).Size(size)
            .SizeOver(0f, 0.3f, 0.15f, 1.1f, 1f, 0.2f).Fade(0f, 1f, 0.6f, 1f, 1f, 0f).Order(-3f);

    // Fire balls blown out of a sphere and braked: swell past full, pockets grow, dissolve out.
    private static L BoomFire(Fx f, Transform at, int count, float speed, float size, float life, float radius = 0.3f, string key = "Fire") =>
        new L(at, "Fire", f.M(key, f.p.main, CellBall())).Sphere(radius).Burst(count).Speed(speed * 0.5f, speed).Brake(0.5f, 0.2f)
            .Life(life * 0.75f, life).Size(size * 0.6f, size).Rot(0f, 360f).Spin(-40f, 40f)
            .SizeOver(0f, 0.25f, 0.1f, 1.15f, 0.3f, 1f, 1f, 0.85f).Sweep(0f, 0f, 0.35f, 0.15f, 1f, 0.9f)
            .Dissolve(0f, 0f, 0.45f, 0f, 1f, 1f).Order(-1f);

    // Dark toon smoke balls behind the fire: slower, bigger, rising, swelling as they go.
    private static L BoomSmoke(Fx f, Transform at, int count, float speed, float size, float life, float rise, float radius = 0.4f, string key = "Smoke") =>
        new L(at, "Smoke", f.M(key, f.p.mist, Look.Ball(ElementArt.Puff))).Sphere(radius).Burst(count).Speed(speed * 0.5f, speed)
            .Brake(Mathf.Max(0.4f, rise), 0.15f).Vel(Vector3.up * rise).Life(life * 0.75f, life).Size(size * 0.65f, size).Rot(0f, 360f).Spin(-20f, 20f)
            .SizeOver(0f, 0.4f, 0.3f, 1f, 1f, 1.3f).Sweep(0f, 0.1f, 1f, 0.7f).Dissolve(0f, 0f, 0.6f, 0f, 1f, 1f).Order(1f);

    // Low dust rolled outward along the floor.
    private static L BoomDustRing(Fx f, Transform at, int count, float speed, float size, float life) =>
        new L(at, "Dust", f.M("Dust", BoomDust, Look.Ball(ElementArt.Puff))).Ring(0.6f).Burst(count).Speed(speed * 0.7f, speed)
            .Brake(0.8f, 0.2f).Vel(Vector3.up * 0.3f).Life(life * 0.75f, life).Size(size * 0.6f, size).Rot(0f, 360f)
            .SizeOver(0f, 0.4f, 0.3f, 1f, 1f, 1.25f).Sweep(0f, 0f, 1f, 0.6f).Dissolve(0f, 0f, 0.5f, 0f, 1f, 1f).Order(2f);

    // ---------- Takes ----------

    private static void ToonBlast(Fx f)
    {
        var p = f.p;
        Transform blast = f.Part("Blast", Vector3.up * 1.2f);
        Transform floor = f.Part("Floor", Vector3.up * 0.03f);

        Flash(f, blast, p.core, 4f);
        Spikes(f, blast, p.accent, 4.4f);
        BoomCore(f, blast, 2.4f);
        BoomFire(f, blast, 14, 7f, 1.2f, 0.8f);
        BoomSmoke(f, blast, 10, 4f, 1.6f, 1.6f, 1.2f).Delay(F(3));
        Sparks(f, blast, p.accent, 24, 9f, 0.9f, 0.6f, "Spark");
        Shockwave(f, floor, p.main, 6f, F(8));
        Decal(f, floor, ElementArt.Splat, p.mist, 3.5f, 2.2f, "Scorch");

        BoomTimesheet(f, blast, floor, 2.8f);
    }

    private static void FireCluster(Fx f)
    {
        var p = f.p;
        Transform blast = f.Part("Blast", Vector3.up * 1.6f);
        Transform floor = f.Part("Floor", Vector3.up * 0.03f);

        Flash(f, blast, p.core, 3f);
        BoomCore(f, blast, 2.8f, 0.4f);
        BoomFire(f, blast, 18, 2.5f, 1.4f, 1.3f, 0.9f).Brake(0.3f, 0.3f)
            .Sweep(0f, 0f, 0.2f, 0.2f, 0.7f, 0.55f, 1f, 0.95f).Dissolve(0f, 0f, 0.55f, 0f, 1f, 1f);
        BoomFire(f, blast, 8, 1.5f, 0.9f, 0.9f, 0.5f, "FireHot").Order(-2f);
        BoomSmoke(f, blast, 14, 1.5f, 1.6f, 2.2f, 0.8f, 0.9f).Delay(F(8));
        Sparks(f, blast, p.accent, 12, 6f, 0.8f, 0.5f, "Spark");
        Decal(f, floor, ElementArt.Splat, p.mist, 3f, 2.6f, "Scorch");

        BoomTimesheet(f, blast, floor, 3.6f);
    }

    private static void Billow(Fx f)
    {
        var p = f.p;
        Transform blast = f.Part("Blast", Vector3.up * 1.4f);
        Transform floor = f.Part("Floor", Vector3.up * 0.03f);

        Flash(f, blast, p.core, 3.5f);
        BoomCore(f, blast, 2.2f);
        BoomFire(f, blast, 12, 4f, 1.2f, 0.9f);
        BoomSmoke(f, blast, 12, 3.5f, 1.8f, 2.6f, 1f).Delay(F(4));
        BoomSmoke(f, blast, 10, 1.5f, 2.2f, 3f, 1.4f, 0.8f, "SmokeLate").Delay(F(10));
        BoomFire(f, blast, 10, 0.6f, 0.55f, 1f, 1.1f, "Glint").Vel(Vector3.up * 1f).Brake(1f, 0.2f).Delay(F(6));
        Sparks(f, blast, p.accent, 16, 7f, 1f, 0.6f, "Spark");

        BoomTimesheet(f, blast, floor, 4.4f);
    }

    private static void GroundBlast(Fx f)
    {
        var p = f.p;
        Transform blast = f.Part("Blast", Vector3.up * 0.4f);
        Transform cap = f.Part("Cap", Vector3.up * 4.5f);
        Transform floor = f.Part("Floor", Vector3.up * 0.03f);

        Flash(f, f.Part("FlashAt", Vector3.up * 0.8f, blast), p.core, 4f);
        BoomCore(f, blast, 2.6f);
        BoomFire(f, blast, 14, 11f, 1.3f, 0.75f).Up(18f, 0.4f).Brake(2.5f, 0.12f).Gravity(0.2f);
        BoomSmoke(f, cap, 12, 2.5f, 1.8f, 2.2f, 1.4f, 0.8f).Delay(F(6));
        BoomDustRing(f, floor, 22, 8f, 1.2f, 1.2f);
        Chunks(f, blast, BoomRock, ElementArt.Rocks, 10, 9f, 0.35f, 1.6f, "Debris").Up(45f, 0.3f);
        Sparks(f, blast, p.accent, 20, 9f, 1f, 1f, "Spark").Up(40f, 0.2f);
        Shockwave(f, floor, p.main, 8f, F(9));
        Decal(f, floor, ElementArt.Splat, p.mist, 4.5f, 2.4f, "Scorch");

        BoomTimesheet(f, blast, floor, 3.8f, cap);
    }

    private static void Snappy(Fx f)
    {
        var p = f.p;
        Transform blast = f.Part("Blast", Vector3.up * 1.2f);
        Transform floor = f.Part("Floor", Vector3.up * 0.03f);

        Flash(f, blast, p.core, 2f, 3);
        Spikes(f, blast, p.accent, 2.2f);
        BoomCore(f, blast, 1.3f, 0.2f);
        BoomFire(f, blast, 8, 5f, 0.7f, 0.45f, 0.15f);
        BoomSmoke(f, blast, 5, 2.5f, 0.9f, 0.8f, 0.8f, 0.2f).Delay(F(2));
        Sparks(f, blast, p.accent, 14, 7f, 0.5f, 0.5f, "Spark");
        Shockwave(f, blast, p.main, 2.6f, F(5), true);

        BoomTimesheet(f, blast, floor, 1.6f);
    }

    private static void BigBang(Fx f)
    {
        var p = f.p;
        Transform tell = f.Part("Tell", Vector3.up * 1.6f);
        Transform blast = f.Part("Blast", Vector3.up * 1.6f);
        Transform column = f.Part("Column", Vector3.up * 0.5f);
        Transform floor = f.Part("Floor", Vector3.up * 0.03f);

        new L(tell, "Gather", f.M("Gather", p.accent, Look.Glow(ElementArt.Streak))).Stretch(1.5f, 0.08f).Sphere(3.5f, 0.05f)
            .Burst(14).Burst(14, F(4)).Speed(-9f, -7f).Life(0.35f, 0.4f).Size(0.12f, 0.2f).Fade(0f, 0f, 0.2f, 1f, 1f, 0.6f);
        new L(tell, "Ball", f.M("Core", p.core, Look.Glow(ElementArt.Orb))).Burst(1).Life(F(10)).Size(1.2f)
            .SizeOver(0f, 0f, 0.8f, 0.7f, 1f, 1f).Order(-3f);

        Flash(f, blast, p.core, 7f, 5);
        BoomCore(f, blast, 4f, 0.45f);
        new L(blast, "Dome", f.M("Dome", p.core, Look.Band(ElementArt.BandV).Additive())).Mesh(ElementArt.Dome)
            .Burst(1).Life(0.55f).Size(5.5f).SizeOver(0f, 0.15f, 0.3f, 1f, 1f, 1.12f).Dissolve(0f, 0f, 0.35f, 0f, 1f, 1f);
        BoomFire(f, blast, 24, 9f, 1.6f, 0.9f, 0.5f);
        Sparks(f, blast, p.accent, 40, 12f, 1.2f, 0.8f, "Spark");
        Shockwave(f, floor, p.main, 12f, F(11));
        Shockwave(f, blast, p.core, 7f, F(7), true, "RingHot");
        BoomDustRing(f, floor, 26, 10f, 1.6f, 1.6f);
        BoomSmoke(f, column, 14, 4f, 1.8f, 2.6f, 2f, 0.6f, "SmokeColumn").Up(12f, 0.6f).Delay(F(6));
        Decal(f, floor, ElementArt.Splat, p.mist, 8f, 3f, "Scorch");

        float boom = F(10);
        f.Lamp(f.Part("LightAt", Vector3.up * 1.6f), 14f);
        f.Loop(4.8f, 0f);
        f.fx.onesWindow = 0f;
        f.At(0f, CueAction.Play, tell).At(0f, CueAction.Glow, null, 1f)
         .At(boom, CueAction.Play, blast).At(boom, CueAction.Play, floor).At(boom, CueAction.Play, column)
         .At(boom, CueAction.Flash, null, 14f).At(boom, CueAction.Glow, null, 2.5f).At(boom + 0.9f, CueAction.Glow, null, 0f);
    }

    // One bang at the start: the parts play together, a flash and a short glow on the light. Smooth timing.
    private static void BoomTimesheet(Fx f, Transform blast, Transform floor, float loopEvery, Transform extra = null)
    {
        f.Lamp(f.Part("LightAt", Vector3.up * 1.2f), 10f);
        f.Loop(loopEvery, 0f);
        f.fx.onesWindow = 0f;
        f.fx.flicker = 0f;
        f.At(0f, CueAction.Play, blast).At(0f, CueAction.Play, floor).At(0f, CueAction.Flash, null, 9f)
         .At(0f, CueAction.Glow, null, 2f).At(0.5f, CueAction.Glow, null, 0f);
        if (extra != null) f.At(0f, CueAction.Play, extra);
    }
}
