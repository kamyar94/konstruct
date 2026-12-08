using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // The Quest version's walkable area for the game
    public static class QuestBoundary
    {
        static Transform space;

        public static bool Known => HeadsetLinkStatus.Active && QuestSetup.Boundary != null && QuestSetup.Boundary.Length >= 3;

        // The board room's frame in the scene
        static Transform Space()
        {
            if (space != null) return space;
            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null) return null;
            space = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;
            return space;
        }

        // The boundary's corners in the world, on the Camera Offset's floor
        public static List<Vector3> WorldCorners()
        {
            var list = new List<Vector3>();
            if (!Known) return list;
            var s = Space();
            foreach (var c in QuestSetup.Boundary)
            {
                var local = new Vector3(c.x, 0f, c.y);
                list.Add(s != null ? s.TransformPoint(local) : local);
            }
            return list;
        }

        // Whether a world point lies inside the boundary
        public static bool ContainsWorld(Vector3 world)
        {
            if (!Known) return true;
            var s = Space();
            Vector3 p = s != null ? s.InverseTransformPoint(world) : world;
            var b = QuestSetup.Boundary;
            bool inside = false;
            for (int i = 0, j = b.Length - 1; i < b.Length; j = i++)
                if ((b[i].y > p.z) != (b[j].y > p.z) && p.x < (b[j].x - b[i].x) * (p.z - b[i].y) / (b[j].y - b[i].y) + b[i].x) inside = !inside;
            return inside;
        }
    }
}
