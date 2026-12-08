using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Quest3.Tests
{
    // The room scan's surfaces into the scene
    public class RoomScanSurfacesTests
    {
        [Test]
        public void TheHeadLinesUpTheTwoTrackingSpaces()
        {
            var truth = new Pose(new Vector3(0.4f, -1.2f, 0.7f), Quaternion.Euler(0f, 30f, 0f));
            var headMeta = new Pose(new Vector3(1.1f, 1.65f, -0.3f), Quaternion.Euler(-35f, 80f, 4f));
            var headUnity = new Pose(truth.position + truth.rotation * headMeta.position, truth.rotation * headMeta.rotation);
            var found = RoomScanSurfaces.Between(headMeta, headUnity);
            Assert.Less(Quaternion.Angle(found.rotation, truth.rotation), 0.01f);
            Assert.Less(Vector3.Distance(found.position, truth.position), 1e-4f);
            var corner = new Vector3(2f, 0.74f, 1.5f);
            var room = new GameObject("Quest Room").transform;
            try
            {
                room.SetPositionAndRotation(new Vector3(-0.5f, 0f, 2f), Quaternion.Euler(0f, -110f, 0f));
                var expected = room.TransformPoint(truth.position + truth.rotation * corner);
                Assert.Less(Vector3.Distance(RoomScanSurfaces.ToScene(found, room, corner), expected), 1e-4f);
                Assert.AreEqual(0.74f + 0f - 1.2f, RoomScanSurfaces.ToScene(found, room, corner).y, 1e-4f, "heights carry through");
            }
            finally { Object.DestroyImmediate(room.gameObject); }
            var same = RoomScanSurfaces.Between(headMeta, headMeta);
            Assert.Less(same.position.magnitude, 1e-5f);
            Assert.Less(Quaternion.Angle(same.rotation, Quaternion.identity), 0.01f);
            var down = new Pose(Vector3.zero, Quaternion.Euler(90f, 50f, 0f));
            var downU = new Pose(Vector3.zero, Quaternion.Euler(0f, 20f, 0f) * down.rotation);
            Assert.AreEqual(20f, Mathf.DeltaAngle(0f, RoomScanSurfaces.Between(down, downU).rotation.eulerAngles.y), 0.1f);
        }

        [Test]
        public void TheScansLabelsInProductWords()
        {
            string Label(string c, out bool floor, out bool skip)
            {
                string label = "surface";
                floor = skip = false;
                RoomScanSurfaces.Classify(c, ref label, ref floor, ref skip);
                return label;
            }
            Assert.AreEqual("table", Label("Table", out _, out bool s1));
            Assert.IsFalse(s1);
            Assert.AreEqual("couch", Label("Couch", out _, out _));
            Assert.AreEqual("shelf", Label("Storage", out _, out _));
            Assert.AreEqual("surface", Label("Other", out _, out bool s2));
            Assert.IsFalse(s2);
            Label("Floor", out bool floor, out bool s3);
            Assert.IsTrue(floor);
            Assert.IsFalse(s3, "the floor is kept for the check");
            Label("WallFace", out _, out bool s4);
            Assert.IsTrue(s4);
            Label("Ceiling", out _, out bool s5);
            Assert.IsTrue(s5);
        }

        [Test]
        public void MetasAnswersReachTheRoomScanWithoutAnOVRManager()
        {
            Assert.IsTrue(MetaEventPump.Works, "Meta's room-scan handlers are found: " + MetaEventPump.Why);
            Assert.AreEqual("", MetaEventPump.Why);
            Assert.DoesNotThrow(MetaEventPump.Pump);
            Assert.AreEqual(0, MetaEventPump.DiscoveriesAnswered);
        }

        // A try that has not answered in 10 s is given up
        [Test]
        public void ATryNotAnsweredIn10SecondsIsGivenUpAndTheScanStaysBeingRead()
        {
            Assert.AreEqual(10f, RoomScanSurfaces.LoadTimeoutSeconds);
            Assert.IsFalse(RoomScanSurfaces.GivenUp(100f, 109.9f));
            Assert.IsFalse(RoomScanSurfaces.GivenUp(100f, 110f));
            Assert.IsTrue(RoomScanSurfaces.GivenUp(100f, 110.1f));
            Assert.AreEqual(5f, RoomScanSurfaces.LoadRetrySeconds, "asked again 5 s later");

            Assert.AreEqual(RealSurfaces.ScanState.Loading, RoomScanSurfaces.AfterTry(RealSurfaces.ScanState.Unknown, true));
            Assert.AreEqual(RealSurfaces.ScanState.Loading, RoomScanSurfaces.AfterTry(RealSurfaces.ScanState.Loading, true));
            Assert.AreEqual(RealSurfaces.ScanState.NoScan, RoomScanSurfaces.AfterTry(RealSurfaces.ScanState.NoScan, true), "asked again for a new scan: still none");
            Assert.AreEqual(RealSurfaces.ScanState.Unavailable, RoomScanSurfaces.AfterTry(RealSurfaces.ScanState.Loading, false), "refused");
            Assert.AreEqual(RealSurfaces.ScanState.Unavailable, RoomScanSurfaces.AfterTry(RealSurfaces.ScanState.Unknown, false));
            Assert.AreEqual(RealSurfaces.ScanState.NoScan, RoomScanSurfaces.AfterTry(RealSurfaces.ScanState.NoScan, false));

            RealSurfaces.NotAnswering = true;
            RealSurfaces.Tries = 3;
            RealSurfaces.Reset();
            Assert.IsFalse(RealSurfaces.NotAnswering);
            Assert.AreEqual(0, RealSurfaces.Tries);
        }
    }
}
