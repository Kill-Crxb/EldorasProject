using CrabSystem;
using UnityEngine;
using static L;

// Shadow is ink, never light: alpha-blended near-black shapes with a purple bright tone, and only small magenta
// glints glowing. Moves are pulls inward then lashes outward; pools spread on the floor.
public static partial class ElementDesigns
{
    private static Design[] ShadowDesigns => new[]
    {
        D(Kind.Shot, "Shadow Orb", "An ink ball with a magenta eye, wisps pulled\nback; sucks in on hit, then bursts and pools", ShadowOrb),
        D(Kind.Shot, "Shadow Tendril", "An ink blob slides along the floor leaving pools;\ntendrils and spikes lash up under the target", ShadowTendril),
        D(Kind.Blast, "Abyss Pool", "A pool opens with a magenta rim; tendrils rise,\nmotes are dragged down, then it closes inward", AbyssPool),
        D(Kind.Blast, "Eclipse Burst", "A dark dome swells with crescents circling it,\nholds a beat, and pops into ink and broken rings", EclipseBurst),
        D(Kind.Aura, "Shroud", "Stealth buff: ink smoke wraps and rolls over\nthe body, wisps rise, a magenta glint now and then", Shroud),
        D(Kind.Aura, "Fear", "Debuff: dark rings tighten round the head,\nink drips and shakes; a lash of spikes on apply", Fear)
    };

    private static L Ink(Fx f, Transform at, int count, float speed, float size, float life) =>
        Balls(f, at, f.p.main, count, speed, size, life, "Ink", ElementArt.Puff);

    private static L Wisps(Fx f, Transform at, float rate, float size, float life, float rise) =>
        Tongues(f, at, f.p.main, rate, size, life, rise, "Wisp");

    private static L Glints(Fx f, Transform at, float rate, float radius) =>
        new L(at, "Glints", f.M("Glint", f.p.core, Look.Glow(ElementArt.Star))).Dur(1f, true).Rate(rate).Sphere(radius)
            .Life(F(4), F(6)).Size(0.12f, 0.22f).Rot(0f, 45f).SizeOver(0f, 0.6f, 0.3f, 1.1f, 1f, 0f);

    private static L Pool(Fx f, Transform at, float size, float life) =>
        Decal(f, at, ElementArt.Splat, f.p.accent, size, life, "Pool");

    private static L Suck(Fx f, Transform at, int count, float radius, float frames) =>
        new L(at, "Suck", f.M("Mote", f.p.core, Look.Glow(ElementArt.Streak))).Stretch(2f, 0.05f).Burst(count).Sphere(radius, 0f)
            .Speed(-radius / F(frames)).Life(F(frames)).Size(0.06f, 0.1f).SizeOver(0f, 0.4f, 0.6f, 1f, 1f, 0.2f);

    private static void ShadowOrb(Fx f)
    {
        Shot s = MakeShot(f, 11f, 3f, 6f, F(5));
        var p = f.p;

        Suck(f, s.muzzle, 12, 0.9f, 4f);
        Ink(f, s.muzzle, 5, 2f, 0.4f, 0.4f).Delay(F(4)).Cone(35f, 0.1f);

        new L(s.core, "Orb", f.M("Orb", p.main, Look.Ball(ElementArt.Orb).Rim(0.15f).Distort(0.06f, 1.5f))).Local().Burst(1).Life(3f).Size(0.8f);
        new L(s.core, "Eye", f.M("Eye", p.core, Look.Glow(ElementArt.Orb)), new Vector3(0f, 0f, 0.05f)).Local().Burst(1).Life(3f).Size(0.3f).Order(-2f);
        Wisps(f, s.core, 22f, 0.45f, F(6), 0f).Sphere(0.3f).Vel(Vector3.back * 3f, true).Local();
        Puffs(f, s.trail, p.main, 3.5f, 0.5f, 0.6f, "Ink", ElementArt.Puff);
        Ribbon(f, s.trail, p.main, 0.35f, 0.2f, "Smear");

        // Impact: everything is drawn in for 4 frames, then bursts.
        Suck(f, s.impact, 16, 1.3f, 4f);
        new L(s.impact, "Pinch", f.M("Orb", p.main, Look.Ball(ElementArt.Orb).Rim(0.15f).Distort(0.06f, 1.5f))).Burst(1).Life(F(5)).Size(1.1f)
            .SizeOver(0f, 1f, 0.8f, 0.35f, 1f, 1.4f);
        Flash(f, s.impact, p.core, 2.2f, 3).Delay(F(4));
        Spikes(f, s.impact, p.core, 2.4f).Delay(F(4));
        Ink(f, s.impact, 14, 6f, 0.9f, 0.9f).Delay(F(4));
        Sparks(f, s.impact, p.core, 16, 7f, 0.4f, 0.3f, "Glint").Delay(F(4));
        Shockwave(f, s.impact, p.main, 2.4f, F(8), true, "InkRing").Delay(F(4));
        Pool(f, s.residue, 2.4f, 2f).Delay(F(4));
        Wisps(f, s.residue, 14f, 0.35f, 0.5f, 1f).Ring(0.8f).Dur(1f, false).Delay(F(5));
    }

    private static void ShadowTendril(Fx f)
    {
        Shot s = MakeShot(f, 9f, 2f, 6f, F(4));
        var p = f.p;
        f.fx.travelFrom = new Vector3(Muzzle.x + 0.6f, 0.08f, 0f);
        f.fx.travelTo = new Vector3(Hit.x - 0.5f, 0.08f, 0f);

        Transform sink = f.Part("Sink", new Vector3(Muzzle.x + 0.6f, 0.03f, 0f));
        f.At(0f, CueAction.Play, sink);
        Pool(f, sink, 1.4f, 1f);
        Wisps(f, sink, 0f, 0.4f, 0.4f, 1f).Burst(8).Ring(0.4f);

        new L(s.core, "Blob", f.M("Blob", p.main, Look.Ball(ElementArt.Puff).Rim(0.15f))).Local().Burst(1).Life(3f).Size3(new Vector3(0.9f, 0.45f, 1f))
            .ShapeAt(Vector3.zero);
        Wisps(f, s.trail, 0f, 0.4f, 0.45f, 1.2f).RateDist(10f).Ring(0.35f);
        Pool(f, s.trail, 0.9f, 1.3f).Dur(1f, true).RateDist(2.2f);
        Glints(f, s.trail, 6f, 0.3f);

        // The lash: tendrils grow up out of the floor round the target, spikes stab up the middle.
        Pool(f, s.residue, 3f, 1.8f);
        Vines(f, s.residue, ElementArt.HelixTight, new Vector3(0.35f, 2.2f, 0.35f), 1.1f, "Tendril").Burst(6).Ring(0.75f).ShapeAt(Vector3.up * 2.2f)
            .Dissolve(0f, 1f, 0.15f, 0f, 0.65f, 0f, 1f, 1f);
        Spires(f, s.residue, ElementArt.Thorn, 7, 0.4f, 1.8f, 1f, 30f, "Lash").Delay(F(2));
        Wisps(f, s.residue, 0f, 0.6f, 0.5f, 3f).Burst(14).Ring(0.8f).Delay(F(1));
        Spikes(f, f.Part("SpikesAt", Vector3.up * 1.1f, s.residue), p.core, 2.2f);
        Sparks(f, f.Part("SparksAt", Vector3.up * 1f, s.residue), p.core, 14, 6f, 0.4f, 0.4f, "Glint");
    }

    private static void AbyssPool(Fx f)
    {
        var p = f.p;
        Transform open = f.Part("Open", Vector3.up * 0.03f);
        Transform close = f.Part("Close", Vector3.up * 0.4f);
        const float hold = 3.4f;

        new L(open, "Pool", f.M("Abyss", p.accent, Look.Toon(ElementArt.Splat))).Flat().Burst(1).Life(hold).Size(6.5f).Rot(0f, 360f)
            .SizeOver(0f, 0f, 0.06f, 1.08f, 0.1f, 1f, 0.9f, 1f, 1f, 0f).Order(10f);
        new L(open, "Rim", f.M("Rim", p.core, Look.Band(ElementArt.Stripes, 0.6f))).Mesh(ElementArt.Ring).Burst(1).Life(hold).Size(3.1f)
            .Spin3(new Vector3(0f, 40f, 0f)).SizeOver(0f, 0f, 0.06f, 1.08f, 0.1f, 1f, 0.9f, 1f, 1f, 0f).Order(9f);
        Vines(f, open, ElementArt.HelixTight, new Vector3(0.3f, 1.8f, 0.3f), 1.2f, "Tendril").Dur(1f, true).Rate(4f).Ring(2.6f)
            .ShapeAt(Vector3.up * 1.8f).Dissolve(0f, 1f, 0.25f, 0f, 0.6f, 0f, 1f, 1f);
        Wisps(f, open, 28f, 0.6f, 0.6f, 1.6f).Ring(2.8f);
        new L(open, "Drag", f.M("Mote", p.core, Look.Glow(ElementArt.Streak)), Vector3.up * 2.6f).Dur(1f, true).Rate(16f).Ring(2.6f)
            .Vel(Vector3.down * 4.5f).Stretch(2.5f, 0.05f).Life(0.5f, 0.6f).Size(0.05f, 0.09f).SizeOver(0f, 0f, 0.3f, 1f, 1f, 0f);
        Shockwave(f, open, p.main, 7f, F(9), false, "InkRing");

        // Closing: the rim snaps shut, ink sprays up from the middle.
        new L(close, "Shut", f.M("Rim", p.core, Look.Band(ElementArt.Stripes, 0.6f))).Mesh(ElementArt.Ring).Burst(1).Life(F(6)).Size(3.1f)
            .SizeOver(0f, 1f, 1f, 0f);
        Ink(f, close, 12, 5f, 0.8f, 0.8f).Up(35f, 0.3f).Delay(F(5));
        Spikes(f, close, p.core, 2.5f).Delay(F(5));

        MakeBlast(f, hold + 1.8f);
        f.At(0f, CueAction.Play, open).At(0f, CueAction.Flash, null, 3f).At(0f, CueAction.Glow, null, 0.8f)
         .At(hold - 0.8f, CueAction.StopEmitting, open).At(hold - 0.4f, CueAction.Play, close)
         .At(hold - 0.4f + F(5), CueAction.Flash, null, 4f).At(hold, CueAction.Glow, null, 0f);
    }

    private static void EclipseBurst(Fx f)
    {
        var p = f.p;
        Transform swell = f.Part("Swell", Vector3.zero);
        Transform pop = f.Part("Pop", Vector3.up * 1.2f);
        const float build = 1f;

        new L(swell, "Dome", f.M("Dome", p.main, Look.Facet(ElementArt.Flat).Rim(0.25f))).Mesh(ElementArt.Dome, ParticleSystemRenderSpace.World)
            .Burst(1).Life(build + F(2)).Size(2.8f).SizeXY(new[] { 0f, 0.2f, 0.4f, 0.9f, 0.85f, 1f, 1f, 1.25f }, new[] { 0f, 0.1f, 0.4f, 0.9f, 0.85f, 1f, 1f, 1.3f });
        new L(swell, "Crescents", f.M("Crescent", p.core, Look.Band(ElementArt.Blade)), Vector3.up * 1.2f).Local().Mesh(ElementArt.Crescent)
            .Burst(3).Ring(2.2f, 1f).Orbit(new Vector3(0f, 300f, 0f)).Life(build).Size(1.4f)
            .Rot3(new Vector3(0f, 0f, 0f), new Vector3(0f, 360f, 0f)).Spin3(new Vector3(0f, 300f, 0f)).Pop(0.85f);
        Suck(f, f.Part("SuckAt", Vector3.up * 1.2f, swell), 24, 3.5f, 12f).Burst(18, 0.5f);
        Pool(f, f.Part("PoolAt", Vector3.up * 0.03f, swell), 4f, build + 1.4f);

        Flash(f, pop, p.core, 5f, 3);
        Spikes(f, pop, p.core, 5f);
        Ink(f, pop, 24, 10f, 1.2f, 1f);
        Shockwave(f, pop, p.main, 9f, F(10), false, "InkRing");
        new L(pop, "Broken", f.M("Broken", p.core, Look.Band(ElementArt.Stripes))).Mesh(ElementArt.RingWide).Rot3(Vector3.zero, new Vector3(0f, 360f, 0f))
            .Burst(1, F(2)).Life(F(12)).Size(6f).SizeOver(0f, 0.3f, 0.4f, 0.85f, 1f, 1f).Dissolve(0f, 0f, 0.4f, 0.2f, 1f, 1f);
        Sparks(f, pop, p.core, 30, 12f, 0.6f, 0.2f, "Glint");
        Wisps(f, f.Part("WispsAt", Vector3.down * 1.15f, pop), 0f, 0.7f, 0.6f, 2f).Burst(20).Ring(2.2f).Delay(F(3));

        MakeBlast(f, 3.4f);
        f.At(0f, CueAction.Play, swell).At(0f, CueAction.Glow, null, 0.6f)
         .At(build, CueAction.Play, pop).At(build, CueAction.Flash, null, 8f).At(build, CueAction.Glow, null, 0f);
    }

    private static void Shroud(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 0.4f);
        var p = f.p;
        Transform body = f.Part("Body", Vector3.up * Chest, a.loop);

        new L(body, "Wrap", f.M("Ink", p.main, Look.Ball(ElementArt.Puff))).Dur(1f, true).Rate(22f).Sphere(0.45f, 0f).ShapeScale(new Vector3(1f, 2f, 0.9f))
            .Speed(0.1f, 0.3f).Vel(Vector3.up * 0.5f).Life(0.6f, 0.9f).Size(0.45f, 0.75f).Rot(0f, 360f)
            .SizeOver(0f, 0.3f, 0.25f, 1f, 1f, 0.6f).Sweep(0f, 0f, 1f, 1f).Dissolve(0f, 0f, 0.5f, 0f, 1f, 1f);
        Wisps(f, body, 10f, 0.4f, 0.5f, 1.4f).Sphere(0.4f).ShapeScale(new Vector3(1f, 2f, 0.9f));
        Glints(f, body, 2.5f, 0.5f);
        Pool(f, f.Part("PoolAt", Vector3.up * 0.03f, a.loop), 2f, a.hold - F(4));

        Transform gather = f.Part("GatherAt", Vector3.up * Chest, a.apply);
        new L(gather, "Fold", f.M("Ink", p.main, Look.Ball(ElementArt.Puff))).Burst(14).Sphere(1.8f, 0f).Speed(-6f).Life(F(6)).Size(0.6f, 0.9f)
            .Rot(0f, 360f).SizeOver(0f, 1f, 1f, 0.4f);
        Spikes(f, gather, p.core, 1.6f).Delay(F(5));

        Transform lift = f.Part("LiftAt", Vector3.up * Chest, a.expire);
        Ink(f, lift, 12, 3f, 0.8f, 0.9f).Sphere(0.5f).ShapeScale(new Vector3(1f, 2f, 1f)).Vel(Vector3.up * 1f);
        Wisps(f, lift, 0f, 0.5f, 0.6f, 2.5f).Burst(12).Sphere(0.5f);
    }

    private static void Fear(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 0.5f);
        var p = f.p;
        Transform head = f.Part("Head", Vector3.up * 1.95f, a.loop);

        // Rings closing in round the head, one after another.
        new L(head, "Close", f.M("Rim", p.core, Look.Band(ElementArt.Stripes, 1f))).Local().Mesh(ElementArt.Ring).Dur(1f, true).Rate(2.5f)
            .Life(0.8f).Size(1.4f).Rot3(new Vector3(-10f, 0f, -10f), new Vector3(10f, 360f, 10f)).Spin3(new Vector3(0f, -200f, 0f))
            .SizeOver(0f, 1.4f, 1f, 0.2f).Dissolve(0f, 0.4f, 0.3f, 0f, 0.8f, 0f, 1f, 1f);
        Wisps(f, head, 12f, 0.35f, 0.45f, 0.9f).Sphere(0.25f).Wobble(0.6f, 2.5f);
        new L(head, "Drips", f.M("Drip", p.main, Look.Toon(ElementArt.Streak))).Dur(1f, true).Rate(7f).Sphere(0.25f).Gravity(1.2f)
            .Stretch(1.5f, 0.05f).Life(0.5f, 0.7f).Size(0.06f, 0.1f).SizeOver(0f, 0.5f, 0.2f, 1f, 1f, 0.6f);
        new L(a.loop, "Shiver", f.M("Mote", p.core, Look.Glow(ElementArt.Orb)), Vector3.up * Chest).Dur(1f, true).Rate(8f).Sphere(0.5f)
            .Wobble(1.5f, 3f, 2f).Life(0.4f, 0.6f).Size(0.04f, 0.07f).Fade(0f, 1f, 1f, 0f);
        Pool(f, f.Part("PoolAt", Vector3.up * 0.03f, a.loop), 1.8f, a.hold - F(4));

        Spires(f, a.apply, ElementArt.Thorn, 8, 0.9f, 1.4f, 0.6f, 35f, "Lash");
        Spikes(f, f.Part("SpikesAt", Vector3.up * 1.9f, a.apply), p.core, 2f);
        Shockwave(f, f.Part("RingAt", Vector3.up * 0.04f, a.apply), p.main, 3f, F(8), false, "InkRing").SizeOver(0f, 1f, 1f, 0.2f);
        Ink(f, f.Part("LiftAt", Vector3.up * 1.9f, a.expire), 8, 2.5f, 0.5f, 0.7f);
    }
}
