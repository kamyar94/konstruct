using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // Kinect v2 joint indices, the kinematic tree rooted at the spine base, and the drawn bones
    public static class KJ
    {
        public const int SpineBase = 0, SpineMid = 1, Neck = 2, Head = 3,
            ShoulderLeft = 4, ElbowLeft = 5, WristLeft = 6, HandLeft = 7,
            ShoulderRight = 8, ElbowRight = 9, WristRight = 10, HandRight = 11,
            HipLeft = 12, KneeLeft = 13, AnkleLeft = 14, FootLeft = 15,
            HipRight = 16, KneeRight = 17, AnkleRight = 18, FootRight = 19,
            SpineShoulder = 20, HandTipLeft = 21, ThumbLeft = 22, HandTipRight = 23, ThumbRight = 24;
        public const int Count = 25;
        public const int MainJoints = 21;

        public static readonly int[] Parent = BuildParents();
        public static readonly int[] Order = BuildOrder();

        // Bone pairs between main joints
        public static readonly int[] Bones =
        {
            3, 2, 2, 20, 20, 1, 1, 0, 20, 4, 4, 5, 5, 6, 6, 7, 20, 8, 8, 9, 9, 10, 10, 11,
            0, 12, 12, 13, 13, 14, 14, 15, 0, 16, 16, 17, 17, 18, 18, 19
        };

        static int[] BuildParents()
        {
            var parent = new int[Count];
            for (int i = 0; i < Count; i++) parent[i] = -1;
            int[] childParent =
            {
                1, 0, 20, 1, 2, 20, 3, 2, 4, 20, 5, 4, 6, 5, 7, 6, 21, 7, 22, 6, 8, 20, 9, 8, 10, 9, 11, 10, 23, 11, 24, 10,
                12, 0, 13, 12, 14, 13, 15, 14, 16, 0, 17, 16, 18, 17, 19, 18
            };
            for (int i = 0; i < childParent.Length; i += 2) parent[childParent[i]] = childParent[i + 1];
            return parent;
        }

        static int[] BuildOrder()
        {
            var order = new List<int> { SpineBase };
            for (int i = 0; i < order.Count; i++)
                for (int k = 0; k < Count; k++)
                    if (Parent[k] == order[i]) order.Add(k);
            return order.ToArray();
        }
    }

    // Joint quality: Ok tracked, Inferred guessed but consistent, Held at last offset, Lost unusable
    public enum JointQuality { Ok, Inferred, Held, Lost }

    // One body in Kinect camera space
    public sealed class BodySample
    {
        public readonly Vector3[] Positions = new Vector3[KJ.Count];
        public readonly int[] States = new int[KJ.Count];
        public Vector4 Floor;
        public ulong BodyId;
        public bool HasBody;
        public float Age;
        public readonly Vector3[] Ahead = new Vector3[KJ.Count];
        public bool HasAhead;
    }

    // Vertical direction and height above the floor, from the Kinect floor plane when it is known
    public readonly struct Ground
    {
        public readonly Vector3 Up;
        readonly float offset;

        public Ground(Vector4 floor, Vector3[] p)
        {
            var n = new Vector3(floor.x, floor.y, floor.z);
            if (n.magnitude > 0.5f)
            {
                Up = n.normalized;
                offset = floor.w;
            }
            else
            {
                Up = Vector3.up;
                offset = p == null ? 0.9f : 0.03f - Mathf.Min(p[KJ.FootLeft].y, p[KJ.FootRight].y);
            }
        }

        public float Height(Vector3 p) => Vector3.Dot(Up, p) + offset;
    }

    static class Vec
    {
        public static Vector3 Norm(Vector3 a)
        {
            float l = a.magnitude;
            return l > 0f ? a / l : a;
        }

        // Drops the component of a along the unit vector n
        public static Vector3 Reject(Vector3 a, Vector3 n) => a - n * Vector3.Dot(a, n);

        public static float Between(Vector3 a, Vector3 b) =>
            Mathf.Acos(Mathf.Clamp(Vector3.Dot(Norm(a), Norm(b)), -1f, 1f)) * Mathf.Rad2Deg;

        public static float Atan2Deg(float y, float x) => Mathf.Atan2(y, x) * Mathf.Rad2Deg;

        // Rodrigues rotation of v about the unit axis k by deg degrees
        public static Vector3 Rot(Vector3 v, Vector3 k, float deg)
        {
            float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return v * c + Vector3.Cross(k, v) * s + k * (Vector3.Dot(k, v) * (1 - c));
        }
    }
}
