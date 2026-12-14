using System;
using UnityEngine;

// Dust and debris off a hit, a slam or a dodge, from the smoke tech: each take fires an AnimeExplosion with a dust
// profile (sticky toon spheres, no fire, kicked low and wide, on the explosion's timesheet) at the ground under the
// hit, plus chips on ballistic arcs. The chips fly on the take's rate (in steps only with StepTime.On), tumble a quarter turn a hold, stop where
// they land, and are cut, not faded (skill §7: debris on arcs on 2s).
//
// A world effect: everyone sees it.

namespace CrabSystem
{
    public class DustPuff : AnimeEffect
    {
        private static readonly int BrightId = Shader.PropertyToID("_ColorBright");
        private static readonly int MidId = Shader.PropertyToID("_ColorMid");
        private static readonly int DarkId = Shader.PropertyToID("_ColorDark");

        [Serializable]
        public class Take
        {
            public string name = "Puff";
            [Tooltip("A one-shot AnimeExplosion (Burst On Enable off) with a dust profile. Empty = chips only.")]
            public AnimeExplosion puff;
            [Range(0, 24)] public int chips;
            public Vector2 chipSpeed = new Vector2(3, 6);
            public Vector2 chipSize = new Vector2(0.06f, 0.14f);
            [Tooltip("Holds a second: 12 = on 2s, 8 = on 3s.")]
            [Range(1, 24)] public float rate = 12;
            [Range(1, 24)] public int chipHolds = 8;
            [Range(0, 30)] public float gravity = 16f;
            public Color chipColour = new Color(0.42f, 0.36f, 0.3f);
        }

        private struct Chip
        {
            public Vector3 velocity;
            public Vector3 axis;
            public float size;
        }

        [Tooltip("A Crab/VFXGeneric material, opaque, for the chips.")]
        [SerializeField] private Material chipMaterial;
        [Tooltip("The chip shape. Empty = a small octahedron.")]
        [SerializeField] private Mesh chipMesh;
        [SerializeField] private Take[] takes = { new Take() };

        private readonly Chip[] chips = new Chip[24];
        private MaterialPropertyBlock block;
        private Take playing;
        private Vector3 origin;
        private float age;

        public override int TakeCount => takes.Length;
        public override string TakeName(int take) => takes[Wrap(take, takes.Length)].name;

        // For the bay builder.
        public void SetTakes(Take[] value) => takes = value;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            if (chipMesh == null) chipMesh = AnimeQuad.Chip;
        }

        public override void Play(AnimeHit hit, int take)
        {
            playing = takes[Wrap(take, takes.Length)];
            origin = hit.ground;
            age = 0f;
            if (playing.puff != null) playing.puff.Burst(hit.ground);

            block.SetColor(BrightId, playing.chipColour * 1.25f);
            block.SetColor(MidId, playing.chipColour);
            block.SetColor(DarkId, playing.chipColour * 0.6f);
            for (int i = 0; i < playing.chips; i++)
                chips[i] = Kick(hit.direction);
        }

        private void Update()
        {
            if (playing == null || chipMaterial == null) return;

            age += Time.deltaTime;
            float hold = StepTime.Beats(age, playing.rate);
            if (hold >= playing.chipHolds)
            {
                playing = null;
                return;
            }

            float t = StepTime.Hold(age, playing.rate);
            for (int i = 0; i < playing.chips; i++)
                DrawChip(chips[i], t, hold);
        }

        private void DrawChip(Chip chip, float t, float hold)
        {
            Vector3 position = origin + chip.velocity * t + Vector3.down * (0.5f * playing.gravity * t * t);
            position.y = Mathf.Max(position.y, origin.y + chip.size * 0.5f);
            Quaternion turn = Quaternion.AngleAxis(hold * 90f, chip.axis);
            var parameters = new RenderParams(chipMaterial) { matProps = block };
            Graphics.RenderMesh(parameters, chipMesh, 0, Matrix4x4.TRS(position, turn, Vector3.one * chip.size));
        }

        private Chip Kick(Vector3 direction)
        {
            Vector2 flat = UnityEngine.Random.insideUnitCircle.normalized;
            Vector3 away = new Vector3(flat.x, 0f, flat.y) + Vector3.ProjectOnPlane(direction, Vector3.up).normalized * 0.5f;
            Vector3 velocity = (away.normalized + Vector3.up * UnityEngine.Random.Range(0.8f, 1.6f)).normalized;
            return new Chip
            {
                velocity = velocity * UnityEngine.Random.Range(playing.chipSpeed.x, playing.chipSpeed.y),
                axis = UnityEngine.Random.onUnitSphere,
                size = UnityEngine.Random.Range(playing.chipSize.x, playing.chipSize.y)
            };
        }
    }
}
