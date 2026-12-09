using CrabSystem;
using UnityEngine;

// Tuning for StealthSystem and StealthFade (staging, Stealth_Build.md).
//
// Stealth (S) is a D&D-style hide value: posture, plus Cunning, less a step per few points of load. A viewer sees
// it against their Preparation: hidden = (S − Preparation) ÷ span, 0 seen to 1 hidden. Detection rolls (later) are
// d20 + Preparation against DC 10 + S. Shadow (IsInShadow, +3) joins when light is built.

[CreateAssetMenu(menuName = "CrabSystem/Stealth/Stealth Profile", fileName = "StealthProfile_")]
public class StealthProfile : ScriptableObject
{
    [Header("Stealth (S)")]
    [Tooltip("S while standing. Cunning and load only count while crouched.")]
    public float standingStealth = 0f;

    [Tooltip("S from crouching, still.")]
    public float crouchStillStealth = 6f;

    [Tooltip("S from crouching while moving at Moving Speed or faster.")]
    public float crouchMovingStealth = 3f;

    [Tooltip("Speed (m/s) at which the crouched moving value fully applies; slower blends toward still.")]
    [Min(0.01f)] public float movingSpeed = 1.8f;

    [Tooltip("Adds to S while crouched, Stealth Per Point for each point.")]
    [IdRef(IdKind.Stat)] public string stealthStat = StatIds.Cunning;
    public float stealthPerPoint = 1f;

    [Tooltip("Takes 1 off S for every Load Per Step of this stat (light set 3, medium 6, heavy 12, plus the weapon).")]
    [IdRef(IdKind.Stat)] public string loadStat = "equip.load";
    [Min(1f)] public float loadPerStep = 3f;

    [Header("Seen")]
    [Tooltip("The viewer's stat that S is measured against.")]
    [IdRef(IdKind.Stat)] public string perceptionStat = StatIds.Preparation;

    [Tooltip("S above the viewer's Preparation that is fully hidden.")]
    [Min(1f)] public float span = 8f;

    [Tooltip("S at the start of a move that makes the move's hits roll with advantage (the Unseen fact).")]
    public float unseenAt = 6f;

    [Header("Easing")]
    [Tooltip("Seconds for S to climb the whole span.")]
    [Min(0f)] public float riseSeconds = 0.6f;

    [Tooltip("Seconds for S to drop the whole span. Short, so standing up shows you at once.")]
    [Min(0f)] public float fallSeconds = 0.15f;

    [Header("Look")]
    [Tooltip("Dither fade on your own character when fully hidden. 1 = no fade, 0 = gone.")]
    [Range(0f, 1f)] public float selfFadeFloor = 0.35f;

    [Tooltip("Dither fade on other characters when fully hidden from you.")]
    [Range(0f, 1f)] public float otherFadeFloor = 0.15f;

    [Tooltip("Chameleon on your own character when fully hidden. 0 = own colours, 1 = the background. Needs ChameleonFeature on the renderer.")]
    [Range(0f, 1f)] public float selfChameleon = 0.7f;

    [Tooltip("Chameleon on other characters when fully hidden from you.")]
    [Range(0f, 1f)] public float otherChameleon = 1f;
}
