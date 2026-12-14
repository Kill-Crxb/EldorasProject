using UnityEngine;

// Test-bay mover: carries its first child along a line, a sideways curve, a lobbed arc or a circle. A card fire (ModelledFire) is
// leaned against its travel; a VolumeFire needs nothing, its world-space circles trail on their own. Line, Curve and
// Arc restart from their start, like a projectile fired again; Circle orbits.
// Presentation only, on render time; real projectiles move through ProjectileBrain.

namespace CrabSystem
{
    public class FirePath : MonoBehaviour
    {
        public enum Shape { Line, Curve, Circle, Arc }

        // A jump bigger than this many times the speed is a restart, not travel, so the lean holds.
        private const float RestartJump = 3f;

        [SerializeField] private Shape shape;
        [Tooltip("Metres per second.")]
        [SerializeField] private float speed = 6f;
        [Tooltip("Start to end, metres (Line, Curve).")]
        [SerializeField] private float length = 7f;
        [Tooltip("How far the curve bows out sideways, or the arc climbs, at its middle, metres.")]
        [SerializeField] private float bend = 2.5f;
        [SerializeField] private float radius = 2.5f;
        [Tooltip("Metres the flame's top trails per metre per second of speed.")]
        [SerializeField] private float lean = 0.15f;
        [SerializeField] private float maxLean = 1.5f;
        [Tooltip("Line and Arc with a volume fire: seconds between the death burst and the next launch.")]
        [SerializeField] private float rest = 1.5f;

        private float distance;
        private Vector3 last;
        private Transform carried;
        private ModelledFire card;
        private VolumeFire volume;
        private float restLeft;

        private void OnEnable()
        {
            if (transform.childCount == 0)
            {
                Debug.LogError("[FirePath] Nothing to carry: give it a child fire.", this);
                enabled = false;
                return;
            }

            carried = transform.GetChild(0);
            card = carried.GetComponent<ModelledFire>();
            volume = carried.GetComponent<VolumeFire>();
            last = carried.position;
        }

        private void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (restLeft > 0)
            {
                Rest(dt);
                return;
            }

            distance += speed * dt;
            if (volume != null && shape != Shape.Circle && distance >= length)
            {
                Die();
                return;
            }

            carried.localPosition = Point();

            Vector3 velocity = (carried.position - last) / dt;
            last = carried.position;
            if (card == null) return;
            if (velocity.magnitude > speed * RestartJump) return;

            card.SetLean(Vector3.ClampMagnitude(-velocity * lean, maxLean));
        }

        // A volume projectile explodes where its path ends, burns out, then launches again from the start.
        private void Die()
        {
            distance = length * 0.9999f;
            carried.localPosition = Point();
            volume.Explode();
            restLeft = rest;
        }

        private void Rest(float dt)
        {
            restLeft -= dt;
            if (restLeft > 0) return;
            distance = 0f;
            carried.localPosition = Point();
            last = carried.position;
            volume.Relight();
        }

        private Vector3 Point()
        {
            if (shape == Shape.Circle)
            {
                float angle = distance / radius;
                return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            }

            float t = Mathf.Repeat(distance / length, 1f);
            float x = (t - 0.5f) * length;
            if (shape == Shape.Line) return new Vector3(x, 0f, 0f);

            // Quadratic bow peaking at `bend` halfway: sideways for a curve, upward for a lobbed arc.
            float bow = 4f * bend * t * (1f - t);
            if (shape == Shape.Arc) return new Vector3(x, bow, 0f);
            return new Vector3(x, 0f, bow);
        }
    }
}
