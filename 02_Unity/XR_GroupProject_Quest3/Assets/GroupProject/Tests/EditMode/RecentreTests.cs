using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Recentre turns the training layer to the person
    public class RecentreTests
    {
        static readonly Vector3 Stand = new Vector3(1.2f, 0f, -0.4f);
        static readonly Vector3 Ahead = new Vector3(0f, 0f, 1f);

        static (Transform origin, Transform head, Transform real) Rig(Vector3 at, float yaw, Vector3 headLocal, float headYaw, float headPitch)
        {
            var origin = new GameObject("Origin").transform;
            origin.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var offset = new GameObject("Camera Offset").transform;
            offset.SetParent(origin, false);
            var head = new GameObject("Head").transform;
            head.SetParent(offset, false);
            head.localPosition = headLocal;
            head.localRotation = Quaternion.Euler(headPitch, headYaw, 0f);
            var real = new GameObject("Kinect Twin").transform;
            real.SetParent(offset, false);
            real.localPosition = new Vector3(1.7f, 1.42f, 0.12f);
            real.localRotation = Quaternion.Euler(16f, -95f, 0f);
            return (origin, head, real);
        }

        static void Recentre(Transform origin, Transform head)
        {
            var to = RoomAligner.RecentredOrigin(new Pose(origin.position, origin.rotation), head.position, head.forward, Stand, Ahead);
            origin.SetPositionAndRotation(to.position, to.rotation);
        }

        [Test]
        public void TheStandMarkEndsUnderTheHeadAndTheTrainingAhead([Values(0f, 37f, 90f, 180f, -123f)] float facing)
        {
            var (origin, head, _) = Rig(new Vector3(-3f, 0f, 2f), 25f, new Vector3(0.4f, 1.62f, -0.7f), facing, 20f);
            try
            {
                float height = head.position.y;
                Recentre(origin, head);
                Assert.Less(Vector2.Distance(new Vector2(head.position.x, head.position.z), new Vector2(Stand.x, Stand.z)), 1e-4f, "the STAND mark under the head");
                Assert.AreEqual(height, head.position.y, 1e-4f, "the head's height kept");
                Vector3 f = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
                Assert.Less(Vector3.Angle(f, Ahead), 0.01f, "the training straight ahead of the facing");
                Assert.AreEqual(20f, Vector3.Angle(head.forward, f), 0.01f, "only turned about the vertical: the head still looks 20 degrees down");
                Assert.AreEqual(0f, Vector3.Angle(origin.up, Vector3.up), 1e-3f, "the origin stays upright");
            }
            finally { Object.DestroyImmediate(origin.gameObject); }
        }

        [Test]
        public void TheRealLayerKeepsItsPlaceAroundThePerson()
        {
            var (origin, head, real) = Rig(new Vector3(0.5f, 0f, -1f), -60f, new Vector3(-0.3f, 1.7f, 0.2f), 140f, 0f);
            try
            {
                Vector3 seen = head.InverseTransformPoint(real.position);
                Quaternion turned = Quaternion.Inverse(head.rotation) * real.rotation;
                Vector3 local = real.localPosition;
                Recentre(origin, head);
                Assert.Less((head.InverseTransformPoint(real.position) - seen).magnitude, 1e-4f, "where the head sees it");
                Assert.Less(Quaternion.Angle(Quaternion.Inverse(head.rotation) * real.rotation, turned), 0.01f, "turned as the head sees it");
                Assert.AreEqual(local, real.localPosition, "its tracking-space pose untouched");
            }
            finally { Object.DestroyImmediate(origin.gameObject); }
        }

        [Test]
        public void RecentringAgainOnTheSpotChangesNothing()
        {
            var (origin, head, _) = Rig(new Vector3(2f, 0f, 3f), 10f, new Vector3(0f, 1.6f, 0f), -30f, 5f);
            try
            {
                Recentre(origin, head);
                var once = new Pose(origin.position, origin.rotation);
                Recentre(origin, head);
                Assert.Less((origin.position - once.position).magnitude, 1e-4f);
                Assert.Less(Quaternion.Angle(origin.rotation, once.rotation), 0.01f);
            }
            finally { Object.DestroyImmediate(origin.gameObject); }
        }

        [Test]
        public void TheTrainingLiesTowardTheMiddleOfTheTwoFigures()
        {
            Vector3 ahead = RoomAligner.TrainingAhead(Vector3.zero, Vector3.forward, new Vector3(-0.70f, 0f, 3.20f), new Vector3(0.55f, 1f, 3.20f));
            Assert.AreEqual(0f, ahead.y, 1e-6f, "along the floor");
            Assert.AreEqual(-0.075f / 3.2f, ahead.x / ahead.z, 1e-4f, "toward the middle of the two figures");
            Assert.AreEqual(Vector3.right, RoomAligner.TrainingAhead(Vector3.zero, Vector3.right, null, null), "the STAND mark's facing without the figures");
            Assert.AreEqual(Vector3.back, RoomAligner.TrainingAhead(Vector3.zero, Vector3.back, Vector3.zero, Vector3.zero), "or with both on the mark");
        }
    }
}
