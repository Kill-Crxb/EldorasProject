using System;
using UnityEngine;

// Tuning for one modelled flame (Simon Trümpler, Sketch 20; VFX_Master_List B01). The flame is never painted: it is
// the merged field of many soft circles rising and shrinking, with a few "eraser" circles cutting tongues out of it
// from the sides, cut into two or three flat tones by thresholds. Positions are in flame space: 0..1 up the quad,
// 0..1 across it; radii are in heights.
//
// Every ModelledFire using a profile re-reads it when it changes, so tweaking it in play updates every fire.

namespace CrabSystem
{
    [CreateAssetMenu(menuName = "Crab/VFX/Flame Profile", fileName = "Fire_New")]
    public class FlameProfile : ScriptableObject
    {
        [Header("Flame circles")]
        [Tooltip("Circles born per second.")]
        [Range(1, 80)] public float spawnRate = 36;
        [Tooltip("Seconds a circle lives. Rate x lifetime is how many are alive.")]
        [Range(0.2f, 3)] public float lifetime = 0.9f;
        [Tooltip("Where circles are born, up the quad.")]
        [Range(0, 0.5f)] public float baseHeight = 0.12f;
        [Tooltip("Quad heights per second.")]
        [Range(0, 3)] public float riseSpeed = 0.85f;
        [Tooltip("Birth radius range, in quad heights.")]
        public Vector2 startRadius = new Vector2(0.14f, 0.2f);
        [Tooltip("Radius at death; small makes a pointed tip.")]
        [Range(0, 0.3f)] public float endRadius = 0.03f;
        [Tooltip("How far either side of centre circles are born, across the quad.")]
        [Range(0, 0.4f)] public float spread = 0.08f;
        [Tooltip("Side-to-side wobble, growing with age.")]
        [Range(0, 0.3f)] public float sway = 0.06f;
        [Range(0, 6)] public float swayFrequency = 1.5f;

        [Header("Negative space (erasers)")]
        [Range(0, 40)] public float eraserRate = 10;
        [Range(0.1f, 2)] public float eraserLifetime = 0.5f;
        [Tooltip("Where erasers are born, up the quad.")]
        [Range(0, 1)] public float eraserHeight = 0.3f;
        [Tooltip("Random extra birth height.")]
        [Range(0, 0.6f)] public float eraserJitter = 0.25f;
        [Range(0, 3)] public float eraserRise = 1.2f;
        [Tooltip("How far out to the side erasers start, across the quad.")]
        [Range(0, 0.5f)] public float eraserSide = 0.3f;
        [Tooltip("How far they push in towards the middle over their life.")]
        [Range(0, 0.5f)] public float eraserDrift = 0.15f;
        [Range(0, 0.4f)] public float eraserRadius = 0.14f;
        [Tooltip("How hard an eraser cuts compared with a flame circle adding.")]
        [Range(0, 4)] public float eraseStrength = 1.5f;

        [Header("Look")]
        public Color coreColor = new Color(1f, 0.96f, 0.75f);
        public Color bodyColor = new Color(1f, 0.62f, 0.12f);
        public Color rimColor = new Color(0.9f, 0.22f, 0.05f);
        [Tooltip("Density at which the hot core starts. Circles overlap most at the base, so the core sits low.")]
        [Range(0, 6)] public float coreStep = 2.2f;
        [Range(0, 4)] public float bodyStep = 0.9f;
        [Tooltip("Below this there is no flame: the hard outer edge.")]
        [Range(0, 2)] public float rimStep = 0.35f;
        [Tooltip("Extra brightness on the core. Above 0 goes HDR, so the camera's bloom picks it up.")]
        [Range(0, 6)] public float coreGlow = 1.5f;
        [Tooltip("Extra brightness on the body.")]
        [Range(0, 3)] public float bodyGlow = 0.3f;
        [Tooltip("Thins the flame towards the top of the quad.")]
        [Range(0, 1)] public float topFade = 0.5f;
        [Tooltip("Pixelation, in cells up the quad. 0 is off.")]
        [Range(0, 96)] public int pixelCells;
        [Tooltip("Quad width / height. Keep the fire's x / y scale in the same ratio.")]
        [Range(0.2f, 2)] public float aspect = 0.6f;

        [Header("Volume shape (takes E and F)")]
        [Tooltip("Extra circles per metre a fire travels, so a fast trail stays one body.")]
        [Range(0, 40)] public float spawnPerMetre = 14;
        [Tooltip("How much a moving fire's flames are blown back behind it.")]
        [Range(0, 1.5f)] public float wind = 0.45f;
        [Tooltip("How fast the wind dies on each flame; higher makes trails turn upward sooner.")]
        [Range(0, 8)] public float windDrag = 2.5f;
        [Tooltip("Upward acceleration, in flame heights per second squared: older flames climb faster.")]
        [Range(0, 4)] public float buoyancy = 1.2f;
        [Tooltip("Flames stretch along their travel by this much, more as they age (E and F).")]
        [Range(0, 3)] public float stretch = 0.8f;
        [Tooltip("F: extra length on each flame's leading half, for a teardrop tip.")]
        [Range(0, 2)] public float tip = 0.5f;
        [Tooltip("F: how far noise pushes each surface in and out, in radii.")]
        [Range(0, 0.8f)] public float noiseAmount = 0.35f;
        [Tooltip("Noise cells per metre (E and F).")]
        [Range(0.5f, 12)] public float noiseScale = 3.5f;
        [Tooltip("Metres per second the noise climbs (E and F).")]
        [Range(0, 8)] public float noiseSpeed = 4f;
        [Tooltip("E: how far noise drags the flame upward into tongues, in flame heights.")]
        [Range(0, 0.6f)] public float warpAmount = 0.18f;
        [Tooltip("E: fine climbing noise eaten out of the flame, tearing the edges and breaking off tongues.")]
        [Range(0, 2)] public float erode = 0.6f;
        [Tooltip("E: a tiling noise texture (VFX Generics Noise) for the tongues and the erosion instead of the built-in value noise. Its cells give sharper licks. Empty = built-in.")]
        public Texture2D burnTexture;
        [Tooltip("E: burn texture repeats per noise cell. Smaller = bigger texture cells.")]
        [Range(0.05f, 1)] public float burnTextureScale = 0.25f;

        [Header("Timing (anime, volume fires)")]
        [Tooltip("New flame shapes a second (12 = on 2s, 8 = on 3s); the light flickers on the same beat. A moving fire's head still follows it smoothly. 0 = smooth.")]
        [Range(0, 24)] public float frameRate;
        [Tooltip("New shapes a second just after a projectile dies (24 = on 1s), so the burst snaps out. 0 = smooth.")]
        [Range(0, 24)] public float burstFrameRate;
        [Tooltip("Seconds the burst rate lasts before the frame rate takes over again.")]
        [Range(0, 1)] public float burstHold = 0.2f;

        [Header("Death burst (projectiles)")]
        [Tooltip("Circles thrown out when a projectile dies.")]
        [Range(0, 96)] public int burstCount = 45;
        [Tooltip("How fast they fly out, in flame heights per second.")]
        [Range(0, 10)] public float burstSpeed = 3.5f;

        [Header("Light cast (volume fires with Cast Light on)")]
        [Range(0, 20)] public float lightIntensity = 4;
        [Tooltip("Light range, in flame heights.")]
        [Range(0, 12)] public float lightRange = 5;
        [Tooltip("How much the light's brightness flickers.")]
        [Range(0, 1)] public float lightFlicker = 0.35f;
        [Range(0, 20)] public float lightFlickerSpeed = 7;

        [Header("Embers (takes E and F)")]
        [Range(0, 40)] public float emberRate = 4;
        [Range(0.2f, 3)] public float emberLifetime = 1.1f;
        [Tooltip("Flame heights per second.")]
        [Range(0, 4)] public float emberRise = 1.3f;
        [Tooltip("Ember size, in flame heights.")]
        [Range(0, 0.1f)] public float emberSize = 0.022f;
        [Tooltip("How far out embers drift, in quad widths.")]
        [Range(0, 1)] public float emberSpread = 0.35f;

        [Header("Raymarched (volume take G)")]
        [Tooltip("Density grid cells along each side. More is finer and slower.")]
        [Range(16, 64)] public int voxelResolution = 32;
        [Tooltip("Samples along each view ray. More is smoother and slower.")]
        [Range(16, 96)] public int marchSteps = 40;
        [Tooltip("How far inside the surface the tones are read, in flame heights. Larger shows more core.")]
        [Range(0, 0.5f)] public float surfaceDepth = 0.12f;

        [Header("Shaded shapes (volume take F)")]
        [Tooltip("How directly the surface must face you to show the core tone (1 = dead on).")]
        [Range(0, 1)] public float facingCore = 0.75f;
        [Tooltip("Below this the surface shows the rim tone.")]
        [Range(0, 1)] public float facingBody = 0.4f;
        [Tooltip("Noise wobbling the tone edges.")]
        [Range(0, 0.5f)] public float facingFlicker = 0.15f;

        [Header("Runtime flipbook")]
        [Range(1, 16)] public int columns = 8;
        [Range(1, 16)] public int rows = 4;
        [Range(4, 60)] public float fps = 16;
        [Tooltip("Pixel height of one frame. The density is filtered, so edges stay sharp at low sizes.")]
        [Range(32, 512)] public int frameSize = 128;

        public int Version { get; private set; }
        public event Action Changed;

        public bool Stepped => frameRate > 0 || burstFrameRate > 0;

        public int FlameCount => Mathf.Min(FlameRig.MaxFlames, Mathf.RoundToInt(spawnRate * lifetime));
        public int EraserCount => Mathf.Min(FlameRig.MaxErasers, Mathf.RoundToInt(eraserRate * eraserLifetime));

        public void Write(MaterialPropertyBlock block)
        {
            block.SetVector(FlameShader.FlameA, new Vector4(FlameCount, lifetime, baseHeight, riseSpeed));
            block.SetVector(FlameShader.FlameB, new Vector4(startRadius.x, startRadius.y, endRadius, spread));
            block.SetVector(FlameShader.FlameC, new Vector4(sway, swayFrequency, eraseStrength, aspect));
            block.SetVector(FlameShader.EraserA, new Vector4(EraserCount, eraserLifetime, eraserHeight, eraserJitter));
            block.SetVector(FlameShader.EraserB, new Vector4(eraserRise, eraserSide, eraserDrift, eraserRadius));
            block.SetColor(FlameShader.CoreColor, coreColor);
            block.SetColor(FlameShader.BodyColor, bodyColor);
            block.SetColor(FlameShader.RimColor, rimColor);
            block.SetVector(FlameShader.Steps, new Vector4(coreStep, bodyStep, rimStep, topFade));
            block.SetFloat(FlameShader.PixelCells, pixelCells);
            block.SetVector(FlameShader.Glow, new Vector4(coreGlow, bodyGlow, 0, 0));
            block.SetVector(FlameShader.Flip, new Vector4(columns, rows, fps, 0));
        }

        private void OnValidate()
        {
            Version++;
            Changed?.Invoke();
        }
    }
}
