using System.Collections.Generic;
using UnityEngine;

// The authored base layout: every placed UIFrame's open spot and slide, by frame id. Written only by
// the editor (Tools > CrabSystem > UI > Apply Workbench Snapshot), read at runtime by UIFrame.

namespace CrabSystem
{
    [CreateAssetMenu(menuName = "CrabSystem/UI/Placement Set", fileName = "UIPlacementSet_Main")]
    public class UIPlacementSet : ScriptableObject
    {
        [SerializeField] private List<UIPlacement> placements = new();

        public IReadOnlyList<UIPlacement> Placements => placements;

        public UIPlacement Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;

            for (int i = 0; i < placements.Count; i++)
            {
                if (placements[i].id == id) return placements[i];
            }

            return null;
        }

        public void Put(UIPlacement placement) => UIPlacements.Put(placements, placement.Copy());
    }
}
