using UnityEngine;
using UnityEngine.InputSystem;

namespace XRE.GroupProject
{
    // One wand's state in tracking space as the desktop scene reads it
    public struct WandState
    {
        public bool Tracked;
        public Pose Aim;            // the OpenXR aim pose
        public float Trigger;       // 0..1
        public bool TriggerHeld;
        public bool Grip;
        public Vector2 Pad;         // -1..1
        public bool PadTouched;
        public bool PadClicked;
        public bool Menu;

        public Ray Ray => new Ray(Aim.position, Aim.rotation * Vector3.forward);
        public Vector3 Tip => Aim.position + Aim.rotation * TvScreen.ViveRingTip;
    }

    // Reads the two VIVE wands through OpenXR layouts: aim pose, trigger, grip, trackpad, menu button
    public sealed class WandPointing
    {
        public static readonly WandState?[] Simulated = new WandState?[2];

        readonly InputAction[] position = new InputAction[2], rotation = new InputAction[2], devicePosition = new InputAction[2],
            deviceRotation = new InputAction[2], tracked = new InputAction[2], trigger = new InputAction[2], triggerButton = new InputAction[2],
            grip = new InputAction[2], pad = new InputAction[2], padTouch = new InputAction[2], padClick = new InputAction[2], menu = new InputAction[2];

        public readonly WandState[] State = new WandState[2];

        public WandPointing()
        {
            for (int i = 0; i < 2; i++)
            {
                string h = i == 0 ? "{LeftHand}" : "{RightHand}";
                position[i] = Make($"<XRController>{h}/pointerPosition", "Vector3");
                rotation[i] = Make($"<XRController>{h}/pointerRotation", "Quaternion");
                devicePosition[i] = Make($"<XRController>{h}/devicePosition", "Vector3");
                deviceRotation[i] = Make($"<XRController>{h}/deviceRotation", "Quaternion");
                tracked[i] = Make($"<XRController>{h}/isTracked", "Button");
                trigger[i] = Make($"<XRController>{h}/{{Trigger}}", "Axis");
                triggerButton[i] = Make($"<XRController>{h}/{{TriggerButton}}", "Button");
                grip[i] = Make($"<XRController>{h}/{{GripButton}}", "Button");
                pad[i] = Make($"<XRController>{h}/{{Primary2DAxis}}", "Vector2");
                padTouch[i] = Make($"<XRController>{h}/{{Primary2DAxisTouch}}", "Button");
                padClick[i] = Make($"<XRController>{h}/{{Primary2DAxisClick}}", "Button");
                menu[i] = Make($"<XRController>{h}/{{MenuButton}}", "Button");
            }
        }

        static InputAction Make(string binding, string type)
        {
            var a = new InputAction(type: InputActionType.PassThrough, binding: binding, expectedControlType: type);
            a.Enable();
            return a;
        }

        public void Dispose()
        {
            foreach (var set in new[] { position, rotation, devicePosition, deviceRotation, tracked, trigger, triggerButton, grip, pad, padTouch, padClick, menu })
                foreach (var a in set) a?.Dispose();
        }

        static bool Bound(InputAction a) => a != null && a.controls.Count > 0;

        public void Read()
        {
            for (int i = 0; i < 2; i++)
            {
                if (Simulated[i].HasValue)
                {
                    State[i] = Simulated[i].Value;
                    continue;
                }
                var s = new WandState();
                bool aim = Bound(position[i]) && Bound(rotation[i]);
                bool device = Bound(devicePosition[i]) && Bound(deviceRotation[i]);
                s.Tracked = (aim || device) && (!Bound(tracked[i]) || tracked[i].IsPressed());
                if (aim) s.Aim = new Pose(position[i].ReadValue<Vector3>(), rotation[i].ReadValue<Quaternion>());
                else if (device) s.Aim = new Pose(devicePosition[i].ReadValue<Vector3>(), deviceRotation[i].ReadValue<Quaternion>());
                Quaternion q = s.Aim.rotation;
                if (q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w < 0.5f) { s.Aim.rotation = Quaternion.identity; s.Tracked = false; }
                s.Trigger = Bound(trigger[i]) ? Mathf.Clamp01(trigger[i].ReadValue<float>()) : 0f;
                s.TriggerHeld = Bound(triggerButton[i]) ? triggerButton[i].IsPressed() : s.Trigger > 0.7f;
                s.Grip = Bound(grip[i]) && grip[i].IsPressed();
                s.Pad = Bound(pad[i]) ? pad[i].ReadValue<Vector2>() : Vector2.zero;
                s.PadTouched = Bound(padTouch[i]) && padTouch[i].IsPressed();
                s.PadClicked = Bound(padClick[i]) && padClick[i].IsPressed();
                s.Menu = Bound(menu[i]) && menu[i].IsPressed();
                State[i] = s;
            }
        }

        public bool AnyTracked => State[0].Tracked || State[1].Tracked;
    }
}
