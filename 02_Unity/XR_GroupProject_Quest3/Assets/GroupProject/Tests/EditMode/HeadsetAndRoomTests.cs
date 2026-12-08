using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests Quest sound and microphone choice, look to select, recordings ended by holding still
    public class HeadsetAndRoomTests
    {
        static readonly List<string> Outputs = new List<string>
        {
            "Speakers (2- USB Audio Device)", "VIVE Pro (NVIDIA High Definition Audio)", "Speakers (2- Realtek(R) Audio)",
            "Speakers (VIVE Pro Mutimedia Audio)", "LG FULL HD (NVIDIA High Definition Audio)", "Headphones (Oculus Virtual Audio Device)",
            "Headphones (FIFINE 683 Microphone)",
        };

        static readonly List<string> Microphones = new List<string>
        {
            "Microphone (FIFINE 683 Microphone)", "Microphone (5- Logi C270 HD WebCam)", "Microphone Array (2- Realtek(R) Audio)",
            "Microphone Array (Xbox NUI Sensor)", "Microphone (VIVE Pro Mutimedia Audio)", "Headset Microphone (Oculus Virtual Audio Device)",
        };

        [Test]
        public void TheHeadsetsHeadphonesAreNotItsDisplayCable()
        {
            Assert.AreEqual("Headphones (Oculus Virtual Audio Device)", SoundDevices.HeadsetOutput(Outputs), "the Quest's, not the VIVE's still plugged in");
            Assert.IsTrue(SoundDevices.OnGraphicsCard("VIVE Pro (NVIDIA High Definition Audio)"));
            Assert.IsNull(SoundDevices.HeadsetOutput(new[] { "VIVE Pro (NVIDIA High Definition Audio)", "Speakers (VIVE Pro Mutimedia Audio)", "Speakers (2- Realtek(R) Audio)" }),
                "no Quest: no headset output (a VIVE's never counts)");
            Assert.AreEqual("Headphones (Oculus Virtual Audio Device)", HeadsetSound.Choose("", Outputs), "by default, the Quest");
            Assert.IsNull(HeadsetSound.Choose("windows", Outputs), "Windows' default output, as chosen");
            Assert.AreEqual("Speakers (2- Realtek(R) Audio)", HeadsetSound.Choose("Realtek", Outputs), "another output by part of its name");
            Assert.IsNull(HeadsetSound.Choose("", new[] { "Speakers (2- Realtek(R) Audio)" }), "no headset: Windows' default");
            Assert.AreEqual("Oculus Virtual Audio Device", SoundDevices.Short("Headphones (Oculus Virtual Audio Device)"));
            Assert.AreEqual("Said “This is the trainer's voice.” in the trainer's voice, 0.4 s after the press. It plays on Oculus Virtual Audio Device.",
                SystemChecks.Voice(Narrator.KokoroEngine, 0.4f, true, false, 1.5f, "Headphones (Oculus Virtual Audio Device)").Line);
            Assert.AreEqual(SystemChecks.Voice(Narrator.KokoroEngine, 0.4f, true, false, 1.5f).Line, SystemChecks.Voice(Narrator.KokoroEngine, 0.4f, true, false, 1.5f, "").Line);
        }

        [Test]
        public void SpeechHearsWindowsDefaultMicrophone()
        {
            Assert.AreEqual("Headset Microphone (Oculus Virtual Audio Device)", SoundDevices.HeadsetMicrophone(Microphones), "the Quest's, not the VIVE's still plugged in");
            Assert.AreEqual("Voice control: listening on Headset Microphone (Oculus Virtual Audio Device), Windows' default microphone.",
                VoiceCommands.MicrophoneLine("Headset Microphone (Oculus Virtual Audio Device)", Microphones));
            StringAssert.Contains("The headset's microphone, Headset Microphone (Oculus Virtual Audio Device), is not the default",
                VoiceCommands.MicrophoneLine("Microphone (FIFINE 683 Microphone)", Microphones));
            Assert.AreEqual("Headset Microphone (Oculus Virtual Audio Device)", SoundDevices.UnityMicrophone(Microphones, "Headset Microphone (Oculus Virtual Audio Device)"));
            Assert.IsNull(SoundDevices.UnityMicrophone(Microphones, "Microphone (AUDIO 2.0)"));
            var v = SystemChecks.Listen(KeywordListen.Outcome.NoSound, "", "Headset Microphone (Oculus Virtual Audio Device)");
            Assert.AreEqual("No sound", v.Chip);
            StringAssert.StartsWith("No sound came from Oculus Virtual Audio Device, the microphone speech listens to", v.Line);
        }

        [Test]
        public void SoundHandedToTheHeadphonesPlaysThere()
        {
            string headset = SoundDevices.HeadsetOutput(SoundDevices.Names(false));
            if (headset == null) Assert.Ignore("No headset headphones on this computer.");
            const int rate = 48000, channels = 2;
            const float freq = 1000f, amplitude = 0.001f;
            var o = SoundOut.Open(headset, rate, channels, out string why);
            Assert.IsNotNull(o, "the headphones' output opens: " + why);
            try
            {
                float before = SoundDevices.ToneOn(headset, freq, 0.4f);
                Assert.GreaterOrEqual(before, 0f, "its loopback can be listened to");
                bool stop = false;
                long written = 0;
                var feeder = new Thread(() =>
                {
                    var chunk = new float[480 * channels];
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    while (!Volatile.Read(ref stop))
                    {
                        long due = clock.ElapsedMilliseconds * rate / 1000;
                        while (written < due)
                        {
                            for (int f = 0; f < 480; f++)
                            {
                                float s = amplitude * Mathf.Sin(2f * Mathf.PI * freq * (written + f) / rate);
                                chunk[2 * f] = s;
                                chunk[2 * f + 1] = s;
                            }
                            o.Write(chunk, channels);
                            written += 480;
                        }
                        Thread.Sleep(5);
                    }
                }) { IsBackground = true };
                feeder.Start();
                Thread.Sleep(200);
                float during = SoundDevices.ToneOn(headset, freq, 1f);
                Volatile.Write(ref stop, true);
                feeder.Join(500);
                Assert.IsTrue(o.Running, "still running: " + o.Problem);
                Assert.LessOrEqual(o.Queued, SoundOut.MaxQueueSeconds + 0.02f, "never more than a little queued");
                Debug.Log($"[XRE] Sound check: the tone on {headset}: {during:0.000000} (before {before:0.000000}).");
                Assert.Greater(during, amplitude * 0.4f, "the tone plays on the headphones' output");
                Assert.Less(during, amplitude * 2.5f);
                Assert.Less(before, amplitude * 0.2f, "and was not there before");
            }
            finally { o.Dispose(); }
        }

        [Test]
        public void LookSelectOnlyWithBothWandsDown()
        {
            var w = new WandLying();
            Assert.IsTrue(HandsOnlyMode.Down(w), "never tracked: switched off, or no wand");
            for (int i = 0; i < 30; i++) w.Step(i * 0.1, true, new Vector3(0.3f, 1.1f, 0.4f), Quaternion.identity);
            Assert.IsFalse(HandsOnlyMode.Down(w), "in hand");
            for (int i = 30; i < 60; i++) w.Step(i * 0.1, true, new Vector3(0.3f, 0.03f, 0.4f), Quaternion.identity);
            Assert.IsTrue(HandsOnlyMode.Down(w), "lying still on the floor");
            w.Step(6.1, true, new Vector3(0.3f, 0.6f, 0.4f), Quaternion.identity);
            Assert.IsFalse(HandsOnlyMode.Down(w), "picked up");
        }

        [Test]
        public void EveryTeachRecordingEndsByHoldingStill()
        {
            var go = new GameObject("Hands Free Test");
            try
            {
                var hf = go.AddComponent<HandsFreeRecording>();
                Assert.IsFalse(hf.Auto, "neither Hands-free nor hands only");
                Assert.IsTrue(hf.EndsByStillness, "a recording still ends by holding still, wands in hand");
            }
            finally { Object.DestroyImmediate(go); }
        }

        static BoxPlacementView.Grid Room(int cameras = 2)
        {
            var g = new BoxPlacementView.Grid { CellM = 0.15f, X0 = -2f, Y0 = 0.6f, Cols = 27, Rows = 27 };
            g.Cameras = Enumerable.Repeat(cameras, g.Cols * g.Rows).ToArray();
            return g;
        }

        [Test]
        public void ASmallRoomStillGetsFourSpots()
        {
            var boundary = new List<Vector2> { new Vector2(-1.1f, 1.0f), new Vector2(1.1f, 1.0f), new Vector2(1.1f, 3.2f), new Vector2(-1.1f, 3.2f) };
            var stand = new Vector2(0f, 2.1f);
            float foot = new Vector2(0.5f, 0.4f).magnitude / 2f;
            Assert.Less(AlignRules.ChooseSpots(Room(), boundary, stand, foot).Count, AlignRules.SolveFrom, "the spot rules fit fewer than 3 here");
            var plan = AlignRules.PlanSpots(Room(), boundary, stand, foot);
            Assert.AreEqual(4, plan.Spots.Count);
            Assert.AreEqual("", plan.Why);
            Assert.IsTrue(plan.Chest[3] && !plan.Chest[0] && !plan.Chest[1] && !plan.Chest[2], "the fourth held at chest height");
            for (int i = 0; i < plan.Spots.Count; i++)
            {
                Assert.IsTrue(AlignRules.Inside(boundary, plan.Spots[i]));
                Assert.GreaterOrEqual(AlignRules.EdgeDistance(boundary, plan.Spots[i]), foot, "the whole Box inside the boundary");
                Assert.GreaterOrEqual(AlignRules.StandClearance(stand, plan.Spots[i]), foot, "clear of STAND");
                for (int j = 0; j < i; j++) Assert.GreaterOrEqual((plan.Spots[i] - plan.Spots[j]).magnitude, 0.5f - 1e-4f);
            }
            var s = new AlignSession();
            Assert.AreEqual(0, s.Now, "no spot to hold before the plan");
            s.SetPlan(plan);
            Assert.AreEqual(1, s.Now);
            Assert.AreEqual("Hold the Box still at chest height on spot 4.", s.Instruction(4));
            Assert.AreEqual("Put the Box on spot 2, then step back.", s.Instruction(2));
        }

        [Test]
        public void TooFewPlacesSayWhySolveCannotRun()
        {
            var g = Room(1);
            g.Cameras[10 * g.Cols + 5] = 2;
            g.Cameras[10 * g.Cols + 20] = 2;
            var plan = AlignRules.PlanSpots(g, null, null, 0.25f);
            Assert.AreEqual(2, plan.Floor);
            Assert.AreEqual(3, plan.Spots.Count);
            Assert.AreEqual("", plan.Why);
            var s = new AlignSession();
            s.SetPlan(plan);
            Assert.AreEqual(1, s.Over(3));
            Assert.AreEqual("Hold the Box still at chest height over spot 1.", s.Instruction(3));
            Assert.AreEqual("Held at chest height", s.How(3));
            s.Mark(1, 2, 6);
            s.Mark(2, 2, 6);
            s.Mark(3, 3, 9);
            Assert.IsTrue(s.CanSolve);
            Assert.AreEqual("All the spots are done: press Solve.", s.DoneLine);

            g = Room(1);
            g.Cameras[10 * g.Cols + 5] = 2;
            plan = AlignRules.PlanSpots(g, null, null, 0.25f);
            Assert.AreEqual(2, plan.Spots.Count);
            Assert.AreEqual(AlignRules.TooSmallWords, plan.Why);
            s.SetPlan(plan);
            s.Mark(1, 2, 6);
            s.Mark(2, 2, 6);
            Assert.IsFalse(s.CanSolve);
            Assert.AreEqual(AlignRules.TooSmallWords, s.DoneLine);

            plan = AlignRules.PlanSpots(Room(1), null, null, 0.25f);
            Assert.AreEqual(0, plan.Spots.Count);
            Assert.AreEqual(AlignRules.NoSpotsWords, plan.Why);
        }

        [Test]
        public void TheBoxInAPictureWithNoMarkersReadIsNotOutOfView()
        {
            var uv = new float[16];
            for (int k = 0; k < 8; k++)
            {
                uv[2 * k] = 600f + 40f * (k & 1);
                uv[2 * k + 1] = 900f + 30f * ((k >> 1) & 1);
            }
            Assert.IsTrue(AlignRules.InPicture(uv, 1440f, 1920f));
            Assert.IsFalse(AlignRules.InPicture(uv, 500f, 800f), "beyond the picture");
            Assert.AreEqual((AlignRules.NoMarkersWords, UiTone.Caution), AlignRules.TileChip(false, -1f, 0, true, "ready", 0, true));
            Assert.AreEqual(("Not in view", UiTone.Resting), AlignRules.TileChip(false, -1f, 0, true, "ready", 0, false));
        }
    }
}
