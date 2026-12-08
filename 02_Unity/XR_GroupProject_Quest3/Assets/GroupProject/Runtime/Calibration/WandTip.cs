using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace XRE.GroupProject
{
    // Finds the wand tip by least squares over poses taken while pivoting on one point
    public static class PivotFit
    {
        public const float MinSpreadDegrees = 30f, MaxResidualMetres = 0.005f;

        public static bool Solve(IReadOnlyList<SteamVrSpace.Device> poses, out Vector3 tip, out Vector3 pivot, out float rms, out float spreadDegrees)
        {
            tip = pivot = Vector3.zero;
            rms = float.NaN;
            spreadDegrees = 0f;
            if (poses == null || poses.Count < 10) return false;
            var a = new double[6, 6];
            var b = new double[6];
            foreach (var d in poses)
            {
                var row = new double[3, 6];
                for (int i = 0; i < 3; i++)
                {
                    for (int k = 0; k < 3; k++) row[i, k] = d.R[i * 3 + k];
                    row[i, 3 + i] = -1.0;
                }
                double[] rhs = { -d.P.x, -d.P.y, -d.P.z };
                for (int m = 0; m < 6; m++)
                {
                    for (int n = 0; n < 6; n++)
                        for (int i = 0; i < 3; i++) a[m, n] += row[i, m] * row[i, n];
                    for (int i = 0; i < 3; i++) b[m] += row[i, m] * rhs[i];
                }
                spreadDegrees = Mathf.Max(spreadDegrees, SteamVrSpace.AngleBetween(poses[0].R, d.R));
            }
            if (!SolveLinear(a, b, out double[] x)) return false;
            tip = new Vector3((float)x[0], (float)x[1], (float)x[2]);
            pivot = new Vector3((float)x[3], (float)x[4], (float)x[5]);
            double sum = 0;
            foreach (var d in poses) sum += (SteamVrSpace.PointOn(d, tip) - pivot).sqrMagnitude;
            rms = (float)Math.Sqrt(sum / poses.Count);
            return true;
        }

        // Gaussian elimination with partial pivoting
        public static bool SolveLinear(double[,] a, double[] b, out double[] x)
        {
            int n = b.Length;
            var m = (double[,])a.Clone();
            var v = (double[])b.Clone();
            x = new double[n];
            for (int c = 0; c < n; c++)
            {
                int best = c;
                for (int r = c + 1; r < n; r++) if (Math.Abs(m[r, c]) > Math.Abs(m[best, c])) best = r;
                if (Math.Abs(m[best, c]) < 1e-9) return false;
                if (best != c)
                {
                    for (int k = 0; k < n; k++) (m[c, k], m[best, k]) = (m[best, k], m[c, k]);
                    (v[c], v[best]) = (v[best], v[c]);
                }
                for (int r = c + 1; r < n; r++)
                {
                    double f = m[r, c] / m[c, c];
                    for (int k = c; k < n; k++) m[r, k] -= f * m[c, k];
                    v[r] -= f * v[c];
                }
            }
            for (int r = n - 1; r >= 0; r--)
            {
                double s = v[r];
                for (int k = r + 1; k < n; k++) s -= m[r, k] * x[k];
                x[r] = s / m[r, r];
            }
            return true;
        }
    }

    [Serializable]
    public sealed class WandTip
    {
        public string wand = "right";
        public float[] tip = new float[3];
        public float residual_mm;
        public float turned_deg;
        public int poses;
        public string saved = "";

        public Vector3 Tip => tip != null && tip.Length >= 3 ? new Vector3(tip[0], tip[1], tip[2]) : Vector3.zero;
    }

    [Serializable]
    public sealed class WandTips
    {
        public List<WandTip> wands = new List<WandTip>();
        public List<WandTip> handles = new List<WandTip>();

        public static string OverridePath;
        public static string DefaultPath => OverridePath ?? Path.Combine(TutorialStore.DataRoot, "Calibration", "wand_tip.json");

        public WandTip Of(string wand) => wands.Find(w => w.wand == wand);

        public void Set(WandTip t)
        {
            wands.RemoveAll(w => w.wand == t.wand);
            wands.Add(t);
        }

        public WandTip HandleOf(string wand) => handles != null ? handles.Find(w => w.wand == wand) : null;

        public void SetHandle(WandTip t)
        {
            handles ??= new List<WandTip>();
            handles.RemoveAll(w => w.wand == t.wand);
            handles.Add(t);
        }

        public static WandTips Load(string path = null)
        {
            try
            {
                path ??= DefaultPath;
                if (File.Exists(path))
                {
                    var t = JsonUtility.FromJson<WandTips>(File.ReadAllText(path));
                    if (t != null && t.wands != null)
                    {
                        t.handles ??= new List<WandTip>();
                        return t;
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[XRE] The wand tips could not be read: " + e.Message); }
            return new WandTips();
        }

        public bool Save(string path = null)
        {
            try
            {
                path ??= DefaultPath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonUtility.ToJson(this, true));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] The wand tips could not be saved: " + e.Message);
                return false;
            }
        }
    }
}
