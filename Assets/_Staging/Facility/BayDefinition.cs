using UnityEngine;

// One kind of Bay in the testing facility (Facility_Design.md): what it tests, how many facility cells it covers,
// how deep its pit is, whether it has a ramp or a terrain, and the prefab that holds its contents. The slab, rims
// and ramp aren't in the prefab; the Bay generates them from these numbers. Weather comes later.

namespace CrabSystem
{
    [CreateAssetMenu(menuName = "CrabSystem/Facility/Bay Definition")]
    public class BayDefinition : ScriptableObject
    {
        public string bayId;
        public string displayName;
        [TextArea] public string tests;

        [Tooltip("Free text, such as VFX, Combat or Terrain. The Facility map can colour and filter by it.")]
        public string group;

        [Tooltip("Facility cells covered, east by north. 1 x 1 is one cell; 2 x 2 is four.")]
        public Vector2Int span = Vector2Int.one;

        [Tooltip("Whole metres from the walkway down to the Bay floor.")]
        [Min(1)] public int depth = 6;

        [Tooltip("A switchback ramp from the floor up to the walkway along the south rim.")]
        public bool ramp = true;

        [Tooltip("The prefab holds a Terrain, fitted to the inside of the rims at the floor. Terrain Bays can't turn.")]
        public bool terrain;

        [Tooltip("Metres the terrain's hills may rise above the floor. The depth reaches the walkway.")]
        [Min(1)] public int terrainHeight = 6;

        [Tooltip("The Bay's colour on the facility map.")]
        public Color colour = new Color(0.55f, 0.65f, 0.75f);

        public Bay prefab;
    }
}
