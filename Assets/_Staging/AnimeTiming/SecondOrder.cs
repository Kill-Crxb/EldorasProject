using UnityEngine;

// Second-order dynamics (t3ssel8r, "Giving Personality to Procedural Animations using Math"; stable form after the
// Andicraft gist) for follow-through and overshoot. f = frequency in Hz, z = damping (under 1 overshoots), r =
// response (over 1 overshoots on the way in, under 0 anticipates). Updated only on a StepClock's ticks with the
// held step, it lands its overshoot in two or three held poses, the anime way.

namespace CrabSystem
{
    public struct SecondOrder
    {
        private float k1;
        private float k2;
        private float k3;
        private Vector3 xp;
        private Vector3 y;
        private Vector3 yd;

        public SecondOrder(float f, float z, float r, Vector3 x0)
        {
            float w = 2f * Mathf.PI * f;
            k1 = z / (Mathf.PI * f);
            k2 = 1f / (w * w);
            k3 = r * z / w;
            xp = x0;
            y = x0;
            yd = Vector3.zero;
        }

        public Vector3 Value => y;

        public Vector3 Update(float dt, Vector3 x)
        {
            if (dt <= 0f) return y;

            Vector3 xd = (x - xp) / dt;
            xp = x;
            float k2Stable = Mathf.Max(k2, dt * dt / 2f + dt * k1 / 2f, dt * k1);
            y += dt * yd;
            yd += dt * (x + k3 * xd - y - k1 * yd) / k2Stable;
            return y;
        }
    }
}
