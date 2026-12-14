using CrabSystem;
using UnityEditor;
using UnityEngine;

// Tools > Crab > Facility > Use Prototype Grid Textures. Greyboxes every Bay with the Kenney prototype grids
// (ThirdParty/Kenney/Prototype): light grid on the white rims and walkways, dark grid on the floors, orange grid on
// the ramps so the way up reads at a glance. Each material copies Facility_White, so it keeps the toon settings, and
// tiles 1/8 because a Kenney tile is 8 m (fine lines 1 m, bold lines 4 m), matching the Bay's 1 m grid. Then it
// points the Zoo layout at them and rebuilds the open scene's Facility. The old flat materials are left in place:
// set them back in Dashboard > Play > Facility to undo.

public static class FacilityGridMaterials
{
    private const string Root = "Assets/Database/Facility";
    private const string LayoutPath = Root + "/FacilityLayout_Zoo.asset";
    private const string TemplatePath = Root + "/Facility_White.mat";
    private const string TextureRoot = "Assets/ThirdParty/Kenney/Prototype";
    private const float TileMetres = 8f;

    private static readonly (string material, string texture)[] Sets =
    {
        ("Facility_GridWall", "Light/texture_02.png"),
        ("Facility_GridFloor", "Dark/texture_01.png"),
        ("Facility_GridRamp", "Orange/texture_02.png")
    };

    [MenuItem("Tools/Crab/Facility/Use Prototype Grid Textures")]
    public static void Apply()
    {
        var layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[FacilityGridMaterials] No layout at {LayoutPath}; run Make Starter Bays first.");
            return;
        }

        Undo.RecordObject(layout, "Use Prototype Grid Textures");
        layout.wallMaterial = Save(Sets[0]);
        layout.floorMaterial = Save(Sets[1]);
        layout.rampMaterial = Save(Sets[2]);
        EditorUtility.SetDirty(layout);
        AssetDatabase.SaveAssets();

        Facility facility = Object.FindAnyObjectByType<Facility>();
        if (facility != null && facility.Layout == layout) facility.RebuildAll();
        Debug.Log($"[FacilityGridMaterials] Bays now use the prototype grids{(facility != null ? " and the Facility is rebuilt" : "; press Rebuild All in the Facility tab")}.");
    }

    private static Material Save((string material, string texture) set)
    {
        string texturePath = $"{TextureRoot}/{set.texture}";
        Texture2D texture = Prepare(texturePath);
        if (texture == null)
        {
            Debug.LogError($"[FacilityGridMaterials] Missing {texturePath}.");
            return null;
        }

        string path = $"{Root}/{set.material}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            var template = AssetDatabase.LoadAssetAtPath<Material>(TemplatePath);
            material = template != null ? new Material(template) : new Material(Shader.Find("Crab/FlatToon"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetTexture("_BaseMap", texture);
        material.SetTextureScale("_BaseMap", Vector2.one / TileMetres);
        material.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(material);
        return material;
    }

    // Floors are seen at a grazing angle across a whole Bay, so the grids want mipmaps, trilinear and anisotropic.
    private static Texture2D Prepare(string path)
    {
        if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
            (!importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Repeat || importer.anisoLevel < 8 || importer.filterMode != FilterMode.Trilinear))
        {
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
