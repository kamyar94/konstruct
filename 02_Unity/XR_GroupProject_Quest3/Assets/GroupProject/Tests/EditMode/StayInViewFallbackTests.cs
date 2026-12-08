using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Stay in view when nothing near the tablet's spot is clear all the way
    public class StayInViewFallbackTests
    {
        static readonly Vector3 Eye = new Vector3(0f, 1.6f, 0f);

        static Vector3 Ahead(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        [Test]
        public void WithNothingClearItStillComesIntoView()
        {
            var spot = new CanvasPlacement.Spot(0f, 0.9f, 1.3f);
            const float heading = 90f;
            Vector3 was = CanvasPlacement.Place(Eye, 0f, spot);
            Assert.IsFalse(CanvasPlacement.Plan(Eye, heading, spot, was, c => false, out _, out _), "no clear plan");

            Vector3 to = CanvasPlacement.Fallback(Eye, heading, spot, c => false, c => false, out var chosen);
            Assert.AreEqual("0.30 m nearer", CanvasPlacement.Describe(spot, chosen));
            Assert.Less(Vector3.Angle(new Vector3(to.x - Eye.x, 0f, to.z - Eye.z), Ahead(heading)), 0.01f);
            Assert.AreEqual(spot.Height, to.y, 1e-5f);
            Assert.IsTrue(CanvasPlacement.InDeadZone(Eye, heading, spot, to), "where it then waits");

            // Every place more than 0.7 m ahead is outside the boundary
            bool Inside(Vector3 c) => Vector3.Dot(c - Eye, Ahead(heading)) < 0.7f;
            to = CanvasPlacement.Fallback(Eye, heading, spot, Inside, c => true, out chosen);
            Assert.IsTrue(Inside(to));
            Assert.AreEqual("30° to the right, 0.15 m nearer", CanvasPlacement.Describe(spot, chosen));

            to = CanvasPlacement.Fallback(Eye, heading, spot, c => false, c => true, out chosen);
            Assert.AreEqual("its spot", CanvasPlacement.Describe(spot, chosen));
            Assert.Less((to - CanvasPlacement.Place(Eye, heading, spot)).magnitude, 1e-5f);

            Vector3 blocked = CanvasPlacement.Place(Eye, heading, spot);
            to = CanvasPlacement.Fallback(Eye, heading, spot, c => false, c => (c - blocked).magnitude > 0.05f, out chosen);
            Assert.AreEqual("10° to the right", CanvasPlacement.Describe(spot, chosen));
        }

        // A small play area with the person 0.6 m from its long side
        [Test]
        public void InASmallRoomItStillFollowsTheTurn()
        {
            var room = new List<Vector3>
            {
                new Vector3(-1.47f, 0f, -0.52f), new Vector3(-1.12f, 0f, -0.89f), new Vector3(1.16f, 0f, -0.93f),
                new Vector3(1.49f, 0f, 0.06f), new Vector3(1.20f, 0f, 0.83f), new Vector3(-1.56f, 0f, 0.80f),
            };
            Assert.AreEqual(4.84f, Mathf.Abs(RealRoom.SignedArea(room)), 0.05f);
            Vector3 eye = new Vector3(0f, 1.6f, 0.2f);
            // The whole tablet across its middle kept 0.1 m inside the boundary
            bool Inside(Vector3 centre)
            {
                Vector3 toward = new Vector3(centre.x - eye.x, 0f, centre.z - eye.z).normalized;
                Vector3 across = Vector3.Cross(Vector3.up, toward);
                for (int i = 0; i < 5; i++)
                {
                    Vector3 p = centre + across * ((i / 4f - 0.5f) * 1.024f);
                    if (!RealRoom.Contains(room, p) || RealRoom.DistanceToEdge(room, p) < PanelStayInView.BoundaryInset) return false;
                }
                return true;
            }
            var spot = new CanvasPlacement.Spot(0f, 0.9f, 1.3f);
            Vector3 was = CanvasPlacement.Place(eye, 180f, spot);
            Assert.IsTrue(Inside(was), "it fitted where it was let go");
            Assert.IsFalse(CanvasPlacement.InDeadZone(eye, 0f, spot, was), "behind the head once turned");
            Assert.IsFalse(CanvasPlacement.Plan(eye, 0f, spot, was, Inside, out _, out _), "nothing near its spot fits");
            Vector3 to = CanvasPlacement.Fallback(eye, 0f, spot, Inside, c => true, out _);
            Assert.IsTrue(CanvasPlacement.InDeadZone(eye, 0f, spot, to), "it comes round in front of the head");
            Assert.Greater(to.z - eye.z, 0.5f, "ahead, not behind");
        }
    }
}
