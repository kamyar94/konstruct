using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace XRE.GroupProject
{
    // Best-fit rotation and translation between two matched point sets
    public static class RigidFit
    {
        public static bool Solve(IReadOnlyList<Vector3> from, IReadOnlyList<Vector3> to, out Quaternion rotation, out Vector3 translation, out float rms)
        {
            rotation = Quaternion.identity;
            translation = Vector3.zero;
            rms = float.PositiveInfinity;
            int n = Math.Min(from.Count, to.Count);
            if (n < 3) return false;

            double ax = 0, ay = 0, az = 0, bx = 0, by = 0, bz = 0;
            for (int i = 0; i < n; i++)
            {
                ax += from[i].x; ay += from[i].y; az += from[i].z;
                bx += to[i].x; by += to[i].y; bz += to[i].z;
            }
            ax /= n; ay /= n; az /= n; bx /= n; by /= n; bz /= n;

            double sxx = 0, sxy = 0, sxz = 0, syx = 0, syy = 0, syz = 0, szx = 0, szy = 0, szz = 0;
            for (int i = 0; i < n; i++)
            {
                double px = from[i].x - ax, py = from[i].y - ay, pz = from[i].z - az;
                double qx = to[i].x - bx, qy = to[i].y - by, qz = to[i].z - bz;
                sxx += px * qx; sxy += px * qy; sxz += px * qz;
                syx += py * qx; syy += py * qy; syz += py * qz;
                szx += pz * qx; szy += pz * qy; szz += pz * qz;
            }
            var N = new double[4, 4]
            {
                { sxx + syy + szz, syz - szy, szx - sxz, sxy - syx },
                { syz - szy, sxx - syy - szz, sxy + syx, szx + sxz },
                { szx - sxz, sxy + syx, -sxx + syy - szz, syz + szy },
                { sxy - syx, szx + sxz, syz + szy, -sxx - syy + szz },
            };
            double[] q = LargestEigenvector(N);
            if (q == null) return false;
            rotation = new Quaternion((float)q[1], (float)q[2], (float)q[3], (float)q[0]).normalized;
            translation = new Vector3((float)bx, (float)by, (float)bz) - rotation * new Vector3((float)ax, (float)ay, (float)az);

            double err = 0;
            for (int i = 0; i < n; i++) err += (rotation * from[i] + translation - to[i]).sqrMagnitude;
            rms = (float)Math.Sqrt(err / n);
            return true;
        }

        // Power iteration on N shifted to be positive definite, so the largest eigenvalue dominates
        static double[] LargestEigenvector(double[,] N)
        {
            double shift = 0;
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++) shift += Math.Abs(N[i, j]);
            if (shift < 1e-12) return null;
            double[] v = { 1, 0.1, 0.1, 0.1 }, w = new double[4];
            for (int it = 0; it < 2000; it++)
            {
                for (int i = 0; i < 4; i++)
                {
                    w[i] = shift * v[i];
                    for (int j = 0; j < 4; j++) w[i] += N[i, j] * v[j];
                }
                double len = Math.Sqrt(w[0] * w[0] + w[1] * w[1] + w[2] * w[2] + w[3] * w[3]);
                double change = 0;
                for (int i = 0; i < 4; i++)
                {
                    double next = w[i] / len;
                    change += Math.Abs(next - v[i]);
                    v[i] = next;
                }
                if (change < 1e-12) break;
            }
            return v;
        }
    }

    // Head and hand pairs for the Kinect calibration, with controllers paired both ways
    public sealed class CalibrationPairs
    {
        public readonly List<Vector3> FromA = new List<Vector3>(), ToA = new List<Vector3>();
        public readonly List<Vector3> FromB = new List<Vector3>(), ToB = new List<Vector3>();

        public int Count => Math.Max(FromA.Count, FromB.Count);

        public void Clear()
        {
            FromA.Clear(); ToA.Clear(); FromB.Clear(); ToB.Clear();
        }

        public void Head(Vector3 kinect, Vector3 tracking)
        {
            Vector3 k = KinectCalibration.ToUnity(kinect);
            FromA.Add(k); ToA.Add(tracking);
            FromB.Add(k); ToB.Add(tracking);
        }

        public void Hand(Vector3 kinect, bool leftHand, Vector3 controller, bool leftController)
        {
            Vector3 k = KinectCalibration.ToUnity(kinect);
            if (leftHand == leftController) { FromA.Add(k); ToA.Add(controller); }
            else { FromB.Add(k); ToB.Add(controller); }
        }

        public bool Solve(out Quaternion rotation, out Vector3 translation, out float rms, out bool swapped)
        {
            Quaternion ra = Quaternion.identity, rb = Quaternion.identity;
            Vector3 ta = Vector3.zero, tb = Vector3.zero;
            float ea = float.MaxValue, eb = float.MaxValue;
            bool a = FromA.Count >= 6 && RigidFit.Solve(FromA, ToA, out ra, out ta, out ea);
            bool b = FromB.Count >= 6 && RigidFit.Solve(FromB, ToB, out rb, out tb, out eb);
            swapped = b && (!a || eb < ea);
            rotation = swapped ? rb : ra;
            translation = swapped ? tb : ta;
            rms = swapped ? eb : ea;
            return a || b;
        }
    }

    [Serializable]
    public sealed class KinectCalibration
    {
        public Quaternion rotation = Quaternion.identity;
        public Vector3 translation;
        public float rmsMetres;
        public int samples;
        public string date;

        public static Vector3 ToUnity(Vector3 kinect) => new Vector3(-kinect.x, kinect.y, kinect.z);

        public Vector3 ToTracking(Vector3 kinect) => rotation * ToUnity(kinect) + translation;

        public Vector3 SensorPosition => translation;
        public Vector3 SensorForward => rotation * Vector3.forward;

        public static string DefaultPath
        {
            get
            {
                string team = ProjectPaths.Data;
                string dir = Directory.Exists(team) ? Path.Combine(team, "Calibration") : Path.Combine(Application.persistentDataPath, "Calibration");
                return Path.Combine(dir, "kinect_to_steamvr.json");
            }
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(this, true));
        }

        public static KinectCalibration Load(string path)
        {
            try
            {
                return File.Exists(path) ? JsonUtility.FromJson<KinectCalibration>(File.ReadAllText(path)) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
