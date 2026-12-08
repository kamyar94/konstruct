using UnityEngine;

namespace XRE.GroupProject.Quest3
{
    // The hand gestures shared by the setup menu in the headset and the training panels
    public static class HandGestures
    {
        // The edge band around a window
        public const float EdgeOutside = 0.07f, EdgeInside = 0.02f, EdgeDepth = 0.08f;

        // The index finger's ray
        public static bool IndexRay(Vector3 knuckle, Vector3 tip, out Vector3 from, out Vector3 dir)
        {
            from = tip;
            dir = tip - knuckle;
            if (dir.sqrMagnitude < 1e-6f) return false;
            dir.Normalize();
            return true;
        }

        public const float ShoulderDown = 0.17f, ShoulderSide = 0.16f, ShoulderBack = 0.04f;

        public static Vector3 Shoulder(Vector3 head, Vector3 headForward, bool left)
        {
            Vector3 f = Vector3.ProjectOnPlane(headForward, Vector3.up);
            f = f.sqrMagnitude < 1e-6f ? Vector3.forward : f.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, f);
            return head + Vector3.down * ShoulderDown + right * (left ? -ShoulderSide : ShoulderSide) - f * ShoulderBack;
        }

        // The hand's pointer
        public static bool ShoulderRay(Vector3 shoulder, Vector3 knuckle, Vector3 tip, out Vector3 from, out Vector3 dir)
        {
            from = tip;
            dir = knuckle - shoulder;
            if (dir.sqrMagnitude < 1e-4f) return false;
            dir.Normalize();
            return true;
        }

        // A point in a window's edge band
        public static bool InEdgeBand(Vector3 point, Vector3 centre, Vector3 right, Vector3 up, Vector2 half, float maxDepth = EdgeDepth)
        {
            Vector3 normal = Vector3.Cross(right, up).normalized;
            Vector3 v = point - centre;
            if (Mathf.Abs(Vector3.Dot(v, normal)) > maxDepth) return false;
            float x = Mathf.Abs(Vector3.Dot(v, right)), y = Mathf.Abs(Vector3.Dot(v, up));
            bool withinOuter = x <= half.x + EdgeOutside && y <= half.y + EdgeOutside;
            bool withinInner = x < half.x - EdgeInside && y < half.y - EdgeInside;
            return withinOuter && !withinInner;
        }

        // Where a ray meets a window's plane, when that point is in its edge band
        public static bool RayOnEdge(Vector3 from, Vector3 dir, Vector3 centre, Vector3 right, Vector3 up, Vector2 half, out float distance)
        {
            distance = 0f;
            Vector3 normal = Vector3.Cross(right, up).normalized;
            float facing = Vector3.Dot(dir, normal);
            if (Mathf.Abs(facing) < 1e-4f) return false;
            distance = Vector3.Dot(centre - from, normal) / facing;
            if (distance < 0f) return false;
            return InEdgeBand(from + dir * distance, centre, right, up, half, 1e-3f);
        }

        // The two-hand click
        public static bool OtherHandClicks(bool pointingOnWindow, bool otherPinched, bool otherWasPinched, bool alreadyDown, bool otherOnWindow, bool otherCarrying) =>
            pointingOnWindow && otherPinched && !otherOnWindow && !otherCarrying && (alreadyDown || !otherWasPinched);
    }
}
