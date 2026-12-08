using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The live camera stands' arithmetic
    public class CameraStandTests
    {
        const string SteamVr = "{\"R\": [[0.999907, -0.0136, -0.000528], [0.01361, 0.999513, 0.028096], [0.000145, -0.0281, 0.999605]], " +
                               "\"t\": [-0.30361, -0.50025, 1.07376], \"rms_m\": 0.0159, \"saved\": \"2026-11-12 01:45:28\"}";

        const string Placement = "{" +
            "\"S25 ultra\": {\"scale\": 0.95934, \"R\": [[0.802024, -0.173731, 0.571467], [0.166575, -0.853746, -0.493326], [0.573594, 0.490851, -0.655786]], \"t\": [-1.28088, 1.01567, 2.69407], \"rms_m\": 0.0915, \"saved\": \"2026-11-08 21:28:37\"}," +
            "\"Kinect colour\": {\"scale\": 0.92125, \"R\": [[-1.0, 0.0, 0.0], [0.0, -1.0, 0.0], [0.0, 0.0, 1.0]], \"t\": [-0.0529, 0.0, 0.0], \"method\": \"board\", \"board\": \"the Kinect\", \"saved\": \"2026-11-12 01:54:59\"}," +
            "\"Galaxy Note9\": {\"scale\": 0.86068, \"R\": [[0.748683, 0.234532, -0.620059], [-0.142453, -0.856564, -0.495975], [-0.647443, 0.459658, -0.607891]], \"t\": [1.0625, 1.31164, 2.62332], \"method\": \"board\", \"saved\": \"2026-11-12 01:53:13\"}," +
            "\"Iphone 13 pro max\": {\"scale\": 0.98553, \"R\": [[0.929318, -0.032233, 0.36786], [0.17101, -0.845345, -0.506109], [0.327283, 0.533248, -0.78009]], \"t\": [-1.37982, 1.22154, 2.73436], \"method\": \"board\", \"saved\": \"2026-11-12 01:52:00\"}}";

        const string Reading = "{\"Kinect colour\": {\"camera_on_board_m\": [-1.052, 0.376, -0.551], " +
            "\"axes_on_board\": [[-0.0277, -0.03622, 0.99896], [0.99959, 0.00638, 0.02795], [-0.00739, 0.99932, 0.03603]], " +
            "\"source\": \"kinect:color\", \"saved\": \"2026-11-12 01:21:43\"}}";

        static KinectCalibration Calibration() => HeadsetPlacement.Parse(SteamVr).ToCalibration();

        const string SteamVr24 = "{\"R\": [[0.050641, -0.023501, 0.99844], [-0.277089, 0.960145, 0.036654], [-0.959509, -0.278513, 0.042111]], " +
                                 "\"t\": [0.06484, -0.88367, 2.03396], \"rms_m\": 0.0384, \"saved\": \"2026-11-24 13:49:24\"}";
        const string Placement24 = "{" +
            "\"Galaxy Note9\": {\"scale\": 1.00028, \"R\": [[0.975589, -0.074389, 0.20661], [0.075276, -0.770585, -0.632887], [0.206291, 0.632987, -0.746175]], \"t\": [-0.55549, 1.53469, 3.65487], \"method\": \"board\", \"saved\": \"2026-11-24 13:17:41\"}," +
            "\"Iphone 13 promax\": {\"scale\": 0.95081, \"R\": [[0.793961, 0.256725, -0.551107], [-0.201378, -0.744268, -0.636802], [-0.573652, 0.616575, -0.539223]], \"t\": [1.33256, 1.40086, 3.47638], \"method\": \"board\", \"saved\": \"2026-11-24 13:17:37\"}}";
        const string Reading24 = "{\"Kinect colour\": {\"camera_on_board_m\": [0.3, -1.251, -1.425], " +
            "\"axes_on_board\": [[-0.99949, -0.0052, -0.03137], [-0.02861, -0.2834, 0.95858], [-0.01388, 0.95899, 0.28311]], " +
            "\"source\": \"kinect:color\", \"saved\": \"2026-11-24 12:52:20\"}}";

        static float[] Rows(float[,] m) => new[] { m[0, 0], m[0, 1], m[0, 2], m[1, 0], m[1, 1], m[1, 2], m[2, 0], m[2, 1], m[2, 2] };

        [Test]
        public void TheServicesPoseAndThePlacementFitAgree()
        {
            var fit = CameraPlaces.ParsePlacement(Placement)["Galaxy Note9"];
            var R = new float[,] { { 0.748683f, 0.234532f, -0.620059f }, { -0.142453f, -0.856564f, -0.495975f }, { -0.647443f, 0.459658f, -0.607891f } };
            var t = new Vector3(1.0625f, 1.31164f, 2.62332f);
            var Rt = new float[3, 3];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) Rt[i, j] = R[j, i];
            var tPose = -new Vector3(Rt[0, 0] * t.x + Rt[0, 1] * t.y + Rt[0, 2] * t.z, Rt[1, 0] * t.x + Rt[1, 1] * t.y + Rt[1, 2] * t.z,
                                     Rt[2, 0] * t.x + Rt[2, 1] * t.y + Rt[2, 2] * t.z);
            CameraPlaces.FromServicePose(Rows(Rt), tPose, out Vector3 centre, out Vector3 forward, out Vector3 down);
            Assert.Less((centre - fit.Centre).magnitude, 1e-4f, "the camera's centre");
            Assert.Less((forward - fit.Forward).magnitude, 1e-4f, "the lens");
            Assert.Less((down - fit.Down).magnitude, 1e-4f, "the picture's down");
            Assert.AreEqual(new Vector3(-0.620059f, -0.495975f, -0.607891f).normalized.x, fit.Forward.x, 1e-5f, "the lens is the fit's third column");
        }

        [Test]
        public void OpenCvAxesBecomeUnitysWithTheRightHandedness()
        {
            var cal = new KinectCalibration();
            var pose = CameraPlaces.ToTracking(cal, new Vector3(0f, 1f, 2f), new Vector3(0f, 0f, -1f), new Vector3(0f, -1f, 0f));
            Assert.Less((pose.position - new Vector3(0f, 1f, 2f)).magnitude, 1e-5f);
            Assert.Less((pose.rotation * Vector3.forward - new Vector3(0f, 0f, -1f)).magnitude, 1e-5f, "the lens");
            Assert.Less((pose.rotation * Vector3.up - Vector3.up).magnitude, 1e-5f, "the picture's up");
            Assert.Less((pose.rotation * Vector3.right - new Vector3(-1f, 0f, 0f)).magnitude, 1e-5f, "the picture's right");

            var c = Calibration();
            var fit = CameraPlaces.ParsePlacement(Placement)["Iphone 13 pro max"];
            var real = CameraPlaces.ToTracking(c, fit.Centre, fit.Forward, fit.Down);
            Vector3 right = c.rotation * KinectCalibration.ToUnity(new Vector3(0.929318f, 0.17101f, 0.327283f));
            Assert.Less((real.rotation * Vector3.right - right.normalized).magnitude, 2e-3f, "the picture's right through the calibration");
        }

        [Test]
        public void TheCamerasLandOnTheMeasuredTripods()
        {
            var cal = HeadsetPlacement.Parse(SteamVr24).ToCalibration();
            var placed = CameraPlaces.ParsePlacement(Placement24);
            foreach (var (name, camera) in new[] { ("Camera Tripod Right", "Iphone 13 promax"), ("Camera Tripod Left", "Galaxy Note9") })
            {
                var tripod = Array.Find(RealRoom.Tripods, x => x.name == name);
                var p = placed[camera];
                var pose = CameraPlaces.ToTracking(cal, p.Centre, p.Forward, p.Down);
                Assert.AreEqual(tripod.foot.x, pose.position.x, 0.01f, camera + " across");
                Assert.AreEqual(tripod.foot.z, pose.position.z, 0.01f, camera + " along");
                Assert.AreEqual(tripod.height, pose.position.y, 0.01f, camera + " height");
                Vector3 lens = pose.rotation * Vector3.forward;
                Vector3 toStand = RealRoom.StandInTracking + new Vector3(0f, 1f, 0f) - pose.position;
                Assert.Less(Vector3.Angle(lens, toStand), 35f, camera + " looks toward the person on the STAND spot");
                Assert.Less(lens.y, -0.3f, camera + " looks down");
            }
        }

        [Test]
        public void TheBoardReadingLandsOnTheMeasuredBoard()
        {
            Assert.IsTrue(CameraPlaces.BoardCorners(Reading24, CameraPlaces.ColourOffset, out Vector3[] corners, out string saved));
            Assert.AreEqual("2026-11-24 12:52:20", saved);
            var cal = HeadsetPlacement.Parse(SteamVr24).ToCalibration();
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = cal.ToTracking(corners[i]);
                Assert.AreEqual(0f, p.y, 0.03f, "on the floor");
                Assert.Less((new Vector2(p.x, p.z) - new Vector2(RealRoom.BoardTracking[i].x, RealRoom.BoardTracking[i].z)).magnitude, 0.01f, "corner " + i);
            }
            Assert.IsTrue(CameraStands.BoardFresh(saved, new DateTime(2026, 11, 24, 16, 0, 0), 6f));
            Assert.IsFalse(CameraStands.BoardFresh(saved, new DateTime(2026, 11, 25, 1, 0, 0), 6f), "an old reading is not shown");
            Assert.IsFalse(CameraStands.BoardFresh("", DateTime.Now, 6f));
            Assert.IsFalse(CameraPlaces.BoardCorners("{\"Galaxy Note9\": {\"source\": \"phone:1\"}}", CameraPlaces.ColourOffset, out _, out _), "no Kinect entry");
        }

        [Test]
        public void TheServicesCamerasAreRead()
        {
            string bodies = "{\"t\": 1, \"phones\": [" +
                "{\"name\": \"Galaxy Note9\", \"source\": \"phone:e02f4ff4\", \"aligned\": true, \"placed_by\": \"board\", " +
                " \"pose\": {\"R\": [[1,0,0],[0,1,0],[0,0,1]], \"t\": [0.1, -0.2, -2.5], \"K\": [[574.5,0,202],[0,574.5,359.5],[0,0,1]], \"size\": [405, 720]}}," +
                "{\"name\": \"Iphone 13 pro max\", \"source\": \"phone:9a06f218\", \"aligned\": false, \"placed_by\": \"\", \"pose\": null}," +
                "{\"name\": \"Kinect colour\", \"source\": \"kinect:color\", \"aligned\": true, \"pose\": null}], \"bodies\": {}}";
            var list = CameraPlaces.ParseBodies(bodies);
            Assert.AreEqual(3, list.Count);
            var note = list[0];
            Assert.IsTrue(note.HasPose);
            Assert.AreEqual(CameraPlace.Look.Placed, note.State);
            Assert.AreEqual("board", note.PlacedBy);
            Assert.Less((note.Centre - new Vector3(-0.1f, 0.2f, 2.5f)).magnitude, 1e-5f, "-R^T t");
            Assert.AreEqual(574.5f, note.Fx);
            Assert.AreEqual(720, note.Height);
            Assert.AreEqual(CameraPlace.Look.PlaceAgain, list[1].State, "not placed now");
            Assert.IsFalse(list[1].HasPose);
            Assert.IsTrue(list[2].IsKinect);
            Assert.IsNull(CameraPlaces.ParseBodies("{\"status\": \"x\"}"));
            Assert.IsNull(CameraPlaces.ParseBodies("not json"));
        }

        [Test]
        public void ThePlacementFilesLatestSessionStands()
        {
            var placed = CameraPlaces.ParsePlacement(Placement);
            Assert.AreEqual(4, placed.Count);
            Assert.IsTrue(placed["Kinect colour"].IsKinect, "the Kinect's own colour camera");
            var recent = CameraPlaces.Recent(placed);
            CollectionAssert.AreEqual(new[] { "Galaxy Note9", "Iphone 13 pro max" }, recent.ConvertAll(c => c.Name),
                "the cameras of 12 November; the one from 8 November and the Kinect's colour camera get no stand");
        }

        [Test]
        public void WhatIsDrawnFollowsWhatIsKnown()
        {
            var placed = CameraPlaces.ParsePlacement(Placement);
            var note = new CameraPlace { Name = "Galaxy Note9", Source = "phone:1", HasPose = true, Centre = new Vector3(1f, 1f, 2f) };
            var iphone = new CameraPlace { Name = "Iphone 13 pro max", Source = "phone:2", State = CameraPlace.Look.PlaceAgain };
            var newcomer = new CameraPlace { Name = "Pixel 8", Source = "phone:3", State = CameraPlace.Look.PlaceAgain };
            var kinect = new CameraPlace { Name = "Kinect colour", Source = "kinect:color", HasPose = true };
            var service = new List<CameraPlace> { note, iphone, newcomer, kinect };

            var drawn = CameraPlaces.Choose(service, placed, null, new Dictionary<string, CameraPlace>());
            CollectionAssert.AreEqual(new[] { "Galaxy Note9", "Iphone 13 pro max" }, drawn.ConvertAll(c => c.Name),
                "a camera never placed has nowhere to stand; the Kinect's colour camera has none");
            Assert.AreEqual(CameraPlace.Look.PlaceAgain, drawn[1].State, "dimmed with its tag");
            Assert.Less((drawn[1].Centre - placed["Iphone 13 pro max"].Centre).magnitude, 1e-6f, "at its last place from the file");

            var seen = new Dictionary<string, CameraPlace> { ["Iphone 13 pro max"] = new CameraPlace { Name = "Iphone 13 pro max", HasPose = true, Centre = new Vector3(3f, 2f, 1f) } };
            drawn = CameraPlaces.Choose(service, placed, null, seen);
            Assert.AreEqual(new Vector3(3f, 2f, 1f), drawn[1].Centre, "its last place in this run comes first");

            var state = new Dictionary<string, bool> { ["Galaxy Note9"] = true, ["Iphone 13 pro max"] = false };
            drawn = CameraPlaces.Choose(service, placed, state, seen);
            Assert.AreEqual(CameraPlace.Look.Hidden, drawn[0].State, "a disconnected camera's stand hides");
            Assert.AreEqual(CameraPlace.Look.PlaceAgain, drawn[1].State);

            drawn = CameraPlaces.Choose(null, placed, new Dictionary<string, bool> { ["Galaxy Note9"] = false }, null);
            CollectionAssert.AreEqual(new[] { "Galaxy Note9" }, drawn.ConvertAll(c => c.Name), "without the service: the cameras the camera service lists");
            drawn = CameraPlaces.Choose(null, placed, null, null);
            Assert.AreEqual(2, drawn.Count, "with neither service: the placement file's latest session");
            Assert.IsNull(CameraPlaces.Choose(null, null, null, null), "nothing known: the measured tripods stay");

            Assert.AreEqual(2, CameraPlaces.Fallback().Count);
            var gone = CameraPlaces.ParseCameraState("{\"cams\": [{\"device\": \"Galaxy Note9\", \"state\": \"disconnected\"}, {\"device\": \"Iphone 13 pro max\", \"state\": \"standby\"}]}");
            Assert.IsTrue(gone["Galaxy Note9"]);
            Assert.IsFalse(gone["Iphone 13 pro max"], "a camera on standby is still there");
        }

        [Test]
        public void TheViewConeMatchesTheLens()
        {
            Vector2 half = CameraPlaces.HalfAngles(500f, 500f, 400, 800);
            Assert.AreEqual(Mathf.Atan2(200f, 500f), half.x, 1e-6f);
            Assert.AreEqual(Mathf.Atan2(400f, 500f), half.y, 1e-6f);
            var mesh = CameraStands.ConeMesh(half, 0.5f);
            Assert.AreEqual(0.5f * 200f / 500f, mesh.bounds.extents.x, 1e-4f, "as wide as the picture's view");
            Assert.AreEqual(0.5f * 400f / 500f, mesh.bounds.extents.y, 1e-4f);
            Assert.AreEqual(0.5f, mesh.bounds.max.z, 1e-5f);
            UnityEngine.Object.DestroyImmediate(mesh);
        }

        [Test]
        public void TheFilesComeFromTheSettings()
        {
            var d = new TrackingSettings();
            StringAssert.EndsWith("phone_placement.json", d.phone_placement[1]);
            StringAssert.StartsWith("E:/XRE_InstantHMR_Quest3", d.phone_placement[0], "PEQCUFA's live copy");
            StringAssert.EndsWith("verticals_2026-11-08.json", d.board_reading[1]);
            TrackingSettings.FindRoot();
            string file = Path.Combine(TrackingSettings.Root, "05_Data", "Settings", "tracking.json");
            if (!File.Exists(file)) Assert.Ignore("No tracking.json in this copy of the project.");
            var s = TrackingSettings.Load(file);
            Assert.AreEqual(2, s.phone_placement.Length);
            Assert.AreEqual(2, s.board_reading.Length);
        }

        [Test]
        public void TheRoomSetupIsReadFromSteamVr()
        {
            string file = RealRoom.FindChaperoneFile();
            if (file == null) Assert.Ignore("SteamVR's room setup is not on this computer.");
            var outline = RealRoom.ReadBoundaryFile(file);
            Assert.IsNotNull(outline, file);
            Assert.GreaterOrEqual(outline.Count, 3);
            Assert.Greater(Mathf.Abs(RealRoom.SignedArea(outline)), 0.5f);
        }
    }
}
