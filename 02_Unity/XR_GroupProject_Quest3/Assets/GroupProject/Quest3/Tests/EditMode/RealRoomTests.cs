using System;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Quest3.Tests
{
    // Tests placing the board room in the Quest's tracking space through one transform
    public class RealRoomTests
    {
        GameObject root;

        static Rigid Link
        {
            get
            {
                double a = -62 * Math.PI / 180;
                return new Rigid { R = new[] { Math.Cos(a), 0, Math.Sin(a), 0, 1, 0, -Math.Sin(a), 0, Math.Cos(a) }, T = new[] { -2.3, 0.01, 1.7 } };
            }
        }

        [SetUp]
        public void Make()
        {
            HeadsetLinkStatus.Reset();
            QuestSetup.Reset();
            root = new GameObject("Scene");
        }

        [TearDown]
        public void Clear()
        {
            UnityEngine.Object.DestroyImmediate(root);
            HeadsetLinkStatus.Reset();
            QuestSetup.Reset();
        }

        [Test]
        public void BaseStationAndWandLandWhereTheLinkPutsThem()
        {
            var offset = new GameObject("Camera Offset").transform;
            offset.SetParent(root.transform, false);
            offset.position = new Vector3(0.4f, 0f, -0.2f);
            offset.rotation = Quaternion.Euler(0f, 20f, 0f);
            var questRoom = new GameObject("Quest Room").transform;
            questRoom.SetParent(offset, false);
            var linkPose = Link.ToUnity();
            questRoom.localPosition = linkPose.position;
            questRoom.localRotation = linkPose.rotation;
            var head = new GameObject("Head").transform;
            head.SetParent(questRoom, false);
            head.localPosition = new Vector3(0.1f, 1.6f, 0.3f);          // the Quest's head in its own room
            head.localRotation = Quaternion.Euler(4f, -35f, 0f);

            var stationRh = new Rigid { R = new double[] { 0, 0, 1, 0, 1, 0, -1, 0, 0 }, T = new[] { 1.9, 2.25, -0.75 } };
            var wandRh = new Rigid { R = Rigid.Identity.R, T = new[] { 0.4, 0.55, -0.9 } };
            foreach (var (name, rh) in new[] { ("Base station", stationRh), ("Wand 1", wandRh) })
            {
                var dev = new SteamVrSpace.Device { P = rh.TF, R = rh.RowsF() };
                var pose = SteamVrSpace.ToTrackingPose(dev);
                var t = new GameObject(name).transform;
                t.SetParent(offset, false);
                t.localPosition = pose.position;
                t.localRotation = pose.rotation;
                var inQuest = Link.Inverse().Apply(rh.T);
                var expectedLocal = new Vector3((float)inQuest[0], (float)inQuest[1], (float)-inQuest[2]);
                Vector3 seenFromRoom = questRoom.InverseTransformPoint(t.position);
                Assert.Less(Vector3.Distance(seenFromRoom, expectedLocal), 1e-4f, name);
                Vector3 fromHead = head.InverseTransformPoint(t.position);
                Vector3 expectHead = Quaternion.Inverse(head.localRotation) * (expectedLocal - head.localPosition);
                Assert.Less(Vector3.Distance(fromHead, expectHead), 1e-4f, name);
            }
        }

        [Test]
        public void NothingFromSteamVrsRoomShowsWithoutALink()
        {
            var offset = new GameObject("Camera Offset").transform;
            offset.SetParent(root.transform, false);
            var real = new GameObject("Real Room").transform;
            real.SetParent(offset, false);
            var boundary = Child(real, "Boundary");
            var objects = Child(real, "Real Objects");
            var stands = Child(real, "Camera Stands");
            var room = new GameObject("Training Room").transform;
            room.SetParent(root.transform, false);
            var cell = Child(room, "Work Cell");
            var kinectMarker = Child(cell.transform, "Kinect Marker");
            var shell = Child(room, "Shell");

            var view = root.AddComponent<RealRoomView>();
            view.Use(offset, room);
            HeadsetLinkStatus.Active = true;
            HeadsetLinkStatus.SetSpace("s/0");
            view.Tick();
            Assert.IsFalse(boundary.activeSelf);
            Assert.IsFalse(objects.activeSelf);
            Assert.IsFalse(cell.activeSelf);
            Assert.IsFalse(stands.activeSelf);
            Assert.IsFalse(shell.activeSelf);

            HeadsetLinkStatus.SetLink(LinkFiles.FromRigid(Link, "board", 0.005, "s/0"));
            view.Tick();
            Assert.IsFalse(boundary.activeSelf);
            Assert.IsTrue(objects.activeSelf);
            Assert.IsTrue(cell.activeSelf);
            Assert.IsFalse(kinectMarker.activeSelf);
            Assert.IsFalse(stands.activeSelf);
            Assert.IsFalse(shell.activeSelf);

            QuestSetup.SetRealRoom(false);
            view.Tick();
            Assert.IsTrue(stands.activeSelf);
            Assert.IsTrue(shell.activeSelf);
            Assert.IsTrue(kinectMarker.activeSelf);
            Assert.IsFalse(boundary.activeSelf);

            QuestSetup.SetRealRoom(true);
            HeadsetLinkStatus.SetSpace("s/1");
            view.Tick();
            Assert.IsFalse(objects.activeSelf);
            Assert.IsFalse(cell.activeSelf);
        }

        static GameObject Child(Transform parent, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            return g;
        }
    }
}
