using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests that a moved placement is set aside and the headset is shown as being placed again
    public class PlacementMoveTests
    {
        const string Placement = "{\"R\": [[1, 0, 0], [0, 1, 0], [0, 0, 1]], \"t\": [0.1, -0.5, 1.0], \"rms_m\": 0.02, \"saved\": \"2026-11-12 01:45:28\"}";
        const string Marker = "{\"forgotten\": \"2026-11-24 12:46:16\", \"why\": \"SteamVR's room moved\"}";

        static string Write(string dir, string name, string text, DateTime when)
        {
            string path = Path.Combine(dir, name);
            File.WriteAllText(path, text);
            File.SetLastWriteTimeUtc(path, when);
            return path;
        }

        [Test]
        public void ASetAsidePlacementIsNotTakenFromTheOtherComputer()
        {
            string dir = Path.Combine(Path.GetTempPath(), "xre_placement_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);
            try
            {
                var old = new DateTime(2026, 11, 12, 6, 45, 0, DateTimeKind.Utc);
                var now = new DateTime(2026, 11, 24, 17, 46, 0, DateTimeKind.Utc);
                string laptop = Write(dir, "laptop.json", Placement, old);
                string peqcufa = Write(dir, "peqcufa.json", Marker, now);
                var p = HeadsetPlacement.Newest(new[] { peqcufa, laptop });
                Assert.IsNotNull(p);
                Assert.IsTrue(p.SetAside, "the newer marker wins over the older placement");
                Assert.AreEqual("SteamVR's room moved", p.Why);

                File.SetLastWriteTimeUtc(laptop, now.AddMinutes(5));
                p = HeadsetPlacement.Newest(new[] { peqcufa, laptop });
                Assert.IsFalse(p.SetAside);
                Assert.AreEqual(0.02f, p.RmsMetres, 1e-6f);
                Assert.IsNull(HeadsetPlacement.Newest(new[] { Path.Combine(dir, "none.json") }));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void TheMarkerAndItsReasonAreRead()
        {
            var m = HeadsetPlacement.ParseMarker(Marker);
            Assert.IsTrue(m.SetAside);
            Assert.AreEqual("2026-11-24 12:46:16", m.Saved);
            Assert.IsNull(HeadsetPlacement.ParseMarker(Placement), "a placement is not a marker");
            Assert.IsNull(HeadsetPlacement.Parse(Marker), "nor a marker a placement");

            const string carried = "{\"rms_m\": 0.0664, \"wand_hands\": \"as named\", \"offsets\": {\"hmd\": [0.01, -0.05, 0.03], \"left\": [0, 0, 0.07]}, " +
                                    "\"pairs\": 210, \"R\": [[1, 0, 0], [0, 1, 0], [0, 0, 1]], \"t\": [-0.041, -0.815, 2.262], " +
                                    "\"saved\": \"2026-11-24 13:40:00\", \"carried\": \"base2 and base4 turned 1.2 degrees and moved 3 cm\"}";
            var c = HeadsetPlacement.Parse(carried);
            Assert.IsNotNull(c);
            Assert.AreEqual(new Vector3(-0.041f, -0.815f, 2.262f), c.T);
            Assert.AreEqual(0.0664f, c.RmsMetres, 1e-6f);
            Assert.IsNull(HeadsetPlacement.ParseMarker(carried), "a carried placement is not set aside");

            StringAssert.StartsWith("The room moved. The Kinect needs placing again", RoomAligner.PlacingAgainLine("SteamVR's room moved"));
            StringAssert.StartsWith("The Kinect moved. ", RoomAligner.PlacingAgainLine("the Kinect moved"));
            StringAssert.StartsWith("The Kinect or the room moved. ",
                RoomAligner.PlacingAgainLine("it no longer fits (12 cm off): the Kinect or SteamVR's room moved"));
            StringAssert.StartsWith("The Kinect needs placing again", RoomAligner.PlacingAgainLine("placed again from the trainer"));
        }

        [Test]
        public void TheRoomFiltersLineComesThroughViews()
        {
            var v = ViewsMessage.Parse("{\"status\": \"Cameras placed.\", \"vr\": \"x\", \"room\": \"Only people inside SteamVR's boundary are tracked.\", \"phones\": [], \"bodies\": []}");
            Assert.AreEqual("Only people inside SteamVR's boundary are tracked.", v.room);
            Assert.AreEqual("", ViewsMessage.Parse("{\"status\": \"\"}").room, "an older service without it");
            Assert.AreEqual("wearer", ViewsMessage.Parse("{\"follow\": \"wearer\"}").follow);
            Assert.AreEqual("Following the person wearing the headset.", ViewsMessage.FollowLine("wearer"));
            Assert.AreEqual("Following the person on the STAND spot.", ViewsMessage.FollowLine("stand spot"));
            Assert.AreEqual("", ViewsMessage.FollowLine(""), "an older service says nothing");
            Assert.AreEqual("Someone else is near the person on the stand spot. They are placed once only the person wearing them is there.",
                TrainerTablet.HeadsetStep("Headset and wands: someone else is near the person on the stand spot. They are placed once only the person wearing them is there.", true));
        }
    }
}
