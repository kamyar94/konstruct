using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Quest3.Tests
{
    // Tests headset camera start after session focus and retry after the camera is turned off
    public class HeadsetCameraStartTests
    {
        float now;
        bool focused;
        GameObject host;
        QuestCameraFeed feed;

        [SetUp]
        public void SetUp()
        {
            now = 100f;
            focused = false;
            QuestCameraFeed.SimulatedTime = () => now;
            QuestCameraFeed.SimulatedSessionReady = () => focused;
            host = new GameObject("Quest Camera Feed");
            feed = host.AddComponent<QuestCameraFeed>();
        }

        [TearDown]
        public void TearDown()
        {
            QuestCameraFeed.SimulatedTime = null;
            QuestCameraFeed.SimulatedSessionReady = null;
            Object.DestroyImmediate(host);
        }

        // Frames of 0.1 s
        void Frames(int count, bool lease = true)
        {
            for (int i = 0; i < count; i++)
            {
                now += 0.1f;
                if (lease) feed.Want(2f);
                feed.Tick();
            }
        }

        [Test]
        public void TheCameraWaitsForTheHeadsetsSessionAndIsTriedAgainAfterItFails()
        {
            feed.Want(2f);
            feed.Tick();
            Assert.IsNull(feed.CameraAccess, "held before the session is focused: no camera is made yet");
            Assert.AreEqual("starting", feed.State);
            StringAssert.Contains("once the headset", feed.Message);
            Frames(10);
            Assert.IsNull(feed.CameraAccess, "still waiting for the headset");
            Assert.AreEqual(0, host.transform.childCount);

            focused = true;
            Frames(1);
            var first = feed.CameraAccess;
            Assert.IsNotNull(first, "the session is focused: the camera is made");
            Assert.AreEqual("starting", feed.State);
            Frames(10);
            Assert.AreSame(first, feed.CameraAccess, "a camera made in focus is left to start");

            first.enabled = false;
            Frames(1);
            Assert.IsNull(feed.CameraAccess, "the turned-off camera is dropped");
            Assert.AreEqual(0, host.transform.childCount, "and its object is gone");
            Assert.AreEqual("failed", feed.State);
            Assert.AreEqual(1, feed.Failures);
            Frames(25);
            Assert.IsNull(feed.CameraAccess, "not tried again before RetrySeconds");
            Frames(6);
            Assert.IsNotNull(feed.CameraAccess, "tried again after RetrySeconds while the feed is held");
            Assert.AreNotSame(first, feed.CameraAccess);

            feed.CameraAccess.enabled = false;
            Frames(1);
            Assert.IsNull(feed.CameraAccess);
            Assert.AreEqual(2, feed.Failures);
            focused = false;
            Frames(1);
            Assert.IsNull(feed.CameraAccess, "out of focus: no try");
            focused = true;
            Frames(1);
            Assert.IsNotNull(feed.CameraAccess, "focus came back: tried again at once, before RetrySeconds");
        }

        [Test]
        public void WithoutAHeadsetTheTestPatternFeedStillStarts()
        {
            QuestCameraFeed.SimulatedSessionReady = null;     // the real signal
            QuestSession.FocusedOverride = null;
            Assert.IsTrue(QuestCameraFeed.SessionReady(), "no headset at all counts as ready (QuestSession.FocusedNow)");
            feed.Want(2f);
            Assert.IsNotNull(feed.CameraAccess, "so the camera (Meta's test pattern) starts for captures without a headset");
        }

        [Test]
        public void NobodyHoldingItTheCameraStopsAndIsNotTriedAgain()
        {
            focused = true;
            var owner = new object();
            feed.Request(owner);
            Assert.IsNotNull(feed.CameraAccess, "held while the headset is in focus: the camera starts at once");
            feed.CameraAccess.enabled = false;
            feed.Tick();
            Assert.AreEqual("failed", feed.State);
            feed.Release(owner);
            Assert.AreEqual("off", feed.State, "let go: the feed is off");
            Assert.IsNull(feed.CameraAccess);
            Frames(60, lease: false);
            Assert.IsNull(feed.CameraAccess, "nobody holds it: no more tries");
            Assert.AreEqual("off", feed.State);

            feed.Want(2f);
            Frames(1);
            Assert.IsNotNull(feed.CameraAccess, "held again: it starts");
            Frames(25, lease: false);
            Assert.IsNull(feed.CameraAccess, "the lease ran out: the camera stops");
            Assert.AreEqual("off", feed.State);
        }
    }
}
