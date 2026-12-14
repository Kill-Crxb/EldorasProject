using UnityEngine;
using UnityEngine.Rendering;

// An anime smoke cloud: a SmokeRig's puffs drawn one of four ways, for the Smoke Bay to compare.
//
//   Spheres       (A) Every puff an instanced sphere mesh (Crab/SmokeSphere). Where puffs cut into each other the
//                 meshes blend into a rounded join (the profile's Merge); elsewhere they stay clean spheres.
//                 Spinning noise bumps the surface and the main light cuts it into flat tones. Takes edge lines.
//   SpheresInFog  (B) A's spheres, plus a soft fog cloud around them: the same puffs blown up, splatted into a
//                 density grid and marched in a box (Crab/SmokeFog), cut into flat opacity bands.
//   Projected     (C) The fire's take E: the puffs summed along each view ray on one camera-facing card
//                 (Crab/SmokeProjected), merging into one blobby surface, toned from its blended normal.
//   Raymarched    (D) Real 3D: the puffs splatted into the grid (the fire's FireVolume.compute) and marched to a
//                 surface (Crab/SmokeRaymarch), toned from the grid's slope.
//
// The rig is stepped on a StepClock at the profile's timesheet rate, and the shaders' noise reads the same held time.
//
// Presentation only, on render time.

namespace CrabSystem
{
    public class AnimeSmoke : MonoBehaviour
    {
        public enum Style { Spheres, SpheresInFog, Projected, Raymarched }

        private const int SplatGroup = 4;
        private const float MinBox = 0.5f;
        private static readonly int PuffsId = Shader.PropertyToID("_Puffs");
        private static readonly int PuffSpinsId = Shader.PropertyToID("_PuffSpins");
        private static readonly int PuffFadesId = Shader.PropertyToID("_PuffFades");
        private static readonly int PuffDissolvesId = Shader.PropertyToID("_PuffDissolves");
        private static readonly int PuffSweepsId = Shader.PropertyToID("_PuffSweeps");
        private static readonly int PuffCountId = Shader.PropertyToID("_PuffCount");
        private static readonly int FadeId = Shader.PropertyToID("_SmokeFade");
        private static readonly int SmokeBoundsId = Shader.PropertyToID("_SmokeBounds");
        private static readonly int DensityId = Shader.PropertyToID("_Density");
        private static readonly int BoundsMinId = Shader.PropertyToID("_BoundsMin");
        private static readonly int BoundsMaxId = Shader.PropertyToID("_BoundsMax");
        private static readonly int BoundsSizeId = Shader.PropertyToID("_BoundsSize");
        private static readonly int ResolutionId = Shader.PropertyToID("_Resolution");
        private static readonly int VfxClockId = Shader.PropertyToID("_VfxClock");

        [SerializeField] private SmokeProfile profile;
        [SerializeField] private Style style;
        [Tooltip("SpheresInFog: a child cube with a Crab/SmokeFog material. Projected: a child quad with Crab/SmokeProjected. Raymarched: a child cube with Crab/SmokeRaymarch.")]
        [SerializeField] private MeshRenderer surface;
        [Tooltip("SpheresInFog and Raymarched: the fire's FireVolume.compute.")]
        [SerializeField] private ComputeShader splat;
        [Tooltip("The mesh drawn per puff, 1 m across. Empty = SmokeMesh's smooth sphere.")]
        [SerializeField] private Mesh sphereMesh;
        [Tooltip("Crab/SmokeSphere.")]
        [SerializeField] private Shader sphereShader;

        private readonly Vector4[] spheres = new Vector4[SmokeRig.MaxPuffs];
        private readonly Vector4[] spins = new Vector4[SmokeRig.MaxPuffs];
        private readonly float[] fades = new float[SmokeRig.MaxPuffs];
        private readonly float[] dissolves = new float[SmokeRig.MaxPuffs];
        private readonly float[] sweeps = new float[SmokeRig.MaxPuffs];
        private readonly Matrix4x4[] matrices = new Matrix4x4[SmokeRig.MaxPuffs];
        private readonly Vector4[] blobs = new Vector4[FlameShader.BlobSlots];
        private readonly Vector4[] axes = new Vector4[FlameShader.BlobSlots];
        private readonly StepClock clock = new StepClock();
        private MaterialPropertyBlock block;
        private Material sphereMaterial;
        private SmokeRig rig;
        private RenderTexture grid;
        private int splatKernel;
        private bool dirty;

        private void OnEnable()
        {
            if (profile == null)
            {
                Debug.LogError("[AnimeSmoke] No SmokeProfile set.", this);
                enabled = false;
                return;
            }

            for (int i = 0; i < axes.Length; i++)
                axes[i] = new Vector4(0, 0, 0, 1);

            if (sphereMesh == null) sphereMesh = SmokeMesh.Sphere();
            block = new MaterialPropertyBlock();
            sphereMaterial = new Material(sphereShader) { enableInstancing = true, hideFlags = HideFlags.DontSave };
            profile.Changed += OnProfileChanged;
            rig = new SmokeRig(profile, (uint)GetHashCode());
            if (profile.burstInterval <= 0) rig.Burst(transform.position);
            Apply();
        }

        private void OnDisable()
        {
            if (profile != null) profile.Changed -= OnProfileChanged;
            if (grid != null) grid.Release();
            if (sphereMaterial != null) Destroy(sphereMaterial);
        }

        private void Update()
        {
            if (dirty) Apply();

            float step = clock.Advance(Time.deltaTime, profile.timing.Rate(rig.Life));
            rig.Step(step, transform.position);
            int count = rig.Write(spheres, spins, matrices, fades);
            if (surface != null) surface.enabled = count > 0;
            if (count == 0) return;

            // Every take reads the puff list: the spheres merge with it, the card sums it.
            block.SetVectorArray(PuffsId, spheres);
            block.SetVectorArray(PuffSpinsId, spins);
            block.SetFloatArray(PuffFadesId, fades);
            if (profile.animeDissolve)
            {
                rig.WriteAnime(count, fades, dissolves, sweeps);
                block.SetFloatArray(PuffDissolvesId, dissolves);
                block.SetFloatArray(PuffSweepsId, sweeps);
            }
            block.SetFloat(PuffCountId, count);
            block.SetFloat(FadeId, rig.Fade);
            block.SetVector(VfxClockId, new Vector4(clock.Time, profile.timing.On ? 1f : 0f, 0, 0));

            float inflate = style == Style.SpheresInFog ? profile.fogInflate : 1f;
            Bounds bounds = GatherBounds(count, inflate);
            if (style == Style.Spheres || style == Style.SpheresInFog) DrawSpheres(count, bounds);
            if (style == Style.SpheresInFog || style == Style.Raymarched) DrawVolume(count, bounds, inflate);
            if (style == Style.Projected) DrawCard(count, bounds);
        }

        private void OnProfileChanged() => dirty = true;

        private void Apply()
        {
            dirty = false;
            profile.Write(block);
        }

        // The box around every puff, with room for the noise to push surfaces out.
        private Bounds GatherBounds(int count, float inflate)
        {
            var bounds = new Bounds((Vector3)spheres[0], Vector3.zero);
            float margin = inflate * (1f + profile.noiseAmount + profile.morphAmount + profile.morphStretch) * 2f;
            float blend = profile.merge * 2f;
            for (int i = 0; i < count; i++)
                bounds.Encapsulate(new Bounds(spheres[i], Vector3.one * (spheres[i].w * margin + blend)));

            bounds.Expand(MinBox);
            return bounds;
        }

        private void DrawSpheres(int count, Bounds bounds)
        {
            var parameters = new RenderParams(sphereMaterial)
            {
                matProps = block,
                worldBounds = bounds,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false
            };
            Graphics.RenderMeshInstanced(parameters, sphereMesh, 0, matrices, count);
        }

        // The card is placed by the shader; the transform only keeps culling honest.
        private void DrawCard(int count, Bounds bounds)
        {
            float radius = bounds.extents.magnitude;
            block.SetVector(SmokeBoundsId, new Vector4(bounds.center.x, bounds.center.y, bounds.center.z, radius));
            surface.SetPropertyBlock(block);
            surface.transform.SetPositionAndRotation(bounds.center, Quaternion.identity);
            surface.transform.localScale = Vector3.one * radius * 2f;
        }

        // The grid is axis-aligned in world space, so the box is too.
        private void DrawVolume(int count, Bounds bounds, float inflate)
        {
            // A dissolving chain link's fog shrinks away with it; with the anime dissolve, every dissolving puff's does.
            bool anime = profile.animeDissolve;
            for (int i = 0; i < count; i++)
            {
                float keep = anime ? 1f - dissolves[i] : fades[i];
                blobs[i] = new Vector4(spheres[i].x, spheres[i].y, spheres[i].z, spheres[i].w * inflate * keep);
            }

            EnsureGrid();
            splat.SetVectorArray(FlameShader.Blobs, blobs);
            splat.SetVectorArray(FlameShader.BlobAxes, axes);
            splat.SetFloat(FlameShader.BlobCount, count);
            splat.SetVector(BoundsMinId, bounds.min);
            splat.SetVector(BoundsSizeId, bounds.size);
            splat.SetFloat(ResolutionId, grid.width);
            splat.SetTexture(splatKernel, DensityId, grid);
            int groups = Mathf.CeilToInt(grid.width / (float)SplatGroup);
            splat.Dispatch(splatKernel, groups, groups, groups);

            block.SetTexture(DensityId, grid);
            block.SetVector(BoundsMinId, bounds.min);
            block.SetVector(BoundsMaxId, bounds.max);
            surface.SetPropertyBlock(block);
            surface.transform.SetPositionAndRotation(bounds.center, Quaternion.identity);
            surface.transform.localScale = bounds.size;
        }

        private void EnsureGrid()
        {
            int resolution = profile.voxelResolution;
            if (grid != null && grid.width == resolution && grid.IsCreated()) return;
            if (grid != null) grid.Release();

            grid = new RenderTexture(resolution, resolution, 0, RenderTextureFormat.RHalf)
            {
                dimension = TextureDimension.Tex3D,
                volumeDepth = resolution,
                enableRandomWrite = true,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            grid.Create();
            splatKernel = splat.FindKernel("Splat");
        }
    }
}
