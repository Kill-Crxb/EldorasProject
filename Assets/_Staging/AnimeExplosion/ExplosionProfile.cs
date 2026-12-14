using System;
using UnityEngine;

// Tuning for one anime explosion: the smoke tech's clean spheres, thrown out hard. One main body and a ring of
// satellites blast out from nothing, overshoot and settle, stick together like the smoke's puffs, then cool from fire
// into dark smoke, swell, rise and dissolve.
//
// Look: the main light cuts each puff into flat tones, from the fire palette while it is hot and the smoke palette once
// it has cooled. Carve (Gregory Oliveira's trick) bites pockets into the surface through a noise texture; each pocket
// takes a shadow where its rim stands between it and the light, found by sampling the texture again a little towards
// the light along the surface. Holes open from the pockets' middles as the puff dies, so the shadows follow the
// dissolving shapes. Crust breaks the cooling up through a second sample of the texture, so smoke closes over the
// fire in patches and the fire glows on longest in the pockets.
//
// Every AnimeExplosion using a profile re-reads it when it changes, so tweaking it in play updates every explosion.

namespace CrabSystem
{
    [CreateAssetMenu(menuName = "Crab/VFX/Explosion Profile", fileName = "Explosion_New")]
    public class ExplosionProfile : ScriptableObject
    {
        private static readonly int FireLightId = Shader.PropertyToID("_ExFireLight");
        private static readonly int FireMidId = Shader.PropertyToID("_ExFireMid");
        private static readonly int FireShadowId = Shader.PropertyToID("_ExFireShadow");
        private static readonly int FireDeepId = Shader.PropertyToID("_ExFireDeep");
        private static readonly int SmokeLightId = Shader.PropertyToID("_ExSmokeLight");
        private static readonly int SmokeMidId = Shader.PropertyToID("_ExSmokeMid");
        private static readonly int SmokeShadowId = Shader.PropertyToID("_ExSmokeShadow");
        private static readonly int SmokeDeepId = Shader.PropertyToID("_ExSmokeDeep");
        private static readonly int ToonId = Shader.PropertyToID("_ExToon");
        private static readonly int CarveId = Shader.PropertyToID("_ExCarve");
        private static readonly int CarveScaleId = Shader.PropertyToID("_ExCarveScale");
        private static readonly int CarveTexId = Shader.PropertyToID("_ExCarveTex");
        private static readonly int NoiseId = Shader.PropertyToID("_SmokeNoise");
        private static readonly int ShapeId = Shader.PropertyToID("_SmokeShape");
        private static readonly int OutlineId = Shader.PropertyToID("_SmokeOutline");

        [Header("Blast")]
        [Tooltip("How high above the emitter the main body is born, metres.")]
        [Range(0, 4)] public float height = 1.2f;
        [Tooltip("Satellite puffs thrown out round the main body. Each takes a size variant.")]
        [Range(0, 40)] public int satellites = 10;
        [Tooltip("Metres per second satellites are thrown out at (min, max).")]
        public Vector2 blastSpeed = new Vector2(5, 9);
        [Tooltip("0 = thrown out evenly all round, 1 = never downwards.")]
        [Range(0, 1)] public float upBias = 0.6f;
        [Tooltip("How fast a thrown puff's speed settles to the rise and wind, per second. High = a short, punchy throw.")]
        [Range(0, 12)] public float drag = 5;
        [Tooltip("Main body's full radius range, metres.")]
        public Vector2 radius = new Vector2(1.3f, 1.5f);
        [Tooltip("Sizes of the satellites, as shares of the main body's radius. Each picks one at random.")]
        public float[] sizeVariants = { 0.75f, 0.55f, 0.4f };
        [Tooltip("Seconds to blast out from nothing to the overshoot size.")]
        [Range(0.05f, 1)] public float blastTime = 0.22f;
        [Tooltip("Size reached by the blast, as a share of full size; then it settles back to full.")]
        [Range(1, 1.5f)] public float overshoot = 1.15f;
        [Tooltip("Seconds to settle back from the overshoot to full size.")]
        [Range(0.05f, 2)] public float settleTime = 0.45f;
        [Tooltip("Size a puff swells to once it has cooled to smoke, as a share of full size.")]
        [Range(1, 2.5f)] public float smokeGrowth = 1.35f;
        [Tooltip("How fast each puff turns about its own axis, degrees per second (min, max).")]
        public Vector2 spinSpeed = new Vector2(10, 30);

        [Header("Timing (anime)")]
        [Tooltip("The timesheet: the rate each phase is drawn at, by share of the duration. All 0 = smooth.")]
        public FrameTiming timing = new FrameTiming();
        [Tooltip("Seconds of wind-up before the blast: the main body appears as a hot core and pulls in. 0 = none.")]
        [Range(0, 0.5f)] public float anticipation;
        [Tooltip("Anticipation: the core's size when it appears, as a share of full size. It pulls in to the blast start.")]
        [Range(0, 1)] public float anticipationSize = 0.5f;
        [Tooltip("Size of the blast's first drawing, as a share of full size. Big = the eye jumps straight to the blast.")]
        [Range(0.01f, 1)] public float blastStart = 0.12f;
        [Tooltip("Above 0 a spring (Hz) drives the blast size instead of the blast and settle curves: overshoot and rebound in a few held poses.")]
        [Range(0, 6)] public float springFrequency;
        [Tooltip("Spring damping: under 1 overshoots and rebounds.")]
        [Range(0.05f, 2)] public float springDamping = 0.4f;
        [Tooltip("Spring response: over 1 throws the first drawings past full size.")]
        [Range(-2, 4)] public float springResponse = 1.5f;

        [Header("Heat")]
        [Tooltip("Seconds the main body stays fully hot. Satellites cool sooner, the smaller the sooner.")]
        [Range(0, 3)] public float coolStart = 0.6f;
        [Tooltip("Seconds a puff takes to cool from fire to smoke.")]
        [Range(0.1f, 4)] public float coolTime = 1f;
        [Tooltip("How much sooner a puff may start cooling, as a share of the start.")]
        [Range(0, 1)] public float coolJitter = 0.4f;

        [Header("Smoke and death")]
        [Tooltip("Seconds from the blast until the last puff is gone.")]
        [Range(1, 15)] public float duration = 4.5f;
        [Tooltip("The last share of the duration is spent dissolving. Puffs lose their stickiness as they go.")]
        [Range(0.1f, 0.8f)] public float fadeOut = 0.4f;
        [Tooltip("Share of the fade the puffs are staggered over: the smallest goes first, the main body last.")]
        [Range(0, 0.8f)] public float fadeSpread = 0.4f;
        [Tooltip("Metres per second the puffs settle to rising at once cooled. Hot puffs rise at half this.")]
        [Range(0, 5)] public float riseSpeed = 1.2f;
        [Tooltip("Metres per second of drift, world space.")]
        public Vector3 wind = new Vector3(0.3f, 0, 0);
        [Tooltip("Dying: metres per second puffs drift apart from the middle as they come loose.")]
        [Range(0, 3)] public float dissipate = 0.5f;
        [Tooltip("Seconds after the last puff dies before it explodes again. 0 = once.")]
        [Range(0, 10)] public float interval = 1.5f;

        [Header("Packing")]
        [Tooltip("Pull towards the main body, per second. Keeps the cluster in one piece after the throw.")]
        [Range(0, 6)] public float cohesion = 1.5f;
        [Tooltip("How far neighbours may sink into each other, as a share of the smaller radius.")]
        [Range(0, 0.9f)] public float overlap = 0.35f;
        [Tooltip("How fast neighbours that sink in deeper ease back out, per second.")]
        [Range(0, 12)] public float push = 4;
        [Tooltip("How fast neighbours with a small gap ease in until they touch, per second.")]
        [Range(0, 12)] public float stick = 2;
        [Tooltip("The widest gap that still sticks, as a share of the smaller radius.")]
        [Range(0, 1)] public float stickRange = 0.5f;
        [Tooltip("How wide the blend is where puffs cut into each other, metres. 0 = hard creases.")]
        [Range(0, 1)] public float merge = 0.3f;

        [Header("Surface")]
        [Tooltip("How far the noise pushes a puff's surface in and out, in radii.")]
        [Range(0, 0.4f)] public float noiseAmount = 0.05f;
        [Tooltip("Noise cells across one puff.")]
        [Range(0.5f, 6)] public float noiseCells = 1.6f;
        [Tooltip("How fast the noise changes as well as turning with the puff.")]
        [Range(0, 2)] public float noiseChurn = 0.3f;

        [Header("Carve and dissolve")]
        [Tooltip("A tiling noise texture (VFX Generics Noise) for the pockets, the crust and the dissolve. Cellular noise reads best.")]
        public Texture2D carveTexture;
        [Tooltip("Texture repeats across one puff.")]
        [Range(0.25f, 4)] public float carveScale = 0.6f;
        [Tooltip("How much of the surface is pocket, in noise units. 0 = clean toon spheres; holes still dissolve.")]
        [Range(0, 0.6f)] public float carve = 0.3f;
        [Tooltip("How far towards the light the shadow sample is taken, in radii. Bigger = thicker shadow crescents in the pockets.")]
        [Range(0, 0.4f)] public float shadowShift = 0.08f;
        [Tooltip("Width of the deep-tone rim round each dissolving hole, in noise units, on top of the carve.")]
        [Range(0, 0.2f)] public float fadeEdge = 0.05f;
        [Tooltip("0 = a whole puff turns to smoke at once; 1 = smoke closes over the fire in patches.")]
        [Range(0, 1)] public float crust = 1;
        [Tooltip("Crust patches across one puff, as texture repeats.")]
        [Range(0.25f, 4)] public float crustScale = 0.9f;
        [Tooltip("How much longer the fire glows on in the pockets, in heat.")]
        [Range(0, 1)] public float pocketGlow = 0.35f;

        [Header("Look")]
        [ColorUsage(false, true)] public Color fireLight = new Color(1f, 0.93f, 0.45f);
        [ColorUsage(false, true)] public Color fireMid = new Color(1f, 0.6f, 0.12f);
        [ColorUsage(false, true)] public Color fireShadow = new Color(0.92f, 0.28f, 0.08f);
        [ColorUsage(false, true)] public Color fireDeep = new Color(0.62f, 0.1f, 0.06f);
        public Color smokeLight = new Color(0.44f, 0.42f, 0.44f);
        public Color smokeMid = new Color(0.3f, 0.29f, 0.32f);
        public Color smokeShadow = new Color(0.19f, 0.18f, 0.21f);
        public Color smokeDeep = new Color(0.1f, 0.09f, 0.11f);
        [Tooltip("Fire tones are multiplied by this, so they bloom.")]
        [Range(1, 4)] public float glow = 1.3f;
        [Tooltip("How much the surface must face the main light to take the light tone (-1 to 1).")]
        [Range(-1, 1)] public float lightStep = 0.3f;
        [Tooltip("Below this the surface takes the shadow tone.")]
        [Range(-1, 1)] public float shadowStep = -0.25f;
        [Tooltip("Draw the toon edge lines around the puffs (ToonOutlinePost).")]
        public bool outlines = true;

        public event Action Changed;

        public void Write(MaterialPropertyBlock block)
        {
            block.SetColor(FireLightId, fireLight * glow);
            block.SetColor(FireMidId, fireMid * glow);
            block.SetColor(FireShadowId, fireShadow * glow);
            block.SetColor(FireDeepId, fireDeep * glow);
            block.SetColor(SmokeLightId, smokeLight);
            block.SetColor(SmokeMidId, smokeMid);
            block.SetColor(SmokeShadowId, smokeShadow);
            block.SetColor(SmokeDeepId, smokeDeep);
            block.SetVector(ToonId, new Vector4(lightStep, shadowStep, 0, 0));
            block.SetVector(CarveId, new Vector4(carve, shadowShift, crust, pocketGlow));
            block.SetVector(CarveScaleId, new Vector4(carveScale, crustScale, fadeEdge, 0));
            block.SetTexture(CarveTexId, carveTexture != null ? carveTexture : Texture2D.grayTexture);
            block.SetVector(NoiseId, new Vector4(noiseAmount, noiseCells, noiseChurn, 0));
            block.SetVector(ShapeId, new Vector4(merge, 0, 0, 0));
            block.SetFloat(OutlineId, outlines ? 0f : 1f);
        }

        private void OnValidate()
        {
            Changed?.Invoke();
        }
    }
}
