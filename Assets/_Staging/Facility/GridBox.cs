using UnityEngine;

// A box mesh whose UVs are in metres, so a grid texture keeps a true 1 m square on every face whatever the box's
// size. The Bay's generated slab, rims and ramp use it in place of a scaled cube, whose UVs stretch 0-1 across each
// face. UV origin is the box's Bay-local minimum corner, so neighbouring pieces line their grid lines up. The
// material's Base Map tiling turns metres into texture repeats (the Kenney prototype grids are 8 m a tile: 1/8).

namespace CrabSystem
{
    public static class GridBox
    {
        public const string MeshName = "GridBox";

        // Each face: its outward normal and the two axes its UVs run along.
        static readonly (Vector3 normal, int u, int v)[] Faces =
        {
            (Vector3.up, 0, 2), (Vector3.down, 0, 2),
            (Vector3.right, 2, 1), (Vector3.left, 2, 1),
            (Vector3.forward, 0, 1), (Vector3.back, 0, 1)
        };

        // size: the box in metres, centred on the mesh origin. uvOrigin: where its minimum corner sits in Bay metres.
        public static Mesh Build(Vector3 size, Vector3 uvOrigin)
        {
            var vertices = new Vector3[24];
            var normals = new Vector3[24];
            var uvs = new Vector2[24];
            var triangles = new int[36];
            Vector3 half = size * 0.5f;

            for (int f = 0; f < Faces.Length; f++)
            {
                (Vector3 n, int u, int v) = Faces[f];
                Vector3 uAxis = Vector3.zero, vAxis = Vector3.zero;
                uAxis[u] = 1f;
                vAxis[v] = 1f;

                Vector3 centre = Vector3.Scale(n, half);
                Vector3 du = uAxis * half[u], dv = vAxis * half[v];
                Vector3[] corners = { centre - du - dv, centre + du - dv, centre + du + dv, centre - du + dv };

                // Unity faces front where cross(p1 - p0, p2 - p0) points; flip the quad if it points inward.
                bool flip = Vector3.Dot(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]), n) < 0f;
                int b = f * 4;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = corners[i];
                    vertices[b + i] = p;
                    normals[b + i] = n;
                    uvs[b + i] = new Vector2(p[u] + half[u] + uvOrigin[u], p[v] + half[v] + uvOrigin[v]);
                }

                int t = f * 6;
                if (flip) { triangles[t] = b; triangles[t + 1] = b + 2; triangles[t + 2] = b + 1; triangles[t + 3] = b; triangles[t + 4] = b + 3; triangles[t + 5] = b + 2; }
                else { triangles[t] = b; triangles[t + 1] = b + 1; triangles[t + 2] = b + 2; triangles[t + 3] = b; triangles[t + 4] = b + 2; triangles[t + 5] = b + 3; }
            }

            var mesh = new Mesh { name = MeshName, hideFlags = HideFlags.DontSave };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
