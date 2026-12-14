using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

// A modelled flame with volume. The rig works in world space: circles are born at this object's position and then
// keep their own, so a fire that moves leaves its older circles behind, blown back by the wind of its travel.
//
//   Projected   (take E) The circles are spheres summed along each view ray on one camera-facing card fitted
//               around them each frame (Crab/ModelledFireVolume), with climbing noise warping the edges. Erasers
//               still cut. Same three tones.
//   Spheres     (take F) Every circle drawn as one solid shape with depth (Crab/FlameSphere), toned by which way
//               its surface faces: core towards you, rim at the edges. Stretched along its travel, tipped like a
//               teardrop, surface pushed about by climbing noise. Erasers are ignored.
//   Raymarched  (take G) Real 3D. The flame ellipsoids are splatted into a 3D density grid on the GPU each frame
//               (FireVolume.compute) and a box fitted to the fire marches the view ray through it
//               (Crab/ModelledFireRaymarch): a true surface from every side, with the same burn noise and tones.
//
// All throw embers, drawn as small core-coloured shapes. With the profile's anime timing the rig is stepped on a
// StepClock (the shape holds for whole beats, the burst on 1s), the head follows a moving fire smoothly between beats,
// and the burn noise and the light flicker read the same held time. Presentation only, on render time.

namespace CrabSystem
{
    public class VolumeFire : MonoBehaviour
    {
        public enum Style { Projected, Spheres, Raymarched }

        private const float WarmStep = 1f / 30f;
        private const float MaxSpeedStretch = 3f;
        private static readonly int BoundsId = Shader.PropertyToID("_Bounds");
        private static readonly int CellSizeId = Shader.PropertyToID("_CellSize");
        private static readonly int WarpId = Shader.PropertyToID("_Warp");
        private static readonly int BurnTexId = Shader.PropertyToID("_BurnTex");
        private static readonly int BurnId = Shader.PropertyToID("_Burn");
        private static readonly int NoiseId = Shader.PropertyToID("_Noise");
        private static readonly int FacingId = Shader.PropertyToID("_Facing");
        private static readonly int CoreId = Shader.PropertyToID("_CoreColor");
        private static readonly int BodyId = Shader.PropertyToID("_BodyColor");
        private static readonly int RimId = Shader.PropertyToID("_RimColor");
        private static readonly int DensityId = Shader.PropertyToID("_Density");
        private static readonly int BoundsMinId = Shader.PropertyToID("_BoundsMin");
        private static readonly int BoundsMaxId = Shader.PropertyToID("_BoundsMax");
        private static readonly int BoundsSizeId = Shader.PropertyToID("_BoundsSize");
        private static readonly int MarchId = Shader.PropertyToID("_March");
        private static readonly int ResolutionId = Shader.PropertyToID("_Resolution");
        private static readonly int EraseStrengthId = Shader.PropertyToID("_EraseStrength");
        private static readonly int VfxClockId = Shader.PropertyToID("_VfxClock");
        private const int SplatGroup = 4;

        // Embers show the core tone all over.
        private static readonly Vector4 AllCore = new Vector4(-1f, -1f, 0f, 0f);

        [SerializeField] private FlameProfile profile;
        [SerializeField] private Style style;
        [Tooltip("Flame height in metres. The profile's distances are in flame heights.")]
        [SerializeField] private float height = 1.5f;
        [Tooltip("Light the surroundings with a flickering point light in the body colour.")]
        [SerializeField] private bool castLight = true;
        [Tooltip("Projected: a child quad with a Crab/ModelledFireVolume material. Raymarched: a child cube with a Crab/ModelledFireRaymarch material.")]
        [FormerlySerializedAs("card")]
        [SerializeField] private MeshRenderer surface;
        [Tooltip("Raymarched: FireVolume.compute.")]
        [SerializeField] private ComputeShader splat;
        [Tooltip("The mesh drawn per circle and ember, 1 m across.")]
        [SerializeField] private Mesh sphereMesh;
        [Tooltip("Crab/FlameSphere.")]
        [SerializeField] private Shader sphereShader;

        private readonly Vector4[] blobs = new Vector4[FlameShader.BlobSlots];
        private readonly Vector4[] motion = new Vector4[FlameShader.BlobSlots];
        private readonly Vector4[] axes = new Vector4[FlameShader.BlobSlots];
        private readonly Vector4[] emberBlobs = new Vector4[FlameRig.MaxEmbers];
        private readonly Matrix4x4[] emberMatrices = new Matrix4x4[FlameRig.MaxEmbers];
        private readonly Matrix4x4[] shapeMatrices = new Matrix4x4[FlameRig.MaxFlames];
        private readonly StepClock clock = new StepClock();
        private MaterialPropertyBlock block;
        private FlameRig rig;
        private Material shapeMaterial;
        private Material emberMaterial;
        private Light glow;
        private RenderTexture grid;
        private int splatKernel;
        private float flickerSeed;
        private bool dirty;
        private Vector3 drawnAt;
        private float sinceBurst = float.MaxValue;

        private void OnEnable()
        {
            if (profile == null)
            {
                Debug.LogError("[VolumeFire] No FlameProfile set.", this);
                enabled = false;
                return;
            }

            block = new MaterialPropertyBlock();
            profile.Changed += OnProfileChanged;
            rig = new FlameRig(profile, (uint)GetHashCode());
            rig.Warm(profile.lifetime, WarmStep, transform.position);
            drawnAt = transform.position;
            CreateMaterials();
            if (castLight && glow == null) CreateLight();
            Apply();
        }

        private void OnDisable()
        {
            if (profile != null) profile.Changed -= OnProfileChanged;
            if (grid != null) grid.Release();
            if (emberMaterial == null) return;
            Destroy(emberMaterial);
            Destroy(shapeMaterial);
        }

        private void Update()
        {
            if (dirty) Apply();

            float rate = sinceBurst < profile.burstHold ? profile.burstFrameRate : profile.frameRate;
            sinceBurst += Time.deltaTime;
            float step = clock.Advance(Time.deltaTime, rate);
            if (step > 0) Tick(step);
            rig.Follow = transform.position - drawnAt;
            block.SetVector(VfxClockId, new Vector4(clock.Time, profile.Stepped ? 1f : 0f, 0, 0));

            int count = rig.WriteWorld(blobs, motion, height);
            if (style == Style.Projected) DrawCard(count);
            if (style == Style.Spheres) DrawShapes(count);
            if (style == Style.Raymarched) DrawVolume(count);
            DrawEmbers();
            Flicker(count);
        }

        // The rig only moves on a beat: a stepped rig with no time to step would read the emitter as standing still.
        private void Tick(float step)
        {
            rig.Step(step, transform.position);
            drawnAt = transform.position;
        }

        // A projectile's death: throw out a burst and stop feeding the flame; it burns out on its own.
        public void Explode()
        {
            sinceBurst = 0f;
            drawnAt = transform.position;
            rig.Burst(transform.position, profile.burstCount, profile.burstSpeed * height);
            rig.Emitting = false;
        }

        // A relaunch is a jump, not travel: nothing follows it until the next beat.
        public void Relight()
        {
            rig.Emitting = true;
            drawnAt = transform.position;
        }

        private void CreateLight()
        {
            glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.type = LightType.Point;
            glow.shadows = LightShadows.None;
            flickerSeed = FlameRig.Hash01((uint)GetHashCode()) * 100f;
        }

        private void ApplyLight()
        {
            if (glow == null) return;
            glow.color = profile.bodyColor;
            glow.range = profile.lightRange * height;
            glow.transform.localPosition = Vector3.up * profile.baseHeight * height;
        }

        // Light sits in the body of the flame and breathes with noise, not a sine, so it never looks timed. It follows
        // how much flame is alive, so a burst flares and a dying fire dims.
        private void Flicker(int count)
        {
            if (glow == null) return;
            float time = profile.Stepped ? clock.Time : Time.time;
            float noise = Mathf.PerlinNoise(flickerSeed, time * profile.lightFlickerSpeed);
            float fuel = Mathf.Clamp01(count / Mathf.Max(profile.spawnRate * profile.lifetime, 1f));
            glow.intensity = profile.lightIntensity * fuel * (1f - profile.lightFlicker * noise);
        }

        private void OnProfileChanged() => dirty = true;

        private void Apply()
        {
            dirty = false;
            ToneMaterial(shapeMaterial);
            shapeMaterial.SetVector(FacingId, new Vector4(profile.facingCore, profile.facingBody, profile.facingFlicker, 0));
            shapeMaterial.SetVector(NoiseId, new Vector4(profile.noiseAmount, profile.noiseScale, profile.noiseSpeed, profile.tip));
            ToneMaterial(emberMaterial);
            emberMaterial.SetVector(FacingId, AllCore);
            emberMaterial.SetVector(NoiseId, Vector4.zero);

            ApplyLight();
            profile.Write(block);
            block.SetFloat(CellSizeId, profile.pixelCells > 0 ? height / profile.pixelCells : 0f);
            block.SetVector(WarpId, new Vector4(profile.warpAmount * height, profile.noiseScale, profile.noiseSpeed, profile.erode));
            bool burnTexture = profile.burnTexture != null;
            block.SetTexture(BurnTexId, burnTexture ? profile.burnTexture : Texture2D.grayTexture);
            block.SetVector(BurnId, new Vector4(burnTexture ? 1f : 0f, profile.burnTextureScale, 0, 0));
            block.SetVector(MarchId, new Vector4(profile.marchSteps, profile.surfaceDepth * height, 0, 0));
        }

        // Sets each flame's travel axis and stretch, and returns the box around every flame plus room for the warp;
        // erasers only cut and stay round.
        private Bounds GatherBounds(int count)
        {
            var bounds = new Bounds(transform.position, Vector3.zero);
            for (int i = 0; i < count; i++)
            {
                axes[i] = new Vector4(0, 0, 0, 1);
                if (blobs[i].w <= 0) continue;
                Vector3 velocity = motion[i];
                float speed = velocity.magnitude;
                float length = Stretch(speed, motion[i].w);
                if (speed > 1e-3f) axes[i] = new Vector4(velocity.x / speed, velocity.y / speed, velocity.z / speed, length);
                bounds.Encapsulate(new Bounds(blobs[i], Vector3.one * blobs[i].w * 2f * length));
            }

            bounds.Expand(profile.warpAmount * height * 2f);
            return bounds;
        }

        private void DrawCard(int count)
        {
            Bounds bounds = GatherBounds(count);
            float radius = bounds.extents.magnitude;
            block.SetVectorArray(FlameShader.Blobs, blobs);
            block.SetVectorArray(FlameShader.BlobAxes, axes);
            block.SetFloat(FlameShader.BlobCount, count);
            block.SetVector(BoundsId, new Vector4(bounds.center.x, bounds.center.y, bounds.center.z, radius));
            surface.SetPropertyBlock(block);

            // The shader places the card; the transform only keeps culling honest.
            surface.transform.position = bounds.center;
            surface.transform.localScale = Vector3.one * radius * 2f;
        }

        // The box is axis-aligned in world space, because the grid is.
        private void DrawVolume(int count)
        {
            Bounds bounds = GatherBounds(count);
            EnsureGrid();

            splat.SetVectorArray(FlameShader.Blobs, blobs);
            splat.SetVectorArray(FlameShader.BlobAxes, axes);
            splat.SetFloat(FlameShader.BlobCount, count);
            splat.SetFloat(EraseStrengthId, profile.eraseStrength);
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

        // How long a flame is along its travel: longer as it ages and the faster it goes against its rise.
        private float Stretch(float speed, float age)
        {
            float riseSpeed = Mathf.Max(profile.riseSpeed * height, 1e-3f);
            return 1f + profile.stretch * (0.5f + age) * Mathf.Min(speed / riseSpeed, MaxSpeedStretch);
        }

        private void DrawShapes(int count)
        {
            int shapes = 0;

            for (int i = 0; i < count; i++)
            {
                if (blobs[i].w <= 0) continue;
                Vector3 velocity = motion[i];
                float speed = velocity.magnitude;
                Quaternion turn = speed > 1e-3f ? Quaternion.FromToRotation(Vector3.up, velocity / speed) : Quaternion.identity;
                float length = Stretch(speed, motion[i].w);
                float size = blobs[i].w * 2f;
                shapeMatrices[shapes++] = Matrix4x4.TRS(blobs[i], turn, new Vector3(size, size * length, size));
            }

            if (shapes == 0) return;
            Graphics.RenderMeshInstanced(new RenderParams(shapeMaterial), sphereMesh, 0, shapeMatrices, shapes);
        }

        private void DrawEmbers()
        {
            int count = rig.WriteEmbers(emberBlobs, height);
            if (count == 0) return;

            for (int i = 0; i < count; i++)
                emberMatrices[i] = Matrix4x4.TRS(emberBlobs[i], Quaternion.identity, Vector3.one * emberBlobs[i].w * 2f);

            Graphics.RenderMeshInstanced(new RenderParams(emberMaterial), sphereMesh, 0, emberMatrices, count);
        }

        private void CreateMaterials()
        {
            shapeMaterial = new Material(sphereShader) { enableInstancing = true, hideFlags = HideFlags.DontSave };
            emberMaterial = new Material(sphereShader) { enableInstancing = true, hideFlags = HideFlags.DontSave };
        }

        private void ToneMaterial(Material material)
        {
            material.SetColor(CoreId, profile.coreColor);
            material.SetColor(BodyId, profile.bodyColor);
            material.SetColor(RimId, profile.rimColor);
        }
    }
}
