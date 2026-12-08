using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // One menu shown on two displays
    public sealed partial class MainMenu
    {
        public const int PictureWidth = 1920, PictureHeight = 1200;
        public static float PictureScale = 1f;
        public const int LaptopPointer = 9;   // the headset's pointers are 0 to 5

        Camera mirrorCam;
        RenderTexture mirror;
        Canvas screenCanvas;
        RawImage screenImage;
        GraphicRaycaster menuRaycaster;

        // The menu as drawn this frame
        public static RenderTexture Picture => Active != null ? Active.mirror : null;

        // Whether the headset shows the menu
        public static bool HeadsetWanted => Active != null && Active.mirror != null && Active.Visible;

        public bool Mirroring => mirror != null;

        void TickMirror()
        {
            if (Quest == Mirroring) return;
            if (Quest) StartMirror();
            else StopMirror();
        }

        void StartMirror()
        {
            if (pictureCam != null) EndPicture();
            mirror = new RenderTexture(Mathf.RoundToInt(PictureWidth * PictureScale), Mathf.RoundToInt(PictureHeight * PictureScale), 24, RenderTextureFormat.ARGB32)
                { name = "Main Menu Picture", antiAliasing = 1 };
            mirror.Create();
            mirrorCam = new GameObject("Main Menu Camera").AddComponent<Camera>();
            mirrorCam.transform.position = new Vector3(0f, -6000f, 0f);
            mirrorCam.clearFlags = CameraClearFlags.SolidColor;
            mirrorCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            mirrorCam.cullingMask = 1 << 5;
            mirrorCam.orthographic = true;
            mirrorCam.depth = -100f;
            mirrorCam.targetTexture = mirror;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = mirrorCam;
            canvas.planeDistance = 1f;
            scaler.FitNow();
            menuRaycaster = canvas.GetComponent<GraphicRaycaster>();
            if (menuRaycaster != null) menuRaycaster.enabled = false;
            var go = new GameObject("Main Menu Screen", typeof(RectTransform));
            go.layer = 5;
            screenCanvas = go.AddComponent<Canvas>();
            screenCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            screenCanvas.sortingOrder = 200;
            go.AddComponent<GraphicRaycaster>();
            var image = new GameObject("Picture", typeof(RectTransform)).GetComponent<RectTransform>();
            image.SetParent(go.transform, false);
            image.anchorMin = Vector2.zero;
            image.anchorMax = Vector2.one;
            image.offsetMin = image.offsetMax = Vector2.zero;
            var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = (float)PictureWidth / PictureHeight;
            screenImage = image.gameObject.AddComponent<RawImage>();
            screenImage.texture = mirror;
            image.gameObject.AddComponent<MenuScreenInput>();
            Debug.Log("[XRE] Main menu: drawn once for the laptop and the headset.");
        }

        void StopMirror()
        {
            MenuPointers.Clear();
            if (screenCanvas != null) Destroy(screenCanvas.gameObject);
            screenCanvas = null;
            if (menuRaycaster != null) menuRaycaster.enabled = true;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
            scaler.FitNow();
            if (mirrorCam != null)
            {
                mirrorCam.targetTexture = null;
                Destroy(mirrorCam.gameObject);
            }
            if (mirror != null) mirror.Release();
            mirror = null;
            mirrorCam = null;
        }

        // A pointer on the menu's picture
        public static bool PointAt(int pointer, Vector2 uv, bool pressed, float scroll = 0f)
        {
            var menu = Active;
            if (menu == null || menu.mirror == null || menu.menuRaycaster == null) return false;
            return MenuPointers.Point(menu.menuRaycaster, new Vector2(menu.mirror.width, menu.mirror.height), pointer, uv, pressed, scroll);
        }

        // True when a part of the menu that takes presses is under uv
        public static bool ControlAt(Vector2 uv)
        {
            var menu = Active;
            if (menu == null || menu.mirror == null || menu.menuRaycaster == null) return false;
            return MenuPointers.ControlAt(menu.menuRaycaster, new Vector2(menu.mirror.width, menu.mirror.height), uv);
        }
    }

    // The pointers on the menu's picture, as Unity's input module drives the mouse
    public static class MenuPointers
    {
        sealed class State
        {
            public PointerEventData Data;
            public bool Pressed;
        }

        static readonly Dictionary<int, State> states = new Dictionary<int, State>();
        static readonly List<RaycastResult> hits = new List<RaycastResult>();

        public static void Clear()
        {
            states.Clear();
            foreach (var o in outlines.Values) if (o.outline != null) Object.Destroy(o.outline.gameObject);
            outlines.Clear();
        }

        static PointerEventData probe;

        // The raycast part of Point alone
        public static bool ControlAt(GraphicRaycaster raycaster, Vector2 size, Vector2 uv)
        {
            var es = EventSystem.current;
            if (es == null || raycaster == null) return false;
            if (float.IsNaN(uv.x) || float.IsNaN(uv.y) || float.IsInfinity(uv.x) || float.IsInfinity(uv.y) || uv.x < 0f || uv.x > 1f || uv.y < 0f || uv.y > 1f) return false;
            if (probe == null || probe.currentInputModule != es.currentInputModule) probe = new PointerEventData(es) { pointerId = -2000 };
            probe.position = new Vector2(uv.x * size.x, uv.y * size.y);
            hits.Clear();
            raycaster.Raycast(probe, hits);
            if (hits.Count == 0) return false;
            hits.Sort((a, b) => b.depth.CompareTo(a.depth));
            var hit = hits[0].gameObject;
            hits.Clear();
            return hit != null && (ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) != null || ExecuteEvents.GetEventHandler<IDragHandler>(hit) != null
                || ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit) != null);
        }

        public static bool Point(GraphicRaycaster raycaster, Vector2 size, int pointer, Vector2 uv, bool pressed, float scroll)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            if (!states.TryGetValue(pointer, out var st)) states[pointer] = st = new State { Data = new PointerEventData(es) { pointerId = -1000 - pointer } };
            var ped = st.Data;
            bool on = !float.IsNaN(uv.x) && !float.IsNaN(uv.y) && !float.IsInfinity(uv.x) && !float.IsInfinity(uv.y)
                && uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
            GameObject hit = null;
            var current = new RaycastResult();
            if (on)
            {
                var position = new Vector2(uv.x * size.x, uv.y * size.y);
                ped.delta = position - ped.position;
                ped.position = position;
                hits.Clear();
                raycaster.Raycast(ped, hits);
                hits.Sort((a, b) => b.depth.CompareTo(a.depth));
                if (hits.Count > 0)
                {
                    current = hits[0];
                    hit = current.gameObject;
                }
            }
            else ped.delta = Vector2.zero;
            ped.pointerCurrentRaycast = current;
            if (!st.Pressed) EnterAndExit(ped, hit);
            if (pointer != MainMenu.LaptopPointer) Outline(pointer, on ? (st.Pressed ? ped.pointerPress : hit) : null);
            if (hit != null && ped.delta.sqrMagnitude > 0f) ExecuteEvents.ExecuteHierarchy(hit, ped, ExecuteEvents.pointerMoveHandler);
            if (pressed && !st.Pressed && on) Press(es, ped, hit, current);
            else if (pressed && st.Pressed) Drag(es, ped);
            else if (!pressed && st.Pressed) Release(ped, hit);
            if (scroll != 0f && hit != null)
            {
                ped.scrollDelta = new Vector2(0f, scroll);
                ExecuteEvents.ExecuteHierarchy(hit, ped, ExecuteEvents.scrollHandler);
                ped.scrollDelta = Vector2.zero;
            }
            st.Pressed = pressed && (st.Pressed || on);
            if (!st.Pressed && !on) EnterAndExit(ped, null);
            return hit != null && (ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) != null || ExecuteEvents.GetEventHandler<IDragHandler>(hit) != null
                || ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit) != null);
        }

        static void Press(EventSystem es, PointerEventData ped, GameObject hit, RaycastResult current)
        {
            ped.eligibleForClick = true;
            ped.delta = Vector2.zero;
            ped.dragging = false;
            ped.useDragThreshold = true;
            ped.pressPosition = ped.position;
            ped.pointerPressRaycast = current;
            ped.button = PointerEventData.InputButton.Left;
            var selected = es.currentSelectedGameObject;
            bool keep = KeepsFocus(selected != null && selected.GetComponent<TMPro.TMP_InputField>() != null, ped.pointerId != -1000 - MainMenu.LaptopPointer);
            if (hit == null)
            {
                if (!keep) es.SetSelectedGameObject(null, ped);
                return;
            }
            var select = ExecuteEvents.GetEventHandler<ISelectHandler>(hit);
            if (select != selected && !(keep && select == null)) es.SetSelectedGameObject(null, ped);
            var down = ExecuteEvents.ExecuteHierarchy(hit, ped, ExecuteEvents.pointerDownHandler);
            var click = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
            ped.pointerPress = down != null ? down : click;
            ped.rawPointerPress = hit;
            ped.pointerClick = click;
            ped.clickTime = Time.unscaledTime;
            ped.pointerDrag = ExecuteEvents.GetEventHandler<IDragHandler>(hit);
            if (ped.pointerDrag != null) ExecuteEvents.Execute(ped.pointerDrag, ped, ExecuteEvents.initializePotentialDrag);
        }

        public static bool KeepsFocus(bool typing, bool headsetPointer) => typing && headsetPointer;

        static void Drag(EventSystem es, PointerEventData ped)
        {
            if (ped.pointerDrag == null) return;
            if (!ped.dragging && (ped.pressPosition - ped.position).sqrMagnitude >= es.pixelDragThreshold * es.pixelDragThreshold)
            {
                ExecuteEvents.Execute(ped.pointerDrag, ped, ExecuteEvents.beginDragHandler);
                ped.dragging = true;
            }
            if (!ped.dragging) return;
            if (ped.pointerPress != null && ped.pointerPress != ped.pointerDrag)
            {
                ExecuteEvents.Execute(ped.pointerPress, ped, ExecuteEvents.pointerUpHandler);
                ped.eligibleForClick = false;
                ped.pointerPress = null;
                ped.rawPointerPress = null;
            }
            ExecuteEvents.Execute(ped.pointerDrag, ped, ExecuteEvents.dragHandler);
        }

        static void Release(PointerEventData ped, GameObject hit)
        {
            if (ped.pointerPress != null) ExecuteEvents.Execute(ped.pointerPress, ped, ExecuteEvents.pointerUpHandler);
            var click = hit != null ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) : null;
            if (ped.eligibleForClick && click != null && click == ped.pointerClick) ExecuteEvents.Execute(click, ped, ExecuteEvents.pointerClickHandler);
            if (ped.pointerDrag != null && ped.dragging)
            {
                if (hit != null) ExecuteEvents.ExecuteHierarchy(hit, ped, ExecuteEvents.dropHandler);
                ExecuteEvents.Execute(ped.pointerDrag, ped, ExecuteEvents.endDragHandler);
            }
            ped.eligibleForClick = false;
            ped.pointerPress = null;
            ped.rawPointerPress = null;
            ped.pointerClick = null;
            ped.dragging = false;
            ped.pointerDrag = null;
            EnterAndExit(ped, hit);
        }

        public const float OutlineWidth = 2f, OutlineAlpha = 0.6f;
        static readonly Dictionary<int, (GameObject target, UiShapes outline)> outlines = new Dictionary<int, (GameObject, UiShapes)>();

        public static GameObject OutlinedBy(int pointer) => outlines.TryGetValue(pointer, out var o) && o.outline != null && o.outline.gameObject.activeSelf ? o.target : null;

        // The control a hit belongs to, and whether it needs the outline
        public static GameObject NeedsOutline(GameObject hit)
        {
            if (hit == null) return null;
            var control = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) ?? ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit);
            if (control == null || control.GetComponent<UiSkin>() != null || control.GetComponent<TMPro.TMP_InputField>() != null) return null;
            return control;
        }

        static void Outline(int pointer, GameObject hit)
        {
            var target = NeedsOutline(hit);
            outlines.TryGetValue(pointer, out var o);
            if (target == null)
            {
                if (o.outline != null && o.outline.gameObject.activeSelf) o.outline.gameObject.SetActive(false);
                return;
            }
            if (o.outline == null)
            {
                var go = new GameObject("Pointer Outline " + pointer, typeof(RectTransform));
                go.layer = 5;
                o.outline = go.AddComponent<UiShapes>();
                o.outline.raycastTarget = false;
                o.outline.Feather = 0.5f;
            }
            if (o.target != target || !o.outline.gameObject.activeSelf)
            {
                var rt = (RectTransform)o.outline.transform;
                rt.SetParent(target.transform, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(-OutlineWidth, -OutlineWidth);
                rt.offsetMax = new Vector2(OutlineWidth, OutlineWidth);
                rt.SetAsLastSibling();
                o.outline.gameObject.SetActive(true);
                var size = ((RectTransform)target.transform).rect.size + 2f * OutlineWidth * Vector2.one;
                var g = o.outline;
                g.Clear();
                var c = UiKit.Accent;
                c.a = OutlineAlpha;
                var pts = new List<Vector2> { new Vector2(1f, 1f), new Vector2(size.x - 1f, 1f), new Vector2(size.x - 1f, size.y - 1f), new Vector2(1f, size.y - 1f), new Vector2(1f, 1f) };
                g.Polyline(pts, OutlineWidth, c);
                g.Commit();
                o.target = target;
            }
            outlines[pointer] = o;
        }

        static void EnterAndExit(PointerEventData ped, GameObject target)
        {
            if (ped.pointerEnter == target) return;
            Transform common = null;
            if (ped.pointerEnter != null && target != null)
                for (var t = target.transform; t != null && common == null; t = t.parent)
                    if (ped.pointerEnter.transform == t || ped.pointerEnter.transform.IsChildOf(t)) common = t;
            if (ped.pointerEnter != null)
                for (var t = ped.pointerEnter.transform; t != null && t != common; t = t.parent)
                {
                    ExecuteEvents.Execute(t.gameObject, ped, ExecuteEvents.pointerExitHandler);
                    ped.hovered.Remove(t.gameObject);
                }
            ped.pointerEnter = target;
            if (target != null)
                for (var t = target.transform; t != null && t != common; t = t.parent)
                {
                    ExecuteEvents.Execute(t.gameObject, ped, ExecuteEvents.pointerEnterHandler);
                    ped.hovered.Add(t.gameObject);
                }
        }
    }

    // The laptop's mouse on the menu's picture
    [DisallowMultipleComponent]
    public sealed class MenuScreenInput : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler, IPointerDownHandler,
        IPointerUpHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        bool down;

        Vector2 Uv(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, null, out var local)) return new Vector2(float.NaN, float.NaN);
            var r = rt.rect;
            return new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
        }

        void Send(PointerEventData e, float scroll = 0f) => MainMenu.PointAt(MainMenu.LaptopPointer, Uv(e), down, scroll);

        public void OnPointerEnter(PointerEventData e) => Send(e);
        public void OnPointerMove(PointerEventData e) => Send(e);

        public void OnPointerExit(PointerEventData e)
        {
            if (!down) MainMenu.PointAt(MainMenu.LaptopPointer, new Vector2(float.NaN, float.NaN), false);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            down = true;
            Send(e);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            down = false;
            Send(e);
        }

        public void OnBeginDrag(PointerEventData e) => Send(e);
        public void OnDrag(PointerEventData e) => Send(e);
        public void OnEndDrag(PointerEventData e) => Send(e);
        public void OnScroll(PointerEventData e) => Send(e, e.scrollDelta.y);
    }
}
