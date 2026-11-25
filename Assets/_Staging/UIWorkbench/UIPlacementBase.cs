using UnityEngine;

// Hands the base UIPlacementSet to the frames. Sits on the UI canvas; runs before UIFrame (-50) so
// frames waking in the same load read the base in their own Awake.

namespace CrabSystem
{
    [DefaultExecutionOrder(-100)]
    public class UIPlacementBase : MonoBehaviour
    {
        [SerializeField] private UIPlacementSet set;

        public UIPlacementSet Set => set;

        private void Awake()
        {
            if (set == null)
            {
                Debug.LogError("[UIPlacementBase] No placement set assigned", this);
                return;
            }

            UILayout.SetBase(set);
        }

        private void OnDestroy()
        {
            if (set != null && UILayout.Base == set) UILayout.SetBase(null);
        }
    }
}
