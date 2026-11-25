using UnityEngine;

// How a weapon's trail looks and when it draws. One per weapon family; the weapon's WeaponPoints names it.
// Frames are move frames at 60 fps, the same unit as AbilityDefinition.frames.
[CreateAssetMenu(fileName = "TrailProfile_New", menuName = "CrabSystem/VFX/Weapon Trail Profile")]
public class WeaponTrailProfile : ScriptableObject
{
    [Header("Look")]
    public Material material;
    [ColorUsage(true, true)] public Color color = new Color(1f, 1f, 1f, 0.85f);
    [ColorUsage(true, true)] public Color coreColor = new Color(2f, 2f, 2f, 1f);
    [Tooltip("Width of the bright band along the tip edge, as a share of the blade (0-1). Thins as the trail ages.")]
    [Range(0f, 1f)] public float coreWidth = 0.15f;
    [Tooltip("How fast the ribbon thins toward the tip as it ages. 1 = linear, higher holds the full width longer.")]
    [Range(0.25f, 4f)] public float taper = 1.5f;
    [Tooltip("Where the ribbon's inner edge starts on a fresh sample: 0 = the VFX_Base point, 1 = the tip.")]
    [Range(0f, 1f)] public float baseCut = 0f;

    [Header("Timing (move frames, 60 fps)")]
    [Tooltip("How long a sample lives before it is gone.")]
    [Min(1)] public int lifetimeFrames = 10;
    [Tooltip("Frames before the first Strike that the trail starts.")]
    [Min(0)] public int leadFrames = 2;
    [Tooltip("Frames after the last Strike that the trail keeps drawing.")]
    [Min(0)] public int lagFrames = 4;
    [Tooltip("Tip speed (m/s) below which no sample is taken, so a slow wind-up leaves no smear.")]
    [Min(0f)] public float minTipSpeed = 4f;

    [Header("Mesh")]
    [Tooltip("Raw samples kept. Enough for lifetimeFrames at the highest frame rate you expect.")]
    [Range(4, 128)] public int maxSamples = 40;
    [Tooltip("Arc fill between two samples: one point per this many degrees the tip turned around the pivot.")]
    [Range(0.5f, 30f)] public float degreesPerPoint = 3f;
    [Tooltip("Most fill points between two samples, so a snap jump across a spin can't run away.")]
    [Range(1, 64)] public int maxPointsPerGap = 16;
}
