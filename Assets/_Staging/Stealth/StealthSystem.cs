using CrabSystem;
using UnityEngine;

// StealthSystem (staging, Stealth_Build.md)
//
// Attach to: a child of the character's brain, like the other modules.
//
// How hidden this character is. Stealth is S (StealthProfile), eased toward its target on the entity clock. Gameplay
// state, read by StealthFade now and by NPC detection later. Crouch is a posture StateMachineModule owns (Ctrl,
// through ParkourLocomotionHandler); this only reads it.
//
// A move gives you away: S drops to 0 for as long as an ability runs. If S was at Unseen At when the move started,
// the Unseen fact is up for that move and its hits roll with advantage (DamageSystem). This is the one writer of
// Unseen. A projectile landing after the move ends gets no advantage.
//
// The local player's StealthSystem is Local, so StealthFade can measure other characters against its Preparation.

public class StealthSystem : MonoBehaviour, IBrainModule
{
    [SerializeField] private StealthProfile profile;

    private ControllerBrain brain;
    private StateMachineModule stateMachine;
    private MovementSystem movement;
    private StatSystem stats;
    private Blackboard facts;
    private bool wasActing;

    public static StealthSystem Local { get; private set; }

    public bool IsEnabled { get; set; } = true;

    public StealthProfile Profile => profile;

    public float Stealth { get; private set; }

    public float Perception => profile != null ? Stat(profile.perceptionStat) : 0f;

    public void Initialize(ControllerBrain controllerBrain)
    {
        brain = controllerBrain;
        stateMachine = brain.GetModule<StateMachineModule>();
        movement = brain.Movement;
        stats = brain.Stats;
        facts = brain.Blackboard;
        if (brain.IsLocal) Local = this;

        if (profile == null) Debug.LogError($"[StealthSystem] {brain.name} has no StealthProfile.", this);
    }

    public void UpdateModule()
    {
        if (profile == null) return;

        bool acting = facts != null && facts.GetBool(BlackboardKey.IsExecutingAbility);
        if (acting && !wasActing) SetUnseen(Stealth >= profile.unseenAt);
        if (!acting && wasActing) SetUnseen(false);
        wasActing = acting;

        if (acting)
        {
            Stealth = 0f;
            return;
        }

        float target = TargetStealth();
        float seconds = target > Stealth ? profile.riseSeconds : profile.fallSeconds;
        float step = seconds > 0f ? profile.span * brain.Clock.Delta / seconds : float.MaxValue;
        Stealth = Mathf.MoveTowards(Stealth, target, step);
    }

    // 0 seen to 1 hidden, from a viewer with this perception.
    public float HiddenFrom(float perception)
    {
        return profile != null ? Mathf.Clamp01((Stealth - perception) / profile.span) : 0f;
    }

    private void OnDisable()
    {
        if (Local == this) Local = null;
        SetUnseen(false);
    }

    private float TargetStealth()
    {
        bool crouched = stateMachine != null && stateMachine.IsInPostureState(PostureState.Crouching);
        if (!crouched) return profile.standingStealth;

        float speed = movement != null ? movement.Speed : 0f;
        float posture = Mathf.Lerp(profile.crouchStillStealth, profile.crouchMovingStealth, speed / profile.movingSpeed);
        float load = Mathf.Floor(Stat(profile.loadStat) / profile.loadPerStep);
        return Mathf.Max(0f, posture + Stat(profile.stealthStat) * profile.stealthPerPoint - load);
    }

    private void SetUnseen(bool unseen)
    {
        if (facts != null) facts.SetBool(BlackboardKey.Unseen, unseen);
    }

    private float Stat(string statId)
    {
        return stats != null ? stats.GetValue(statId) : 0f;
    }
}
