using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace XRE.GroupProject
{
    // Pointing at a physical object, and touching it
    public sealed class ObjectPointer : IDisposable
    {
        readonly WandPointing wands = new WandPointing();
        readonly bool[] wasHeld = new bool[2];

        // This frame
        public bool HasRay { get; private set; }
        public Ray Ray { get; private set; }
        public bool Pressed { get; private set; }
        public bool HasTip { get; private set; }
        public Vector3 Tip { get; private set; }
        public int Wand { get; private set; } = -1;
        public bool Touching => HasTip;

        public void Dispose() => wands.Dispose();

        public void Update(Transform trackingSpace)
        {
            HasRay = Pressed = HasTip = false;
            Wand = -1;
            if (PcInput.Active)
            {
                foreach (var p in PcInput.Pointers)
                    if (p.Visible && p.PressedInScene)
                    {
                        Ray = p.Ray;
                        HasRay = Pressed = true;
                        return;
                    }
                var last = PcInput.Last;
                if (last != null && last.Visible && !last.OverUi)
                {
                    Ray = last.Ray;
                    HasRay = true;
                }
                return;
            }
            if (DesktopView.HeadsetRunning)
            {
                wands.Read();
                for (int i = 1; i >= 0; i--)
                {
                    var s = wands.State[i];
                    bool held = s.Tracked && s.TriggerHeld;
                    bool down = held && !wasHeld[i];
                    wasHeld[i] = held;
                    if (!s.Tracked) continue;
                    Ray r = s.Ray;
                    Vector3 tip = s.Tip;
                    if (trackingSpace != null)
                    {
                        r = new Ray(trackingSpace.TransformPoint(r.origin), trackingSpace.TransformDirection(r.direction));
                        tip = trackingSpace.TransformPoint(tip);
                    }
                    if (!HasRay || down)
                    {
                        Ray = r;
                        Tip = tip;
                        Wand = i;
                        HasRay = HasTip = true;
                    }
                    if (down) Pressed = true;
                }
                return;
            }
            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null) return;
            Vector2 at = mouse.position.ReadValue();
            if (!cam.pixelRect.Contains(at)) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            Ray = cam.ScreenPointToRay(at);
            HasRay = true;
            Pressed = mouse.leftButton.wasPressedThisFrame;
        }

        public static bool Hit(ObjectView view, Ray ray, out Vector3 point, out Vector3 normal)
        {
            point = normal = Vector3.zero;
            if (view == null || view.Collider == null || !view.Collider.Raycast(ray, out var hit, 20f)) return false;
            point = view.transform.InverseTransformPoint(hit.point);
            normal = view.transform.InverseTransformDirection(hit.normal).normalized;
            return true;
        }
    }

    // Where the markers really sit on the object, from the trainer's touches
    public static class MarkerTouch
    {
        public const float MaxShift = 0.15f;
        public const float Outlier = 0.01f;

        public static int Apply(ObjectSpec spec, System.Collections.Generic.IDictionary<int, Vector3> touches, TrackedObjectState tracked, out float rms, out string refused)
        {
            rms = -1f;
            refused = "";
            var from = new System.Collections.Generic.List<Vector3>();
            var to = new System.Collections.Generic.List<Vector3>();
            foreach (var m in spec.markers)
                if (touches.TryGetValue(m.id, out var p))
                {
                    from.Add(m.Center);
                    to.Add(KinectCalibration.ToUnity(p));
                }
            Quaternion rot;
            Vector3 pos;
            if (from.Count >= 3 && RigidFit.Solve(from, to, out rot, out pos, out float fitRms))
            {
                while (from.Count >= 4)
                {
                    int worst = -1;
                    float worstErr = Outlier;
                    for (int i = 0; i < from.Count; i++)
                    {
                        float e = (rot * from[i] + pos - to[i]).magnitude;
                        if (e > worstErr) { worstErr = e; worst = i; }
                    }
                    if (worst < 0) break;
                    from.RemoveAt(worst);
                    to.RemoveAt(worst);
                    if (!RigidFit.Solve(from, to, out rot, out pos, out fitRms)) break;
                }
                rms = fitRms;
            }
            else if (tracked != null && tracked.Shown)
            {
                rot = tracked.Rotation;
                pos = KinectCalibration.ToUnity(tracked.Position);
            }
            else return 0;
            var inv = Quaternion.Inverse(rot);
            int moved = 0;
            foreach (var m in spec.markers)
            {
                if (!touches.TryGetValue(m.id, out var p)) continue;
                Vector3 local = inv * (KinectCalibration.ToUnity(p) - pos);
                Vector3 n = m.Normal.normalized;
                Vector3 onFace = local - n * Vector3.Dot(local - m.Center, n);
                if ((onFace - m.Center).magnitude > MaxShift)
                {
                    refused = $"Code {m.id}";
                    continue;
                }
                m.Center = onFace;
                m.touched = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                moved++;
            }
            return moved;
        }

        // A spot clicked on the model
        public static bool Place(ObjectMarker m, Vector3 local)
        {
            Vector3 n = m.Normal.normalized;
            Vector3 onFace = local - n * Vector3.Dot(local - m.Center, n);
            if ((onFace - m.Center).magnitude > MaxShift) return false;
            m.Center = onFace;
            m.touched = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            return true;
        }
    }
}
