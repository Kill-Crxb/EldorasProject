// STAGING: capture side of the FlatToon contact shadow (receiver: CrabToonContactShadow.hlsl).
// Before opaques, draws the character layers' DepthOnly pass into _CrabContactDepth, a
// camera-view depth texture, and publishes the reach / bias / range / strength the receiver
// reads. Materials opt in with their own Contact Shadow amount.
//
// After ZLZ's contact shadow capture. It reuses the DepthOnly pass every FlatToon material
// already has, so the shaders gain no pass.
//
// Setup: add to PC_Renderer, set Character Layers. Turning it off zeroes the strength, so
// nothing keeps reading a depth texture that stopped updating.

using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace CrabSystem
{
    public class ToonContactShadowFeature : ScriptableRendererFeature
    {
        public enum Resolution { Full = 1, Half = 2, Quarter = 4 }

        [System.Serializable]
        public class Settings
        {
            [Tooltip("Layers drawn into the contact depth. Characters only.")]
            public LayerMask characterLayers = 0;
            [Tooltip("Half is usually enough; edges get blockier below that.")]
            public Resolution resolution = Resolution.Full;
            [Tooltip("How far toward the light to look, in metres.")]
            [Range(0.005f, 0.3f)] public float reach = 0.05f;
            [Tooltip("Gaps smaller than this are the surface itself, not an occluder (metres). Raise if surfaces speckle.")]
            [Range(0f, 0.1f)] public float bias = 0.01f;
            [Tooltip("Occluders further in front than this don't count (metres). Keeps it a short contact shadow.")]
            [Range(0.01f, 1f)] public float range = 0.25f;
            [Range(0f, 1f)] public float strength = 1f;
        }

        private static readonly int ParamsId = Shader.PropertyToID("_CrabContactParams");

        [SerializeField] private Settings settings = new Settings();

        private ToonContactShadowPass pass;

        public override void Create()
        {
            pass = new ToonContactShadowPass(settings);

            // URP routes OnValidate into Create, so unticking the feature lands here.
            if (!isActive) ClearGlobals();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            CameraType cameraType = renderingData.cameraData.cameraType;
            if (cameraType == CameraType.Preview || cameraType == CameraType.Reflection) return;

            RenderTexture target = renderingData.cameraData.targetTexture;
            if (target != null && target.format == RenderTextureFormat.Depth) return;

            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            ClearGlobals();
        }

        private static void ClearGlobals()
        {
            Shader.SetGlobalVector(ParamsId, Vector4.zero);
        }
    }

    public class ToonContactShadowPass : ScriptableRenderPass
    {
        private static readonly ShaderTagId DepthOnlyTag = new ShaderTagId("DepthOnly");
        private static readonly int DepthId = Shader.PropertyToID("_CrabContactDepth");
        private static readonly int ParamsId = Shader.PropertyToID("_CrabContactParams");

        private readonly ToonContactShadowFeature.Settings settings;

        private class PassData
        {
            public RendererListHandle list;
            public Vector4 parameters;
        }

        public ToonContactShadowPass(ToonContactShadowFeature.Settings settings)
        {
            this.settings = settings;
            renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
            profilingSampler = new ProfilingSampler("Toon Contact Shadow");
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalLightData lightData = frameData.Get<UniversalLightData>();

            int divisor = (int)settings.resolution;
            RenderTextureDescriptor descriptor = cameraData.cameraTargetDescriptor;
            descriptor.msaaSamples = 1;
            descriptor.graphicsFormat = GraphicsFormat.None;
            descriptor.depthStencilFormat = GraphicsFormat.D32_SFloat;
            descriptor.width = Mathf.Max(1, descriptor.width / divisor);
            descriptor.height = Mathf.Max(1, descriptor.height / divisor);

            TextureHandle depth = UniversalRenderer.CreateRenderGraphTexture(renderGraph, descriptor, "_CrabContactDepth", true);

            DrawingSettings drawing = RenderingUtils.CreateDrawingSettings(DepthOnlyTag, renderingData, cameraData, lightData, SortingCriteria.CommonOpaque);
            FilteringSettings filtering = new FilteringSettings(RenderQueueRange.opaque, settings.characterLayers);
            RendererListParams listParams = new RendererListParams(renderingData.cullResults, drawing, filtering);

            using IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>("Toon Contact Shadow", out PassData data, profilingSampler);

            data.list = renderGraph.CreateRendererList(listParams);
            data.parameters = new Vector4(settings.reach, settings.bias, settings.range, settings.strength);

            builder.UseRendererList(data.list);
            builder.SetRenderAttachmentDepth(depth, AccessFlags.Write);

            // The forward pass that reads it sits outside this graph's view, so publish it as a
            // global and keep the pass from being culled.
            builder.SetGlobalTextureAfterPass(depth, DepthId);
            builder.AllowGlobalStateModification(true);
            builder.AllowPassCulling(false);

            builder.SetRenderFunc(static (PassData passData, RasterGraphContext context) =>
            {
                context.cmd.SetGlobalVector(ParamsId, passData.parameters);
                context.cmd.DrawRendererList(passData.list);
            });
        }
    }
}
