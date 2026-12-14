using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using CrabSystem;

// Tools > Crab > Dev > Build Celestial Prayer Beads
//
// The Celestial Prayer Beads: the dev item that spawns and places NPCs (Game_Master_Tools.md), held by the Developer
// NPC in the left hand. Builds three things, and re-running rebuilds them in place (GUIDs kept):
//   1. A copy of the model's mesh with every stone's centre and radius baked into uv1 and its index into uv2 (y = 1
//      marks it baked), so Crab/GemStylised can put a constellation inside each stone. The model is one mesh of
//      ten separate stones; a stone is a set of triangles sharing welded positions.
//   2. The prefab: a root with SocketOrbit (follows the hand, slow spin about world up only) and a child holding
//      the stones, turned so the ring lies flat around the hand. Materials: Crxb's Gem_Stylised_Celestial, then
//      Gem_OutlineId_Beads (Crab/GemOutlineId) as an extra slot so ToonOutlineFeature lines the transparent stones.
//   3. The item, celestial_prayer_beads, an off-hand item with this prefab as its equipped look. The Developer NPC
//      builder equips it in the offwep slot, which Porphi's model maps to its left hand.
public static class PrayerBeadsBuilder
{
    private const string ModelPath = "Assets/_Staging/Dev Items/Celestial Prayer Beads.fbx";
    private const string MeshPath = "Assets/_Staging/Dev Items/Celestial Prayer Beads_Stones.asset";
    private const string OutlineMaterialPath = "Assets/_Staging/Dev Items/Gem_OutlineId_Beads.mat";
    private const string PrefabPath = "Assets/_Staging/Dev Items/Celestial Prayer Beads.prefab";
    private const string ItemFolder = "Assets/Database/Resources/ItemDatabase/Dev";
    public const string ItemPath = ItemFolder + "/Item_CelestialPrayerBeads.asset";
    public const string ItemId = "celestial_prayer_beads";

    private const string GemMaterialGuid = "bf34124b88178cf7a8a416c44b178f48";   // Gem_Stylised_Celestial, Crxb's
    private const string OffHandCategoryGuid = "3bb641c0f1429924c9a766d72d4ee159"; // Catagory_OffWep
    private const string OutlineShader = "Crab/GemOutlineId";
    private const float OutlineObjectId = 0.9f;   // character side of ToonOutlineFeature, apart from skin, hair, clothes
    private const float WeldStep = 1e-4f;

    [MenuItem("Tools/Crab/Dev/Build Celestial Prayer Beads")]
    private static void Build()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var gemMaterial = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(GemMaterialGuid));
        if (model == null || gemMaterial == null)
        {
            Debug.LogError($"[PrayerBeadsBuilder] Need {ModelPath} and Gem_Stylised_Celestial.mat.");
            return;
        }

        var sourceFilter = model.GetComponentInChildren<MeshFilter>(true);
        if (sourceFilter == null || sourceFilter.sharedMesh == null)
        {
            Debug.LogError($"[PrayerBeadsBuilder] {ModelPath} has no mesh.", model);
            return;
        }

        Mesh stones = SaveMesh(BakeStones(sourceFilter.sharedMesh, out int stoneCount));
        Material outline = EnsureOutlineMaterial();
        if (outline == null) return;

        GameObject prefab = BuildPrefab(model, stones, gemMaterial, outline);
        ItemDefinition item = EnsureItem(prefab);

        Selection.activeObject = prefab;
        Debug.Log($"[PrayerBeadsBuilder] Built {PrefabPath} ({stoneCount} stones) and {ItemPath}. Run Tools > Crab > Dev > Build Developer NPC to put them in the Developer's left hand.", item);
    }

    // uv1 = stone centre (xyz) and radius (w), uv2 = (stone index, 1), all in the mesh's own space.
    private static Mesh BakeStones(Mesh source, out int stoneCount)
    {
        Mesh mesh = Object.Instantiate(source);
        mesh.name = "Celestial Prayer Beads (Stones)";

        Vector3[] vertices = mesh.vertices;
        int[] parent = WeldedParents(vertices);
        int[] triangles = mesh.triangles;
        for (int t = 0; t < triangles.Length; t += 3)
        {
            Union(parent, triangles[t], triangles[t + 1]);
            Union(parent, triangles[t], triangles[t + 2]);
        }

        var stoneOf = new Dictionary<int, int>();
        var stone = new int[vertices.Length];
        for (int v = 0; v < vertices.Length; v++)
            stone[v] = StoneIndex(stoneOf, Find(parent, v));

        int count = stoneOf.Count;
        var min = new Vector3[count];
        var max = new Vector3[count];
        var radius = new float[count];
        for (int s = 0; s < count; s++)
        {
            min[s] = Vector3.positiveInfinity;
            max[s] = Vector3.negativeInfinity;
        }

        for (int v = 0; v < vertices.Length; v++)
        {
            min[stone[v]] = Vector3.Min(min[stone[v]], vertices[v]);
            max[stone[v]] = Vector3.Max(max[stone[v]], vertices[v]);
        }

        for (int v = 0; v < vertices.Length; v++)
            radius[stone[v]] = Mathf.Max(radius[stone[v]], Vector3.Distance(vertices[v], (min[stone[v]] + max[stone[v]]) * 0.5f));

        var centres = new List<Vector4>(vertices.Length);
        var indices = new List<Vector2>(vertices.Length);
        for (int v = 0; v < vertices.Length; v++)
        {
            Vector3 c = (min[stone[v]] + max[stone[v]]) * 0.5f;
            centres.Add(new Vector4(c.x, c.y, c.z, radius[stone[v]]));
            indices.Add(new Vector2(stone[v], 1f));
        }

        mesh.SetUVs(1, centres);
        mesh.SetUVs(2, indices);
        stoneCount = count;
        return mesh;
    }

    // Vertices split at a UV seam or hard edge share a position; join them first so a stone stays whole.
    private static int[] WeldedParents(Vector3[] vertices)
    {
        var parent = new int[vertices.Length];
        var firstAt = new Dictionary<Vector3Int, int>();
        for (int v = 0; v < vertices.Length; v++)
        {
            parent[v] = v;
            Vector3Int key = Vector3Int.RoundToInt(vertices[v] / WeldStep);
            if (firstAt.TryGetValue(key, out int first)) parent[v] = first;
            else firstAt[key] = v;
        }
        return parent;
    }

    private static int StoneIndex(Dictionary<int, int> stoneOf, int root)
    {
        if (stoneOf.TryGetValue(root, out int index)) return index;

        index = stoneOf.Count;
        stoneOf[root] = index;
        return index;
    }

    private static int Find(int[] parent, int v)
    {
        while (parent[v] != v)
        {
            parent[v] = parent[parent[v]];
            v = parent[v];
        }
        return v;
    }

    private static void Union(int[] parent, int a, int b)
    {
        parent[Find(parent, a)] = Find(parent, b);
    }

    // Overwrites the saved mesh in place so the prefab's reference (and the GUID) survives a rebuild.
    private static Mesh SaveMesh(Mesh baked)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(baked, MeshPath);
            return baked;
        }

        EditorUtility.CopySerialized(baked, existing);
        Object.DestroyImmediate(baked);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static Material EnsureOutlineMaterial()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
        if (existing != null) return existing;

        var shader = Shader.Find(OutlineShader);
        if (shader == null)
        {
            Debug.LogError($"[PrayerBeadsBuilder] Shader {OutlineShader} not found; check Logs/Editor.log for compile errors.");
            return null;
        }

        var material = new Material(shader) { name = "Gem_OutlineId_Beads" };
        material.SetFloat("_ObjectID", OutlineObjectId);
        AssetDatabase.CreateAsset(material, OutlineMaterialPath);
        return material;
    }

    private static GameObject BuildPrefab(GameObject model, Mesh stones, Material gemMaterial, Material outline)
    {
        var root = new GameObject("Celestial Prayer Beads");
        root.AddComponent<SocketOrbit>();

        var beads = new GameObject("Beads");
        beads.transform.SetParent(root.transform, false);
        beads.transform.localRotation = FlatRingRotation(model, stones);
        beads.transform.localScale = ImportedScale(model);

        beads.AddComponent<MeshFilter>().sharedMesh = stones;
        var renderer = beads.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = new[] { gemMaterial, outline };
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        beads.AddComponent<GemLook>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // The import's own turn, then whatever lays the ring's thinnest axis along world up.
    private static Quaternion FlatRingRotation(GameObject model, Mesh stones)
    {
        Quaternion imported = model.GetComponentInChildren<MeshFilter>(true).transform.rotation;
        Vector3 size = stones.bounds.size;
        Vector3 thin = size.y <= size.z ? Vector3.up : Vector3.forward;
        if (size.x <= size.y && size.x <= size.z) thin = Vector3.right;
        return Quaternion.FromToRotation(imported * thin, Vector3.up) * imported;
    }

    private static Vector3 ImportedScale(GameObject model)
    {
        return model.GetComponentInChildren<MeshFilter>(true).transform.lossyScale;
    }

    private static ItemDefinition EnsureItem(GameObject prefab)
    {
        var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(ItemPath);
        if (item == null)
        {
            if (!AssetDatabase.IsValidFolder(ItemFolder)) AssetDatabase.CreateFolder("Assets/Database/Resources/ItemDatabase", "Dev");
            item = ScriptableObject.CreateInstance<ItemDefinition>();
            AssetDatabase.CreateAsset(item, ItemPath);
        }

        item.itemId = ItemId;
        item.displayName = "Celestial Prayer Beads";
        item.description = "A dev item. Spawns and places NPCs.";
        item.equippedPrefab = prefab;
        item.category = AssetDatabase.LoadAssetAtPath<ItemCategory>(AssetDatabase.GUIDToAssetPath(OffHandCategoryGuid));
        item.tags = new List<string> { "DevItem" };
        item.dropsOnDeath = false;
        item.isTradeable = false;
        item.isDestructible = false;
        EditorUtility.SetDirty(item);
        AssetDatabase.SaveAssets();
        return item;
    }
}
