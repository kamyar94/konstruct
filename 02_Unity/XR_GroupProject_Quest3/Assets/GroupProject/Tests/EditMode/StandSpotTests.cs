using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    public class StandSpotTests
    {
        static readonly Vector3 Target = new Vector3(0f, 0f, 1.9f);
        const float Tolerance = 0.12f;

        static string Say(float x, float z) => StandSpot.Guidance(new Vector3(x, 0.1f, z), Target, Tolerance);

        [Test]
        public void OnTheSpotWithinToleranceOnBothAxes()
        {
            Assert.AreEqual("Good, stay here", Say(0f, 1.9f));
            Assert.AreEqual("Good, stay here", Say(0.1f, 1.8f));
            Assert.AreEqual("Good, stay here", Say(-0.1f, 2.01f));
        }

        [Test]
        public void TooCloseToTheKinectMeansStepBack()
        {
            Assert.AreEqual("Step back 20 cm", Say(0f, 1.7f));
            Assert.AreEqual("Step back 60 cm", Say(0.02f, 1.3f));
        }

        [Test]
        public void TooFarFromTheKinectMeansStepForward()
        {
            Assert.AreEqual("Step forward 15 cm", Say(0f, 2.05f));
            Assert.AreEqual("Step forward 80 cm", Say(0f, 2.7f));
        }

        [Test]
        public void SensorLeftIsThePerformersRight()
        {
            Assert.AreEqual("Step 15 cm to your left", Say(0.15f, 1.9f));
            Assert.AreEqual("Step 15 cm to your right", Say(-0.15f, 1.9f));
        }

        [Test]
        public void TheLargerErrorComesFirst()
        {
            Assert.AreEqual("Step 30 cm to your left", Say(0.3f, 1.7f));
            Assert.AreEqual("Step back 35 cm", Say(0.2f, 1.55f));
            Assert.AreEqual("Step forward 20 cm", Say(-0.2f, 2.1f), "equal errors give the distance first");
        }

        [Test]
        public void DistancesRoundToFiveCentimetresAndNeverBelowFive()
        {
            Assert.AreEqual("Step back 15 cm", Say(0f, 1.76f), "14 cm");
            Assert.AreEqual("Step back 25 cm", Say(0f, 1.64f), "26 cm");
            Assert.AreEqual("Step forward 5 cm", StandSpot.Guidance(new Vector3(0f, 0f, 1.93f), Target, 0.01f));
        }

        [Test]
        public void ASpotOffCentreIsMeasuredFromItself()
        {
            var side = new Vector3(0.2f, 0f, 1.9f);
            Assert.AreEqual("Good, stay here", StandSpot.Guidance(new Vector3(0.25f, 0f, 1.9f), side, Tolerance));
            Assert.AreEqual("Step 40 cm to your right", StandSpot.Guidance(new Vector3(-0.2f, 0f, 1.9f), side, Tolerance));
        }

        [Test]
        public void NoBodyAsksForTheStandMark()
        {
            Assert.AreEqual("Step onto the STAND mark facing the Kinect", StandSpot.Guidance(false, Vector3.zero));
        }

        [Test]
        public void SettingsFallBackToDefaults()
        {
            try
            {
                StandSpot.Parse(null);
                Assert.AreEqual(StandSpot.DefaultDistance, StandSpot.Distance, 1e-4f);
                Assert.AreEqual(2.0f, StandSpot.DefaultDistance, 1e-4f, "the default stand distance");
                Assert.AreEqual(StandSpot.DefaultSide, StandSpot.Side, 1e-4f);
                Assert.AreEqual(0.17f, StandSpot.DefaultSide, 1e-4f);
                Assert.AreEqual(0.12f, StandSpot.Tolerance, 1e-4f);
                StandSpot.Parse("not json");
                Assert.AreEqual(StandSpot.DefaultDistance, StandSpot.Distance, 1e-4f);
                StandSpot.Load(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "no_such_stand_spot.json"));
                Assert.AreEqual(new Vector3(StandSpot.DefaultSide, 0f, StandSpot.DefaultDistance), StandSpot.InKinect);
                StandSpot.Parse("{\"distance_m\": 2.1, \"side_m\": 0.1, \"tolerance_m\": 0.2}");
                Assert.AreEqual(new Vector3(0.1f, 0f, 2.1f), StandSpot.InKinect);
                Assert.AreEqual(0.2f, StandSpot.Tolerance, 1e-4f);
                StandSpot.Parse("{\"distance_m\": -3, \"side_m\": 40, \"tolerance_m\": 0}");
                Assert.AreEqual(StandSpot.DefaultDistance, StandSpot.Distance, 1e-4f, "a bad distance");
                Assert.AreEqual(StandSpot.DefaultSide, StandSpot.Side, 1e-4f, "a bad side");
                Assert.AreEqual(0.12f, StandSpot.Tolerance, 1e-4f, "a bad tolerance");
                StandSpot.Parse("{\"distance_m\": 2.2}");
                Assert.AreEqual(2.2f, StandSpot.Distance, 1e-4f);
                Assert.AreEqual(0.12f, StandSpot.Tolerance, 1e-4f, "a missing value keeps its default");
            }
            finally
            {
                StandSpot.Load(StandSpot.SettingsFile);
            }
        }

        [Test]
        public void StandMarkLiesAheadOfTheSensorAndTowardItsLeft()
        {
            Vector3 p = StandSpot.MarkPosition(new Vector3(1f, 0f, 2f), Vector3.forward, 1.9f, 0.1f);
            Assert.AreEqual(0.9f, p.x, 1e-4f);
            Assert.AreEqual(3.9f, p.z, 1e-4f);
            Vector3 q = StandSpot.MarkPosition(Vector3.zero, Vector3.right, 1.9f, 0f);
            Assert.AreEqual(1.9f, q.x, 1e-4f);
            Assert.AreEqual(0f, q.z, 1e-4f);
        }
    }
}
