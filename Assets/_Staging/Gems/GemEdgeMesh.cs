using System.Collections.Generic;
using UnityEngine;

// Builds the edge-line mesh for a gem, after the Line Art in the stylised crystal's .blend: one strip per hard edge
// of the gem mesh. An edge is hard where its two faces meet at more than Crease Angle (Line Art's crease threshold
// was 174.7°, i.e. ~5° between face normals), or where it borders only one face.
//
// Each strip is a quad whose four corners sit on the edge's two endpoints; Crab/GemEdges spreads it to a constant
// width facing the camera. Per vertex: uv0 (side −1/1, end 0/1), uv1 the other endpoint, uv2 and uv3 the two face
// normals, so the shader can drop edges whose faces both point away (hidden on a convex gem). Object space.
// Flat-shaded meshes split their vertices per face, so edges are matched by position, not index.

namespace CrabSystem
{
    public static class GemEdgeMesh
    {
        private const float CreaseAngle = 5f;
        private const float WeldPrecision = 10000f;

        private struct EdgeFaces
        {
            public Vector3 a;
            public Vector3 b;
            public Vector3 normalA;
            public Vector3 normalB;
            public int faces;
        }

        public static Mesh Build(Mesh source)
        {
            Dictionary<(Vector3Int, Vector3Int), EdgeFaces> edges = CollectEdges(source);

            var vertices = new List<Vector3>();
            var sides = new List<Vector2>();
            var others = new List<Vector3>();
            var normalsA = new List<Vector3>();
            var normalsB = new List<Vector3>();
            var triangles = new List<int>();

            foreach (EdgeFaces edge in edges.Values)
            {
                bool hard = edge.faces == 1 || Vector3.Angle(edge.normalA, edge.normalB) > CreaseAngle;
                if (!hard) continue;

                // The shader measures "across" from each end toward the other, so it flips at the far end:
                // side −1 there is the same side as +1 at the near end.
                int v = vertices.Count;
                AddCorner(edge.a, edge.b, -1f, 0f, edge, vertices, sides, others, normalsA, normalsB);
                AddCorner(edge.a, edge.b, 1f, 0f, edge, vertices, sides, others, normalsA, normalsB);
                AddCorner(edge.b, edge.a, -1f, 1f, edge, vertices, sides, others, normalsA, normalsB);
                AddCorner(edge.b, edge.a, 1f, 1f, edge, vertices, sides, others, normalsA, normalsB);

                triangles.Add(v);
                triangles.Add(v + 1);
                triangles.Add(v + 2);
                triangles.Add(v);
                triangles.Add(v + 2);
                triangles.Add(v + 3);
            }

            var mesh = new Mesh { name = "Gem Edges", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, sides);
            mesh.SetUVs(1, others);
            mesh.SetUVs(2, normalsA);
            mesh.SetUVs(3, normalsB);
            mesh.SetTriangles(triangles, 0);

            // Strips are spread in the shader; pad the bounds so they aren't culled at the gem's edge.
            Bounds bounds = source.bounds;
            bounds.Expand(0.1f);
            mesh.bounds = bounds;
            return mesh;
        }

        private static Dictionary<(Vector3Int, Vector3Int), EdgeFaces> CollectEdges(Mesh source)
        {
            Vector3[] positions = source.vertices;
            int[] triangles = source.triangles;
            var edges = new Dictionary<(Vector3Int, Vector3Int), EdgeFaces>();

            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 p0 = positions[triangles[t]];
                Vector3 p1 = positions[triangles[t + 1]];
                Vector3 p2 = positions[triangles[t + 2]];
                Vector3 normal = Vector3.Cross(p1 - p0, p2 - p0).normalized;

                AddFace(edges, p0, p1, normal);
                AddFace(edges, p1, p2, normal);
                AddFace(edges, p2, p0, normal);
            }
            return edges;
        }

        private static void AddFace(Dictionary<(Vector3Int, Vector3Int), EdgeFaces> edges, Vector3 a, Vector3 b, Vector3 normal)
        {
            Vector3Int keyA = Weld(a);
            Vector3Int keyB = Weld(b);
            var key = Less(keyA, keyB) ? (keyA, keyB) : (keyB, keyA);

            if (!edges.TryGetValue(key, out EdgeFaces edge))
            {
                edges[key] = new EdgeFaces { a = a, b = b, normalA = normal, normalB = normal, faces = 1 };
                return;
            }

            // Triangles inside one flat facet share an edge with the same normal: not a crease, keep the first.
            if (edge.faces == 1) edge.normalB = normal;
            edge.faces++;
            edges[key] = edge;
        }

        private static void AddCorner(Vector3 position, Vector3 other, float side, float end, EdgeFaces edge,
            List<Vector3> vertices, List<Vector2> sides, List<Vector3> others, List<Vector3> normalsA, List<Vector3> normalsB)
        {
            vertices.Add(position);
            sides.Add(new Vector2(side, end));
            others.Add(other);
            normalsA.Add(edge.normalA);
            normalsB.Add(edge.normalB);
        }

        private static Vector3Int Weld(Vector3 p)
        {
            return new Vector3Int(Mathf.RoundToInt(p.x * WeldPrecision), Mathf.RoundToInt(p.y * WeldPrecision), Mathf.RoundToInt(p.z * WeldPrecision));
        }

        private static bool Less(Vector3Int a, Vector3Int b)
        {
            if (a.x != b.x) return a.x < b.x;
            if (a.y != b.y) return a.y < b.y;
            return a.z < b.z;
        }
    }
}
