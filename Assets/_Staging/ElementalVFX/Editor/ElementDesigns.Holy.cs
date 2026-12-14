using CrabSystem;
using UnityEngine;
using static L;

// Holy is ceremony: a rune circle first, then light arrives from above in hard-edged shafts, gold with a white
// core and a pale blue accent. Feathers and slow motes for the after.
public static partial class ElementDesigns
{
    private static Design[] HolyDesigns => new[]
    {
        D(Kind.Shot, "Light Lance", "A rune spins open, a crystal lance of light\nflies dead straight; a cross flash and rays on hit", LightLance),
        D(Kind.Shot, "Star Volley", "Four stars wheel round a bright core on a\ncorkscrew; they scatter into a shower of small stars", StarVolley),
        D(Kind.Blast, "Judgement Pillar", "A rune circle turns and gathers motes, then a\nshaft of light slams down; rays, feathers, rings", JudgementPillar),
        D(Kind.Blast, "Sanctuary", "A golden dome on a turning rune; rings climb\nthe dome, motes and feathers drift inside", Sanctuary),
        D(Kind.Aura, "Blessing", "A light shaft drops on the target, a halo locks\nabove the head, rays and feathers while it holds", Blessing),
        D(Kind.Aura, "Radiance", "A turning sun disc behind the body, rays sweeping,\npulses of light rolling out; sparkles fall", Radiance)
    };

    private static L RuneCircle(Fx f, Transform at, float size, float life, float spin, string key = "Rune") =>
        new L(at, "Rune", f.M(key, f.p.main, Look.Toon(ElementArt.Rune).Additive())).Flat().Burst(1).Life(life).Size(size).Spin(spin)
            .SizeOver(0f, 0f, 0.06f, 1.1f, 0.12f, 1f, 0.85f, 1f, 1f, 0f).Order(9f);

    private static L Feathers(Fx f, Transform at, int count, float speed, float life) =>
        new L(at, "Feathers", f.M("Feather", f.p.mist, Look.Toon(ElementArt.Feather).Rim(0.2f))).Burst(count).Sphere(0.3f)
            .Speed(speed * 0.5f, speed).Brake(0.6f, 0.15f).Gravity(0.06f).Wobble(0.5f, 0.6f).Life(life * 0.7f, life).Size(0.16f, 0.26f)
            .Rot(0f, 360f).Spin(-160f, 160f).SizeOver(0f, 0.5f, 0.1f, 1f, 0.8f, 1f, 1f, 0f);

    private static L Rays(Fx f, Transform at, Tones tones, int count, float length, float life, string key = "Ray") =>
        new L(at, "Rays", f.M(key, tones, Look.Glow(ElementArt.Streak))).Burst(count).Sphere(0.1f).Speed(0.01f).Stretch(length / 0.09f, 0f)
            .Life(life).Size(0.06f, 0.12f).SizeOver(0f, 0f, 0.12f, 1.2f, 0.3f, 1f, 1f, 0f);

    private static L Shaft(Fx f, Transform at, Tones tones, float radius, float height, float life, string key = "Shaft") =>
        new L(at, "Shaft", f.M(key, tones, Look.Band(ElementArt.Stripes, -2.5f).Additive())).Mesh(ElementArt.Cylinder, ParticleSystemRenderSpace.World)
            .Burst(1).Life(life).Size3(new Vector3(radius, height, radius))
            .SizeXY(new[] { 0f, 0.1f, 0.1f, 1.3f, 0.25f, 1f, 0.75f, 1f, 1f, 0f }, new[] { 0f, 1f, 1f, 1f });

    private static void LightLance(Fx f)
    {
        Shot s = MakeShot(f, 34f, 4f, 9f, F(8));
        var p = f.p;

        new L(s.muzzle, "Rune", f.M("Rune", p.main, Look.Toon(ElementArt.Rune).Additive())).Burst(1).Life(F(10)).Size(1.6f).Spin(360f)
            .SizeOver(0f, 0f, 0.25f, 1.1f, 0.4f, 1f, 1f, 0.6f).Fade(0f, 1f, 0.7f, 1f, 1f, 0f);
        Motes(f, s.muzzle, p.core, 0f, 0.8f, 0f, F(6), "Spark").Burst(14).Sphere(0.8f, 0f).Speed(-4f);
        Flash(f, s.muzzle, p.core, 1.6f).Delay(F(7));

        // The lance: a crystal on its side along the flight, a white core and a soft glow round it.
        new L(s.core, "Lance", f.M("Lance", p.core, Look.Facet(ElementArt.Flat).Rim(0.3f))).Local().Mesh(ElementArt.Crystal)
            .Rot3(new Vector3(90f, 0f, 0f)).ShapeAt(Vector3.zero).Burst(1).Life(3f).Size3(new Vector3(0.22f, 1.6f, 0.22f));
        new L(s.core, "Glow", f.M("Glow", p.main, Look.Glow(ElementArt.Streak))).Local().Burst(1).Life(3f).Size3(new Vector3(2.2f, 0.55f, 1f))
            .Facing(ParticleSystemRenderSpace.View).Order(1f);
        Ribbon(f, s.trail, p.core, 0.14f, 0.16f, "Streak");
        new L(s.trail, "Motes", f.M("Spark", p.core, Look.Glow(ElementArt.Star))).Dur(1f, true).RateDist(3f).Sphere(0.15f).Speed(0.2f, 0.6f)
            .Life(0.4f, 0.6f).Size(0.08f, 0.14f).Rot(0f, 45f).SizeOver(0f, 1f, 1f, 0f);

        new L(s.impact, "Cross", f.M("Flash", p.core, Look.Glow(ElementArt.Star))).Burst(1).Life(F(6)).Size(3.6f)
            .SizeXY(new[] { 0f, 0.4f, 0.2f, 1.2f, 1f, 0.2f }, new[] { 0f, 1.4f, 0.2f, 1.3f, 1f, 0.3f }).Order(-2f);
        Rays(f, s.impact, p.main, 10, 2.4f, F(8));
        Shockwave(f, s.impact, p.main, 2.2f, F(8), true);
        Feathers(f, s.impact, 10, 4f, 1.3f).Cone(70f, 0.1f);
        RuneCircle(f, s.residue, 2.2f, 1.2f, 90f);
    }

    private static void StarVolley(Fx f)
    {
        Shot s = MakeShot(f, 14f, 3f, 7f);
        var p = f.p;
        f.fx.spiral = 0.25f;
        f.fx.spiralTurns = 2f;

        Flash(f, s.muzzle, p.core, 1.4f);
        Sparks(f, s.muzzle, p.core, 10, 5f, 0.3f, 0f, "Spark").Cone(35f, 0.05f);

        new L(s.core, "Core", f.M("Core", p.core, Look.Glow(ElementArt.Orb))).Local().Burst(1).Life(3f).Size(0.4f).Order(-1f);
        new L(s.core, "Stars", f.M("Star", p.main, Look.Glow(ElementArt.Star))).Local().Burst(4).Ring(0.5f, 1f).ShapeTurn(Vector3.zero)
            .Orbit(new Vector3(0f, 0f, 400f)).Life(3f).Size(0.42f).Spin(240f);
        new L(s.core, "Blue", f.M("Mote", p.accent, Look.Glow(ElementArt.Star))).Local().Burst(4).Ring(0.3f, 1f).ShapeTurn(Vector3.zero)
            .Orbit(new Vector3(0f, 0f, -600f)).Life(3f).Size(0.2f).Spin(-360f);
        Ribbon(f, s.trail, p.main, 0.2f, 0.25f, "Ribbon");
        new L(s.trail, "Dust", f.M("Mote", p.accent, Look.Glow(ElementArt.Star))).Dur(1f, true).RateDist(6f).Sphere(0.4f).Gravity(0.2f)
            .Life(0.4f, 0.7f).Size(0.06f, 0.12f).Rot(0f, 45f).SizeOver(0f, 1f, 1f, 0f);

        Flash(f, s.impact, p.core, 2.4f);
        new L(s.impact, "Shower", f.M("Star", p.main, Look.Glow(ElementArt.Star))).Burst(26).Sphere(0.15f).Speed(3f, 8f).Brake(1f, 0.15f)
            .Gravity(0.5f).Life(0.5f, 0.9f).Size(0.12f, 0.25f).Rot(0f, 45f).Spin(-300f, 300f).SizeOver(0f, 1f, 0.6f, 1f, 1f, 0f);
        Shockwave(f, s.impact, p.main, 2f, F(7), true).Burst(1, F(3));
        Shockwave(f, s.impact, p.accent, 1.4f, F(6), true, "RingBlue");
        Motes(f, s.residue, p.core, 0f, 0.5f, 1.2f, 1f, "Spark").Burst(10).Dur(0.4f, false);
    }

    private static void JudgementPillar(Fx f)
    {
        var p = f.p;
        Transform tell = f.Part("Tell", Vector3.up * 0.04f);
        Transform strike = f.Part("Strike", Vector3.zero);
        const float windup = 0.9f;

        RuneCircle(f, tell, 4.5f, windup + 1.4f, 45f);
        RuneCircle(f, tell, 3f, windup + 1.3f, -80f, "RuneInner");
        Motes(f, tell, p.core, 30f, 2f, 0.6f, 0.8f, "Spark").Ring(2.1f, 1f).Dur(windup, false);
        new L(tell, "Gather", f.M("Spark", p.core, Look.Glow(ElementArt.Star)), Vector3.up * 6f).Burst(16).Sphere(1.5f).Vel(Vector3.down * 7f)
            .Life(F(18)).Size(0.1f, 0.18f).Rot(0f, 45f).SizeOver(0f, 0f, 0.3f, 1f, 1f, 0.5f).Delay(F(4));

        Shaft(f, strike, p.main, 1.8f, 12f, 1.1f);
        Shaft(f, strike, p.core, 0.9f, 12f, 0.95f, "ShaftCore");
        Flash(f, f.Part("FlashAt", Vector3.up * 1f, strike), p.core, 5f);
        Rays(f, f.Part("RaysAt", Vector3.up * 0.5f, strike), p.main, 14, 3f, F(10));
        Shockwave(f, strike, p.main, 8f, F(10));
        Shockwave(f, strike, p.accent, 5f, F(12), false, "RingBlue").Delay(F(2));
        Feathers(f, f.Part("FeathersAt", Vector3.up * 2f, strike), 24, 6f, 1.8f).Sphere(1f);
        Sparks(f, strike, p.core, 30, 9f, 0.8f, 0.3f, "Spark").Up(60f, 0.6f);

        MakeBlast(f, 3.4f);
        f.At(0f, CueAction.Play, tell).At(0f, CueAction.Glow, null, 0.8f)
         .At(windup, CueAction.Play, strike).At(windup, CueAction.Flash, null, 12f).At(windup, CueAction.Glow, null, 2.5f)
         .At(windup + 1f, CueAction.Glow, null, 0f);
    }

    private static void Sanctuary(Fx f)
    {
        var p = f.p;
        Transform zone = f.Part("Zone", Vector3.zero);
        Transform close = f.Part("Close", Vector3.up * 1.5f);
        const float hold = 4f;

        RuneCircle(f, f.Part("RuneAt", Vector3.up * 0.04f, zone), 7f, hold, 20f);
        new L(zone, "Dome", f.M("Dome", p.main, Look.Facet(ElementArt.Flat).Rim(0.35f).Opacity(0.3f).Additive())).Mesh(ElementArt.Dome, ParticleSystemRenderSpace.World)
            .Burst(1).Life(hold).Size(3.4f).SizeOver(0f, 0f, 0.05f, 1.06f, 0.1f, 1f, 0.9f, 1f, 1f, 1.1f).Dissolve(0f, 0f, 0.88f, 0f, 1f, 1f);
        new L(zone, "Climb", f.M("Ring", p.main, Look.Band(ElementArt.BandV).Additive())).Mesh(ElementArt.Ring).Dur(1f, true).Rate(1.6f)
            .Vel(Vector3.up * 2.6f).Life(1.3f).Size(3.4f).SizeOver(0f, 1f, 0.5f, 0.86f, 1f, 0f).Fade(0f, 0f, 0.15f, 1f, 1f, 0f);
        Motes(f, zone, p.core, 14f, 2.6f, 0.5f, 1.4f, "Spark").Ring(2.8f).ShapeAt(Vector3.up * 0.3f);
        new L(zone, "Drift", f.M("Feather", p.mist, Look.Toon(ElementArt.Feather).Rim(0.2f)), Vector3.up * 3f).Dur(1f, true).Rate(3f).Sphere(2f)
            .Gravity(0.04f).Wobble(0.5f, 0.6f).Life(1.8f, 2.4f).Size(0.16f, 0.24f).Rot(0f, 360f).Spin(-120f, 120f).SizeOver(0f, 0f, 0.1f, 1f, 0.8f, 1f, 1f, 0f);
        Shockwave(f, zone, p.main, 8f, F(10));
        Flash(f, f.Part("FlashAt", Vector3.up * 1f, zone), p.core, 3f);

        Sparks(f, close, p.core, 24, 5f, 0.6f, 0.2f, "Spark").Sphere(2f);
        Feathers(f, close, 14, 2f, 1.4f).Sphere(1.6f);

        MakeBlast(f, hold + 1.6f);
        f.At(0f, CueAction.Play, zone).At(0f, CueAction.Flash, null, 5f).At(0f, CueAction.Glow, null, 1.2f)
         .At(hold - 0.6f, CueAction.StopEmitting, zone).At(hold - 0.2f, CueAction.Play, close).At(hold, CueAction.Glow, null, 0f);
    }

    private static void Blessing(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 1f);
        var p = f.p;

        Shaft(f, a.apply, p.main, 0.9f, 8f, 0.6f);
        Shaft(f, a.apply, p.core, 0.45f, 8f, 0.5f, "ShaftCore");
        RuneCircle(f, f.Part("RuneAt", Vector3.up * 0.04f, a.apply), 2.6f, 1.2f, 60f);
        Feathers(f, f.Part("FeathersAt", Vector3.up * 1.6f, a.apply), 14, 3f, 1.4f).Sphere(0.6f);

        // The halo sits flat above the head; a second, wider ring spins slower inside a soft glow.
        Transform head = f.Part("Halo", Vector3.up * 2.15f, a.loop);
        new L(head, "Halo", f.M("Halo", p.core, Look.Band(ElementArt.BandV).Additive())).Local().Mesh(ElementArt.Ring).Burst(1)
            .Life(a.hold - F(4)).Size(0.42f).Pop(0.95f);
        new L(head, "HaloOuter", f.M("Ring", p.main, Look.Band(ElementArt.Stripes, 0.8f).Additive())).Local().Mesh(ElementArt.Ring).Burst(1)
            .Life(a.hold - F(4)).Size(0.55f).Spin3(new Vector3(0f, 90f, 0f)).Pop(0.95f);
        new L(a.loop, "Rays", f.M("Ray", p.main, Look.Glow(ElementArt.Streak)), Vector3.up * 1.2f).Dur(1f, true).Rate(5f).Box(new Vector3(0.8f, 0f, 0.4f))
            .Upright().Life(0.5f, 0.8f).Size3(new Vector3(0.12f, 2.6f, 1f)).SizeXY(new[] { 0f, 0f, 0.3f, 1f, 1f, 0f }, new[] { 0f, 1f, 1f, 1f });
        Motes(f, a.loop, p.core, 9f, 0.6f, 0.9f, 1.3f, "Spark").ShapeAt(Vector3.up * 0.4f);
        new L(a.loop, "Fall", f.M("Feather", p.mist, Look.Toon(ElementArt.Feather).Rim(0.2f)), Vector3.up * 2.6f).Dur(1f, true).Rate(2.5f).Sphere(0.6f)
            .Gravity(0.06f).Wobble(0.5f, 0.6f).Life(1.4f, 1.8f).Size(0.14f, 0.2f).Rot(0f, 360f).Spin(-120f, 120f).SizeOver(0f, 0f, 0.1f, 1f, 0.8f, 1f, 1f, 0f);

        Sparks(f, f.Part("HaloBreak", Vector3.up * 2.15f, a.expire), p.core, 12, 3f, 0.6f, 0.4f, "Spark").Ring(0.42f, 1f);
        Motes(f, a.expire, p.core, 0f, 0.5f, 2f, 0.8f, "Spark").Burst(14).Dur(0.3f, false);
    }

    private static void Radiance(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 1.6f);
        var p = f.p;
        f.fx.flicker = 0.15f;
        Transform back = f.Part("Back", new Vector3(0f, 1.25f, 0.35f), a.loop);

        new L(back, "Sun", f.M("Sun", p.main, Look.Glow(ElementArt.Burst))).Local().Burst(1).Life(a.hold - F(4)).Size(2.4f).Spin(40f).Pop(0.95f).Order(2f);
        new L(back, "Disc", f.M("Core", p.core, Look.Glow(ElementArt.Orb))).Local().Burst(1).Life(a.hold - F(4)).Size(1.2f).Pop(0.95f).Order(1f);
        new L(back, "Sweep", f.M("Ray", p.main, Look.Glow(ElementArt.Streak))).Local().Dur(1f, true).Rate(10f).Ring(0.6f, 1f).ShapeTurn(Vector3.zero)
            .Speed(0.01f).Stretch(14f, 0f).Life(0.4f, 0.6f).Size(0.05f, 0.09f).SizeOver(0f, 0f, 0.3f, 1f, 1f, 0f).Order(3f);
        new L(a.loop, "Pulse", f.M("Ring", p.main, Look.Band(ElementArt.BandV).Additive()), Vector3.up * 0.05f).Mesh(ElementArt.Ring).Dur(0.8f, true)
            .Burst(1).Life(0.7f).Size(3f).SizeOver(0f, 0.2f, 1f, 1f).Fade(0f, 1f, 1f, 0f);
        new L(a.loop, "Sparkle", f.M("Spark", p.core, Look.Glow(ElementArt.Star)), Vector3.up * 2.4f).Dur(1f, true).Rate(10f).Sphere(0.7f)
            .Gravity(0.15f).Life(0.6f, 0.9f).Size(0.08f, 0.15f).Rot(0f, 45f).SizeOver(0f, 0f, 0.2f, 1f, 1f, 0f);

        Flash(f, f.Part("FlashAt", Vector3.up * Chest, a.apply), p.core, 3f);
        Rays(f, f.Part("RaysAt", Vector3.up * Chest, a.apply), p.main, 12, 2f, F(8));
        Shockwave(f, a.apply, p.main, 3f, F(8));
        Sparks(f, f.Part("SparksAt", Vector3.up * 1.3f, a.expire), p.core, 20, 4f, 0.6f, 0.3f, "Spark");
    }
}
