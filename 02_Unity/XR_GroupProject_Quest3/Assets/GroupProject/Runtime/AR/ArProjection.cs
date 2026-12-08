using UnityEngine;

namespace XRE.GroupProject
{
    // The geometry of the headset cameras' pictures on the room
    public static class ArProjection
    {
        // An OpenVR pose as a pose in Unity's tracking space
        public static Pose ToUnity(Matrix4x4 openVr)
        {
            var m = new float[12];
            for (int i = 0; i < 12; i++) m[i] = openVr[i / 4, i % 4];
            return HeadsetCamera.ToUnity(m);
        }

        public static Matrix4x4 WorldToCamera(Matrix4x4 cameraPoseOpenVr, Matrix4x4 trackingToWorld)
        {
            Pose p = ToUnity(cameraPoseOpenVr);
            Matrix4x4 cameraToWorld = trackingToWorld * Matrix4x4.TRS(p.position, p.rotation, Vector3.one);
            return Matrix4x4.Scale(new Vector3(1f, -1f, 1f)) * cameraToWorld.inverse;
        }

        // Where a world point falls in a camera's own picture and how far ahead of the camera it is
        public static Vector3 Project(Matrix4x4 worldToCamera, Vector2 focal, Vector2 centre, Vector3 world)
        {
            Vector3 p = worldToCamera.MultiplyPoint3x4(world);
            if (p.z <= 1e-6f) return new Vector3(0f, 0f, p.z);
            return new Vector3(focal.x * p.x / p.z + centre.x, focal.y * p.y / p.z + centre.y, p.z);
        }

        // How far inside what the camera saw a world point is
        public static float Inside(Matrix4x4 worldToCamera, Vector2 focal, Vector2 centre, Vector2 picture, Vector4 valid, Vector3 world)
        {
            Vector3 p = worldToCamera.MultiplyPoint3x4(world);
            if (p.z < 0.02f) return -1f;
            var n = new Vector2(p.x / p.z, p.y / p.z);
            float rho = n.magnitude, theta = Mathf.Atan(rho);
            Vector2 a = rho > 1e-6f ? n * (theta / rho) : n;
            float inside = Mathf.Min(Mathf.Min(valid.x + a.x, valid.y - a.x), Mathf.Min(valid.z + a.y, valid.w - a.y));
            var px = new Vector2(focal.x * n.x + centre.x, focal.y * n.y + centre.y);
            float edge = Mathf.Min(Mathf.Min(px.x, picture.x - px.x), Mathf.Min(px.y, picture.y - px.y)) / focal.x;
            return Mathf.Min(inside, edge);
        }

        // What each camera saw
        public static Vector4 Valid(int camera, float blindBand) =>
            camera == 0 ? new Vector4(1.3f, 1.3f, 1.6f, blindBand) : new Vector4(1.3f, 1.3f, blindBand, 1.6f);

        // A square on the floor, size metres a side, centred on the origin
        public static Mesh FloorMesh(float size)
        {
            float h = size / 2f;
            var m = new Mesh { name = "Real Floor" };
            m.vertices = new[] { new Vector3(-h, 0f, -h), new Vector3(h, 0f, -h), new Vector3(-h, 0f, h), new Vector3(h, 0f, h) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        // A sphere of radius 1
        public static Mesh SphereMesh(int around = 32, int high = 16)
        {
            var v = new Vector3[(around + 1) * (high + 1)];
            for (int j = 0; j <= high; j++)
            {
                float lat = Mathf.PI * j / high - Mathf.PI / 2f;
                for (int i = 0; i <= around; i++)
                {
                    float lon = 2f * Mathf.PI * i / around;
                    v[j * (around + 1) + i] = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                }
            }
            var t = new int[around * high * 6];
            int k = 0;
            for (int j = 0; j < high; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = j * (around + 1) + i, b = a + 1, c = a + around + 1, d = c + 1;
                    t[k++] = a; t[k++] = c; t[k++] = b;
                    t[k++] = b; t[k++] = c; t[k++] = d;
                }
            var m = new Mesh { name = "Room Backdrop", vertices = v, triangles = t };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            return m;
        }
    }
}
