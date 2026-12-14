using UnityEngine;
using UnityEngine.Rendering;

// An anime explosion: an ExplosionRig's puffs drawn as instanced spheres (Crab/ExplosionSphere), merged at their
// joins like the smoke's take A. Explodes when enabled (or when Burst is called), then again every profile interval.
// The rig is stepped on a StepClock at the profile's timesheet rate for where the explosion is in its life, and the
// shader's noise reads the same held time.
//
// Presentation only, on render time.

namespace CrabSystem
{
    public class AnimeExplosion : MonoBehaviour
    {
        private const float MinBox = 0.5f;
        private static readonly int PuffsId = Shader.PropertyToID("_Puffs");
        private static readonly int PuffSpinsId = Shader.PropertyToID("_PuffSpins");
        private static readonly int PuffCountId = Shader.PropertyToID("_PuffCount");
        private static readonly int PuffLooksId = Shader.PropertyToID("_PuffLooks");
        private static readonly int VfxClockId = Shader.PropertyToID("_VfxClock");

        [SerializeField] private ExplosionProfile profile;
        [Tooltip("The mesh drawn per puff, 1 m across. Empty = SmokeMesh's smooth sphere.")]
        [SerializeField] private Mesh sphereMesh;
        [Tooltip("Crab/ExplosionSphere.")]
        [SerializeField] private Shader sphereShader;
        [Tooltip("Off for a one-shot that something else fires with Burst (AnimeFX dust puffs).")]
        [SerializeField] private bool burstOnEnable = true;

        private readonly Vector4[] spheres = new Vector4[ExplosionRig.MaxPuffs];
        private readonly Vector4[] spins = new Vector4[ExplosionRig.MaxPuffs];
        private readonly Vector4[] looks = new Vector4[ExplosionRig.MaxPuffs];
        private readonly Matrix4x4[] matrices = new Matrix4x4[ExplosionRig.MaxPuffs];
        private readonly StepClock clock = new StepClock();
        private MaterialPropertyBlock block;
        private Material sphereMaterial;
        private ExplosionRig rig;
        private bool dirty;

        private void OnEnable()
        {
            if (profile == null)
            {
                Debug.LogError("[AnimeExplosion] No ExplosionProfile set.", this);
                enabled = false;
                return;
            }

            if (sphereMesh == null) sphereMesh = SmokeMesh.Sphere();
            block = new MaterialPropertyBlock();
            sphereMaterial = new Material(sphereShader) { enableInstancing = true, hideFlags = HideFlags.DontSave };
            profile.Changed += OnProfileChanged;
            rig = new ExplosionRig(profile, (uint)GetHashCode());
            if (burstOnEnable) rig.Burst(transform.position);
            Apply();
        }

        // Moves here and explodes now, starting the timesheet over.
        public void Burst(Vector3 at)
        {
            if (rig == null) return;

            transform.position = at;
            clock.Reset();
            rig.Burst(at);
        }

        private void OnDisable()
        {
            if (profile != null) profile.Changed -= OnProfileChanged;
            if (sphereMaterial != null) Destroy(sphereMaterial);
        }

        private void Update()
        {
            if (dirty) Apply();

            float step = clock.Advance(Time.deltaTime, profile.timing.Rate(rig.Life));
            rig.Step(step, transform.position);
            int count = rig.Write(spheres, spins, matrices, looks);
            if (count == 0) return;

            block.SetVectorArray(PuffsId, spheres);
            block.SetVectorArray(PuffSpinsId, spins);
            block.SetVectorArray(PuffLooksId, looks);
            block.SetFloat(PuffCountId, count);
            block.SetVector(VfxClockId, new Vector4(clock.Time, profile.timing.On ? 1f : 0f, 0, 0));

            var parameters = new RenderParams(sphereMaterial)
            {
                matProps = block,
                worldBounds = GatherBounds(count),
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false
            };
            Graphics.RenderMeshInstanced(parameters, sphereMesh, 0, matrices, count);
        }

        private void OnProfileChanged() => dirty = true;

        private void Apply()
        {
            dirty = false;
            profile.Write(block);
        }

        private Bounds GatherBounds(int count)
        {
            var bounds = new Bounds((Vector3)spheres[0], Vector3.zero);
            float margin = (1f + profile.noiseAmount) * 2f;
            float blend = profile.merge * 2f;
            for (int i = 0; i < count; i++)
                bounds.Encapsulate(new Bounds(spheres[i], Vector3.one * (spheres[i].w * margin + blend)));

            bounds.Expand(MinBox);
            return bounds;
        }
    }
}
