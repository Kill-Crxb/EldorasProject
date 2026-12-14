using CrabSystem;
using UnityEngine;
using static L;

// Ice: hard, faceted, sharp. Things form, hold perfectly still, then shatter into tumbling chunks and cold mist.
public static partial class ElementDesigns
{
    private static Design[] IceDesigns => new[]
    {
        D(Kind.Shot, "Ice Shard", "A faceted crystal with a glowing heart, frost mist\nand glitter behind; shatters into tumbling shards", IceShard),
        D(Kind.Shot, "Icicle Volley", "Seven icicles fired one per frame; each one that\nhits the dummy bursts into chips on contact", IcicleVolley),
        D(Kind.Blast, "Glacial Spikes", "Frost spreads, then two rings of crystals stab up\n(outer, then inner) and shatter on the way out", GlacialSpikes),
        D(Kind.Blast, "Blizzard", "A lingering zone: snowflakes and wind streaks circle,\nlow cold mist rolls, the frost sigil turns, on 3s", Blizzard),
        D(Kind.Aura, "Frost Armour", "Crystal plates snap on round the body, glitter\nand mist; the armour shatters off on expiry", FrostArmour),
        D(Kind.Aura, "Chill", "Debuff read: frost ring at the feet, snow falling,\ncold breath sinking, ice creeping in round the feet", Chill)
    };

    private static L IceChunks(Fx f, Transform at, int count, float speed, float size) =>
        Chunks(f, at, f.p.main, new[] { ElementArt.Crystal }, count, speed, size, 0.9f, "Shard");

    private static L ColdMist(Fx f, Transform at, int count, float speed, float size, float life) =>
        Balls(f, at, f.p.mist, count, speed, size, life, "Mist", ElementArt.Puff);

    private static void IceShard(Fx f)
    {
        Shot s = MakeShot(f, 20f);
        var p = f.p;

        Spikes(f, s.muzzle, p.core, 0.8f);
        Shockwave(f, s.muzzle, p.mist, 0.8f, F(6), true);
        new L(s.muzzle, "Flakes", f.M("Snowflake", p.mist, Look.Toon(ElementArt.Snowflake))).Cone(35f, 0.05f).Burst(7)
            .Speed(2f, 4f).Brake(0.5f, 0.2f).Life(0.35f, 0.5f).Size(0.12f, 0.22f).Rot(0f, 60f).Spin(-180f, 180f).Shrink();

        new L(s.core, "Crystal", f.M("Crystal", p.main, Look.Facet(ElementArt.Flat))).Local().Mesh(ElementArt.Crystal)
            .Rot3(new Vector3(90f, 0f, 0f)).Burst(1).Life(3f).Size(0.85f).Order(-1f);
        new L(s.core, "Heart", f.M("Core", p.core, Look.Glow(ElementArt.Orb)), new Vector3(0f, 0f, 0.2f)).Local().Burst(1).Life(3f).Size(0.4f);

        Puffs(f, s.trail, p.mist, 7f, 0.3f, 0.45f, "Mist");
        Motes(f, s.trail, p.core, 0f, 0.2f, 0f, 0.4f, "Glitter", ElementArt.Star).RateDist(9f).Spin(-200f, 200f);
        Ribbon(f, s.trail, p.mist, 0.22f, 0.12f, "Frost");

        Flash(f, s.impact, p.core, 1.8f);
        IceChunks(f, s.impact, 14, 6f, 0.35f).Cone(60f, 0.1f);
        ColdMist(f, s.impact, 8, 2.5f, 0.55f, 0.75f);
        Shockwave(f, s.impact, p.main, 1.6f, F(6), true);

        Decal(f, s.residue, ElementArt.Crack, p.mist, 2.2f, 1.6f, "Frost");
        new L(s.residue, "Rime", f.M("Crystal", p.main, Look.Facet(ElementArt.Flat))).Mesh(ElementArt.Crystal, ParticleSystemRenderSpace.World)
            .Ring(0.5f).Burst(5).Size(0.35f, 0.6f).Life(1.4f).Rot3(new Vector3(-25f, 0f, -25f), new Vector3(25f, 360f, 25f)).Pop(0.85f);
    }

    private static void IcicleVolley(Fx f)
    {
        Shot s = MakeShot(f, 22f, 4f, 3f);
        var p = f.p;

        var chips = IceChunks(f, s.muzzle, 5, 4f, 0.2f);
        var spark = new L(s.muzzle, "Pop", f.M("Flash", p.core, Look.Glow(ElementArt.Star))).Burst(1).Life(F(3)).Size(0.7f).Rot(0f, 45f).Shrink();
        new L(s.muzzle, "Icicles", f.M("Spear", p.main, Look.Toon(ElementArt.Spear))).Stretch(2.4f, 0.02f).Cone(5f, 0.25f)
            .Burst(1, 0f, 7, F(1)).Speed(21f, 23f).Gravity(0.1f).Life(0.8f).Size(0.32f, 0.4f).Collide(0f, 1f, 1f)
            .Sub(chips, ParticleSystemSubEmitterType.Collision).Sub(spark, ParticleSystemSubEmitterType.Collision);
        ColdMist(f, s.muzzle, 6, 2f, 0.4f, 0.5f).Cone(30f, 0.1f);
        Shockwave(f, s.muzzle, p.mist, 0.9f, F(5), true);

        Motes(f, s.trail, p.core, 0f, 0.3f, 0f, 0.35f, "Glitter", ElementArt.Star).RateDist(6f);
        ColdMist(f, s.impact, 10, 2f, 0.6f, 0.8f);
        Shockwave(f, s.impact, p.main, 1.4f, F(7), true);
        Decal(f, s.residue, ElementArt.Crack, p.mist, 1.8f, 1.4f, "Frost");
    }

    private static void GlacialSpikes(Fx f)
    {
        var p = f.p;
        Transform frost = f.Part("Frost", Vector3.up * 0.03f);
        Transform outer = f.Part("Outer", Vector3.zero);
        Transform inner = f.Part("Inner", Vector3.zero);

        Decal(f, frost, ElementArt.Crack, p.mist, 6.5f, 2.6f, "Frost");
        new L(frost, "Creep", f.M("Mist", p.mist, Look.Ball(ElementArt.Puff))).Ring(3.2f, 1f).Burst(16).Speed(-2.5f).Life(F(10))
            .Size(0.5f, 0.8f).Shrink();

        L Ring(Transform at, int count, float radius, float sizeMin, float sizeMax)
        {
            var chips = IceChunks(f, at, 4, 3f, 0.25f);
            return new L(at, "Spikes", f.M("Crystal", p.main, Look.Facet(ElementArt.Flat))).Mesh(ElementArt.Crystal, ParticleSystemRenderSpace.World)
                .Ring(radius, 1f).Burst(count).Life(1.5f, 1.7f).Size(sizeMin, sizeMax)
                .Rot3(new Vector3(-22f, 0f, -22f), new Vector3(22f, 360f, 22f)).SizeOver(0f, 0f, 0.05f, 1.15f, 0.1f, 1f, 1f, 1f)
                .Sub(chips, ParticleSystemSubEmitterType.Death);
        }

        Ring(outer, 14, 2.6f, 1.1f, 1.7f);
        ColdMist(f, outer, 12, 3f, 0.8f, 0.9f).Ring(2.6f, 1f);
        Flash(f, f.Part("FlashAt", Vector3.up * 0.8f, outer), p.core, 3.5f);
        Ring(inner, 7, 1.2f, 1.6f, 2.3f);
        Shockwave(f, inner, p.main, 6f, F(8));
        Motes(f, inner, p.core, 30f, 2.5f, 1.2f, 0.8f, "Glitter", ElementArt.Star).Dur(0.8f);

        MakeBlast(f, 3.6f);
        f.At(0f, CueAction.Play, frost).At(0f, CueAction.Glow, null, 0.5f)
         .At(F(8), CueAction.Play, outer).At(F(8), CueAction.Flash, null, 6f).At(F(8), CueAction.Glow, null, 1.2f)
         .At(F(12), CueAction.Play, inner).At(F(12), CueAction.Flash, null, 4f).At(F(50), CueAction.Glow, null, 0f);
    }

    private static void Blizzard(Fx f)
    {
        var p = f.p;
        Transform storm = f.Part("Storm", Vector3.zero);
        Transform sigil = f.Part("Sigil", Vector3.up * 0.03f);

        new L(sigil, "Sigil", f.M("Sigil", p.mist, Look.Ground(ElementArt.Snowflake))).Flat().Burst(1).Life(4.2f).Size(7f)
            .Spin(25f).SizeOver(0f, 0.3f, 0.06f, 1.05f, 0.1f, 1f, 1f, 1f).Band(0f, 1f, 0.8f, 1f, 1f, 0.05f).Dissolve(0f, 0f, 0.8f, 0f, 1f, 0.9f).Order(10f);

        new L(storm, "Flakes", f.M("Snowflake", p.mist, Look.Toon(ElementArt.Snowflake))).Dur(1f, true).Rate(45f)
            .Ring(3.6f).ShapeAt(Vector3.up * 1.6f).Orbit(new Vector3(0f, 110f, 0f), -0.3f).Vel(Vector3.down * 0.6f)
            .Life(1.4f, 2.2f).Size(0.12f, 0.26f).Rot(0f, 360f).Spin(-120f, 120f).Pop(0.8f);
        new L(storm, "Gusts", f.M("Gust", p.mist, Look.Toon(ElementArt.Streak))).Dur(1f, true).Rate(22f)
            .Ring(3.4f).ShapeAt(Vector3.up * 1.2f).Orbit(new Vector3(0f, 160f, 0f)).Stretch(3f, 0.15f)
            .Life(0.3f, 0.5f).Size(0.1f, 0.16f).Fade(0f, 0f, 0.2f, 1f, 1f, 0f);
        new L(storm, "Rolling", f.M("Mist", p.mist, Look.Ball(ElementArt.Puff))).Dur(1f, true).Rate(8f)
            .Ring(3f).ShapeAt(Vector3.up * 0.3f).Orbit(new Vector3(0f, 60f, 0f)).Life(1.4f, 1.8f).Size(1.1f, 1.7f)
            .Rot(0f, 360f).Pop(0.6f).Sweep(0f, 0f, 1f, 0.7f);
        Motes(f, storm, p.core, 14f, 3f, 0.6f, 1f, "Glitter", ElementArt.Star);

        MakeBlast(f, 5f, 8f);
        f.At(0f, CueAction.Play, sigil).At(0f, CueAction.Play, storm).At(0f, CueAction.Flash, null, 3f).At(0f, CueAction.Glow, null, 0.9f)
         .At(3.6f, CueAction.StopEmitting, storm).At(3.8f, CueAction.Glow, null, 0f);
    }

    private static void FrostArmour(Fx f)
    {
        Aura a = MakeAura(f);
        var p = f.p;
        Transform chest = f.Part("Chest", Vector3.up * Chest, a.loop);

        new L(chest, "Plates", f.M("Crystal", p.main, Look.Facet(ElementArt.Flat))).Local().Mesh(ElementArt.Crystal).Sphere(0.5f, 0f)
            .ShapeScale(new Vector3(1.1f, 2.4f, 0.9f)).AlignToDirection().Burst(16).Life(a.hold - F(4)).Size(0.32f, 0.5f).SizeOver(0f, 0f, 0.04f, 1.2f, 0.08f, 1f, 0.97f, 1f, 1f, 0f);
        Motes(f, chest, p.core, 10f, 0.7f, 0.3f, 0.7f, "Glitter", ElementArt.Star).Spin(-90f, 90f);
        ColdMist(f, a.loop, 0, 0.3f, 0.8f, 1.2f).Dur(1f, true).Rate(4f).Ring(0.7f);

        Flash(f, f.Part("FlashAt", Vector3.up * Chest, a.apply), p.core, 2.2f);
        Shockwave(f, a.apply, p.main, 2.4f, F(7));
        new L(a.apply, "Flakes", f.M("Snowflake", p.mist, Look.Toon(ElementArt.Snowflake)), Vector3.up * Chest).Sphere(0.4f).Burst(12)
            .Speed(3f, 5f).Brake(0.5f, 0.2f).Life(0.4f, 0.6f).Size(0.14f, 0.24f).Spin(-200f, 200f).Shrink();

        IceChunks(f, f.Part("ShatterAt", Vector3.up * Chest, a.expire), 18, 4.5f, 0.3f).Sphere(0.5f).ShapeScale(new Vector3(1.1f, 2.4f, 0.9f));
        ColdMist(f, f.Part("MistAt", Vector3.up * 0.8f, a.expire), 10, 2.5f, 0.6f, 0.8f);
    }

    private static void Chill(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 0.8f);
        var p = f.p;
        float life = a.hold - F(4);

        new L(a.loop, "Ring", f.M("Ring", p.main, Look.Band(ElementArt.BandV))).Mesh(ElementArt.RingWide, ParticleSystemRenderSpace.World)
            .Burst(1).Life(life).Size(1.1f).Spin3(new Vector3(0f, 40f, 0f)).Pop(0.9f);
        new L(a.loop, "Snow", f.M("Snowflake", p.mist, Look.Toon(ElementArt.Snowflake)), Vector3.up * 2.4f).Dur(1f, true).Rate(9f)
            .Ring(0.7f).Vel(Vector3.down * 0.8f).Wobble(0.3f, 0.8f).Life(1.6f, 2.2f).Size(0.09f, 0.16f).Spin(-90f, 90f).Pop(0.85f);
        new L(a.loop, "Breath", f.M("Mist", p.mist, Look.Ball(ElementArt.Puff)), Vector3.up * 1.6f).Dur(1f, true).Rate(3f)
            .Sphere(0.25f).Vel(Vector3.down * 0.5f).Life(1.2f, 1.6f).Size(0.3f, 0.45f).SizeOver(0f, 0.4f, 0.3f, 1f, 1f, 1.3f)
            .Fade(0f, 1f, 0.6f, 0.8f, 1f, 0f).Sweep(0f, 0f, 1f, 0.8f);
        new L(a.loop, "Creep", f.M("Crystal", p.main, Look.Facet(ElementArt.Flat))).Mesh(ElementArt.Crystal, ParticleSystemRenderSpace.World)
            .Ring(0.75f, 1f).Burst(3, 0f, 3, 0.3f).Life(life - 0.6f).Size(0.25f, 0.45f)
            .Rot3(new Vector3(-30f, 0f, -30f), new Vector3(30f, 360f, 30f)).Pop(0.95f);

        Shockwave(f, a.apply, p.mist, 2f, F(7));
        new L(a.apply, "Flakes", f.M("Snowflake", p.mist, Look.Toon(ElementArt.Snowflake)), Vector3.up * 2.2f).Sphere(0.3f).Burst(10)
            .Speed(1.5f, 3f).Brake(0.4f, 0.2f).Life(0.5f, 0.7f).Size(0.1f, 0.2f).Shrink();
        ColdMist(f, a.expire, 8, 1.8f, 0.5f, 0.7f).Ring(0.6f);
    }
}
