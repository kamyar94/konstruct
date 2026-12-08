using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // The real box in VR
    public class RealBoxTests
    {
        string memoryPath;

        [SetUp]
        public void SetUp()
        {
            memoryPath = Path.Combine(Path.GetTempPath(), "xre_realbox_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".json");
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

        static ObjectSpec Box(string id = "box_1", string kind = "box") =>
            new ObjectSpec { id = id, name = "Box", kind = kind, Size = new Vector3(0.225f, 0.18f, 0.295f), matched = true };

        static TrackedObjectState State(string state, float age = 0f) =>
            new TrackedObjectState { id = "box_1", state = state, age_s = age, p = new[] { 0.49f, -0.52f, 3.12f } };

        [Test]
        public void RealObjectsStandOnTheKinectTwinsPlacement()
        {
            Assert.IsNull(TrainingObjects.PlacementFrom(null, out bool now), "never placed: no placement, nothing guessed");
            Assert.IsFalse(now);

            var cal = new KinectCalibration { rotation = Quaternion.Euler(16f, -95f, 0f), translation = new Vector3(1.70f, 1.42f, 0.12f) };
            Assert.AreSame(cal, TrainingObjects.PlacementFrom(cal, out now), "the current calibration itself");
            Assert.IsTrue(now);

            KinectTwin.Decide(cal, out Pose placed);
            TwinMemory.Remember(KinectTwin.MemoryName, placed);
            TwinMemory.Flush(true);
            TwinMemory.Reset();
            var last = TrainingObjects.PlacementFrom(null, out now);
            Assert.IsNotNull(last);
            Assert.IsFalse(now, "only the last placement: shown greyed");
            var k = new Vector3(0.49f, -0.52f, 3.12f);
            Assert.Less((last.ToTracking(k) - cal.ToTracking(k)).magnitude, 1e-4f);

            TwinMemory.SetupOverride = "another room setup";
            TwinMemory.Reset();
            Assert.IsNull(TrainingObjects.PlacementFrom(null, out _));
        }

        [Test]
        public void RealObjectShowsWhereverTheServiceSeesIt()
        {
            Assert.IsTrue(TrainingObjects.ShowReal(State("tracked"), true, true, out var look));
            Assert.AreEqual(ObjectView.Look.Solid, look);
            Assert.IsTrue(TrainingObjects.ShowReal(State("held", 0.4f), true, true, out look));
            Assert.AreEqual(ObjectView.Look.Held, look);
            Assert.IsTrue(TrainingObjects.ShowReal(State("lost", 30f), true, true, out look), "just lost: at its last place, greyed");
            Assert.AreEqual(ObjectView.Look.Lost, look);
            Assert.IsFalse(TrainingObjects.ShowReal(State("lost", TrainingObjects.LostShownSeconds + 1f), true, true, out _), "lost long ago");
            Assert.IsFalse(TrainingObjects.ShowReal(State("unseen", -1f), true, true, out _));
            Assert.IsFalse(TrainingObjects.ShowReal(State("tracked"), false, false, out _), "no placement: not shown");
            Assert.IsTrue(TrainingObjects.ShowReal(State("tracked"), true, false, out look));
            Assert.AreEqual(ObjectView.Look.Lost, look, "only the last placement: greyed");
            Assert.IsFalse(TrainingObjects.ShowReal(null, true, true, out _));
        }

        [Test]
        public void TrackedRealBoxStandsInForTheVirtualBox()
        {
            var box = Box();
            var crate = Box("crate_1", "crate");
            var states = new Dictionary<string, TrackedObjectState>();
            TrackedObjectState Find(string id) => states.TryGetValue(id, out var s) ? s : null;
            var real = new List<ObjectSpec> { crate, box };

            Assert.IsNull(TrainingObjects.ChooseStandIn(real, Find, true, false, null), "nothing seen");
            states["crate_1"] = new TrackedObjectState { id = "crate_1", state = "tracked" };
            Assert.IsNull(TrainingObjects.ChooseStandIn(real, Find, true, false, null), "only a box stands in for the box");
            states["box_1"] = State("tracked");
            Assert.AreSame(box, TrainingObjects.ChooseStandIn(real, Find, true, false, null));
            Assert.IsNull(TrainingObjects.ChooseStandIn(real, Find, false, false, null), "not placed: the person could not see it in VR");
            Assert.IsNull(TrainingObjects.ChooseStandIn(real, Find, true, true, null), "never out of the wands' grips");
            Assert.AreSame(box, TrainingObjects.ChooseStandIn(real, Find, true, true, box), "one already standing in stays");
            states["box_1"] = State("held", 0.5f);
            Assert.AreSame(box, TrainingObjects.ChooseStandIn(real, Find, true, false, box), "held for a moment by the service");
            states["box_1"] = State("lost", 3f);
            Assert.IsNull(TrainingObjects.ChooseStandIn(real, Find, true, false, box), "out of sight");

            var second = Box("box_2");
            real = new List<ObjectSpec> { second, box };
            states["box_2"] = new TrackedObjectState { id = "box_2", state = "tracked" };
            states["box_1"] = State("tracked");
            Assert.AreSame(box, TrainingObjects.ChooseStandIn(real, Find, true, false, box));
            Assert.AreSame(second, TrainingObjects.ChooseStandIn(real, Find, true, false, null));
        }

        [Test]
        public void WatchingAlwaysIsTheDefault()
        {
            var s = JsonUtility.FromJson<ObjectMarkerSettings>("{\"service\": \"http://127.0.0.1:8480\"}");
            Assert.IsTrue(s.watch_always, "the real box shows wherever it is, also when no step holds it");
        }
    }
}
