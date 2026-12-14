using CrabSystem;
using UnityEngine;
using static L;

// Lightning: instant, flickering, snapping between shapes on 1s and 2s. Arcs never move smoothly; they cut to a new
// drawing. Sparks bounce off the floor and die.
public static partial class ElementDesigns
{
    private static Design[] LightningDesigns => new[]
    {
        D(Kind.Shot, "Ball Lightning", "A white-hot orb in a spinning halo, arcs snapping\nround it, sparks bouncing behind; a radial discharge", BallLightning),
        D(Kind.Shot, "Lightning Bolt", "Charge pulls into the hand, then the bolt cuts\nstraight to the dummy, redrawn every 2 frames, twice", LightningBolt),
        D(Kind.Blast, "Thunder Strike", "A sigil spins up under a dark puff, then two bolts\nfrom the sky; ground arcs, sparks, smoke, scorch", ThunderStrike),
        D(Kind.Blast, "Storm Field", "A charged zone: arcs snapping inside the sigil,\nsparks rising, three random strikes, on 3s", StormField),
        D(Kind.Aura, "Static Charge", "Arcs crackle over the body, sparks orbit, hair-raising\nstreaks rise; it discharges in a burst on expiry", StaticCharge),
        D(Kind.Aura, "Overload", "Speed buff read: yellow speed lines shooting up the\nbody, pulse rings at the feet, sparks dripping", Overload)
    };

    private static L Arcs(Fx f, Transform at, Tones tones, string key = "Arc") =>
        new L(at, "Arcs", f.M(key, tones, Look.Glow(ElementArt.BoltSheet))).Sheet(2, 2).Rot(0f, 360f).Life(F(2));

    private static L BounceSparks(Fx f, Transform at, Tones tones, int count, float speed, string key = "Spark") =>
        Sparks(f, at, tones, count, speed, 0.9f, 1.2f, key).Collide(0.55f, 0.2f).Brake(speed * 0.35f, 0.08f);

    private static void BallLightning(Fx f)
    {
        Shot s = MakeShot(f, 12f, 4f, 9f);
        var p = f.p;

        Arcs(f, s.muzzle, p.main).Sphere(0.2f).Burst(5).Size(0.5f, 0.8f);
        Sparks(f, s.muzzle, p.main, 10, 6f, 0.3f).Cone(30f, 0.05f);

        new L(s.core, "Core", f.M("Core", p.core, Look.Glow(ElementArt.Orb))).Local().Burst(1).Life(3f).Size(0.55f)
            .SizeXY(new[] { 0f, 1f, 0.05f, 1.2f, 0.1f, 0.9f, 0.15f, 1.15f, 0.2f, 1f, 1f, 1f }, new[] { 0f, 1f, 0.05f, 0.85f, 0.1f, 1.15f, 0.15f, 0.9f, 0.2f, 1.1f, 1f, 1f }).Order(-1f);
        new L(s.core, "Halo", f.M("Halo", p.main, Look.Glow(ElementArt.RingTex))).Local().Burst(1).Life(3f).Size(1.05f).Spin(500f);
        Arcs(f, s.core, p.main).Local().Dur(1f, true).Rate(28f).Sphere(0.3f).Size(0.45f, 0.85f);

        BounceSparks(f, s.trail, p.main, 0, 3f).Dur(1f, true).RateDist(5f).Sphere(0.2f);
        Ribbon(f, s.trail, p.core, 0.18f, 0.1f, "Streak");

        Flash(f, s.impact, p.core, 2.2f);
        Spikes(f, s.impact, p.main, 2.4f);
        Arcs(f, s.impact, p.main).Sphere(0.3f).Burst(5, 0f, 3, F(2)).Size(1.2f, 2f);
        BounceSparks(f, s.impact, p.main, 26, 9f);
        Shockwave(f, s.impact, p.main, 1.8f, F(5), true);

        Decal(f, s.residue, ElementArt.Splat, p.mist, 1.6f, 1.4f, "Scorch");
        Arcs(f, s.residue, p.main).Flat().Burst(2, 0.1f, 4, F(3)).Size(0.8f, 1.2f);
    }

    private static void LightningBolt(Fx f)
    {
        Shot s = MakeShot(f, 220f, 1.5f, 9f, F(9));
        var p = f.p;
        Transform strike = f.Part("Strike", Vector3.zero);

        // Charge: motes pull into the hand, arcs flicker on it.
        new L(s.muzzle, "Charge", f.M("Mote", p.core, Look.Glow(ElementArt.Orb))).Sphere(0.9f, 0f).Burst(18).Speed(-3.2f)
            .Life(F(7)).Size(0.07f, 0.14f).Stretch(1.2f, 0.05f);
        Arcs(f, s.muzzle, p.main).Sphere(0.15f).Burst(2, 0f, 4, F(2)).Size(0.35f, 0.55f);

        Bolt(f, strike, Muzzle, Hit, p.main, 0.45f, 0.42f, 3);
        Bolt(f, f.Part("Second", Vector3.zero, strike), Muzzle + Vector3.up * 0.1f, Hit, p.main, 0.25f, 0.3f, 1, "BoltThin");
        f.At(F(9), CueAction.Play, strike);

        Flash(f, s.impact, p.core, 2.4f);
        Spikes(f, s.impact, p.main, 2.6f);
        BounceSparks(f, s.impact, p.main, 32, 10f);
        Arcs(f, s.impact, p.main).Sphere(0.4f).Burst(4, 0f, 3, F(2)).Size(1f, 1.8f);
        Shockwave(f, s.impact, p.core, 2f, F(5), true);
        Decal(f, s.residue, ElementArt.Splat, p.mist, 1.8f, 1.4f, "Scorch");
    }

    private static void ThunderStrike(Fx f)
    {
        var p = f.p;
        Transform tell = f.Part("Tell", Vector3.up * 0.03f);
        Transform strike = f.Part("Strike", Vector3.zero);
        Transform second = f.Part("Second", Vector3.zero);
        Transform ground = f.Part("Ground", Vector3.zero);

        new L(tell, "Sigil", f.M("Sigil", p.accent, Look.Ground(ElementArt.Rune))).Flat().Burst(1).Life(1.6f).Size(5f).Spin(180f)
            .SizeOver(0f, 0f, 0.06f, 1.1f, 0.1f, 1f, 1f, 1f).Band(0f, 1f, 0.6f, 1f, 1f, 0.05f).Dissolve(0f, 0f, 0.6f, 0f, 1f, 0.9f).Order(10f);
        Balls(f, f.Part("Cloud", Vector3.up * 9f, tell), p.mist, 10, 2f, 2.2f, 1.6f, "Cloud").Ring(1.2f);

        Bolt(f, strike, Vector3.up * 12f, Vector3.zero, p.main, 0.9f, 0.5f, 4);
        Bolt(f, second, new Vector3(0.6f, 12f, 0.3f), new Vector3(0.3f, 0f, -0.2f), p.main, 0.6f, 0.35f, 2, "BoltThin");

        Flash(f, f.Part("FlashAt", Vector3.up * 0.8f, ground), p.core, 4.5f);
        Spikes(f, f.Part("SpikesAt", Vector3.up * 0.8f, ground), p.main, 4.5f);
        Shockwave(f, ground, p.main, 7.5f, F(9));
        BounceSparks(f, ground, p.main, 40, 11f).Hemi(0.3f);
        Arcs(f, ground, p.main).Flat().Burst(6, 0f, 3, F(2)).Size(1.8f, 3.2f);
        Balls(f, ground, p.mist, 10, 3f, 1.1f, 1.1f, "Smoke").Hemi(0.5f);
        Decal(f, ground, ElementArt.Crack, p.mist, 4.5f, 2f, "Scorch");

        MakeBlast(f, 3.4f);
        f.At(0f, CueAction.Play, tell).At(0f, CueAction.Glow, null, 0.6f)
         .At(F(12), CueAction.Play, strike).At(F(12), CueAction.Play, ground).At(F(12), CueAction.Flash, null, 12f)
         .At(F(18), CueAction.Play, second).At(F(18), CueAction.Flash, null, 8f).At(F(30), CueAction.Glow, null, 0f);
    }

    private static void StormField(Fx f)
    {
        var p = f.p;
        Transform zone = f.Part("Zone", Vector3.zero);

        new L(f.Part("SigilAt", Vector3.up * 0.03f, zone), "Sigil", f.M("Sigil", p.main, Look.Ground(ElementArt.Rune))).Flat().Burst(1).Life(4.4f).Size(7f)
            .Spin(-30f).SizeOver(0f, 0f, 0.05f, 1.06f, 0.08f, 1f, 1f, 1f).Band(0f, 1f, 0.8f, 1f, 1f, 0.05f).Dissolve(0f, 0f, 0.8f, 0f, 1f, 0.9f).Order(10f);
        Arcs(f, zone, p.main).Dur(1f, true).Rate(16f).Ring(3.2f).ShapeAt(Vector3.up * 0.8f).Size(1f, 1.7f);
        Arcs(f, zone, p.main, "ArcFlat").Flat().Dur(1f, true).Rate(8f).Ring(3.2f).Size(1.2f, 2f);
        Sparks(f, zone, p.main, 0, 3f, 0.8f, -0.4f).Dur(1f, true).Rate(20f).Ring(3.2f).Vel(Vector3.up * 2f);

        Vector3[] spots = { new Vector3(1.6f, 0f, 0.9f), new Vector3(-1.8f, 0f, -0.4f), new Vector3(0.2f, 0f, -2f) };
        float[] times = { 0.8f, 1.9f, 2.9f };
        for (int i = 0; i < spots.Length; i++)
        {
            Transform hit = f.Part("Strike" + i, spots[i]);
            Bolt(f, hit, Vector3.up * 9f, Vector3.zero, p.main, 0.5f, 0.3f, 2);
            Flash(f, f.Part("FlashAt", Vector3.up * 0.5f, hit), p.core, 2.2f);
            Shockwave(f, hit, p.main, 3f, F(7));
            BounceSparks(f, hit, p.main, 16, 7f).Hemi(0.2f);
            f.At(times[i], CueAction.Play, hit).At(times[i], CueAction.Flash, null, 6f);
        }

        MakeBlast(f, 5f, 8f);
        f.At(0f, CueAction.Play, zone).At(0f, CueAction.Glow, null, 1.2f).At(3.8f, CueAction.StopEmitting, zone).At(4f, CueAction.Glow, null, 0f);
    }

    private static void StaticCharge(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 1.6f);
        var p = f.p;
        Transform chest = f.Part("Chest", Vector3.up * Chest, a.loop);

        Arcs(f, chest, p.main).Local().Dur(1f, true).Rate(16f).Sphere(0.45f).ShapeScale(new Vector3(1f, 2f, 1f)).Size(0.35f, 0.65f);
        new L(chest, "Orbit", f.M("Spark", p.main, Look.Glow(ElementArt.Streak))).Dur(1f, true).Rate(14f).Ring(0.7f, 1f)
            .ShapeTurn(new Vector3(-90f, 0f, 0f)).Orbit(new Vector3(0f, 420f, 0f)).Vel(Vector3.up * 0.4f, true)
            .Stretch(1.5f, 0.08f).Life(0.35f, 0.5f).Size(0.1f, 0.16f);
        new L(a.loop, "Raise", f.M("Spark", p.main, Look.Glow(ElementArt.Streak))).Dur(1f, true).Rate(10f).Ring(0.45f)
            .ShapeAt(Vector3.up * 1.6f).Vel(Vector3.up * 3f).Stretch(2f, 0.08f).Life(0.2f, 0.3f).Size(0.07f, 0.12f);

        Flash(f, f.Part("FlashAt", Vector3.up * Chest, a.apply), p.core, 2f);
        Arcs(f, f.Part("ArcAt", Vector3.up * Chest, a.apply), p.main).Sphere(0.5f).Burst(6).Size(0.8f, 1.3f);
        Shockwave(f, a.apply, p.main, 2f, F(6));

        Transform discharge = f.Part("DischargeAt", Vector3.up * Chest, a.expire);
        Spikes(f, discharge, p.main, 2.6f);
        BounceSparks(f, discharge, p.main, 30, 8f);
        Arcs(f, discharge, p.main).Sphere(0.5f).Burst(6, 0f, 2, F(2)).Size(1f, 1.6f);
    }

    private static void Overload(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 1.2f);
        var p = f.p;

        new L(a.loop, "Lines", f.M("SpeedLine", p.accent, Look.Glow(ElementArt.Streak))).Dur(1f, true).Rate(34f).Ring(0.65f, 1f)
            .Vel(Vector3.up * 12f).Stretch(3.2f, 0.06f).Life(0.18f, 0.28f).Size(0.06f, 0.1f);
        Shockwave(f, a.loop, p.accent, 1.9f, F(8), false, "Pulse").Burst(1, 0.5f, 6, 0.5f);
        Sparks(f, f.Part("DripAt", Vector3.up * 1.2f, a.loop), p.accent, 0, 1f, 0.6f, 1.2f, "SparkGold").Dur(1f, true).Rate(9f).Sphere(0.45f)
            .Collide(0.4f, 0.3f);
        Arcs(f, a.loop, p.main, "ArcFlat").Flat().Dur(1f, true).Rate(5f).Ring(0.6f).Size(0.6f, 0.9f);

        Flash(f, f.Part("FlashAt", Vector3.up * Chest, a.apply), p.accent, 2f);
        new L(a.apply, "Burst", f.M("SpeedLine", p.accent, Look.Glow(ElementArt.Streak))).Ring(0.4f, 1f).Burst(24).Speed(6f, 9f)
            .Vel(Vector3.up * 4f).Stretch(2.5f, 0.06f).Life(0.2f, 0.3f).Size(0.08f, 0.12f);
        Shockwave(f, a.expire, p.accent, 2.4f, F(7));
    }
}
