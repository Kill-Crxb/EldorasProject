using UnityEngine;

// Feeds a Crab/HexShield's renderers (this one and its Inside child) their impacts. Hit(worldPoint) stores the hit as
// a direction from the shield's centre and a start time; the shader lights the cells near it, starting at the impact
// and spreading outward, each cell fading on its own, so only the close cells react. Up to eight hits at once; the
// oldest is overwritten. It also tells each renderer which side it draws (_HexSide). Step Rate holds the clock the shader reads (0 smooth, 12 on 2s, 8 on 3s), only while StepTime.On.
//
// Presentation only, on render time.

namespace CrabSystem
{
    [ExecuteAlways]
    public class HexShield : MonoBehaviour
    {
        public const int MaxHits = 8;
        private const float NeverHit = -1000f;
        private static readonly int HitsId = Shader.PropertyToID("_HexHits");
        private static readonly int NowId = Shader.PropertyToID("_HexNow");
        private static readonly int SideId = Shader.PropertyToID("_HexSide");

        [Tooltip("New poses per second for the reaction: 0 smooth, 12 on 2s, 8 on 3s.")]
        [SerializeField] private float stepRate;

        private readonly Vector4[] hits = new Vector4[MaxHits];
        private int next;
        private Renderer[] targets;
        private MaterialPropertyBlock block;

        // OnEnable, not Awake: in edit mode ([ExecuteAlways]) a script reload re-runs OnEnable but not Awake, and these
        // fields aren't serialized, so Awake-only setup left them null after every recompile.
        private void OnEnable()
        {
            targets = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            for (int i = 0; i < MaxHits; i++) hits[i] = new Vector4(0f, 0f, 1f, NeverHit);
        }

        public void Hit(Vector3 worldPoint)
        {
            Vector3 direction = transform.InverseTransformPoint(worldPoint).normalized;
            hits[next] = new Vector4(direction.x, direction.y, direction.z, Time.time);
            next = (next + 1) % MaxHits;
        }

        private void LateUpdate()
        {
            float now = StepTime.Hold(Time.time, stepRate);

            block.SetVectorArray(HitsId, hits);
            block.SetFloat(NowId, now);
            foreach (Renderer target in targets)
            {
                if (target == null) continue;
                // The renderer sorted first (the Inside child) draws the far side, the other the near side.
                block.SetFloat(SideId, target.sortingOrder < 0 ? -1f : 1f);
                target.SetPropertyBlock(block);
            }
        }
    }
}
