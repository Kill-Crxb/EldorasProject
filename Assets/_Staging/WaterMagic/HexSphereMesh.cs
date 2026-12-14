using System.Collections.Generic;
using UnityEngine;

// A hex sphere (Goldberg polyhedron): the dual of a subdivided icosahedron, so every cell is a hexagon except twelve
// pentagons. Each cell is its own panel, a fan from its centre, inset by a gap so the panels read as separate tiles.
// For Crab/HexShield:
//   uv0.x  0 at the cell's centre, 1 on its border (a hex-shaped distance, for edge and inner lines)
//   uv1    the cell's centre direction, the same on all its vertices, so a whole cell reacts as one
//   normal the cell's centre direction: flat panels
// Diameter 1 m, like Unity's sphere primitive. A cap below 180 degrees keeps only the cells within that angle of
// the facing direction: a curved wall. Cells: 10 × frequency² + 2 for the whole sphere. Crab/HexShield draws with
// Cull Off and picks the side from the cell's outward normal, so the winding never decides what shows.

namespace CrabSystem
{
    public static class HexSphereMesh
    {
        private const float Radius = 0.5f;

        public static Mesh Build(int frequency, float capDegrees, float gap, Vector3 facing)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            Subdivide(Mathf.Max(1, frequency), points, triangles);

            List<int>[] around = TrianglesAround(points.Count, triangles);
            float minDot = Mathf.Cos(Mathf.Clamp(capDegrees, 0f, 180f) * Mathf.Deg2Rad);
            Vector3 face = facing.normalized;

            var mesh = new MeshData();
            for (int i = 0; i < points.Count; i++)
            {
                if (Vector3.Dot(points[i], face) < minDot) continue;
                AddCell(points[i], around[i], points, triangles, gap, mesh);
            }
            return mesh.ToMesh($"HexSphere_f{frequency}_cap{capDegrees:0}");
        }

        private class MeshData
        {
            public readonly List<Vector3> positions = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<Vector2> radial = new List<Vector2>();
            public readonly List<Vector3> centres = new List<Vector3>();
            public readonly List<int> indices = new List<int>();

            public void Add(Vector3 direction, Vector3 centre, float r)
            {
                positions.Add(direction * Radius);
                normals.Add(centre);
                radial.Add(new Vector2(r, 0f));
                centres.Add(centre);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.indexFormat = positions.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, radial);
                mesh.SetUVs(1, centres);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // One panel: the corners are the centroids of the triangles round the point, sorted by angle, pulled in by gap.
        private static void AddCell(Vector3 centre, List<int> touching, List<Vector3> points, List<int> triangles, float gap, MeshData mesh)
        {
            var corners = new List<Vector3>();
            foreach (int t in touching)
                corners.Add((points[triangles[t]] + points[triangles[t + 1]] + points[triangles[t + 2]]).normalized);

            Vector3 tangent = Vector3.Cross(centre, Mathf.Abs(centre.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 bitangent = Vector3.Cross(centre, tangent);
            corners.Sort((a, b) => Angle(a, tangent, bitangent).CompareTo(Angle(b, tangent, bitangent)));

            int start = mesh.positions.Count;
            mesh.Add(centre, centre, 0f);
            foreach (Vector3 corner in corners)
                mesh.Add(Vector3.Lerp(centre, corner, 1f - gap).normalized, centre, 1f);

            for (int k = 0; k < corners.Count; k++)
            {
                int a = start + 1 + k;
                int b = start + 1 + (k + 1) % corners.Count;
                // Unity is left-handed: a positive cross along the centre means start, a, b runs clockwise seen
                // from outside, which is Unity's front face.
                bool clockwise = Vector3.Dot(Vector3.Cross(mesh.positions[a] - mesh.positions[start], mesh.positions[b] - mesh.positions[start]), centre) > 0f;
                mesh.indices.Add(start);
                mesh.indices.Add(clockwise ? a : b);
                mesh.indices.Add(clockwise ? b : a);
            }
        }

        private static float Angle(Vector3 v, Vector3 tangent, Vector3 bitangent)
        {
            return Mathf.Atan2(Vector3.Dot(v, bitangent), Vector3.Dot(v, tangent));
        }

        // For each point, the start index of every triangle that uses it.
        private static List<int>[] TrianglesAround(int count, List<int> triangles)
        {
            var around = new List<int>[count];
            for (int i = 0; i < count; i++) around[i] = new List<int>();
            for (int t = 0; t < triangles.Count; t += 3)
            {
                around[triangles[t]].Add(t);
                around[triangles[t + 1]].Add(t);
                around[triangles[t + 2]].Add(t);
            }
            return around;
        }

        // Each icosahedron face split into frequency² triangles on a barycentric grid, points pushed onto the sphere
        // and shared between faces.
        private static void Subdivide(int frequency, List<Vector3> points, List<int> triangles)
        {
            (Vector3[] corners, int[] faces) = Icosahedron();
            var lookup = new Dictionary<Vector3Int, int>();

            for (int f = 0; f < faces.Length; f += 3)
            {
                Vector3 a = corners[faces[f]];
                Vector3 b = corners[faces[f + 1]];
                Vector3 c = corners[faces[f + 2]];
                for (int i = 0; i < frequency; i++)
                for (int j = 0; j < frequency - i; j++)
                {
                    int p0 = Point(a, b, c, i, j, frequency, points, lookup);
                    int p1 = Point(a, b, c, i + 1, j, frequency, points, lookup);
                    int p2 = Point(a, b, c, i, j + 1, frequency, points, lookup);
                    triangles.Add(p0); triangles.Add(p1); triangles.Add(p2);
                    if (j + i + 1 >= frequency) continue;

                    int p3 = Point(a, b, c, i + 1, j + 1, frequency, points, lookup);
                    triangles.Add(p1); triangles.Add(p3); triangles.Add(p2);
                }
            }
        }

        private static int Point(Vector3 a, Vector3 b, Vector3 c, int i, int j, int frequency, List<Vector3> points, Dictionary<Vector3Int, int> lookup)
        {
            Vector3 p = (a + (b - a) * i / frequency + (c - a) * j / frequency).normalized;
            var key = Vector3Int.RoundToInt(p * 100000f);
            if (lookup.TryGetValue(key, out int index)) return index;

            lookup[key] = points.Count;
            points.Add(p);
            return points.Count - 1;
        }

        private static (Vector3[], int[]) Icosahedron()
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] v =
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < v.Length; i++) v[i] = v[i].normalized;

            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            return (v, f);
        }
    }
}
