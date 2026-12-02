// Manga screentone look that replaces the frame's colour. Settings live on MangaSettings.
// Intensity defaults to 0, so adding the override changes nothing until it is turned up.

using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[Serializable]
[VolumeComponentMenu("NinjaGame/Manga Filter")]
[SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
public sealed class MangaFilter : MangaSettings
{
    [Tooltip("Blend from the normal frame (0) to full manga (1).")]
    public ClampedFloatParameter intensity = new ClampedFloatParameter(0f, 0f, 1f);

    public override float Strength => intensity.value;
}
