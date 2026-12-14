using System.IO;
using UnityEditor;
using UnityEngine;

// The base masks, gradients and toon ramps every effect leans on, generated so they never depend on a pack.
// White RGB, the shape in alpha (and copied into RGB for shaders that read .r). Linear, clamped.
// Masks: hard shapes keep a one-pixel soft edge only, to match the flat anime look. Ramps: point-filtered steps.

public static class VFXGenericTextures
{
    private const int MaskSize = 256;
    private const int RampWidth = 256;
    private const int RampHeight = 4;

    private enum Shape
    {
        SoftCircle,
        HardCircle,
        Ring,
        SoftRing,
        Star4,
        Star8,
        Spark,
        LinearGradient,
        EndsFade,
        Ramp2,
        Ramp3,
        Ramp4,
        RampSmooth
    }

    private struct Entry
    {
        public string file;
        public string folder;
        public Shape shape;
    }

    private static readonly Entry[] Entries =
    {
        new Entry { file = "Mask_SoftCircle", folder = "Masks", shape = Shape.SoftCircle },
        new Entry { file = "Mask_HardCircle", folder = "Masks", shape = Shape.HardCircle },
        new Entry { file = "Mask_Ring", folder = "Masks", shape = Shape.Ring },
        new Entry { file = "Mask_SoftRing", folder = "Masks", shape = Shape.SoftRing },
        new Entry { file = "Mask_Star4", folder = "Masks", shape = Shape.Star4 },
        new Entry { file = "Mask_Star8", folder = "Masks", shape = Shape.Star8 },
        new Entry { file = "Mask_Spark", folder = "Masks", shape = Shape.Spark },
        new Entry { file = "Gradient_Linear", folder = "Gradients", shape = Shape.LinearGradient },
        new Entry { file = "Gradient_EndsFade", folder = "Gradients", shape = Shape.EndsFade },
        new Entry { file = "Ramp_Toon2", folder = "Ramps", shape = Shape.Ramp2 },
        new Entry { file = "Ramp_Toon3", folder = "Ramps", shape = Shape.Ramp3 },
        new Entry { file = "Ramp_Toon4", folder = "Ramps", shape = Shape.Ramp4 },
        new Entry { file = "Ramp_Smooth", folder = "Ramps", shape = Shape.RampSmooth }
    };

    public static int Build(string textureRoot)
    {
        foreach (Entry entry in Entries)
        {
            string path = $"{textureRoot}/{entry.folder}/T_{entry.file}.png";
            bool ramp = IsRamp(entry.shape);
            WritePng(path, entry.shape, ramp ? RampWidth : MaskSize, ramp ? RampHeight : MaskSize);
            ConfigureImport(path, ramp);
        }
        return Entries.Length;
    }

    private static void WritePng(string path, Shape shape, int width, int height)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
        var pixels = new Color32[width * height];
        float pixel = 2f / width;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float px = (x + 0.5f) / width * 2f - 1f;
                float py = (y + 0.5f) / height * 2f - 1f;
                byte value = (byte)Mathf.RoundToInt(Mathf.Clamp01(Sample(shape, px, py, pixel)) * 255f);
                pixels[y * width + x] = new Color32(value, value, value, value);
            }
        }

        texture.SetPixels32(pixels);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
    }

    // x and y run -1..1 across the texture; pixel is one texel in that space, used for the hard edges.
    private static float Sample(Shape shape, float x, float y, float pixel)
    {
        float d = Mathf.Sqrt(x * x + y * y);
        float t = (x + 1f) * 0.5f;

        switch (shape)
        {
            case Shape.SoftCircle: return 1f - Mathf.SmoothStep(0f, 1f, d);
            case Shape.HardCircle: return Edge(0.9f - d, pixel);
            case Shape.Ring: return Edge(0.1f - Mathf.Abs(d - 0.8f), pixel);
            case Shape.SoftRing: return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(d - 0.7f) / 0.25f);
            case Shape.Star4: return Star(x, y, pixel);
            case Shape.Star8: return Mathf.Max(Star(x, y, pixel), Star((x + y) * 0.9f, (x - y) * 0.9f, pixel));
            case Shape.Spark: return Edge(0.06f * (1f - Mathf.Abs(x)) - Mathf.Abs(y), pixel) * (1f - Mathf.Abs(x));
            case Shape.LinearGradient: return t;
            case Shape.EndsFade: return Mathf.Clamp01(Mathf.Min(t, 1f - t) * 4f);
            case Shape.Ramp2: return Step(t, 2);
            case Shape.Ramp3: return Step(t, 3);
            case Shape.Ramp4: return Step(t, 4);
            default: return t;
        }
    }

    private static float Edge(float signedDistance, float pixel)
    {
        return Mathf.Clamp01(signedDistance / pixel + 0.5f);
    }

    // Astroid: sqrt|x| + sqrt|y| < 1 gives the four-point anime impact star.
    private static float Star(float x, float y, float pixel)
    {
        return Edge((1f - Mathf.Sqrt(Mathf.Abs(x)) - Mathf.Sqrt(Mathf.Abs(y))) * 0.5f, pixel);
    }

    private static float Step(float t, int steps)
    {
        return Mathf.Min(Mathf.Floor(t * steps), steps - 1) / (steps - 1);
    }

    private static bool IsRamp(Shape shape)
    {
        return shape >= Shape.Ramp2;
    }

    private static void ConfigureImport(string path, bool ramp)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = false;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = !ramp;
        importer.filterMode = ramp ? FilterMode.Point : FilterMode.Bilinear;
        importer.textureCompression = ramp ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
        importer.SaveAndReimport();
    }
}
