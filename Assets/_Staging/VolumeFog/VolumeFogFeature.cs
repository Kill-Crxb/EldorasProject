// URP 17 Render Graph feature for the volume fog (Crab/VolumeFog). Marches the fog at reduced
// resolution into a temp, optionally smooths it, then a depth-aware upsample blends it over the
// camera colour (fog colour + scene x transmittance). Runs before transparents by default so
// water, VFX and trails draw over the fog instead of being fogged through. Two features can run
// side by side, one for ground fog and one for sky clouds (Sky Layer on); list the clouds first.
// The look lives on the material; VolumeFogField (noise) or GroundFogRenderer (the shells'
// density field) publishes the data, and the feature skips while neither runs.

using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// How many fog sources (VolumeFogField, GroundFogRenderer) are running; the feature skips
// while there are none.
public static class FogSources
{
    public static int Live;
}

public class VolumeFogFeature : ScriptableRendererFeature
{
    public enum Resolution { Full = 1, Half = 2, Quarter = 4 }

    [Tooltip("A material on Crab/VolumeFog.")]
    [SerializeField] Material material;
    [SerializeField] Resolution resolution = Resolution.Half;
    [SerializeField] RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingTransparents;

    VolumeFogPass pass;

    public override void Create()
    {
        pass = new VolumeFogPass();
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (material == null || FogSources.Live <= 0) return;

        CameraType cameraType = renderingData.cameraData.cameraType;
        if (cameraType != CameraType.Game && cameraType != CameraType.SceneView) return;

        pass.Setup(material, (int)resolution);
        pass.renderPassEvent = injectionPoint;
        renderer.EnqueuePass(pass);
    }
}

public class VolumeFogPass : ScriptableRenderPass
{
    const int MarchPass = 0;
    const int CompositePass = 1;
    const int BlurHorizontalPass = 2;
    const int BlurVerticalPass = 3;

    static readonly int MarchSizeId = Shader.PropertyToID("_VFogMarchSize");
    static readonly int BlurRadiusId = Shader.PropertyToID("_BlurRadius");
    static readonly Vector4 FullScaleBias = new Vector4(1f, 1f, 0f, 0f);

    Material material;
    int divisor = 2;

    class PassData
    {
        public Material material;
        public TextureHandle source;
        public int shaderPass;
    }

    public VolumeFogPass()
    {
        profilingSampler = new ProfilingSampler("Volume Fog");
        ConfigureInput(ScriptableRenderPassInput.Depth);
    }

    public void Setup(Material fogMaterial, int resolutionDivisor)
    {
        material = fogMaterial;
        divisor = resolutionDivisor;
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
        UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

        if (resourceData.isActiveTargetBackBuffer)
            return;

        RenderTextureDescriptor descriptor = cameraData.cameraTargetDescriptor;
        descriptor.msaaSamples = 1;
        descriptor.depthStencilFormat = GraphicsFormat.None;
        descriptor.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat;
        descriptor.width = Mathf.Max(1, descriptor.width / divisor);
        descriptor.height = Mathf.Max(1, descriptor.height / divisor);

        // Per camera: each camera's graph runs before the next one records.
        material.SetVector(MarchSizeId, new Vector4(descriptor.width, descriptor.height, 1f / descriptor.width, 1f / descriptor.height));

        TextureHandle march = UniversalRenderer.CreateRenderGraphTexture(renderGraph, descriptor, "_VFogMarch", false);
        TextureHandle depth = resourceData.cameraDepthTexture;

        using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass("Volume Fog March", out PassData data, profilingSampler))
        {
            data.material = material;
            if (depth.IsValid()) builder.UseTexture(depth);
            builder.UseAllGlobalTextures(true);
            builder.SetRenderAttachment(march, 0, AccessFlags.WriteAll);
            builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
                context.cmd.DrawProcedural(Matrix4x4.identity, d.material, MarchPass, MeshTopology.Triangles, 3));
        }

        if (material.GetFloat(BlurRadiusId) > 0f)
        {
            TextureHandle blurred = UniversalRenderer.CreateRenderGraphTexture(renderGraph, descriptor, "_VFogBlur", false);
            AddBlitPass(renderGraph, "Volume Fog Blur H", march, blurred, BlurHorizontalPass, AccessFlags.WriteAll, depth);
            AddBlitPass(renderGraph, "Volume Fog Blur V", blurred, march, BlurVerticalPass, AccessFlags.WriteAll, depth);
        }

        AddBlitPass(renderGraph, "Volume Fog Composite", march, resourceData.activeColorTexture, CompositePass, AccessFlags.Write, depth);
    }

    // Blitter hands each pass its own source as _BlitTexture, so the blur and composite can
    // read different textures from the one material.
    void AddBlitPass(RenderGraph renderGraph, string passName, TextureHandle source, TextureHandle target, int shaderPass, AccessFlags targetAccess, TextureHandle depth)
    {
        using IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass(passName, out PassData data, profilingSampler);

        data.material = material;
        data.source = source;
        data.shaderPass = shaderPass;
        if (depth.IsValid()) builder.UseTexture(depth);
        builder.UseTexture(source);
        builder.UseAllGlobalTextures(true);
        builder.SetRenderAttachment(target, 0, targetAccess);
        builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
            Blitter.BlitTexture(context.cmd, d.source, FullScaleBias, d.material, d.shaderPass));
    }
}
