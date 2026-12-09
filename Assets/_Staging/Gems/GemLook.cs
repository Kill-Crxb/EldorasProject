using UnityEngine;

// Gives one gem its seed and quality, and builds its inside.
//
// Seed and quality go to the renderer as one packed value (Renderer Shader User Value, read by the
// shaders as unity_RendererUserValue; layout in CrabGemCommon.hlsl): seed in bits 0-23, cloudiness
// 0-15 in 24-27, cracks 0-3 in 28-29. A gem that is an item copy takes its seed from the instanceId,
// so the look follows the copy through trades, saves, bags and Limbo.
//
// The inside is two child renderers on Crab/GemInterior, drawn between the gem's back and front
// facets: a stack of cloud slices and up to three crack faces. Both use one quad-stack mesh built
// from the gem's bounds; the shader places and sizes the quads, so seed and quality changes never
// rebuild anything. A clear gem's children are switched off and cost nothing.
// Edge lines (optional, Crab/GemEdges): a third child with one strip per hard edge of the gem mesh (GemEdgeMesh),
// the stylised crystal's Line Art.
// Children and meshes are made on enable and destroyed on disable, never saved.

namespace CrabSystem
{
    [ExecuteAlways]
    [RequireComponent(typeof(MeshRenderer))]
    public class GemLook : MonoBehaviour
    {
        [SerializeField] private uint seed;
        [SerializeField, Range(0, 15)] private int cloudiness;
        [SerializeField, Range(0, 3)] private int cracks;

        [Header("Inside")]
        [SerializeField] private Material cloudMaterial;
        [SerializeField] private Material crackMaterial;
        [SerializeField, Range(1, 48)] private int maxCloudSlices = 24;

        [Header("Edges")]
        [SerializeField] private Material edgeMaterial;

        private const int CrackFaces = 3;
        private const string CloudName = "Gem Inside (Cloud)";
        private const string CrackName = "Gem Inside (Cracks)";
        private const string EdgeName = "Gem Edges";

        private MeshRenderer cloudRenderer;
        private MeshRenderer crackRenderer;
        private MeshRenderer edgeRenderer;

        public uint Seed => seed;

        private void OnEnable()
        {
            BuildInside();
            Apply();
        }

        private void OnDisable()
        {
            DestroyInside();
        }

        private void OnValidate()
        {
            Apply();
        }

        public void SetSeed(uint value)
        {
            seed = value & 0xFFFFFFu;
            Apply();
        }

        public void SetQuality(int cloudinessLevel, int crackCount)
        {
            cloudiness = Mathf.Clamp(cloudinessLevel, 0, 15);
            cracks = Mathf.Clamp(crackCount, 0, 3);
            Apply();
        }

        public void SetInsideMaterials(Material cloud, Material crack)
        {
            cloudMaterial = cloud;
            crackMaterial = crack;
            DestroyInside();
            BuildInside();
            Apply();
        }

        public void SetEdgeMaterial(Material edges)
        {
            edgeMaterial = edges;
            DestroyInside();
            BuildInside();
            Apply();
        }

        public void SetItem(ItemInstance item)
        {
            if (item == null) return;
            SetSeed(SeedFromInstanceId(item.instanceId));
        }

        public static uint SeedFromInstanceId(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return 0u;

            uint hash = 2166136261u;
            foreach (char c in instanceId)
                hash = (hash ^ c) * 16777619u;

            // 0 means "no seed" to the shaders; keep real items off it.
            hash &= 0xFFFFFFu;
            return hash == 0u ? 1u : hash;
        }

        private void Apply()
        {
            uint packed = (seed & 0xFFFFFFu) | ((uint)cloudiness << 24) | ((uint)cracks << 28);
            GetComponent<MeshRenderer>().SetShaderUserValue(packed);

            if (cloudRenderer != null)
            {
                cloudRenderer.SetShaderUserValue(packed);
                cloudRenderer.enabled = cloudiness > 0;
            }

            if (crackRenderer != null)
            {
                crackRenderer.SetShaderUserValue(packed);
                crackRenderer.enabled = cracks > 0;
            }

            if (edgeRenderer != null) edgeRenderer.SetShaderUserValue(packed);
        }

        private void BuildInside()
        {
            var filter = GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return;

            RemoveLeftoverChild(CloudName);
            RemoveLeftoverChild(CrackName);
            RemoveLeftoverChild(EdgeName);

            Bounds bounds = filter.sharedMesh.bounds;
            if (cloudMaterial != null) cloudRenderer = MakeChild(CloudName, cloudMaterial, QuadStack(bounds, maxCloudSlices));
            if (crackMaterial != null) crackRenderer = MakeChild(CrackName, crackMaterial, QuadStack(bounds, CrackFaces));
            if (edgeMaterial != null) edgeRenderer = MakeChild(EdgeName, edgeMaterial, GemEdgeMesh.Build(filter.sharedMesh));
        }

        private void DestroyInside()
        {
            DestroyChild(cloudRenderer);
            DestroyChild(crackRenderer);
            DestroyChild(edgeRenderer);
            cloudRenderer = null;
            crackRenderer = null;
            edgeRenderer = null;
        }

        private MeshRenderer MakeChild(string childName, Material material, Mesh mesh)
        {
            var child = new GameObject(childName);
            child.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
            child.transform.SetParent(transform, false);

            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var childRenderer = child.AddComponent<MeshRenderer>();
            childRenderer.sharedMaterial = material;
            childRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            childRenderer.receiveShadows = false;
            return childRenderer;
        }

        private static void DestroyChild(MeshRenderer childRenderer)
        {
            if (childRenderer == null) return;

            Mesh mesh = childRenderer.GetComponent<MeshFilter>().sharedMesh;
            DestroyNow(mesh);
            DestroyNow(childRenderer.gameObject);
        }

        // A child left behind by a crash or an interrupted reload would draw the inside twice.
        private void RemoveLeftoverChild(string childName)
        {
            Transform leftover = transform.Find(childName);
            if (leftover == null) return;
            DestroyChild(leftover.GetComponent<MeshRenderer>());
        }

        private static void DestroyNow(Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        // One quad per slice or crack, every vertex at the gem centre; the shader spreads them.
        // uv0 corner, uv1 (index, count, radius), uv2 extents, uv3 centre.
        private static Mesh QuadStack(Bounds bounds, int count)
        {
            var vertices = new Vector3[count * 4];
            var corners = new Vector2[count * 4];
            var slices = new Vector3[count * 4];
            var extents = new Vector3[count * 4];
            var centres = new Vector3[count * 4];
            var triangles = new int[count * 6];
            float radius = bounds.extents.magnitude;

            for (int i = 0; i < count; i++)
            {
                int v = i * 4;
                corners[v] = new Vector2(-1f, -1f);
                corners[v + 1] = new Vector2(1f, -1f);
                corners[v + 2] = new Vector2(1f, 1f);
                corners[v + 3] = new Vector2(-1f, 1f);

                for (int k = 0; k < 4; k++)
                {
                    vertices[v + k] = bounds.center;
                    slices[v + k] = new Vector3(i, count, radius);
                    extents[v + k] = bounds.extents;
                    centres[v + k] = bounds.center;
                }

                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 2;
                triangles[t + 2] = v + 1;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 3;
                triangles[t + 5] = v + 2;
            }

            var mesh = new Mesh { name = "Gem Inside", hideFlags = HideFlags.DontSave };
            mesh.vertices = vertices;
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, slices);
            mesh.SetUVs(2, extents);
            mesh.SetUVs(3, centres);
            mesh.triangles = triangles;

            // The vertices all sit at the centre; the shader spreads them out to the gem's radius.
            mesh.bounds = new Bounds(bounds.center, Vector3.one * radius * 2f);
            return mesh;
        }
    }
}
