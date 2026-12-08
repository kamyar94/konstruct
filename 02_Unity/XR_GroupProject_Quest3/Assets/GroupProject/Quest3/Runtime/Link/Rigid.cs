using System;
using UnityEngine;

namespace XRE.GroupProject.Quest3
{
    // A rigid transform in a right-handed room
    public struct Rigid
    {
        public double[] R;      // 3 x 3, row by row
        public double[] T;

        public static Rigid Identity => new Rigid { R = new double[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 }, T = new double[3] };

        public bool Valid
        {
            get
            {
                if (R == null || R.Length != 9 || T == null || T.Length != 3) return false;
                foreach (var v in R) if (double.IsNaN(v) || double.IsInfinity(v)) return false;
                foreach (var v in T) if (double.IsNaN(v) || double.IsInfinity(v)) return false;
                return true;
            }
        }

        public static Rigid From(float[] rows, Vector3 t)
        {
            var r = new double[9];
            for (int i = 0; i < 9; i++) r[i] = rows[i];
            return new Rigid { R = r, T = new double[] { t.x, t.y, t.z } };
        }

        public static Rigid From(double[] rows, double[] t) => new Rigid { R = (double[])rows.Clone(), T = (double[])t.Clone() };

        // From a quaternion of a right-handed rotation, and a position
        public static Rigid FromQuaternion(double x, double y, double z, double w, double[] t)
        {
            double n = Math.Sqrt(x * x + y * y + z * z + w * w);
            if (n < 1e-12) return new Rigid { R = Identity.R, T = (double[])t.Clone() };
            x /= n; y /= n; z /= n; w /= n;
            return new Rigid
            {
                R = new[]
                {
                    1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w),
                    2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w),
                    2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y),
                },
                T = (double[])t.Clone(),
            };
        }

        public double[] Quaternion()
        {
            var m = R;
            double tr = m[0] + m[4] + m[8], x, y, z, w;
            if (tr > 0)
            {
                double s = 2 * Math.Sqrt(tr + 1);
                w = 0.25 * s; x = (m[7] - m[5]) / s; y = (m[2] - m[6]) / s; z = (m[3] - m[1]) / s;
            }
            else if (m[0] > m[4] && m[0] > m[8])
            {
                double s = 2 * Math.Sqrt(1 + m[0] - m[4] - m[8]);
                w = (m[7] - m[5]) / s; x = 0.25 * s; y = (m[1] + m[3]) / s; z = (m[2] + m[6]) / s;
            }
            else if (m[4] > m[8])
            {
                double s = 2 * Math.Sqrt(1 + m[4] - m[0] - m[8]);
                w = (m[2] - m[6]) / s; x = (m[1] + m[3]) / s; y = 0.25 * s; z = (m[5] + m[7]) / s;
            }
            else
            {
                double s = 2 * Math.Sqrt(1 + m[8] - m[0] - m[4]);
                w = (m[3] - m[1]) / s; x = (m[2] + m[6]) / s; y = (m[5] + m[7]) / s; z = 0.25 * s;
            }
            return new[] { x, y, z, w };
        }

        public double[] Apply(double[] p) => new[]
        {
            R[0] * p[0] + R[1] * p[1] + R[2] * p[2] + T[0],
            R[3] * p[0] + R[4] * p[1] + R[5] * p[2] + T[1],
            R[6] * p[0] + R[7] * p[1] + R[8] * p[2] + T[2],
        };

        public double[] Turn(double[] v) => new[]
        {
            R[0] * v[0] + R[1] * v[1] + R[2] * v[2],
            R[3] * v[0] + R[4] * v[1] + R[5] * v[2],
            R[6] * v[0] + R[7] * v[1] + R[8] * v[2],
        };

        public static Rigid operator *(Rigid a, Rigid b)
        {
            var r = new double[9];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    r[i * 3 + j] = a.R[i * 3] * b.R[j] + a.R[i * 3 + 1] * b.R[3 + j] + a.R[i * 3 + 2] * b.R[6 + j];
            var t = a.Apply(b.T);
            return new Rigid { R = r, T = t };
        }

        public Rigid Inverse()
        {
            var r = new[] { R[0], R[3], R[6], R[1], R[4], R[7], R[2], R[5], R[8] };
            var inv = new Rigid { R = r, T = new double[3] };
            var t = inv.Turn(T);
            inv.T = new[] { -t[0], -t[1], -t[2] };
            return inv;
        }

        public static double Distance(double[] a, double[] b) => Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));

        // The angle between two rotations, degrees
        public static double AngleDeg(Rigid a, Rigid b)
        {
            var r = new double[9];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    r[i * 3 + j] = a.R[i] * b.R[j] + a.R[3 + i] * b.R[3 + j] + a.R[6 + i] * b.R[6 + j];
            double cos = (r[0] + r[4] + r[8] - 1.0) / 2.0;
            double sx = r[7] - r[5], sy = r[2] - r[6], sz = r[3] - r[1];
            double sin = 0.5 * Math.Sqrt(sx * sx + sy * sy + sz * sz);
            return Math.Atan2(sin, cos) * 180.0 / Math.PI;
        }

        // Partway from a to b
        public static Rigid Lerp(Rigid a, Rigid b, double s)
        {
            s = Math.Max(0.0, Math.Min(1.0, s));
            var qa = a.Quaternion();
            var qb = b.Quaternion();
            double dot = qa[0] * qb[0] + qa[1] * qb[1] + qa[2] * qb[2] + qa[3] * qb[3];
            if (dot < 0) { for (int i = 0; i < 4; i++) qb[i] = -qb[i]; dot = -dot; }
            double wa, wb;
            if (dot > 0.9995) { wa = 1 - s; wb = s; }
            else
            {
                double th = Math.Acos(dot), sn = Math.Sin(th);
                wa = Math.Sin((1 - s) * th) / sn;
                wb = Math.Sin(s * th) / sn;
            }
            var t = new double[3];
            for (int i = 0; i < 3; i++) t[i] = a.T[i] + (b.T[i] - a.T[i]) * s;
            return FromQuaternion(wa * qa[0] + wb * qb[0], wa * qa[1] + wb * qb[1], wa * qa[2] + wb * qb[2], wa * qa[3] + wb * qb[3], t);
        }

        // The mean of several poses
        public static Rigid Mean(System.Collections.Generic.IReadOnlyList<Rigid> poses)
        {
            if (poses == null || poses.Count == 0) return Identity;
            var q0 = poses[0].Quaternion();
            double[] q = new double[4], t = new double[3];
            foreach (var p in poses)
            {
                var qi = p.Quaternion();
                double d = qi[0] * q0[0] + qi[1] * q0[1] + qi[2] * q0[2] + qi[3] * q0[3];
                double s = d < 0 ? -1 : 1;
                for (int i = 0; i < 4; i++) q[i] += s * qi[i];
                for (int i = 0; i < 3; i++) t[i] += p.T[i] / poses.Count;
            }
            return FromQuaternion(q[0], q[1], q[2], q[3], t);
        }

        // The farthest any of the given points moves between two transforms
        public static double Shift(Rigid a, Rigid b, System.Collections.Generic.IEnumerable<double[]> points)
        {
            double worst = 0;
            foreach (var p in points) worst = Math.Max(worst, Distance(a.Apply(p), b.Apply(p)));
            return worst;
        }

        // A pose in Unity's axes as a right-handed rigid transform, and back
        public static Rigid FromUnity(Pose pose)
        {
            var m = Matrix4x4.Rotate(pose.rotation);
            var r = new double[9];
            double[] f = { 1, 1, -1 };
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++) r[i * 3 + j] = f[i] * f[j] * m[i, j];
            return new Rigid { R = r, T = new double[] { pose.position.x, pose.position.y, -pose.position.z } };
        }

        public Pose ToUnity()
        {
            var m = Matrix4x4.identity;
            float[] f = { 1f, 1f, -1f };
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++) m[i, j] = (float)(f[i] * f[j] * R[i * 3 + j]);
            return new Pose(new Vector3((float)T[0], (float)T[1], (float)-T[2]), UnityEngine.Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1)));
        }

        public float[] RowsF()
        {
            var r = new float[9];
            for (int i = 0; i < 9; i++) r[i] = (float)R[i];
            return r;
        }

        public Vector3 TF => new Vector3((float)T[0], (float)T[1], (float)T[2]);
    }
}
