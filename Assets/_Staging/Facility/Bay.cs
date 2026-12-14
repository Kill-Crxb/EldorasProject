using UnityEngine;

// One Bay of the testing facility, a mini scene (Facility_Design.md). It owns everything inside it. Contents (and
// the Terrain, for a terrain Bay) are authored in its prefab and saved there. The floor slab, rims and ramp are
// generated from its definition on every Setup, into a child that is never saved, so they always match the Bay's
// span and depth and never end up in the prefab. Pivot: the south-west corner at the bottom of the slab.
//
// The Bay keeps its own 1 m WorldGrid in Bay-local metres. The generated pieces claim it, and so does every
// GridPiece under Contents, snapped to whole metres and quarter turns. Anything else under Contents (trees, rocks,
// props, NPCs) stays exactly where it was placed.
//
// The ramp is a switchback: 3 m lanes running east and west along the south rim at no steeper than 1:3, with
// landings at each end. The last landing meets the east or west rim at the walkway.

namespace CrabSystem
{
    [DisallowMultipleComponent]
    public class Bay : MonoBehaviour
    {
        [SerializeField] private Transform contents;
        [SerializeField] private Terrain terrain;

        const int ChunkSize = 16;
        const int RampWidth = 3;
        const int Landing = 3;
        const int RampSlope = 3;
        const float RampThickness = 0.5f;
        const float TerrainLift = 0.05f;
        const string GeneratedName = "Generated";

        private Transform generated;
        private FacilityLayout layout;
        private int layer;
        private bool ownsTerrainCopy;

        public BaySlot Slot { get; private set; }
        public WorldGrid Grid { get; private set; }
        public Transform Contents => contents;
        public bool IsSetUp => generated != null;

        public static Vector2Int Footprint(BayDefinition bay, FacilityLayout layout) => bay.span * layout.cellSize;

        // Flights needed so no lane is steeper than 1:3, and whether that many lanes fit north of the south rim.
        public static bool RampFits(Vector2Int span, int depth, FacilityLayout layout)
        {
            Vector2Int size = span * layout.cellSize;
            int run = size.x - 2 * layout.rimWidth - 2 * Landing;
            if (run < RampSlope) return false;
            int flights = Mathf.CeilToInt(depth * RampSlope / (float)run);
            return flights * RampWidth <= size.y - 2 * layout.rimWidth;
        }

        public void Setup(BaySlot slot, FacilityLayout facilityLayout)
        {
            Slot = slot.Copy();
            layout = facilityLayout;
            layer = Mathf.Max(0, LayerMask.NameToLayer(layout.wallLayer));
            Teardown();

            generated = new GameObject(GeneratedName) { hideFlags = HideFlags.DontSave }.transform;
            generated.SetParent(transform, false);

            BayDefinition bay = slot.bay;
            Vector2Int size = Footprint(bay, layout);
            int floor = layout.floorHeight;
            Grid = new WorldGrid(new BoundsInt(0, 0, 0, size.x, floor + bay.depth + layout.headroom, size.y), ChunkSize);

            Piece("Floor", Vector3.zero, new Vector3(size.x, floor, size.y), layout.floorMaterial);
            BuildRims(size, floor, bay.depth);
            if (bay.ramp) BuildRamp(size, floor, bay.depth);
            if (terrain != null) FitTerrain(size, floor, bay);
            SnapContents();
        }

        public void Teardown()
        {
            if (generated == null) generated = transform.Find(GeneratedName);
            if (generated == null) return;
            // The GridBox meshes are made per Setup, so they go with the pieces (found by search, as they outlive a reload).
            foreach (MeshFilter filter in generated.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null && filter.sharedMesh.name == GridBox.MeshName) Discard(filter.sharedMesh);
            Discard(generated.gameObject);
            generated = null;
        }

        static void Discard(Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        void BuildRims(Vector2Int size, int floor, int depth)
        {
            int rim = layout.rimWidth;
            Piece("Rim South", new Vector3(0, floor, 0), new Vector3(size.x, depth, rim), layout.wallMaterial);
            Piece("Rim North", new Vector3(0, floor, size.y - rim), new Vector3(size.x, depth, rim), layout.wallMaterial);
            Piece("Rim West", new Vector3(0, floor, rim), new Vector3(rim, depth, size.y - 2 * rim), layout.wallMaterial);
            Piece("Rim East", new Vector3(size.x - rim, floor, rim), new Vector3(rim, depth, size.y - 2 * rim), layout.wallMaterial);
        }

        void BuildRamp(Vector2Int size, int floor, int depth)
        {
            if (!RampFits(Slot.bay.span, depth, layout))
            {
                Debug.LogError($"[Bay] {Slot.bay.name} has no room for a {depth} m ramp; turn Ramp off or make it shallower.", this);
                return;
            }

            int rim = layout.rimWidth;
            int run = size.x - 2 * rim - 2 * Landing;
            int flights = Mathf.CeilToInt(depth * RampSlope / (float)run);
            float rise = depth / (float)flights;
            float westEnd = rim + Landing;

            for (int i = 0; i < flights; i++)
            {
                bool east = i % 2 == 0;
                float bottom = floor + i * rise;
                float top = bottom + rise;
                int lane = rim + i * RampWidth;
                int lanes = i < flights - 1 ? 2 : 1;

                Flight(i, new Vector3(westEnd, bottom, lane), run, rise, east);
                float landingX = east ? westEnd + run : rim;
                Piece($"Landing {i + 1}", new Vector3(landingX, floor, lane), new Vector3(Landing, top - floor, lanes * RampWidth), RampMaterial);
            }
        }

        // One lane: a sloped slab over the box it claims, climbing east on even flights and west on odd ones.
        void Flight(int index, Vector3 corner, int run, float rise, bool east)
        {
            Transform holder = Claim($"Flight {index + 1}", corner, new Vector3(run, rise, RampWidth));
            float pitch = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            Block(holder, new Vector3(run, rise, RampWidth) * 0.5f,
                new Vector3(Mathf.Sqrt(run * run + rise * rise), RampThickness, RampWidth),
                east ? pitch : -pitch, RampMaterial, corner);
        }

        void Piece(string name, Vector3 corner, Vector3 size, Material material)
        {
            Transform holder = Claim(name, corner, size);
            Block(holder, size * 0.5f, size, 0f, material, corner);
        }

        // A generated GridPiece at a Bay-local corner. Fractional heights claim the whole metre above them.
        Transform Claim(string name, Vector3 corner, Vector3 size)
        {
            var holder = new GameObject(name) { hideFlags = HideFlags.DontSave };
            holder.layer = layer;
            holder.transform.SetParent(generated, false);
            holder.transform.localPosition = corner;

            GridPiece piece = holder.AddComponent<GridPiece>();
            var origin = Vector3Int.FloorToInt(corner);
            piece.size = Vector3Int.Max(Vector3Int.one, Vector3Int.CeilToInt(corner + size) - origin);
            if (Grid.Fits(WorldGrid.Footprint(piece.size, origin, 0))) Grid.Add(-1, piece, origin, 0, -1, Facing.North);
            return holder.transform;
        }

        Material RampMaterial => layout.rampMaterial != null ? layout.rampMaterial : layout.floorMaterial;

        // A box with UVs in Bay metres (GridBox), so grid textures keep 1 m squares on every face.
        void Block(Transform parent, Vector3 centre, Vector3 size, float pitch, Material material, Vector3 uvOrigin)
        {
            var block = new GameObject("Block") { hideFlags = HideFlags.DontSave };
            block.layer = layer;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = centre;
            block.transform.localRotation = Quaternion.Euler(0f, 0f, pitch);

            block.AddComponent<MeshFilter>().sharedMesh = GridBox.Build(size, uvOrigin);
            MeshRenderer renderer = block.AddComponent<MeshRenderer>();
            if (material != null) renderer.sharedMaterial = material;
            block.AddComponent<BoxCollider>().size = size;
        }

        // In play the Bay works on its own copy of the TerrainData, so digging in a spun-up Bay never touches the asset.
        void FitTerrain(Vector2Int size, int floor, BayDefinition bay)
        {
            if (Application.isPlaying && !ownsTerrainCopy)
            {
                terrain.terrainData = Instantiate(terrain.terrainData);
                TerrainCollider collider = terrain.GetComponent<TerrainCollider>();
                if (collider != null) collider.terrainData = terrain.terrainData;
                ownsTerrainCopy = true;
            }

            int rim = layout.rimWidth;
            terrain.transform.localPosition = new Vector3(rim, floor + TerrainLift, rim);
            terrain.transform.localRotation = Quaternion.identity;
            terrain.terrainData.size = new Vector3(size.x - 2 * rim, bay.terrainHeight, size.y - 2 * rim);
            if (layout.terrainMaterial != null) terrain.materialTemplate = layout.terrainMaterial;
        }

        void SnapContents()
        {
            if (contents == null) return;
            foreach (GridPiece piece in contents.GetComponentsInChildren<GridPiece>(true)) Snap(piece);
        }

        void Snap(GridPiece piece)
        {
            var origin = Vector3Int.RoundToInt(transform.InverseTransformPoint(piece.transform.position));
            int turns = Mathf.RoundToInt((Quaternion.Inverse(transform.rotation) * piece.transform.rotation).eulerAngles.y / 90f) & 3;
            piece.transform.SetPositionAndRotation(transform.TransformPoint(origin), transform.rotation * GridTurn.Rotation(turns));

            if (!Grid.Fits(WorldGrid.Footprint(piece.size, origin, turns)))
            {
                Debug.LogError($"[Bay] {piece.name} overlaps something or leaves {Slot.bay.name} at {origin}; not claimed.", piece);
                return;
            }
            Grid.Add(-1, piece, origin, turns, -1, Facing.North);
        }
    }
}
