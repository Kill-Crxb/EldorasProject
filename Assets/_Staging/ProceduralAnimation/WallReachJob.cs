using Unity.Burst;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;

// Wall reach (WallReach plans it). Runs after head look and before snap, so a hand on a ledge or a foot on a wall is
// held in step with the rest of the body.
// Each limb is a two-bone IK pulled toward its target by its weight (for a hand, the air pose and any reach together).
// A hand can also be aimed: its fingers turned to a direction and rolled so the thumb points the way asked, which is
// what puts a palm flat on a lip or a wall. Feet keep their animated rotation.
// Pose hold: while hanging, the whole body is held at the pose it had when it caught the ledge (every bone's local
// rotation and the hips' local position), so the fall clip under it can't move it. The limbs are then placed on top.
// Elbows and knees: a placed limb is turned about its root-to-end line so the middle joint points along a hint (elbows
// out, down, back from the wall; knees forward and out) rather than wherever the held or played pose had it bending.
// Torso lean: the spine bones pitch forward about the body's right by a total angle, shared between them, before the
// limbs are placed, so the arms reach from the leaned shoulders.
// control: [0..2] the body's right (world), the bend axis for a limb the animation holds straight; [3] pose hold
// weight; [4] capture the pose this frame; [5..7] the right elbow's hint in the body's right, up, forward (the left
// mirrors it); [8..10] the right knee's, the same way; [11] torso lean, degrees; per limb from Globals + limb * Stride: +0 weight, +1..3 target,
// +4..6 fingers, +7..9 thumb, +10 aim weight.
// bones: per limb upper, middle, end, in the order left hand, right hand, left foot, right foot.
// hands: left index or middle finger, left thumb, right finger, right thumb; empty when the model has no fingers.
// pose: the hips first, then every other mapped humanoid bone; held: their held rotations, and the hips' position last.
// torso: spine, chest and upper chest, those the model has.

[BurstCompile]
public struct WallReachJob : IAnimationJob
{
    public const int Limbs = 4;
    public const int Stride = 11;
    public const int Globals = 12;
    public const int Size = Globals + Limbs * Stride;

    [ReadOnly] public NativeArray<TransformStreamHandle> bones;
    [ReadOnly] public NativeArray<TransformStreamHandle> hands;
    [ReadOnly] public NativeArray<float> control;
    [ReadOnly] public NativeArray<TransformStreamHandle> pose;
    public NativeArray<Quaternion> held;
    public NativeArray<Vector3> heldHips;
    [ReadOnly] public NativeArray<TransformStreamHandle> torso;

    public void ProcessRootMotion(AnimationStream stream) { }

    public void ProcessAnimation(AnimationStream stream)
    {
        if (bones.Length < Limbs * 3) return;

        if (control[4] > 0f) Capture(stream);
        if (control[3] > 0f) Hold(stream, control[3]);
        if (control[11] != 0f) Lean(stream);

        for (int limb = 0; limb < Limbs; limb++)
            Reach(stream, limb);
    }

    private void Reach(AnimationStream stream, int limb)
    {
        int o = Globals + limb * Stride;
        float weight = control[o];
        if (weight <= 0f) return;

        TransformStreamHandle upper = bones[limb * 3];
        TransformStreamHandle middle = bones[limb * 3 + 1];
        TransformStreamHandle end = bones[limb * 3 + 2];

        Quaternion animated = end.GetRotation(stream);
        Vector3 target = new Vector3(control[o + 1], control[o + 2], control[o + 3]);
        Vector3 reached = Vector3.Lerp(end.GetPosition(stream), target, weight);

        // Arms bend the elbow forward, legs the knee back, so a straight limb bends about the body's right either way.
        Vector3 right = new Vector3(control[0], control[1], control[2]);
        PoseMath.TwoBone(stream, upper, middle, end, reached, limb < 2 ? -right : right);
        PoseMath.Swivel(stream, upper, middle, end.GetPosition(stream), Hint(right, limb), weight);
        end.SetRotation(stream, animated);

        float aim = control[o + 10];
        if (limb < 2 && aim > 0f && hands.Length == 4)
            Aim(stream, end, hands[limb * 2], hands[limb * 2 + 1], o, aim);
    }

    // Hands use the elbow hint, feet the knee hint; left limbs mirror across the body.
    private Vector3 Hint(Vector3 right, int limb)
    {
        int h = limb < 2 ? 5 : 8;
        float side = limb % 2 == 0 ? -1f : 1f;
        Vector3 forward = Vector3.Cross(right, Vector3.up);
        return right * (control[h] * side) + Vector3.up * control[h + 1] + forward * control[h + 2];
    }

    private void Lean(AnimationStream stream)
    {
        if (torso.Length == 0) return;

        Vector3 right = new Vector3(control[0], control[1], control[2]);
        Quaternion share = PoseMath.AxisAngle(right, control[11] * Mathf.Deg2Rad / torso.Length);
        for (int i = 0; i < torso.Length; i++)
            torso[i].SetRotation(stream, share * torso[i].GetRotation(stream));
    }

    private void Capture(AnimationStream stream)
    {
        for (int i = 0; i < pose.Length; i++)
            held[i] = pose[i].GetLocalRotation(stream);

        if (pose.Length > 0) heldHips[0] = pose[0].GetLocalPosition(stream);
    }

    private void Hold(AnimationStream stream, float weight)
    {
        for (int i = 0; i < pose.Length; i++)
            pose[i].SetLocalRotation(stream, PoseMath.Nlerp(pose[i].GetLocalRotation(stream), held[i], weight));

        if (pose.Length > 0)
            pose[0].SetLocalPosition(stream, Vector3.Lerp(pose[0].GetLocalPosition(stream), heldHips[0], weight));
    }

    // Fingers onto their direction first, then a roll about them that brings the thumb round.
    private void Aim(AnimationStream stream, TransformStreamHandle hand, TransformStreamHandle finger,
                     TransformStreamHandle thumb, int o, float weight)
    {
        Vector3 fingers = new Vector3(control[o + 4], control[o + 5], control[o + 6]);
        Vector3 thumbGoal = new Vector3(control[o + 7], control[o + 8], control[o + 9]);
        Quaternion animated = hand.GetRotation(stream);
        Vector3 wrist = hand.GetPosition(stream);

        Quaternion point = PoseMath.FromTo(finger.GetPosition(stream) - wrist, fingers);
        hand.SetRotation(stream, point * animated);

        Vector3 side = Flatten(thumb.GetPosition(stream) - wrist, fingers);
        Vector3 sideGoal = Flatten(thumbGoal, fingers);
        Quaternion roll = side.sqrMagnitude > 1e-8f && sideGoal.sqrMagnitude > 1e-8f
            ? PoseMath.FromTo(side, sideGoal)
            : Quaternion.identity;

        hand.SetRotation(stream, PoseMath.Nlerp(animated, roll * point * animated, weight));
    }

    // The part of a vector square to a unit-length axis.
    private static Vector3 Flatten(Vector3 v, Vector3 axis)
    {
        Vector3 n = axis.normalized;
        return v - n * Vector3.Dot(v, n);
    }
}
