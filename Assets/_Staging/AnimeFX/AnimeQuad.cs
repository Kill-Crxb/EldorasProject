using UnityEngine;

// A 1 m quad facing -Z and the matrices that turn it to the camera: rolled to an angle, or
// stretched along a direction as seen on screen (a streak); and a white octahedron for debris chips. Shared by the
// world effects that draw cards. Built meshes carry white vertex colour, which Crab/VFXGeneric multiplies in.

namespace CrabSystem
{
    public static class AnimeQuad
    {
        private static Mesh quad;
        private static Mesh chip;

        public static Mesh Mesh => quad != null ? quad : quad = Build();
        public static Mesh Chip => chip != null ? chip : chip = BuildChip();

        public static Vector3 CameraForward(Vector3 fallback)
        {
            Camera camera = Camera.main;
            return camera != null ? camera.transform.forward : fallback;
        }

        public static Matrix4x4 Facing(Vector3 position, float size, float roll)
        {
            Vector3 forward = CameraForward(Vector3.forward);
            Quaternion turn = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            return Matrix4x4.TRS(position, turn, new Vector3(size, size, 1f));
        }

        public static Matrix4x4 Along(Vector3 position, Vector3 direction, float length, float width)
        {
            Vector3 forward = CameraForward(Vector3.forward);
            Vector3 right = Vector3.ProjectOnPlane(direction, forward);
            if (right.sqrMagnitude < 1e-6f) right = Vector3.Cross(Vector3.up, forward);
            right.Normalize();
            Vector3 up = Vector3.Cross(forward, right);
            Quaternion turn = Quaternion.LookRotation(forward, up);
            return Matrix4x4.TRS(position, turn, new Vector3(length, width, 1f));
        }

        // The roll that lays the quad's X axis along a direction as seen on screen.
        public static float RollAlong(Vector3 direction)
        {
            Vector3 forward = CameraForward(Vector3.forward);
            Quaternion facing = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 local = Quaternion.Inverse(facing) * direction;
            return Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
        }

        private static Mesh Build()
        {
            var mesh = new Mesh { name = "AnimeQuad", hideFlags = HideFlags.DontSave };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            return mesh;
        }

        private static Mesh BuildChip()
        {
            Vector3[] corners = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int[] faces = { 0, 2, 4, 2, 1, 4, 1, 3, 4, 3, 0, 4, 2, 0, 5, 1, 2, 5, 3, 1, 5, 0, 3, 5 };
            var vertices = new Vector3[corners.Length];
            var colours = new Color[corners.Length];
            for (int i = 0; i < corners.Length; i++)
                vertices[i] = corners[i] * 0.5f;
            for (int i = 0; i < colours.Length; i++)
                colours[i] = Color.white;

            var mesh = new Mesh { name = "AnimeChip", hideFlags = HideFlags.DontSave };
            mesh.vertices = vertices;
            mesh.colors = colours;
            mesh.uv = new Vector2[corners.Length];
            mesh.triangles = faces;
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
