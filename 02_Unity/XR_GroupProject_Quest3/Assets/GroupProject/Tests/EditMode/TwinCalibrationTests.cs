using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The real-room twin and the calibration in VR
    public class TwinCalibrationTests
    {
        static float[] Rows(Quaternion q)
        {
            Matrix4x4 m = Matrix4x4.Rotate(q);
            return new[] { m[0, 0], m[0, 1], m[0, 2], m[1, 0], m[1, 1], m[1, 2], m[2, 0], m[2, 1], m[2, 2] };
        }

        string memoryPath;

        [SetUp]
        public void SetUp()
        {
            memoryPath = Path.Combine(Path.GetTempPath(), "xre_twin_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".json");
            TwinMemory.OverridePath = memoryPath;
            TwinMemory.SetupOverride = "Tue Nov 24 13:43:58 2026";
            TwinMemory.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            TwinMemory.OverridePath = null;
            TwinMemory.SetupOverride = null;
            TwinMemory.Reset();
            try { File.Delete(memoryPath); } catch (Exception) { }
        }

        [Test]
        public void TheKinectTwinStandsOnlyWhereAPlacementPutIt()
        {
            Assert.AreEqual(KinectTwin.Look.Hidden, KinectTwin.Decide(null, out _), "never placed: not drawn, no guessed pose");

            var cal = new KinectCalibration { rotation = Quaternion.Euler(16f, -95f, 0f), translation = new Vector3(1.70f, 1.42f, 0.12f), date = "now" };
            Assert.AreEqual(KinectTwin.Look.Placed, KinectTwin.Decide(cal, out Pose placed));
            Assert.AreEqual(cal.translation, placed.position, "exactly at the calibration");
            Assert.Less(Quaternion.Angle(cal.rotation, placed.rotation), 1e-3f);
            var k = new Vector3(0.3f, -0.2f, 2.5f);
            Assert.Less((placed.position + placed.rotation * KinectCalibration.ToUnity(k) - cal.ToTracking(k)).magnitude, 1e-5f);

            TwinMemory.Remember(KinectTwin.MemoryName, placed);
            TwinMemory.Flush(true);
            TwinMemory.Reset();
            Assert.AreEqual(KinectTwin.Look.NotPlaced, KinectTwin.Decide(null, out Pose last), "without a placement now: greyed at its last placed pose");
            Assert.Less((last.position - placed.position).magnitude, 1e-5f);
            Assert.IsTrue(File.Exists(memoryPath), "kept on disk for the next run");

            TwinMemory.SetupOverride = "Wed Nov 25 09:00:00 2026";
            Assert.AreEqual(KinectTwin.Look.Hidden, KinectTwin.Decide(null, out _), "another room setup: its old pose is not shown");
        }

        [Test]
        public void AnOutOfDatePlacementIsKeptButNotTrusted()
        {
            const string holds = "{\"R\": [[0, 0, 1], [0, 1, 0], [-1, 0, 0]], \"t\": [0.3, -1.4, 1.7], \"rms_m\": 0.012, \"saved\": \"2026-11-24 22:40:00\", \"placed_by\": \"board\"}";
            var p = HeadsetPlacement.Parse(holds);
            Assert.IsNotNull(p);
            Assert.AreEqual("board", p.PlacedBy);
            Assert.AreEqual("", p.Stale);
            Assert.IsTrue(HeadsetPlacement.Holds(p), "without the key the placement holds");

            var stale = HeadsetPlacement.Parse(holds.Replace("\"placed_by\"", "\"stale\": \"the Kinect moved\", \"placed_by\""));
            Assert.IsNotNull(stale, "still read");
            Assert.AreEqual("the Kinect moved", stale.Stale);
            Assert.IsFalse(HeadsetPlacement.Holds(stale), "but not used as the current calibration: the twin greys");
            StringAssert.Contains("the Kinect moved", RoomAligner.StaleLine(stale.Stale));
            Assert.IsFalse(HeadsetPlacement.Holds(null));
        }

        [Test]
        public void PivotingFindsTheTip()
        {
            var tip = new Vector3(0.004f, -0.032f, -0.118f);
            var pivot = new Vector3(0.61f, 0.02f, -0.35f);
            var rnd = new System.Random(3);
            var poses = new List<SteamVrSpace.Device>();
            for (int i = 0; i < 400; i++)
            {
                var q = Quaternion.Euler(-60f + (float)rnd.NextDouble() * 60f, (float)rnd.NextDouble() * 360f, -40f + (float)rnd.NextDouble() * 80f);
                var r = Rows(q);
                var noise = new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 0.001f;
                poses.Add(new SteamVrSpace.Device { R = r, P = pivot - SteamVrSpace.Rotate(r, tip) + noise });
            }
            Assert.IsTrue(PivotFit.Solve(poses, out Vector3 found, out Vector3 at, out float rms, out float spread));
            Assert.Less((found - tip).magnitude, 0.0005f, "the tip within half a millimetre");
            Assert.Less((at - pivot).magnitude, 0.0005f, "and the point it was held on");
            Assert.Less(rms, 0.001f, "the residual is the noise");
            Assert.Greater(spread, PivotFit.MinSpreadDegrees);
        }

        [Test]
        public void AWandThatDidNotTurnGivesNoTip()
        {
            var poses = new List<SteamVrSpace.Device>();
            var r = Rows(Quaternion.Euler(20f, 30f, 0f));
            for (int i = 0; i < 100; i++) poses.Add(new SteamVrSpace.Device { R = r, P = new Vector3(0.1f, 1f, 0.2f + i * 0.0001f) });
            bool solved = PivotFit.Solve(poses, out _, out _, out _, out float spread);
            Assert.IsTrue(!solved || spread < PivotFit.MinSpreadDegrees, "held without turning: refused");
        }

        // the board's corners

        static List<Vector3> Touched(Quaternion r, Vector3 o)
        {
            var list = new List<Vector3>();
            foreach (var c in BoardTouch.Corners) list.Add(r * c + o);
            return list;
        }

        [Test]
        public void TheTouchedCornersGiveTheBoardsPose()
        {
            var r = Quaternion.AngleAxis(30f, Vector3.up) * Quaternion.FromToRotation(Vector3.forward, Vector3.up);
            var o = new Vector3(0.4f, 0.002f, -1.1f);
            var touched = Touched(r, o);
            Assert.IsTrue(BoardTouch.Fit(touched, out Quaternion fr, out Vector3 fo, out float rms));
            Assert.Less(rms, 1e-4f);
            Assert.Less((fo - o).magnitude, 1e-4f);
            Assert.Less(Quaternion.Angle(fr, r), 0.05f);

            touched[2] += new Vector3(0.03f, 0f, 0f);
            Assert.IsTrue(BoardTouch.Fit(touched, out fr, out fo, out rms));
            Assert.IsTrue(BoardTouch.Refused(touched, fr, fo), "a corner touched 3 cm off is caught");
            Assert.AreEqual(2, BoardTouch.WorstCorner(touched, fr, fo, out float miss), "and named");
            Assert.Greater(miss, VrCalibration.BoardFitLimit);

            var careful = Touched(r, o);
            careful[1] += new Vector3(0f, 0.003f, -0.004f);
            Assert.IsTrue(BoardTouch.Fit(careful, out fr, out fo, out rms));
            Assert.IsFalse(BoardTouch.Refused(careful, fr, fo), "a touch 5 mm off is fine");

            var swapped = Touched(r, o);
            (swapped[1], swapped[3]) = (swapped[3], swapped[1]);
            Assert.IsTrue(BoardTouch.Fit(swapped, out _, out _, out rms));
            Assert.Greater(rms, 0.1f, "corners touched the other way round do not fit");
        }

        [Test]
        public void TheServiceGetsTheCornersInSteamVrSpace()
        {
            var touched = Touched(Quaternion.identity, new Vector3(0.1f, 0f, 0.2f));
            string json = BoardTouch.Json(touched, Quaternion.identity, new Vector3(0.1f, 0f, 0.2f), 0.0021f, 0.0016f, new DateTime(2026, 11, 24, 22, 40, 5));
            var root = MiniJson.Parse(json) as Dictionary<string, object>;
            Assert.IsNotNull(root, json);
            Assert.AreEqual(4, ((List<object>)root["corners"]).Count);
            Assert.AreEqual(3, ((List<object>)root["board_R"]).Count);
            Assert.AreEqual(0.0021, (double)root["fit_rms_m"], 1e-6);
            Assert.AreEqual("2026-11-24 22:40:05", root["time"]);
            Assert.IsTrue(BoardTouch.ParseAnswer("{\"ok\": true, \"rms_m\": 0.013, \"message\": \"Kinect placed from the board\"}", out string m, out float placed));
            Assert.AreEqual("Kinect placed from the board", m);
            Assert.AreEqual(0.013f, placed, 1e-6f);
            Assert.IsFalse(BoardTouch.ParseAnswer("{\"ok\": false, \"message\": \"no board reading\"}", out m, out _));
            Assert.AreEqual("no board reading", m);
        }

        const string Devices = "{\"t\": 1795576517.0, \"devices\": {\"hmd\": {\"p\": [-0.32534, 1.55726, -0.04468], " +
            "\"R\": [[1, 0, 0], [0, 1, 0], [0, 0, 1]], \"valid\": true}, \"base1\": {\"p\": [-2.07799, 2.22993, 1.41171], " +
            "\"R\": [[0.75526, 0.20836, -0.62143], [-0.05503, 0.96494, 0.25666], [0.65312, -0.15965, 0.74024]], \"valid\": true}, " +
            "\"left\": {\"p\": [0, 1, 0], \"R\": [[1, 0, 0], [0, 1, 0], [0, 0, 1]], \"valid\": false}}}";

        [Test]
        public void TheReadersPosesComeIntoTrackingSpace()
        {
            var d = SteamVrSpace.ParseDevices(Devices, out double t);
            Assert.AreEqual(1795576517.0, t, 1e-3);
            Assert.IsTrue(d.ContainsKey("hmd") && d.ContainsKey("base1"));
            Assert.IsFalse(d.ContainsKey("left"), "a device not tracked now is left out");
            var head = SteamVrSpace.ToTrackingPose(d["hmd"]);
            Assert.AreEqual(new Vector3(-0.32534f, 1.55726f, 0.04468f), head.position, "z turned round");
            Assert.Less(Vector3.Angle(head.rotation * Vector3.forward, Vector3.forward), 0.01f, "looking along SteamVR's -z is Unity's +z");
            Assert.Less(Vector3.Angle(head.rotation * Vector3.up, Vector3.up), 0.01f);

            var corners = SteamVrSpace.ParseBounds("{\"outline\": [[1.38, -0.7999], [-1.3872, -0.8432], [-1.2525, 0.8306]], \"time\": \"Tue Nov 24 13:43:58 2026\", \"file\": \"x\"}", out string setup);
            Assert.AreEqual(3, corners.Count);
            Assert.AreEqual(new Vector3(1.38f, 0f, 0.7999f), corners[0], "the boundary's z turned round");
            Assert.AreEqual("24 Nov 13:43", TrainerTablet.SetupTime(setup));
            Assert.IsNull(SteamVrSpace.ParseBounds("{\"outline\": null, \"time\": \"\"}", out _));
        }

        [Test]
        public void UnitysTrackingSpaceIsComparedWithSteamVrsAtStillMoments()
        {
            var unity = new List<(double, Pose)>();
            var readings = new List<SteamVrReader.Reading>();
            var head = new Pose(new Vector3(0.2f, 1.6f, -0.3f), Quaternion.Euler(5f, 40f, 0f));
            for (int i = 0; i < 180; i++) unity.Add((1000.0 + i / 90.0, head));
            var steam = new Pose(head.position + new Vector3(0.01f, 0f, 0f), head.rotation * Quaternion.Euler(0f, 0.5f, 0f));
            Vector3 f = steam.rotation * Vector3.forward, u = steam.rotation * Vector3.up;
            Vector3 c1 = new Vector3(u.x, u.y, -u.z), c2 = new Vector3(-f.x, -f.y, f.z), c0 = Vector3.Cross(c1, c2);
            for (int i = 0; i < 120; i++)
            {
                var dev = new SteamVrSpace.Device
                {
                    P = SteamVrSpace.FromTracking(steam.position),
                    R = new[] { c0.x, c1.x, c2.x, c0.y, c1.y, c2.y, c0.z, c1.z, c2.z },
                };
                readings.Add(new SteamVrReader.Reading { Time = 1000.0 + i / 60.0, Devices = new Dictionary<string, SteamVrSpace.Device> { ["hmd"] = dev } });
            }
            var check = SteamVrSpace.ToTrackingPose(readings[0].Devices["hmd"]);
            Assert.Less((check.position - steam.position).magnitude, 1e-5f);
            Assert.Less(Quaternion.Angle(check.rotation, steam.rotation), 0.05f, "the reader's pose turned into tracking space");

            var pairs = TrackingSpaceCheck.Pair(unity, readings);
            Assert.Greater(pairs.Count, 50);
            Assert.IsTrue(TrackingSpaceCheck.Compare(pairs, out float metres, out float degrees));
            Assert.AreEqual(0.01f, metres, 1e-4f);
            Assert.AreEqual(0.5f, degrees, 0.05f);
            Assert.IsFalse(metres > TrackingSpaceCheck.WarnMetres || degrees > TrackingSpaceCheck.WarnDegrees, "within 2 cm and 1 degree: no warning");

            var moving = new List<(double, Pose)>();
            for (int i = 0; i < 180; i++) moving.Add((1000.0 + i / 90.0, new Pose(head.position + new Vector3(i * 0.01f, 0f, 0f), head.rotation)));
            Assert.AreEqual(0, TrackingSpaceCheck.Pair(moving, readings).Count);
        }
    }
}
