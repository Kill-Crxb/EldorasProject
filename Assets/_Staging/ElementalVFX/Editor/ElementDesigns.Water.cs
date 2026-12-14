using CrabSystem;
using UnityEditor;
using UnityEngine;
using static L;

// Water: heavy, falls, splashes. Every water effect ends with something hitting the floor (drops, puddles, ripples).
public static partial class ElementDesigns
{
    private const string WaterSphereMaterial = "Assets/_Staging/WaterMagic/Data/M_WaterSphere_On2s.mat";

    private static Design[] WaterDesigns => new[]
    {
        D(Kind.Shot, "Water Ball", "A wobbling toon ball, two drops orbiting it, foam and\nfalling drops behind; splash crown, puddle, ripples", WaterBall),
        D(Kind.Shot, "Bubble Barrage", "Three bubbles corkscrew in; each pops in turn\ninto foam dots and spray", BubbleBarrage),
        D(Kind.Blast, "Geyser", "Ground bubbles and an inward ring (wind-up),\nthen a column of drops and balls, foam crown, rain", Geyser),
        D(Kind.Blast, "Tidal Ring", "A water wall rings outward from a slam,\ncrowned with drops and foam, breaking up as it goes", TidalRing),
        D(Kind.Aura, "Aqua Veil", "The water sphere shield pops round the body;\ndrops orbit, bubbles rise; it bursts on expiry", AquaVeil),
        D(Kind.Aura, "Tide Ward", "Two counter-turning water helices wind up the body,\ndripping; ripples pulse at the feet", TideWard)
    };

    // Water drops: stretched streaks that fall and die on the floor with a little ripple.
    private static L Drops(Fx f, Transform at, int count, float speed, float life, string name = "Drops")
    {
        var drops = new L(at, name, f.M("Drop", f.p.main, Look.Toon(ElementArt.Streak)))
            .Stretch(1.4f, 0.05f).Burst(count).Speed(speed * 0.55f, speed).Life(life * 0.7f, life).Size(0.12f, 0.24f)
            .Gravity(1.4f).Collide(0.05f, 0.8f, 1f).Fade(0f, 1f, 0.7f, 1f, 1f, 0.3f);
        var plip = new L(at, "Plip", f.M("Ripple", f.p.accent, Look.Band(ElementArt.BandV)))
            .Mesh(ElementArt.Ring, ParticleSystemRenderSpace.World).Burst(1).Life(F(7)).Size(0.35f)
            .SizeOver(0f, 0.2f, 1f, 1f).Fade(0f, 1f, 1f, 0f);
        drops.Sub(plip, ParticleSystemSubEmitterType.Collision);
        return drops;
    }

    private static void WaterBall(Fx f)
    {
        Shot s = MakeShot(f, 14f);
        var p = f.p;

        // Muzzle: spray forward, a standing ring, small spikes.
        Spikes(f, s.muzzle, p.accent, 0.9f);
        Drops(f, s.muzzle, 10, 5f, 0.45f).Cone(25f, 0.05f);
        Shockwave(f, s.muzzle, p.accent, 0.9f, F(6), true);

        // Core: the ball squashes and stretches on 2s, a glint stays on top, two drops orbit it.
        new L(s.core, "Ball", f.M("Orb", p.main, Look.Ball(ElementArt.Orb))).Local().Burst(1).Life(3f).Size(0.62f)
            .SizeXY(new[] { 0f, 1f, 0.1f, 1.12f, 0.2f, 0.92f, 0.3f, 1.1f, 0.4f, 0.94f, 1f, 1f },
                    new[] { 0f, 1f, 0.1f, 0.9f, 0.2f, 1.08f, 0.3f, 0.92f, 0.4f, 1.06f, 1f, 1f });
        new L(s.core, "Glint", f.M("Glint", p.accent, Look.Toon(ElementArt.Orb)), new Vector3(0f, 0.13f, -0.06f))
            .Local().Burst(1).Life(3f).Size(0.15f).Order(-1f);
        new L(s.core, "Orbiters", f.M("Orb", p.main, Look.Ball(ElementArt.Orb))).Local().Ring(0.45f, 1f).ShapeTurn(Vector3.zero)
            .Burst(2).Life(3f).Size(0.15f).Orbit(new Vector3(0f, 0f, 720f));

        // Trail: foam shrinking off, drops falling away, a ribbon.
        Puffs(f, s.trail, p.accent, 9f, 0.26f, 0.35f, "Foam");
        new L(s.trail, "Shed", f.M("Drop", p.main, Look.Toon(ElementArt.Streak))).Dur(1f, true).RateDist(6f).Sphere(0.25f)
            .Speed(0.5f, 2f).Gravity(1.2f).Stretch(1.4f, 0.05f).Life(0.4f, 0.6f).Size(0.09f, 0.16f).Fade(0f, 1f, 1f, 0.3f);
        Ribbon(f, s.trail, p.main, 0.45f, 0.18f);

        // Impact: splash crown back toward the caster, foam balls, a standing ring, the flash.
        Flash(f, s.impact, p.core, 1.6f);
        Drops(f, s.impact, 30, 8f, 0.8f).Cone(55f, 0.1f);
        Balls(f, s.impact, p.accent, 10, 4f, 0.45f, 0.6f, "FoamBall", ElementArt.Orb);
        Shockwave(f, s.impact, p.main, 1.7f, F(7), true);

        // Residue: puddle and three ripples.
        Decal(f, s.residue, ElementArt.Splat, p.main, 2.2f, 1.6f, "Puddle");
        Shockwave(f, s.residue, p.accent, 1.8f, 0.5f, false, "Ripple").Burst(1, 0f, 3, 0.25f);
    }

    private static void BubbleBarrage(Fx f)
    {
        Shot s = MakeShot(f, 11f, 2f, 5f);
        f.fx.spiral = 0.35f;
        f.fx.spiralTurns = 2.5f;
        var p = f.p;

        Drops(f, s.muzzle, 8, 4f, 0.4f).Cone(30f, 0.05f);
        new L(s.muzzle, "Pop", f.M("Bubble", p.accent, Look.Toon(ElementArt.Bubble))).Burst(3).Sphere(0.3f).Speed(1f, 2f)
            .Life(F(8)).Size(0.25f, 0.4f).Pop(0.5f);

        new L(s.core, "Bubbles", f.M("Bubble", p.accent, Look.Toon(ElementArt.Bubble))).Local().Ring(0.38f, 1f).ShapeTurn(Vector3.zero)
            .Burst(3).Life(3f).Size(0.44f).Orbit(new Vector3(0f, 0f, 540f))
            .SizeXY(new[] { 0f, 1f, 0.15f, 1.08f, 0.3f, 0.95f, 0.45f, 1.06f, 1f, 1f }, new[] { 0f, 1f, 0.15f, 0.94f, 0.3f, 1.05f, 0.45f, 0.95f, 1f, 1f });
        new L(s.core, "Heart", f.M("Core", p.core, Look.Glow(ElementArt.Orb))).Local().Burst(1).Life(3f).Size(0.3f);

        new L(s.trail, "Fizz", f.M("Bubble", p.accent, Look.Toon(ElementArt.Bubble))).Dur(1f, true).RateDist(12f).Sphere(0.3f)
            .Vel(Vector3.up * 0.8f).Wobble(0.5f, 1f).Life(0.4f, 0.7f).Size(0.07f, 0.16f).Fade(0f, 1f, 1f, 0.4f);
        Ribbon(f, s.trail, p.accent, 0.2f, 0.25f, "Wake");

        // Impact: three bubbles swell and pop one after another (on 1s), each into foam dots and spray.
        var pops = new L(s.impact, "Swell", f.M("Bubble", p.accent, Look.Toon(ElementArt.Bubble))).Sphere(0.45f)
            .Burst(1, 0f, 3, F(4)).Life(F(6)).Size(1.1f).SizeOver(0f, 0.4f, 1f, 1.3f);
        pops.Sub(new L(s.impact, "Foam", f.M("Foam", p.accent, Look.Toon(ElementArt.Orb))).Sphere(0.4f).Burst(14)
            .Speed(2f, 4f).Brake(0.3f, 0.25f).Life(0.25f, 0.45f).Size(0.08f, 0.16f).Shrink(), ParticleSystemSubEmitterType.Death);
        pops.Sub(new L(s.impact, "Spray", f.M("Drop", p.main, Look.Toon(ElementArt.Streak))).Sphere(0.4f).Burst(10)
            .Speed(4f, 6f).Gravity(1.3f).Stretch(1.4f, 0.05f).Life(0.35f, 0.55f).Size(0.08f, 0.14f), ParticleSystemSubEmitterType.Death);
        Shockwave(f, s.impact, p.main, 1.3f, F(6), true);

        Decal(f, s.residue, ElementArt.Splat, p.main, 1.4f, 1.2f, "Puddle");
    }

    private static void Geyser(Fx f)
    {
        var p = f.p;
        Transform tell = f.Part("Tell", Vector3.zero);
        Transform burst = f.Part("Erupt", Vector3.zero);
        Transform crown = f.Part("Crown", new Vector3(0f, 5f, 0f));
        Transform rain = f.Part("Rain", new Vector3(0f, 6.5f, 0f));
        Transform pool = f.Part("Pool", Vector3.up * 0.03f);

        // Wind-up: the ring closes in, bubbles boil on the ground.
        new L(tell, "Closing", f.M("Ring", p.main, Look.Band(ElementArt.BandV))).Mesh(ElementArt.Ring, ParticleSystemRenderSpace.World)
            .Burst(1).Life(F(10)).Size(3.5f).SizeOver(0f, 1f, 1f, 0.25f).Fade(0f, 0.5f, 1f, 1f);
        new L(tell, "Boil", f.M("Bubble", p.accent, Look.Toon(ElementArt.Bubble))).Ring(1.2f).Burst(4, 0f, 3, F(3))
            .Life(F(5)).Size(0.2f, 0.45f).Pop(0.5f);

        // Eruption: column of drops and big balls, splash ring at the base.
        Drops(f, burst, 25, 17f, 1.3f, "Column").Up(8f, 0.5f).Burst(25, F(2)).Burst(25, F(4));
        new L(burst, "Surge", f.M("Orb", p.main, Look.Ball(ElementArt.Puff))).Up(4f, 0.4f).Burst(6).Burst(6, F(2)).Burst(6, F(4))
            .Speed(9f, 12f).Gravity(1.2f).Life(0.8f, 1.1f).Size(0.9f, 1.3f).Rot(0f, 360f)
            .SizeOver(0f, 0.5f, 0.15f, 1.1f, 1f, 0.6f).Sweep(0f, 0f, 1f, 0.8f).Dissolve(0f, 0f, 0.6f, 0f, 1f, 1f);
        new L(burst, "BaseSplash", f.M("Drop", p.main, Look.Toon(ElementArt.Streak))).Ring(0.9f, 1f).Burst(24)
            .Speed(4f, 6f).Vel(Vector3.up * 5f).Gravity(1.5f).Stretch(1.4f, 0.05f).Life(0.5f, 0.7f).Size(0.15f, 0.25f);
        Shockwave(f, burst, p.accent, 4.5f, F(10));
        Flash(f, f.Part("FlashAt", Vector3.up * 0.6f, burst), p.core, 3f);
        Balls(f, crown, p.accent, 14, 5f, 0.75f, 0.7f, "FoamBall", ElementArt.Orb).Delay(F(6));

        // Rain on the area after.
        Drops(f, rain, 40, 0.5f, 1.4f, "RainDrops").Ring(3f).Burst(30, F(6));
        Decal(f, pool, ElementArt.Splat, p.main, 6f, 2.2f, "Puddle");

        MakeBlast(f, 3.6f);
        f.At(0f, CueAction.Play, tell).At(0f, CueAction.Glow, null, 0.6f)
         .At(F(10), CueAction.Play, burst).At(F(10), CueAction.Flash, null, 8f).At(F(10), CueAction.Glow, null, 1.5f)
         .At(F(12), CueAction.Play, pool).At(F(12), CueAction.Play, crown).At(F(18), CueAction.Play, rain)
         .At(F(34), CueAction.Glow, null, 0f);
    }

    private static void TidalRing(Fx f)
    {
        var p = f.p;
        Transform slam = f.Part("Slam", Vector3.up * 0.05f);
        Transform wave = f.Part("Wave", Vector3.up * 0.02f);

        Flash(f, f.Part("FlashAt", Vector3.up * 0.5f, slam), p.core, 2.4f);
        Drops(f, slam, 16, 7f, 0.6f, "Spout").Up(15f, 0.2f);

        // The wall: an open cylinder growing outward, cut by noise as it goes so it breaks into foam.
        new L(wave, "Wall", f.M("Wall", p.main, Look.Band(ElementArt.BandV, 0.8f))).Mesh(ElementArt.Cylinder, ParticleSystemRenderSpace.World)
            .Size3(new Vector3(1f, 0.3f, 1f)).Burst(1).Life(0.9f).SizeOver(0f, 0.5f, 0.4f, 3.6f, 1f, 5.2f)
            .Dissolve(0f, 0f, 0.45f, 0.05f, 1f, 0.95f).Fade(0f, 1f, 1f, 0.7f);
        new L(wave, "Crest", f.M("Drop", p.main, Look.Toon(ElementArt.Streak))).Ring(0.6f, 1f).Burst(40)
            .Speed(5.5f, 6.5f).Vel(Vector3.up * 3.2f).Gravity(1f).Stretch(1.4f, 0.05f).Life(0.7f, 0.9f).Size(0.14f, 0.24f);
        new L(wave, "Foam", f.M("FoamBall", p.accent, Look.Ball(ElementArt.Orb))).Ring(0.6f, 1f).Burst(26)
            .Speed(5.5f, 6.2f).Vel(Vector3.up * 0.8f).Life(0.75f, 0.95f).Size(0.35f, 0.55f).Pop(0.6f).Sweep(0f, 0f, 1f, 0.7f);
        Shockwave(f, wave, p.accent, 10f, 0.8f);
        Decal(f, wave, ElementArt.Splat, p.main, 4f, 1.8f, "Puddle");

        MakeBlast(f, 3f);
        f.At(0f, CueAction.Play, slam).At(0f, CueAction.Flash, null, 6f)
         .At(F(3), CueAction.Play, wave).At(F(3), CueAction.Glow, null, 1f).At(F(24), CueAction.Glow, null, 0f);
    }

    private static void AquaVeil(Fx f)
    {
        Aura a = MakeAura(f);
        var p = f.p;

        // The shell: the WaterSphere shield picked earlier, if its material exists; otherwise a toon dome.
        var shieldMaterial = AssetDatabase.LoadAssetAtPath<Material>(WaterSphereMaterial);
        if (shieldMaterial != null)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.name = "Veil";
            sphere.transform.SetParent(f.root, false);
            sphere.transform.localPosition = Vector3.up * Chest;
            sphere.GetComponent<MeshRenderer>().sharedMaterial = shieldMaterial;
            sphere.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            f.fx.shell = sphere.transform;
            f.fx.shellSize = 2.5f;
            f.At(F(2), CueAction.ShellIn).At(a.hold, CueAction.ShellOut);
        }
        else
        {
            new L(a.loop, "Veil", f.M("Veil", p.main, Look.Ball(ElementArt.Orb).Opacity(0.45f).Rim(0.3f)), Vector3.up * Chest)
                .Local().Burst(1).Life(a.hold - F(4)).Size(2.5f).Pop(0.95f);
        }

        Shockwave(f, a.apply, p.accent, 2.6f, F(8));
        Drops(f, a.apply, 18, 6f, 0.7f).Up(20f, 0.4f);

        new L(a.loop, "Orbit", f.M("Orb", p.main, Look.Ball(ElementArt.Orb)), Vector3.up * Chest).Local().Dur(1f, true).Rate(6f)
            .Ring(1.35f, 1f).Orbit(new Vector3(0f, 140f, 0f)).Vel(Vector3.up * 0.2f, true).Life(1.2f, 1.6f).Size(0.1f, 0.16f).Pop(0.6f);
        new L(a.loop, "Rise", f.M("Bubble", p.accent, Look.Toon(ElementArt.Bubble)), Vector3.up * 0.4f).Dur(1f, true).Rate(7f)
            .Sphere(0.55f).Vel(Vector3.up * 0.7f).Wobble(0.3f, 1.2f).Life(0.9f, 1.4f).Size(0.08f, 0.18f).Pop(0.75f);

        Drops(f, f.Part("BurstAt", Vector3.up * Chest, a.expire), 30, 5f, 0.8f).Sphere(1.2f);
        Balls(f, f.Part("FoamAt", Vector3.up * Chest, a.expire), p.accent, 12, 3f, 0.4f, 0.5f, "FoamBall", ElementArt.Orb);
    }

    private static void TideWard(Fx f)
    {
        Aura a = MakeAura(f);
        var p = f.p;
        float life = a.hold - F(4);

        new L(a.loop, "Helix", f.M("Helix", p.main, Look.Band(ElementArt.Stripes, 1.2f))).Mesh(ElementArt.Helix, ParticleSystemRenderSpace.World)
            .Size3(new Vector3(0.95f, 2.2f, 0.95f)).Burst(1).Life(life).Spin3(new Vector3(0f, 220f, 0f)).Pop(0.92f);
        new L(a.loop, "Counter", f.M("HelixFoam", p.accent, Look.Band(ElementArt.Stripes, -1.6f))).Mesh(ElementArt.HelixTight, ParticleSystemRenderSpace.World)
            .Size3(new Vector3(0.7f, 2f, 0.7f)).Burst(1).Life(life).Rot3(new Vector3(0f, 90f, 0f)).Spin3(new Vector3(0f, -300f, 0f)).Pop(0.92f);
        new L(a.loop, "Drip", f.M("Drop", p.main, Look.Toon(ElementArt.Streak)), Vector3.up * 1.1f).Dur(1f, true).Rate(10f)
            .Ring(0.95f, 1f).Gravity(0.9f).Stretch(1.4f, 0.05f).Life(0.5f, 0.8f).Size(0.08f, 0.14f).Collide(0.05f, 0.8f, 1f);
        Shockwave(f, a.loop, p.accent, 2.4f, 0.6f, false, "Ripple").Burst(1, 0.6f, 4, 0.6f);

        Shockwave(f, a.apply, p.main, 2.2f, F(8));
        Drops(f, a.apply, 20, 7f, 0.7f).Ring(0.6f, 1f).Vel(Vector3.up * 4f);
        Drops(f, a.expire, 28, 5f, 0.7f).Ring(0.9f, 1f).Vel(Vector3.up * 2f);
        Shockwave(f, a.expire, p.accent, 3f, F(9));
    }
}
