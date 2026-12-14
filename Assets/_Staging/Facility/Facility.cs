using System.Collections.Generic;
using UnityEngine;

// The testing facility (Facility_Design.md). It manages Bays only: which cells each one owns on the layout's
// bird's-eye grid, and where it sits. Each Bay is a mini scene that builds and keeps its own insides (Bay.cs). The
// walkway is local y = 0 and each Bay sinks to its own depth below it.
//
// Slots are the live copy of the layout. Build resets them from the layout and applies them. Apply only changes what
// differs: a Bay whose slot still matches stays as it is, contents and all; a Bay whose slot moved or turned is
// repositioned, contents and all; Bays with no slot are removed, and slots with no Bay are spawned. A hidden slot keeps
// its cells and its Bay, switched off. RebuildAll sets every Bay up again (for rim, cell or material changes) without
// replacing any. In edit mode Bays are linked prefab instances, so a Bay dressed in the scene can be saved back to
// its prefab. ExecuteAlways only so the Bays' unsaved generated parts come back when the scene opens.

namespace CrabSystem
{
    [ExecuteAlways]
    public class Facility : MonoBehaviour
    {
        [SerializeField] private FacilityLayout layout;

        [Tooltip("Build from the layout when play starts.")]
        [SerializeField] private bool buildOnStart = true;

        [Tooltip("Where the Bays go. Made by the first build.")]
        [SerializeField] private Transform built;

        [SerializeField, HideInInspector] private List<Bay> placed = new List<Bay>();
        [SerializeField, HideInInspector] private List<BaySlot> placedSlots = new List<BaySlot>();

        private List<BaySlot> slots;
        private int[,] owners;

        public FacilityLayout Layout => layout;
        public List<BaySlot> Slots => slots ??= CopyLayout();

        void OnEnable()
        {
            if (!Application.isPlaying) SetUpPlaced(false);
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            if (buildOnStart) Build();
            else SetUpPlaced(false);
        }

        [ContextMenu("Build")]
        public void Build()
        {
            slots = CopyLayout();
            Apply(false);
        }

        [ContextMenu("Rebuild All")]
        public void RebuildAll() => Apply(true);

        [ContextMenu("Clear")]
        public void Clear()
        {
            for (int i = placed.Count - 1; i >= 0; i--) RemoveAt(i);
        }

        public Bay BayAt(Vector2Int cell)
        {
            for (int i = 0; i < placed.Count; i++)
                if (placed[i] != null && placedSlots[i].bay != null && placedSlots[i].Cells.Contains(cell)) return placed[i];
            return null;
        }

        // The placed Bays that applying the live slots would remove, so a tool can warn before scene edits are lost.
        public List<Bay> Doomed()
        {
            var doomed = new List<Bay>();
            for (int i = 0; i < placed.Count; i++)
                if (placed[i] != null && Match(placedSlots[i]) < 0) doomed.Add(placed[i]);
            return doomed;
        }

        public void Apply(bool resetup)
        {
            if (layout == null)
            {
                Debug.LogError("[Facility] No layout assigned.", this);
                return;
            }

            if (built == null)
            {
                built = new GameObject("Bays").transform;
                built.SetParent(transform, false);
            }

            ResetOwners();
            var kept = new bool[Slots.Count];
            var matches = new int[placed.Count];
            for (int i = 0; i < placed.Count; i++)
                matches[i] = placed[i] == null ? -1 : Keep(Match(placedSlots[i]), kept);
            for (int i = 0; i < placed.Count; i++)
                if (placed[i] != null && matches[i] < 0) matches[i] = Keep(Moved(placedSlots[i], kept), kept);

            for (int i = placed.Count - 1; i >= 0; i--)
            {
                int index = matches[i];
                if (index < 0 || !Claim(index))
                {
                    RemoveAt(i);
                    continue;
                }
                bool moved = !Same(placedSlots[i], Slots[index]);
                placedSlots[i] = Slots[index].Copy();
                if (resetup || moved || !placed[i].IsSetUp) Place(placed[i], Slots[index]);
                Show(placed[i], Slots[index]);
            }

            for (int i = 0; i < Slots.Count; i++)
                if (!kept[i] && Valid(i) && Claim(i)) Spawn(i);
        }

        List<BaySlot> CopyLayout()
        {
            var copy = new List<BaySlot>();
            if (layout == null) return copy;
            foreach (BaySlot slot in layout.slots) copy.Add(slot.Copy());
            return copy;
        }

        void SetUpPlaced(bool resetup)
        {
            if (layout == null) return;
            for (int i = 0; i < placed.Count; i++)
                if (placed[i] != null && placedSlots[i].bay != null && (resetup || !placed[i].IsSetUp)) Place(placed[i], placedSlots[i]);
        }

        int Match(BaySlot slot)
        {
            for (int i = 0; i < Slots.Count; i++)
                if (Same(Slots[i], slot)) return i;
            return -1;
        }

        // A placed Bay whose slot moved or turned: the first unclaimed slot of the same Bay takes it, so it is
        // repositioned with its contents rather than replaced.
        int Moved(BaySlot slot, bool[] kept)
        {
            for (int i = 0; i < Slots.Count; i++)
            {
                BaySlot live = Slots[i];
                if (kept[i] || live.bay != slot.bay) continue;
                if (live.bay.terrain && live.turns != 0) continue;
                return i;
            }
            return -1;
        }

        static int Keep(int index, bool[] kept)
        {
            if (index < 0 || kept[index]) return -1;
            kept[index] = true;
            return index;
        }

        static bool Same(BaySlot a, BaySlot b) => a.bay == b.bay && a.cell == b.cell && a.turns == b.turns;

        bool Valid(int index)
        {
            BaySlot slot = Slots[index];
            if (slot.bay == null || slot.bay.prefab == null) return Skip(index, "has no Bay or Bay prefab");
            if (slot.turns != 0 && slot.bay.terrain) return Skip(index, $"{slot.bay.name} is a terrain Bay, which can't turn");
            return true;
        }

        bool Skip(int index, string reason)
        {
            Debug.LogError($"[Facility] Slot {index} {reason}; skipped.", this);
            return false;
        }

        void ResetOwners()
        {
            owners = new int[layout.mapSize.x, layout.mapSize.y];
            for (int x = 0; x < layout.mapSize.x; x++)
                for (int z = 0; z < layout.mapSize.y; z++) owners[x, z] = -1;
        }

        bool Claim(int index)
        {
            RectInt cells = Slots[index].Cells;
            if (cells.xMin < 0 || cells.yMin < 0 || cells.xMax > layout.mapSize.x || cells.yMax > layout.mapSize.y)
                return Skip(index, $"{Slots[index].bay.name} at {FacilityMap.RangeName(cells)} is off the map");

            foreach (Vector2Int cell in cells.allPositionsWithin)
                if (owners[cell.x, cell.y] >= 0) return Skip(index, $"{Slots[index].bay.name} at {FacilityMap.RangeName(cells)} overlaps another Bay");

            foreach (Vector2Int cell in cells.allPositionsWithin) owners[cell.x, cell.y] = index;
            return true;
        }

        // Edit mode keeps the prefab link so scene edits can be saved back; play uses plain copies.
        void Spawn(int index)
        {
            Bay prefab = Slots[index].bay.prefab;
            Bay bay = null;
#if UNITY_EDITOR
            if (!Application.isPlaying) bay = (Bay)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, built);
#endif
            if (bay == null) bay = Instantiate(prefab, built);

            placed.Add(bay);
            placedSlots.Add(Slots[index].Copy());
            Place(bay, Slots[index]);
            Show(bay, Slots[index]);
        }

        static void Show(Bay bay, BaySlot slot)
        {
            if (bay.gameObject.activeSelf == slot.hidden) bay.gameObject.SetActive(!slot.hidden);
        }

        // The Bay turns about its south-west pivot, so the origin is shifted to land its footprint on its cells.
        void Place(Bay bay, BaySlot slot)
        {
            RectInt cells = slot.Cells;
            int cell = layout.cellSize;
            Vector2Int footprint = Bay.Footprint(slot.bay, layout);
            BoundsInt turned = WorldGrid.Footprint(new Vector3Int(footprint.x, 1, footprint.y), Vector3Int.zero, slot.turns);
            int floor = -(slot.bay.depth + layout.floorHeight);

            bay.name = $"{slot.bay.displayName} {FacilityMap.RangeName(cells)}";
            bay.transform.localPosition = new Vector3(cells.x * cell - turned.xMin, floor, cells.y * cell - turned.zMin);
            bay.transform.localRotation = GridTurn.Rotation(slot.turns);
            bay.Setup(slot, layout);
        }

        void RemoveAt(int index)
        {
            Bay bay = placed[index];
            placed.RemoveAt(index);
            placedSlots.RemoveAt(index);
            if (bay == null) return;

            bay.Teardown();
            if (Application.isPlaying) Destroy(bay.gameObject);
            else DestroyImmediate(bay.gameObject);
        }
    }
}
