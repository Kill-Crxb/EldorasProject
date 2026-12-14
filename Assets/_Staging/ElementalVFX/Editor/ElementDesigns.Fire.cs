using CrabSystem;
using UnityEngine;
using static L;

// Fire: flat banded tongues that lick upward and shrink off on 2s, a hot HDR core, dark toon smoke after. (The
// modelled volume fire, take E, stays the signature fireball; these are the particle-shell takes beside it.)
public static partial class ElementDesigns
{
    private static Design[] FireDesigns => new[]
    {
        D(Kind.Shot, "Fireball", "A banded ball licked by tongues, embers and dark\nsmoke behind; bursts into fire balls cooling to smoke", Fireball),
        D(Kind.Shot, "Flame Crescent", "A flying crescent shedding flame along its edge;\nan X-cut, a flame burst and a burning line on the floor", FlameCrescent),
        D(Kind.Blast, "Eruption", "Cracks glow and rumble, then a pillar of tongues\nand fire balls, smoke cap, embers raining back", Eruption),
        D(Kind.Blast, "Burning Ground", "A lingering zone: flames lick over a scorched circle,\nembers and smoke wisps rise, on 3s", BurningGround),
        D(Kind.Aura, "Blazing Aura", "Flames climb the body's outline, a ring of fire at\nthe feet, embers spiral up; smoke puff on expiry", BlazingAura),
        D(Kind.Aura, "Burning", "Debuff read: small flames catch at random spots,\nsmoke rises, a flare on each tick", Burning)
    };

    private static L Tongues(Fx f, Transform at, Tones tones, float rate, float size, float life, float rise, string key = "Tongue") =>
        new L(at, "Tongues", f.M(key, tones, Look.Toon(ElementArt.Tongue).Distort(0.08f, 1.3f))).Dur(1f, true).Rate(rate)
            .Vel(Vector3.up * rise).Life(life * 0.7f, life).Size(size * 0.65f, size).Rot(-18f, 18f)
            .SizeOver(0f, 0.3f, 0.15f, 1.1f, 0.5f, 0.9f, 1f, 0.2f).Dissolve(0f, 0f, 0.5f, 0f, 1f, 0.7f);

    private static L Embers(Fx f, Transform at, float rate, float rise) =>
        new L(at, "Embers", f.M("Ember", f.p.accent, Look.Glow(ElementArt.Orb))).Dur(1f, true).Rate(rate).Sphere(0.3f)
            .Vel(Vector3.up * rise).Speed(0.3f, 1f).Wobble(0.6f, 1.2f).Life(0.5f, 0.9f).Size(0.04f, 0.09f).Fade(0f, 1f, 1f, 0f);

    private static L Smoke(Fx f, Transform at, int count, float speed, float size, float life) =>
        Balls(f, at, f.p.mist, count, speed, size, life, "Smoke").Vel(Vector3.up * 1.2f);

    private static void Fireball(Fx f)
    {
        Shot s = MakeShot(f, 13f, 4f, 8f);
        var p = f.p;

        Spikes(f, s.muzzle, p.accent, 1f);
        Tongues(f, s.muzzle, p.main, 0f, 0.5f, 0.3f, 1f).Burst(8).Cone(30f, 0.05f).Speed(2f, 3f);

        new L(s.core, "Ball", f.M("Ball", p.main, Look.Toon(ElementArt.Orb).Distort(0.1f, 1.5f).Scroll(new Vector4(0f, 0f, 0.2f, -1.2f))))
            .Local().Burst(1).Life(3f).Size(0.75f).Order(-1f);
        new L(s.core, "Heart", f.M("Core", p.core, Look.Glow(ElementArt.Orb))).Local().Burst(1).Life(3f).Size(0.38f).Order(-2f);
        Tongues(f, s.core, p.main, 30f, 0.5f, F(5), 1.4f).Sphere(0.22f);

        Tongues(f, s.trail, p.main, 0f, 0.55f, 0.4f, 1.5f).RateDist(9f).Sphere(0.2f);
        Embers(f, s.trail, 0f, 0.8f).RateDist(6f);
        Puffs(f, s.trail, p.mist, 2.5f, 0.42f, 0.7f, "Smoke", ElementArt.Puff).Vel(Vector3.up * 0.6f);

        Flash(f, s.impact, p.core, 2f);
        Spikes(f, s.impact, p.accent, 2.2f);
        Balls(f, s.impact, p.main, 12, 6f, 0.9f, 0.7f, "FireBall").Cone(70f, 0.2f);
        Smoke(f, s.impact, 8, 3f, 1f, 1.3f).Delay(F(4));
        Sparks(f, s.impact, p.accent, 20, 7f, 0.8f, 0.5f, "Ember");
        Shockwave(f, s.impact, p.main, 1.8f, F(6), true);

        Decal(f, s.residue, ElementArt.Splat, p.mist, 1.8f, 1.8f, "Scorch");
        Tongues(f, s.residue, p.main, 18f, 0.45f, 0.45f, 0.8f).Ring(0.6f).Dur(0.9f, false);
    }

    private static void FlameCrescent(Fx f)
    {
        Shot s = MakeShot(f, 15f, 4f, 8f);
        var p = f.p;

        new L(s.muzzle, "Swipe", f.M("Crescent", p.main, Look.Band(ElementArt.Blade))).Local().Mesh(ElementArt.Crescent)
            .Burst(1).Life(F(5)).Size(1.4f).SizeOver(0f, 0.6f, 1f, 1.15f).Fade(0f, 1f, 1f, 0.3f);

        new L(s.core, "Crescent", f.M("Crescent", p.main, Look.Band(ElementArt.Blade))).Local().Mesh(ElementArt.Crescent)
            .Burst(1).Life(3f).Size(1.6f).Order(-1f);
        new L(s.core, "Edge", f.M("CrescentCore", p.core, Look.Band(ElementArt.Blade).Additive()), new Vector3(0f, 0f, 0.05f)).Local()
            .Mesh(ElementArt.Crescent).Burst(1).Life(3f).Size(1.5f).Order(-2f);

        Tongues(f, s.trail, p.main, 0f, 0.5f, 0.35f, 1.6f).RateDist(16f).Box(new Vector3(2.4f, 0.05f, 0.1f));
        Embers(f, s.trail, 0f, 0.5f).RateDist(8f).Box(new Vector3(2.4f, 0.05f, 0.1f));

        Flash(f, s.impact, p.core, 2f);
        new L(s.impact, "Cross", f.M("Crescent", p.main, Look.Band(ElementArt.Blade))).Local().Mesh(ElementArt.Crescent)
            .Rot3(new Vector3(90f, 0f, 45f), new Vector3(90f, 0f, 135f)).Burst(1).Burst(1, F(2)).Life(F(7)).Size(1.6f)
            .SizeOver(0f, 0.7f, 1f, 1.2f).Fade(0f, 1f, 1f, 0f);
        Tongues(f, s.impact, p.main, 0f, 0.7f, 0.5f, 1f).Burst(16).Hemi(0.3f).Speed(3f, 5f).Brake(0.5f, 0.2f);
        Smoke(f, s.impact, 6, 2f, 0.8f, 1.1f).Delay(F(4));

        Decal(f, s.residue, ElementArt.Splat, p.mist, 1.6f, 2f, "Scorch");
        Tongues(f, s.residue, p.main, 26f, 0.5f, 0.5f, 0.8f).Box(new Vector3(0.4f, 0.05f, 2.4f)).Dur(1.2f, false);
    }

    private static void Eruption(Fx f)
    {
        var p = f.p;
        Transform tell = f.Part("Tell", Vector3.up * 0.03f);
        Transform pillar = f.Part("Pillar", Vector3.zero);
        Transform cap = f.Part("Cap", Vector3.up * 5.5f);

        new L(tell, "Cracks", f.M("Cracks", p.core, Look.Ground(ElementArt.Crack).Additive())).Flat().Burst(1).Life(2f).Size(5f)
            .SizeOver(0f, 0.2f, 0.25f, 1f, 1f, 1f).Band(0f, 1f, 0.6f, 1f, 1f, 0.05f).Dissolve(0f, 0f, 0.6f, 0f, 1f, 0.9f).Order(10f);
        Embers(f, tell, 30f, 1.2f).Ring(2f).Dur(0.5f, false);
        Smoke(f, tell, 6, 1f, 0.6f, 0.6f).Ring(1.8f);

        new L(pillar, "Column", f.M("Tongue", p.main, Look.Toon(ElementArt.Tongue).Distort(0.08f, 1.3f))).Up(5f, 0.6f)
            .Burst(14).Burst(14, F(2)).Burst(14, F(4)).Burst(10, F(6)).Speed(8f, 12f).Gravity(0.4f).Life(0.45f, 0.75f).Size(0.9f, 1.5f)
            .Rot(-12f, 12f).SizeOver(0f, 0.4f, 0.2f, 1.1f, 1f, 0.3f).Dissolve(0f, 0f, 0.5f, 0f, 1f, 0.7f);
        Balls(f, pillar, p.main, 10, 11f, 1.2f, 0.8f, "FireBall").Up(6f, 0.5f).Gravity(0.3f).Brake(3f, 0.06f);
        Flash(f, f.Part("FlashAt", Vector3.up * 0.8f, pillar), p.core, 4f);
        Spikes(f, f.Part("SpikesAt", Vector3.up * 0.8f, pillar), p.accent, 4f);
        Shockwave(f, pillar, p.main, 6f, F(9));
        Sparks(f, cap, p.accent, 36, 6f, 1.6f, 1.2f, "Ember").Delay(F(4));
        Smoke(f, cap, 10, 2.5f, 1.6f, 1.6f).Delay(F(6));
        Decal(f, f.Part("ScorchAt", Vector3.up * 0.04f, pillar), ElementArt.Splat, p.mist, 4f, 2.4f, "Scorch");

        MakeBlast(f, 3.8f);
        f.At(0f, CueAction.Play, tell).At(0f, CueAction.Glow, null, 1f)
         .At(F(12), CueAction.Play, pillar).At(F(12), CueAction.Play, cap).At(F(12), CueAction.Flash, null, 10f).At(F(12), CueAction.Glow, null, 2.5f)
         .At(F(36), CueAction.Glow, null, 0f);
    }

    private static void BurningGround(Fx f)
    {
        var p = f.p;
        Transform zone = f.Part("Zone", Vector3.zero);

        Decal(f, f.Part("ScorchAt", Vector3.up * 0.03f, zone), ElementArt.Splat, p.mist, 6.5f, 4.6f, "Scorch");
        Tongues(f, zone, p.main, 55f, 0.75f, 0.6f, 1.6f).Ring(3f);
        Tongues(f, zone, p.accent, 20f, 0.4f, 0.4f, 1.2f, "TongueHot").Ring(2.6f);
        Embers(f, zone, 25f, 1.4f).Ring(3f);
        Puffs(f, zone, p.mist, 0f, 0.7f, 1.4f, "Smoke", ElementArt.Puff).Rate(5f).Ring(2.8f).Vel(Vector3.up * 1.4f);

        MakeBlast(f, 5.2f, 12f);
        f.fx.flicker = 0.35f;
        f.At(0f, CueAction.Play, zone).At(0f, CueAction.Flash, null, 3f).At(0f, CueAction.Glow, null, 1.8f)
         .At(4f, CueAction.StopEmitting, zone).At(4.3f, CueAction.Glow, null, 0f);
    }

    private static void BlazingAura(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 2f);
        var p = f.p;
        f.fx.flicker = 0.3f;
        f.fx.stepRate = 12f;

        Tongues(f, f.Part("BodyAt", Vector3.up * Chest, a.loop), p.main, 42f, 0.55f, 0.42f, 2.2f).Sphere(0.45f, 0f).ShapeScale(new Vector3(1f, 2.1f, 0.8f));
        Tongues(f, a.loop, p.main, 30f, 0.45f, 0.4f, 1.2f, "TongueRing").Ring(0.85f, 1f);
        new L(a.loop, "Spiral", f.M("Ember", p.accent, Look.Glow(ElementArt.Orb))).Dur(1f, true).Rate(16f).Ring(0.7f, 1f)
            .Orbit(new Vector3(0f, 200f, 0f)).Vel(Vector3.up * 1.6f, true).Life(0.8f, 1.2f).Size(0.05f, 0.1f).Fade(0f, 1f, 1f, 0f);

        Flash(f, f.Part("FlashAt", Vector3.up * Chest, a.apply), p.core, 2.2f);
        Tongues(f, a.apply, p.main, 0f, 0.7f, 0.4f, 1f).Burst(20).Ring(0.3f, 1f).Speed(4f, 5f).Brake(0.6f, 0.25f);
        Shockwave(f, a.apply, p.main, 2.4f, F(7));
        Smoke(f, f.Part("SmokeAt", Vector3.up * 1.2f, a.expire), 10, 2f, 0.8f, 1.1f).Sphere(0.5f);
        Embers(f, a.expire, 0f, 1f).Burst(20).Dur(0.3f, false);
    }

    private static void Burning(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 0.9f);
        var p = f.p;
        f.fx.flicker = 0.3f;
        Transform body = f.Part("BodyAt", Vector3.up * Chest, a.loop);

        Tongues(f, body, p.main, 14f, 0.38f, 0.45f, 1.1f).Sphere(0.4f).ShapeScale(new Vector3(1f, 2f, 0.8f));
        Puffs(f, body, p.mist, 0f, 0.4f, 1f, "Smoke", ElementArt.Puff).Rate(4f).Sphere(0.4f).Vel(Vector3.up * 1.1f);
        Embers(f, body, 8f, -0.4f);
        Spikes(f, body, p.accent, 1f).Sphere(0.4f).Burst(1, 0.8f, 3, 0.8f);

        Flash(f, f.Part("FlashAt", Vector3.up * Chest, a.apply), p.accent, 1.6f);
        Tongues(f, f.Part("CatchAt", Vector3.up * Chest, a.apply), p.main, 0f, 0.5f, 0.35f, 1f).Burst(8).Sphere(0.4f);
        Smoke(f, f.Part("SmokeAt", Vector3.up * 1.3f, a.expire), 6, 1.5f, 0.6f, 0.9f);
    }
}
