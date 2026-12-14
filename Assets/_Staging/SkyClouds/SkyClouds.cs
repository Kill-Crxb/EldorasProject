using UnityEngine;
using UnityEngine.Rendering;

// Sky clouds made of the anime smoke's spheres (Crab/SmokeSphere): a field of big puffy clouds drifting along a flat
// plane over the camera. One per scene (Current); SkyCloudPads swap its take, and it keeps the last one.
//
// Kept cheap on purpose: no fog shell and no packing sim. A cloud's spheres are laid out once in a random weighted
// configuration and then only wobble, breathe and turn on closed-form sines of time, so each frame is a few matrices
// per cloud and one instanced draw (with the smoke's merged joins between its own spheres). A cloud blown past the
// field's edge dissolves out (the smoke's anime dissolve, sphere by sphere) and comes back dissolving in upwind; a new
// take dissolves every cloud out, then the new ones in.
//
// Presentation only, on render time.

namespace CrabSystem
{
    public class SkyClouds : MonoBehaviour
    {
        private const int MaxSpheres = SmokeRig.MaxPuffs;
        private const int MaxBodies = 6;
        private const float TwoPi = Mathf.PI * 2f;

        private static readonly int PuffsId = Shader.PropertyToID("_Puffs");
        private static readonly int PuffSpinsId = Shader.PropertyToID("_PuffSpins");
        private static readonly int PuffFadesId = Shader.PropertyToID("_PuffFades");
        private static readonly int PuffDissolvesId = Shader.PropertyToID("_PuffDissolves");
        private static readonly int PuffSweepsId = Shader.PropertyToID("_PuffSweeps");
        private static readonly int PuffCountId = Shader.PropertyToID("_PuffCount");
        private static readonly int FadeId = Shader.PropertyToID("_SmokeFade");
        private static readonly int ShapeId = Shader.PropertyToID("_SmokeShape");

        public static SkyClouds Current { get; private set; }

        private enum Phase { In, Live, Out, Dead }

        private class Cloud
        {
            public Vector3 centre;
            public int count;
            public readonly Vector3[] offsets = new Vector3[MaxSpheres];
            public readonly float[] radii = new float[MaxSpheres];
            public readonly Vector3[] wobbleAxes = new Vector3[MaxSpheres];
            public readonly Vector3[] spinAxes = new Vector3[MaxSpheres];
            public readonly float[] spins = new float[MaxSpheres];
            public readonly float[] phases = new float[MaxSpheres];
            public readonly float[] lags = new float[MaxSpheres];
            public Phase phase = Phase.Dead;
            public float dissolve = 1f;

            public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            public readonly Vector4[] spheres = new Vector4[MaxSpheres];
            public readonly Vector4[] turns = new Vector4[MaxSpheres];
            public readonly float[] fades = new float[MaxSpheres];
            public readonly float[] dissolves = new float[MaxSpheres];
            public readonly float[] sweeps = new float[MaxSpheres];
            public readonly Matrix4x4[] matrices = new Matrix4x4[MaxSpheres];
        }

        [Tooltip("The take in the sky when play starts. Empty = clear until a pad is stepped on.")]
        [SerializeField] private SkyCloudProfile take;
        [Tooltip("Crab/SmokeSphere.")]
        [SerializeField] private Shader sphereShader;

        private readonly Cloud[] clouds = new Cloud[48];
        private readonly Vector3[] bodyAt = new Vector3[MaxBodies];
        private readonly float[] bodyRadius = new float[MaxBodies];
        private SkyCloudProfile pending;
        private bool swapping;
        private Material material;
        private Mesh mesh;
        private uint seed;

        // Swaps the sky to a take (null = clear): every cloud dissolves out first, then the new ones come in.
        public void Use(SkyCloudProfile next)
        {
            if (next == take && !swapping) return;
            pending = next;
            swapping = true;
            for (int i = 0; i < clouds.Length; i++)
                if (clouds[i].phase != Phase.Dead) clouds[i].phase = Phase.Out;
        }

        void OnEnable()
        {
            if (Current != null && Current != this) Debug.LogError("[SkyClouds] More than one in the scene; the newest wins.", this);
            Current = this;
            if (sphereShader == null) sphereShader = Shader.Find("Crab/SmokeSphere");
            material = new Material(sphereShader) { enableInstancing = true, hideFlags = HideFlags.DontSave };
            seed = (uint)GetHashCode();
            for (int i = 0; i < clouds.Length; i++)
                clouds[i] = new Cloud();
            Begin(take, true);
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
            if (material != null) Destroy(material);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector3 anchor = Anchor();
            bool anyAlive = false;
            for (int i = 0; i < clouds.Length; i++)
            {
                Cloud cloud = clouds[i];
                if (cloud.phase == Phase.Dead && !swapping && take != null && i < take.clouds) Spawn(cloud, anchor, false);
                if (cloud.phase == Phase.Dead) continue;

                anyAlive = true;
                Step(cloud, anchor, dt);
                Draw(cloud);
            }

            if (swapping && !anyAlive) Begin(pending, false);
        }

        private Vector3 Anchor()
        {
            Camera camera = Camera.main;
            return camera != null ? camera.transform.position : transform.position;
        }

        // A new take: its clouds scattered over the whole field, dissolving in.
        private void Begin(SkyCloudProfile next, bool first)
        {
            take = next;
            swapping = false;
            if (take == null) return;
            if (take.look == null)
            {
                Debug.LogError($"[SkyClouds] {take.name} has no look (SmokeProfile).", take);
                take = null;
                return;
            }

            mesh = SmokeMesh.Sphere(take.meshSplits);
            Vector3 anchor = Anchor();
            int count = Mathf.Min(take.clouds, clouds.Length);
            for (int i = 0; i < count; i++)
                Spawn(clouds[i], anchor, true);
        }

        private void Step(Cloud cloud, Vector3 anchor, float dt)
        {
            Vector3 wind = new Vector3(take.wind.x, 0, take.wind.z);
            cloud.centre += wind * dt;

            Vector3 away = cloud.centre - anchor;
            away.y = 0;
            bool outside = away.sqrMagnitude > take.fieldRadius * take.fieldRadius;
            if (cloud.phase == Phase.Live && outside && Vector3.Dot(away, wind) >= 0) cloud.phase = Phase.Out;

            float rate = dt / Mathf.Max(take.dissolveTime, 1e-3f);
            if (cloud.phase == Phase.In) cloud.dissolve -= rate;
            if (cloud.phase == Phase.Out) cloud.dissolve += rate;
            if (cloud.phase == Phase.In && cloud.dissolve <= 0)
            {
                cloud.dissolve = 0;
                cloud.phase = Phase.Live;
            }

            if (cloud.phase == Phase.Out && cloud.dissolve >= 1)
            {
                cloud.dissolve = 1;
                cloud.phase = Phase.Dead;
            }
        }

        // Closed-form motion, so nothing builds up: each sphere wobbles round its place and breathes on its own phase.
        private void Draw(Cloud cloud)
        {
            if (cloud.phase == Phase.Dead) return;

            float time = Time.time;
            float stagger = take.dissolveStagger;
            float wobbleTurn = time * take.wobbleSpeed * TwoPi;
            var bounds = new Bounds(cloud.centre, Vector3.zero);
            for (int i = 0; i < cloud.count; i++)
            {
                float radius = cloud.radii[i];
                float phase = cloud.phases[i];
                float size = radius * (1f + take.breathe * Mathf.Sin(wobbleTurn * 0.7f + phase * 1.3f));
                Vector3 at = cloud.centre + cloud.offsets[i] + cloud.wobbleAxes[i] * (Mathf.Sin(wobbleTurn + phase) * take.wobble * radius);
                float angle = cloud.spins[i] * time;

                cloud.spheres[i] = new Vector4(at.x, at.y, at.z, size);
                cloud.turns[i] = new Vector4(cloud.spinAxes[i].x, cloud.spinAxes[i].y, cloud.spinAxes[i].z, angle);
                cloud.matrices[i] = Matrix4x4.TRS(at, Quaternion.AngleAxis(angle * Mathf.Rad2Deg, cloud.spinAxes[i]), Vector3.one * size * 2f);
                float dissolve = Mathf.Clamp01((cloud.dissolve - cloud.lags[i] * stagger) / Mathf.Max(1f - stagger, 1e-3f));
                cloud.dissolves[i] = dissolve;
                cloud.fades[i] = 1f - dissolve;
                bounds.Encapsulate(new Bounds(at, Vector3.one * size * 2.4f));
            }

            SmokeProfile look = take.look;
            cloud.block.SetVectorArray(PuffsId, cloud.spheres);
            cloud.block.SetVectorArray(PuffSpinsId, cloud.turns);
            cloud.block.SetFloatArray(PuffFadesId, cloud.fades);
            cloud.block.SetFloatArray(PuffDissolvesId, cloud.dissolves);
            cloud.block.SetFloatArray(PuffSweepsId, cloud.sweeps);
            cloud.block.SetFloat(PuffCountId, cloud.count);
            cloud.block.SetFloat(FadeId, 1f);
            bounds.Expand(look.merge * 2f);

            var parameters = new RenderParams(material)
            {
                matProps = cloud.block,
                worldBounds = bounds,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false
            };
            Graphics.RenderMeshInstanced(parameters, mesh, 0, cloud.matrices, cloud.count);
        }

        // Scattered over the field (a new take) or on the upwind edge (one blown away), laid out fresh, dissolving in.
        private void Spawn(Cloud cloud, Vector3 anchor, bool scatter)
        {
            Vector3 wind = new Vector3(take.wind.x, 0, take.wind.z);
            Vector3 upwind = wind.sqrMagnitude > 1e-6f ? -wind.normalized : Flat(Next() * TwoPi);
            Vector3 across = new Vector3(-upwind.z, 0, upwind.x);
            Vector3 place = scatter
                ? Flat(Next() * TwoPi) * (Mathf.Sqrt(Next()) * take.fieldRadius)
                : upwind * (take.fieldRadius * 0.95f) + across * ((Next() * 2f - 1f) * take.fieldRadius * 0.8f);

            float height = take.altitude + (Next() * 2f - 1f) * take.altitudeSpread;
            cloud.centre = new Vector3(anchor.x + place.x, height, anchor.z + place.z);
            Lay(cloud);
            cloud.dissolve = 1f;
            cloud.phase = Phase.In;
            take.look.Write(cloud.block);
            cloud.block.SetVector(ShapeId, new Vector4(take.look.merge, take.look.noiseShading, 1f - take.fog, 0));
        }

        // One random weighted configuration: the bodies first (on the flat base, sunk by the profile's share), then the
        // satellites stuck on a random body, upper side mostly, never below the base. Turned to a random heading.
        private void Lay(Cloud cloud)
        {
            float body = Mathf.Lerp(take.bodyRadius.x, take.bodyRadius.y, Next());
            int bodies = Bodies(Shape(), body, out int satellites);
            float lift = 1f - 2f * take.sink;
            cloud.count = 0;
            for (int i = 0; i < bodies; i++)
                Add(cloud, bodyAt[i] + Vector3.up * bodyRadius[i] * lift, bodyRadius[i]);

            satellites = Mathf.Min(satellites, MaxSpheres - cloud.count);
            for (int i = 0; i < satellites; i++)
            {
                int host = Mathf.Min((int)(Next() * bodies), bodies - 1);
                float radius = bodyRadius[host] * Mathf.Lerp(take.satelliteSize.x, take.satelliteSize.y, Next());
                Vector3 hostAt = cloud.offsets[host];
                Vector3 direction = Flat(Next() * TwoPi) * Mathf.Lerp(0.4f, 1f, Next()) + Vector3.up * Mathf.Lerp(0.1f, 1f, Next());
                Vector3 at = hostAt + direction.normalized * (bodyRadius[host] + radius * (1f - take.overlap));
                at.y = Mathf.Max(at.y, radius * lift);
                Add(cloud, at, radius);
            }

            Quaternion heading = Quaternion.Euler(0, Next() * 360f, 0);
            for (int i = 0; i < cloud.count; i++)
                cloud.offsets[i] = heading * cloud.offsets[i];
        }

        // Body layout of the picked shape on the base plane (y = 0); returns the body count and the satellites.
        private int Bodies(int shape, float body, out int satellites)
        {
            satellites = Mathf.RoundToInt(Mathf.Lerp(take.satellites.x, take.satellites.y, Next()));
            bodyAt[0] = Vector3.zero;
            bodyRadius[0] = body;
            if (shape == 1)
            {
                int bodies = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(take.bankBodies.x, take.bankBodies.y, Next())), 1, MaxBodies);
                float x = 0;
                for (int i = 0; i < bodies; i++)
                {
                    float middle = bodies > 1 ? Mathf.Abs(i / (bodies - 1f) * 2f - 1f) : 0f;
                    bodyRadius[i] = body * Mathf.Lerp(0.85f, 1f, Next()) * (1f - 0.3f * middle);
                    if (i > 0) x += (bodyRadius[i - 1] + bodyRadius[i]) * (1f - take.overlap * 0.5f);
                    bodyAt[i] = new Vector3(x, 0, (Next() * 2f - 1f) * body * 0.25f);
                }

                for (int i = 0; i < bodies; i++)
                    bodyAt[i].x -= x * 0.5f;
                return bodies;
            }

            if (shape == 2)
            {
                // Sits on the lower body's upper side; Lay adds each body's own lift, so take the top one's back off.
                float lift = 1f - 2f * take.sink;
                bodyRadius[1] = body * Mathf.Lerp(0.6f, 0.8f, Next());
                float up = body * lift + (body + bodyRadius[1]) * (1f - take.overlap) * 0.8f - bodyRadius[1] * lift;
                bodyAt[1] = new Vector3((Next() * 2f - 1f) * body * 0.2f, up, 0);
                return 2;
            }

            if (shape == 3)
            {
                bodyRadius[0] = body * 0.5f;
                satellites = Mathf.Max(1, satellites / 2);
            }

            return 1;
        }

        private int Shape()
        {
            Vector4 weights = take.shapeWeights;
            float total = Mathf.Max(weights.x, 0) + Mathf.Max(weights.y, 0) + Mathf.Max(weights.z, 0) + Mathf.Max(weights.w, 0);
            if (total <= 0) return 0;

            float pick = Next() * total;
            for (int i = 0; i < 3; i++)
            {
                pick -= Mathf.Max(weights[i], 0);
                if (pick < 0) return i;
            }

            return 3;
        }

        private void Add(Cloud cloud, Vector3 at, float radius)
        {
            if (cloud.count >= MaxSpheres) return;

            int i = cloud.count++;
            cloud.offsets[i] = at;
            cloud.radii[i] = radius;
            cloud.wobbleAxes[i] = RandomDirection();
            cloud.spinAxes[i] = RandomDirection();
            cloud.spins[i] = Mathf.Lerp(take.spinSpeed.x, take.spinSpeed.y, Next()) * Mathf.Deg2Rad * (Next() < 0.5f ? -1f : 1f);
            cloud.phases[i] = Next() * TwoPi;
            cloud.lags[i] = Next();
            cloud.sweeps[i] = 0;
        }

        private float Next() => FlameRig.Hash01(seed++ * 747796405u + 2891336453u);

        private static Vector3 Flat(float angle) => new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));

        private Vector3 RandomDirection()
        {
            float z = Next() * 2f - 1f;
            float around = Next() * TwoPi;
            float flat = Mathf.Sqrt(1f - z * z);
            return new Vector3(flat * Mathf.Cos(around), z, flat * Mathf.Sin(around));
        }
    }
}
