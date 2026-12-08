using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // A list of tiles or rows that scrolls along its length
    public sealed class TileList : MonoBehaviour
    {
        public enum Kind { Grid, Strip }

        // Where everything goes, apart from the drawing
        public struct Geometry
        {
            public Kind Kind;
            public int Columns;
            public Vector2 Tile;
            public float Gap;
            // The view's length along the scroll
            public float View;
            // Extra length after the last row
            public float Tail;

            public static Geometry Grid(int columns, Vector2 tile, float gap, float view) =>
                new Geometry { Kind = Kind.Grid, Columns = Mathf.Max(1, columns), Tile = tile, Gap = gap, View = view };

            public static Geometry Strip(Vector2 tile, float gap, float view) =>
                new Geometry { Kind = Kind.Strip, Columns = 1, Tile = tile, Gap = gap, View = view };

            public bool Sideways => Kind == Kind.Strip;
            public float Pitch => (Sideways ? Tile.x : Tile.y) + Gap;
            public int Lines(int count) => count <= 0 ? 0 : Sideways ? count : (count + Columns - 1) / Columns;
            public int LineOf(int i) => Sideways ? i : i / Mathf.Max(1, Columns);
            public float Length(int count)
            {
                int n = Lines(count);
                return n == 0 ? 0f : n * Pitch - Gap + Tail;
            }

            public float MaxOffset(int count) => Mathf.Max(0f, Length(count) - View);

            // An item's top-left corner in the list, from its start
            public Vector2 At(int i) => Sideways ? new Vector2(i * Pitch, 0f)
                : new Vector2(i % Mathf.Max(1, Columns) * (Tile.x + Gap), i / Mathf.Max(1, Columns) * Pitch);

            // The lines any part of which shows at the offset, then extra lines after them
            public void LinesInView(float offset, int count, int extra, out int first, out int last)
            {
                int n = Lines(count);
                first = Mathf.Clamp(Mathf.FloorToInt((offset + 0.5f) / Pitch), 0, Mathf.Max(0, n - 1));
                last = Mathf.Clamp(Mathf.FloorToInt((offset + View - 0.5f) / Pitch), first, Mathf.Max(0, n - 1));
                last = Mathf.Min(n - 1, last + Mathf.Max(0, extra));
                if (n == 0) last = -1;
            }

            // The items in view at the offset, then those of the next extra lines
            public List<int> ItemsInView(float offset, int count, int extra)
            {
                var list = new List<int>();
                LinesInView(offset, count, extra, out int first, out int last);
                int per = Sideways ? 1 : Mathf.Max(1, Columns);
                for (int line = first; line <= last; line++)
                    for (int k = 0; k < per; k++)
                    {
                        int i = line * per + k;
                        if (i < count) list.Add(i);
                    }
                return list;
            }

            public bool Whole(int i, float offset)
            {
                float start = LineOf(i) * Pitch, end = start + (Sideways ? Tile.x : Tile.y);
                return start >= offset - 0.5f && end <= offset + View + 0.5f;
            }

            // Where the list comes to rest
            public float Settle(float offset, int count, int direction)
            {
                float max = MaxOffset(count);
                offset = Mathf.Clamp(offset, 0f, max);
                var stops = new List<float>();
                for (int k = 0; k < Lines(count); k++)
                {
                    float s = k * Pitch;
                    if (s < max - 0.5f) stops.Add(s);
                }
                stops.Add(max);
                float best = stops[0];
                if (direction > 0)
                {
                    best = max;
                    foreach (var s in stops) if (s >= offset - 0.5f) { best = s; break; }
                }
                else if (direction < 0)
                {
                    best = 0f;
                    foreach (var s in stops) if (s <= offset + 0.5f) best = s;
                }
                else
                    foreach (var s in stops) if (Mathf.Abs(s - offset) < Mathf.Abs(best - offset)) best = s;
                return best;
            }

            public float Reveal(int i, float offset, int count)
            {
                float start = LineOf(i) * Pitch, end = start + (Sideways ? Tile.x : Tile.y);
                if (start < offset) offset = start;
                else if (end > offset + View) offset = end - View;
                return Mathf.Clamp(offset, 0f, MaxOffset(count));
            }

            // Tiles of a strip past its start, and past its end, at the offset
            public int Before(float offset) => Mathf.Max(0, Mathf.CeilToInt((offset - 0.5f) / Pitch));

            public int After(float offset, int count) =>
                Mathf.Max(0, Lines(count) - Mathf.FloorToInt((offset + View + 0.5f + Gap) / Pitch));
        }

        public const float Gutter = 14f, EdgeLength = 14f, EndButtonH = 40f;

        Geometry geo;
        int count;
        float gutter = Gutter;
        RectTransform root, view, items, track, thumb, hit, startEdge, endEdge;
        Image thumbImage;
        bool barPointed;
        // The bar's hit area
        public const float BarHit = 24f, BarHover = 4f;
        Button endBack, endOn;
        TMP_Text endBackText, endOnText;
        Scroller scroller;
        float barWidth;
        float goal = float.NaN;
        float restOffset;
        bool barHeld;

        public RectTransform Root => root;
        public RectTransform Items => items;
        public RectTransform Viewport => view;
        public Geometry Shape => geo;
        public int Count => count;
        public bool BarShown => track != null && track.gameObject.activeSelf;
        public Button EndBack => endBack;
        public Button EndOn => endOn;

        public float Offset
        {
            get => items == null ? 0f : geo.Sideways ? -items.anchoredPosition.x : items.anchoredPosition.y;
            set
            {
                float v = Mathf.Clamp(value, 0f, geo.MaxOffset(count));
                items.anchoredPosition = geo.Sideways ? new Vector2(-v, 0f) : new Vector2(0f, v);
            }
        }

        // A list in parent at topLeft, its items showing in viewSize
        public static TileList Build(Transform parent, string name, Vector2 topLeft, Vector2 viewSize, Geometry geometry, float barWidth = 6f,
            float sensitivity = 40f, float gutter = Gutter)
        {
            bool side = geometry.Kind == Kind.Strip;
            var rt = UiKit.Rect(parent, name, topLeft, side ? new Vector2(viewSize.x, viewSize.y + gutter) : new Vector2(viewSize.x + gutter, viewSize.y));
            var list = rt.gameObject.AddComponent<TileList>();
            list.root = rt;
            list.barWidth = barWidth;
            list.gutter = gutter;
            geometry.View = side ? viewSize.x : viewSize.y;
            list.geo = geometry;
            list.view = UiKit.Rect(rt, "View", Vector2.zero, viewSize);
            var hit = list.view.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
            list.view.gameObject.AddComponent<RectMask2D>();
            list.items = UiKit.Rect(list.view, "Items", Vector2.zero, viewSize);
            var s = list.view.gameObject.AddComponent<Scroller>();
            s.Owner = list;
            s.viewport = list.view;
            s.content = list.items;
            s.horizontal = side;
            s.vertical = !side;
            s.movementType = ScrollRect.MovementType.Clamped;
            s.inertia = true;
            s.decelerationRate = 0.12f;
            s.scrollSensitivity = sensitivity;
            list.scroller = s;

            list.startEdge = Edge(list.view, "Start Edge", side, false, viewSize);
            list.endEdge = Edge(list.view, "End Edge", side, true, viewSize);

            Vector2 at = side ? new Vector2(0f, viewSize.y + (gutter - barWidth) / 2f) : new Vector2(viewSize.x + (gutter - barWidth) / 2f, 0f);
            Vector2 size = side ? new Vector2(viewSize.x, barWidth) : new Vector2(barWidth, viewSize.y);
            var trackImage = UiKit.Block(rt, "Bar", at, size, UiKit.Surface2, barWidth / 2f);
            list.track = trackImage.rectTransform;
            list.thumbImage = UiKit.Block(rt, "Thumb", at, size, UiKit.LineStrong, (barWidth + BarHover) / 2f);
            list.thumb = list.thumbImage.rectTransform;
            var hitImage = UiKit.Rect(rt, "Bar Hit", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
            hitImage.color = new Color(0f, 0f, 0f, 0f);
            hitImage.raycastTarget = true;
            list.hit = hitImage.rectTransform;
            list.hit.gameObject.AddComponent<BarDrag>().Owner = list;
            list.PlaceHit(side, viewSize);
            list.track.gameObject.SetActive(false);
            list.thumb.gameObject.SetActive(false);
            list.hit.gameObject.SetActive(false);
            list.Lay();
            return list;
        }

        static Texture2D edgeTexture;

        static RectTransform Edge(RectTransform view, string name, bool side, bool end, Vector2 viewSize)
        {
            if (edgeTexture == null)
            {
                edgeTexture = new Texture2D(16, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "List Edge" };
                for (int x = 0; x < 16; x++)
                {
                    float a = 1f - x / 15f;
                    edgeTexture.SetPixel(x, 0, new Color(1f, 1f, 1f, a * a));
                }
                edgeTexture.Apply();
            }
            var img = UiKit.Rect(view, name, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            img.texture = edgeTexture;
            img.color = new Color(UiKit.Backdrop.r, UiKit.Backdrop.g, UiKit.Backdrop.b, 0.85f);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            PlaceEdge(rt, side, end, viewSize);
            rt.gameObject.SetActive(false);
            return rt;
        }

        static void PlaceEdge(RectTransform rt, bool side, bool end, Vector2 viewSize)
        {
            var img = rt.GetComponent<RawImage>();
            rt.localRotation = Quaternion.identity;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            if (side)
            {
                UiKit.Place(rt, new Vector2(end ? viewSize.x - EdgeLength : 0f, 0f), new Vector2(EdgeLength, viewSize.y));
                img.uvRect = end ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f);
            }
            else
            {
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.sizeDelta = new Vector2(EdgeLength, viewSize.x);
                rt.anchoredPosition = new Vector2(viewSize.x / 2f, end ? -(viewSize.y - EdgeLength / 2f) : -EdgeLength / 2f);
                rt.localRotation = Quaternion.Euler(0f, 0f, end ? 90f : -90f);
            }
        }

        public void Reshape(Vector2 topLeft, Vector2 viewSize, Geometry geometry)
        {
            bool side = geometry.Kind == Kind.Strip;
            UiKit.Place(root, topLeft, side ? new Vector2(viewSize.x, viewSize.y + gutter) : new Vector2(viewSize.x + gutter, viewSize.y));
            geometry.View = side ? viewSize.x : viewSize.y;
            geometry.Tail = geo.Tail;
            geo = geometry;
            view.sizeDelta = viewSize;
            scroller.StopMovement();
            scroller.horizontal = side;
            scroller.vertical = !side;
            items.anchoredPosition = Vector2.zero;
            goal = float.NaN;
            restOffset = 0f;
            PlaceEdge(startEdge, side, false, viewSize);
            PlaceEdge(endEdge, side, true, viewSize);
            Vector2 at = side ? new Vector2(0f, viewSize.y + (gutter - barWidth) / 2f) : new Vector2(viewSize.x + (gutter - barWidth) / 2f, 0f);
            UiKit.Place(track, at, side ? new Vector2(viewSize.x, barWidth) : new Vector2(barWidth, viewSize.y));
            PlaceHit(side, viewSize);
            Lay();
        }

        // The hit area
        void PlaceHit(bool side, Vector2 viewSize)
        {
            float into = Mathf.Max(0f, BarHit - gutter);
            if (side) UiKit.Place(hit, new Vector2(0f, viewSize.y - into), new Vector2(viewSize.x, gutter + into));
            else UiKit.Place(hit, new Vector2(viewSize.x - into, 0f), new Vector2(gutter + into, viewSize.y));
        }

        public void KeepRays()
        {
            view.GetComponent<Image>().raycastTarget = true;
            hit.GetComponent<Image>().raycastTarget = true;
        }

        public void EndButtons(float y, float fontSize = 14f)
        {
            if (endBack != null || !geo.Sideways) return;
            endBack = EndButton("Back", y, fontSize, () => MoveBy(-1), out endBackText);
            endOn = EndButton("On", y, fontSize, () => MoveBy(1), out endOnText);
        }

        Button EndButton(string name, float y, float fontSize, UnityEngine.Events.UnityAction press, out TMP_Text text)
        {
            var b = UiKit.Button(root, "End " + name, "", new Vector2(0f, y - EndButtonH / 2f), new Vector2(56f, EndButtonH), UiVariant.Secondary, press, fontSize, EndButtonH / 2f);
            text = b.GetComponentInChildren<TMP_Text>(true);
            text.margin = new Vector4(10f, 0f, 10f, 0f);
            b.gameObject.SetActive(false);
            return b;
        }

        // Moves a strip by whole tiles, to rest there
        public void MoveBy(int lines)
        {
            float from = float.IsNaN(goal) ? Offset : goal;
            goal = geo.Settle(from + lines * geo.Pitch, count, lines > 0 ? 1 : -1);
            scroller.StopMovement();
        }

        public void Reveal(int i)
        {
            if (i < 0 || i >= count) return;
            goal = geo.Reveal(i, float.IsNaN(goal) ? Offset : goal, count);
            scroller.StopMovement();
        }

        public bool Whole(int i) => geo.Whole(i, Offset);

        // How many items there are, and how much longer than its rows the list is at its end
        public void SetCount(int n, float tail = 0f)
        {
            if (n == count && Mathf.Approximately(tail, geo.Tail)) return;
            count = Mathf.Max(0, n);
            geo.Tail = Mathf.Max(0f, tail);
            Lay();
        }

        // An item's top-left corner in Items
        public Vector2 At(int i) => geo.At(i);

        public List<int> InView(int extra = 1) => geo.ItemsInView(Offset, count, extra);

        void Lay()
        {
            float len = geo.Length(count);
            var vs = view.sizeDelta;
            items.sizeDelta = geo.Sideways ? new Vector2(Mathf.Max(vs.x, len), vs.y) : new Vector2(vs.x, Mathf.Max(vs.y, len));
            Offset = Offset;
            Refresh();
        }

        void LateUpdate()
        {
            if (scroller == null) return;
            float now = Time.unscaledTime, dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);
            if (!float.IsNaN(goal))
            {
                float o = Offset;
                float next = Mathf.Abs(goal - o) < 0.5f ? goal : Mathf.Lerp(o, goal, 1f - Mathf.Exp(-dt * 16f));
                Offset = next;
                scroller.velocity = Vector2.zero;
                if (next == goal || Mathf.Approximately(Offset, goal))
                {
                    restOffset = Offset;
                    goal = float.NaN;
                }
            }
            else if (!scroller.Dragging && !barHeld && now - scroller.LastInput > 0.15f && scroller.velocity.magnitude < 60f)
            {
                float o = Offset, moved = o - restOffset;
                int dir = Mathf.Abs(moved) < 4f ? 0 : moved > 0f ? 1 : -1;
                float to = geo.Settle(o, count, dir);
                if (Mathf.Abs(to - o) > 0.25f) goal = to;
                else restOffset = o;
            }
            Refresh();
        }

        void Refresh()
        {
            float max = geo.MaxOffset(count), o = Offset;
            bool more = max > 0.5f;
            if (track.gameObject.activeSelf != more) track.gameObject.SetActive(more);
            if (thumb.gameObject.activeSelf != more) thumb.gameObject.SetActive(more);
            if (hit.gameObject.activeSelf != more) hit.gameObject.SetActive(more);
            if (more)
            {
                float len = geo.Length(count), trackLen = geo.View;
                float thumbLen = Mathf.Max(24f, trackLen * geo.View / Mathf.Max(1f, len));
                float at = (trackLen - thumbLen) * (o / max);
                float w = barWidth + (barPointed || barHeld ? BarHover : 0f), side = (barWidth - w) / 2f;
                var t0 = track.anchoredPosition;
                if (geo.Sideways) UiKit.Place(thumb, new Vector2(t0.x + at, -t0.y + side), new Vector2(thumbLen, w));
                else UiKit.Place(thumb, new Vector2(t0.x + side, -t0.y + at), new Vector2(w, thumbLen));
                var c = barHeld ? UiKit.Accent : UiKit.LineStrong;
                if (thumbImage.color != c) thumbImage.color = c;
            }
            bool showStart = o > 0.5f, showEnd = o < max - 0.5f;
            if (startEdge.gameObject.activeSelf != showStart) startEdge.gameObject.SetActive(showStart);
            if (endEdge.gameObject.activeSelf != showEnd) endEdge.gameObject.SetActive(showEnd);
            if (endBack != null)
            {
                SetEnd(endBack, endBackText, geo.Before(o), false);
                SetEnd(endOn, endOnText, geo.After(o, count), true);
            }
        }

        void SetEnd(Button b, TMP_Text t, int n, bool on)
        {
            bool show = n > 0;
            if (b.gameObject.activeSelf != show) b.gameObject.SetActive(show);
            if (!show) return;
            string s = on ? n + "  ›" : "‹  " + n;
            if (t.text != s)
            {
                t.text = s;
                float w = Mathf.Max(EndButtonH, Mathf.Ceil(UiKit.TextWidth(s, t.fontSize, true)) + 24f);
                var rt = (RectTransform)b.transform;
                rt.sizeDelta = new Vector2(w, EndButtonH);
                rt.anchoredPosition = new Vector2(on ? view.sizeDelta.x - 8f - w : 8f, rt.anchoredPosition.y);
            }
        }

        // The bar under a press or a drag
        void BarTo(PointerEventData e)
        {
            var cam = e.pressEventCamera != null ? e.pressEventCamera : e.enterEventCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(track, e.position, cam, out var p)) return;
            float along = geo.Sideways ? p.x : -p.y;
            float max = geo.MaxOffset(count), len = geo.Length(count);
            float thumbLen = Mathf.Max(24f, geo.View * geo.View / Mathf.Max(1f, len));
            float room = Mathf.Max(1f, geo.View - thumbLen);
            goal = float.NaN;
            Offset = Mathf.Clamp01((along - thumbLen / 2f) / room) * max;
            scroller.StopMovement();
        }

        sealed class BarDrag : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IBeginDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
        {
            public TileList Owner;
            public void OnPointerEnter(PointerEventData e) => Owner.barPointed = true;
            public void OnPointerExit(PointerEventData e) => Owner.barPointed = false;
            public void OnPointerDown(PointerEventData e) { Owner.barHeld = true; Owner.BarTo(e); }
            public void OnPointerUp(PointerEventData e) { Owner.barHeld = false; Owner.scroller.Touched(); }
            public void OnBeginDrag(PointerEventData e) { Owner.barHeld = true; }
            public void OnDrag(PointerEventData e) => Owner.BarTo(e);
            public void OnEndDrag(PointerEventData e) { Owner.barHeld = false; Owner.scroller.Touched(); }
        }

        sealed class Scroller : ScrollRect
        {
            public TileList Owner;
            public float LastInput { get; private set; } = float.NegativeInfinity;
            public bool Dragging { get; private set; }

            public void Touched() => LastInput = Time.unscaledTime;

            public override void OnScroll(PointerEventData data)
            {
                if (Owner != null) Owner.goal = float.NaN;
                LastInput = Time.unscaledTime;
                if (horizontal && !vertical)
                {
                    var d = data.scrollDelta;
                    data.scrollDelta = new Vector2(0f, Mathf.Abs(d.y) >= Mathf.Abs(d.x) ? -d.y : d.x);
                    base.OnScroll(data);
                    data.scrollDelta = d;
                    return;
                }
                base.OnScroll(data);
            }

            public override void OnBeginDrag(PointerEventData e)
            {
                if (Owner != null) Owner.goal = float.NaN;
                Dragging = true;
                LastInput = Time.unscaledTime;
                base.OnBeginDrag(e);
            }

            public override void OnDrag(PointerEventData e)
            {
                LastInput = Time.unscaledTime;
                base.OnDrag(e);
            }

            public override void OnEndDrag(PointerEventData e)
            {
                Dragging = false;
                LastInput = Time.unscaledTime;
                base.OnEndDrag(e);
            }
        }
    }
}
