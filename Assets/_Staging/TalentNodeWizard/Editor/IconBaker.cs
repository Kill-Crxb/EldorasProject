using System.IO;
using CrabSystem;
using UnityEditor;
using UnityEngine;

// Icon work for the node wizard: reading any sprite's pixels (it needn't be marked readable), the hue / saturation /
// brightness / contrast / tint adjustment, baking a variant to a PNG beside its asset, and the sprite import every
// talent icon gets. Talent_Node_Wizard.md §5 and §7.

public static class IconBaker
{
    public static Texture2D Preview(IconVariant variant)
    {
        if (variant.source == null) return null;

        Texture2D texture = Read(variant.source);
        Color[] pixels = texture.GetPixels();
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Adjust(pixels[i], variant);

        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    public static void Bake(IconVariant variant)
    {
        Texture2D texture = Preview(variant);
        if (texture == null)
        {
            Debug.LogError($"[IconBaker] {variant.name} has no source sprite", variant);
            return;
        }

        string path = BakedPath(variant);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path);
        MakeSprite(path);
        variant.baked = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        EditorUtility.SetDirty(variant);
    }

    // IconVariant_<NodeId>_<Suffix>.asset bakes to Icon_<NodeId>_<Suffix>.png in the same folder.
    public static string BakedPath(IconVariant variant)
    {
        string assetPath = AssetDatabase.GetAssetPath(variant);
        string folder = Path.GetDirectoryName(assetPath).Replace('\\', '/');
        string file = Path.GetFileNameWithoutExtension(assetPath).Replace("IconVariant_", "Icon_");
        return $"{folder}/{file}.png";
    }

    public static void MakeSprite(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;

        bool isSprite = importer.textureType == TextureImporterType.Sprite
            && importer.spriteImportMode == SpriteImportMode.Single
            && !importer.mipmapEnabled;
        if (isSprite) return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
    }

    // Through a render texture, so the source needs no Read/Write flag. Crops to the sprite's rect for atlas sprites.
    static Texture2D Read(Sprite sprite)
    {
        Texture source = sprite.texture;
        Rect rect = sprite.textureRect;
        RenderTexture target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;

        Graphics.Blit(source, target);
        RenderTexture.active = target;
        var copy = new Texture2D((int)rect.width, (int)rect.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(rect, 0, 0);
        copy.Apply();

        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(target);
        return copy;
    }

    static Color Adjust(Color colour, IconVariant variant)
    {
        Color.RGBToHSV(colour, out float h, out float s, out float v);
        h = Mathf.Repeat(h + variant.hue / 360f, 1f);
        s = Mathf.Clamp01(s * variant.saturation);
        v *= variant.brightness;

        Color result = Color.HSVToRGB(h, s, v, true);
        result.r = (result.r - 0.5f) * variant.contrast + 0.5f;
        result.g = (result.g - 0.5f) * variant.contrast + 0.5f;
        result.b = (result.b - 0.5f) * variant.contrast + 0.5f;
        result = Color.Lerp(result, result * variant.tint, variant.tintStrength);
        result.a = colour.a;
        return result;
    }
}
