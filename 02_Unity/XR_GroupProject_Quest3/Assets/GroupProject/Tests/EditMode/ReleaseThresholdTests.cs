using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Letting go of a virtual object in a step
    public class ReleaseThresholdTests
    {
        string folder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "xre_release_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(folder);
        }

        [TearDown]
        public void TearDown()
        {
            try { Directory.Delete(folder, true); } catch (IOException) { }
        }

        [Test]
        public void ANewObjectLetsGoAtTheDefaults()
        {
            var spec = new ObjectSpec();
            Assert.AreEqual(0.20f, spec.release_share, 1e-6f);
            Assert.AreEqual(0.4f, spec.release_seconds, 1e-6f);
            Assert.AreEqual(0.20f, spec.ReleaseShare, 1e-6f);
            Assert.AreEqual(0.4f, spec.ReleaseSeconds, 1e-6f);
        }

        [Test]
        public void MissingValuesReadAsTheDefaults()
        {
            var spec = JsonUtility.FromJson<ObjectSpec>("{\"id\":\"box_1\",\"name\":\"Box\",\"kind\":\"box\",\"size\":[0.4,0.3,0.3]}");
            Assert.AreEqual(0.20f, spec.ReleaseShare, 1e-6f);
            Assert.AreEqual(0.4f, spec.ReleaseSeconds, 1e-6f);
            var zero = JsonUtility.FromJson<ObjectSpec>("{\"id\":\"box_1\",\"release_share\":0,\"release_seconds\":-1}");
            Assert.AreEqual(0.20f, zero.ReleaseShare, 1e-6f, "unusable: the default");
            Assert.AreEqual(0.4f, zero.ReleaseSeconds, 1e-6f);
        }

        [Test]
        public void TheValuesAppliedStayInTheirRanges()
        {
            var spec = new ObjectSpec { release_share = 0.5f, release_seconds = 2f };
            Assert.AreEqual(0.30f, spec.ReleaseShare, 1e-6f);
            Assert.AreEqual(0.5f, spec.ReleaseSeconds, 1e-6f);
            spec.release_share = 0.05f;
            spec.release_seconds = 0.1f;
            Assert.AreEqual(0.10f, spec.ReleaseShare, 1e-6f);
            Assert.AreEqual(0.3f, spec.ReleaseSeconds, 1e-6f);
        }

        [Test]
        public void EachObjectOfAStepKeepsItsOwnInTheTutorialsFile()
        {
            var step = new StepObjects();
            step.Objects.Add(new ObjectSpec { id = "box_v", name = "Box", release_share = 0.10f, release_seconds = 0.3f });
            step.Objects.Add(new ObjectSpec { id = "box_w", name = "Crate" });
            step.Frames.Add(new ObjectTrackFrame { t = 0f, id = "box_v", state = 1 });
            TutorialObjectsFile.Save(folder, new Dictionary<int, StepObjects> { [0] = step });
            StringAssert.Contains("release_share", File.ReadAllText(TutorialObjectsFile.PathOf(folder)));
            var back = TutorialObjectsFile.Load(folder)[0].Objects;
            Assert.AreEqual(0.10f, back[0].ReleaseShare, 1e-6f);
            Assert.AreEqual(0.3f, back[0].ReleaseSeconds, 1e-6f);
            Assert.AreEqual(0.20f, back[1].ReleaseShare, 1e-6f, "the other keeps the defaults");
            Assert.AreEqual(0.4f, back[1].ReleaseSeconds, 1e-6f);
            var copy = back[0].Copy();
            Assert.AreEqual(0.10f, copy.release_share, 1e-6f, "a copy keeps them");
        }
    }
}
