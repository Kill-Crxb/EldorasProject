using CrabSystem;
using UnityEngine;
using static L;

// Rot is sludge and gas: jiggling acid-green globs, bubbles that swell and pop into rings, drips that splat, slow
// olive clouds with purple spores. The core green glows a little; the rest is alpha so it reads as dirty.
public static partial class ElementDesigns
{
    private static Design[] RotDesigns => new[]
    {
        D(Kind.Shot, "Toxic Glob", "A jiggling glob lobbed on an arc, dripping;\nsplats flat, bubbles pop and an acid puddle smokes", ToxicGlob),
        D(Kind.Shot, "Spore Bolt", "A slow lumpy cloud weaving in, spores trailing;\nblooms into a gas puff hung with purple spores", SporeBolt),
        D(Kind.Blast, "Plague Cloud", "A low gas cloud rolls out and lingers: shading\ncreeps over the puffs, spores drift, on 3s", PlagueCloud),
        D(Kind.Blast, "Acid Pool", "Globs rain in and splat into a pool that\nbubbles and pops, fumes curling up off it", AcidPool),
        D(Kind.Aura, "Poisoned", "Debuff: bubbles swell and pop on the body,\ndrips fall and splat, a green gulp on each tick", Poisoned),
        D(Kind.Aura, "Plague Carrier", "Aura: flies buzz round, fumes trail up,\nthe floor stains, spore puffs on a pulse", PlagueCarrier)
    };

    // Bubbles that rise a little, swell and pop into a small ring.
    private static L Bubbles(Fx f, Transform at, float rate, float radius, float rise, float life)
    {
        var bubbles = new L(at, "Bubbles", f.M("Bubble", f.p.main, Look.Toon(ElementArt.Bubble).Rim(0.2f))).Dur(1f, true).Rate(rate).Sphere(radius)
            .Vel(Vector3.up * rise).Wobble(0.2f, 1.5f).Life(life * 0.7f, life).Size(0.1f, 0.24f).SizeOver(0f, 0f, 0.7f, 1f, 0.95f, 1.25f, 1f, 1.3f);
        var pop = new L(at, "Pop", f.M("Pop", f.p.core, Look.Band(ElementArt.BandV).Additive())).Burst(1).Life(F(5)).Size(0.3f)
            .SizeOver(0f, 0.4f, 1f, 1.2f).Fade(0f, 1f, 1f, 0f);
        return bubbles.Sub(pop, ParticleSystemSubEmitterType.Death);
    }

    // Drips: stretched, fall, splat into a flat blot on the floor.
    private static L Sludge(Fx f, Transform at, int count, float speed, float life)
    {
        var drips = new L(at, "Drips", f.M("Drip", f.p.main, Look.Toon(ElementArt.Streak))).Stretch(1.4f, 0.05f).Burst(count)
            .Speed(speed * 0.5f, speed).Life(life * 0.7f, life).Size(0.1f, 0.2f).Gravity(1.5f).Collide(0f, 1f, 1f);
        var blot = new L(at, "Blot", f.M("Blot", f.p.main, Look.Toon(ElementArt.Splat))).Flat().Burst(1).Life(0.7f).Size(0.25f, 0.4f).Rot(0f, 360f)
            .SizeOver(0f, 0.3f, 0.12f, 1.1f, 0.2f, 1f, 1f, 0.6f).Dissolve(0f, 0f, 0.6f, 0f, 1f, 1f).Order(8f);
        return drips.Sub(blot, ParticleSystemSubEmitterType.Collision);
    }

    private static L Gas(Fx f, Transform at, int count, float speed, float size, float life) =>
        Balls(f, at, f.p.mist, count, speed, size, life, "Gas").Gravity(-0.03f);

    private static L Spores(Fx f, Transform at, float rate, float radius, float life) =>
        new L(at, "Spores", f.M("Spore", f.p.accent, Look.Toon(ElementArt.Orb))).Dur(1f, true).Rate(rate).Sphere(radius)
            .Wobble(0.5f, 0.7f).Life(life * 0.7f, life).Size(0.05f, 0.1f).SizeOver(0f, 0f, 0.15f, 1f, 0.8f, 1f, 1f, 0f);

    // A glob's jiggle: width and height trade places a few times over its life (squash and stretch on a loop).
    private static readonly float[] JiggleX = { 0f, 1f, 0.08f, 1.15f, 0.16f, 0.9f, 0.24f, 1.12f, 0.32f, 0.92f, 0.4f, 1.1f, 0.48f, 0.9f, 0.56f, 1.12f, 0.64f, 0.92f, 0.72f, 1.1f, 0.8f, 0.9f, 1f, 1f };
    private static readonly float[] JiggleY = { 0f, 1f, 0.08f, 0.88f, 0.16f, 1.12f, 0.24f, 0.9f, 0.32f, 1.1f, 0.4f, 0.9f, 0.48f, 1.12f, 0.56f, 0.9f, 0.64f, 1.1f, 0.72f, 0.9f, 0.8f, 1.1f, 1f, 1f };

    private static void ToxicGlob(Fx f)
    {
        Shot s = MakeShot(f, 11f, 2.5f, 5f, F(5));
        var p = f.p;
        f.fx.arcHeight = 1f;

        Sludge(f, s.muzzle, 8, 3f, 0.7f).Cone(35f, 0.1f);
        Gas(f, s.muzzle, 4, 1.5f, 0.4f, 0.5f).Cone(40f, 0.1f);

        new L(s.core, "Glob", f.M("Glob", p.main, Look.Ball(ElementArt.Orb).Rim(0.2f).Distort(0.08f, 1.6f))).Local().Burst(1).Life(1.6f).Size(0.75f)
            .SizeXY(JiggleX, JiggleY);
        new L(s.core, "Heart", f.M("Heart", p.core, Look.Glow(ElementArt.Orb))).Local().Burst(1).Life(3f).Size(0.32f).Order(-1f);
        Bubbles(f, s.core, 10f, 0.3f, 0f, 0.35f).Local();
        Sludge(f, s.trail, 0, 1f, 0.8f).Dur(1f, true).RateDist(3f).Sphere(0.25f);
        Puffs(f, s.trail, p.mist, 2f, 0.4f, 0.6f, "Gas", ElementArt.Puff);

        // The splat: a flat toon blot facing the caster, slapped big then sliding off.
        new L(s.impact, "Splat", f.M("Splat", p.main, Look.Toon(ElementArt.Splat).Rim(0.15f))).Burst(1).Life(F(10)).Size(2f).Rot(0f, 360f)
            .SizeOver(0f, 0.4f, 0.15f, 1.15f, 0.3f, 1f, 1f, 0.9f).Dissolve(0f, 0f, 0.5f, 0f, 1f, 1f);
        Flash(f, s.impact, p.core, 1.4f, 3);
        Sludge(f, s.impact, 20, 5f, 0.9f).Cone(70f, 0.2f);
        Gas(f, s.impact, 8, 2.5f, 0.8f, 1.1f).Cone(70f, 0.2f).Delay(F(3));

        Decal(f, s.residue, ElementArt.Splat, p.main, 2.2f, 2.2f, "Puddle");
        Bubbles(f, s.residue, 12f, 0.7f, 0.15f, 0.5f).Dur(1.6f, false).ShapeTurn(new Vector3(-90f, 0f, 0f)).ShapeScale(new Vector3(1f, 1f, 0.05f));
        Tongues(f, s.residue, p.mist, 8f, 0.45f, 0.7f, 0.8f, "Fume").Ring(0.7f).Dur(1.6f, false);
    }

    private static void SporeBolt(Fx f)
    {
        Shot s = MakeShot(f, 7f, 2f, 5f, F(4));
        var p = f.p;
        f.fx.spiral = 0.3f;
        f.fx.spiralTurns = 1.5f;

        Gas(f, s.muzzle, 6, 1.5f, 0.5f, 0.6f).Cone(40f, 0.1f);

        new L(s.core, "Lumps", f.M("Gas", p.mist, Look.Ball(ElementArt.Puff))).Local().Dur(1f, true).Rate(16f).Sphere(0.3f).Life(0.5f, 0.7f)
            .Size(0.4f, 0.65f).Rot(0f, 360f).Spin(-60f, 60f).SizeOver(0f, 0.3f, 0.3f, 1f, 1f, 0.6f).Sweep(0f, 0f, 1f, 0.8f).Dissolve(0f, 0f, 0.6f, 0f, 1f, 1f);
        new L(s.core, "Glow", f.M("Heart", p.core, Look.Glow(ElementArt.Orb))).Local().Burst(1).Life(3f).Size(0.35f).Order(-1f);
        Spores(f, s.trail, 0f, 0.3f, 1.2f).RateDist(8f).Gravity(0.05f);
        Puffs(f, s.trail, p.mist, 3f, 0.45f, 0.9f, "Gas", ElementArt.Puff);

        Gas(f, s.impact, 14, 3f, 1.2f, 1.6f).Sphere(0.4f);
        new L(s.impact, "Hang", f.M("Spore", p.accent, Look.Toon(ElementArt.Orb))).Burst(30).Sphere(0.6f).Speed(1f, 3f).Brake(0.3f, 0.2f)
            .Wobble(0.4f, 0.7f).Life(1.4f, 2f).Size(0.06f, 0.11f).SizeOver(0f, 0f, 0.1f, 1f, 0.8f, 1f, 1f, 0f);
        Spikes(f, s.impact, p.accent, 1.6f);
        Shockwave(f, s.impact, p.main, 2f, F(9), true, "Gulp");
    }

    private static void PlagueCloud(Fx f)
    {
        var p = f.p;
        Transform cloud = f.Part("Cloud", Vector3.up * 0.5f);
        Transform burst = f.Part("Burst", Vector3.up * 0.4f);

        Gas(f, burst, 18, 6f, 1.4f, 1f).Ring(0.5f, 1f).Gravity(0f);
        Spikes(f, burst, p.accent, 2.4f);
        Shockwave(f, burst, p.main, 6f, F(10), false, "Gulp");

        new L(cloud, "Roll", f.M("Gas", p.mist, Look.Ball(ElementArt.Puff))).Dur(1f, true).Rate(14f).Sphere(3f).ShapeScale(new Vector3(1f, 0.25f, 1f))
            .Speed(0.1f, 0.4f).Wobble(0.3f, 0.3f).Life(1.4f, 2f).Size(1f, 1.7f).Rot(0f, 360f).Spin(-20f, 20f)
            .SizeOver(0f, 0.2f, 0.3f, 1f, 1f, 0.8f).Sweep(0f, 0f, 1f, 1f).Dissolve(0f, 0f, 0.65f, 0f, 1f, 1f);
        new L(cloud, "Under", f.M("GasDark", p.accent, Look.Ball(ElementArt.Puff).Opacity(0.8f))).Dur(1f, true).Rate(6f).Sphere(2.4f)
            .ShapeScale(new Vector3(1f, 0.15f, 1f)).Life(1.2f, 1.6f).Size(0.8f, 1.2f).Rot(0f, 360f)
            .SizeOver(0f, 0.2f, 0.3f, 1f, 1f, 0.7f).Dissolve(0f, 0f, 0.6f, 0f, 1f, 1f).Order(1f);
        Spores(f, f.Part("SporesAt", Vector3.up * 0.6f, cloud), 24f, 2.8f, 1.8f);
        Decal(f, f.Part("StainAt", Vector3.down * 0.47f, cloud), ElementArt.Splat, p.mist, 6.5f, 4.2f, "Stain");

        MakeBlast(f, 5.2f, 8f);
        f.At(0f, CueAction.Play, burst).At(0f, CueAction.Flash, null, 3f)
         .At(F(3), CueAction.Play, cloud).At(F(3), CueAction.Glow, null, 0.5f)
         .At(3.6f, CueAction.StopEmitting, cloud).At(4.4f, CueAction.Glow, null, 0f);
    }

    private static void AcidPool(Fx f)
    {
        var p = f.p;
        Transform rain = f.Part("Rain", Vector3.up * 5f);
        Transform pool = f.Part("Pool", Vector3.up * 0.03f);

        new L(rain, "Globs", f.M("Glob", p.main, Look.Ball(ElementArt.Orb).Rim(0.2f).Distort(0.08f, 1.6f))).Burst(5).Burst(4, F(3)).Sphere(1.8f)
            .ShapeScale(new Vector3(1f, 0.1f, 1f)).Vel(Vector3.down * 14f).Life(0.45f).Size(0.35f, 0.5f).SizeXY(JiggleY, JiggleX);
        new L(pool, "Pool", f.M("Pool", p.main, Look.Toon(ElementArt.Splat).Rim(0.1f))).Flat().Burst(1, F(7)).Life(3.2f).Size(5.2f).Rot(0f, 360f)
            .SizeOver(0f, 0f, 0.05f, 1.1f, 0.1f, 1f, 0.85f, 1f, 1f, 0f).Order(10f);
        new L(pool, "Glow", f.M("PoolGlow", p.core, Look.Ground(ElementArt.Splat).Additive())).Flat().Burst(1, F(7)).Life(3.2f).Size(4.4f).Rot(0f, 360f)
            .SizeOver(0f, 0f, 0.05f, 1f, 1f, 1f).Band(0f, 0.15f, 1f, 0.15f).Dissolve(0f, 0f, 0.8f, 0f, 1f, 0.8f).Order(9f);
        Sludge(f, f.Part("SplashAt", Vector3.up * 0.1f, pool), 0, 4f, 0.7f).Burst(26, F(7)).Ring(1.6f).Vel(Vector3.up * 3f);
        Bubbles(f, pool, 22f, 2f, 0.15f, 0.6f).ShapeTurn(new Vector3(-90f, 0f, 0f)).ShapeScale(new Vector3(1f, 1f, 0.05f)).Delay(F(9));
        Tongues(f, pool, p.mist, 16f, 0.6f, 0.9f, 1f, "Fume").Ring(2f).Delay(F(9));
        Gas(f, pool, 10, 3f, 1f, 1.2f).Ring(1.6f).Delay(F(7));

        MakeBlast(f, 4.8f);
        f.At(0f, CueAction.Play, rain)
         .At(F(5), CueAction.Play, pool).At(F(12), CueAction.Flash, null, 3f).At(F(12), CueAction.Glow, null, 0.8f)
         .At(3f, CueAction.StopEmitting, pool).At(3.6f, CueAction.Glow, null, 0f);
    }

    private static void Poisoned(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 0.6f);
        var p = f.p;
        Transform body = f.Part("Body", Vector3.up * Chest, a.loop);

        Bubbles(f, body, 9f, 0.45f, 0.3f, 0.7f).ShapeScale(new Vector3(1f, 2f, 0.85f));
        Sludge(f, body, 0, 0.3f, 0.9f).Dur(1f, true).Rate(5f).Sphere(0.4f).ShapeScale(new Vector3(1f, 1.8f, 0.85f));
        Spores(f, body, 6f, 0.6f, 1.2f).Vel(Vector3.up * 0.4f);
        Transform tick = f.Part("TickAt", Vector3.up * Chest, a.loop);
        new L(tick, "Gulp", f.M("Gulp", p.core, Look.Glow(ElementArt.Burst))).Burst(1, 0.9f).Burst(1, 1.9f).Burst(1, 2.9f).Life(F(5)).Size(1.4f)
            .Rot(0f, 360f).SizeOver(0f, 0.4f, 0.3f, 1.1f, 1f, 0.8f).Fade(0f, 1f, 1f, 0f);
        Gas(f, tick, 0, 1.5f, 0.5f, 0.6f).Burst(4, 0.9f).Burst(4, 1.9f).Burst(4, 2.9f);

        new L(f.Part("SplashAt", Vector3.up * 2.2f, a.apply), "Glob", f.M("Glob", p.main, Look.Ball(ElementArt.Orb).Rim(0.2f).Distort(0.08f, 1.6f)))
            .Burst(1).Vel(Vector3.down * 8f).Life(F(3)).Size(0.5f);
        Sludge(f, f.Part("SpillAt", Vector3.up * 1.6f, a.apply), 16, 3f, 0.8f).Sphere(0.3f).Delay(F(3));
        Flash(f, f.Part("FlashAt", Vector3.up * 1.6f, a.apply), p.core, 1.6f).Delay(F(3));
        Gas(f, f.Part("LeaveAt", Vector3.up * 1.2f, a.expire), 8, 2f, 0.6f, 0.8f).Sphere(0.5f);
    }

    private static void PlagueCarrier(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 0.5f);
        var p = f.p;

        new L(a.loop, "Flies", f.M("Fly", p.accent, Look.Toon(ElementArt.Orb)), Vector3.up * 1.2f).Local().Dur(1f, true).Rate(6f).Ring(0.9f)
            .Orbit(new Vector3(0f, 200f, 0f)).Wobble(1.2f, 4f, 3f).Life(1.4f, 2f).Size(0.035f, 0.05f).Pop(0.9f);
        Tongues(f, a.loop, p.mist, 10f, 0.45f, 0.8f, 1.2f, "Fume").Ring(0.6f, 1f);
        Decal(f, f.Part("StainAt", Vector3.up * 0.03f, a.loop), ElementArt.Splat, p.mist, 2.6f, a.hold - F(4), "Stain");
        new L(a.loop, "Wave", f.M("Gulp", p.main, Look.Band(ElementArt.BandV)), Vector3.up * 0.05f).Mesh(ElementArt.Ring).Dur(1f, true).Burst(1)
            .Life(0.9f).Size(3.2f).SizeOver(0f, 0.2f, 1f, 1f).Fade(0f, 1f, 1f, 0f);
        Gas(f, f.Part("PuffAt", Vector3.up * 0.4f, a.loop), 0, 2f, 0.6f, 0.8f).Ring(0.5f).Burst(6, 0f).Burst(6, 1f).Burst(6, 2f).Burst(6, 3f);
        Spores(f, f.Part("SporesAt", Vector3.up * 1f, a.loop), 8f, 1.1f, 1.4f);

        Gas(f, a.apply, 14, 4f, 0.9f, 1f).Ring(0.4f, 1f);
        Spikes(f, f.Part("SpikesAt", Vector3.up * Chest, a.apply), p.accent, 2f);
        Shockwave(f, a.apply, p.main, 3f, F(9), false, "Gulp");
        Gas(f, f.Part("LeaveAt", Vector3.up * 0.8f, a.expire), 10, 2.5f, 0.8f, 1f).Ring(0.5f, 1f);
    }
}
