using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The object's model on the tablet
    public sealed class ObjectModelView : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        static readonly Vector3 Stage = new Vector3(0f, -2000f, 0f);
        const float ClickPixels = 8f;

        RawImage image;
        RenderTexture target;
        Camera cam;
        Transform stage;
        ObjectView model;
        ObjectSpec spec;
        float yaw = 215f, pitch = 25f, dragged;

        // A spot clicked on the model
        public event Action<Vector3, Vector3> Clicked;
        public ObjectView Model => model;

        public static ObjectModelView Create(RectTransform parent, string name, Vector2 at, Vector2 size)
        {
            var frame = UiKit.Block(parent, name + " Frame", at, size, UiKit.Inset, UiKit.RadiusCard);
            var rt = UiKit.Rect(frame.transform, name, new Vector2(6f, 6f), size - new Vector2(12f, 12f));
            var img = rt.gameObject.AddComponent<RawImage>();
            img.raycastTarget = true;
            var v = rt.gameObject.AddComponent<ObjectModelView>();
            v.image = img;
            int w = Mathf.RoundToInt(size.x), h = Mathf.RoundToInt(size.y);
            v.target = new RenderTexture(w, h, 24) { name = "Object Model", antiAliasing = 4 };
            img.texture = v.target;
            v.stage = new GameObject("Object Model Stage").transform;
            v.stage.position = Stage;
            v.cam = new GameObject("Object Model Camera").AddComponent<Camera>();
            v.cam.transform.SetParent(v.stage, false);
            v.cam.targetTexture = v.target;
            v.cam.clearFlags = CameraClearFlags.SolidColor;
            v.cam.backgroundColor = UiKit.Inset;
            v.cam.fieldOfView = 30f;
            v.cam.nearClipPlane = 0.05f;
            v.cam.farClipPlane = 20f;
            v.cam.stereoTargetEye = StereoTargetEyeMask.None;
            v.cam.enabled = false;
            return v;
        }

        void OnDestroy()
        {
            if (stage != null) Destroy(stage.gameObject);
            if (target != null) target.Release();
        }

        // The object to show
        public void Show(ObjectSpec s)
        {
            spec = s;
            if (s == null)
            {
                if (model != null) Destroy(model.gameObject);
                model = null;
                return;
            }
            if (model == null) model = ObjectView.Create(stage, s, "Object Model");
            else model.Build(s);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.SetLook(ObjectView.Look.Solid);
        }

        void LateUpdate()
        {
            bool on = image != null && image.isActiveAndEnabled && model != null;
            if (cam.enabled != on) cam.enabled = on;
            if (!on) return;
            Vector3 size = spec.Size;
            float radius = Mathf.Max(0.2f, size.magnitude * 0.5f);
            Vector3 centre = stage.position + Vector3.up * size.y / 2f;
            float d = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.1f;
            var turn = Quaternion.Euler(pitch, yaw, 0f);
            cam.transform.position = centre - turn * Vector3.forward * d;
            cam.transform.rotation = turn;
        }

        public void OnPointerDown(PointerEventData e) => dragged = 0f;

        public void OnDrag(PointerEventData e)
        {
            dragged += e.delta.magnitude;
            yaw += e.delta.x * 0.4f;
            pitch = Mathf.Clamp(pitch - e.delta.y * 0.3f, -10f, 80f);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (dragged > ClickPixels || model == null) return;
            if (!Local(e, out var local)) return;
            var r = ((RectTransform)transform).rect;
            var uv = Rect.PointToNormalized(r, local);
            var ray = cam.ViewportPointToRay(new Vector3(uv.x, uv.y, 0f));
            if (ObjectPointer.Hit(model, ray, out var point, out var normal)) Clicked?.Invoke(point, normal);
        }

        // The pressed spot in the picture's own rectangle
        bool Local(PointerEventData e, out Vector2 local)
        {
            var rt = (RectTransform)transform;
            var hit = e.pointerCurrentRaycast;
            if (hit.isValid && hit.worldPosition != Vector3.zero)
            {
                local = rt.InverseTransformPoint(hit.worldPosition);
                return true;
            }
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out local);
        }
    }
}
