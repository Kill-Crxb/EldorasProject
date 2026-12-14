using UnityEngine;

// A jagged lightning line between two points, redrawn on held beats (default on 2s) so it snaps between shapes the way
// drawn anime lightning does, never wriggles. The first drawings are fat and white-hot, then it thins and flickers out;
// a few branches fork off the main line. Turned on and off by its ElementFX cue (the GameObject is enabled while the
// strike is live), so it restarts every time it's shown.

namespace CrabSystem
{
    [RequireComponent(typeof(LineRenderer))]
    public class ElementBolt : MonoBehaviour
    {
        public Vector3 from;
        public Vector3 to = Vector3.forward * 5f;
        [Min(2)] public int segments = 14;
        [Tooltip("Sideways kink as a share of the bolt's length.")]
        public float jag = 0.08f;
        public float width = 0.35f;
        [Tooltip("Seconds the strike lasts.")]
        public float life = 0.4f;
        public float redrawRate = 12f;
        [Range(0, 6)] public int branches = 3;
        [Tooltip("Drawings shown out of every 4 after the first two (flicker).")]
        [Range(1, 4)] public int flickerOn = 3;

        private LineRenderer line;
        private LineRenderer[] forks;
        private float age;
        private int drawn = -1;
        private int seed;

        private void Awake()
        {
            line = GetComponent<LineRenderer>();
            seed = Random.Range(0, 100000);
            line.useWorldSpace = false;
            forks = new LineRenderer[branches];
            for (int i = 0; i < branches; i++)
            {
                var fork = new GameObject("Fork" + i).AddComponent<LineRenderer>();
                fork.transform.SetParent(transform, false);
                fork.useWorldSpace = false;
                fork.sharedMaterial = line.sharedMaterial;
                fork.textureMode = line.textureMode;
                fork.alignment = line.alignment;
                fork.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                forks[i] = fork;
            }
        }

        private void OnEnable()
        {
            age = 0f;
            drawn = -1;
        }

        private void Update()
        {
            age += Time.deltaTime;
            int drawing = Mathf.FloorToInt(age * redrawRate);
            if (drawing == drawn) return;
            drawn = drawing;

            float u = Mathf.Clamp01(age / Mathf.Max(life, 0.01f));
            bool shown = u < 1f && (drawing < 2 || drawing % 4 < flickerOn);
            line.enabled = shown;
            foreach (LineRenderer fork in forks) fork.enabled = shown;
            if (!shown) return;

            float thickness = width * (drawing < 2 ? 1.6f : Mathf.Lerp(1f, 0.35f, u));
            Vector3[] points = Jagged(from, to, segments, jag, drawing * 7919 + seed);
            Draw(line, points, thickness);

            var random = new System.Random(drawing * 104729 + seed);
            for (int i = 0; i < forks.Length; i++)
            {
                Vector3 start = points[1 + random.Next(points.Length - 2)];
                Vector3 off = (to - from).magnitude * 0.25f * new Vector3((float)random.NextDouble() - 0.5f,
                    (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 2f;
                Vector3 end = start + (to - from).normalized * (to - from).magnitude * 0.18f + off;
                Draw(forks[i], Jagged(start, end, Mathf.Max(3, segments / 3), jag * 1.5f, drawing * 31 + i), thickness * 0.45f);
            }
        }

        private static void Draw(LineRenderer target, Vector3[] points, float thickness)
        {
            target.positionCount = points.Length;
            target.SetPositions(points);
            target.widthMultiplier = thickness;
        }

        // Midpoints pushed sideways at random, more in the middle than at the ends, so both ends stay pinned.
        private static Vector3[] Jagged(Vector3 a, Vector3 b, int count, float jag, int seed)
        {
            var random = new System.Random(seed);
            var points = new Vector3[count + 1];
            Vector3 dir = b - a;
            float length = dir.magnitude;
            Vector3 forward = dir / Mathf.Max(length, 1e-4f);
            Vector3 side = Vector3.Cross(forward, Mathf.Abs(forward.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(side, forward);
            for (int i = 0; i <= count; i++)
            {
                float u = (float)i / count;
                float pin = Mathf.Sin(u * Mathf.PI);
                float x = ((float)random.NextDouble() - 0.5f) * 2f * jag * length * pin;
                float y = ((float)random.NextDouble() - 0.5f) * 2f * jag * length * pin;
                points[i] = a + dir * u + side * x + up * y;
            }
            return points;
        }
    }
}
