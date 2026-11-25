using System;
using UnityEngine;

// Tuning for the character displacement field. One profile per scene's
// DisplacementMap; area, stamper and wave counts are read when the map is enabled.
[CreateAssetMenu(menuName = "CrabSystem/Rendering/Displacement Profile", fileName = "DisplacementProfile_Default")]
public class DisplacementProfile : ScriptableObject
{
    [Header("Area")]
    [Min(4f)] public float halfExtent = 40f;
    [Range(64, 1024)] public int resolution = 512;
    [Min(1)] public int maxStampers = 32;
    [Min(1)] public int maxWaves = 16;

    [Header("Movement marks")]
    [Tooltip("Mark strength (0..1) by horizontal speed in m/s. Keep 0 at rest.")]
    public AnimationCurve strengthBySpeed = new AnimationCurve(
        new Keyframe(0f, 0f),
        new Keyframe(0.3f, 0f),
        new Keyframe(2.5f, 0.2f),
        new Keyframe(5.5f, 0.55f),
        new Keyframe(8f, 1f));
    [Tooltip("Seconds of speed smoothing; covers movers that step on the physics tick.")]
    [Min(0.01f)] public float speedSmoothing = 0.1f;
    [Tooltip("A jump further than this in one frame is a teleport: mark a point, not a line.")]
    [Min(0.1f)] public float teleportDistance = 3f;

    [Header("Attack waves")]
    [Tooltip("Rides each Strike's arc, from the attacker out past the strike's reach.")]
    public WaveShape strikeWave = new WaveShape { travel = 1.5f, duration = 0.45f, thickness = 0.6f, grassStrength = 0.3f, fogStrength = 1.2f };
    [Tooltip("Seconds a swept strike's front takes to cross its arc. The wake then fades at the fog / grass rate.")]
    [Min(0.02f)] public float strikeSweepSeconds = 0.18f;
    [Tooltip("A full circle around the attacker on each Strike.")]
    public WaveShape attackSurge = new WaveShape { travel = 2f, duration = 0.35f, thickness = 0.5f, grassStrength = 0.15f, fogStrength = 0.8f };

    [Header("Landing")]
    [Tooltip("A full circle from the feet on touchdown. Strengths scale with how hard the landing was.")]
    public WaveShape landingBurst = new WaveShape { travel = 3f, duration = 0.5f, thickness = 0.7f, grassStrength = 0.4f, fogStrength = 1.5f };

    [Header("Fog flow (needs the fog material on the map)")]
    [Tooltip("Share of the fog's wind the fog marks drift with. 1 moves a hole with the fog around it.")]
    [Range(0f, 1f)] public float fogDrift = 1f;
    [Tooltip("How hard fog billowing in fills the stir, per unit of density it gains. 0 off.")]
    [Min(0f)] public float fogRefill = 10f;

    [Header("Fade (seconds for a full-strength mark to clear)")]
    [Min(0.05f)] public float grassFadeSeconds = 6f;
    [Min(0.05f)] public float fogFadeSeconds = 1.5f;
}

[Serializable]
public class WaveShape
{
    [Tooltip("Metres the ring travels: past the strike's reach for the strike wave, from the centre otherwise.")]
    [Min(0f)] public float travel = 1.5f;
    [Min(0.05f)] public float duration = 0.4f;
    [Tooltip("Width of the ring in metres.")]
    [Min(0.05f)] public float thickness = 0.5f;
    [Range(0f, 1f)] public float grassStrength = 0.3f;
    [Tooltip("Above 1 pushes and carves the fog harder than a sprint.")]
    [Range(0f, 2f)] public float fogStrength = 1f;
    [Tooltip("How fast strength drops with distance from where the wave started, reaching 0 at its full travel. " +
             "1 is a straight drop; higher keeps the punch near the source and thins the edge.")]
    [Range(0.25f, 4f)] public float falloff = 1.5f;
}
