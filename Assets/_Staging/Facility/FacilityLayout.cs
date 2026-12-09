using System;
using System.Collections.Generic;
using UnityEngine;

// The bird's-eye grid of the facility: where every Bay sits, in cells, and the numbers and materials every Bay
// builds itself from. Each Bay keeps its own 1 m grid inside. The walkway is the facility's y = 0; each Bay sinks to
// its own depth below it. Every Bay walls its own edge with a rim, so two Bays side by side make a walkway two rims
// wide.

namespace CrabSystem
{
    [Serializable]
    public class BaySlot
    {
        public BayDefinition bay;

        [Tooltip("South-west cell of the Bay's footprint.")]
        public Vector2Int cell;

        [Tooltip("Quarter turns clockwise. A Bay holding a Terrain must stay at 0: Unity terrain can't rotate.")]
        [Range(0, 3)] public int turns;

        public RectInt Cells => new RectInt(cell, (turns & 1) == 1 ? new Vector2Int(bay.span.y, bay.span.x) : bay.span);

        public BaySlot Copy() => new BaySlot { bay = bay, cell = cell, turns = turns };
    }

    [CreateAssetMenu(menuName = "CrabSystem/Facility/Facility Layout")]
    public class FacilityLayout : ScriptableObject
    {
        [Tooltip("Columns (A, B, C...) by rows (1, 2, 3...) on the map. Up to 26 columns.")]
        public Vector2Int mapSize = new Vector2Int(16, 16);

        [Tooltip("Metres per cell. A Bay covers whole cells.")]
        [Min(1)] public int cellSize = 20;

        [Tooltip("Whole metres of floor slab under every Bay.")]
        [Min(1)] public int floorHeight = 1;

        [Tooltip("Whole metres of wall each Bay builds along its edge. Two Bays side by side make a walkway twice this.")]
        [Min(1)] public int rimWidth = 2;

        [Tooltip("Whole metres above the walkway that pieces may claim, for towers and the like.")]
        [Min(0)] public int headroom = 30;

        public Material wallMaterial;
        public Material floorMaterial;

        [Tooltip("Given to every terrain Bay's Terrain, so they start in the toon look.")]
        public Material terrainMaterial;

        [Tooltip("Layer the rims go on. StaticProp blocks strikes and line of sight.")]
        public string wallLayer = CrabLayers.StaticProp;

        public List<BaySlot> slots = new List<BaySlot>();
    }
}
