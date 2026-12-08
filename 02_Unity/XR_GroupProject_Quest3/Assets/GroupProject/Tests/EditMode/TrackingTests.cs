using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    public class TrackingTests
    {
        static string Numbers(int n, System.Func<int, string> f)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < n; i++) sb.Append(i == 0 ? "" : ",").Append(f(i));
            return sb.ToString();
        }

        // The skeleton service's /views as flat_views writes it
        static string Views()
        {
            string p = Numbers(KJ.Count * 3, i => (0.01f * i).ToString(System.Globalization.CultureInfo.InvariantCulture));
            string q = Numbers(KJ.Count, i => i == KJ.HandLeft ? "1" : "2");
            string src = Numbers(KJ.Count, i => i == KJ.Head ? "2" : i == KJ.KneeLeft ? "1" : "0");
            string uv = Numbers(KJ.Count * 2, i => i % 2 == 0 ? "0.5" : "0.25");
            string vis = Numbers(KJ.Count, i => i == KJ.FootLeft ? "0" : "1");
            return "{\"t\":1794198481.59,\"status\":\"Cameras placed.\",\"vr\":\"Headset and wands: placed within 3 cm; tracking hmd.\"," +
                   "\"devices\":[\"hmd\",\"left\"],\"floor\":[0,0.998,0.06,0.5]," +
                   "\"phones\":[{\"name\":\"Galaxy Note9\",\"source\":\"phone:e02f4ff4\",\"picture\":1,\"fps\":10.8,\"delay_ms\":40,\"placed\":true,\"fit_cm\":3.5,\"seen\":true," +
                   $"\"uv\":[{uv}],\"vis\":[{vis}]}}," +
                   "{\"name\":\"phone\",\"source\":\"phone:9a06f218\",\"picture\":0,\"fps\":0.0,\"delay_ms\":-1,\"placed\":false,\"fit_cm\":-1,\"seen\":false,\"uv\":[],\"vis\":[]}]," +
                   $"\"bodies\":[{{\"name\":\"combined_vr\",\"p\":[{p}],\"q\":[{q}],\"src\":[{src}]}},{{\"name\":\"kinect\",\"p\":[1,2],\"q\":[2],\"src\":[1]}}]}}";
        }

        [Test]
        public void ViewsFromTheSkeletonServiceAreRead()
        {
            var m = ViewsMessage.Parse(Views());
            Assert.IsNotNull(m);
            Assert.AreEqual("Cameras placed.", m.status);
            Assert.AreEqual(2, m.devices.Length);
            Assert.AreEqual(new Vector4(0f, 0.998f, 0.06f, 0.5f), m.Floor);
            var note9 = m.PhoneFor(1, "phone:other");
            Assert.AreEqual("Galaxy Note9", note9.name, "matched by picture number");
            Assert.IsTrue(note9.HasJoints);
            Assert.IsTrue(note9.Visible(KJ.Head));
            Assert.IsFalse(note9.Visible(KJ.FootLeft));
            Assert.AreEqual(40f, note9.delay_ms);
            var other = m.PhoneFor(4, "phone:9a06f218");
            Assert.AreEqual("phone", other.name, "matched by source when the picture number is not known");
            Assert.IsFalse(other.HasJoints, "nobody in its picture");
            Assert.AreEqual(-1f, other.delay_ms);
            Assert.IsNull(m.PhoneFor(7, "phone:none"));
            var body = m.Body("combined_vr");
            Assert.IsNotNull(body);
            Assert.AreEqual(new Vector3(0.09f, 0.1f, 0.11f).ToString("F3"), body.Joint(3).ToString("F3"));
            Assert.AreEqual(2, body.Source(KJ.Head));
            Assert.AreEqual(1, body.Source(KJ.KneeLeft));
            Assert.IsNull(m.Body("kinect"), "an incomplete body is not shown");
            Assert.IsNull(m.Body("cameras"));
            Assert.IsNull(ViewsMessage.Parse("not json"));
        }

        [Test]
        public void CameraServiceStateWithAndWithoutTheLease()
        {
            const string withLease = "{\"age\":0.03,\"phone_url\":\"https://192.168.1.104:8443\",\"kinect\":true," +
                "\"cams\":[{\"name\":\"camera 1 (Galaxy Note9)\",\"source\":\"phone:e02f4ff4\",\"device\":\"Galaxy Note9\",\"state\":\"ready\",\"fps\":21.6,\"rotation\":0," +
                "\"model\":null,\"sensors\":{\"battery\":0.8},\"arrival\":{}},{\"name\":\"camera 3 (Kinect colour)\",\"source\":\"kinect:color\",\"device\":\"kinect:color\",\"state\":\"ready\",\"fps\":15}]," +
                "\"j\":[[0,0.1,0.2,0.3,0.05,2]],\"board\":{\"state\":\"done\"},\"wanted\":true,\"wanted_left_s\":12.5}";
            var s = CameraServiceState.Parse(withLease);
            Assert.IsNotNull(s);
            Assert.AreEqual(2, s.cams.Length);
            Assert.AreEqual("Galaxy Note9", s.cams[0].Label);
            Assert.AreEqual("camera 3 (Kinect colour)", s.cams[1].Label, "a device named only by its source shows the camera's name");
            Assert.IsTrue(s.cams[1].IsKinect);
            Assert.IsTrue(s.HasLease);
            Assert.IsTrue(s.wanted);
            Assert.AreEqual(12.5f, s.wanted_left_s);
            var old = CameraServiceState.Parse("{\"phone_url\":\"\",\"cams\":[]}");
            Assert.IsFalse(old.HasLease, "a camera service without the lease");
        }

        [Test]
        public void BoardResultLineIsRead()
        {
            // As board_verticals.py prints it
            const string line = "RESULT {\"saved\": true, \"file\": \"D:\\\\Projects\\\\verticals_2026-11-08.json\", \"message\": \"Saved 2 of 3 cameras. Board not found by Kinect colour.\", " +
                                "\"cameras\": [{\"name\": \"Galaxy Note9\", \"source\": \"phone:e02f4ff4\", \"found\": true, \"focal\": 555.5, \"height_m\": 1.67, \"sensor_differs_deg\": 21.3, \"turned_deg\": 0.4, \"moved_cm\": 1.0, \"place_again\": false}, " +
                                "{\"name\": \"Iphone 13 pro max\", \"source\": \"phone:9a06f218\", \"found\": true, \"focal\": 543.3, \"height_m\": 1.04, \"sensor_differs_deg\": -1, \"turned_deg\": 4.2, \"moved_cm\": -1, \"place_again\": true}, " +
                                "{\"name\": \"Kinect colour\", \"source\": \"kinect:color\", \"found\": false, \"focal\": -1.0, \"height_m\": -1.0, \"sensor_differs_deg\": -1.0, \"turned_deg\": -1.0, \"moved_cm\": -1.0, \"place_again\": false}]}";
            Assert.IsTrue(BoardResult.TryParseLine(line, out var r));
            Assert.IsTrue(r.saved);
            StringAssert.StartsWith("Saved 2 of 3", r.message);
            Assert.AreEqual(3, r.cameras.Length);
            Assert.AreEqual(555.5f, r.cameras[0].focal);
            Assert.AreEqual("phone:9a06f218", r.cameras[1].source);
            Assert.AreEqual(-1f, r.cameras[1].sensor_differs_deg, "-1 where not known");
            Assert.IsFalse(r.cameras[0].place_again);
            Assert.IsTrue(r.cameras[1].place_again, "turned 4.2 degrees");
            Assert.IsFalse(r.cameras[2].Seen);
            Assert.IsTrue(BoardResult.TryParseLine("RESULT {\"saved\": false, \"message\": \"x\", \"cameras\": [{\"name\": \"a\", \"focal\": null}]}", out var n));
            Assert.AreEqual(-1f, n.cameras[0].focal, "a null reads as unknown");
            Assert.IsFalse(BoardResult.TryParseLine("Galaxy Note9: focal 555.5 px, height 1.67 m", out _));
        }

        static BoardResult KinectMissed() => new BoardResult
        {
            saved = true,
            message = "Saved 2 of 3 cameras. Board not found by Kinect colour.",
            cameras = new[]
            {
                new BoardCamera { name = "Galaxy Note9", source = "phone:e02f4ff4", found = true, focal = 545.1f, height_m = 1.76f, turned_deg = 2.3f, moved_cm = 16f, place_again = true },
                new BoardCamera { name = "Iphone 13 promax", source = "phone:014cdc39", found = true, focal = 543.6f, height_m = 1.78f, turned_deg = 2.3f, moved_cm = 11f, place_again = true },
                new BoardCamera { name = "Kinect colour", source = "kinect:color", found = false },
            },
        };

        [Test]
        public void PhonesArePlacedAgainOnlyWhenTheKinectReadTheBoardToo()
        {
            var now = System.DateTime.Now;
            var missed = KinectMissed();
            missed.ReadAt = now;
            Assert.IsFalse(missed.KinectFound);
            CollectionAssert.IsEmpty(missed.PhonesToPlaceAgain(), "no phone placed again without the Kinect");
            CollectionAssert.AreEqual(new[] { "Galaxy Note9", "Iphone 13 promax" }, missed.MovedButKept());
            Assert.IsFalse(BoardResult.MayPlacePhoneAgain(missed, "Galaxy Note9", now), "the 01:52 run: refused");
            Assert.IsFalse(BoardResult.MayPlacePhoneAgain(missed, "Iphone 13 promax", now));
            string line = missed.Line();
            StringAssert.StartsWith("Saved 2 of 3 cameras. Board not found by Kinect colour.", line);
            StringAssert.Contains("Galaxy Note9 and Iphone 13 promax keep their placements", line);
            StringAssert.Contains("read it again", line);
            StringAssert.DoesNotContain("places", line, "never claims the service places them");
            StringAssert.Contains("moved, placement kept", TrainerTablet.BoardLine(missed.Line(), missed));

            var whole = KinectMissed();
            whole.cameras[2].found = true;
            whole.cameras[2].focal = 529.3f;
            whole.cameras[1].place_again = false;
            whole.ReadAt = now;
            Assert.IsTrue(whole.KinectFound);
            CollectionAssert.AreEqual(new[] { "Galaxy Note9" }, whole.PhonesToPlaceAgain(), "only the phone that moved");
            CollectionAssert.IsEmpty(whole.MovedButKept());
            Assert.IsTrue(BoardResult.MayPlacePhoneAgain(whole, "Galaxy Note9", now));
            Assert.IsTrue(BoardResult.MayPlacePhoneAgain(whole, "galaxy note9 ", now), "the service's name, any case");
            Assert.IsTrue(BoardResult.MayPlacePhoneAgain(whole, "Iphone 13 promax", now), "read in the same reading: may be placed from it");
            Assert.IsFalse(BoardResult.MayPlacePhoneAgain(whole, "Pixel 8", now), "a phone the reading did not see");
            Assert.IsFalse(BoardResult.MayPlacePhoneAgain(whole, "Galaxy Note9", now.AddSeconds(BoardResult.PlaceAgainFreshSeconds + 1)),
                "too old for the service to place from: refused rather than dropped");
            Assert.IsFalse(BoardResult.MayPlacePhoneAgain(null, "Galaxy Note9", now), "no reading yet");
            StringAssert.Contains("places Galaxy Note9 from the board", whole.Line());
            StringAssert.Contains("Galaxy Note9 1.76 m", TrainerTablet.BoardLine(whole.Line(), whole));
            StringAssert.Contains(" placed again", TrainerTablet.BoardLine(whole.Line(), whole));

            var unsaved = KinectMissed();
            unsaved.saved = false;
            unsaved.cameras[2].found = true;
            CollectionAssert.IsEmpty(unsaved.PhonesToPlaceAgain());
            Assert.IsFalse(BoardResult.MayPlacePhoneAgain(unsaved, "Galaxy Note9", now));
        }

        [Test]
        public void TheLevelFrameStandsOnTheKinectFloor()
        {
            Vector3 up = Quaternion.AngleAxis(-10f, Vector3.right) * Vector3.up;
            var floor = new Vector4(up.x, up.y, up.z, 0.6f);
            Vector3 onFloor = new Vector3(0.3f, 0f, 2f);
            onFloor -= up * (Vector3.Dot(up, onFloor) + 0.6f);
            var centre = onFloor + up * 0.9f;
            var frame = new BodyProjection.Frame(floor, null, centre);
            Vector3 a = frame.Level(onFloor), b = frame.Level(onFloor + up * 1.2f);
            Assert.AreEqual(0f, a.y, 1e-4f, "a point on the floor is at height 0");
            Assert.AreEqual(1.2f, b.y, 1e-4f);
            Assert.AreEqual(0f, a.x, 1e-4f, "below the centre");
            Assert.AreEqual(0f, a.z, 1e-4f);
            Assert.AreEqual(a.x, b.x, 1e-4f, "straight up stays in place on the floor");
            Assert.AreEqual(a.z, b.z, 1e-4f);
        }

        [Test]
        public void ViewsSeeTheBodyFromFrontSideAndAbove()
        {
            var left = new Vector3(1f, 0f, 0f);      // the sensor's left
            var far = new Vector3(0f, 0f, 1f);
            var high = new Vector3(0f, 1f, 0f);
            Assert.AreEqual(new Vector2(-1f, 0f), Round(BodyProjection.Orbit(left, 0f, 0f)), "front: the person's right on the viewer's left");
            Assert.AreEqual(new Vector2(0f, 1f), Round(BodyProjection.Orbit(high, 0f, 0f)));
            Assert.AreEqual(new Vector2(-1f, 0f), Round(BodyProjection.Orbit(far, -90f, 0f)), "side: facing the sensor is facing right");
            Assert.AreEqual(new Vector2(0f, 1f), Round(BodyProjection.Orbit(high, -90f, 0f)));
            Assert.AreEqual(new Vector2(0f, 1f), Round(BodyProjection.Orbit(far, 0f, 90f)), "above: away from the sensor is up");
            Assert.AreEqual(new Vector2(0f, 0f), Round(BodyProjection.Orbit(high, 0f, 90f)), "above: height does not show");
        }

        static Vector2 Round(Vector2 v) => new Vector2(Mathf.Round(v.x * 1000f) / 1000f + 0f, Mathf.Round(v.y * 1000f) / 1000f + 0f);

        [Test]
        public void PictureJointsAndFitting()
        {
            var size = new Vector2(200f, 400f);
            Assert.AreEqual(new Vector2(0f, 400f), BodyProjection.OnPicture(0f, 0f, size), "u and v start at the top-left");
            Assert.AreEqual(new Vector2(200f, 0f), BodyProjection.OnPicture(1f, 1f, size));
            Assert.AreEqual(new Vector2(50f, 300f), BodyProjection.OnPicture(0.25f, 0.25f, size));
            Assert.AreEqual(new Vector2(112.5f, 200f), BodyProjection.Fit(new Vector2(300f, 200f), 405f / 720f), "an upright phone picture");
            Assert.AreEqual(new Vector2(300f, 168.75f), BodyProjection.Fit(new Vector2(300f, 200f), 16f / 9f), "the Kinect's colour picture");
        }

        [Test]
        public void TrackingSettingsDefaultAndFromFile()
        {
            var d = TrackingSettings.Load("Z:/no/such/tracking.json");
            Assert.AreEqual("http://127.0.0.1:8452", d.skeletons);
            Assert.AreEqual(8, d.parts.Length);
            Assert.AreEqual("8452:127.0.0.1:8452", d.Part("skeletons").match);
            Assert.IsNull(d.Part("nothing"));
            string path = Path.Combine(Path.GetTempPath(), "xre_tracking_test.json");
            File.WriteAllText(path, "{\"skeletons\":\"http://127.0.0.1:8462\",\"cameras\":\"http://127.0.0.1:8464\",\"lease_seconds\":30}");
            try
            {
                var s = TrackingSettings.Load(path);
                Assert.AreEqual("http://127.0.0.1:8462", s.skeletons);
                Assert.AreEqual(30f, s.lease_seconds);
                Assert.AreEqual(8, s.parts.Length, "parts not in the file keep their defaults");
                Assert.AreEqual("http://127.0.0.1:8462/views", TrackingSettings.Join(s.skeletons + "/", "/views"));
            }
            finally { File.Delete(path); }
            string file = Path.Combine(ProjectPaths.Root, "05_Data", "Settings", "tracking.json");
            if (File.Exists(file)) Assert.AreEqual(8, TrackingSettings.Load(file).parts.Length, "the project's own settings file reads");
        }

        [Test]
        public void PartsStartInTheirOwnMinimisedWindow()
        {
            TrackingSettings.FindRoot();
            var script = new TrackingPart("s", "Skeleton service", "", "03_Tools/InstantHMR_Test/Start camera skeletons on PEQCUFA.cmd", "", "", "x");
            string cmd = TrackingHub.StartCommand(script);
            StringAssert.StartsWith("/c start \"Skeleton service\" /min cmd /c \"\"", cmd);
            StringAssert.EndsWith("Start camera skeletons on PEQCUFA.cmd\"\"", cmd);
            var program = new TrackingPart("b", "Kinect bridge", "", "D:/Tools/KinectBridge.exe", "--port 18500 --kinect", "", "x");
            Assert.AreEqual("/c start \"Kinect bridge\" /min \"D:\\Tools\\KinectBridge.exe\" --port 18500 --kinect", TrackingHub.StartCommand(program));
            Assert.IsNull(TrackingHub.StartCommand(new TrackingPart()));
        }

        [Test]
        public void APartStartsIsFoundAndStops()
        {
            TrackingSettings.FindRoot();
            string ping = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.System), "PING.EXE");
            if (!File.Exists(ping)) Assert.Ignore("No ping on this computer.");
            var part = new TrackingPart("check", "Start check", "", ping, "-n 30 -w 1000 127.0.0.29", "", "127.0.0.29");
            var list = new[] { part };
            try
            {
                Assert.IsNull(TrackingHub.StartNow(part));
                bool found = false;
                for (int i = 0; i < 10 && !found; i++)
                {
                    var f = TrackingHub.ListProcesses(list);
                    found = f != null && f[0];
                    if (!found) System.Threading.Thread.Sleep(300);
                }
                Assert.IsTrue(found, "the started part is found by its command line");
                TrackingHub.StopNow(part);
                var after = TrackingHub.ListProcesses(list);
                Assert.IsNotNull(after);
                Assert.IsFalse(after[0], "the part stopped");
            }
            finally { TrackingHub.StopNow(part); }
            StringAssert.Contains("cannot start", TrackingHub.StartNow(new TrackingPart("x", "Missing part", "", "Z:/no/such/program.exe", "", "", "x")).ToLowerInvariant());
        }

        [Test]
        public void TrainerBodyChoiceIsSavedInTheSettings()
        {
            var s = new BodySourceSettings();
            Assert.AreEqual(0, TrainerBody.Current(s), "combined with headset and wands by default");
            TrainerBody.Apply(s, 3);
            Assert.AreEqual("fused", s.live);
            Assert.AreEqual("cameras,kinect", s.order);
            Assert.AreEqual(3, TrainerBody.Current(s));
            TrainerBody.Apply(s, TrainerBody.Choices.Length - 1);
            Assert.AreEqual("kinect", s.live);
            Assert.AreEqual("cameras,kinect", s.order, "the Kinect read directly keeps the service's order");
            Assert.AreEqual(TrainerBody.Choices.Length - 1, TrainerBody.Current(s));
            string path = Path.Combine(Path.GetTempPath(), "xre_body_source_test.json");
            try
            {
                s.url = "http://127.0.0.1:9999/body";
                TrainerBody.Apply(s, 2);
                Assert.IsTrue(s.Save(path));
                var back = BodySourceSettings.Load(path);
                Assert.AreEqual("fused", back.live);
                Assert.AreEqual("cameras_vr,cameras,kinect", back.order);
                Assert.AreEqual("http://127.0.0.1:9999/body", back.url, "the address is kept");
                Assert.AreEqual(2, TrainerBody.Current(back));
            }
            finally { File.Delete(path); }
        }

        [Test]
        public void CamerasAreWantedOutOfTheMenuWhileRecordingAndOnTrackingPages()
        {
            Assert.IsFalse(TrainerTablet.CamerasWanted(TrainingState.Menu, false, false), "resting in the menu");
            Assert.IsTrue(TrainerTablet.CamerasWanted(TrainingState.Menu, false, true), "a tracking page is open");
            Assert.IsTrue(TrainerTablet.CamerasWanted(TrainingState.Practice, false, false));
            Assert.IsTrue(TrainerTablet.CamerasWanted(TrainingState.Demonstration, true, false));
            Assert.IsTrue(TrainerTablet.IsTrackingPage(TrainerTablet.Page.BodyViews));
            Assert.IsFalse(TrainerTablet.IsTrackingPage(TrainerTablet.Page.Tasks));
        }

        [Test]
        public void CameraTilesSayWhatTheCameraIsDoing()
        {
            StringAssert.Contains("Allow", TrainerTablet.CameraNote("asking", true), "a phone waiting for the camera to be allowed");
            StringAssert.Contains("starting", TrainerTablet.CameraNote("starting", true));
            StringAssert.StartsWith("Standby", TrainerTablet.CameraNote("standby", true));
            Assert.AreEqual("Not connected", TrainerTablet.CameraNote("disconnected", true));
            Assert.AreEqual("No picture yet", TrainerTablet.CameraNote("no picture", true));
            Assert.AreEqual("Waiting for a picture", TrainerTablet.CameraNote("ready", false));
        }

        [Test]
        public void LineGraphicKeepsItsLinesAndDots()
        {
            var go = new GameObject("Lines", typeof(RectTransform));
            try
            {
                var g = go.AddComponent<LineGraphic>();
                g.Line(Vector2.zero, Vector2.one * 10f, 2f, Color.white);
                g.Line(Vector2.one, Vector2.one, 2f, Color.white);
                g.Point(Vector2.one * 5f, 3f, Color.red);
                Assert.AreEqual(2, g.Lines);
                Assert.AreEqual(1, g.Dots);
                g.Clear();
                Assert.AreEqual(0, g.Lines + g.Dots);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
