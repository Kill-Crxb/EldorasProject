// Shared manga look settings. MangaFilter replaces the frame with it, MangaOverlay lays it over
// the colour. Both are drawn by MangaFilterFeature after URP post.

using UnityEngine;
using UnityEngine.Rendering;

public abstract class MangaSettings : VolumeComponent
{
    [Header("Ink and paper")]
    public ColorParameter paperColor = new ColorParameter(new Color(0.97f, 0.95f, 0.9f), false, false, true);
    public ColorParameter inkColor = new ColorParameter(new Color(0.05f, 0.05f, 0.07f), false, false, true);

    [Header("Tone bands")]
    [Tooltip("Brightness above which the frame is bare paper.")]
    public ClampedFloatParameter whitePoint = new ClampedFloatParameter(0.75f, 0f, 1f);
    [Tooltip("Brightness below which the frame is solid ink.")]
    public ClampedFloatParameter blackPoint = new ClampedFloatParameter(0.2f, 0f, 1f);
    [Tooltip("Number of flat grey sheets between paper and ink. 0 = smooth grey.")]
    public ClampedIntParameter toneSteps = new ClampedIntParameter(3, 0, 8);
    [Tooltip("Brightness below which the frame counts as shadow and gets dots and hatching. With both off, shadows stay flat grey.")]
    public ClampedFloatParameter shadowPoint = new ClampedFloatParameter(0.4f, 0f, 1f);

    [Header("Dots")]
    public BoolParameter dotsEnabled = new BoolParameter(true);
    [Tooltip("Dot rows across the screen height. Resolution independent.")]
    public ClampedFloatParameter dotDensity = new ClampedFloatParameter(160f, 40f, 400f);
    [Tooltip("Dot grid angle in degrees. 45 is the classic tone sheet.")]
    public ClampedFloatParameter dotAngle = new ClampedFloatParameter(45f, 0f, 90f);

    [Header("Hatching")]
    public BoolParameter hatchEnabled = new BoolParameter(false);
    [Tooltip("Lines across the screen height.")]
    public ClampedFloatParameter hatchDensity = new ClampedFloatParameter(120f, 20f, 400f);
    [Tooltip("Line angle in degrees.")]
    public ClampedFloatParameter hatchAngle = new ClampedFloatParameter(135f, 0f, 180f);
    [Tooltip("Line thickness in the deepest shadow. 1 = lines merge into solid ink.")]
    public ClampedFloatParameter hatchWidth = new ClampedFloatParameter(0.5f, 0f, 1f);
    [Tooltip("How deep into the shadow lines begin. 0 = at the shadow edge, 1 = only at the black point.")]
    public ClampedFloatParameter hatchStart = new ClampedFloatParameter(0f, 0f, 1f);

    [Header("Cross-hatching - a second line layer in deeper shadow")]
    public BoolParameter crossHatchEnabled = new BoolParameter(false);
    [Tooltip("Second layer angle in degrees.")]
    public ClampedFloatParameter crossHatchAngle = new ClampedFloatParameter(45f, 0f, 180f);
    [Tooltip("How deep into the shadow the second layer begins.")]
    public ClampedFloatParameter crossHatchStart = new ClampedFloatParameter(0.5f, 0f, 1f);

    [Header("Roughness")]
    [Tooltip("Hand-drawn wobble on lines and the dot grid.")]
    public ClampedFloatParameter lineWobble = new ClampedFloatParameter(0f, 0f, 1f);
    [Tooltip("Wobble waves across the screen height. Lower is longer, lazier bends.")]
    public ClampedFloatParameter wobbleScale = new ClampedFloatParameter(30f, 2f, 200f);
    [Tooltip("Rough, uneven edges on dots and lines, like cheap print.")]
    public ClampedFloatParameter toneNoise = new ClampedFloatParameter(0f, 0f, 1f);
    [Tooltip("Ink specks scattered over the whole page.")]
    public ClampedFloatParameter paperGrain = new ClampedFloatParameter(0f, 0f, 1f);

    public abstract float Strength { get; }

    public bool IsActive()
    {
        return Strength > 0f;
    }
}
