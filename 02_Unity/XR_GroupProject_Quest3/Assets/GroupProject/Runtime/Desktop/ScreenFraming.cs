using UnityEngine;

namespace XRE.GroupProject
{
    // The screen's camera framing
    public static class ScreenFraming
    {
        public struct Lens
        {
            public float TanHalfV;
            public Vector2 Centre;
            public float FieldOfView => 2f * Mathf.Atan(TanHalfV) * Mathf.Rad2Deg;
        }

        // The lens that fits the box inside the rectangle as large as it goes, centred in it
        public static Lens Fit(Vector3 cameraPosition, Quaternion cameraRotation, Bounds box, Rect viewport, float aspect)
        {
            Quaternion inv = Quaternion.Inverse(cameraRotation);
            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity, minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 v = inv * (c - cameraPosition);
                float z = Mathf.Max(v.z, 0.05f);
                minX = Mathf.Min(minX, v.x / z); maxX = Mathf.Max(maxX, v.x / z);
                minY = Mathf.Min(minY, v.y / z); maxY = Mathf.Max(maxY, v.y / z);
            }
            float rw = viewport.width * 2f, rh = viewport.height * 2f;
            float tan = Mathf.Max((maxY - minY) / rh, (maxX - minX) / (rw * aspect), 0.05f);
            Vector2 mid = new Vector2(viewport.center.x * 2f - 1f, viewport.center.y * 2f - 1f);
            return new Lens
            {
                TanHalfV = tan,
                Centre = new Vector2(mid.x - (minX + maxX) / 2f / (tan * aspect), mid.y - (minY + maxY) / 2f / tan),
            };
        }

        public static Matrix4x4 Projection(Lens lens, float aspect, float near, float far)
        {
            var p = Matrix4x4.Perspective(lens.FieldOfView, aspect, near, far);
            p.m02 = -lens.Centre.x;
            p.m12 = -lens.Centre.y;
            return p;
        }

        public static void Apply(Camera cam, Lens lens, float aspect)
        {
            cam.fieldOfView = lens.FieldOfView;
            cam.aspect = aspect;
            cam.projectionMatrix = Projection(lens, aspect, cam.nearClipPlane, cam.farClipPlane);
        }

        // Where a world point lands in the picture, with the lens
        public static Vector2 ToViewport(Vector3 cameraPosition, Quaternion cameraRotation, Lens lens, float aspect, Vector3 world)
        {
            Vector3 v = Quaternion.Inverse(cameraRotation) * (world - cameraPosition);
            float z = Mathf.Max(v.z, 1e-4f);
            Vector2 ndc = new Vector2(v.x / z / (lens.TanHalfV * aspect) + lens.Centre.x, v.y / z / lens.TanHalfV + lens.Centre.y);
            return (ndc + Vector2.one) / 2f;
        }

        public static void PlacePanel(Vector3 cameraPosition, Quaternion cameraRotation, Lens lens, float aspect, Rect viewport, float depth,
            Vector2 size, out Vector3 centre, out float scale, float alignX = 0.5f, float alignY = 0.5f)
        {
            float worldH = viewport.height * 2f * depth * lens.TanHalfV;
            float worldW = viewport.width * 2f * depth * lens.TanHalfV * aspect;
            scale = Mathf.Min(worldW / Mathf.Max(size.x, 1e-4f), worldH / Mathf.Max(size.y, 1e-4f));
            float spareW = worldW - size.x * scale, spareH = worldH - size.y * scale;
            float x0 = ((viewport.xMin * 2f - 1f) - lens.Centre.x) * depth * lens.TanHalfV * aspect;
            float y0 = ((viewport.yMin * 2f - 1f) - lens.Centre.y) * depth * lens.TanHalfV;
            var local = new Vector3(x0 + spareW * alignX + size.x * scale / 2f, y0 + spareH * alignY + size.y * scale / 2f, depth);
            centre = cameraPosition + cameraRotation * local;
        }

        // The visual angle of a height on the screen seen from a distance
        public static float Degrees(float height, float distance) => 2f * Mathf.Atan2(height / 2f, Mathf.Max(distance, 0.01f)) * Mathf.Rad2Deg;
    }

    // A low-latency smoothing filter for pointing
    public sealed class OneEuroFilter
    {
        readonly float minCutoff, beta, derivativeCutoff;
        Vector2 value, derivative;
        bool started;

        public OneEuroFilter(float minCutoff = 1.2f, float beta = 0.25f, float derivativeCutoff = 1f)
        {
            this.minCutoff = minCutoff;
            this.beta = beta;
            this.derivativeCutoff = derivativeCutoff;
        }

        static float Alpha(float cutoff, float dt)
        {
            float tau = 1f / (2f * Mathf.PI * cutoff);
            return 1f / (1f + tau / Mathf.Max(dt, 1e-4f));
        }

        public void Reset() => started = false;

        public Vector2 Filter(Vector2 x, float dt)
        {
            if (!started)
            {
                started = true;
                value = x;
                derivative = Vector2.zero;
                return x;
            }
            Vector2 d = (x - value) / Mathf.Max(dt, 1e-4f);
            derivative = Vector2.Lerp(derivative, d, Alpha(derivativeCutoff, dt));
            float cutoff = minCutoff + beta * derivative.magnitude;
            value = Vector2.Lerp(value, x, Alpha(cutoff, dt));
            return value;
        }
    }
}
