using Unity.Burst;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;

// Snap: animating on twos. Every step (1 / fps) the job keys the pose it is given; in between it holds that pose,
// so clips and procedural motion alike read as held key poses (decided 2026-10-25: one quantisation step at the end
// of the graph). The character root stays continuous, or the third person camera would judder.
//
// It holds bones (each humanoid bone's local rotation, and the hips' local position), not muscles: in this layered
// graph the humanoid muscles read back without a masked override layer's contribution, so a held muscle pose put the
// run cycle's arms over a block or cast on the move (2026-10-26). The hips are held with the rest, or the spine's
// counter-rotation stops cancelling them and the chest wobbles.
//
// The step clock runs at the Animator's speed, so a hit-stop (speed 0) holds. A forced key on the frame a freeze
// starts or ends puts the impact pose on screen at once rather than up to a step late.
//
// Tracked bones (the hands) report their world pose before and after the hold, so presentation that should follow
// the clip's continuous motion (the weapon trail) can see it under the held pose.
// control: [0] step seconds, [1] weight, [2] Animator speed, [3] key now.
// state: [0] time since the last key, [1] primed, [2] key count (read by ClothSnapHold), [3] evaluations.
// bones: [0] is the hips; the rest are the other humanoid bones being held.
// trackedPosition / trackedRotation: [0, n) live, [n, 2n) held, for the n tracked bones.

[BurstCompile]
public struct SnapLayerJob : IAnimationJob
{
    [ReadOnly] public NativeArray<TransformStreamHandle> bones;
    [ReadOnly] public NativeArray<TransformStreamHandle> tracked;
    [ReadOnly] public NativeArray<float> control;
    public NativeArray<Quaternion> heldRotation;
    public NativeArray<Vector3> heldHipsPosition;
    public NativeArray<Vector3> trackedPosition;
    public NativeArray<Quaternion> trackedRotation;
    public NativeArray<float> state;

    public void ProcessRootMotion(AnimationStream stream) { }

    public void ProcessAnimation(AnimationStream stream)
    {
        float step = control[0];
        state[0] += stream.deltaTime * control[2];
        state[3] += 1f;
        Track(stream, 0);

        if (state[1] == 0f || state[0] >= step || control[3] > 0f) Key(stream, step);
        else Hold(stream);

        Track(stream, tracked.Length);
    }

    // A long frame (a hitch) would leave the clock several steps behind; start the next step fresh instead.
    private void Key(AnimationStream stream, float step)
    {
        state[0] = state[0] >= step * 2f ? 0f : Mathf.Max(0f, state[0] - step);
        state[1] = 1f;
        state[2] += 1f;

        heldHipsPosition[0] = bones[0].GetLocalPosition(stream);
        for (int i = 0; i < bones.Length; i++)
            heldRotation[i] = bones[i].GetLocalRotation(stream);
    }

    private void Hold(AnimationStream stream)
    {
        float weight = control[1];
        if (weight <= 0f) return;

        for (int i = 0; i < bones.Length; i++)
            bones[i].SetLocalRotation(stream, PoseMath.Nlerp(bones[i].GetLocalRotation(stream), heldRotation[i], weight));

        bones[0].SetLocalPosition(stream, Vector3.Lerp(bones[0].GetLocalPosition(stream), heldHipsPosition[0], weight));
    }

    private void Track(AnimationStream stream, int offset)
    {
        for (int i = 0; i < tracked.Length; i++)
        {
            trackedPosition[offset + i] = tracked[i].GetPosition(stream);
            trackedRotation[offset + i] = tracked[i].GetRotation(stream);
        }
    }
}
