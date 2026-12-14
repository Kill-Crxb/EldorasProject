using CrabSystem;
using UnityEngine;
using static L;

// Earth is weight: faceted rock meshes that pop up past full size and thud back, dust that rolls out low and heavy,
// and a lava-orange core only in the cracks. Everything lands on the floor.
public static partial class ElementDesigns
{
    private static Design[] EarthDesigns => new[]
    {
        D(Kind.Shot, "Boulder", "A tumbling rock lobbed on an arc, shedding\npebbles and dust; bursts into bouncing chunks", Boulder),
        D(Kind.Shot, "Stone Spears", "A dust plough runs along the floor raising\na wake of spikes; a spear cluster erupts under the target", StoneSpears),
        D(Kind.Blast, "Quake", "Three stomps: cracks glow out, rocks hop,\nlow dust waves roll across the floor", Quake),
        D(Kind.Blast, "Rock Pillar", "Pebbles hop on a glowing crack, then a crown\nof stone spires bursts up, holds, and crumbles", RockPillar),
        D(Kind.Aura, "Stoneskin", "Rock plates fly in and lock onto the body,\npebbles circle; plates crumble off on expiry", Stoneskin),
        D(Kind.Aura, "Grounded", "Debuff: rocks slam down round the feet,\npull-down lines and a cracked floor hold them", Grounded)
    };

    private static L Pebbles(Fx f, Transform at, int count, float speed, float life) =>
        Chunks(f, at, f.p.accent, ElementArt.Rocks, count, speed, 0.16f, life, "Pebble");

    private static L Spires(Fx f, Transform at, Mesh mesh, int count, float radius, float height, float life, float tilt, string key = "Spire") =>
        new L(at, "Spires", f.M(key, f.p.main, Look.Facet(ElementArt.Flat).Rim(0.15f))).Mesh(mesh, ParticleSystemRenderSpace.World)
            .Burst(count).Ring(radius).Life(life).Size(height * 0.7f, height).Rot3(new Vector3(-tilt, 0f, -tilt), new Vector3(tilt, 360f, tilt))
            .SizeXY(new[] { 0f, 0.6f, 0.1f, 1.05f, 0.2f, 1f, 0.85f, 1f, 1f, 0.5f }, new[] { 0f, 0f, 0.08f, 1.15f, 0.16f, 1f, 0.85f, 1f, 1f, 0f })
            .Dissolve(0f, 0f, 0.8f, 0f, 1f, 0.6f);

    private static L Rubble(Fx f, Transform at, int count, float speed, float size, float life, string key = "Dust") =>
        Balls(f, at, f.p.mist, count, speed, size, life, key).Gravity(-0.05f);

    private static L CrackGlow(Fx f, Transform at, float size, float life) =>
        new L(at, "Crack", f.M("Crack", f.p.core, Look.Ground(ElementArt.Crack).Additive())).Flat().Burst(1).Life(life).Size(size)
            .Rot(0f, 360f).SizeOver(0f, 0.2f, 0.15f, 1f, 1f, 1f).Band(0f, 1f, 0.4f, 1f, 1f, 0.05f).Dissolve(0f, 0f, 0.6f, 0f, 1f, 0.9f).Order(9f);

    private static void Boulder(Fx f)
    {
        Shot s = MakeShot(f, 11f, 2f, 5f, F(5));
        var p = f.p;
        f.fx.arcHeight = 1.4f;

        Rubble(f, s.muzzle, 6, 2f, 0.5f, 0.5f).Cone(40f, 0.2f);
        Pebbles(f, s.muzzle, 5, 3f, 0.6f).Cone(30f, 0.1f);

        new L(s.core, "Rock", f.M("Boulder", p.main, Look.Facet(ElementArt.Flat).Rim(0.15f))).Local().Mesh(ElementArt.Rocks[0])
            .Burst(1).Life(3f).Size(0.75f).Spin3(new Vector3(540f, 120f, 300f));
        new L(s.core, "Glow", f.M("Seam", p.core, Look.Glow(ElementArt.Orb))).Local().Burst(1).Life(3f).Size(0.5f).Order(1f);

        new L(s.trail, "Shed", f.M("Pebble", p.accent, Look.Facet(ElementArt.Flat))).Meshes(ElementArt.Rocks).Dur(1f, true).RateDist(3f)
            .Sphere(0.3f).Gravity(1.4f).Life(0.6f, 0.9f).Size(0.06f, 0.12f).Rot3(Vector3.zero, Vector3.one * 360f).Spin3(new Vector3(300f, 200f, 100f))
            .Collide(0.3f, 0.4f).SizeOver(0f, 1f, 0.8f, 1f, 1f, 0f);
        Puffs(f, s.trail, p.mist, 3f, 0.5f, 0.6f, "Dust", ElementArt.Puff);

        Flash(f, s.impact, p.core, 1.6f);
        Chunks(f, s.impact, p.main, ElementArt.Rocks, 12, 6f, 0.32f, 1.4f, "Boulder").Cone(70f, 0.2f);
        Pebbles(f, s.impact, 14, 7f, 1.1f).Cone(80f, 0.2f);
        Rubble(f, s.impact, 10, 4f, 1f, 1f).Cone(80f, 0.3f);
        Shockwave(f, s.residue, p.mist, 3.5f, F(10), false, "DustRing");
        CrackGlow(f, s.residue, 2.6f, 1.6f);
        Decal(f, s.residue, ElementArt.Crack, p.main, 2.6f, 2f, "Crater");
    }

    private static void StoneSpears(Fx f)
    {
        Shot s = MakeShot(f, 12f, 2f, 6f, F(6));
        var p = f.p;
        // The plough runs along the floor, not through the air.
        f.fx.travelFrom = new Vector3(Muzzle.x + 0.6f, 0.05f, 0f);
        f.fx.travelTo = new Vector3(Hit.x - 0.4f, 0.05f, 0f);

        Transform stomp = f.Part("Stomp", new Vector3(Muzzle.x + 0.6f, 0.03f, 0f));
        f.At(0f, CueAction.Play, stomp);
        Shockwave(f, stomp, p.mist, 2f, F(8), false, "DustRing");
        CrackGlow(f, stomp, 1.6f, 0.9f);

        Rubble(f, s.core, 0, 0f, 0.7f, 0.5f).Dur(1f, true).Rate(28f).Hemi(0.3f).Speed(1f, 2f);
        new L(s.trail, "Wake", f.M("Spire", p.main, Look.Facet(ElementArt.Flat).Rim(0.15f))).Mesh(ElementArt.Spike, ParticleSystemRenderSpace.World)
            .Dur(1f, true).RateDist(2.6f).Box(new Vector3(0.6f, 0f, 0.2f)).Life(0.7f, 0.9f).Size(0.7f, 1.1f)
            .Rot3(new Vector3(-20f, 0f, -20f), new Vector3(20f, 360f, 20f))
            .SizeXY(new[] { 0f, 0.6f, 0.12f, 1f, 1f, 0.6f }, new[] { 0f, 0f, 0.1f, 1.2f, 0.2f, 1f, 0.7f, 1f, 1f, 0f });
        new L(s.trail, "Gravel", f.M("Pebble", p.accent, Look.Facet(ElementArt.Flat))).Meshes(ElementArt.Rocks).Dur(1f, true).RateDist(5f)
            .Hemi(0.3f).Speed(2f, 4f).Gravity(1.6f).Life(0.5f, 0.8f).Size(0.06f, 0.12f).Rot3(Vector3.zero, Vector3.one * 360f)
            .Spin3(new Vector3(400f, 300f, 200f)).Collide(0.3f, 0.4f).SizeOver(0f, 1f, 0.8f, 1f, 1f, 0f);
        Decal(f, s.trail, ElementArt.Crack, p.main, 1.2f, 1.2f, "Furrow").Dur(1f, true).RateDist(1.2f);

        Spires(f, s.residue, ElementArt.Spike, 5, 0.3f, 2.4f, 1.6f, 25f);
        Spires(f, s.residue, ElementArt.Thorn, 8, 0.8f, 1.2f, 1.5f, 40f, "SpireSmall").Delay(F(2));
        Chunks(f, s.residue, p.main, ElementArt.Rocks, 10, 6f, 0.28f, 1.2f, "Boulder").Up(40f, 0.4f);
        Rubble(f, s.residue, 10, 4f, 1.1f, 1f).Ring(0.6f, 1f);
        Shockwave(f, s.residue, p.mist, 4f, F(10), false, "DustRing");
        CrackGlow(f, s.residue, 3f, 1.8f);
    }

    private static void Quake(Fx f)
    {
        var p = f.p;
        Transform[] stomps = new Transform[3];
        for (int i = 0; i < stomps.Length; i++)
        {
            float scale = 0.7f + i * 0.3f;
            Transform at = stomps[i] = f.Part("Stomp" + i, Vector3.up * 0.03f);
            CrackGlow(f, at, 4.5f * scale, 1.6f);
            Shockwave(f, at, p.mist, 7f * scale, F(10), false, "DustRing");
            Rubble(f, at, 14, 6f * scale, 1f, 0.9f).Ring(1f * scale, 1f).Speed(5f * scale, 7f * scale);
            Pebbles(f, at, 10 + i * 6, 5f, 1f).Ring(2.2f * scale).Vel(Vector3.up * 3f).Speed(0.5f, 1f);
            if (i == stomps.Length - 1)
                Chunks(f, at, p.main, ElementArt.Rocks, 10, 6f, 0.4f, 1.4f, "Boulder").Ring(1.4f).Vel(Vector3.up * 6f).Speed(0.5f, 1.5f);
        }
        Transform crater = f.Part("CraterAt", Vector3.up * 0.02f);
        Decal(f, crater, ElementArt.Crack, p.main, 6f, 3f, "Crater");

        MakeBlast(f, 3.6f);
        f.fx.flicker = 0.2f;
        f.At(0f, CueAction.Play, crater);
        for (int i = 0; i < stomps.Length; i++)
            f.At(i * F(12), CueAction.Play, stomps[i]).At(i * F(12), CueAction.Flash, null, 2f + i * 1.5f);
        f.At(0f, CueAction.Glow, null, 0.6f).At(F(40), CueAction.Glow, null, 0f);
    }

    private static void RockPillar(Fx f)
    {
        var p = f.p;
        Transform tell = f.Part("Tell", Vector3.up * 0.03f);
        Transform rise = f.Part("Rise", Vector3.zero);
        Transform crumble = f.Part("Crumble", Vector3.up * 1.5f);
        const float hold = 1.6f;

        CrackGlow(f, tell, 3.2f, 2.6f);
        new L(tell, "Hop", f.M("Pebble", p.accent, Look.Facet(ElementArt.Flat))).Meshes(ElementArt.Rocks).Burst(6, 0f, 3, F(4)).Ring(1.2f)
            .Vel(Vector3.up * 2.5f).Gravity(1.4f).Life(0.4f).Size(0.08f, 0.16f).Rot3(Vector3.zero, Vector3.one * 360f).Spin3(new Vector3(300f, 200f, 100f));
        Rubble(f, tell, 6, 1f, 0.5f, 0.5f, "DustLow").Ring(1.2f).Burst(6, F(6));

        Spires(f, rise, ElementArt.Spike, 1, 0.01f, 4.5f, hold + 0.5f, 3f, "Pillar").Size(4.5f);
        Spires(f, rise, ElementArt.Spike, 6, 0.9f, 2.6f, hold + 0.4f, 28f).Delay(F(1));
        Spires(f, rise, ElementArt.Thorn, 10, 1.6f, 1.3f, hold + 0.3f, 45f, "SpireSmall").Delay(F(2));
        Chunks(f, rise, p.main, ElementArt.Rocks, 14, 9f, 0.4f, 1.4f, "Boulder").Up(30f, 0.8f);
        Rubble(f, rise, 16, 7f, 1.3f, 1.1f).Ring(1.4f, 1f);
        Shockwave(f, rise, p.mist, 8f, F(12), false, "DustRing");
        Flash(f, f.Part("FlashAt", Vector3.up * 1f, rise), p.core, 3f);

        Chunks(f, crumble, p.main, ElementArt.Rocks, 18, 3f, 0.35f, 1.2f, "Boulder").Sphere(1.2f);
        Rubble(f, crumble, 10, 2f, 1.2f, 1f).Sphere(1f);

        MakeBlast(f, 4.4f);
        f.At(0f, CueAction.Play, tell).At(0f, CueAction.Glow, null, 0.7f)
         .At(F(14), CueAction.Play, rise).At(F(14), CueAction.Flash, null, 6f).At(F(14), CueAction.Glow, null, 0.3f)
         .At(F(14) + hold, CueAction.Play, crumble).At(F(14) + hold, CueAction.Glow, null, 0f);
    }

    private static void Stoneskin(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 0.6f);
        var p = f.p;
        Transform body = f.Part("Body", Vector3.up * Chest, a.loop);
        Transform gather = f.Part("Gather", Vector3.up * Chest, a.apply);

        // Plates fly in from a wide shell and stop at the body (negative speed for exactly the gap's time), then the
        // held plates take over.
        new L(gather, "PlatesIn", f.M("Plate", p.main, Look.Facet(ElementArt.Flat).Rim(0.2f))).Meshes(ElementArt.Rocks).Burst(14)
            .Sphere(2.2f, 0f).Speed(-8f).Life(F(5)).Size(0.18f, 0.3f).Rot3(Vector3.zero, Vector3.one * 360f).Spin3(new Vector3(600f, 400f, 200f));
        Rubble(f, gather, 8, 0f, 0.6f, 0.5f).Sphere(0.6f).Delay(F(4));
        Spikes(f, gather, p.mist, 2f);

        new L(body, "Plates", f.M("Plate", p.main, Look.Facet(ElementArt.Flat).Rim(0.2f))).Local().Meshes(ElementArt.Rocks, ParticleSystemRenderSpace.Local)
            .Burst(22).Sphere(0.42f, 0f).ShapeScale(new Vector3(1f, 2.1f, 0.85f)).Life(a.hold - F(4)).Size(0.16f, 0.26f)
            .Rot3(Vector3.zero, Vector3.one * 360f).Pop(0.95f);
        new L(body, "Seams", f.M("Seam", p.core, Look.Glow(ElementArt.Orb))).Local().Dur(1f, true).Rate(10f).Sphere(0.45f, 0f)
            .ShapeScale(new Vector3(1f, 2.1f, 0.85f)).Life(0.3f, 0.5f).Size(0.08f, 0.14f).Pop(0.5f);
        new L(a.loop, "Orbit", f.M("Pebble", p.accent, Look.Facet(ElementArt.Flat)), Vector3.up * 0.3f).Local().Meshes(ElementArt.Rocks)
            .Dur(1f, true).Rate(5f).Ring(0.9f, 1f).Orbit(new Vector3(0f, 90f, 0f)).Vel(Vector3.up * 0.3f, true).Life(1.6f, 2f).Size(0.06f, 0.12f)
            .Rot3(Vector3.zero, Vector3.one * 360f).Spin3(new Vector3(120f, 90f, 60f)).Pop(0.8f);
        new L(a.loop, "Sift", f.M("DustLow", p.mist, Look.Ball(ElementArt.Puff)), Vector3.up * Chest).Dur(1f, true).Rate(4f).Sphere(0.4f)
            .Gravity(0.2f).Life(0.6f, 0.9f).Size(0.12f, 0.22f).Rot(0f, 360f).Pop(0.5f);

        Transform shed = f.Part("ShedAt", Vector3.up * Chest, a.expire);
        Chunks(f, shed, p.main, ElementArt.Rocks, 20, 3.5f, 0.26f, 1.1f, "Plate").Sphere(0.5f).ShapeScale(new Vector3(1f, 2f, 0.85f));
        Rubble(f, shed, 10, 2f, 0.7f, 0.8f).Sphere(0.6f);
    }

    private static void Grounded(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 0.5f);
        var p = f.p;

        Transform drop = f.Part("Drop", Vector3.up * 3.5f, a.apply);
        new L(drop, "Fall", f.M("Boulder", p.main, Look.Facet(ElementArt.Flat).Rim(0.15f))).Meshes(ElementArt.Rocks).Burst(6).Ring(0.9f, 1f)
            .Vel(Vector3.down * 12f).Life(F(7)).Size(0.25f, 0.4f).Rot3(Vector3.zero, Vector3.one * 360f).Spin3(new Vector3(500f, 0f, 300f));
        Transform slam = f.Part("Slam", Vector3.up * 0.03f, a.apply);
        Shockwave(f, slam, p.mist, 3f, F(9), false, "DustRing").Delay(F(6));
        Rubble(f, slam, 10, 3f, 0.6f, 0.7f).Ring(0.9f, 1f).Delay(F(6));
        f.At(0f, CueAction.Play, slam);

        Decal(f, f.Part("CrackAt", Vector3.up * 0.03f, a.loop), ElementArt.Crack, p.main, 2.4f, a.hold, "Crater");
        new L(a.loop, "Ring", f.M("Boulder", p.main, Look.Facet(ElementArt.Flat).Rim(0.15f)), Vector3.up * 0.15f).Local().Meshes(ElementArt.Rocks)
            .Burst(6).Ring(0.9f, 1f).Life(a.hold - F(4)).Size(0.25f, 0.38f).Rot3(Vector3.zero, Vector3.one * 360f).Pop(0.95f);
        new L(a.loop, "Pull", f.M("Line", p.mist, Look.Toon(ElementArt.Streak)), Vector3.up * 2.4f).Dur(1f, true).Rate(14f).Ring(0.6f)
            .Vel(Vector3.down * 5f).Stretch(4f, 0.06f).Life(0.3f, 0.4f).Size(0.04f, 0.07f).SizeOver(0f, 0f, 0.3f, 1f, 1f, 0f);
        new L(a.loop, "Hover", f.M("Pebble", p.accent, Look.Facet(ElementArt.Flat)), Vector3.up * 0.25f).Meshes(ElementArt.Rocks).Dur(1f, true)
            .Rate(4f).Ring(0.7f).Vel(Vector3.up * 0.25f).Wobble(0.1f, 1f).Life(0.9f, 1.2f).Size(0.05f, 0.1f)
            .Rot3(Vector3.zero, Vector3.one * 360f).Spin3(new Vector3(90f, 60f, 30f)).Pop(0.7f);

        Pebbles(f, a.expire, 10, 3f, 0.8f).Ring(0.9f, 1f).Vel(Vector3.up * 2f);
        Rubble(f, a.expire, 6, 1.5f, 0.6f, 0.7f).Ring(0.9f, 1f);
    }
}
