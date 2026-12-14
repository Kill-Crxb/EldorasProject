using System.Collections.Generic;
using CrabSystem;
using UnityEditor;
using UnityEngine;

// A small Bay for picking toon texture candidates: picking boards (original left, toon candidate right, numbered to
// Compare_Key.md) stand along the north, west and east walls. The boards and candidates are made outside Unity; this
// only makes the Bay, its board materials and the board quads, and puts the Bay on a free spot of the Zoo layout.
// Re-running rebuilds the boards in place. Throwaway: delete the Bay and Compare/ once the picks are made.

public static class VFXTextureCompareBay
{
    private const string CompareFolder = "Assets/_Staging/VFXGenerics/Compare";
    private const string BayName = "VFX Textures";
    private const string BoardsName = "Boards";
    private const string OldDemosName = "Demos";  // the live demos of 13 Dec, taken out again; a rebuild clears them
    private const string LayoutPath = "Assets/Database/Facility/FacilityLayout_Zoo.asset";
    private const string UnlitShader = "Universal Render Pipeline/Unlit";
    private const float BoardHeight = 4.8f;
    private const float BoardLift = 0.4f;
    private const float WallGap = 0.5f;

    // Board number, wall (0 north, 1 west, 2 east) and the board's centre along that wall in Bay metres.
    private static readonly (int wall, float along)[] Places =
    {
        (0, 8f), (0, 20f), (0, 32f), (1, 18f), (1, 30f), (2, 24f)
    };

    [MenuItem("Tools/Crab/VFX/Build Texture Compare Bay")]
    public static void Build()
    {
        var layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[VFXTextureCompareBay] No layout at {LayoutPath}");
            return;
        }

        var spec = new FacilityStarterBuilder.BaySpec
        {
            name = BayName,
            tests = "Picking boards for the VFX Generics toon candidates: original left, candidate right. Numbers match Assets/_Staging/VFXGenerics/Compare/Compare_Key.md.",
            span = new Vector2Int(2, 2),
            depth = 3,
            ramp = true,
            colour = new Color(0.70f, 0.55f, 0.85f)
        };
        BayDefinition bay = FacilityStarterBuilder.CreateBay(spec, layout);
        int boards = FillBoards(bay, layout);
        bool placed = Place(bay, layout);
        Debug.Log($"[VFXTextureCompareBay] {boards} boards in {bay.name}. " + (placed ? "Press Apply in Dashboard > Play > Facility." : "No free 2 x 2 spot found: place it from the Facility tab."), bay);
    }

    private static int FillBoards(BayDefinition bay, FacilityLayout layout)
    {
        string prefabPath = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(BoardsName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Transform demos = contents.Find(OldDemosName);
        if (demos != null) Object.DestroyImmediate(demos.gameObject);

        var boards = new GameObject(BoardsName).transform;
        boards.SetParent(contents, false);
        Vector2Int size = Bay.Footprint(bay, layout);
        float rim = layout.rimWidth + WallGap;
        int count = 0;

        for (int i = 0; i < Places.Length; i++)
        {
            Texture2D texture = BoardTexture(i + 1);
            if (texture == null) break;

            float width = BoardHeight * texture.width / texture.height;
            float y = layout.floorHeight + BoardLift + BoardHeight * 0.5f;
            (int wall, float along) = Places[i];
            Vector3 position = wall == 0 ? new Vector3(along, y, size.y - rim)
                : wall == 1 ? new Vector3(rim, y, along)
                : new Vector3(size.x - rim, y, along);
            float yaw = wall == 0 ? 0f : wall == 1 ? -90f : 90f;

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = $"Board_{i + 1:00}";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(boards, false);
            quad.transform.localPosition = position;
            quad.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            quad.transform.localScale = new Vector3(width, BoardHeight, 1f);
            quad.GetComponent<MeshRenderer>().sharedMaterial = BoardMaterial(texture, i + 1);
            count++;
        }

        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        return count;
    }

    private static Texture2D BoardTexture(int number)
    {
        string path = $"{CompareFolder}/T_Compare_Board_{number:00}.png";
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) return null;

        // Boards are pictures, not data: sRGB, full size, uncompressed so the labels stay sharp.
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 4096;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material BoardMaterial(Texture2D texture, int number)
    {
        string path = $"{CompareFolder}/M_Compare_Board_{number:00}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find(UnlitShader));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetTexture("_BaseMap", texture);
        material.mainTexture = texture;
        EditorUtility.SetDirty(material);
        return material;
    }

    // On the free spot nearest the layout's aim (FacilityEdits.PlaceFree). Already placed or shelved: left alone.
    private static bool Place(BayDefinition bay, FacilityLayout layout) => FacilityEdits.PlaceFree(bay, layout);
}
