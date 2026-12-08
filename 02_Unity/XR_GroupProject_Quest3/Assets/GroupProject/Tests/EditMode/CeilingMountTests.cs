using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The larger hall's ceiling mounts and work cell
    public class CeilingMountTests
    {
        [Test]
        public void TheCarriageSitsOnTheNearestCrossingAndTheArmReachesTheRest()
        {
            var rnd = new System.Random(5);
            Vector2 min = CeilingMounts.GridMin, max = CeilingMounts.GridMax;
            Assert.LessOrEqual(min.x, TrainingRoomLayout.RoomLeft + 1f, "the grid spans the hall");
            Assert.GreaterOrEqual(max.y, TrainingRoomLayout.RoomFront - 1f);
            for (int i = 0; i < 500; i++)
            {
                var sensor = new Vector3(Mathf.Lerp(min.x, max.x, (float)rnd.NextDouble()), 0.5f + 2f * (float)rnd.NextDouble(), Mathf.Lerp(min.y, max.y, (float)rnd.NextDouble()));
                var c = CeilingMounts.NearestCrossing(sensor);
                Assert.AreEqual(CeilingMounts.RailHeight, c.y);
                Assert.AreEqual(Mathf.Round(c.x), c.x, 1e-4f, "on a rail line");
                Assert.AreEqual(Mathf.Round(c.z), c.z, 1e-4f);
                float reach = new Vector2(sensor.x - c.x, sensor.z - c.z).magnitude;
                Assert.LessOrEqual(reach, CeilingMounts.ArmReach, "the arm covers the rest of the 1 m cell");
            }
            Assert.AreEqual(new Vector3(2f, CeilingMounts.RailHeight, -1f), CeilingMounts.NearestCrossing(new Vector3(2.4f, 1.4f, -0.6f)));
        }

        [Test]
        public void AfterARecentreTheCarriageRollsInFourTenths()
        {
            var from = new Vector3(1f, CeilingMounts.RailHeight, 2f);
            var to = new Vector3(-1f, CeilingMounts.RailHeight, 3f);
            Assert.AreEqual(from, CeilingMounts.Roll(from, to, 0f, CeilingMounts.RollSeconds));
            Vector3 half = CeilingMounts.Roll(from, to, CeilingMounts.RollSeconds / 2f, CeilingMounts.RollSeconds);
            Assert.Less((half - (from + to) / 2f).magnitude, 1e-4f, "half way at half time");
            Vector3 early = CeilingMounts.Roll(from, to, CeilingMounts.RollSeconds * 0.1f, CeilingMounts.RollSeconds);
            Assert.Less((early - from).magnitude, 0.1f * (to - from).magnitude, "it starts gently");
            Assert.AreEqual(to, CeilingMounts.Roll(from, to, CeilingMounts.RollSeconds, CeilingMounts.RollSeconds), "there in 0.4 s");
            Assert.AreEqual(0.4f, CeilingMounts.RollSeconds, 1e-6f);
        }

        [Test]
        public void TheMountEndsOnTheSensorOrPulledUpWithoutAPlacement()
        {
            var carriage = new Vector3(1f, CeilingMounts.RailHeight, 2f);
            var collar = new Vector3(1.4f, 1.44f, 1.7f);
            CeilingMounts.Joints(carriage, collar, true, out Vector3 rod, out Vector3 arm, out Vector3 head);
            Assert.AreEqual(carriage.x, rod.x);
            Assert.AreEqual(carriage.z, rod.z, "the rod hangs straight down from the carriage");
            Assert.AreEqual(rod.y, arm.y, 1e-6f, "the arm runs level");
            Assert.AreEqual(collar.x, arm.x);
            Assert.AreEqual(collar.z, arm.z, "over the collar");
            Assert.AreEqual(collar, head, "and the head ends on it");

            Assert.AreEqual(CeilingMounts.Link, rod.y - collar.y, 1e-5f, "the link drops 0.08 m to the collar");
            CeilingMounts.Joints(carriage, collar, false, out rod, out arm, out head);
            Assert.AreEqual(carriage + Vector3.down * CeilingMounts.PulledUp, rod, "not placed: the rod pulled up to 0.3 m");
            Assert.AreEqual(rod, head, "with no arm");

            var tubes = CeilingMounts.Tubes(new Vector3(0f, 4.1f, 0f), new Vector3(0f, 1.6f, 0f));
            Assert.AreEqual(3, tubes.Length, "three tubes");
            Assert.AreEqual(4.1f, tubes[0].a.y, 1e-5f);
            Assert.AreEqual(1.6f, tubes[2].b.y, 1e-5f);
            for (int i = 1; i < 3; i++) Assert.GreaterOrEqual(tubes[i].a.y, tubes[i - 1].b.y, "each slides out of the one above");

            CeilingMounts.Joints(carriage, new Vector3(1.2f, 4.15f, 2.1f), true, out rod, out arm, out _);
            Assert.Less(rod.y, carriage.y);
        }

        [Test]
        public void TheMountsReplaceTheFloorStands()
        {
            foreach (string part in new[] { "Leg", "Column", "Head", "Floor Ring", "Stand", "Stand Feet" })
                Assert.IsTrue(CeilingMounts.IsFloorPart(part), part);
            foreach (string part in new[] { "Camera", "View Cone", "Place Again Tag", "Sensor", "Not Placed Tag" })
                Assert.IsFalse(CeilingMounts.IsFloorPart(part), part + " stays");
        }

        [Test]
        public void AWorkCellPieceTurnsSeeThroughWithinSixTenths()
        {
            var figure = new Bounds(new Vector3(0.65f, 0.9f, 3.6f), new Vector3(0.6f, 1.85f, 0.4f));
            Assert.AreEqual(0f, SeeThroughNear.FloorDistance(new Vector3(0.65f, 1.6f, 3.6f), figure), 1e-6f, "inside it");
            float d = SeeThroughNear.FloorDistance(new Vector3(0.65f, 1.6f, 3.6f - 0.2f - 0.5f), figure);
            Assert.AreEqual(0.5f, d, 1e-4f);
            Assert.IsTrue(SeeThroughNear.IsNear(false, 0.5f), "0.5 m: see-through");
            Assert.IsFalse(SeeThroughNear.IsNear(false, 0.65f), "0.65 m: solid");
            Assert.IsTrue(SeeThroughNear.IsNear(true, 0.75f), "and once see-through it stays so to 0.8 m");
            Assert.IsFalse(SeeThroughNear.IsNear(true, 0.85f));

            float o = 1f;
            for (int i = 0; i < 9; i++) o = SeeThroughNear.Step(o, true, 0.02f);
            Assert.Greater(o, SeeThroughNear.Faded, "0.18 s: still fading");
            o = SeeThroughNear.Step(o, true, 0.03f);
            Assert.AreEqual(SeeThroughNear.Faded, o, 1e-5f, "0.21 s: at 30%");
            for (int i = 0; i < 11; i++) o = SeeThroughNear.Step(o, false, 0.02f);
            Assert.AreEqual(1f, o, 1e-5f, "and solid again 0.2 s after leaving");
        }
    }
}
