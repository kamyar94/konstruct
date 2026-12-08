using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Quest3.Tests
{
    // HeadsetLinkStatus, the link file as Unity reads and writes it, and the tracking space check with the link
    public class LinkStatusTests
    {
        static Rigid Link
        {
            get
            {
                double a = 37 * Math.PI / 180;
                return new Rigid { R = new[] { Math.Cos(a), 0, Math.Sin(a), 0, 1, 0, -Math.Sin(a), 0, Math.Cos(a) }, T = new[] { 1.2, 0.012, -0.8 } };
            }
        }

        static HeadsetLinkStatus.Link StatusLink(string space, string by = "board") => LinkFiles.FromRigid(Link, by, 0.004, space, "2026-12-01 23:10:00");

        [SetUp]
        public void Clean() => HeadsetLinkStatus.Reset();

        [TearDown]
        public void After() => HeadsetLinkStatus.Reset();

        [Test]
        public void AnchorsSeenLineForTheMenu()
        {
            int v = HeadsetLinkStatus.Version;
            Assert.AreEqual("", HeadsetLinkStatus.AnchorsSeenLine);
            HeadsetLinkStatus.SetAnchorsSeen(new[] { true, false, true }, "Seen now: Anchor A, Anchor C (learning).");
            Assert.AreEqual("Seen now: Anchor A, Anchor C (learning).", HeadsetLinkStatus.AnchorsSeenLine);
            CollectionAssert.AreEqual(new[] { true, false, true }, HeadsetLinkStatus.AnchorsSeen);
            Assert.Greater(HeadsetLinkStatus.Version, v);
            int v2 = HeadsetLinkStatus.Version;
            HeadsetLinkStatus.SetAnchorsSeen(new[] { true, false, true }, "Seen now: Anchor A, Anchor C (learning).");
            Assert.AreEqual(v2, HeadsetLinkStatus.Version, "no change, no bump");
            HeadsetLinkStatus.Reset();
            Assert.AreEqual("", HeadsetLinkStatus.AnchorsSeenLine);
            CollectionAssert.AreEqual(new[] { false, false, false }, HeadsetLinkStatus.AnchorsSeen);
        }

        [Test]
        public void CardLineReadsOnce()
        {
            HeadsetLinkStatus.Active = true;
            HeadsetLinkStatus.SetSpace("s/0");
            var now = new DateTime(2026, 12, 1, 23, 20, 0);
            HeadsetLinkStatus.SetLink(StatusLink("s/0", "board"), now.AddMinutes(-3));
            Assert.AreEqual("Headset linked to the board 3 min ago.", HeadsetLinkStatus.CardLine(now));
            HeadsetLinkStatus.BeginPress();
            Assert.IsNull(HeadsetLinkStatus.HeadsetReadBoard, "reading while the press runs");
            HeadsetLinkStatus.SetPress(true, 0.008f, "The headset is linked to the room (0.8 cm). The board can be put away.");
            Assert.AreEqual(true, HeadsetLinkStatus.HeadsetReadBoard);
        }

        [Test]
        public void ChipsFollowTheDesignsTable()
        {
            HeadsetLinkStatus.Active = true;
            HeadsetLinkStatus.SetSpace("s/0");
            Assert.AreEqual("Look at the board", HeadsetLinkStatus.Chip(out var k0));
            Assert.AreEqual(HeadsetLinkStatus.ChipKind.LookAtBox, k0);
            var now = new DateTime(2026, 12, 1, 23, 20, 0);
            HeadsetLinkStatus.SetLink(StatusLink("s/0", "anchor B"), now.AddSeconds(-12));
            Assert.AreEqual("Linked", HeadsetLinkStatus.Chip(now, out var k1));
            Assert.AreEqual(HeadsetLinkStatus.ChipKind.Linked, k1);
            Assert.AreEqual("Headset linked, renewed from anchor B 12 s ago.", HeadsetLinkStatus.CardLine(now));
            Assert.AreEqual("Linked 6 min ago", HeadsetLinkStatus.Chip(now.AddMinutes(6), out var k2));
            Assert.AreEqual(HeadsetLinkStatus.ChipKind.LinkedAgo, k2);
        }

        [Test]
        public void ANewHeadsetRoomDropsTheLink()
        {
            HeadsetLinkStatus.Active = true;
            HeadsetLinkStatus.SetSpace("s/0");
            HeadsetLinkStatus.SetLink(StatusLink("s/0"));
            Assert.IsTrue(HeadsetLinkStatus.HasLink);
            HeadsetLinkStatus.SetSpace("s/1");
            Assert.IsFalse(HeadsetLinkStatus.HasLink);
            Assert.AreEqual(HeadsetLinkStatus.LinkState.LookAtBox, HeadsetLinkStatus.State);
            Assert.IsFalse(HeadsetLinkStatus.TryUnityLink(out _));
            HeadsetLinkStatus.SetLink(StatusLink("s/0"));
            Assert.IsFalse(HeadsetLinkStatus.HasLink);
        }

        [Test]
        public void TheViveSetSeesNoLink()
        {
            HeadsetLinkStatus.SetSpace("s/0");
            HeadsetLinkStatus.SetLink(StatusLink("s/0"));
            Assert.IsFalse(HeadsetLinkStatus.Active);
            Assert.IsFalse(HeadsetLinkStatus.HasLink);
        }

        [Test]
        public void LinkFileRoundTrips()
        {
            string dir = Path.Combine(Path.GetTempPath(), "quest_link_" + Guid.NewGuid().ToString("N"));
            try
            {
                string path = Path.Combine(dir, "quest_to_board.json");
                string json = LinkFiles.LinkJson(Link, "board", 0.004, "s/0", "2026-12-01 23:10:00");
                StringAssert.Contains("\"to\": \"board\"", json);
                LinkFiles.WriteAtomically(path, json);
                Assert.IsTrue(LinkFiles.ReadLink(path, out var l));
                Assert.AreEqual(("board", "s/0", "2026-12-01 23:10:00"), (l.By, l.Space, l.At));
                Assert.Less(Rigid.AngleDeg(LinkFiles.ToRigid(l), Link), 1e-3);
                Assert.Less(Rigid.Distance(LinkFiles.ToRigid(l).T, Link.T), 1e-6);
                File.WriteAllText(path, "{\"R\": [[1,0,0],[0,1,0],[0,0,1]], \"t\": [0,0,0]}");    // no "axes"
                Assert.IsFalse(LinkFiles.ReadLink(path, out _));
                File.WriteAllText(path, "{\"axes\": \"right-handed\", \"to\": \"board\", \"R\": [[1,0,0],[0,1,0],[0,0,-1]], \"t\": [0,0,0]}");  // a mirror
                Assert.IsFalse(LinkFiles.ReadLink(path, out _));
                File.WriteAllText(path, "{\"axes\": \"right-handed\", \"R\": [[1,0,0],[0,1,0],[0,0,1]], \"t\": [0,0,0]}");  // not "to" the board
                Assert.IsFalse(LinkFiles.ReadLink(path, out _));
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void TheFileIsIntoTheFloorBoardsOwnFrame()
        {
            string json = LinkFiles.LinkJson(Link, "board", 0.004, "s/0");
            var d = (System.Collections.Generic.Dictionary<string, object>)MiniJson.Parse(json);
            var R = LinkFiles.RowsOf(d["R"]);
            var t = LinkFiles.Vec(d["t"]);
            var fileLink = Rigid.From(R, t);
            var p = new[] { 0.4, 1.6, -1.1 };
            var viaFile = AnchorRules.BoardRoom.Apply(fileLink.Apply(p));
            Assert.Less(Rigid.Distance(viaFile, Link.Apply(p)), 1e-6);
        }

        (List<(double, Pose)> unity, List<SteamVrReader.Reading> readings) Session(Rigid trainerLink, Rigid readerLink, string state = "in use", bool viveOnly = false)
        {
            var offset = new GameObject("Camera Offset").transform;
            made.Add(offset.gameObject);
            offset.position = new Vector3(0.7f, 0f, -1.1f);
            offset.rotation = Quaternion.Euler(0f, -25f, 0f);
            var room = new GameObject("Quest Room").transform;
            room.SetParent(offset, false);
            var tl = trainerLink.ToUnity();
            room.localPosition = tl.position;
            room.localRotation = tl.rotation;
            var head = new GameObject("Main Camera").transform;
            head.SetParent(room, false);
            head.localPosition = new Vector3(0.3f, 1.62f, -0.4f);
            head.localRotation = Quaternion.Euler(5f, 30f, 0f);

            var unity = new List<(double, Pose)>();
            var readings = new List<SteamVrReader.Reading>();
            var rl = readerLink.ToUnity();
            for (int i = 0; i < 40; i++)
            {
                double t = 1000 + i * 0.02;
                unity.Add((t, TrackingSpaceCheck.HeadPose(head, true)));
                var steam = new Pose(rl.position + rl.rotation * head.localPosition, rl.rotation * head.localRotation);
                var devices = new Dictionary<string, SteamVrSpace.Device>();
                var device = TrackingSpaceCheck.DeviceAt(steam);
                if (viveOnly) devices["vive_hmd"] = device;
                else if (state == "in use") devices["hmd"] = device;
                readings.Add(new SteamVrReader.Reading { Time = t + 0.003, Devices = devices, HeadsetState = state,
                    HeadsetMessage = state == "old link" ? "Look at the floor board: this headset room has no link yet (a new start, or the headset re-centred)." : "" });
            }
            return (unity, readings);
        }

        readonly List<GameObject> made = new List<GameObject>();

        [TearDown]
        public void Gone()
        {
            foreach (var g in made) if (g != null) UnityEngine.Object.DestroyImmediate(g);
            made.Clear();
        }

        [Test]
        public void DeviceAtIsToTrackingPosesInverse()
        {
            var p = new Pose(new Vector3(0.2f, 1.5f, -0.7f), Quaternion.Euler(10f, -50f, 4f));
            var back = SteamVrSpace.ToTrackingPose(TrackingSpaceCheck.DeviceAt(p));
            Assert.Less(Vector3.Distance(p.position, back.position), 1e-5f);
            Assert.Less(Quaternion.Angle(p.rotation, back.rotation), 0.01f);
        }

        [Test]
        public void SameLinkAgreesWithinAMillimetre()
        {
            var (unity, readings) = Session(Link, Link);
            var pairs = TrackingSpaceCheck.Pair(unity, TrackingSpaceCheck.InUse(readings));
            Assert.IsTrue(TrackingSpaceCheck.Compare(pairs, out float metres, out float degrees));
            Assert.Less(metres, 0.001f);
            Assert.Less(degrees, 0.05f);
        }

        [Test]
        public void WithoutTheLinkTheCheckMeasuresTheLinkItself()
        {
            var (unity, readings) = Session(Rigid.Identity, Link);
            var pairs = TrackingSpaceCheck.Pair(unity, TrackingSpaceCheck.InUse(readings));
            Assert.IsTrue(TrackingSpaceCheck.Compare(pairs, out float metres, out float degrees));
            Assert.Greater(metres, 0.5f);
            Assert.Greater(degrees, 30f);
        }

        [Test]
        public void DifferentLinksShowTheirDifference()
        {
            var off = new Rigid { R = Link.R, T = new[] { Link.T[0] + 0.04, Link.T[1], Link.T[2] } };
            var (unity, readings) = Session(Link, off);
            var pairs = TrackingSpaceCheck.Pair(unity, TrackingSpaceCheck.InUse(readings));
            Assert.IsTrue(TrackingSpaceCheck.Compare(pairs, out float metres, out _));
            Assert.AreEqual(0.04f, metres, 0.001f);
        }

        [Test]
        public void ViveHmdOnlyIsNeverPaired()
        {
            var (unity, readings) = Session(Link, Link, viveOnly: true);
            Assert.AreEqual(0, TrackingSpaceCheck.Pair(unity, TrackingSpaceCheck.InUse(readings)).Count);
        }

        [Test]
        public void OldLinkGivesNoComparison()
        {
            var (unity, readings) = Session(Link, Link, state: "old link");
            Assert.AreEqual(0, TrackingSpaceCheck.InUse(readings).Count);
            Assert.AreEqual(0, TrackingSpaceCheck.Pair(unity, TrackingSpaceCheck.InUse(readings)).Count);
            StringAssert.StartsWith("Look at the floor board", readings[readings.Count - 1].HeadsetMessage);
        }

        [Test]
        public void TheViveRigKeepsTheLocalPose()
        {
            var offset = new GameObject("Camera Offset").transform;
            made.Add(offset.gameObject);
            var head = new GameObject("Main Camera").transform;
            head.SetParent(offset, false);
            head.localPosition = new Vector3(0.1f, 1.7f, 0.2f);
            Assert.AreEqual(head.localPosition, TrackingSpaceCheck.HeadPose(head, false).position);
            Assert.AreEqual(head.localPosition, TrackingSpaceCheck.HeadPose(head, true).position);
        }

        [Test]
        public void HeadsetBlockIsParsed()
        {
            SteamVrSpace.ParseHeadset("{\"t\": 1, \"devices\": {}, \"headset\": {\"source\": \"quest\", \"state\": \"no link\", \"message\": \"The headset isn't linked to SteamVR's room yet: calibrate with the board.\"}}", out var state, out var message);
            Assert.AreEqual("no link", state);
            StringAssert.StartsWith("The headset isn't linked", message);
            SteamVrSpace.ParseHeadset("{\"t\": 1, \"devices\": {}}", out state, out message);
            Assert.AreEqual(("", ""), (state, message));
        }
    }
}
