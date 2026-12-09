using UnityEngine;
using UnityEngine.Animations;

// Pose maths the Burst-compiled animation jobs share. Quaternion.Slerp, Lerp, AngleAxis and FromToRotation are native
// calls Burst can't compile, so they are written out here.

public static class PoseMath
{
    // Matches slerp at t 0 and 1; between, close enough for neighbouring poses and layer weights.
    public static Quaternion Nlerp(Quaternion from, Quaternion to, float t)
    {
        float dot = from.x * to.x + from.y * to.y + from.z * to.z + from.w * to.w;
        float sign = dot < 0f ? -1f : 1f;

        float x = from.x + (to.x * sign - from.x) * t;
        float y = from.y + (to.y * sign - from.y) * t;
        float z = from.z + (to.z * sign - from.z) * t;
        float w = from.w + (to.w * sign - from.w) * t;
        float length = Mathf.Sqrt(x * x + y * y + z * z + w * w);

        return new Quaternion(x / length, y / length, z / length, w / length);
    }

    // Rotation by an angle in radians about a unit axis.
    public static Quaternion AxisAngle(Vector3 axis, float radians)
    {
        float sin = Mathf.Sin(radians * 0.5f);
        return new Quaternion(axis.x * sin, axis.y * sin, axis.z * sin, Mathf.Cos(radians * 0.5f));
    }

    // The shortest rotation taking one direction onto another.
    public static Quaternion FromTo(Vector3 from, Vector3 to)
    {
        Vector3 f = from.normalized;
        Vector3 t = to.normalized;
        float dot = Vector3.Dot(f, t);

        if (dot < -0.9999f)
        {
            Vector3 axis = Vector3.Cross(Vector3.right, f);
            if (axis.sqrMagnitude < 0.0001f) axis = Vector3.Cross(Vector3.up, f);
            return AxisAngle(axis.normalized, Mathf.PI);
        }

        Vector3 c = Vector3.Cross(f, t);
        float x = c.x, y = c.y, z = c.z, w = 1f + dot;
        float length = Mathf.Sqrt(x * x + y * y + z * z + w * w);
        return new Quaternion(x / length, y / length, z / length, w / length);
    }

    // Two-bone IK (hip, knee, ankle or shoulder, elbow, wrist): bends the middle joint in the plane the pose already bends
    // it in so the end can reach the target, then swings the upper bone to point it there. straightAxis is the bend axis
    // when the limb is held straight and has no plane of its own. Only rotations change; the end bone's world rotation
    // follows its parents, so callers put it back if it should stay.
    public static void TwoBone(AnimationStream stream, TransformStreamHandle upper, TransformStreamHandle middle,
                               TransformStreamHandle end, Vector3 target, Vector3 straightAxis)
    {
        Vector3 a = upper.GetPosition(stream);
        Vector3 b = middle.GetPosition(stream);
        Vector3 c = end.GetPosition(stream);

        float ab = (b - a).magnitude;
        float bc = (c - b).magnitude;
        float at = Mathf.Min((target - a).magnitude, (ab + bc) * 0.999f);

        Vector3 axis = Vector3.Cross(b - a, c - b);
        if (axis.sqrMagnitude < 1e-8f) axis = straightAxis;

        float bend = Triangle((c - a).magnitude, ab, bc) - Triangle(at, ab, bc);
        middle.SetRotation(stream, AxisAngle(axis.normalized, bend) * middle.GetRotation(stream));

        c = end.GetPosition(stream);
        upper.SetRotation(stream, FromTo(c - a, target - a) * upper.GetRotation(stream));
    }

    // The angle at the middle joint for an upper-to-end distance, from the two bone lengths.
    private static float Triangle(float opposite, float side1, float side2)
    {
        float cos = (side1 * side1 + side2 * side2 - opposite * opposite) / (2f * side1 * side2);
        return Mathf.Acos(Mathf.Clamp(cos, -1f, 1f));
    }

    // Turns a solved limb about the line from its root to its end so the middle joint (elbow, knee) points along hint,
    // leaving the end where it is. weight 0 keeps the bend the pose gave it.
    public static void Swivel(AnimationStream stream, TransformStreamHandle upper, TransformStreamHandle middle,
                              Vector3 end, Vector3 hint, float weight)
    {
        Vector3 a = upper.GetPosition(stream);
        Vector3 axis = (end - a).normalized;
        Vector3 bent = middle.GetPosition(stream) - a;
        Vector3 from = bent - axis * Vector3.Dot(bent, axis);
        Vector3 to = hint - axis * Vector3.Dot(hint, axis);
        if (from.sqrMagnitude < 1e-8f || to.sqrMagnitude < 1e-8f) return;

        // Opposite ways round, FromTo's pick of axis need not be the limb's, and would move the end.
        bool opposite = Vector3.Dot(from.normalized, to.normalized) < -0.999f;
        Quaternion turn = opposite ? AxisAngle(axis, Mathf.PI) : FromTo(from, to);
        upper.SetRotation(stream, Nlerp(Quaternion.identity, turn, weight) * upper.GetRotation(stream));
    }
}
