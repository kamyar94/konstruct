using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace XRE.GroupProject.Quest3.Tests
{
    // The training panel's thumbstick
    public class PanelThumbstickTests
    {
        [Test]
        public void EachSticksUpAndDownScrollsTheListItsOwnRayIsOn()
        {
            var left = new GameObject("Left Controller");
            var right = new GameObject("Right Controller");
            var host = new GameObject("Rig");
            try
            {
                var leftRay = new GameObject("Near-Far Interactor").AddComponent<NearFarInteractor>();
                leftRay.transform.SetParent(left.transform, false);
                var rightRay = new GameObject("Ray Interactor").AddComponent<XRRayInteractor>();
                rightRay.transform.SetParent(right.transform, false);
                var teleport = new GameObject("Teleport Interactor").AddComponent<XRRayInteractor>();
                teleport.transform.SetParent(right.transform, false);
                var pointer = host.AddComponent<QuestPanelPointer>();
                pointer.Setup(left.transform, right.transform);
                pointer.FindRays();
                Assert.AreEqual(XRInputValueReader.InputSourceMode.ManualValue, leftRay.uiScrollInput.inputSourceMode, "the near-far ray's scroll comes from the stick");
                Assert.AreEqual(XRInputValueReader.InputSourceMode.ManualValue, rightRay.uiScrollInput.inputSourceMode, "the plain ray's too");

                pointer.Scroll(new Vector2(0.1f, 0.9f), new Vector2(0.4f, -0.15f));
                Assert.That(leftRay.uiScrollInput.manualValue.y, Is.EqualTo(0.875f).Within(1e-4f), "the left stick pushed up scrolls the left ray's list up");
                Assert.AreEqual(0f, leftRay.uiScrollInput.manualValue.x, "up and down only");
                Assert.AreEqual(Vector2.zero, rightRay.uiScrollInput.manualValue, "a thumb resting on the right stick does not scroll");

                pointer.Scroll(Vector2.zero, new Vector2(0f, -1f));
                Assert.AreEqual(Vector2.zero, leftRay.uiScrollInput.manualValue, "let go: the left list stops");
                Assert.That(rightRay.uiScrollInput.manualValue.y, Is.EqualTo(-1f).Within(1e-4f), "the right stick pulled down scrolls the right ray's list down");
                Assert.AreEqual(Vector2.zero, teleport.uiScrollInput.manualValue, "the teleport ray is left alone");
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(left);
                Object.DestroyImmediate(right);
            }
        }

        [Test]
        public void TheStickScrollsOnlyPastItsDeadZone()
        {
            Assert.AreEqual(0f, QuestPanelPointer.StickScroll(0f));
            Assert.AreEqual(0f, QuestPanelPointer.StickScroll(0.2f), "the dead zone's edge");
            Assert.AreEqual(0f, QuestPanelPointer.StickScroll(-0.19f));
            Assert.That(QuestPanelPointer.StickScroll(0.6f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(QuestPanelPointer.StickScroll(-0.6f), Is.EqualTo(-0.5f).Within(1e-5f));
            Assert.AreEqual(1f, QuestPanelPointer.StickScroll(1f), "full at the stick's end");
            Assert.AreEqual(-1f, QuestPanelPointer.StickScroll(-1f));
        }
    }
}
