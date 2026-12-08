using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace XRE.GroupProject.Tests
{
    // The learner's live body
    public class LiveBodySourceTests
    {
        // The stand-in service's script
        const double End = 18.0;
        static string BodyAt(double t)
        {
            if (t < 0.5) return "";
            if (t < 8.0) return (t - 0.5) % 2.1 < 1.5 ? "combined_vr" : "kinect";
            if (t < 10.5) return "kinect";
            if (t < 12.5) return "combined_vr";
            if (t < 16.0) return null;
            return "combined_vr";
        }

        const ulong FusedId = 1, KinectId = 7;
        const string CamerasWords = "Body from the cameras and headset", KinectBodyWords = "Body from the Kinect";

        [UnityTest]
        public IEnumerator TheServicesBodyIsHeldAndTheKinectOnlyWhenItIsDown()
        {
            var clock = Stopwatch.StartNew();
            var service = new StandInHttp(path =>
            {
                if (!path.StartsWith("/body")) return StandInHttp.Reply.NotFound;
                string body = BodyAt(clock.Elapsed.TotalSeconds);
                return body == null ? StandInHttp.Reply.NotFound : StandInHttp.Reply.Json(Message(body));
            }, "Stand-in camera skeleton service");
            var kinect = new StandInKinect();
            var live = new LiveBodySource(new BodySourceSettings { live = "fused", url = $"http://127.0.0.1:{service.Port}/body", order = "combined_vr,combined,kinect" }, kinect);
            var sample = new BodySample();
            var shownChanges = new List<(double at, string body)>();
            var directSpans = new List<(double from, double to)>();
            var frameSources = new List<(double at, ulong id)>();
            var statuses = new List<string>();
            string shown = "";
            double lastBodyAt = 0.5, longestWithoutBody = 0.0;
            bool direct = false;
            double directFrom = 0;
            try
            {
                while (clock.Elapsed.TotalSeconds < End)
                {
                    double t = clock.Elapsed.TotalSeconds;
                    bool got = live.Poll(sample, Time.realtimeSinceStartupAsDouble) && sample.HasBody;
                    if (t >= 0.8)
                    {
                        if (got)
                        {
                            longestWithoutBody = Math.Max(longestWithoutBody, t - lastBodyAt);
                            lastBodyAt = t;
                            if (frameSources.Count == 0 || frameSources[frameSources.Count - 1].id != sample.BodyId) frameSources.Add((t, sample.BodyId));
                        }
                        if (live.ShownBody != shown && live.ShownBody.Length > 0) shownChanges.Add((t, live.ShownBody));
                        if (statuses.Count == 0 || statuses[statuses.Count - 1] != live.Status) statuses.Add(live.Status);
                    }
                    if (live.ShownBody.Length > 0) shown = live.ShownBody;
                    if (!live.UsingFused != direct)
                    {
                        direct = !live.UsingFused;
                        if (direct) directFrom = t;
                        else if (t > 0.8) directSpans.Add((directFrom, t));
                    }
                    yield return null;
                }
            }
            finally
            {
                live.Dispose();
                service.Dispose();
            }

            string told = string.Join(", ", shownChanges.ConvertAll(c => $"{c.body} at {c.at:0.00} s")) + "; direct Kinect: " +
                          string.Join(", ", directSpans.ConvertAll(d => $"{d.from:0.00} to {d.to:0.00} s"));
            Assert.Greater(service.Answers, 100, "the stand-in service was read about 30 times a second");
            Assert.AreEqual(2, live.Switches, "two switches between the service's bodies: " + told);
            Assert.AreEqual("kinect", shownChanges[0].body, told);
            Assert.That(shownChanges[0].at, Is.InRange(9.4, 9.9), "the Kinect's body HoldSeconds after the last of the other: " + told);
            Assert.AreEqual("combined_vr", shownChanges[1].body, told);
            Assert.That(shownChanges[1].at, Is.InRange(10.9, 11.4), "the better body back after UpSeconds: " + told);
            Assert.AreEqual(1, directSpans.Count, "the direct Kinect once: " + told);
            Assert.That(directSpans[0].from, Is.InRange(14.2, 14.9), "2 s after the service's last answer: " + told);
            Assert.That(directSpans[0].to, Is.InRange(16.0, 17.3), "back to the service once it answers: " + told);
            CollectionAssert.AreEqual(new[] { FusedId, KinectId, FusedId }, frameSources.ConvertAll(f => f.id),
                "the figure's frames: the service's, the Kinect's while it was down, the service's again");
            Assert.Less(longestWithoutBody, 1.0, "never a second without a body (the figure would blink out)");
            CollectionAssert.AreEqual(new[] { CamerasWords, KinectBodyWords, CamerasWords, StandInKinect.Words, CamerasWords }, statuses,
                "the status line changes only with the body shown");
        }

        // The Kinect seeing the person all along, 30 frames a second
        sealed class StandInKinect : IBodySource
        {
            public const string Words = "Kinect streaming";
            double lastAt = double.NegativeInfinity;
            public int Frames;
            public bool IsSynthetic => false;
            public string Status => Words;
            public float FramesPerSecond => 30f;

            public bool Poll(BodySample sample, double now)
            {
                if (now - lastAt < 1.0 / 30.0) return false;
                lastAt = now;
                for (int k = 0; k < KJ.Count; k++)
                {
                    sample.Positions[k] = new Vector3(0f, 0.2f + 0.05f * k, 2.2f);
                    sample.States[k] = 2;
                }
                sample.HasAhead = false;
                sample.BodyId = KinectId;
                sample.HasBody = true;
                Frames++;
                return true;
            }

            public void Dispose() { }
        }

        // The camera skeleton service's /body answer
        static string Message(string body)
        {
            if (body.Length == 0) return "{\"name\":\"\",\"age\":0,\"p\":[],\"q\":[],\"floor\":[],\"status\":\"Nobody in view of the cameras\"}";
            var sb = new StringBuilder("{\"name\":\"").Append(body).Append("\",\"age\":0.04,\"p\":[");
            for (int k = 0; k < KJ.Count; k++)
            {
                if (k > 0) sb.Append(',');
                sb.Append((0.01f * k).ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
                  .Append((0.2f + 0.05f * k).ToString("0.###", CultureInfo.InvariantCulture)).Append(",2.2");
            }
            sb.Append("],\"q\":[");
            for (int k = 0; k < KJ.Count; k++) sb.Append(k > 0 ? ",2" : "2");
            sb.Append("],\"floor\":[0,1,0,0.9],\"status\":\"").Append(body == "kinect" ? KinectBodyWords : CamerasWords).Append("\"}");
            return sb.ToString();
        }
    }
}
