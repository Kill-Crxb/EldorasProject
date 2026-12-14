// URP 17 Render Graph feature for the anime screen effects (AnimeScreen): impact frames, focus and speed lines,
// colour washes and punch-ins, all in one composite pass before URP post. Enqueued only while a screen effect is
// playing, and only for game cameras, so it costs nothing at rest. The fighters named in AnimeScreen.Subjects are
// drawn into an R8 mask first; character Object IDs in the normals buffer (ToonOutlinePost's) count as fighters too.
//
// Setup: Tools > Crab > VFX > Build Anime FX Bay adds it to PC_Renderer with Hidden/Crab/AnimeScreen.

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
using CrabSystem;

public class AnimeScreenFeature : ScriptableRendererFeature
{
    [SerializeField] Shader shader;
    [SerializeField] RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingPostProcessing;

    Material material;
    AnimeScreenPass pass;

    public override void Create()
    {
        if (shader == null)
            return;

        material = CoreUtils.CreateEngineMaterial(shader);
        pass = new AnimeScreenPass(material);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (pass == null || !AnimeScreen.Active)
            return;

        if (renderingData.cameraData.cameraType != CameraType.Game)
            return;

        pass.renderPassEvent = injectionPoint;
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(material);
    }
}

public class AnimeScreenPass : ScriptableRenderPass
{
    const int CompositePass = 0;
    const int MaskPass = 1;

    static readonly int MaskId = Shader.PropertyToID("_AnimeMask");
    static readonly int FocusId = Shader.PropertyToID("_AnimeFocus");
    static readonly int ZoomId = Shader.PropertyToID("_AnimeZoom");
    static readonly int ImpactId = Shader.PropertyToID("_AnimeImpact");
    static readonly int InkId = Shader.PropertyToID("_AnimeInk");
    static readonly int PaperId = Shader.PropertyToID("_AnimePaper");
    static readonly int LinesId = Shader.PropertyToID("_AnimeLines");
    static readonly int LinesDirId = Shader.PropertyToID("_AnimeLinesDir");
    static readonly int LinesColourId = Shader.PropertyToID("_AnimeLinesColour");
    static readonly int WashId = Shader.PropertyToID("_AnimeWash");
    static readonly int WashColourId = Shader.PropertyToID("_AnimeWashColour");
    static readonly int WashColourBId = Shader.PropertyToID("_AnimeWashColourB");
    static readonly Vector4 FullScaleBias = new Vector4(1f, 1f, 0f, 0f);

    readonly Material material;

    class MaskData
    {
        public Renderer[] subjects;
        public Material material;
    }

    class CompositeData
    {
        public TextureHandle source;
        public TextureHandle mask;
        public bool hasMask;
        public Material material;
    }

    public AnimeScreenPass(Material material)
    {
        this.material = material;
        ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
        UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

        if (resourceData.isActiveTargetBackBuffer)
            return;

        ApplyChannels(cameraData.camera);

        RenderTextureDescriptor full = cameraData.cameraTargetDescriptor;
        full.depthBufferBits = 0;
        full.msaaSamples = 1;

        RenderTextureDescriptor maskDescriptor = full;
        maskDescriptor.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm;

        bool hasMask = AnimeScreen.NeedsMask && AnimeScreen.Subjects != null;
        TextureHandle source = resourceData.activeColorTexture;
        TextureHandle mask = hasMask ? DrawMask(renderGraph, maskDescriptor) : TextureHandle.nullHandle;
        TextureHandle composite = UniversalRenderer.CreateRenderGraphTexture(renderGraph, full, "_AnimeScreen", false);

        using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass("Anime Screen", out CompositeData data))
        {
            data.source = source;
            data.mask = mask;
            data.hasMask = hasMask;
            data.material = material;
            builder.UseTexture(source);
            if (hasMask) builder.UseTexture(mask);
            builder.UseAllGlobalTextures(true);
            builder.SetRenderAttachment(composite, 0);
            builder.SetRenderFunc(static (CompositeData d, RasterGraphContext context) => ExecuteComposite(d, context));
        }

        // Not AddCopyPass: the camera target can be multisampled and the temp is not.
        renderGraph.AddBlitPass(composite, source, Vector2.one, Vector2.zero, passName: "Anime Screen Copy Back");
    }

    TextureHandle DrawMask(RenderGraph renderGraph, RenderTextureDescriptor descriptor)
    {
        TextureHandle mask = UniversalRenderer.CreateRenderGraphTexture(renderGraph, descriptor, "_AnimeMask", true);

        using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass("Anime Screen Mask", out MaskData data))
        {
            data.subjects = AnimeScreen.Subjects;
            data.material = material;
            builder.SetRenderAttachment(mask, 0);
            builder.AllowPassCulling(false);
            builder.SetRenderFunc(static (MaskData d, RasterGraphContext context) => ExecuteMask(d, context));
        }

        return mask;
    }

    static void ExecuteMask(MaskData data, RasterGraphContext context)
    {
        context.cmd.ClearRenderTarget(RTClearFlags.Color, Color.clear, 1f, 0);
        foreach (Renderer subject in data.subjects)
            DrawSubject(context.cmd, subject, data.material);
    }

    static void DrawSubject(RasterCommandBuffer cmd, Renderer subject, Material material)
    {
        if (subject == null || !subject.enabled || !subject.gameObject.activeInHierarchy)
            return;

        int submeshes = subject.sharedMaterials.Length;
        for (int i = 0; i < submeshes; i++)
            cmd.DrawRenderer(subject, material, i, MaskPass);
    }

    static void ExecuteComposite(CompositeData data, RasterGraphContext context)
    {
        if (data.hasMask) data.material.SetTexture(MaskId, data.mask);
        if (!data.hasMask) data.material.SetTexture(MaskId, Texture2D.blackTexture);
        Blitter.BlitTexture(context.cmd, data.source, FullScaleBias, data.material, CompositePass);
    }

    void ApplyChannels(Camera camera)
    {
        Vector3 focus = camera.WorldToViewportPoint(AnimeScreen.Focus);
        Vector2 focusUV = focus.z > 0f ? new Vector2(focus.x, focus.y) : new Vector2(0.5f, 0.5f);
        Vector2 centre = Vector2.Lerp(new Vector2(0.5f, 0.5f), focusUV, AnimeScreen.ZoomFollow) + AnimeScreen.ZoomNudge;
        float aspect = camera.pixelWidth / (float)Mathf.Max(1, camera.pixelHeight);

        material.SetVector(FocusId, new Vector4(focusUV.x, focusUV.y, 0f, aspect));
        material.SetVector(ZoomId, new Vector4(AnimeScreen.Zoom, centre.x, centre.y, 0f));
        material.SetVector(ImpactId, new Vector4(ImpactMode(AnimeScreen.Impact), 0f, 0f, 0f));
        material.SetColor(InkId, ImpactInk(AnimeScreen.Impact));
        material.SetColor(PaperId, ImpactPaper(AnimeScreen.Impact));

        Vector3 lineEnd = camera.WorldToViewportPoint(AnimeScreen.Focus + AnimeScreen.LinesDirection);
        Vector2 lineDir = new Vector2((lineEnd.x - focusUV.x) * aspect, lineEnd.y - focusUV.y);
        material.SetVector(LinesId, new Vector4((int)AnimeScreen.Lines, AnimeScreen.LinesCount, AnimeScreen.LinesInner, AnimeScreen.LinesSeed));
        material.SetVector(LinesDirId, new Vector4(lineDir.x, lineDir.y, AnimeScreen.LinesBehind ? 1f : 0f, 0f));
        material.SetColor(LinesColourId, AnimeScreen.LinesColour);

        material.SetVector(WashId, new Vector4((int)AnimeScreen.Wash, AnimeScreen.WashAmount, AnimeScreen.WashRadius, 0f));
        material.SetColor(WashColourId, AnimeScreen.WashColour);
        material.SetColor(WashColourBId, AnimeScreen.WashColourB);
    }

    // Shader modes: 1 invert, 2 ink on paper, 3 flat paper.
    static float ImpactMode(ImpactLook look)
    {
        if (look == ImpactLook.None) return 0f;
        if (look == ImpactLook.Invert) return 1f;
        if (look == ImpactLook.White || look == ImpactLook.Black) return 3f;
        return 2f;
    }

    static Color ImpactInk(ImpactLook look)
    {
        if (look == ImpactLook.Negative) return Color.white;
        return AnimeScreen.Ink;
    }

    static Color ImpactPaper(ImpactLook look)
    {
        if (look == ImpactLook.Negative) return Color.black;
        if (look == ImpactLook.Black) return Color.black;
        if (look == ImpactLook.White) return Color.white;
        if (look == ImpactLook.Red) return new Color(0.85f, 0.05f, 0.08f);
        return AnimeScreen.Paper;
    }
}
