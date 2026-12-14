using UnityEngine;

// A modelled flame on a quad (Crab/ModelledFire material). Three sources for the same profile, for the fire Bay to
// compare:
//
//   Live        A FlameRig steps on the CPU each frame and uploads its circles. Every fire is unique; the costliest.
//   Flipbook    Plays the profile's shared runtime flipbook (FlameFlipbook). Trümpler's method; cheap per fire.
//   Procedural  The shader works the circles out from time alone. No CPU, no texture; the most pixel work.
//
// Presentation only: it reads its profile and writes nothing to gameplay. Times are render time, not a brain clock.

namespace CrabSystem
{
    [RequireComponent(typeof(MeshRenderer))]
    public class ModelledFire : MonoBehaviour
    {
        public enum Source { Live, Flipbook, Procedural }

        private const float WarmStep = 1f / 30f;
        private const float OffsetRange = 100f;

        [SerializeField] private FlameProfile profile;
        [SerializeField] private Source source = Source.Flipbook;
        [Tooltip("Turn about Y to face the camera. Off for flames laid on a mesh, such as a slash.")]
        [SerializeField] private bool billboard = true;

        private readonly Vector4[] blobs = new Vector4[FlameShader.BlobSlots];
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock block;
        private FlameRig rig;
        private bool dirty;

        public FlameProfile Profile => profile;

        private void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
            block = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            if (profile == null)
            {
                Debug.LogError("[ModelledFire] No FlameProfile set.", this);
                enabled = false;
                return;
            }

            profile.Changed += OnProfileChanged;
            rig = new FlameRig(profile, (uint)GetHashCode());
            rig.Warm(profile.lifetime, WarmStep);
            Apply();
        }

        private void OnDisable()
        {
            if (profile != null) profile.Changed -= OnProfileChanged;
        }

        private void Update()
        {
            if (dirty) Apply();
            if (source != Source.Live) return;

            rig.Step(Time.deltaTime);
            int count = rig.Write(blobs, 0, 1f);
            block.SetVectorArray(FlameShader.Blobs, blobs);
            block.SetFloat(FlameShader.BlobCount, count);
            meshRenderer.SetPropertyBlock(block);
        }

        // World offset of the flame's top, for a fire on the move (FirePath, projectiles).
        public void SetLean(Vector3 lean)
        {
            block.SetVector(FlameShader.Lean, lean);
            meshRenderer.SetPropertyBlock(block);
        }

        // The profile changes inside its OnValidate; the rebake waits for Update.
        private void OnProfileChanged() => dirty = true;

        private void Apply()
        {
            dirty = false;
            profile.Write(block);
            block.SetFloat(FlameShader.Source, (float)source);
            block.SetFloat(FlameShader.Billboard, billboard ? 1f : 0f);
            block.SetFloat(FlameShader.TimeOffset, FlameRig.Hash01((uint)GetHashCode()) * OffsetRange);
            block.SetVectorArray(FlameShader.Blobs, blobs);
            if (source == Source.Flipbook) block.SetTexture(FlameShader.Atlas, FlameFlipbook.Get(profile, meshRenderer.sharedMaterial));
            meshRenderer.SetPropertyBlock(block);
        }
    }
}
