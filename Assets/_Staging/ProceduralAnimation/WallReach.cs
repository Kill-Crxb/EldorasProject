using System;
using System.Collections.Generic;
using CrabSystem;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;

// Wall reach, the first procedural pass at wall movement (Procedural_Animation_Theory.md, stage 3). The main-thread half
// of WallReachJob: it puts hands and a foot on the real geometry the parkour moves touch, so they read without clips.
// Mantle, timed to the movement's mantle path: the body holds the pose it started in; both hands grip the lip and press
// as the body rises past it, letting go late or once out of reach; the feet scramble up the wall (the hang brace,
// following the body) until one steps up onto the top; and the torso pitches forward over the edge and back.
// Hang: the whole body holds the pose it caught the ledge in, so nothing under it moves; both hands grip the lip and
// each foot braces on the wall below its hip, at the first wall a ray finds from the brace height down.
// Wall jump: the foot nearer the wall plants on it at the kick, and the near hand pushes off it, both held briefly while
// the body leaves, so the leg straightens out of the kick.
// Touch: airborne beside a side wall within arm's reach, the near hand rests on it at shoulder height — the wall run's
// hand.
// Wall run: the feet take turns planting on the wall, one every half stride along it, each held where it landed for its
// share of the step, so the legs run along the face. The near foot goes first. The movement tips the model so the feet
// can reach; the air arms and the touch carry the arms.
// Run up: the feet take turns planting on the wall, one every half up stride of height, each held where it landed so the
// legs stretch under the rising body; near the top of the rise both hands reach up the face, ready for the lip.
// Air arms: off the ground the arms leave the jump clip and follow a pose of their own, swung forward and low on the
// way up and out to the sides for balance on the way down, on a spring so they lag and settle. A reach lets go into it
// rather than snapping back to the clip, and it hands back to the gait's arms on landing.
// Targets are world space and fixed when set, so a planted hand stays put while the body moves.
// Plain class inside ProceduralPoseModule, like FootPlanter; its fields show on the module.

[Serializable]
public class WallReach
{
    [Tooltip("Seconds a hand or foot takes to reach its target.")]
    [Min(0.01f)] [SerializeField] private float reachSeconds = 0.06f;

    [Tooltip("Seconds a hand or foot takes to let go.")]
    [Min(0.01f)] [SerializeField] private float releaseSeconds = 0.12f;

    [Tooltip("Gap kept between a palm and the surface it is on, metres.")]
    [Min(0f)] [SerializeField] private float palmGap = 0.03f;

    [Tooltip("Ankle to sole, so a foot on a wall keeps its ankle this far off it, metres.")]
    [Min(0f)] [SerializeField] private float soleHeight = 0.08f;

    [Header("Mantle")]
    [Tooltip("When through the mantle the hands let go, 0..1. Out of reach lets go sooner.")]
    [Range(0f, 1f)] [SerializeField] private float mantleHandsUntil = 0.8f;

    [Tooltip("When through the mantle the feet stop scrambling on the wall, 0..1.")]
    [Range(0f, 1f)] [SerializeField] private float mantleBraceUntil = 0.35f;

    [Tooltip("When through the mantle the right foot steps up onto the top, 0..1.")]
    [Range(0f, 1f)] [SerializeField] private float mantleStepAt = 0.35f;

    [Tooltip("How far past the edge, onto the top, the stepping foot lands, metres.")]
    [Min(0f)] [SerializeField] private float mantleStepInset = 0.2f;

    [Tooltip("Most the torso pitches forward over the edge, degrees, at the middle of the mantle.")]
    [Range(0f, 60f)] [SerializeField] private float mantleLean = 30f;

    [Tooltip("Half the gap between the hands along the lip, metres.")]
    [Min(0f)] [SerializeField] private float handSpread = 0.2f;

    [Tooltip("How far back from the edge the hands land on the top, metres. 0 grips the edge itself.")]
    [Min(0f)] [SerializeField] private float handInset;

    [Tooltip("Which way a reaching right elbow points, in the body's right, up, forward. The left mirrors it. " +
             "Out, down and back from the wall reads as hanging; zero leaves the bend the pose had.")]
    [SerializeField] private Vector3 elbowHint = new Vector3(1f, -0.6f, -0.4f);

    [Tooltip("Which way a placed right knee points, the same way. Forward and out keeps knees off the wall and up " +
             "on a step.")]
    [SerializeField] private Vector3 kneeHint = new Vector3(0.5f, 0.3f, 1f);

    [Tooltip("A hand lets go once the lip is this many arm lengths from its shoulder.")]
    [Range(1f, 1.5f)] [SerializeField] private float releaseStretch = 1.1f;

    [Header("Hang Brace")]
    [Tooltip("Highest a foot braces on the wall while hanging, above the body's root (the hang's feet), metres. " +
             "Higher bends the knees more; too high pushes them into the wall.")]
    [Min(0f)] [SerializeField] private float braceHeight = 0.3f;

    [Tooltip("How far below the brace height a foot keeps looking for wall before it gives up and hangs free, metres.")]
    [Min(0f)] [SerializeField] private float braceSearch = 0.3f;

    [Tooltip("Steps the search takes between the brace height and the bottom of the search.")]
    [Range(1, 6)] [SerializeField] private int braceSteps = 3;

    [Tooltip("Seconds a foot takes to find its brace, slower than a hand's reach so the legs settle onto the wall.")]
    [Min(0.01f)] [SerializeField] private float braceSeconds = 0.2f;

    [Tooltip("Farthest from the hip, out toward the wall, a foot looks for it, metres.")]
    [Min(0.1f)] [SerializeField] private float braceReach = 0.7f;

    [Header("Wall Kick")]
    [Tooltip("How long the foot and hand stay on the wall after a wall jump, seconds.")]
    [Min(0f)] [SerializeField] private float kickHoldSeconds = 0.1f;

    [Tooltip("How far above where the foot was it lands on the wall, metres.")]
    [Min(0f)] [SerializeField] private float kickFootRaise = 0.3f;

    [Header("Wall Touch")]
    [Tooltip("Airborne, the near hand touches a side wall closer to its shoulder than this many arm lengths. 0 = off.")]
    [Range(0f, 1f)] [SerializeField] private float touchReach = 0.9f;

    [Tooltip("How far ahead of the shoulder, along the way of travel, the hand lands, metres.")]
    [Min(0f)] [SerializeField] private float touchLead = 0.15f;

    [Header("Wall Run")]
    [Tooltip("Metres along the wall for a full step cycle, both feet.")]
    [Min(0.2f)] [SerializeField] private float wallStride = 1.6f;

    [Tooltip("Share of the cycle each foot stays planted on the wall, 0..1. Under 0.5 leaves a moment with both off.")]
    [Range(0.05f, 1f)] [SerializeField] private float wallPlantShare = 0.4f;

    [Tooltip("How high above the body's root a foot plants on the wall, metres.")]
    [SerializeField] private float wallStepHeight = 0.3f;

    [Tooltip("How far ahead of its hip, along the run, a foot plants, metres.")]
    [SerializeField] private float wallStepLead = 0.25f;

    [Tooltip("Farthest from the hip, out toward the wall, a foot looks for it, metres.")]
    [Min(0.1f)] [SerializeField] private float wallStepReach = 0.8f;

    [Tooltip("How much the air arms show while wall running, in place of Air Arms. Low lets the clip's arms through.")]
    [Range(0f, 1f)] [SerializeField] private float wallRunArms = 0.35f;

    [Header("Run Up")]
    [Tooltip("Metres of height for a full step cycle, both feet, running up a wall.")]
    [Min(0.2f)] [SerializeField] private float upStride = 0.8f;

    [Tooltip("Rising slower than this (m/s), near the top of a run up, the hands reach up the wall.")]
    [Min(0f)] [SerializeField] private float upReachSpeed = 2.5f;

    [Tooltip("How far above its shoulder a hand reaches up the wall, metres.")]
    [Min(0f)] [SerializeField] private float upReachHeight = 0.35f;

    [Header("Air Arms")]
    [Tooltip("How much the arms follow the air pose off the ground. 0 = the jump clip's arms.")]
    [Range(0f, 1f)] [SerializeField] private float airArms = 1f;

    [Tooltip("Right hand from its shoulder while rising fast, in the body's right, up, forward, metres. The left " +
             "hand mirrors it.")]
    [SerializeField] private Vector3 riseHand = new Vector3(0.12f, -0.25f, 0.3f);

    [Tooltip("Right hand from its shoulder while falling fast, the same way. The left hand mirrors it.")]
    [SerializeField] private Vector3 fallHand = new Vector3(0.42f, 0.05f, 0.08f);

    [Tooltip("Vertical speed (m/s) at or above which the arms are fully in the rise pose.")]
    [SerializeField] private float riseSpeed = 4f;

    [Tooltip("Vertical speed (m/s) at or below which the arms are fully in the fall pose.")]
    [SerializeField] private float fallSpeed = -4f;

    [Tooltip("How fast the arms swing to their pose, cycles per second.")]
    [Min(0.1f)] [SerializeField] private float armSpringFrequency = 3f;

    [Tooltip("How quickly the swing settles. Lower overshoots more; 1 settles without overshoot.")]
    [Range(0.05f, 1f)] [SerializeField] private float armSpringDamping = 0.5f;

    [Tooltip("Seconds the air pose takes to take over after leaving the ground.")]
    [Min(0.01f)] [SerializeField] private float airFadeSeconds = 0.12f;

    [Tooltip("Seconds the air pose takes to hand back to the gait's arms on landing.")]
    [Min(0.01f)] [SerializeField] private float landFadeSeconds = 0.15f;

    private const int LeftHand = 0;
    private const int RightHand = 1;
    private const int LeftFoot = 2;
    private const int RightFoot = 3;

    private struct Limb
    {
        public float Weight;
        public float HoldFrom;
        public float HoldUntil;
        public float Touch;
        public bool LetGoOutOfReach;
        public Vector3 Target;
        public Vector3 Fingers;
        public Vector3 Thumb;
    }

    private readonly Limb[] limbs = new Limb[WallReachJob.Limbs];
    private readonly Vector3[] airOffset = new Vector3[2];
    private readonly Vector3[] airSpeed = new Vector3[2];
    private readonly Vector3[] airTarget = new Vector3[2];
    private float air;
    private bool bracing;
    private bool capture;
    private float poseHold;
    private float poseUntil;
    private float braceUntil;
    private float mantleFrom;
    private float mantleUntil;
    private Vector3 braceNormal;
    private float wallPhase;
    private bool wasWallRunning;
    private float upPhase;
    private bool wasRunningUp;
    private NativeArray<TransformStreamHandle> pose;
    private NativeArray<Quaternion> held;
    private NativeArray<Vector3> heldHips;
    private NativeArray<TransformStreamHandle> torso;
    private NativeArray<TransformStreamHandle> bones;
    private NativeArray<TransformStreamHandle> hands;
    private NativeArray<float> control;
    private Transform body;
    private Transform leftShoulder;
    private Transform rightShoulder;
    private Transform leftWrist;
    private Transform rightWrist;
    private Transform leftAnkle;
    private Transform rightAnkle;
    private Transform leftHip;
    private Transform rightHip;
    private float armLength;

    private bool Bound => bones.IsCreated && bones.Length > 0;

    // What a bracing foot can stand on. Set by the module from the motor's collision layers.
    public LayerMask Walls { get; set; } = ~0;

    public WallReachJob Job()
    {
        return new WallReachJob
        {
            bones = bones, hands = hands, control = control, pose = pose, held = held, heldHips = heldHips, torso = torso
        };
    }

    // Shoulder, elbow, wrist and hip, knee, ankle per side. A model missing any of them gets no reach.
    public void Bind(Animator animator)
    {
        body = animator.transform;
        leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        leftWrist = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        rightWrist = animator.GetBoneTransform(HumanBodyBones.RightHand);
        air = 0f;
        leftAnkle = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        rightAnkle = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        leftHip = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        rightHip = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        Array.Clear(limbs, 0, limbs.Length);

        HumanBodyBones[] order =
        {
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot
        };

        bones = new NativeArray<TransformStreamHandle>(Handles(animator, order), Allocator.Persistent);
        hands = new NativeArray<TransformStreamHandle>(HandHandles(animator), Allocator.Persistent);
        control = new NativeArray<float>(WallReachJob.Size, Allocator.Persistent);
        pose = new NativeArray<TransformStreamHandle>(PoseHandles(animator), Allocator.Persistent);
        held = new NativeArray<Quaternion>(pose.Length, Allocator.Persistent);
        heldHips = new NativeArray<Vector3>(1, Allocator.Persistent);
        torso = new NativeArray<TransformStreamHandle>(TorsoHandles(animator), Allocator.Persistent);
        bracing = false;
        capture = false;
        poseHold = 0f;
        poseUntil = 0f;
        mantleUntil = 0f;

        Transform elbow = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        Transform wrist = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        armLength = Bound ? Vector3.Distance(leftShoulder.position, elbow.position) + Vector3.Distance(elbow.position, wrist.position) : 0f;
    }

    public void Dispose()
    {
        if (bones.IsCreated) bones.Dispose();
        if (hands.IsCreated) hands.Dispose();
        if (control.IsCreated) control.Dispose();
        if (pose.IsCreated) pose.Dispose();
        if (held.IsCreated) held.Dispose();
        if (heldHips.IsCreated) heldHips.Dispose();
        if (torso.IsCreated) torso.Dispose();
    }

    // lip: the edge (on the face, at the top's height); seconds: how long the movement's mantle takes.
    public void Mantle(Vector3 lip, Vector3 wallNormal, float seconds)
    {
        Vector3 into = -Flat(wallNormal);
        if (!Bound || into == Vector3.zero || seconds <= 0f) return;

        float now = Time.time;
        Grip(lip, wallNormal, now, now + seconds * mantleHandsUntil, true);
        HoldPose(wallNormal, now + seconds, now + seconds * mantleBraceUntil);
        mantleFrom = now;
        mantleUntil = now + seconds;

        Vector3 along = Vector3.Cross(Vector3.up, into);
        Vector3 step = lip + along * Vector3.Dot(rightHip.position - lip, along) + into * mantleStepInset
                       + Vector3.up * soleHeight;
        Hold(RightFoot, step, Vector3.zero, Vector3.zero, now + seconds * mantleStepAt, now + seconds, false);
    }

    public void Hang(Vector3 lip, Vector3 wallNormal)
    {
        Grip(lip, wallNormal, Time.time, float.PositiveInfinity, false);
        HoldPose(wallNormal, float.PositiveInfinity, float.PositiveInfinity);
    }

    // Drops every hold, so the hands fall back to the air pose. Called before any move that isn't a hang.
    public void LetGo()
    {
        for (int i = 0; i < limbs.Length; i++)
            limbs[i].HoldUntil = 0f;

        bracing = false;
        poseUntil = 0f;
        mantleUntil = 0f;
    }

    // The body holds the pose it has now until `until`, and the feet brace on the wall until `braceEnd`.
    private void HoldPose(Vector3 wallNormal, float until, float braceEnd)
    {
        braceNormal = Flat(wallNormal);
        bracing = braceNormal != Vector3.zero;
        braceUntil = braceEnd;
        poseUntil = until;
        capture = true;
    }

    // Both hands onto a lip, palms down and fingers over the edge, either side of the body's line.
    private void Grip(Vector3 edge, Vector3 wallNormal, float from, float until, bool letGoOutOfReach)
    {
        Vector3 into = -Flat(wallNormal);
        Vector3 along = Vector3.Cross(Vector3.up, into);
        if (!Bound || along == Vector3.zero) return;
        if (Vector3.Dot(along, body.right) < 0f) along = -along;

        Vector3 lip = edge + into * handInset + Vector3.up * palmGap;
        Vector3 centre = lip + along * Vector3.Dot(body.position - lip, along);
        Hold(LeftHand, centre - along * handSpread, into, Vector3.down, from, until, letGoOutOfReach);
        Hold(RightHand, centre + along * handSpread, into, Vector3.down, from, until, letGoOutOfReach);
    }

    // The foot nearer the wall plants on it a little above where it was, and the near hand pushes off at shoulder height.
    public void Kick(Vector3 point, Vector3 normal)
    {
        Vector3 away = Flat(normal);
        if (!Bound || away == Vector3.zero) return;

        bool leftFootNearer = Depth(leftAnkle, point, away) <= Depth(rightAnkle, point, away);
        Transform ankle = leftFootNearer ? leftAnkle : rightAnkle;
        Vector3 sole = OnWall(ankle.position, point, away, soleHeight) + Vector3.up * kickFootRaise;
        float now = Time.time;
        Hold(leftFootNearer ? LeftFoot : RightFoot, sole, Vector3.zero, Vector3.zero, now, now + kickHoldSeconds, false);

        bool leftHandNearer = Depth(leftShoulder, point, away) <= Depth(rightShoulder, point, away);
        Transform shoulder = leftHandNearer ? leftShoulder : rightShoulder;
        Vector3 palm = OnWall(shoulder.position, point, away, palmGap);
        Hold(leftHandNearer ? LeftHand : RightHand, palm, Vector3.up, -away, now, now + kickHoldSeconds, false);
    }

    // weight: the layer's own weight under the master. free: how much the body is left to movement (0 while a full-body
    // action plays), which only the touch follows; mantle and kick come from movement itself.
    public void Tick(float dt, float weight, float free, bool grounded, Vector3 velocity, ParkourAssistant parkour,
                     bool wallRunning, bool runningUp, Vector3 wallNormal)
    {
        if (!Bound) return;

        WallRun(dt, wallRunning, wallNormal, velocity);
        RunUp(dt, runningUp, wallNormal, velocity);

        if (bracing && Time.time >= braceUntil) bracing = false;

        LetGoOutOfReach(LeftHand, leftShoulder);
        LetGoOutOfReach(RightHand, rightShoulder);
        Touch(LeftHand, leftShoulder, parkour != null ? parkour.Left : default, grounded, velocity, free);
        Touch(RightHand, rightShoulder, parkour != null ? parkour.Right : default, grounded, velocity, free);
        ReachUp(LeftHand, leftShoulder, wallNormal, velocity.y, free);
        ReachUp(RightHand, rightShoulder, wallNormal, velocity.y, free);
        Brace(LeftFoot, leftHip);
        Brace(RightFoot, rightHip);

        float airGoal = grounded ? 0f : free;
        float airFade = airGoal > air ? airFadeSeconds : landFadeSeconds;
        bool leaving = air <= 0f && airGoal > 0f;
        air = Mathf.MoveTowards(air, airGoal, dt / airFade);
        AirArm(LeftHand, leftShoulder, leftWrist, -1f, velocity.y, dt, leaving);
        AirArm(RightHand, rightShoulder, rightWrist, 1f, velocity.y, dt, leaving);

        Vector3 right = body.right;
        control[0] = right.x;
        control[1] = right.y;
        control[2] = right.z;

        // The held pose is the one the body had, so it comes in whole on its first frame and only fades on the way out.
        poseHold = Time.time < poseUntil ? 1f : Mathf.MoveTowards(poseHold, 0f, dt / releaseSeconds);
        control[3] = poseHold * weight;
        control[4] = capture ? 1f : 0f;
        control[5] = elbowHint.x;
        control[6] = elbowHint.y;
        control[7] = elbowHint.z;
        control[8] = kneeHint.x;
        control[9] = kneeHint.y;
        control[10] = kneeHint.z;
        control[11] = MantleLean() * weight;
        capture = false;

        for (int i = 0; i < limbs.Length; i++)
        {
            Fade(i, dt);
            Write(i, weight);
        }
    }

    // Steps timed by distance along the wall, so a faster run steps faster. A foot that finds no wall just skips its step.
    private void WallRun(float dt, bool running, Vector3 wallNormal, Vector3 velocity)
    {
        Vector3 away = Flat(wallNormal);
        bool starting = running && !wasWallRunning;
        wasWallRunning = running;
        if (!running || away == Vector3.zero) return;

        if (starting) wallPhase = NearFootFirst(away);

        Vector3 run = Vector3.ProjectOnPlane(new Vector3(velocity.x, 0f, velocity.z), away);
        float speed = run.magnitude;
        float before = wallPhase;
        wallPhase += speed * dt / wallStride;

        if (Crossed(before, wallPhase, 0f)) PlantOnWall(LeftFoot, leftHip, away, run, speed, wallStride);
        if (Crossed(before, wallPhase, 0.5f)) PlantOnWall(RightFoot, rightHip, away, run, speed, wallStride);
    }

    // The wall run's steps turned upright: timed by height climbed, so a higher kick gets more steps.
    private void RunUp(float dt, bool running, Vector3 wallNormal, Vector3 velocity)
    {
        Vector3 away = Flat(wallNormal);
        bool starting = running && !wasRunningUp;
        wasRunningUp = running;
        if (!running || away == Vector3.zero) return;

        if (starting) upPhase = NearFootFirst(away);

        float speed = Mathf.Max(velocity.y, 0f);
        float before = upPhase;
        upPhase += speed * dt / upStride;

        if (Crossed(before, upPhase, 0f)) PlantOnWall(LeftFoot, leftHip, away, Vector3.up, speed, upStride);
        if (Crossed(before, upPhase, 0.5f)) PlantOnWall(RightFoot, rightHip, away, Vector3.up, speed, upStride);
    }

    // A phase just short of the near foot's step, so it lands on the first frame.
    private float NearFootFirst(Vector3 away)
    {
        return Depth(rightHip, body.position - away, away) < Depth(leftHip, body.position - away, away) ? 0.499f : -0.001f;
    }

    // Near the top of a run up, a hand reaches up the face above its shoulder, palm on it and fingers up.
    private void ReachUp(int hand, Transform shoulder, Vector3 wallNormal, float verticalSpeed, float free)
    {
        Vector3 away = Flat(wallNormal);
        if (!wasRunningUp || away == Vector3.zero || Holding(hand)) return;
        if (verticalSpeed > upReachSpeed) return;

        Vector3 from = shoulder.position + Vector3.up * upReachHeight;
        if (!Physics.Raycast(from, -away, out RaycastHit hit, armLength, Walls, QueryTriggerInteraction.Ignore)) return;

        limbs[hand].Target = hit.point + away * palmGap;
        limbs[hand].Fingers = Vector3.up;
        limbs[hand].Thumb = Thumb(hand, -away, Vector3.up);
        limbs[hand].Touch = free;
    }

    private static bool Crossed(float before, float after, float at)
    {
        return Mathf.Floor(before - at) != Mathf.Floor(after - at);
    }

    private void PlantOnWall(int foot, Transform hip, Vector3 away, Vector3 run, float speed, float stride)
    {
        Vector3 ahead = run.sqrMagnitude > 0.0001f ? run.normalized * wallStepLead : Vector3.zero;
        Vector3 from = new Vector3(hip.position.x, body.position.y + wallStepHeight, hip.position.z) + ahead;
        if (!Physics.Raycast(from, -away, out RaycastHit hit, wallStepReach, Walls, QueryTriggerInteraction.Ignore)) return;

        float now = Time.time;
        float planted = wallPlantShare * stride / Mathf.Max(speed, 0.5f);
        Hold(foot, hit.point + away * soleHeight, Vector3.zero, Vector3.zero, now, now + planted, false);
    }

    // Forward over the edge and back: none at the start and end of the mantle, the most at its middle.
    private float MantleLean()
    {
        float now = Time.time;
        if (now >= mantleUntil) return 0f;

        float t = Mathf.InverseLerp(mantleFrom, mantleUntil, now);
        return Mathf.Sin(t * Mathf.PI) * mantleLean;
    }

    private void Hold(int limb, Vector3 target, Vector3 fingers, Vector3 palm, float from, float until, bool letGoOutOfReach)
    {
        limbs[limb].Target = target;
        limbs[limb].Fingers = fingers;
        limbs[limb].Thumb = Thumb(limb, palm, fingers);
        limbs[limb].HoldFrom = from;
        limbs[limb].HoldUntil = until;
        limbs[limb].LetGoOutOfReach = letGoOutOfReach;
    }

    private bool Holding(int limb)
    {
        float now = Time.time;
        return now >= limbs[limb].HoldFrom && now < limbs[limb].HoldUntil;
    }

    private void LetGoOutOfReach(int hand, Transform shoulder)
    {
        if (!limbs[hand].LetGoOutOfReach || !Holding(hand)) return;
        if (Vector3.Distance(shoulder.position, limbs[hand].Target) > armLength * releaseStretch) limbs[hand].HoldUntil = 0f;
    }

    // The near hand rests on a side wall, palm on it and fingers up, a little ahead along the way of travel.
    private void Touch(int hand, Transform shoulder, ParkourContact wall, bool grounded, Vector3 velocity, float free)
    {
        limbs[hand].Touch = 0f;
        if (grounded || !wall.Detected || Holding(hand)) return;

        Vector3 away = Flat(wall.Normal);
        float depth = Depth(shoulder, wall.Point, away);
        if (away == Vector3.zero || depth <= 0f || depth > armLength * touchReach) return;

        Vector3 along = Vector3.ProjectOnPlane(Flat(velocity), away);
        limbs[hand].Target = OnWall(shoulder.position, wall.Point, away, palmGap) + along * touchLead;
        limbs[hand].Fingers = Vector3.up;
        limbs[hand].Thumb = Thumb(hand, -away, Vector3.up);
        limbs[hand].Touch = free;
    }

    // The hand's place from its shoulder, in the body's frame, springs toward the rise or fall pose by vertical speed.
    // On leaving the ground it starts from where the clip has the hand, so the arms swing out of the jump rather than
    // jump to the pose.
    private void AirArm(int hand, Transform shoulder, Transform wrist, float side, float verticalSpeed, float dt, bool leaving)
    {
        Quaternion frame = body.rotation;
        if (leaving)
        {
            airOffset[hand] = Quaternion.Inverse(frame) * (wrist.position - shoulder.position);
            airSpeed[hand] = Vector3.zero;
        }

        // On a wall the arms hold the rise pose, forward and low like running, rather than flaring out as the run falls.
        float fall = wasWallRunning ? 0f : Mathf.InverseLerp(riseSpeed, fallSpeed, verticalSpeed);
        Vector3 pose = Vector3.Lerp(riseHand, fallHand, fall);
        pose.x *= side;

        float step = Mathf.Min(dt, 0.05f);
        float omega = 2f * Mathf.PI * armSpringFrequency;
        airSpeed[hand] += (omega * omega * (pose - airOffset[hand]) - 2f * armSpringDamping * omega * airSpeed[hand]) * step;
        airOffset[hand] += airSpeed[hand] * step;
        airTarget[hand] = shoulder.position + frame * airOffset[hand];
    }

    // A hanging foot looks straight out from its hip at the wall, from the brace height down, and plants on the first
    // face it finds. Worked out every frame while the body eases into the hang; it stops moving once the body does.
    private void Brace(int foot, Transform hip)
    {
        limbs[foot].Touch = 0f;
        if (!bracing || Holding(foot)) return;

        float root = body.position.y;
        for (int i = 0; i < braceSteps; i++)
        {
            float t = braceSteps > 1 ? i / (float)(braceSteps - 1) : 0f;
            Vector3 from = new Vector3(hip.position.x, root + braceHeight - braceSearch * t, hip.position.z);
            if (!Physics.Raycast(from, -braceNormal, out RaycastHit hit, braceReach, Walls, QueryTriggerInteraction.Ignore))
                continue;

            limbs[foot].Target = hit.point + braceNormal * soleHeight;
            limbs[foot].Fingers = Vector3.zero;
            limbs[foot].Touch = 1f;
            return;
        }
    }

    private void Fade(int limb, float dt)
    {
        float goal = Holding(limb) ? 1f : limbs[limb].Touch;
        float reach = limb >= LeftFoot && bracing ? braceSeconds : reachSeconds;
        float seconds = goal > limbs[limb].Weight ? reach : releaseSeconds;
        limbs[limb].Weight = Mathf.MoveTowards(limbs[limb].Weight, goal, dt / seconds);
    }

    private void Write(int limb, float weight)
    {
        int o = WallReachJob.Globals + limb * WallReachJob.Stride;
        Limb l = limbs[limb];

        // A hand blends clip → air pose → reach target. One pull toward one target does both: the combined weight, and
        // the two targets mixed by how much of the pull each one owns.
        float a = limb < 2 ? air * (wasWallRunning ? wallRunArms : airArms) : 0f;
        float combined = 1f - (1f - a) * (1f - l.Weight);
        Vector3 target = combined > 0f && a > 0f
            ? (airTarget[limb] * (a * (1f - l.Weight)) + l.Target * l.Weight) / combined
            : l.Target;

        control[o] = combined * weight;
        control[o + 1] = target.x;
        control[o + 2] = target.y;
        control[o + 3] = target.z;
        control[o + 4] = l.Fingers.x;
        control[o + 5] = l.Fingers.y;
        control[o + 6] = l.Fingers.z;
        control[o + 7] = l.Thumb.x;
        control[o + 8] = l.Thumb.y;
        control[o + 9] = l.Thumb.z;
        control[o + 10] = l.Fingers != Vector3.zero ? l.Weight * weight : 0f;
    }

    // With the fingers one way and the palm facing another, the right thumb points along palm × fingers, the left
    // the other way.
    private static Vector3 Thumb(int limb, Vector3 palm, Vector3 fingers)
    {
        Vector3 thumb = Vector3.Cross(palm, fingers);
        return limb == RightHand ? thumb : -thumb;
    }

    // How far a bone stands out from the wall.
    private static float Depth(Transform bone, Vector3 point, Vector3 away)
    {
        return Vector3.Dot(bone.position - point, away);
    }

    // A position moved onto the wall's plane, then back off it by a gap.
    private static Vector3 OnWall(Vector3 position, Vector3 point, Vector3 away, float gap)
    {
        return position - away * (Vector3.Dot(position - point, away) - gap);
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.zero;
    }

    private static TransformStreamHandle[] Handles(Animator animator, HumanBodyBones[] order)
    {
        var handles = new TransformStreamHandle[order.Length];
        for (int i = 0; i < order.Length; i++)
        {
            Transform t = animator.GetBoneTransform(order[i]);
            if (t == null) return new TransformStreamHandle[0];
            handles[i] = animator.BindStreamTransform(t);
        }

        return handles;
    }

    private static TransformStreamHandle[] TorsoHandles(Animator animator)
    {
        var handles = new List<TransformStreamHandle>();
        HumanBodyBones[] spine = { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest };
        foreach (var bone in spine)
        {
            Transform t = animator.GetBoneTransform(bone);
            if (t != null) handles.Add(animator.BindStreamTransform(t));
        }

        return handles.ToArray();
    }

    // The hips first (its position is held too), then every other mapped humanoid bone.
    private static TransformStreamHandle[] PoseHandles(Animator animator)
    {
        Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        if (hips == null) return new TransformStreamHandle[0];

        var handles = new List<TransformStreamHandle> { animator.BindStreamTransform(hips) };
        for (var bone = HumanBodyBones.LeftUpperLeg; bone < HumanBodyBones.LastBone; bone++)
        {
            Transform t = animator.GetBoneTransform(bone);
            if (t != null) handles.Add(animator.BindStreamTransform(t));
        }

        return handles.ToArray();
    }

    // A finger (index, or middle on a model with merged fingers) and the thumb per hand, for aiming the palm.
    private static TransformStreamHandle[] HandHandles(Animator animator)
    {
        Transform leftFinger = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
        Transform rightFinger = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
        if (leftFinger == null) leftFinger = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
        if (rightFinger == null) rightFinger = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        Transform leftThumb = animator.GetBoneTransform(HumanBodyBones.LeftThumbProximal);
        Transform rightThumb = animator.GetBoneTransform(HumanBodyBones.RightThumbProximal);

        bool complete = leftFinger != null && rightFinger != null && leftThumb != null && rightThumb != null;
        if (!complete) return new TransformStreamHandle[0];

        return new[]
        {
            animator.BindStreamTransform(leftFinger), animator.BindStreamTransform(leftThumb),
            animator.BindStreamTransform(rightFinger), animator.BindStreamTransform(rightThumb)
        };
    }
}
