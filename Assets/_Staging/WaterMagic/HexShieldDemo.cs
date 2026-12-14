using UnityEngine;

// Bay demo: hits a HexShield at random points every interval, sometimes twice in quick succession so overlapping hits
// can be judged. A sphere is hit on the side facing the main camera; a wall (faceCamera off) on its front, local -Z.

namespace CrabSystem
{
    [RequireComponent(typeof(HexShield))]
    public class HexShieldDemo : MonoBehaviour
    {
        [SerializeField] private float interval = 1.4f;
        [Tooltip("Chance of a second hit shortly after the first.")]
        [SerializeField, Range(0f, 1f)] private float doubleChance = 0.35f;
        [Tooltip("Half-angles of the cone round the front the hits land in, degrees (pitch, yaw).")]
        [SerializeField] private Vector2 cone = new Vector2(35f, 50f);
        [Tooltip("Aim at the side facing the main camera. Off for a wall: its cells only cover local -Z.")]
        [SerializeField] private bool faceCamera = true;

        private HexShield shield;
        private float nextHit;
        private float followUp = -1f;

        private void Awake()
        {
            shield = GetComponent<HexShield>();
        }

        private void Update()
        {
            if (followUp > 0f && Time.time >= followUp)
            {
                followUp = -1f;
                Fire();
            }
            if (Time.time < nextHit) return;

            nextHit = Time.time + interval;
            Fire();
            if (Random.value < doubleChance) followUp = Time.time + 0.25f;
        }

        private void Fire()
        {
            Quaternion aim = Quaternion.LookRotation(Front()) * Quaternion.Euler(Random.Range(-cone.x, cone.x), Random.Range(-cone.y, cone.y), 0f);
            shield.Hit(transform.TransformPoint(aim * Vector3.forward * 0.5f));
        }

        // Local direction the hits centre on.
        private Vector3 Front()
        {
            Camera view = Camera.main;
            if (!faceCamera || view == null) return Vector3.back;
            Vector3 toCamera = transform.InverseTransformDirection(view.transform.position - transform.position);
            return toCamera.sqrMagnitude > 1e-6f ? toCamera.normalized : Vector3.back;
        }
    }
}
