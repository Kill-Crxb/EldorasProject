using CrabSystem;
using UnityEngine;
using static L;

// Growth reads as things arriving and blooming: vines that grow in along their length and wither back, sprouts
// that pop up past full size, petals and leaves drifting, a soft green glow on the healing beats.
public static partial class ElementDesigns
{
    private static Design[] GrowthDesigns => new[]
    {
        D(Kind.Shot, "Seed Bolt", "A glowing seed in a spiral of leaves; bursts into\na petal bloom and leaves sprouts on the floor", SeedBolt),
        D(Kind.Shot, "Thorn Shot", "Three thorns flying in a twist with leaf wake;\nthey stick in the target, splinters and leaves spray", ThornShot),
        D(Kind.Blast, "Thicket", "Vines spiral up out of the floor, thorns pop\nbetween them, then the lot withers and drops petals", Thicket),
        D(Kind.Blast, "Bloom Field", "Healing zone: grass and flowers pop up, three\nsoft pulses roll out, pollen and light rise", BloomField),
        D(Kind.Aura, "Renew", "Heal over time: leaves spiral up the body,\npetals drift, a small bloom on each tick", Renew),
        D(Kind.Aura, "Barkskin", "Vines grow up and wrap the body, leaves sprout\non them; they wither back and drop on expiry", Barkskin)
    };

    // A vine particle: the helix is flipped so its V=1 end sits on the floor; Grow cuts low V last, so it grows
    // up from the floor and withers back from the tip.
    private static L Vines(Fx f, Transform at, Mesh mesh, Vector3 size, float life, string key = "Vine") =>
        new L(at, "Vines", f.M(key, f.p.main, Look.Grow(ElementArt.BandV).Rim(0.15f))).Mesh(mesh, ParticleSystemRenderSpace.World)
            .Size3(size).Life(life).Rot3(new Vector3(180f, 0f, 0f), new Vector3(180f, 360f, 0f))
            .Dissolve(0f, 1f, 0.3f, 0f, 0.75f, 0f, 1f, 1f);

    private static L Petals(Fx f, Transform at, int count, float speed, float life) =>
        new L(at, "Petals", f.M("Petal", f.p.accent, Look.Toon(ElementArt.Petal).Rim(0.2f))).Burst(count).Sphere(0.2f)
            .Speed(speed * 0.5f, speed).Brake(0.8f, 0.12f).Gravity(0.12f).Wobble(0.8f, 0.8f).Life(life * 0.7f, life).Size(0.12f, 0.2f)
            .Rot(0f, 360f).Spin(-300f, 300f).SizeOver(0f, 0.6f, 0.1f, 1.1f, 0.2f, 1f, 0.8f, 1f, 1f, 0f);

    private static L GreenLeaves(Fx f, Transform at, int count, float speed, float life) =>
        new L(at, "Leaves", f.M("Leaf", f.p.main, Look.Toon(ElementArt.Leaf).Rim(0.2f))).Burst(count).Sphere(0.2f)
            .Speed(speed * 0.5f, speed).Brake(1f, 0.12f).Gravity(0.15f).Wobble(0.8f, 0.9f).Life(life * 0.7f, life).Size(0.14f, 0.24f)
            .Rot(0f, 360f).Spin(-400f, 400f).SizeOver(0f, 1f, 0.75f, 1f, 1f, 0f);

    private static L Sprouts(Fx f, Transform at, int count, float radius, float height, float life, string key = "Sprout") =>
        new L(at, "Sprouts", f.M(key, f.p.main, Look.Facet(ElementArt.Flat).Rim(0.2f))).Mesh(ElementArt.Thorn, ParticleSystemRenderSpace.World)
            .Burst(count).Ring(radius).Life(life).Size(height * 0.6f, height).Rot3(new Vector3(-25f, 0f, -25f), new Vector3(25f, 360f, 25f))
            .SizeXY(new[] { 0f, 0.5f, 0.15f, 1f, 1f, 0.8f }, new[] { 0f, 0f, 0.12f, 1.2f, 0.22f, 1f, 0.8f, 1f, 1f, 0f });

    private static L Heal(Fx f, Transform at, float rate, float radius) =>
        Motes(f, at, f.p.core, rate, radius, 1.4f, 1f, "Heal");

    private static void SeedBolt(Fx f)
    {
        Shot s = MakeShot(f, 12f, 3f, 6f);
        var p = f.p;

        Flash(f, s.muzzle, p.core, 1f);
        GreenLeaves(f, s.muzzle, 6, 3f, 0.5f).Cone(35f, 0.1f);

        new L(s.core, "Seed", f.M("Seed", p.core, Look.Ball(ElementArt.Orb))).Local().Burst(1).Life(3f).Size(0.34f);
        new L(s.core, "Halo", f.M("Halo", p.core, Look.Glow(ElementArt.Orb).Opacity(0.5f))).Local().Burst(1).Life(3f).Size(0.75f).Order(1f);
        new L(s.core, "Spiral", f.M("Leaf", p.main, Look.Toon(ElementArt.Leaf).Rim(0.2f))).Local().Burst(5).Ring(0.42f, 1f).ShapeTurn(Vector3.zero)
            .Orbit(new Vector3(0f, 0f, 540f)).Life(3f).Size(0.15f, 0.2f).Rot(0f, 360f).Spin(400f);

        Ribbon(f, s.trail, p.main, 0.12f, 0.25f, "Vine");
        new L(s.trail, "Drift", f.M("Petal", p.accent, Look.Toon(ElementArt.Petal).Rim(0.2f))).Dur(1f, true).RateDist(3f).Sphere(0.25f)
            .Gravity(0.1f).Wobble(0.6f, 0.8f).Life(0.8f, 1.1f).Size(0.09f, 0.14f).Rot(0f, 360f).Spin(-300f, 300f).SizeOver(0f, 1f, 0.7f, 1f, 1f, 0f);
        Heal(f, s.trail, 0f, 0.15f).RateDist(5f).Rate(0f);

        Flash(f, s.impact, p.core, 2.2f);
        Spikes(f, s.impact, p.accent, 2f);
        Petals(f, s.impact, 22, 6f, 1.2f).Cone(75f, 0.1f);
        GreenLeaves(f, s.impact, 10, 5f, 1f).Cone(70f, 0.1f);
        Shockwave(f, s.impact, p.main, 1.8f, F(7), true, "Bloom");
        Sprouts(f, s.residue, 9, 0.6f, 0.6f, 1.8f);
        Decal(f, s.residue, ElementArt.Splat, p.mist, 1.6f, 1.9f, "Moss");
    }

    private static void ThornShot(Fx f)
    {
        Shot s = MakeShot(f, 18f, 2.5f, 5f);
        var p = f.p;

        Spikes(f, s.muzzle, p.main, 1f);
        GreenLeaves(f, s.muzzle, 5, 3f, 0.5f).Cone(30f, 0.1f);

        // Three thorns lying along the flight in a triangle, the group twisting round the line of flight.
        Transform twist = f.Part("Twist", Vector3.zero, s.core);
        new L(twist, "Thorns", f.M("Thorn", p.main, Look.Facet(ElementArt.Flat).Rim(0.25f))).Local().Mesh(ElementArt.Thorn)
            .Burst(3).Ring(0.18f, 1f).ShapeTurn(Vector3.zero).Rot3(new Vector3(90f, 0f, 0f)).Orbit(new Vector3(0f, 0f, 720f)).Life(3f).Size(0.75f)
            .ShapeAt(new Vector3(0f, 0f, -0.4f));
        Ribbon(f, s.trail, p.main, 0.08f, 0.15f, "Vine");
        new L(s.trail, "Leaves", f.M("Leaf", p.main, Look.Toon(ElementArt.Leaf).Rim(0.2f))).Dur(1f, true).RateDist(3f).Sphere(0.2f).Speed(0.3f, 1f)
            .Wobble(0.6f, 1f).Gravity(0.1f).Life(0.5f, 0.8f).Size(0.1f, 0.15f).Rot(0f, 360f).Spin(-500f, 500f).SizeOver(0f, 1f, 0.7f, 1f, 1f, 0f);

        // Stuck in the target: impact +Z faces the caster, so -90 on X points the thorns into the dummy.
        new L(s.impact, "Stuck", f.M("Thorn", p.main, Look.Facet(ElementArt.Flat).Rim(0.25f))).Local().Mesh(ElementArt.Thorn)
            .Burst(3).Box(new Vector3(0.35f, 0.4f, 0f)).ShapeAt(new Vector3(0f, 0f, 0.55f)).Rot3(new Vector3(-100f, -15f, 0f), new Vector3(-80f, 15f, 0f))
            .Life(1.3f).Size(0.75f).SizeOver(0f, 1f, 0.8f, 1f, 1f, 0f).Dissolve(0f, 0f, 0.8f, 0f, 1f, 0.7f);
        Flash(f, s.impact, p.core, 1.6f);
        Sparks(f, s.impact, p.mist, 14, 6f, 0.4f, 1.2f, "Splinter").Cone(60f, 0.1f);
        GreenLeaves(f, s.impact, 12, 5f, 1f).Cone(70f, 0.1f);
        Shockwave(f, s.impact, p.main, 1.4f, F(6), true, "Bloom");
    }

    private static void Thicket(Fx f)
    {
        var p = f.p;
        Transform grow = f.Part("Grow", Vector3.zero);
        Transform wither = f.Part("Wither", Vector3.up * 1.2f);
        const float hold = 2.6f;

        Shockwave(f, f.Part("RingAt", Vector3.up * 0.04f, grow), p.main, 5f, F(10), false, "Bloom");
        Decal(f, f.Part("MossAt", Vector3.up * 0.03f, grow), ElementArt.Splat, p.mist, 6f, hold + 0.6f, "Moss");
        Vines(f, grow, ElementArt.Helix, new Vector3(0.7f, 2.6f, 0.7f), hold, "Vine").Burst(7).Ring(1.8f).ShapeAt(Vector3.up * 2.6f);
        Vines(f, grow, ElementArt.HelixTight, new Vector3(0.45f, 1.8f, 0.45f), hold - 0.2f, "VineThin").Burst(8, F(3)).Ring(2.4f).ShapeAt(Vector3.up * 1.8f);
        Sprouts(f, grow, 14, 2.4f, 1.1f, hold, "Thorn").Delay(F(4), F(10));
        GreenLeaves(f, grow, 30, 3f, 1.4f).Ring(2.2f).Vel(Vector3.up * 2.5f).Delay(F(6));
        new L(grow, "Buds", f.M("Petal", p.accent, Look.Toon(ElementArt.Petal).Rim(0.2f))).Burst(10, F(12)).Ring(2f).ShapeAt(Vector3.up * 1.2f)
            .Life(hold - 0.5f).Size(0.22f, 0.32f).Rot(0f, 360f).Pop(0.85f);
        Flash(f, f.Part("FlashAt", Vector3.up * 0.6f, grow), p.core, 2.6f);

        Petals(f, wither, 26, 2f, 1.6f).Sphere(2f).Gravity(0.3f);
        new L(wither, "Dry", f.M("LeafDry", p.mist, Look.Toon(ElementArt.Leaf).Rim(0.2f))).Burst(24).Sphere(2.2f).Gravity(0.35f).Wobble(0.8f, 0.8f)
            .Life(1.1f, 1.5f).Size(0.14f, 0.22f).Rot(0f, 360f).Spin(-300f, 300f).SizeOver(0f, 1f, 0.75f, 1f, 1f, 0f);

        MakeBlast(f, hold + 2.2f);
        f.At(0f, CueAction.Play, grow).At(0f, CueAction.Flash, null, 3f).At(0f, CueAction.Glow, null, 0.8f)
         .At(hold - 0.6f, CueAction.Play, wither).At(hold, CueAction.Glow, null, 0f);
    }

    private static void BloomField(Fx f)
    {
        var p = f.p;
        Transform field = f.Part("Field", Vector3.zero);
        Transform pulse = f.Part("Pulse", Vector3.up * 0.05f);
        const float hold = 4f;

        Decal(f, f.Part("MossAt", Vector3.up * 0.03f, field), ElementArt.Splat, p.mist, 7f, hold + 0.5f, "Moss");
        new L(field, "Grass", f.M("Grass", p.main, Look.Facet(ElementArt.Flat).Rim(0.2f))).Mesh(ElementArt.Thorn, ParticleSystemRenderSpace.World)
            .Burst(40).Burst(20, F(4)).Ring(3.2f).Life(hold).Size(0.35f, 0.6f).Rot3(new Vector3(-20f, 0f, -20f), new Vector3(20f, 360f, 20f))
            .SizeXY(new[] { 0f, 0.5f, 0.1f, 1f, 1f, 0.8f }, new[] { 0f, 0f, 0.08f, 1.25f, 0.16f, 1f, 0.9f, 1f, 1f, 0f });
        new L(field, "Flowers", f.M("Flower", p.accent, Look.Toon(ElementArt.Petal).Rim(0.2f))).Burst(14, F(6)).Ring(3f).ShapeAt(Vector3.up * 0.4f)
            .Life(hold - 0.3f).Size(0.22f, 0.34f).Rot(0f, 360f).Pop(0.9f);
        new L(field, "Hearts", f.M("Bud", p.core, Look.Glow(ElementArt.Orb))).Burst(14, F(6)).Ring(3f).ShapeAt(Vector3.up * 0.4f)
            .Life(hold - 0.3f).Size(0.08f, 0.1f).Pop(0.9f).Order(-1f);
        Heal(f, field, 18f, 3f).Ring(3f);
        new L(field, "Pollen", f.M("Pollen", p.mist, Look.Glow(ElementArt.Orb))).Dur(1f, true).Rate(14f).Ring(3f).ShapeAt(Vector3.up * 0.6f)
            .Wobble(0.6f, 0.6f).Life(1f, 1.5f).Size(0.03f, 0.06f).Fade(0f, 0f, 0.2f, 1f, 1f, 0f);

        Shockwave(f, pulse, p.core, 7f, 0.7f, false, "Pulse").Burst(1, 1.2f).Burst(1, 2.4f);
        Spikes(f, f.Part("SpikesAt", Vector3.up * 0.6f, pulse), p.accent, 1.6f).Burst(1, 1.2f).Burst(1, 2.4f);

        MakeBlast(f, hold + 1.6f);
        f.At(0f, CueAction.Play, field).At(0f, CueAction.Flash, null, 3f).At(0f, CueAction.Glow, null, 1f)
         .At(F(6), CueAction.Play, pulse).At(F(6) + 1.2f, CueAction.Flash, null, 2f).At(F(6) + 2.4f, CueAction.Flash, null, 2f)
         .At(hold - 0.6f, CueAction.StopEmitting, field).At(hold, CueAction.Glow, null, 0f);
    }

    private static void Renew(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 1f);
        var p = f.p;

        new L(a.loop, "Spiral", f.M("Leaf", p.main, Look.Toon(ElementArt.Leaf).Rim(0.2f))).Local().Dur(1f, true).Rate(9f).Ring(0.7f, 1f)
            .Orbit(new Vector3(0f, 240f, 0f)).Vel(Vector3.up * 1.4f, true).Life(1.3f, 1.6f).Size(0.12f, 0.18f).Rot(0f, 360f).Spin(-300f, 300f)
            .SizeOver(0f, 0f, 0.12f, 1f, 0.8f, 1f, 1f, 0f);
        Heal(f, f.Part("HealAt", Vector3.up * 0.6f, a.loop), 10f, 0.5f);
        new L(a.loop, "Drift", f.M("Petal", p.accent, Look.Toon(ElementArt.Petal).Rim(0.2f)), Vector3.up * 2.3f).Dur(1f, true).Rate(4f).Sphere(0.6f)
            .Gravity(0.08f).Wobble(0.5f, 0.8f).Life(1.4f, 1.8f).Size(0.08f, 0.13f).Rot(0f, 360f).Spin(-200f, 200f).SizeOver(0f, 0f, 0.1f, 1f, 0.8f, 1f, 1f, 0f);
        Sprouts(f, a.loop, 8, 0.8f, 0.35f, a.hold - F(4), "Grass");
        Transform tick = f.Part("TickAt", Vector3.up * Chest, a.loop);
        Spikes(f, tick, p.core, 1.2f).Burst(1, 0.9f).Burst(1, 1.8f).Burst(1, 2.7f);
        Petals(f, tick, 0, 2f, 0.7f).Burst(6, 0.9f).Burst(6, 1.8f).Burst(6, 2.7f);

        Flash(f, f.Part("FlashAt", Vector3.up * Chest, a.apply), p.core, 2.2f);
        Petals(f, f.Part("BloomAt", Vector3.up * Chest, a.apply), 18, 4f, 1f);
        Shockwave(f, a.apply, p.main, 2.4f, F(8), false, "Bloom");
        Heal(f, f.Part("RiseAt", Vector3.up * 1f, a.expire), 0f, 0.5f).Burst(16).Dur(0.4f, false);
    }

    private static void Barkskin(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 0.6f);
        var p = f.p;
        float life = a.hold - F(4);

        Vines(f, a.loop, ElementArt.Helix, new Vector3(0.62f, 2f, 0.62f), life, "Bark").Local().Burst(1).ShapeAt(Vector3.up * 2f)
            .Rot3(new Vector3(180f, 0f, 0f));
        Vines(f, a.loop, ElementArt.Helix, new Vector3(0.66f, 1.9f, 0.66f), life, "Vine").Local().Burst(1, F(2)).ShapeAt(Vector3.up * 1.9f)
            .Rot3(new Vector3(180f, 180f, 0f));
        new L(a.loop, "Sprigs", f.M("Leaf", p.main, Look.Toon(ElementArt.Leaf).Rim(0.2f)), Vector3.up * Chest).Local().Burst(14, F(8)).Sphere(0.42f, 0f)
            .ShapeScale(new Vector3(1f, 2f, 1f)).Life(life - F(8)).Size(0.14f, 0.2f).Rot(0f, 360f).Pop(0.9f);
        new L(a.loop, "Plates", f.M("Plate", p.mist, Look.Facet(ElementArt.Flat).Rim(0.2f)), Vector3.up * Chest).Local()
            .Meshes(ElementArt.Rocks, ParticleSystemRenderSpace.Local).Burst(12, F(4)).Sphere(0.36f, 0f).ShapeScale(new Vector3(1f, 2f, 0.85f))
            .Life(life - F(4)).Size(0.12f, 0.2f).Rot3(Vector3.zero, Vector3.one * 360f).Pop(0.95f);

        Transform roots = f.Part("Roots", Vector3.up * 0.03f, a.apply);
        Shockwave(f, roots, p.main, 2.4f, F(8), false, "Bloom");
        Sprouts(f, roots, 10, 0.9f, 0.5f, 0.9f, "Thorn");
        Spikes(f, f.Part("SpikesAt", Vector3.up * Chest, a.apply), p.main, 1.8f);

        Transform drop = f.Part("DropAt", Vector3.up * Chest, a.expire);
        new L(drop, "Dry", f.M("LeafDry", p.mist, Look.Toon(ElementArt.Leaf).Rim(0.2f))).Burst(18).Sphere(0.45f).ShapeScale(new Vector3(1f, 2f, 1f))
            .Speed(0.5f, 1.5f).Gravity(0.35f).Wobble(0.7f, 0.8f).Life(0.9f, 1.3f).Size(0.13f, 0.2f).Rot(0f, 360f).Spin(-300f, 300f)
            .SizeOver(0f, 1f, 0.75f, 1f, 1f, 0f);
        Chunks(f, drop, p.mist, ElementArt.Rocks, 10, 2f, 0.18f, 0.9f, "Plate").Sphere(0.4f);
    }
}
