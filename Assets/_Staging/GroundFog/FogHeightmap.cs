using UnityEngine;

// Terrain heights baked to a float texture for the fog shaders (FogTerrain.hlsl reads it).
// R height (0..1 of size.y), G slope in degrees for the fog's slope mask.
// Shared by the ground fog shells and the volume fog. Baked from GetHeights
// rather than heightmapTexture, which stores heights at half range.
public static class FogHeightmap
{
    public static Texture2D Bake(TerrainData data, string name)
    {
        int res = data.heightmapResolution;
        float[,] heights = data.GetHeights(0, 0, res, res);
        Vector3 size = data.size;
        float stepX = size.x / (res - 1);
        float stepZ = size.z / (res - 1);
        var pixels = new float[res * res * 2];

        for (int i = 0; i < res * res; i++)
        {
            int x = i % res;
            int z = i / res;
            int left = Mathf.Max(x - 1, 0);
            int right = Mathf.Min(x + 1, res - 1);
            int back = Mathf.Max(z - 1, 0);
            int front = Mathf.Min(z + 1, res - 1);

            float dx = (heights[z, right] - heights[z, left]) * size.y / ((right - left) * stepX);
            float dz = (heights[front, x] - heights[back, x]) * size.y / ((front - back) * stepZ);

            pixels[i * 2] = heights[z, x];
            pixels[i * 2 + 1] = Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
        }

        var tex = new Texture2D(res, res, TextureFormat.RGFloat, false, true)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        tex.SetPixelData(pixels, 0);
        tex.Apply(false, true);
        return tex;
    }
}
