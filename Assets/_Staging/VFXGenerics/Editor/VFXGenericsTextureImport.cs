using UnityEditor;
using UnityEngine;

// Import settings for textures in Database/VFX/Generics/Textures. Masks, noise and flowmaps are data, not colour, so
// they import linear; flipbooks keep sRGB. Tiling kinds repeat, single shapes clamp so their edges don't bleed.
// New textures get this on first import only, so inspector changes are kept. Textures that imported before this
// script compiled: Tools > Crab > VFX > Apply Generics Texture Settings (Ramps are skipped; the builder owns them).

public class VFXGenericsTextureImport : AssetPostprocessor
{
    private const string Root = "Assets/Database/VFX/Generics/Textures";

    private static readonly string[] Tiling = { "/Noise/", "/Patterns/", "/Distortion/" };

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Root) || !assetImporter.importSettingsMissing)
        {
            return;
        }
        Apply((TextureImporter)assetImporter, assetPath);
    }

    [MenuItem("Tools/Crab/VFX/Apply Generics Texture Settings")]
    public static void ApplyAll()
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("/Ramps/") || !(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                continue;
            }
            Apply(importer, path);
            importer.SaveAndReimport();
            count++;
        }
        Debug.Log($"VFX Generics: texture settings applied to {count} textures");
    }

    private static void Apply(TextureImporter importer, string path)
    {
        importer.sRGBTexture = path.Contains("/Flipbooks/");
        importer.wrapMode = IsTiling(path) ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.textureCompression = path.Contains("/Distortion/") ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
    }

    private static bool IsTiling(string path)
    {
        foreach (string folder in Tiling)
        {
            if (path.Contains(folder))
            {
                return true;
            }
        }
        return false;
    }
}
