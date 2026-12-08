using System;
using System.IO;
using UnityEngine;

namespace XRE.GroupProject
{
    [Serializable]
    public sealed class TvScreen
    {
        // As placed
        public Vector3[] corners = new Vector3[0];
        // The rectangle fitted to them
        public Vector3 centre;
        public Vector3 right = Vector3.right;
        public Vector3 up = Vector3.up;
        public float width;
        public float height;
        public float fitRms;
        public string placed = "";
        public string wand = "";
        public Vector3 tipInAim;

        public Vector3 Inward => Vector3.Cross(right, up).normalized;
        public bool Valid => width > 0.1f && height > 0.1f && corners != null && corners.Length == 4;
        public float DiagonalInches => Mathf.Sqrt(width * width + height * height) / 0.0254f;
        public float Aspect => height > 0f ? width / height : 16f / 9f;

        public const string FileName = "tv_screen.json";

        public static readonly Vector3 ViveRingTip = new Vector3(0f, -0.0469f, 0.0380f);

        public Vector3 Corner(int i) => centre + right * ((i == 1 || i == 2 ? 0.5f : -0.5f) * width) + up * ((i < 2 ? 0.5f : -0.5f) * height);

        // Fits a rectangle to four corners
        public static TvScreen Fit(Vector3[] c, Vector3? viewer = null)
        {
            if (c == null || c.Length != 4) throw new ArgumentException("Four corners are needed.");
            var tv = new TvScreen { corners = (Vector3[])c.Clone() };
            tv.centre = (c[0] + c[1] + c[2] + c[3]) / 4f;
            Vector3 x = (c[1] - c[0]) + (c[2] - c[3]);
            Vector3 y = (c[0] - c[3]) + (c[1] - c[2]);
            if (x.sqrMagnitude < 1e-6f || y.sqrMagnitude < 1e-6f) throw new ArgumentException("The corners are on top of each other.");
            x.Normalize();
            Vector3 inward = Vector3.Cross(x, y).normalized;
            if (inward.sqrMagnitude < 0.5f) throw new ArgumentException("The corners lie on a line.");
            Vector3 level = Vector3.ProjectOnPlane(x, Vector3.up);
            if (Mathf.Abs(Vector3.Dot(inward, Vector3.up)) < 0.5f && level.sqrMagnitude > 0.5f)
            {
                level.Normalize();
                Vector3 n = Vector3.ProjectOnPlane(inward, level).normalized;
                x = level;
                inward = n;
            }
            tv.right = x;
            tv.up = Vector3.Cross(inward, x).normalized;
            tv.width = (Vector3.Dot(c[1] - c[0], tv.right) + Vector3.Dot(c[2] - c[3], tv.right)) / 2f;
            tv.height = (Vector3.Dot(c[0] - c[3], tv.up) + Vector3.Dot(c[1] - c[2], tv.up)) / 2f;
            if (tv.width <= 0f || tv.height <= 0f) throw new ArgumentException("The corners were touched in the wrong order.");
            if (viewer.HasValue && tv.InFront(viewer.Value) <= 0f) throw new ArgumentException("The corners were touched in the wrong order.");
            float sum = 0f;
            for (int i = 0; i < 4; i++) sum += (c[i] - tv.Corner(i)).sqrMagnitude;
            tv.fitRms = Mathf.Sqrt(sum / 4f);
            return tv;
        }

        // Where a ray meets the picture, as bottom left to top right
        public bool Hit(Ray ray, out Vector2 uv, out float distance)
        {
            uv = default;
            distance = 0f;
            if (!Valid) return false;
            Vector3 n = Inward;
            float along = Vector3.Dot(ray.direction, n);
            if (along < 0.05f) return false;
            float before = Vector3.Dot(centre - ray.origin, n);
            if (before < 0.02f) return false;                      // at or behind the screen
            distance = before / along;
            Vector3 p = ray.origin + ray.direction * distance - centre;
            uv = new Vector2(Vector3.Dot(p, right) / width + 0.5f, Vector3.Dot(p, up) / height + 0.5f);
            return true;
        }

        // A point on the picture back in tracking space
        public Vector3 PointAt(Vector2 uv) => centre + right * ((uv.x - 0.5f) * width) + up * ((uv.y - 0.5f) * height);

        // Distance from a point to the screen's plane, positive in front of it
        public float InFront(Vector3 p) => Vector3.Dot(centre - p, Inward);

        public static string SettingsDir()
        {
            string env = Environment.GetEnvironmentVariable("XRE_SETTINGS_DIR");
            if (!string.IsNullOrEmpty(env)) return env;
            string project = ProjectPaths.Root;
            return Path.Combine(project, "05_Data", "Settings");
        }

        public static string DefaultPath => Path.Combine(SettingsDir(), FileName);

        public static TvScreen Load(string path = null)
        {
            path ??= DefaultPath;
            try
            {
                if (!File.Exists(path)) return null;
                var tv = JsonUtility.FromJson<TvScreen>(File.ReadAllText(path));
                return tv != null && tv.Valid ? tv : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] TV placement not read from " + path + ": " + e.Message);
                return null;
            }
        }

        public void Save(string path = null)
        {
            path ??= DefaultPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(this, true));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        public string Describe() =>
            $"{DiagonalInches:0} inch picture, {width * 100f:0} by {height * 100f:0} cm, corners within {fitRms * 100f:0.0} cm";
    }
}
