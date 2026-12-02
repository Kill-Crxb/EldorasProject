// URP 17 Render Graph feature for the MangaFilter and MangaOverlay volume overrides.
// Runs after URP post so it reads the graded, tonemapped frame. One material blit each, then copy back.
// To turn it off: untick the feature on the renderer, or set Intensity / Alpha to 0.

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

public class MangaFilterFeature : ScriptableRendererFeature
{
    const int FilterPass = 0;
    const int OverlayPass = 1;

    [SerializeField] Shader shader;
    [SerializeField] RenderPassEvent injectionPoint = RenderPassEvent.AfterRenderingPostProcessing;

    Material filterMaterial;
    Material overlayMaterial;
    MangaFilterPass filterPass;
    MangaFilterPass overlayPass;

    public override void Create()
    {
        if (shader == null)
            return;

        filterMaterial = CoreUtils.CreateEngineMaterial(shader);
        overlayMaterial = CoreUtils.CreateEngineMaterial(shader);
        filterPass = new MangaFilterPass(filterMaterial, FilterPass, "Manga Filter");
        overlayPass = new MangaFilterPass(overlayMaterial, OverlayPass, "Manga Overlay");
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (filterPass == null)
            return;

        CameraType cameraType = renderingData.cameraData.cameraType;
        if (cameraType == CameraType.Preview || cameraType == CameraType.Reflection)
            return;

        if (!renderingData.cameraData.postProcessEnabled)
            return;

        VolumeStack stack = VolumeManager.instance.stack;
        Enqueue(renderer, filterPass, stack.GetComponent<MangaFilter>());
        Enqueue(renderer, overlayPass, stack.GetComponent<MangaOverlay>());
    }

    void Enqueue(ScriptableRenderer renderer, MangaFilterPass pass, MangaSettings settings)
    {
        if (settings == null || !settings.IsActive())
            return;

        pass.settings = settings;
        pass.renderPassEvent = injectionPoint;
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(filterMaterial);
        CoreUtils.Destroy(overlayMaterial);
    }
}

public class MangaFilterPass : ScriptableRenderPass
{
    static readonly int StrengthId = Shader.PropertyToID("_MangaStrength");
    static readonly int PaperId = Shader.PropertyToID("_MangaPaper");
    static readonly int InkId = Shader.PropertyToID("_MangaInk");
    static readonly int BandsId = Shader.PropertyToID("_MangaBands");
    static readonly int DotsId = Shader.PropertyToID("_MangaDots");
    static readonly int HatchId = Shader.PropertyToID("_MangaHatch");
    static readonly int CrossId = Shader.PropertyToID("_MangaCross");
    static readonly int NoiseId = Shader.PropertyToID("_MangaNoise");
    static readonly int TargetId = Shader.PropertyToID("_MangaTarget");

    public MangaSettings settings;

    readonly Material material;
    readonly int shaderPass;
    readonly string name;

    public MangaFilterPass(Material material, int shaderPass, string name)
    {
        this.material = material;
        this.shaderPass = shaderPass;
        this.name = name;
        requiresIntermediateTexture = true;
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
        UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

        if (resourceData.isActiveTargetBackBuffer)
            return;

        RenderTextureDescriptor desc = cameraData.cameraTargetDescriptor;
        desc.depthBufferBits = 0;
        desc.msaaSamples = 1;

        ApplySettings(desc);

        TextureHandle source = resourceData.activeColorTexture;
        TextureHandle manga = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "_MangaFilter", false);

        renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, manga, material, shaderPass), name);
        // Not AddCopyPass: the camera target can be multisampled and the temp is not.
        renderGraph.AddBlitPass(manga, source, Vector2.one, Vector2.zero, passName: name + " Copy Back");
    }

    void ApplySettings(RenderTextureDescriptor desc)
    {
        float height = desc.height;
        float dotAngle = settings.dotAngle.value * Mathf.Deg2Rad;
        float hatchAngle = settings.hatchAngle.value * Mathf.Deg2Rad;
        float crossAngle = settings.crossHatchAngle.value * Mathf.Deg2Rad;
        float dotsOn = settings.dotsEnabled.value ? 1f : 0f;
        float hatchWidth = settings.hatchEnabled.value ? settings.hatchWidth.value : 0f;
        float crossWidth = settings.crossHatchEnabled.value ? settings.hatchWidth.value : 0f;

        material.SetFloat(StrengthId, settings.Strength);
        material.SetColor(PaperId, settings.paperColor.value);
        material.SetColor(InkId, settings.inkColor.value);
        material.SetVector(BandsId, new Vector4(settings.blackPoint.value, settings.whitePoint.value, settings.toneSteps.value, settings.shadowPoint.value));
        material.SetVector(DotsId, new Vector4(height / settings.dotDensity.value, Mathf.Sin(dotAngle), Mathf.Cos(dotAngle), dotsOn));
        material.SetVector(HatchId, new Vector4(height / settings.hatchDensity.value, Mathf.Sin(hatchAngle), Mathf.Cos(hatchAngle), hatchWidth));
        material.SetVector(CrossId, new Vector4(Mathf.Sin(crossAngle), Mathf.Cos(crossAngle), crossWidth, 0f));
        material.SetVector(NoiseId, new Vector4(settings.lineWobble.value, height / settings.wobbleScale.value, settings.toneNoise.value, settings.paperGrain.value));
        material.SetVector(TargetId, new Vector4(desc.width, desc.height, settings.hatchStart.value, settings.crossHatchStart.value));
    }
}
