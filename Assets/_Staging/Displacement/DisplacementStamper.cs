using System.Collections.Generic;
using CrabSystem;
using UnityEngine;

// Marks the displacement field as this transform moves. Strength comes from
// smoothed horizontal speed through the profile's curve, so standing still
// leaves nothing and a walk only presses lightly; nothing is marked while
// airborne. Also forwards this fighter's melee strikes and landings, so each
// sends a wave through the fog and grass. Goes on the character root; the
// player's stamper is what the map centres on.
public class DisplacementStamper : MonoBehaviour
{
    [SerializeField, Min(0.05f)] float radius = 0.6f;

    static readonly List<DisplacementStamper> active = new List<DisplacementStamper>();
    public static IReadOnlyList<DisplacementStamper> Active => active;

    ControllerBrain brain;
    StrikeHandler strikes;
    LandingImpactSystem landing;
    Vector3 lastPosition;
    float speed;

    public float Radius => radius;
    public bool IsPlayer => brain != null && brain.IsPlayer;

    void Awake()
    {
        brain = GetComponentInParent<ControllerBrain>();
    }

    void OnEnable()
    {
        lastPosition = transform.position;
        speed = 0f;
        active.Add(this);

        if (brain == null) return;
        if (brain.IsLoaded) HookBrain();
        else brain.OnLoaded += HookBrain;
    }

    void OnDisable()
    {
        active.Remove(this);
        if (brain != null) brain.OnLoaded -= HookBrain;
        if (strikes != null) strikes.OnStrike -= HandleStrike;
        if (landing != null) landing.OnLanded -= HandleLanded;
        strikes = null;
        landing = null;
    }

    // The strike handler is built in AbilitySystem.LateInitialize, so wait for the brain to load.
    void HookBrain()
    {
        brain.OnLoaded -= HookBrain;
        AbilitySystem abilities = brain.GetModule<AbilitySystem>();
        strikes = abilities != null ? abilities.Strikes : null;
        landing = brain.GetModule<LandingImpactSystem>();
        if (strikes != null) strikes.OnStrike += HandleStrike;
        if (landing != null) landing.OnLanded += HandleLanded;
    }

    void HandleStrike(StrikeArea area)
    {
        DisplacementMap.Strike(area);
    }

    void HandleLanded(float strength)
    {
        DisplacementMap.Land(transform.position, strength);
    }

    // Returns the mark strength for this frame; segment is last xz to current xz.
    public float Advance(DisplacementProfile profile, float dt, out Vector4 segment)
    {
        Vector3 from = lastPosition;
        Vector3 to = transform.position;
        lastPosition = to;

        float step = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(to.x, to.z));
        bool teleported = step > profile.teleportDistance;
        if (teleported) from = to;

        float rawSpeed = teleported ? 0f : step / dt;
        speed = Mathf.Lerp(speed, rawSpeed, 1f - Mathf.Exp(-dt / profile.speedSmoothing));

        segment = new Vector4(from.x, from.z, to.x, to.z);
        if (brain != null && !brain.IsGrounded) return 0f;
        return profile.strengthBySpeed.Evaluate(speed);
    }
}
