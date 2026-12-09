using UnityEditor;
using UnityEngine;

// Tools → Gems → Bake Gem Noise
// The gems' own tiling 3D noise, so the close-up march works in any scene (an inspect view has no
// VolumeFogField). Same channel layout as VolumeFogNoise: R Perlin-style fbm, G detail Worley fbm,
// B shape Worley. 64³ RGBA32, baked once in the editor and saved as an asset; nothing runs at runtime.

public static class GemNoiseBaker
{
    public const string AssetPath = "Assets/_Staging/Gems/GemNoise.asset";
    private const int Size = 64;

    [MenuItem("Tools/Gems/Bake Gem Noise")]
    public static Texture3D Bake()
    {
        var colours = new Color32[Size * Size * Size];
        for (int z = 0; z < Size; z++)
        {
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Vector3 p = new Vector3(x, y, z) / Size;
                    float perlin = Fbm(p, 4, 3);
                    float detail = 1f - WorleyFbm(p, 8, 3, 101);
                    float shape = 1f - Worley(p, 4, 57);
                    colours[x + y * Size + z * Size * Size] = new Color32(ToByte(perlin), ToByte(detail), ToByte(shape), 255);
                }
            }
        }

        var texture = new Texture3D(Size, Size, Size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Bilinear;
        texture.SetPixels32(colours);
        texture.Apply();

        AssetDatabase.DeleteAsset(AssetPath);
        AssetDatabase.CreateAsset(texture, AssetPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[GemNoiseBaker] Baked {AssetPath}");
        return AssetDatabase.LoadAssetAtPath<Texture3D>(AssetPath);
    }

    private static byte ToByte(float value)
    {
        return (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
    }

    // Tiling value noise: lattice hashed with the coordinates wrapped at the period.
    private static float ValueNoise(Vector3 p, int period, int salt)
    {
        Vector3 scaled = p * period;
        int x0 = Mathf.FloorToInt(scaled.x);
        int y0 = Mathf.FloorToInt(scaled.y);
        int z0 = Mathf.FloorToInt(scaled.z);
        float fx = Smooth(scaled.x - x0);
        float fy = Smooth(scaled.y - y0);
        float fz = Smooth(scaled.z - z0);

        float a = Mathf.Lerp(Lattice(x0, y0, z0, period, salt), Lattice(x0 + 1, y0, z0, period, salt), fx);
        float b = Mathf.Lerp(Lattice(x0, y0 + 1, z0, period, salt), Lattice(x0 + 1, y0 + 1, z0, period, salt), fx);
        float c = Mathf.Lerp(Lattice(x0, y0, z0 + 1, period, salt), Lattice(x0 + 1, y0, z0 + 1, period, salt), fx);
        float d = Mathf.Lerp(Lattice(x0, y0 + 1, z0 + 1, period, salt), Lattice(x0 + 1, y0 + 1, z0 + 1, period, salt), fx);
        return Mathf.Lerp(Mathf.Lerp(a, b, fy), Mathf.Lerp(c, d, fy), fz);
    }

    private static float Fbm(Vector3 p, int period, int octaves)
    {
        float sum = 0f;
        float amplitude = 0.5f;
        float total = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += ValueNoise(p, period << i, i * 17) * amplitude;
            total += amplitude;
            amplitude *= 0.5f;
        }
        return sum / total;
    }

    // Tiling Worley: one feature point per cell, neighbours wrapped at the period. Returns F1, 0..~1.
    private static float Worley(Vector3 p, int period, int salt)
    {
        Vector3 scaled = p * period;
        int cx = Mathf.FloorToInt(scaled.x);
        int cy = Mathf.FloorToInt(scaled.y);
        int cz = Mathf.FloorToInt(scaled.z);
        float nearest = 8f;

        for (int z = -1; z <= 1; z++)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    int ix = cx + x;
                    int iy = cy + y;
                    int iz = cz + z;
                    Vector3 feature = new Vector3(
                        Lattice(ix, iy, iz, period, salt),
                        Lattice(ix, iy, iz, period, salt + 1),
                        Lattice(ix, iy, iz, period, salt + 2));
                    Vector3 offset = new Vector3(ix, iy, iz) + feature - scaled;
                    nearest = Mathf.Min(nearest, offset.magnitude);
                }
            }
        }
        return Mathf.Clamp01(nearest);
    }

    private static float WorleyFbm(Vector3 p, int period, int octaves, int salt)
    {
        float sum = 0f;
        float amplitude = 0.5f;
        float total = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Worley(p, period << i, salt + i * 7) * amplitude;
            total += amplitude;
            amplitude *= 0.5f;
        }
        return sum / total;
    }

    private static float Lattice(int x, int y, int z, int period, int salt)
    {
        x = ((x % period) + period) % period;
        y = ((y % period) + period) % period;
        z = ((z % period) + period) % period;

        uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791) ^ (uint)(salt * 2654435761u);
        h ^= h >> 13;
        h *= 0x5bd1e995u;
        h ^= h >> 15;
        return (h & 0xFFFFFF) / 16777215f;
    }

    private static float Smooth(float t)
    {
        return t * t * (3f - 2f * t);
    }
}
