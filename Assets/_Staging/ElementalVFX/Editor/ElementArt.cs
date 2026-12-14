using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// The elemental shells' own art, generated so every shape is a clean value field the toon shader can cut into flat
// bands: 1 at the core, falling to 0 at the silhouette. Textures are grey (red = value, alpha 1), linear, uncompressed.
// Meshes are flat-shaded where they should read as facets (crystals, rocks, spikes) and carry UVs the shader's
// profile textures read: rings / helices / cylinders run U around or across and V along the flow.
//
// Made once into ElementalVFX/Art; Rebuild Art overwrites in place (GUIDs kept).

public static class ElementArt
{
    public const string Folder = "Assets/_Staging/ElementalVFX/Art";
    private const int Size = 256;
    private static bool rebuild;
    private static readonly Dictionary<string, UnityEngine.Object> Cache = new Dictionary<string, UnityEngine.Object>();

    public static void Begin(bool overwrite)
    {
        rebuild = overwrite;
        Cache.Clear();
        Directory.CreateDirectory(Folder);
    }

    // ---------- Textures ----------

    public static Texture2D Orb => Tex("Orb", (x, y) => 1f - Len(x, y));
    public static Texture2D Puff => Tex("Puff", PuffField);
    public static Texture2D Splat => Tex("Splat", SplatField, 512);
    public static Texture2D Streak => Tex("Streak", (x, y) => Lens(y, x, 0.42f));
    public static Texture2D Shard => Tex("Shard", ShardField);
    public static Texture2D Spear => Tex("Spear", (x, y) => ShardField(y, x));
    public static Texture2D Star => Tex("Star", (x, y) => 1f - Mathf.Pow(Mathf.Pow(Mathf.Abs(x), 0.5f) + Mathf.Pow(Mathf.Abs(y), 0.5f), 2f) * 1.05f);
    public static Texture2D Burst => Tex("Burst", BurstField);
    public static Texture2D RingTex => Tex("Ring", (x, y) => 1f - Mathf.Abs(Len(x, y) - 0.78f) / 0.18f);
    public static Texture2D Tongue => Tex("Tongue", TongueField);
    public static Texture2D Leaf => Tex("Leaf", LeafField);
    public static Texture2D Petal => Tex("Petal", PetalField);
    public static Texture2D Snowflake => Tex("Snowflake", SnowflakeField);
    public static Texture2D Bubble => Tex("Bubble", BubbleField);
    public static Texture2D BoltSheet => Tex("BoltSheet", BoltSheetField, 512);
    public static Texture2D Crack => Tex("Crack", CrackField, 512);
    public static Texture2D Rune => Tex("Rune", RuneField, 512);
    public static Texture2D BandV => Tex("BandV", (x, y) => 1f - Mathf.Abs(y));
    public static Texture2D Stripes => Tex("Stripes", StripesField, 256, true);
    public static Texture2D Blade => Tex("Blade", (x, y) => Mathf.Pow((x + 1f) * 0.5f, 0.7f) * Mathf.Pow(Mathf.Sin((y + 1f) * 0.5f * Mathf.PI), 0.6f));
    public static Texture2D Flat => Tex("Flat", (x, y) => 0.55f);
    public static Texture2D Feather => Tex("Feather", FeatherField);

    public static Texture2D Noise(string name) =>
        AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Database/VFX/Generics/Textures/Noise/{name}.tga");

    public static Texture2D CellNoise => Noise("T_Noise_Coyote07_0117");
    public static Texture2D CloudNoise => Noise("T_Noise_Coyote00_0155");

    private static float Len(float x, float y) => Mathf.Sqrt(x * x + y * y);

    // A lens along `along`, pointed at both ends: 1 on the spine, 0 at the edge.
    private static float Lens(float across, float along, float half)
    {
        float width = half * (1f - along * along);
        if (width <= 1e-4f) return 0f;
        return Mathf.Clamp01(1f - Mathf.Abs(across) / width) * Mathf.Clamp01((1f - Mathf.Abs(along)) * 5f);
    }

    private static readonly Vector3[] PuffLobes =
    {
        new Vector3(0f, -0.05f, 0.62f), new Vector3(-0.45f, -0.25f, 0.42f), new Vector3(0.47f, -0.22f, 0.44f),
        new Vector3(-0.3f, 0.35f, 0.42f), new Vector3(0.3f, 0.38f, 0.45f), new Vector3(0.02f, 0.55f, 0.36f),
        new Vector3(-0.58f, 0.12f, 0.3f), new Vector3(0.6f, 0.15f, 0.3f)
    };

    // Bumpy cloud: the best of several round lobes, so the bands follow the lobes like a drawn cloud.
    private static float PuffField(float x, float y)
    {
        float best = 0f;
        foreach (Vector3 lobe in PuffLobes)
            best = Mathf.Max(best, 1f - Len(x - lobe.x, y - lobe.y) / lobe.z);
        return best * 0.95f;
    }

    // Puddle: a lumpy blob plus a ring of satellite drops.
    private static float SplatField(float x, float y)
    {
        float angle = Mathf.Atan2(y, x);
        float edge = 0.58f + 0.07f * Mathf.Sin(angle * 5f) + 0.05f * Mathf.Sin(angle * 9f + 1.3f) + 0.03f * Mathf.Sin(angle * 17f);
        float blob = 1f - Len(x, y) / edge;
        float drops = 0f;
        for (int i = 0; i < 9; i++)
        {
            float a = i * 0.7f + Mathf.Sin(i * 3.1f);
            float r = 0.74f + 0.12f * Mathf.Sin(i * 1.7f);
            float s = 0.05f + 0.035f * Mathf.Abs(Mathf.Sin(i * 2.3f));
            drops = Mathf.Max(drops, 1f - Len(x - Mathf.Cos(a) * r, y - Mathf.Sin(a) * r) / s);
        }
        return Mathf.Max(blob, drops * 0.8f);
    }

    // Crystal billboard: a kite with a lit facet and a shade facet, so it reads cut, not round.
    private static float ShardField(float x, float y)
    {
        float tipY = y >= 0.1f ? (y - 0.1f) / 0.9f : (0.1f - y) / 1.1f;
        float width = 0.5f * (1f - tipY);
        if (width <= 0f) return 0f;
        float inside = Mathf.Clamp01(1f - Mathf.Abs(x) / width);
        float facet = x < -0.02f ? 0.9f : (y > 0.1f ? 0.6f : 0.45f);
        return inside < 0.2f ? inside * 2f : facet * Mathf.Clamp01(inside * 3f);
    }

    // Impact burst: 11 spikes of uneven length round a solid middle.
    private static float BurstField(float x, float y)
    {
        float angle = Mathf.Atan2(y, x);
        float spikes = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 5.5f)), 6f);
        float length = 0.4f + 0.55f * spikes * (0.7f + 0.3f * Mathf.Sin(angle * 3f + 1f));
        return 1f - Len(x, y) / length;
    }

    // Flame tongue: round bottom, pointed top, an S-bend in the spine.
    private static float TongueField(float x, float y)
    {
        float spine = 0.14f * Mathf.Sin(y * 2.4f + 0.6f) * (y + 1f) * 0.5f;
        float up = (y + 1f) * 0.5f;
        float width = 0.46f * Mathf.Sqrt(Mathf.Clamp01(1f - up)) * Mathf.Sqrt(Mathf.Clamp01(up * 3.2f));
        if (width <= 1e-4f) return 0f;
        return Mathf.Clamp01(1f - Mathf.Abs(x - spine) / width);
    }

    // Leaf: a lens with a darker midrib and two veins.
    private static float LeafField(float x, float y)
    {
        float body = Lens(x, y * 1.05f, 0.5f);
        if (body <= 0f) return 0f;
        float rib = Mathf.Abs(x) < 0.025f && y > -0.85f ? 0.35f : 1f;
        float vein = Mathf.Abs(Mathf.Abs(x) - (y + 0.2f) * 0.5f) < 0.02f && Mathf.Abs(x) < 0.3f ? 0.5f : 1f;
        return body * Mathf.Min(rib, vein);
    }

    // Petal: rounded with a notch at the top.
    private static float PetalField(float x, float y)
    {
        float body = 1f - Len(x / 0.62f, (y + 0.15f) / 0.85f);
        float notch = Len(x, y - 0.78f) < 0.16f ? 0f : 1f;
        return body * notch;
    }

    // Six arms with side twigs.
    private static float SnowflakeField(float x, float y)
    {
        float best = 0f;
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            best = Mathf.Max(best, Segment(x, y, Vector2.zero, dir * 0.92f, 0.09f));
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 at = dir * 0.5f;
                float b = a + s * 0.8f;
                best = Mathf.Max(best, Segment(x, y, at, at + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * 0.3f, 0.07f));
            }
        }
        return Mathf.Max(best, 1f - Len(x, y) / 0.2f);
    }

    private static float Segment(float x, float y, Vector2 a, Vector2 b, float thickness)
    {
        Vector2 p = new Vector2(x, y);
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
        return 1f - (p - (a + ab * t)).magnitude / thickness;
    }

    // Bubble: a thin rim and an off-centre highlight; the middle is empty.
    private static float BubbleField(float x, float y)
    {
        float rim = 1f - Mathf.Abs(Len(x, y) - 0.86f) / 0.09f;
        float glint = 1f - Len(x + 0.35f, y - 0.38f) / 0.17f;
        return Mathf.Max(rim * 0.7f, glint);
    }

    // Four zigzag bolts in a 2x2 sheet, each a vertical jagged line with a fat white core.
    private static float BoltSheetField(float x, float y)
    {
        int cellX = x < 0f ? 0 : 1;
        int cellY = y < 0f ? 0 : 1;
        float lx = (x - (cellX == 0 ? -0.5f : 0.5f)) * 2f;
        float ly = (y - (cellY == 0 ? -0.5f : 0.5f)) * 2f;
        var random = new System.Random(cellX * 2 + cellY + 11);
        const int Kinks = 7;
        var points = new Vector2[Kinks + 1];
        for (int i = 0; i <= Kinks; i++)
            points[i] = new Vector2(i == 0 || i == Kinks ? 0f : ((float)random.NextDouble() - 0.5f) * 0.8f, -0.92f + 1.84f * i / Kinks);
        float best = 0f;
        for (int i = 0; i < Kinks; i++) best = Mathf.Max(best, Segment(lx, ly, points[i], points[i + 1], 0.11f));
        Vector2 fork = points[3];
        best = Mathf.Max(best, Segment(lx, ly, fork, fork + new Vector2(0.45f, 0.3f), 0.07f) * 0.8f);
        return best;
    }

    // Ground crack: nine jagged rays from the middle, each with a fork.
    private static float CrackField(float x, float y)
    {
        float best = 1f - Len(x, y) / 0.12f;
        var random = new System.Random(5);
        for (int r = 0; r < 9; r++)
        {
            float a = r * Mathf.PI * 2f / 9f + (float)random.NextDouble() * 0.4f;
            Vector2 at = Vector2.zero;
            float length = 0.6f + (float)random.NextDouble() * 0.35f;
            for (int k = 0; k < 5; k++)
            {
                float turn = a + ((float)random.NextDouble() - 0.5f) * 0.7f;
                Vector2 next = at + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * length / 5f;
                float thick = 0.045f * (1f - k / 6f);
                best = Mathf.Max(best, Segment(x, y, at, next, thick));
                if (k == 2)
                {
                    float side = turn + (random.Next(2) == 0 ? 0.8f : -0.8f);
                    best = Mathf.Max(best, Segment(x, y, next, next + new Vector2(Mathf.Cos(side), Mathf.Sin(side)) * 0.18f, thick * 0.6f));
                }
                at = next;
            }
        }
        return best;
    }

    // Magic circle: two rings, a hexagram, tick marks and little glyph bars between the rings.
    private static float RuneField(float x, float y)
    {
        float r = Len(x, y);
        float angle = Mathf.Atan2(y, x);
        float best = 1f - Mathf.Abs(r - 0.92f) / 0.035f;
        best = Mathf.Max(best, 1f - Mathf.Abs(r - 0.74f) / 0.022f);
        best = Mathf.Max(best, 1f - Mathf.Abs(r - 0.3f) / 0.02f);
        if (r > 0.76f && r < 0.9f)
        {
            float cell = Mathf.Repeat(angle / (Mathf.PI * 2f) * 24f, 1f);
            float glyph = cell > 0.25f && cell < 0.75f && Mathf.Abs(r - 0.83f) < 0.035f * (0.5f + Mathf.Abs(Mathf.Sin(angle * 7f))) ? 0.9f : 0f;
            float tick = cell < 0.06f ? 0.8f : 0f;
            best = Mathf.Max(best, Mathf.Max(glyph, tick));
        }
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f + Mathf.PI / 2f;
            float b = a + Mathf.PI * 2f / 3f;
            best = Mathf.Max(best, Segment(x, y, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.74f, new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * 0.74f, 0.018f));
        }
        return best;
    }

    // Across U a band, along V broken streaks that tile, for helices and cylinders scrolling along their flow.
    private static float StripesField(float x, float y)
    {
        float across = 1f - Mathf.Abs(x);
        float v = (y + 1f) * 0.5f;
        float streak = 0f;
        for (int i = 0; i < 3; i++)
        {
            float centre = (i * 0.37f + 0.1f) % 1f;
            float length = 0.18f + i * 0.06f;
            float lane = -0.5f + i * 0.5f;
            float d = Mathf.Abs(Mathf.Repeat(v - centre + 0.5f, 1f) - 0.5f);
            float along = 1f - d / length;
            float side = 1f - Mathf.Abs(x - lane * 0.5f) / 0.45f;
            streak = Mathf.Max(streak, Mathf.Min(along, side));
        }
        return Mathf.Clamp01(streak) * Mathf.Clamp01(across * 3f);
    }

    // Feather: a lens with a spine and slanted barbs.
    private static float FeatherField(float x, float y)
    {
        float body = Lens(x, y, 0.38f);
        if (body <= 0f) return 0f;
        float barb = Mathf.Repeat((y - Mathf.Abs(x) * 0.8f) * 9f, 1f) < 0.15f ? 0.55f : 1f;
        float spine = Mathf.Abs(x) < 0.03f ? 0.4f : 1f;
        return body * Mathf.Min(barb, spine);
    }

    private static Texture2D Tex(string name, Func<float, float, float> field, int size = Size, bool tile = false)
    {
        string path = $"{Folder}/T_EFX_{name}.png";
        if (Cache.TryGetValue(path, out UnityEngine.Object cached)) return (Texture2D)cached;
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null && !rebuild)
        {
            Cache[path] = existing;
            return existing;
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        for (int j = 0; j < size; j++)
        for (int i = 0; i < size; i++)
        {
            // 2x2 supersample so thin lines keep a clean edge.
            float sum = 0f;
            for (int s = 0; s < 4; s++)
            {
                float x = ((i + 0.25f + 0.5f * (s & 1)) / size) * 2f - 1f;
                float y = ((j + 0.25f + 0.5f * (s >> 1)) / size) * 2f - 1f;
                sum += Mathf.Clamp01(field(x, y));
            }
            byte v = (byte)Mathf.RoundToInt(sum * 0.25f * 255f);
            pixels[j * size + i] = new Color32(v, v, v, 255);
        }
        texture.SetPixels32(pixels);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = false;
        importer.mipmapEnabled = true;
        importer.alphaSource = TextureImporterAlphaSource.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.SaveAndReimport();

        var result = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Cache[path] = result;
        return result;
    }

    // ---------- Meshes ----------

    public static Mesh Ring => MeshAsset("Ring", () => Annulus(0.8f, 1f, 64));
    public static Mesh RingWide => MeshAsset("RingWide", () => Annulus(0.45f, 1f, 64));
    public static Mesh Disc => MeshAsset("Disc", DiscMesh);
    public static Mesh Dome => MeshAsset("Dome", () => Lathe(24, 12, v => Mathf.Cos(v * Mathf.PI * 0.5f), v => Mathf.Sin(v * Mathf.PI * 0.5f)));
    public static Mesh Cylinder => MeshAsset("Cylinder", () => Lathe(32, 4, v => 1f, v => v));
    public static Mesh Funnel => MeshAsset("Funnel", () => Lathe(32, 6, v => 0.25f + 0.75f * Mathf.Sqrt(v), v => v));
    public static Mesh Helix => MeshAsset("Helix", () => HelixMesh(2.5f, 0.55f, 1f, 0.22f));
    public static Mesh HelixTight => MeshAsset("HelixTight", () => HelixMesh(4f, 0.9f, 1f, 0.12f));
    public static Mesh Crescent => MeshAsset("Crescent", CrescentMesh);
    public static Mesh Crystal => MeshAsset("Crystal", CrystalMesh);
    public static Mesh Spike => MeshAsset("Spike", () => SpikeMesh(5, 0.32f, 1.25f, 0.12f));
    public static Mesh Thorn => MeshAsset("Thorn", () => SpikeMesh(4, 0.16f, 1f, 0.35f));
    public static Mesh[] Rocks => new[] { MeshAsset("Rock0", () => RockMesh(1)), MeshAsset("Rock1", () => RockMesh(2)), MeshAsset("Rock2", () => RockMesh(3)) };

    private static Mesh MeshAsset(string name, Func<Mesh> make)
    {
        string path = $"{Folder}/Mesh_EFX_{name}.asset";
        if (Cache.TryGetValue(path, out UnityEngine.Object cached)) return (Mesh)cached;
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null && !rebuild)
        {
            Cache[path] = existing;
            return existing;
        }

        Mesh mesh = make();
        mesh.name = $"Mesh_EFX_{name}";
        mesh.RecalculateBounds();
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            mesh = existing;
            EditorUtility.SetDirty(mesh);
        }
        else AssetDatabase.CreateAsset(mesh, path);
        Cache[path] = mesh;
        return mesh;
    }

    private static Mesh Build(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles)
    {
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        var colours = new Color32[vertices.Count];
        for (int i = 0; i < colours.Length; i++) colours[i] = new Color32(255, 255, 255, 255);
        mesh.colors32 = colours;
        if (normals != null) mesh.SetNormals(normals);
        else mesh.RecalculateNormals();
        return mesh;
    }

    // Flat ring on the ground (XZ, +Y up). U runs round, V from inner to outer edge.
    private static Mesh Annulus(float inner, float outer, int segments)
    {
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v.Add(dir * inner);
            v.Add(dir * outer);
            uv.Add(new Vector2((float)i / segments, 0f));
            uv.Add(new Vector2((float)i / segments, 1f));
            if (i == segments) continue;
            int b = i * 2;
            t.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 });
        }
        return Build(v, null, uv, t);
    }

    // Flat disc, planar UVs, so ground textures (cracks, runes, puddles) lie on it unwarped.
    private static Mesh DiscMesh()
    {
        var v = new List<Vector3> { Vector3.zero };
        var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
        var t = new List<int>();
        const int Segments = 48;
        for (int i = 0; i <= Segments; i++)
        {
            float a = i * Mathf.PI * 2f / Segments;
            v.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
            uv.Add(new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f));
            if (i > 0) t.AddRange(new[] { 0, i + 1, i });
        }
        return Build(v, null, uv, t);
    }

    // Revolved round Y: radius(v) and height(v) for v from 0 (bottom) to 1 (top). U round, V up. Open, Cull Off.
    private static Mesh Lathe(int sides, int rings, Func<float, float> radius, Func<float, float> height)
    {
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        for (int r = 0; r <= rings; r++)
        {
            float k = (float)r / rings;
            for (int s = 0; s <= sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                v.Add(new Vector3(Mathf.Cos(a) * radius(k), height(k), Mathf.Sin(a) * radius(k)));
                uv.Add(new Vector2((float)s / sides, k));
                if (r == rings || s == sides) continue;
                int b = r * (sides + 1) + s;
                int up = b + sides + 1;
                t.AddRange(new[] { b, up, up + 1, b, up + 1, b + 1 });
            }
        }
        return Build(v, null, uv, t);
    }

    // A ribbon winding up round Y from y 0 to 1, widening from r0 to r1. U across the ribbon, V along it.
    private static Mesh HelixMesh(float turns, float r0, float r1, float halfWidth)
    {
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        int steps = Mathf.CeilToInt(turns * 40f);
        for (int i = 0; i <= steps; i++)
        {
            float k = (float)i / steps;
            float a = k * turns * Mathf.PI * 2f;
            float r = Mathf.Lerp(r0, r1, k);
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float y = k;
            v.Add(dir * r + Vector3.up * (y - halfWidth * 0.5f));
            v.Add(dir * (r + halfWidth * 0.3f) + Vector3.up * (y + halfWidth * 0.5f));
            uv.Add(new Vector2(0f, k * turns));
            uv.Add(new Vector2(1f, k * turns));
            if (i == steps) continue;
            int b = i * 2;
            t.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 });
        }
        return Build(v, null, uv, t);
    }

    // A flat crescent in front of the pivot (XZ, bulging to +Z), 160 degrees, fat in the middle, sharp tips.
    // U across (0 inner, 1 outer edge), V along (0..1 tip to tip).
    private static Mesh CrescentMesh()
    {
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        const int Steps = 40;
        for (int i = 0; i <= Steps; i++)
        {
            float k = (float)i / Steps;
            float a = Mathf.Lerp(-80f, 80f, k) * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            float thick = 0.32f * Mathf.Pow(Mathf.Sin(k * Mathf.PI), 0.8f);
            v.Add(dir * (1f - thick));
            v.Add(dir * 1f);
            uv.Add(new Vector2(0f, k));
            uv.Add(new Vector2(1f, k));
            if (i == Steps) continue;
            int b = i * 2;
            t.AddRange(new[] { b, b + 3, b + 1, b, b + 2, b + 3 });
        }
        return Build(v, null, uv, t);
    }

    // Flat-shaded triangles from a point list: every face gets its own vertices and normal.
    private static Mesh Faceted(List<Vector3> points, List<int> faces, float vScale)
    {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        for (int f = 0; f < faces.Count; f += 3)
        {
            Vector3 a = points[faces[f]], b = points[faces[f + 1]], c = points[faces[f + 2]];
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            Vector3 centre = (a + b + c) / 3f;
            if (Vector3.Dot(normal, centre) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            foreach (Vector3 p in new[] { a, b, c })
            {
                t.Add(v.Count);
                v.Add(p);
                n.Add(normal);
                uv.Add(new Vector2(Mathf.Atan2(p.z, p.x) / (Mathf.PI * 2f) + 0.5f, p.y * vScale));
            }
        }
        return Build(v, n, uv, t);
    }

    // Long hexagonal crystal along +Y: short bottom point, two twisted rings, long top point.
    private static Mesh CrystalMesh()
    {
        var p = new List<Vector3> { new Vector3(0f, -0.3f, 0f), new Vector3(0f, 1f, 0f) };
        for (int ring = 0; ring < 2; ring++)
        for (int i = 0; i < 6; i++)
        {
            float a = (i + ring * 0.35f) * Mathf.PI / 3f;
            float r = ring == 0 ? 0.2f : 0.17f;
            p.Add(new Vector3(Mathf.Cos(a) * r, ring == 0 ? 0f : 0.55f, Mathf.Sin(a) * r));
        }
        var f = new List<int>();
        for (int i = 0; i < 6; i++)
        {
            int j = (i + 1) % 6;
            int lo = 2 + i, loN = 2 + j, hi = 8 + i, hiN = 8 + j;
            f.AddRange(new[] { 0, lo, loN, lo, hi, hiN, lo, hiN, loN, hi, 1, hiN });
        }
        return Faceted(p, f, 0.77f);
    }

    // N-sided spike along +Y with its pivot at the base, leaning a little so a ring of them looks hand-placed.
    private static Mesh SpikeMesh(int sides, float radius, float height, float lean)
    {
        var p = new List<Vector3> { new Vector3(lean * height, height, 0f), Vector3.down * 0.05f };
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            float r = radius * (0.85f + 0.3f * Mathf.Abs(Mathf.Sin(a * 2.3f)));
            p.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
        }
        var f = new List<int>();
        for (int i = 0; i < sides; i++)
        {
            int a = 2 + i, b = 2 + (i + 1) % sides;
            f.AddRange(new[] { 0, a, b, 1, b, a });
        }
        return Faceted(p, f, 1f / height);
    }

    // A chunky rock: an icosahedron with each corner pushed in or out.
    private static Mesh RockMesh(int seed)
    {
        float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
        var p = new List<Vector3>
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
            new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
            new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1)
        };
        var random = new System.Random(seed);
        for (int i = 0; i < p.Count; i++)
            p[i] = Vector3.Scale(p[i].normalized * 0.5f * (0.75f + 0.45f * (float)random.NextDouble()), new Vector3(1f, 0.8f, 1f));
        var f = new List<int>
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };
        return Faceted(p, f, 1f);
    }
}
