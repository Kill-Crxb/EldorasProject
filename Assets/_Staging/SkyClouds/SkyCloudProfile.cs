using UnityEngine;

// Tuning for one take of the sky clouds (SkyClouds): a field of big anime cloud puffs drifting along a plane over the
// player. Each cloud is a handful of smoke spheres in a random weighted configuration (a heap, a bank, a tower or a
// wisp), its look a SmokeProfile (tones, merge, the anime dissolve), so it reads as the smoke blown up to sky size.
// The spheres hardly move: a slow wobble and breathing, no packing sim, so a cloud costs one instanced draw.

namespace CrabSystem
{
    [CreateAssetMenu(menuName = "Crab/VFX/Sky Cloud Profile", fileName = "SkyClouds_New")]
    public class SkyCloudProfile : ScriptableObject
    {
        [Tooltip("The smoke look the spheres are drawn with: tones, merge (metres, so big for the sky), noise, outlines and the anime dissolve.")]
        public SmokeProfile look;

        [Header("Field")]
        [Tooltip("Clouds in the sky at once.")]
        [Range(1, 48)] public int clouds = 16;
        [Tooltip("Metres from the camera, on the plane, the clouds live within. A cloud blown past the edge dissolves and comes back on the upwind side.")]
        [Range(50, 1500)] public float fieldRadius = 450;
        [Tooltip("Height of the clouds' flat bases, metres (world).")]
        public float altitude = 140;
        [Tooltip("How far a cloud's base may sit above or below the altitude, metres.")]
        [Range(0, 200)] public float altitudeSpread = 20;
        [Tooltip("Metres per second the clouds drift, world space. The plane they float on is flat, so y is ignored.")]
        public Vector3 wind = new Vector3(3, 0, 1);

        [Header("Shape")]
        [Tooltip("Main body radius range, metres.")]
        public Vector2 bodyRadius = new Vector2(14, 22);
        [Tooltip("How often each configuration is picked (heap, bank, tower, wisp). A heap is one body; a bank is a row of bodies; a tower is a body on a body; a wisp is a small body with few satellites.")]
        public Vector4 shapeWeights = new Vector4(3, 3, 1, 1);
        [Tooltip("Bodies in a bank (min, max).")]
        public Vector2Int bankBodies = new Vector2Int(2, 4);
        [Tooltip("Satellite puffs per cloud (min, max), stuck on the bodies.")]
        public Vector2Int satellites = new Vector2Int(4, 8);
        [Tooltip("Satellite radius as a share of the body it sits on (min, max).")]
        public Vector2 satelliteSize = new Vector2(0.35f, 0.7f);
        [Tooltip("How far neighbours sink into each other, as a share of the smaller radius.")]
        [Range(0, 0.9f)] public float overlap = 0.35f;
        [Tooltip("Share of a body's height below the flat base line: the higher, the flatter the cloud's underside reads.")]
        [Range(0, 0.5f)] public float sink = 0.3f;

        [Header("Motion")]
        [Tooltip("How far each sphere wanders round its place, as a share of its radius.")]
        [Range(0, 0.3f)] public float wobble = 0.05f;
        [Tooltip("Wobble cycles per second: very slow.")]
        [Range(0, 0.5f)] public float wobbleSpeed = 0.03f;
        [Tooltip("How much each sphere swells and shrinks, as a share of its radius.")]
        [Range(0, 0.2f)] public float breathe = 0.03f;
        [Tooltip("How fast each sphere turns about its own axis (turns its surface noise), degrees per second (min, max).")]
        public Vector2 spinSpeed = new Vector2(0.3f, 1.5f);

        [Header("Dissolve")]
        [Tooltip("Seconds a cloud takes to dissolve in or out (at the field's edge, or when the take changes).")]
        [Range(0.5f, 30)] public float dissolveTime = 6;
        [Tooltip("How spread out the spheres' dissolves are: 0 = all together, high = one after another.")]
        [Range(0, 0.9f)] public float dissolveStagger = 0.6f;

        [Header("Render")]
        [Tooltip("How much the scene's distance fog covers the clouds. 1 = like any object, 0 = none.")]
        [Range(0, 1)] public float fog = 0.25f;
        [Tooltip("Sphere mesh detail: icosahedron splits (3 = 642 vertices, 4 = 2562).")]
        [Range(2, 4)] public int meshSplits = 3;
    }
}
