using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace XRE.GroupProject
{
    // The bar above a panel
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class PanelHandle : MonoBehaviour
    {
        Transform face;
        XRGrabInteractable grab;

        public bool Held => grab != null && grab.isSelected;
        // Let go
        public event System.Action Released;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            grab.selectExited.AddListener(_ => LetGo());
            var canvas = GetComponentInChildren<Canvas>(true);
            face = canvas != null ? canvas.transform : null;
        }

        // Let go
        public void LetGo()
        {
            FaceViewer();
            Released?.Invoke();
        }

        public void FaceViewer()
        {
            var cam = Camera.main;
            if (cam == null) return;
            transform.rotation = FacingNow(cam.transform.position, cam.transform.forward);
        }

        public Quaternion FacingNow(Vector3 eye, Vector3 eyeForward) => FacingFrom(transform.position, eye, eyeForward);

        // The same with the bar at another place
        public Quaternion FacingFrom(Vector3 at, Vector3 eye, Vector3 eyeForward) =>
            Facing(at, transform.rotation, face != null ? face.localPosition : Vector3.zero, face != null ? face.localRotation : Quaternion.identity, eye, eyeForward);

        // The bar's rotation that turns a face toward the eye
        public static Quaternion Facing(Vector3 barAt, Quaternion barTurn, Vector3 faceAt, Quaternion faceTurn, Vector3 eye, Vector3 eyeForward)
        {
            Vector3 v = barAt - eye, a = Quaternion.Inverse(faceTurn) * faceAt;
            float vv = v.magnitude, disc = a.z * a.z - a.sqrMagnitude + vv * vv;
            Vector3 naive = barAt + barTurn * faceAt - eye;
            if (vv < 1e-4f || disc < 0f || naive.sqrMagnitude < 1e-8f) return LookAt(naive, eyeForward) * Quaternion.Inverse(faceTurn);
            float lambda = a.z + Mathf.Sqrt(disc);
            var u = new Vector3(-a.x, -a.y, lambda - a.z);
            Vector3 vd = v / vv;
            float r = Mathf.Sqrt(u.y * u.y + u.z * u.z), phi = Mathf.Atan2(u.z, u.y);
            float spread = Mathf.Acos(Mathf.Clamp(u.magnitude * vd.y / Mathf.Max(r, 1e-6f), -1f, 1f));
            float pitch0 = Mathf.Asin(Mathf.Clamp(naive.normalized.y, -1f, 1f)), theta = float.NaN;
            foreach (float candidate in new[] { phi + spread, phi - spread })
            {
                float th = Mathf.DeltaAngle(0f, candidate * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                if (Mathf.Abs(th) > Mathf.PI / 2f + 1e-5f) continue;
                if (float.IsNaN(theta) || Mathf.Abs(th - pitch0) < Mathf.Abs(theta - pitch0)) theta = th;
            }
            if (float.IsNaN(theta)) return LookAt(naive, eyeForward) * Quaternion.Inverse(faceTurn);
            float ahead = -u.y * Mathf.Sin(theta) + u.z * Mathf.Cos(theta);
            float yaw = Mathf.Atan2(vd.x, vd.z) - Mathf.Atan2(u.x, ahead);
            var f = new Vector3(Mathf.Cos(theta) * Mathf.Sin(yaw), Mathf.Sin(theta), Mathf.Cos(theta) * Mathf.Cos(yaw));
            return LookAt(f, eyeForward) * Quaternion.Inverse(faceTurn);
        }

        // A face looking along d with no roll
        static Quaternion LookAt(Vector3 d, Vector3 eyeForward)
        {
            if (d.sqrMagnitude < 1e-8f) return Quaternion.identity;
            d.Normalize();
            Vector3 up = Vector3.up;
            if (Mathf.Abs(d.y) > 0.98f)
            {
                up = new Vector3(eyeForward.x, 0f, eyeForward.z);
                if (up.sqrMagnitude < 1e-6f) up = Vector3.forward;
            }
            return Quaternion.LookRotation(d, up.normalized);
        }
    }
}
