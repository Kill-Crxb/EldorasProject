using CrabSystem;
using UnityEngine;
using static L;

// Wind is drawn, not lit: pale toon arcs, broken rings and speed lines, with leaves and dust to show the air moving.
// Nothing additive; the read comes from shape and motion.
public static partial class ElementDesigns
{
    private static Design[] WindDesigns => new[]
    {
        D(Kind.Shot, "Gale Crescent", "A flying crescent with two ghosts behind it,\nspeed lines and leaves; cuts into a ring of streaks", GaleCrescent),
        D(Kind.Shot, "Cyclone Bolt", "A spinning helix drilling a corkscrew path;\nhits as a small twister throwing leaves up", CycloneBolt),
        D(Kind.Blast, "Tornado", "Dust swirls in, the funnel snaps up in two\ncounter-spinning layers, debris orbits, then collapses", Tornado),
        D(Kind.Blast, "Gust Burst", "A crouch of inward lines, then a flat blast:\nbroken rings, crescents and dust shoved outward", GustBurst),
        D(Kind.Aura, "Tailwind", "Speed buff: arcs sweep round the legs, lines\nstream up the body, feathers ride the draft", Tailwind),
        D(Kind.Aura, "Wind Barrier", "Three gyroscope rings of wind round the body,\nleaves caught in the spin; flung outward on expiry", WindBarrier)
    };

    private static L Leaves(Fx f, Transform at, int count, float speed, float life) =>
        new L(at, "Leaves", f.M("Leaf", f.p.accent, Look.Toon(ElementArt.Leaf).Rim(0.2f))).Burst(count).Sphere(0.2f)
            .Speed(speed * 0.5f, speed).Brake(1f, 0.1f).Gravity(0.15f).Wobble(1.2f, 0.9f).Life(life * 0.7f, life).Size(0.12f, 0.22f)
            .Rot(0f, 360f).Spin(-540f, 540f).SizeOver(0f, 1f, 0.75f, 1f, 1f, 0f);

    private static L SpeedLines(Fx f, Transform at, Tones tones, int count, float speed, float life, string key = "Line") =>
        new L(at, "Lines", f.M(key, tones, Look.Toon(ElementArt.Streak))).Stretch(3f, 0.08f).Burst(count)
            .Speed(speed * 0.6f, speed).Life(life * 0.6f, life).Size(0.06f, 0.12f).Brake(speed * 0.15f, 0.1f)
            .SizeOver(0f, 0.6f, 0.2f, 1f, 1f, 0f);

    private static L Arc(Fx f, Transform at, Tones tones, float size, float life, string key = "Arc") =>
        new L(at, "Arc", f.M(key, tones, Look.Band(ElementArt.Blade))).Mesh(ElementArt.Crescent).Burst(1).Life(life).Size(size)
            .SizeOver(0f, 0.5f, 0.3f, 1f, 1f, 1.15f).Dissolve(0f, 0f, 0.6f, 0f, 1f, 1f);

    private static L Dust(Fx f, Transform at, int count, float speed, float size, float life) =>
        Balls(f, at, f.p.mist, count, speed, size, life, "Dust");

    private static void GaleCrescent(Fx f)
    {
        Shot s = MakeShot(f, 16f, 2.5f, 6f);
        var p = f.p;

        Arc(f, s.muzzle, p.main, 1.3f, F(6)).Local().Rot3(new Vector3(0f, -90f, 90f));
        SpeedLines(f, s.muzzle, p.main, 10, 9f, 0.25f).Cone(12f, 0.3f);

        // The crescent lies across the flight (body +Z is forward), bulging forward; two fainter ghosts trail it.
        new L(s.core, "Crescent", f.M("Crescent", p.main, Look.Band(ElementArt.Blade))).Local().Mesh(ElementArt.Crescent)
            .Rot3(new Vector3(0f, 0f, 90f)).Burst(1).Life(3f).Size(1.5f).Order(-1f);
        new L(s.core, "Ghost", f.M("Ghost", p.mist, Look.Band(ElementArt.Blade).Opacity(0.55f)), new Vector3(0f, 0f, -0.35f)).Local()
            .Mesh(ElementArt.Crescent).Rot3(new Vector3(0f, 0f, 90f)).Burst(1).Life(3f).Size(1.25f).Order(1f);
        new L(s.core, "Ghost2", f.M("Ghost", p.mist, Look.Band(ElementArt.Blade).Opacity(0.55f)), new Vector3(0f, 0f, -0.7f)).Local()
            .Mesh(ElementArt.Crescent).Rot3(new Vector3(0f, 0f, 90f)).Burst(1).Life(3f).Size(0.95f).Order(2f);

        new L(s.trail, "Lines", f.M("Line", p.main, Look.Toon(ElementArt.Streak))).Dur(1f, true).RateDist(10f).Box(new Vector3(0.2f, 1.6f, 0.1f))
            .Speed(0.4f).Stretch(4f, 0f).Life(0.18f, 0.3f).Size(0.05f, 0.09f).SizeOver(0f, 1f, 1f, 0f);
        new L(s.trail, "Leaves", f.M("Leaf", p.accent, Look.Toon(ElementArt.Leaf).Rim(0.2f))).Dur(1f, true).RateDist(2.5f).Sphere(0.6f)
            .Speed(0.5f, 1.5f).Wobble(1f, 1f).Life(0.6f, 0.9f).Size(0.12f, 0.2f).Rot(0f, 360f).Spin(-600f, 600f).SizeOver(0f, 1f, 0.7f, 1f, 1f, 0f);

        Shockwave(f, s.impact, p.main, 2.6f, F(7), true, "Gust").Rot3(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 360f));
        new L(s.impact, "Cuts", f.M("Line", p.main, Look.Toon(ElementArt.Streak))).Stretch(3f, 0.08f).Burst(14)
            .Cone(80f, 0.1f).Speed(8f, 13f).Brake(1.5f, 0.2f).Life(0.18f, 0.3f).Size(0.06f, 0.1f).SizeOver(0f, 1f, 1f, 0f);
        Arc(f, s.impact, p.main, 1.6f, F(6)).Rot3(new Vector3(0f, 90f, 30f));
        Arc(f, s.impact, p.mist, 1.3f, F(7), "ArcFaint").Rot3(new Vector3(0f, 90f, 150f)).Delay(F(1));
        Leaves(f, s.impact, 14, 6f, 1.1f).Cone(60f, 0.2f);
        Dust(f, s.residue, 6, 2.5f, 0.6f, 0.7f).Ring(0.4f).Speed(1.5f, 2.5f);
    }

    private static void CycloneBolt(Fx f)
    {
        Shot s = MakeShot(f, 10f, 2.5f, 6f, F(4));
        var p = f.p;
        f.fx.spiral = 0.4f;
        f.fx.spiralTurns = 3f;

        Spikes(f, s.muzzle, p.mist, 1f);
        new L(s.muzzle, "Twist", f.M("Twist", p.main, Look.Band(ElementArt.Stripes, 2f))).Mesh(ElementArt.HelixTight, ParticleSystemRenderSpace.World)
            .Rot3(new Vector3(0f, 0f, -90f)).Size3(new Vector3(0.5f, 1f, 0.5f)).Burst(1).Life(F(6)).Spin3(new Vector3(0f, 900f, 0f)).Pop(0.5f);

        // The drill: a helix on its side along the flight, spinning on its own axis in a part turned to face forward.
        Transform drill = f.Part("Drill", new Vector3(0f, 0f, -0.7f), s.core);
        drill.localRotation = Quaternion.Euler(90f, 0f, 0f);
        new L(drill, "Helix", f.M("Twist", p.main, Look.Band(ElementArt.Stripes, 2f))).Local().Mesh(ElementArt.Helix)
            .Size3(new Vector3(0.5f, 1.3f, 0.5f)).Burst(1).Life(3f).Spin3(new Vector3(0f, 1080f, 0f));
        new L(drill, "Inner", f.M("TwistCore", p.core, Look.Band(ElementArt.Stripes, -2.6f))).Local().Mesh(ElementArt.HelixTight)
            .Size3(new Vector3(0.28f, 1.1f, 0.28f)).Burst(1).Life(3f).Spin3(new Vector3(0f, -1440f, 0f));
        new L(s.core, "Eye", f.M("Eye", p.core, Look.Ball(ElementArt.Orb))).Local().Burst(1).Life(3f).Size(0.32f);

        Ribbon(f, s.trail, p.main, 0.16f, 0.22f, "Wake");
        Puffs(f, s.trail, p.mist, 3f, 0.3f, 0.5f, "Dust", ElementArt.Puff);

        // Hits as a little twister standing on the floor under the dummy.
        Transform twister = f.Part("Twister", new Vector3(0f, -Hit.y, 0f), s.impact);
        twister.rotation = Quaternion.identity;
        new L(twister, "Funnel", f.M("Funnel", p.main, Look.Band(ElementArt.Stripes, 1.8f))).Mesh(ElementArt.Funnel, ParticleSystemRenderSpace.World)
            .Size3(new Vector3(0.9f, 2.4f, 0.9f)).Burst(1).Life(0.9f).Spin3(new Vector3(0f, 720f, 0f)).Pop(0.7f).Dissolve(0f, 0f, 0.7f, 0f, 1f, 1f);
        new L(twister, "Spiral", f.M("Leaf", p.accent, Look.Toon(ElementArt.Leaf).Rim(0.2f))).Burst(16).Ring(0.4f, 1f)
            .Orbit(new Vector3(0f, 500f, 0f), 0.3f).Vel(Vector3.up * 2.8f, true).Life(0.7f, 1f).Size(0.12f, 0.2f).Rot(0f, 360f).Spin(-600f, 600f)
            .SizeOver(0f, 1f, 0.75f, 1f, 1f, 0f);
        Flash(f, s.impact, p.core, 1.4f);
        Shockwave(f, twister, p.mist, 2.2f, F(8), false, "DustRing");
        Dust(f, twister, 8, 3f, 0.6f, 0.8f).Ring(0.3f);
    }

    private static void Tornado(Fx f)
    {
        var p = f.p;
        Transform gather = f.Part("Gather", Vector3.zero);
        Transform funnel = f.Part("Funnel", Vector3.zero);
        Transform collapse = f.Part("Collapse", Vector3.up * 1.5f);
        const float hold = 3f;

        // Gathering: dust drawn in round the base, a short twist starts.
        new L(gather, "Inflow", f.M("Dust", p.mist, Look.Ball(ElementArt.Puff))).Burst(14).Ring(3.2f, 1f).Speed(-3.5f)
            .Orbit(new Vector3(0f, 160f, 0f)).Life(0.4f, 0.55f).Size(0.4f, 0.7f).Rot(0f, 360f).SizeOver(0f, 0.4f, 0.4f, 1f, 1f, 0.2f)
            .Dissolve(0f, 0f, 0.6f, 0f, 1f, 0.8f);
        new L(gather, "Twist", f.M("Funnel", p.main, Look.Band(ElementArt.Stripes, 1.8f))).Mesh(ElementArt.HelixTight, ParticleSystemRenderSpace.World)
            .Size3(new Vector3(0.6f, 1.2f, 0.6f)).Burst(1).Life(0.5f).Spin3(new Vector3(0f, 900f, 0f)).Pop(0.6f);

        // The funnel: outer cone and two helices spinning against each other, debris and leaves on orbits.
        new L(funnel, "Cone", f.M("Funnel", p.main, Look.Band(ElementArt.Stripes, 1.8f).Opacity(0.85f))).Mesh(ElementArt.Funnel, ParticleSystemRenderSpace.World)
            .Size3(new Vector3(2.2f, 5.5f, 2.2f)).Burst(1).Life(hold).Spin3(new Vector3(0f, 540f, 0f))
            .SizeXY(new[] { 0f, 0.2f, 0.08f, 1.1f, 0.15f, 1f, 1f, 1f }, new[] { 0f, 0.05f, 0.1f, 1.08f, 0.18f, 1f, 1f, 1f })
            .Dissolve(0f, 0f, 0.85f, 0f, 1f, 0.9f).Order(1f);
        new L(funnel, "Helix", f.M("FunnelBand", p.core, Look.Band(ElementArt.Stripes, 2.4f))).Mesh(ElementArt.Helix, ParticleSystemRenderSpace.World)
            .Size3(new Vector3(2.4f, 5.6f, 2.4f)).Burst(1).Life(hold).Spin3(new Vector3(0f, 720f, 0f)).Pop(0.9f);
        new L(funnel, "Counter", f.M("FunnelInner", p.mist, Look.Band(ElementArt.Stripes, -2f))).Mesh(ElementArt.HelixTight, ParticleSystemRenderSpace.World)
            .Size3(new Vector3(1.2f, 5f, 1.2f)).Burst(1).Life(hold).Rot3(new Vector3(0f, 90f, 0f)).Spin3(new Vector3(0f, -900f, 0f)).Pop(0.9f).Order(2f);
        new L(funnel, "Debris", f.M("Debris", p.mist, Look.Facet(ElementArt.Flat))).Meshes(ElementArt.Rocks).Dur(1f, true).Rate(9f)
            .Ring(1.2f, 1f).Orbit(new Vector3(0f, 300f, 0f), -0.2f).Vel(Vector3.up * 2.2f, true).Life(1.4f, 1.8f).Size(0.12f, 0.3f)
            .Rot3(Vector3.zero, Vector3.one * 360f).Spin3(new Vector3(400f, 300f, 200f)).SizeOver(0f, 0f, 0.1f, 1f, 0.85f, 1f, 1f, 0f);
        new L(funnel, "Leaves", f.M("Leaf", p.accent, Look.Toon(ElementArt.Leaf).Rim(0.2f))).Dur(1f, true).Rate(22f).Ring(1.4f, 1f)
            .Orbit(new Vector3(0f, 420f, 0f)).Vel(Vector3.up * 3f, true).Life(1f, 1.5f).Size(0.12f, 0.22f).Rot(0f, 360f).Spin(-600f, 600f)
            .SizeOver(0f, 1f, 0.8f, 1f, 1f, 0f);
        new L(funnel, "BaseDust", f.M("Dust", p.mist, Look.Ball(ElementArt.Puff))).Dur(1f, true).Rate(16f).Ring(1.6f, 1f)
            .Orbit(new Vector3(0f, 260f, 0f), 1.2f).Vel(Vector3.up * 0.4f, true).Life(0.6f, 0.9f).Size(0.6f, 1.1f).Rot(0f, 360f)
            .SizeOver(0f, 0.4f, 0.3f, 1f, 1f, 0.5f).Sweep(0f, 0f, 1f, 0.8f).Dissolve(0f, 0f, 0.55f, 0f, 1f, 1f);
        Shockwave(f, funnel, p.mist, 6f, F(10), false, "DustRing");
        SpeedLines(f, f.Part("LinesAt", Vector3.up * 2f, funnel), p.main, 24, 10f, 0.35f).Ring(1.5f, 1f).Orbit(new Vector3(0f, 600f, 0f));

        // Collapse: the funnel lets go of everything.
        Leaves(f, collapse, 26, 8f, 1.4f).Sphere(1.2f);
        Dust(f, collapse, 10, 4f, 1.2f, 1f).Sphere(1f);
        Arc(f, collapse, p.main, 3.5f, F(8)).Rot3(new Vector3(0f, 0f, 0f), new Vector3(0f, 360f, 0f));

        MakeBlast(f, hold + 2.2f);
        f.At(0f, CueAction.Play, gather).At(0f, CueAction.Glow, null, 0.4f)
         .At(F(10), CueAction.Play, funnel).At(F(10), CueAction.Flash, null, 3f).At(F(10), CueAction.Glow, null, 1f)
         .At(F(10) + 2.4f, CueAction.StopEmitting, funnel)
         .At(F(10) + hold - F(2), CueAction.Play, collapse).At(F(10) + hold - F(2), CueAction.Flash, null, 2f)
         .At(F(10) + hold, CueAction.Glow, null, 0f);
    }

    private static void GustBurst(Fx f)
    {
        var p = f.p;
        Transform crouch = f.Part("Crouch", Vector3.up * 1f);
        Transform blast = f.Part("Blast", Vector3.up * 0.15f);

        // Anticipation: lines pulled in to the centre.
        new L(crouch, "Inlines", f.M("Line", p.main, Look.Toon(ElementArt.Streak))).Stretch(3f, 0.08f).Burst(22).Sphere(3f, 0f)
            .Speed(-10f).Life(0.22f, 0.3f).Size(0.05f, 0.09f).SizeOver(0f, 0.4f, 0.5f, 1f, 1f, 0f);
        Spikes(f, crouch, p.mist, 1.2f).Delay(F(5));

        // The blast is flat: everything goes out across the floor.
        Flash(f, f.Part("FlashAt", Vector3.up * 0.9f, blast), p.core, 3f);
        SpeedLines(f, blast, p.main, 40, 16f, 0.4f).Ring(0.4f, 1f);
        Shockwave(f, blast, p.main, 7f, F(10), false, "Gust");
        new L(blast, "Broken", f.M("Broken", p.main, Look.Band(ElementArt.Stripes))).Mesh(ElementArt.RingWide).Rot3(Vector3.zero, new Vector3(0f, 360f, 0f))
            .Burst(1, F(2)).Life(F(12)).Size(5f).SizeOver(0f, 0.2f, 0.4f, 0.85f, 1f, 1f).Dissolve(0f, 0f, 0.5f, 0.2f, 1f, 1f).Spin3(new Vector3(0f, 120f, 0f));
        new L(blast, "Arcs", f.M("Arc", p.main, Look.Band(ElementArt.Blade))).Mesh(ElementArt.Crescent, ParticleSystemRenderSpace.Velocity)
            .Burst(6).Ring(0.6f, 1f).Speed(9f, 11f).Brake(2f, 0.15f).Life(F(10), F(14)).Size(1.6f, 2.2f)
            .SizeOver(0f, 0.6f, 0.3f, 1f, 1f, 1.2f).Dissolve(0f, 0f, 0.55f, 0f, 1f, 1f);
        Dust(f, blast, 16, 8f, 1f, 0.9f).Ring(0.8f, 1f).Gravity(0f);
        Leaves(f, blast, 24, 10f, 1.2f).Ring(0.5f, 1f).Vel(Vector3.up * 1.5f);

        MakeBlast(f, 2.6f);
        f.At(0f, CueAction.Play, crouch).At(0f, CueAction.Glow, null, 0.5f)
         .At(F(8), CueAction.Play, blast).At(F(8), CueAction.Flash, null, 5f).At(F(8), CueAction.Glow, null, 0f);
    }

    private static void Tailwind(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 0.8f);
        var p = f.p;

        // Arcs sweeping round the legs: flat crescents born on a ring, each riding the orbit for a beat.
        new L(a.loop, "Sweep", f.M("Arc", p.main, Look.Band(ElementArt.Blade)), Vector3.up * 0.35f).Local().Dur(1f, true).Rate(7f)
            .Mesh(ElementArt.Crescent).Rot3(new Vector3(0f, 0f, 0f), new Vector3(0f, 360f, 0f)).Spin3(new Vector3(0f, 540f, 0f))
            .Life(0.3f, 0.4f).Size(1.1f, 1.4f).Vel(Vector3.up * 1.8f, true).SizeOver(0f, 0.5f, 0.3f, 1f, 1f, 1.1f).Dissolve(0f, 0f, 0.5f, 0f, 1f, 1f);
        new L(a.loop, "Lines", f.M("Line", p.main, Look.Toon(ElementArt.Streak))).Dur(1f, true).Rate(26f).Ring(0.6f, 1f)
            .Vel(Vector3.up * 5f).Stretch(4f, 0.06f).Life(0.25f, 0.4f).Size(0.04f, 0.07f).SizeOver(0f, 0f, 0.3f, 1f, 1f, 0f);
        new L(a.loop, "Feathers", f.M("Feather", p.mist, Look.Toon(ElementArt.Feather).Rim(0.2f)), Vector3.up * 0.3f).Dur(1f, true).Rate(5f)
            .Ring(0.75f, 1f).Orbit(new Vector3(0f, 260f, 0f)).Vel(Vector3.up * 1.2f, true).Wobble(0.4f, 1f).Life(1.1f, 1.4f).Size(0.14f, 0.2f)
            .Rot(0f, 360f).Spin(-200f, 200f).SizeOver(0f, 0f, 0.15f, 1f, 0.8f, 1f, 1f, 0f);

        Spikes(f, f.Part("SpikesAt", Vector3.up * Chest, a.apply), p.mist, 2f);
        new L(a.apply, "Inlines", f.M("Line", p.main, Look.Toon(ElementArt.Streak)), Vector3.up * Chest).Stretch(3f, 0.08f).Burst(20)
            .Sphere(2f, 0f).Speed(-8f).Life(0.2f, 0.26f).Size(0.05f, 0.08f).SizeOver(0f, 0.4f, 0.5f, 1f, 1f, 0f);
        Shockwave(f, a.apply, p.main, 2.6f, F(8), false, "Gust");
        Leaves(f, a.expire, 12, 4f, 1f).Ring(0.6f, 1f).Vel(Vector3.up * 2f);
        Shockwave(f, a.expire, p.mist, 2.4f, F(8), false, "DustRing");
    }

    private static void WindBarrier(Fx f)
    {
        Aura a = MakeAura(f, 3.2f, 0.8f);
        var p = f.p;
        float life = a.hold - F(4);
        Transform centre = f.Part("Centre", Vector3.up * Chest, a.loop);

        // Three tilted rings at different speeds; the band texture scrolls so each ring reads as gusts chasing round.
        var tilts = new[] { new Vector3(70f, 0f, 0f), new Vector3(70f, 60f, 0f), new Vector3(70f, 120f, 0f) };
        for (int i = 0; i < tilts.Length; i++)
        {
            new L(centre, "Ring" + i, f.M("Barrier", p.main, Look.Band(ElementArt.Stripes, 2f))).Local().Mesh(ElementArt.RingWide)
                .Rot3(tilts[i]).Spin3(new Vector3(0f, 0f, 260f + i * 90f)).Burst(1).Life(life).Size(1.7f - i * 0.12f).Pop(0.92f);
        }
        new L(centre, "Leaves", f.M("Leaf", p.accent, Look.Toon(ElementArt.Leaf).Rim(0.2f))).Local().Dur(1f, true).Rate(10f).Sphere(1.35f, 0f)
            .Orbit(new Vector3(60f, 380f, 0f)).Life(0.9f, 1.3f).Size(0.12f, 0.2f).Rot(0f, 360f).Spin(-500f, 500f).SizeOver(0f, 0f, 0.15f, 1f, 0.8f, 1f, 1f, 0f);
        new L(a.loop, "Floor", f.M("Dust", p.mist, Look.Ball(ElementArt.Puff))).Dur(1f, true).Rate(8f).Ring(1.1f, 1f)
            .Orbit(new Vector3(0f, 300f, 0f), 0.6f).Life(0.5f, 0.7f).Size(0.35f, 0.6f).Rot(0f, 360f).SizeOver(0f, 0.4f, 0.3f, 1f, 1f, 0.3f)
            .Dissolve(0f, 0f, 0.55f, 0f, 1f, 1f);

        Spikes(f, f.Part("SpikesAt", Vector3.up * Chest, a.apply), p.mist, 2.4f);
        Arc(f, f.Part("ArcAt", Vector3.up * Chest, a.apply), p.main, 2.6f, F(7)).Rot3(new Vector3(70f, 0f, 0f), new Vector3(70f, 360f, 0f));

        Transform burst = f.Part("BurstAt", Vector3.up * Chest, a.expire);
        SpeedLines(f, burst, p.main, 30, 12f, 0.35f).Sphere(0.8f, 0f);
        Leaves(f, burst, 20, 7f, 1f).Sphere(1f, 0f);
        Shockwave(f, burst, p.main, 4f, F(8), true, "Gust");
    }
}
