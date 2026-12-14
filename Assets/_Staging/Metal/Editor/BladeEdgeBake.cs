using System.Collections.Generic;
using CrabSystem;
using UnityEditor;
using UnityEngine;

// Tools → Metal → Bake Blade Edge
// Crab/MetalStylised draws its edge grind (a band in from the blade's outline, the honed cutting edge) from data in
// the mesh, because a pixel can't see where the outline is. This writes that data, in the blade's own space, so the
// band stays on the blade however the sword moves.
//
// The blade is the mesh slot whose role is "blade" (ItemLook: the Blender material slot name). Its axes come from that
// slot's bounds, as LeatherWrapTool does: the longest side runs along the blade, the middle one across it. At each
// blade vertex the tool slices the blade's outline across, at that point along it, and stores
//   UV3 = (across, outline low side, outline high side, along)
//   UV4 = (across axis in object space, 1)
// all divided by the blade's widest half-width, so the shader's widths are fractions of that and don't care about
// blade size or import scale. Between vertices the GPU interpolates the outline, which is exact for straight edges
// and close on curved ones that have vertices along the curve (a katana). Every other slot gets zeros: no band.
//
// For each selected object, each renderer with a blade slot gets a baked copy of its mesh, saved to
// _Staging/Metal/EdgeGrind/<mesh>_EdgeGrind.asset (overwritten in place on a rerun) and swapped in. The source model
// is untouched.
//
// Since 15 Dec (Honed signed off) every model file is baked at import by BladeEdgeImport, so this menu is only needed
// for meshes that don't come from a model file (generated or edited meshes).

public static class BladeEdgeBake
{
    public const string BladeRole = "blade";
    public const string Folder = "Assets/_Staging/Metal/EdgeGrind";
    private const string Suffix = "_EdgeGrind";

    [MenuItem("Tools/Metal/Bake Blade Edge")]
    private static void BakeSelected()
    {
        int baked = 0;
        foreach (GameObject selected in Selection.gameObjects)
        {
            foreach (Renderer renderer in selected.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = LeatherWrapTool.MeshOf(renderer);
                int slot = BladeSlot(renderer, mesh);
                if (slot < 0) continue;

                Mesh result = SaveMesh(Bake(mesh, slot));
                if (result == null) continue;
                Assign(renderer, result);
                baked++;
            }
        }

        if (baked == 0) Debug.LogError("[BladeEdgeBake] Select an object whose mesh has a material slot named Blade (or a MaterialRoles entry 'blade').");
        AssetDatabase.SaveAssets();
    }

    // The slot whose role is blade, read from the current materials and, when a look has swapped those, from the
    // model the renderer came from. -1 when there is none.
    public static int BladeSlot(Renderer renderer, Mesh mesh)
    {
        if (renderer == null || mesh == null) return -1;

        int slot = BladeSlotIn(renderer, renderer.sharedMaterials, mesh);
        if (slot >= 0) return slot;

        Renderer source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(renderer);
        return source != null && source != renderer ? BladeSlotIn(renderer, source.sharedMaterials, mesh) : -1;
    }

    private static int BladeSlotIn(Renderer renderer, Material[] materials, Mesh mesh)
    {
        for (int slot = 0; slot < materials.Length && slot < mesh.subMeshCount; slot++)
            if (ItemLook.RoleOf(renderer, slot, materials[slot]) == BladeRole) return slot;
        return -1;
    }

    // A copy of source with the edge data on subMesh's vertices. Null when that slot has no width.
    public static Mesh Bake(Mesh source, int subMesh)
    {
        Mesh mesh = Object.Instantiate(source);
        mesh.name = BaseName(source.name) + Suffix;
        if (Write(mesh, subMesh)) return mesh;

        Object.DestroyImmediate(mesh);
        return null;
    }

    // Writes the edge data onto mesh itself (BladeEdgeImport, at import). False when that slot has no width.
    public static bool Write(Mesh source, int subMesh)
    {
        Vector3[] vertices = source.vertices;
        int[] triangles = source.GetTriangles(subMesh);
        Bounds bounds = source.GetSubMesh(subMesh).bounds;
        Axes(bounds.size, out Vector3 along, out Vector3 across);

        var edges = new HashSet<long>();
        for (int i = 0; i < triangles.Length; i += 3)
        {
            AddEdge(edges, triangles[i], triangles[i + 1]);
            AddEdge(edges, triangles[i + 1], triangles[i + 2]);
            AddEdge(edges, triangles[i + 2], triangles[i]);
        }

        var used = new HashSet<int>(triangles);
        var flat = new Dictionary<int, Vector2>(vertices.Length);  // vertex → (along, across) from the centre
        foreach (int v in used)
        {
            Vector3 p = vertices[v] - bounds.center;
            flat[v] = new Vector2(Vector3.Dot(p, along), Vector3.Dot(p, across));
        }

        // The outline at each distinct point along the blade where a vertex sits, tip to hilt or hilt to tip.
        float tolerance = bounds.size.magnitude * 1e-5f;
        var levels = new List<float>();
        foreach (int v in used) levels.Add(flat[v].x);
        levels.Sort();
        levels = Distinct(levels, tolerance);

        // Edges binned along the blade, so a dense mesh imports quickly: each slice only looks at its bin.
        int binCount = Mathf.Clamp(levels.Count / 4, 1, 1024);
        float start = levels[0];
        float binSize = Mathf.Max(levels[levels.Count - 1] - start, tolerance) / binCount;
        var bins = new List<(Vector2 a, Vector2 b)>[binCount];
        for (int i = 0; i < binCount; i++) bins[i] = new List<(Vector2, Vector2)>();
        foreach (long edge in edges)
        {
            Vector2 a = flat[(int)(edge >> 32)];
            Vector2 b = flat[(int)(edge & 0xffffffff)];
            int first = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(a.x, b.x) - tolerance - start) / binSize), 0, binCount - 1);
            int last = Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(a.x, b.x) + tolerance - start) / binSize), 0, binCount - 1);
            for (int i = first; i <= last; i++) bins[i].Add((a, b));
        }

        var sides = new Vector2[levels.Count];  // (low side, high side)
        int widestLevel = 0;
        for (int i = 0; i < levels.Count; i++)
        {
            int bin = Mathf.Clamp(Mathf.FloorToInt((levels[i] - start) / binSize), 0, binCount - 1);
            sides[i] = Slice(levels[i], bins[bin], tolerance);
            if (sides[i].y - sides[i].x > sides[widestLevel].y - sides[widestLevel].x) widestLevel = i;
        }
        float widest = (sides[widestLevel].y - sides[widestLevel].x) * 0.5f;

        // The hilt end can narrow to a notch where the blade meets the guard (the longsword's V). A slice there is a
        // point, and the band would flood the blade just above the guard. So from the widest point to the hilt the
        // outline only gets wider. The tip end keeps its point: the tip is all edge.
        bool hiltLow = HiltIsLow(source.bounds, bounds, along, levels, sides);
        if (hiltLow)
            for (int i = widestLevel - 1; i >= 0; i--) sides[i] = Widen(sides[i], sides[i + 1]);
        else
            for (int i = widestLevel + 1; i < levels.Count; i++) sides[i] = Widen(sides[i], sides[i - 1]);

        var outline = new Dictionary<int, Vector2>(used.Count);  // vertex → (low side, high side) at its along
        foreach (int v in used) outline[v] = sides[Level(levels, flat[v].x, tolerance)];

        if (widest <= 0f)
        {
            Debug.LogError($"[BladeEdgeBake] Slot {subMesh} of {source.name} has no width; nothing baked.", source);
            return false;
        }

        var edgeA = new Vector4[vertices.Length];
        var edgeB = new Vector4[vertices.Length];
        var axis = new Vector4(across.x, across.y, across.z, 1f);
        foreach (int v in used)
        {
            Vector2 p = flat[v];
            Vector2 edge = outline[v];
            edgeA[v] = new Vector4(p.y, edge.x, edge.y, p.x) / widest;
            edgeB[v] = axis;
        }

        source.SetUVs(3, new List<Vector4>(edgeA));
        source.SetUVs(4, new List<Vector4>(edgeB));
        return true;
    }

    // Longest side along the blade, the middle one across it; the shortest is its thickness.
    private static void Axes(Vector3 size, out Vector3 along, out Vector3 across)
    {
        Vector3[] units = { Vector3.right, Vector3.up, Vector3.forward };
        int[] order = { 0, 1, 2 };
        System.Array.Sort(order, (a, b) => size[b].CompareTo(size[a]));
        along = units[order[0]];
        across = units[order[1]];
    }

    // True when the hilt is at the low end of the along axis: the side the rest of the model (guard, grip) lies on.
    // A mesh that is only a blade: the end that is wider a tenth of the way in, since a tip narrows to its point.
    private static bool HiltIsLow(Bounds whole, Bounds blade, Vector3 along, List<float> levels, Vector2[] sides)
    {
        float offset = Vector3.Dot(whole.center - blade.center, along);
        if (Mathf.Abs(offset) > blade.size.magnitude * 0.01f) return offset < 0f;

        float low = levels[0];
        float high = levels[levels.Count - 1];
        return WidthNear(Mathf.Lerp(low, high, 0.1f), levels, sides) >= WidthNear(Mathf.Lerp(low, high, 0.9f), levels, sides);
    }

    private static float WidthNear(float at, List<float> levels, Vector2[] sides)
    {
        int best = 0;
        for (int i = 1; i < levels.Count; i++)
            if (Mathf.Abs(levels[i] - at) < Mathf.Abs(levels[best] - at)) best = i;
        return sides[best].y - sides[best].x;
    }

    private static Vector2 Widen(Vector2 sides, Vector2 wider) => new Vector2(Mathf.Min(sides.x, wider.x), Mathf.Max(sides.y, wider.y));

    private static List<float> Distinct(List<float> sorted, float tolerance)
    {
        var result = new List<float>();
        foreach (float value in sorted)
            if (result.Count == 0 || value - result[result.Count - 1] > tolerance) result.Add(value);
        return result;
    }

    private static int Level(List<float> levels, float at, float tolerance)
    {
        int index = levels.BinarySearch(at);
        if (index >= 0) return index;
        index = ~index;
        if (index >= levels.Count) return levels.Count - 1;
        if (index > 0 && at - levels[index - 1] <= levels[index] - at) return index - 1;
        return index;
    }

    // Where the blade's outline crosses the line `at` along it: the lowest and highest across value of every edge
    // that reaches that line.
    private static Vector2 Slice(float at, List<(Vector2 a, Vector2 b)> edges, float tolerance)
    {
        float low = float.MaxValue;
        float high = float.MinValue;

        foreach ((Vector2 a, Vector2 b) in edges)
        {
            if ((a.x - at) * (b.x - at) > tolerance * tolerance) continue;

            if (Mathf.Abs(b.x - a.x) <= tolerance)
            {
                low = Mathf.Min(low, Mathf.Min(a.y, b.y));
                high = Mathf.Max(high, Mathf.Max(a.y, b.y));
                continue;
            }

            float across = Mathf.Lerp(a.y, b.y, Mathf.Clamp01((at - a.x) / (b.x - a.x)));
            low = Mathf.Min(low, across);
            high = Mathf.Max(high, across);
        }

        return low <= high ? new Vector2(low, high) : Vector2.zero;
    }

    private static void AddEdge(HashSet<long> edges, int a, int b)
    {
        if (a > b) (a, b) = (b, a);
        edges.Add(((long)a << 32) | (uint)b);
    }

    private static string BaseName(string name) => name.EndsWith(Suffix) ? name.Substring(0, name.Length - Suffix.Length) : name;

    // Overwrites an earlier bake in place, so renderers that use it keep their reference.
    public static Mesh SaveMesh(Mesh mesh)
    {
        if (mesh == null) return null;
        System.IO.Directory.CreateDirectory(Folder);

        string path = $"{Folder}/{mesh.name}.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        string name = mesh.name;
        EditorUtility.CopySerialized(mesh, existing);
        existing.name = name;
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }

    private static void Assign(Renderer renderer, Mesh mesh)
    {
        if (renderer is SkinnedMeshRenderer skinned)
        {
            Undo.RecordObject(skinned, "Bake blade edge");
            skinned.sharedMesh = mesh;
            PrefabUtility.RecordPrefabInstancePropertyModifications(skinned);
            return;
        }

        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        Undo.RecordObject(filter, "Bake blade edge");
        filter.sharedMesh = mesh;
        PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
    }
}
