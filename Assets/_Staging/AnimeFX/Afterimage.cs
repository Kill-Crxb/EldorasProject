using System;
using UnityEngine;

// Afterimages on a dodge (skill §7, dash / blink): the dodging model's pose is baked into a ghost on each hold of the
// take's rate for as long as the take records, and each ghost holds for a few drawings in one flat colour, stepping
// out through a dither, the newest first in line. A long record on 2s leaves a trail; a short one on 1s leaves the
// "multiples" of a smear, gone in two drawings. Ghosts stay where they were baked: the body moves on smoothly.
//
// A world effect: everyone sees it. The model is hit.attacker; its skinned meshes are baked.

namespace CrabSystem
{
    public class Afterimage : AnimeEffect
    {
        private const int MaxGhosts = 12;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");

        [Serializable]
        public class Take
        {
            public string name = "Trail";
            [Tooltip("Seconds after the dodge starts that new ghosts are baked.")]
            [Range(0.02f, 1)] public float record = 0.35f;
            [Tooltip("New ghosts a second: 24 = on 1s, 12 = on 2s.")]
            [Range(1, 24)] public float spawnRate = 12;
            [Tooltip("Drawings each ghost lives, stepping its dither out.")]
            [Range(1, 12)] public int holds = 3;
            [Tooltip("Ghost drawings a second.")]
            [Range(1, 24)] public float fadeRate = 12;
            [Tooltip("Ghost colours in turn. Empty = the rim colour's darker half.")]
            [ColorUsage(false, true)] public Color[] colours = { new Color(0.25f, 0.85f, 1.2f) };
            [ColorUsage(false, true)] public Color rim = new Color(1.6f, 2f, 2f);
        }

        // One baked mesh per skin, drawn submesh by submesh where the skin stood.
        private class Ghost
        {
            public Mesh[] meshes = new Mesh[0];
            public Matrix4x4[] matrices = new Matrix4x4[0];
            public int used;
            public float born;
            public Color colour;
            public bool alive;
        }

        [Tooltip("A Crab/AnimeGhost material.")]
        [SerializeField] private Material material;
        [SerializeField] private Take[] takes = { new Take() };

        private readonly Ghost[] ghosts = new Ghost[MaxGhosts];
        private MaterialPropertyBlock block;
        private SkinnedMeshRenderer[] skins = new SkinnedMeshRenderer[0];
        private Take playing;
        private float age;
        private int spawned;

        public override int TakeCount => takes.Length;
        public override string TakeName(int take) => takes[Wrap(take, takes.Length)].name;

        // For the bay builder.
        public void SetTakes(Take[] value) => takes = value;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            for (int i = 0; i < MaxGhosts; i++)
                ghosts[i] = new Ghost();
        }

        public override void Play(AnimeHit hit, int take)
        {
            if (hit.attacker == null || material == null) return;

            playing = takes[Wrap(take, takes.Length)];
            skins = hit.attacker.GetComponentsInChildren<SkinnedMeshRenderer>();
            age = 0f;
            spawned = 0;
            Bake();
        }

        private void Update()
        {
            if (playing == null) return;

            float before = age;
            age += Time.deltaTime;
            if (age <= playing.record && StepTime.Ticked(before, age, playing.spawnRate)) Bake();

            int drawn = 0;
            foreach (Ghost ghost in ghosts)
                drawn += Draw(ghost) ? 1 : 0;
            if (drawn == 0 && age > playing.record) playing = null;
        }

        private bool Draw(Ghost ghost)
        {
            if (!ghost.alive) return false;

            float hold = StepTime.Beats(age - ghost.born, playing.fadeRate);
            if (hold >= playing.holds)
            {
                ghost.alive = false;
                return false;
            }

            block.SetColor(ColorId, ghost.colour);
            block.SetColor(RimColorId, playing.rim);
            block.SetFloat(FadeId, 1f - hold / playing.holds);
            var parameters = new RenderParams(material) { matProps = block, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off };
            for (int i = 0; i < ghost.used; i++)
                DrawBaked(parameters, ghost.meshes[i], ghost.matrices[i]);
            return true;
        }

        private static void DrawBaked(RenderParams parameters, Mesh mesh, Matrix4x4 matrix)
        {
            for (int i = 0; i < mesh.subMeshCount; i++)
                Graphics.RenderMesh(parameters, mesh, i, matrix);
        }

        // Fills the oldest ghost with every visible skin, as posed now.
        private void Bake()
        {
            Ghost ghost = Oldest();
            Fit(ghost, skins.Length);
            ghost.used = 0;
            foreach (SkinnedMeshRenderer skin in skins)
                BakeSkin(ghost, skin);

            ghost.born = age;
            ghost.alive = true;
            ghost.colour = Colour(spawned++);
        }

        private static void BakeSkin(Ghost ghost, SkinnedMeshRenderer skin)
        {
            if (skin == null || !skin.enabled || !skin.gameObject.activeInHierarchy || skin.sharedMesh == null) return;

            skin.BakeMesh(ghost.meshes[ghost.used], true);
            ghost.matrices[ghost.used] = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
            ghost.used++;
        }

        private static void Fit(Ghost ghost, int slots)
        {
            if (ghost.meshes.Length >= slots) return;

            int had = ghost.meshes.Length;
            Array.Resize(ref ghost.meshes, slots);
            Array.Resize(ref ghost.matrices, slots);
            for (int i = had; i < slots; i++)
                ghost.meshes[i] = new Mesh { name = "AnimeGhost", hideFlags = HideFlags.DontSave };
        }

        private Ghost Oldest()
        {
            Ghost oldest = ghosts[0];
            foreach (Ghost ghost in ghosts)
                oldest = !ghost.alive ? ghost : (oldest.alive && ghost.born < oldest.born ? ghost : oldest);
            return oldest;
        }

        private Color Colour(int index)
        {
            if (playing.colours == null || playing.colours.Length == 0) return playing.rim * 0.5f;
            return playing.colours[index % playing.colours.Length];
        }

        private void OnDestroy()
        {
            foreach (Ghost ghost in ghosts)
                Release(ghost);
        }

        private static void Release(Ghost ghost)
        {
            if (ghost == null) return;
            foreach (Mesh mesh in ghost.meshes)
                Destroy(mesh);
        }
    }
}
