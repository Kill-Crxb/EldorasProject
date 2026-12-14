using System;
using UnityEngine;

// Tuning for one anime smoke cloud. The cloud is a clump of puffs: spheres that are born small, grow fast, rise and
// drift, then shrink away. Neighbouring puffs stick at their edges, so they pack into billows rather than spreading
// into a haze. Each puff turns about its own axis and carries surface noise that turns with it. The look is two or
// three flat tones from the main light, with an optional soft banded fog around the clump.
//
// The pillar chain adds puffs tweened up a column, after a drawn smoke pillar loop (SmokeChain): a plume out of a
// deployed cloud, or a pillar on its own.
//
// Every AnimeSmoke using a profile re-reads it when it changes, so tweaking it in play updates every cloud.

namespace CrabSystem
{
    [CreateAssetMenu(menuName = "Crab/VFX/Smoke Profile", fileName = "Smoke_New")]
    public class SmokeProfile : ScriptableObject
    {
        private static readonly int LightId = Shader.PropertyToID("_SmokeLight");
        private static readonly int MidId = Shader.PropertyToID("_SmokeMid");
        private static readonly int ShadowId = Shader.PropertyToID("_SmokeShadow");
        private static readonly int ToonId = Shader.PropertyToID("_SmokeToon");
        private static readonly int NoiseId = Shader.PropertyToID("_SmokeNoise");
        private static readonly int FogId = Shader.PropertyToID("_SmokeFog");
        private static readonly int FogColourId = Shader.PropertyToID("_SmokeFogColor");
        private static readonly int OutlineId = Shader.PropertyToID("_SmokeOutline");
        private static readonly int ShapeId = Shader.PropertyToID("_SmokeShape");
        private static readonly int FadeTexId = Shader.PropertyToID("_SmokeFadeTex");
        private static readonly int FadeNoiseId = Shader.PropertyToID("_SmokeFadeNoise");
        private static readonly int AnimeId = Shader.PropertyToID("_SmokeAnime");
        private static readonly int EdgeColourId = Shader.PropertyToID("_SmokeEdgeColor");
        private static readonly int MorphId = Shader.PropertyToID("_SmokeMorph");

        [Header("Deployed cloud")]
        [Tooltip("A smoke grenade: no stream, a fixed set of puffs that live the whole smoke. One main body sits on the ground; satellites stick to it and roll round it.")]
        public bool deploy;
        [Tooltip("Seconds the deployed smoke lasts.")]
        [Range(2, 60)] public float duration = 15;
        [Tooltip("Satellite puffs round the main body. Each takes a size variant.")]
        [Range(0, 20)] public int satellites = 6;
        [Tooltip("How much of the main body's height is below the ground.")]
        [Range(0, 0.5f)] public float sink = 0.22f;
        [Tooltip("Seconds to puff out fast to the puff share of full size.")]
        [Range(0.1f, 3)] public float puffTime = 0.6f;
        [Tooltip("Share of full size reached by the fast puff.")]
        [Range(0.3f, 1)] public float puffShare = 0.75f;
        [Tooltip("Seconds after the puff to ease slowly up to full size, then hold.")]
        [Range(0, 15)] public float settleTime = 4;
        [Tooltip("How fast satellites roll round the main body, degrees per second (min, max).")]
        public Vector2 rollSpeed = new Vector2(4, 12);
        [Tooltip("How fast a satellite's weight eases it back to its resting height, per second. 0 = weightless.")]
        [Range(0, 5)] public float weight = 1.2f;
        [Tooltip("Satellites this size or smaller (share of the main body) try to sit on a heavier satellite; bigger ones settle on the ground round the main body.")]
        [Range(0, 1)] public float stackSize = 0.4f;
        [Tooltip("Resting height of a stacked satellite on the one it sits on.")]
        [Range(-0.6f, 1)] public float stackHeight = 0.8f;
        [Tooltip("Dying: metres per second puffs drift apart from the middle as they come loose.")]
        [Range(0, 3)] public float dissipate = 0.6f;

        [Header("Timing (anime)")]
        [Tooltip("The timesheet: the rate each phase of a deployed cloud is drawn at, by share of its duration (a steady stream stays on the impact rate). All 0 = smooth.")]
        public FrameTiming timing = new FrameTiming();
        [Tooltip("Deployed: how far the fast puff throws past its share before easing back, like a drawn pop. 0 = no overshoot.")]
        [Range(0, 3)] public float puffOvershoot;

        [Header("Pillar chain")]
        [Tooltip("A chain of puffs tweened up a column and looping: each is born small at the base, grows as it rises, sways with the column and shrinks away at the top. Deployed, it vents from the main body's top; otherwise it is the whole smoke. 0 = off.")]
        [Range(0, 48)] public int chainLinks;
        [Tooltip("Metres the chain climbs.")]
        [Range(1, 60)] public float chainHeight = 9;
        [Tooltip("Seconds one puff takes from the base to the top.")]
        [Range(0.5f, 40)] public float chainTrip = 4;
        [Tooltip("Puff radius at the base and at the top, metres.")]
        public Vector2 chainRadius = new Vector2(0.6f, 2.2f);
        [Tooltip("Above 1 the puffs climb fast off the base and slow near the top, bunching the big ones up there.")]
        [Range(1, 4)] public float chainEase = 1.5f;
        [Tooltip("The last share of the trip spent shrinking away.")]
        [Range(0.05f, 0.6f)] public float chainFadeTop = 0.25f;
        [Tooltip("The last share of the trip spent dying like the deployed clouds: thinning by the dither and, with a Fade Texture, breaking up into blobs, both at once. 0 = off (only the shrink).")]
        [Range(0, 0.8f)] public float chainDissolve;
        [Tooltip("How far the column sways side to side, metres at the top (less at the base).")]
        [Range(0, 4)] public float chainSway = 0.9f;
        [Tooltip("Sway waves up the column's height.")]
        [Range(0, 3)] public float chainWaves = 1.2f;
        [Tooltip("How fast the sway travels up the column, waves per second.")]
        [Range(0, 2)] public float chainSwaySpeed = 0.25f;
        [Tooltip("Each puff sits this many degrees off straight up from the one below, alternating left, right, left, so the puffs chain up in a zigzag. 0 = off.")]
        [Range(0, 45)] public float chainAlternate;
        [Tooltip("How much each puff's full size differs from the top radius, either way, as a share. Re-rolled each trip.")]
        [Range(0, 0.6f)] public float chainSizeVariance;
        [Tooltip("How much each puff's growth speed differs: some reach their size early in the climb, some late. 0 = all grow evenly.")]
        [Range(0, 1)] public float chainGrowthVariance;
        [Tooltip("Random sideways offset of each puff, as a share of its radius: lumps in the silhouette.")]
        [Range(0, 1)] public float chainJitter = 0.35f;
        [Tooltip("Metres the top of the column leans, world space. Bends in, so the base stays upright.")]
        public Vector3 chainLean = new Vector3(0.6f, 0, 0);
        [Tooltip("Hand-drawn timing: the chain only moves this many times a second (8 = on 3s at 24 fps). 0 = smooth.")]
        [Range(0, 24)] public float chainFrameRate = 8;
        [Tooltip("Modulated hand-drawn timing, by share of each link's trip: each link holds on its own rate (fast at the base, slower at the top) from one shared clock. On, it replaces the frame rate above.")]
        public FrameTiming chainTiming = new FrameTiming();

        [Header("Emission")]
        [Tooltip("Puffs born per second. 0 = bursts only.")]
        [Range(0, 30)] public float spawnRate = 1.2f;
        [Tooltip("Metres per second a steady puff leaves the emitter at, in a random direction.")]
        [Range(0, 3)] public float emitSpeed = 0.2f;
        [Tooltip("How far from the emitter puffs are born, metres.")]
        [Range(0, 2)] public float spawnSpread = 0.25f;
        [Tooltip("Puffs thrown out at once by a burst (a smoke bomb).")]
        [Range(0, 64)] public int burstCount;
        [Tooltip("Metres per second a burst throws its puffs out at.")]
        [Range(0, 12)] public float burstSpeed = 4;
        [Tooltip("Seconds between repeat bursts; deployed, seconds after the smoke ends before it deploys again. 0 = once, when the cloud starts.")]
        [Range(0, 20)] public float burstInterval;

        [Header("Puffs")]
        [Range(0.5f, 16)] public float lifetime = 8;
        [Tooltip("How much shorter a puff may live, as a share of the lifetime.")]
        [Range(0, 0.8f)] public float lifeJitter = 0.25f;
        [Tooltip("Main body's birth radius range, metres. Deployed puffs start at nothing.")]
        public Vector2 startRadius = new Vector2(0.35f, 0.45f);
        [Tooltip("Main body's full-grown radius range, metres.")]
        public Vector2 endRadius = new Vector2(1.1f, 1.3f);
        [Tooltip("Sizes of the other puffs, as shares of the main body's radius. Each picks one at random.")]
        public float[] sizeVariants = { 0.7f, 0.5f, 0.35f };
        [Tooltip("Steady stream: every Nth puff is a main body, the rest take a size variant. A burst's first puff is always the main body.")]
        [Range(1, 10)] public int mainEvery = 3;
        [Tooltip("Above 1 a puff does most of its growing early: the billow.")]
        [Range(1, 5)] public float growthPower = 2f;
        [Tooltip("The last share of a puff's life is spent shrinking away. Deployed: the last share of the duration, losing stickiness, weight and opacity instead.")]
        [Range(0, 0.6f)] public float fadeOut = 0.25f;
        [Tooltip("How fast each puff turns about its own axis, degrees per second (min, max).")]
        public Vector2 spinSpeed = new Vector2(6, 18);

        [Header("Motion")]
        [Tooltip("Metres per second puffs settle to rising at.")]
        [Range(0, 4)] public float riseSpeed = 0.5f;
        [Tooltip("Metres per second of drift, world space.")]
        public Vector3 wind = new Vector3(0.2f, 0, 0);
        [Tooltip("How fast a puff's speed settles to rise + wind. High = thrown puffs stop quickly.")]
        [Range(0, 6)] public float drag = 1.2f;
        [Tooltip("Pull towards the middle of the cloud, per second. Keeps stragglers in the clump.")]
        [Range(0, 3)] public float cohesion = 0.1f;

        [Header("Packing")]
        [Tooltip("How far neighbours may sink into each other, as a share of the smaller radius.")]
        [Range(0, 0.9f)] public float overlap = 0.25f;
        [Tooltip("How fast neighbours that sink in deeper ease back out, per second. Low = smoother, softer clump.")]
        [Range(0, 10)] public float push = 2.5f;
        [Tooltip("How fast neighbours with a small gap ease in until they touch, per second.")]
        [Range(0, 10)] public float stick = 1f;
        [Tooltip("The widest gap that still sticks, as a share of the smaller radius.")]
        [Range(0, 1)] public float stickRange = 0.4f;

        [Header("Merge")]
        [Tooltip("Spheres: how wide the blend is where puffs cut into each other, metres. Only the joins change; the rest stays a clean sphere. 0 = hard creases.")]
        [Range(0, 1)] public float merge = 0.45f;

        [Header("Surface noise")]
        [Tooltip("How far the noise pushes a puff's surface in and out, in radii.")]
        [Range(0, 0.6f)] public float noiseAmount = 0.04f;
        [Tooltip("Noise cells across one puff.")]
        [Range(0.5f, 6)] public float noiseCells = 1.3f;
        [Tooltip("Spheres: how much the noise tilts the shading. 0 = clean toon bands, 1 = rocky.")]
        [Range(0, 1)] public float noiseShading;
        [Tooltip("How fast the noise changes as well as turning with the puff.")]
        [Range(0, 2)] public float noiseChurn = 0.12f;
        [Tooltip("Projected and 3D: noise eaten out of the cloud's edge, tearing it.")]
        [Range(0, 1.5f)] public float erosion = 0.25f;
        [Tooltip("Projected and 3D: erosion cells per metre.")]
        [Range(0.5f, 8)] public float erosionCells = 2.5f;

        [Header("Morph (spheres)")]
        [Tooltip("Big slow lumps pushed into each puff's shape, in radii, so the puffs read less like perfect balls. The shading follows the lumps, so the toon bands bend with them. 0 = off.")]
        [Range(0, 0.4f)] public float morphAmount;
        [Tooltip("Morph lumps across one puff. Low = a few broad lobes.")]
        [Range(0.3f, 3)] public float morphCells = 0.8f;
        [Tooltip("How fast the lumps change and the squash breathes, cycles per second-ish. Each puff runs on its own phase.")]
        [Range(0, 1)] public float morphSpeed = 0.1f;
        [Tooltip("Each puff squashes and stretches along its own axis (which turns with it), as a share of its radius. 0 = off.")]
        [Range(0, 0.4f)] public float morphStretch;

        [Header("Look")]
        public Color lightColor = new Color(0.96f, 0.96f, 0.98f);
        public Color midColor = new Color(0.74f, 0.76f, 0.82f);
        public Color shadowColor = new Color(0.47f, 0.49f, 0.58f);
        [Tooltip("How much the surface must face the main light to take the light tone (-1 to 1).")]
        [Range(-1, 1)] public float lightStep = 0.35f;
        [Tooltip("Below this the surface takes the shadow tone.")]
        [Range(-1, 1)] public float shadowStep = -0.2f;
        [Tooltip("Projected and 3D: density where the cloud starts. Higher = puffs read more separate.")]
        [Range(0.05f, 1)] public float edge = 0.3f;
        [Tooltip("Draw the toon edge lines around the puffs (ToonOutlinePost).")]
        public bool outlines = true;

        [Header("Dying fade (spheres)")]
        [Tooltip("A tiling noise texture (VFX Generics Noise) the puffs dissolve through as a deployed cloud fades: each puff breaks into smaller flat blobs that turn with it. Empty = the ordered dither.")]
        public Texture2D fadeTexture;
        [Tooltip("Fade texture repeats across one puff.")]
        [Range(0.25f, 4)] public float fadeTextureScale = 0.5f;
        [Tooltip("Width of the shadow-tone rim round each hole, in noise units. 0 = no rim.")]
        [Range(0, 0.2f)] public float fadeEdge = 0.05f;

        [Header("Anime dissolve (spheres)")]
        [Tooltip("Puffs die like the explosions' toon smoke balls (Crab/ElementFX) instead of the dither or the shadow-rimmed holes: each puff is eaten through the Fade Texture's cells and from its silhouette in, with a light edge band, while shadow pockets creep across it through the same cells. Needs a Fade Texture.")]
        public bool animeDissolve;
        [Tooltip("What the dissolve eats through: 1 = only the noise cells, 0 = only the silhouette (the puff shrinks with a crisp edge). The explosion smoke is 0.6.")]
        [Range(0, 1)] public float dissolveNoise = 0.6f;
        [Tooltip("Width of the light edge band round the dissolve, in map units. 0 = no band.")]
        [Range(0, 0.3f)] public float dissolveEdge = 0.06f;
        public Color dissolveEdgeColor = new Color(0.37f, 0.34f, 0.35f);
        [Tooltip("Stream and burst puffs: the share of a puff's life when it starts to dissolve (it no longer shrinks).")]
        [Range(0, 0.95f)] public float dissolveFrom = 0.6f;
        [Tooltip("Deployed: how spread out the puffs' dissolves are over the dying fade. 0 = all together, high = one after another.")]
        [Range(0, 0.9f)] public float dissolveStagger = 0.5f;
        [Tooltip("Off (0, 0) by default: on big spheres they read as spots. Shadow pockets over each puff's life (deployed: the cloud's): the share of noise cells pushed a tone darker at birth and at death.")]
        public Vector2 sweep = Vector2.zero;
        [Tooltip("How far a pocket drops, in tone units (0.5 = one band).")]
        [Range(0, 1)] public float sweepDepth = 0.4f;

        [Header("Fog cloud")]
        public Color fogColor = new Color(0.84f, 0.86f, 0.9f);
        [Tooltip("The fog's puffs are the cloud's puffs this many times bigger.")]
        [Range(1, 3)] public float fogInflate = 1.6f;
        [Tooltip("How thick the fog gets, per metre.")]
        [Range(0, 10)] public float fogDensity = 2.5f;
        [Tooltip("Flat opacity steps the fog is cut into.")]
        [Range(1, 6)] public int fogBands = 3;
        [Tooltip("Opacity of the thickest band.")]
        [Range(0, 1)] public float fogOpacity = 0.7f;

        [Header("Volume (3D and fog)")]
        [Range(16, 96)] public int voxelResolution = 48;
        [Range(16, 128)] public int marchSteps = 48;

        public event Action Changed;

        public void Write(MaterialPropertyBlock block)
        {
            block.SetColor(LightId, lightColor);
            block.SetColor(MidId, midColor);
            block.SetColor(ShadowId, shadowColor);
            block.SetColor(FogColourId, fogColor);
            block.SetVector(ToonId, new Vector4(lightStep, shadowStep, edge, erosion));
            block.SetVector(NoiseId, new Vector4(noiseAmount, noiseCells, noiseChurn, erosionCells));
            block.SetVector(FogId, new Vector4(fogDensity, fogBands, fogOpacity, marchSteps));
            block.SetFloat(OutlineId, outlines ? 0f : 1f);
            block.SetVector(ShapeId, new Vector4(merge, noiseShading, 0, 0));
            bool fadeNoise = fadeTexture != null;
            block.SetTexture(FadeTexId, fadeNoise ? fadeTexture : Texture2D.grayTexture);
            block.SetVector(FadeNoiseId, new Vector4(fadeNoise ? 1f : 0f, fadeTextureScale, fadeEdge, 0));
            block.SetVector(AnimeId, new Vector4(animeDissolve ? 1f : 0f, dissolveNoise, dissolveEdge, sweepDepth));
            block.SetColor(EdgeColourId, dissolveEdgeColor);
            block.SetVector(MorphId, new Vector4(morphAmount, morphCells, morphSpeed, morphStretch));
        }

        private void OnValidate()
        {
            Changed?.Invoke();
        }
    }
}
