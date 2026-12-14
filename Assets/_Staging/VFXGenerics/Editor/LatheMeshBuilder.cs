using System.Collections.Generic;
using UnityEngine;

// Revolved VFX shapes FX Mesh Generator Pro has no type for: open cylinders, cones, funnels, bulged tubes, spheres.
// U runs around (0..1, seam duplicated), V runs bottom to top, vertex alpha carries the fade. No caps: VFX shells are
// open and drawn with Cull Off. Straight shapes pivot at the base; round ones at their centre.

public enum LatheFade
{
    None,
    Top,
    Bottom,
    Ends
}

public struct LatheRecipe
{
    public string name;
    public float bottom;
    public float top;
    public float bulge;
    public float height;
    public bool round;
    public int sides;
    public int rings;
    public LatheFade fade;
}

public static class LatheMeshBuilder
{
    public static Mesh Build(LatheRecipe recipe)
    {
        int sides = Mathf.Max(3, recipe.sides);
        int rings = Mathf.Max(1, recipe.rings);
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var colours = new List<Color32>();
        var triangles = new List<int>();

        for (int i = 0; i <= rings; i++)
        {
            float v = i / (float)rings;
            Vector2 profile = recipe.round ? RoundProfile(recipe, v) : StraightProfile(recipe, v);
            byte alpha = (byte)Mathf.RoundToInt(Fade(recipe.fade, v) * 255f);

            for (int s = 0; s <= sides; s++)
            {
                float u = s / (float)sides;
                float angle = u * Mathf.PI * 2f;
                vertices.Add(new Vector3(Mathf.Cos(angle) * profile.x, profile.y, Mathf.Sin(angle) * profile.x));
                uvs.Add(new Vector2(u, v));
                colours.Add(new Color32(255, 255, 255, alpha));
            }
        }

        int row = sides + 1;
        for (int i = 0; i < rings; i++)
        {
            for (int s = 0; s < sides; s++)
            {
                int a = i * row + s;
                int b = a + 1;
                int c = a + row;
                int d = c + 1;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
        }

        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colours);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateNormals();
        return mesh;
    }

    private static Vector2 StraightProfile(LatheRecipe recipe, float v)
    {
        float radius = Mathf.Lerp(recipe.bottom, recipe.top, v) + recipe.bulge * Mathf.Sin(v * Mathf.PI);
        return new Vector2(radius, v * recipe.height);
    }

    private static Vector2 RoundProfile(LatheRecipe recipe, float v)
    {
        float polar = v * Mathf.PI;
        return new Vector2(Mathf.Sin(polar) * recipe.bottom, -Mathf.Cos(polar) * recipe.height * 0.5f);
    }

    private static float Fade(LatheFade fade, float v)
    {
        switch (fade)
        {
            case LatheFade.Top: return 1f - v;
            case LatheFade.Bottom: return v;
            case LatheFade.Ends: return Mathf.Clamp01(Mathf.Min(v, 1f - v) * 2f);
            default: return 1f;
        }
    }
}
