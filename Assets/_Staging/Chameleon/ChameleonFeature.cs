// URP 17 / Unity 6 Render Graph renderer feature. Copies the screen before characters draw, so a
// character's shader can blend toward whatever is behind it (_Chameleon on Crab/FlatToon Skin
// Layers). Then draws the character layers itself.
//
// Setup:
//   1. Add this feature to the PC renderer, ABOVE Toon Outline, both at After Rendering Skybox,
//      so the outline post still lines the characters.
//   2. Set Character Layers (Player, NPC).
//   3. On the renderer, take those layers OUT of Opaque Layer Mask and leave them IN Prepass
//      Layer Mask. The prepass is what outlines, ID edges and SSAO read, so they keep working.
//
// Undo: put the layers back in Opaque Layer Mask and disable or remove this feature. With the
// layers back in the mask and the feature still on, characters draw twice.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

public class ChameleonFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class Settings
    {
        public RenderPassEvent injectionPoint = RenderPassEvent.AfterRenderingSkybox;
        [Tooltip("Drawn after the background copy. Remove these from the renderer's Opaque Layer Mask, keep them in its Prepass Layer Mask.")]
        public LayerMask characterLayers;
    }

    [SerializeField] Settings settings = new Settings();

    ChameleonPass pass;

    public override void Create()
    {
        pass = new ChameleonPass(settings);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (renderingData.cameraData.cameraType == CameraType.Preview)
            return;

        pass.renderPassEvent = settings.injectionPoint;
        renderer.EnqueuePass(pass);
    }
}

public class ChameleonPass : ScriptableRenderPass
{
    static readonly int BackgroundId = Shader.PropertyToID("_ChameleonBG");

    // The same tags URP's own opaque pass draws: lit, and the inverted-hull outline.
    static readonly List<ShaderTagId> ShaderTags = new List<ShaderTagId>
    {
        new ShaderTagId("UniversalForward"),
        new ShaderTagId("UniversalForwardOnly"),
        new ShaderTagId("SRPDefaultUnlit")
    };

    readonly ChameleonFeature.Settings settings;

    class DrawData
    {
        public TextureHandle background;
        public RendererListHandle characters;
    }

    public ChameleonPass(ChameleonFeature.Settings settings)
    {
        this.settings = settings;
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
        UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
        UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
        UniversalLightData lightData = frameData.Get<UniversalLightData>();

        if (resourceData.isActiveTargetBackBuffer)
            return;

        RenderTextureDescriptor descriptor = cameraData.cameraTargetDescriptor;
        descriptor.depthBufferBits = 0;
        descriptor.msaaSamples = 1;

        TextureHandle background = UniversalRenderer.CreateRenderGraphTexture(renderGraph, descriptor, "_ChameleonBG", false);

        // A blit, not AddCopyPass: the camera target can be multisampled and this copy is not.
        renderGraph.AddBlitPass(resourceData.activeColorTexture, background, Vector2.one, Vector2.zero, passName: "Chameleon Background");

        DrawingSettings drawing = RenderingUtils.CreateDrawingSettings(ShaderTags, renderingData, cameraData, lightData, SortingCriteria.CommonOpaque);
        FilteringSettings filtering = new FilteringSettings(RenderQueueRange.opaque, settings.characterLayers);
        RendererListParams listParams = new RendererListParams(renderingData.cullResults, drawing, filtering);

        using IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass("Chameleon Characters", out DrawData data);

        data.background = background;
        data.characters = renderGraph.CreateRendererList(listParams);

        builder.UseTexture(background);
        builder.UseRendererList(data.characters);
        builder.SetRenderAttachment(resourceData.activeColorTexture, 0);
        builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.Write);
        builder.AllowGlobalStateModification(true);
        builder.SetRenderFunc(static (DrawData d, RasterGraphContext context) => Draw(d, context));
    }

    static void Draw(DrawData data, RasterGraphContext context)
    {
        context.cmd.SetGlobalTexture(BackgroundId, data.background);
        context.cmd.DrawRendererList(data.characters);
    }
}
