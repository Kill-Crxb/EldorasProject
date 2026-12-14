using UnityEngine;

// Carries a smoke emitter back and forth along its local X, easing at each end, so the Smoke Pillar Bay can show a
// pillar chain left behind as a trail. A bay prop, nothing more.

namespace CrabSystem
{
    public class SmokeShuttle : MonoBehaviour
    {
        [Tooltip("Metres either side of where it starts.")]
        [SerializeField] private float reach = 5;
        [Tooltip("Seconds for one trip there and back.")]
        [SerializeField] private float period = 8;

        private Vector3 home;

        private void Awake()
        {
            home = transform.localPosition;
        }

        private void Update()
        {
            float swing = Mathf.Sin(Time.time * Mathf.PI * 2f / Mathf.Max(period, 0.1f));
            transform.localPosition = home + Vector3.right * swing * reach;
        }
    }
}
