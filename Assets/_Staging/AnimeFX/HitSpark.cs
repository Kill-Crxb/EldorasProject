using System;
using UnityEngine;

// Stylised hit sparks, the skill's light-hit recipe (§7): an impulse that starts at its peak. A star at full size and
// the brightest value of the effect on 1s for one or two drawings (the second smaller: wide spacing), then a ring
// thrown out fast on 2s and eaten by the noise dissolve, and flat shards on ballistic arcs on 2s, cut, not faded.
// Cards from the VFX Generics toon textures drawn with Crab/VFXGeneric (three flat tones, hard edge).
//
// A world effect: everyone sees it.

namespace CrabSystem
{
    public class HitSpark : AnimeEffect
    {
        private const float OnOnes = 24f;
        private const float OnTwos = 12f;
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int BrightId = Shader.PropertyToID("_ColorBright");
        private static readonly int MidId = Shader.PropertyToID("_ColorMid");
        private static readonly int DarkId = Shader.PropertyToID("_ColorDark");
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

        [Serializable]
        public class Take
        {
            public string name = "Burst";
            [Header("Star (on 1s)")]
            public Texture2D star;
            [Range(0, 6)] public int starDrawings = 2;
            [Range(0.1f, 5)] public float starSize = 1.6f;
            [Tooltip("Lay the star along the swing instead of a random roll (for crescents and slashes).")]
            public bool starAlong;
            [Header("Ring (on 2s, from the second drawing)")]
            public Texture2D ring;
            [Range(0, 8)] public int ringHolds = 4;
            [Range(0.1f, 6)] public float ringSize = 2.2f;
            [Header("Shards (on 2s)")]
            public Texture2D shard;
            [Range(0, 16)] public int shards = 5;
            public Vector2 shardSpeed = new Vector2(5, 9);
            [Tooltip("How much the shards follow the swing (0 = all round, 1 = a cone along it).")]
            [Range(0, 1)] public float shardAlong = 0.4f;
            [Range(1, 12)] public int shardHolds = 4;
            public Vector2 shardSize = new Vector2(0.6f, 0.12f);
            [Range(0, 30)] public float gravity = 14f;
            [Header("Tones")]
            [ColorUsage(false, true)] public Color bright = new Color(3f, 2.6f, 1.4f);
            [ColorUsage(false, true)] public Color mid = new Color(1.6f, 0.9f, 0.2f);
            [ColorUsage(false, true)] public Color dark = new Color(0.7f, 0.25f, 0.05f);
        }

        private struct Shard
        {
            public Vector3 from;
            public Vector3 velocity;
        }

        [Tooltip("A Crab/VFXGeneric material, alpha blended. Its noise texture eats the ring.")]
        [SerializeField] private Material material;
        [SerializeField] private Take[] takes = { new Take() };

        private readonly Shard[] flying = new Shard[16];
        private MaterialPropertyBlock starBlock;
        private MaterialPropertyBlock ringBlock;
        private MaterialPropertyBlock shardBlock;
        private Take playing;
        private AnimeHit hit;
        private float age;
        private float roll;

        public override int TakeCount => takes.Length;
        public override string TakeName(int take) => takes[Wrap(take, takes.Length)].name;

        // For the bay builder.
        public void SetTakes(Take[] value) => takes = value;

        private void Awake()
        {
            starBlock = new MaterialPropertyBlock();
            ringBlock = new MaterialPropertyBlock();
            shardBlock = new MaterialPropertyBlock();
        }

        public override void Play(AnimeHit hit, int take)
        {
            if (material == null) return;

            playing = takes[Wrap(take, takes.Length)];
            this.hit = hit;
            age = 0f;
            roll = playing.starAlong ? AnimeQuad.RollAlong(hit.direction) : UnityEngine.Random.Range(0f, 360f);
            Fill(starBlock, playing.star);
            Fill(ringBlock, playing.ring);
            Fill(shardBlock, playing.shard);
            for (int i = 0; i < playing.shards; i++)
                flying[i] = Throw(hit);
        }

        private void Update()
        {
            if (playing == null) return;

            age += Time.deltaTime;
            bool star = DrawStar();
            bool ring = DrawRing();
            bool shards = DrawShards();
            if (!star && !ring && !shards) playing = null;
        }

        private bool DrawStar()
        {
            float drawing = StepTime.Beats(age, OnOnes);
            if (playing.star == null || drawing >= playing.starDrawings) return false;

            float size = playing.starSize * (1f - 0.25f * Mathf.Min(drawing, 1f));
            float turn = roll + (playing.starAlong ? 0f : drawing * 23f);
            Draw(AnimeQuad.Facing(hit.point, size, turn), starBlock);
            return true;
        }

        private bool DrawRing()
        {
            float since = age - 1f / OnOnes;
            float hold = StepTime.Beats(since, OnTwos);
            if (playing.ring == null || since < 0f || hold >= playing.ringHolds) return false;

            float share = (hold + 1f) / playing.ringHolds;
            float size = playing.ringSize * (1f - (1f - share) * (1f - share));
            ringBlock.SetFloat(DissolveId, hold / playing.ringHolds);
            Draw(AnimeQuad.Facing(hit.point, size, roll), ringBlock);
            return true;
        }

        private bool DrawShards()
        {
            float hold = StepTime.Beats(age, OnTwos);
            if (playing.shard == null || playing.shards == 0 || hold >= playing.shardHolds) return false;

            float t = StepTime.Hold(age, OnTwos);
            for (int i = 0; i < playing.shards; i++)
                DrawShard(flying[i], t);
            return true;
        }

        private void DrawShard(Shard shard, float t)
        {
            Vector3 velocity = shard.velocity + Vector3.down * (playing.gravity * t);
            Vector3 position = shard.from + shard.velocity * t + Vector3.down * (0.5f * playing.gravity * t * t);
            Draw(AnimeQuad.Along(position, velocity, playing.shardSize.x, playing.shardSize.y), shardBlock);
        }

        private Shard Throw(AnimeHit from)
        {
            Vector3 cone = from.direction.normalized * playing.shardAlong + UnityEngine.Random.onUnitSphere * (1f - playing.shardAlong * 0.7f);
            cone.y = Mathf.Abs(cone.y) * 0.8f + 0.2f;
            float speed = UnityEngine.Random.Range(playing.shardSpeed.x, playing.shardSpeed.y);
            return new Shard { from = from.point, velocity = cone.normalized * speed };
        }

        private void Fill(MaterialPropertyBlock block, Texture2D texture)
        {
            block.Clear();
            if (texture != null) block.SetTexture(MainTexId, texture);
            block.SetColor(BrightId, playing.bright);
            block.SetColor(MidId, playing.mid);
            block.SetColor(DarkId, playing.dark);
            block.SetFloat(DissolveId, 0f);
        }

        private void Draw(Matrix4x4 matrix, MaterialPropertyBlock block)
        {
            var parameters = new RenderParams(material)
            {
                matProps = block,
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false
            };
            Graphics.RenderMesh(parameters, AnimeQuad.Mesh, 0, matrix);
        }
    }
}
