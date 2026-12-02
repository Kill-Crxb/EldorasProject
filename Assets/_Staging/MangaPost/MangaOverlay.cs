// Manga screentone look multiplied over the frame's colour: paper keeps the colour, ink darkens it.
// Settings live on MangaSettings. Alpha defaults to 0, so adding the override changes nothing.

using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[Serializable]
[VolumeComponentMenu("NinjaGame/Manga Overlay")]
[SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
public sealed class MangaOverlay : MangaSettings
{
    [Tooltip("Opacity of the overlay. Tune the settings below at 1, then bring this down.")]
    public ClampedFloatParameter alpha = new ClampedFloatParameter(0f, 0f, 1f);

    public override float Strength => alpha.value;
}
