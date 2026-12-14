using System.Collections.Generic;
using UnityEngine;

// A smooth sphere for the smoke puffs, 1 m across: an icosahedron split four times (2562 vertices). Far rounder
// than the built-in UV sphere, and its vertices are spread evenly, so the merged joins and the toon bands stay
// clean. Built once and shared. The sky clouds ask for fewer splits (3 = 642 vertices): their spheres are far away.

namespace CrabSystem
{
    public static class SmokeMesh
    {
        private const int Splits = 4;
        private const float Radius = 0.5f;

        private static readonly Mesh[] spheres = new Mesh[Splits + 1];

        public static Mesh Sphere() => Sphere(Splits);

        public static Mesh Sphere(int splits)
        {
            splits = Mathf.Clamp(splits, 1, Splits);
            if (spheres[splits] != null) return spheres[splits];

            var vertices = new List<Vector3>();
            var triangles = new List<int>(Icosahedron(vertices));
            var midpoints = new Dictionary<long, int>();
            for (int i = 0; i < splits; i++)
                triangles = Split(triangles, vertices, midpoints);

            for (int i = 0; i < vertices.Count; i++)
                vertices[i] = vertices[i].normalized * Radius;

            var sphere = new Mesh { name = $"SmokeSphere{splits}", hideFlags = HideFlags.DontSave };
            sphere.SetVertices(vertices);
            sphere.SetTriangles(triangles, 0);
            sphere.RecalculateNormals();
            sphere.RecalculateBounds();
            spheres[splits] = sphere;
            return sphere;
        }

        private static int[] Icosahedron(List<Vector3> vertices)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            vertices.AddRange(new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            });

            return new[]
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
        }

        // Each triangle becomes four; an edge's midpoint is shared by the two triangles on it.
        private static List<int> Split(List<int> triangles, List<Vector3> vertices, Dictionary<long, int> midpoints)
        {
            var result = new List<int>(triangles.Count * 4);
            for (int i = 0; i < triangles.Count; i += 3)
            {
                int a = triangles[i];
                int b = triangles[i + 1];
                int c = triangles[i + 2];
                int ab = Midpoint(a, b, vertices, midpoints);
                int bc = Midpoint(b, c, vertices, midpoints);
                int ca = Midpoint(c, a, vertices, midpoints);
                result.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }

            return result;
        }

        private static int Midpoint(int a, int b, List<Vector3> vertices, Dictionary<long, int> midpoints)
        {
            long key = ((long)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
            if (midpoints.TryGetValue(key, out int index)) return index;

            vertices.Add((vertices[a].normalized + vertices[b].normalized) * 0.5f);
            midpoints[key] = vertices.Count - 1;
            return vertices.Count - 1;
        }
    }
}
