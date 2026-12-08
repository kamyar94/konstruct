using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The index above a camera list
    public sealed class CameraIndex
    {
        public enum Look { InView, OutOfView, NotConnected }

        public struct Pill
        {
            public string Name, State;
            public UiTone Dot;
            public Look Look;
            public bool New;
        }

        sealed class PillView
        {
            public RectTransform Root;
            public Image Outer, Fill;
            public UiShapes Dash, Dot;
            public TMP_Text Name;
            public RectTransform Badge;
            public Button Button;
            public int Index;
        }

        const float Pad = 12f, DotSize = 7f, DotGap = 6f, Between = 8f;

        readonly RectTransform root, overlay;
        readonly float width, height, font;
        readonly List<PillView> views = new List<PillView>();
        readonly List<Pill> pills = new List<Pill>();
        PillView morePill;
        RectTransform dropdown, blocker;
        TileList dropList;
        readonly List<RectTransform> dropRows = new List<RectTransform>();
        int shownCount;
        string shape = "";

        public System.Action<int> Pressed;
        public RectTransform Root => root;
        // The pills as last set, in the list's order
        public IReadOnlyList<Pill> Pills => pills;
        // How many pills show on the line
        public int ShownCount => shownCount;
        public bool MoreShown => morePill != null && morePill.Root.gameObject.activeSelf;
        public bool DropdownOpen => dropdown != null && dropdown.gameObject.activeSelf;
        public bool MoreNew { get; private set; }
        public bool MoreInView { get; private set; }

        // The list of the rest, opened or closed
        public void ShowMore(bool open)
        {
            if (open == DropdownOpen) return;
            Toggle();
        }

        // An index in parent at topLeft, width wide and height high, its names at fontSize
        public CameraIndex(Transform parent, string name, Vector2 topLeft, float width, float height, float fontSize, RectTransform overlay)
        {
            root = UiKit.Rect(parent, name, topLeft, new Vector2(width, height));
            this.width = width;
            this.height = height;
            font = fontSize;
            this.overlay = overlay;
        }

        // The pills, in the list's order
        public void Set(IList<Pill> list)
        {
            var sig = new System.Text.StringBuilder();
            foreach (var p in list) sig.Append(p.Name).Append((int)p.Look).Append((int)p.Dot).Append(p.New).Append(p.State).Append('|');
            string s = sig.ToString();
            if (s == shape) return;
            shape = s;
            pills.Clear();
            pills.AddRange(list);
            Lay();
            if (DropdownOpen) FillDropdown();
        }

        public static float PillWidth(string name, bool isNew, float fontSize, float height) =>
            Pad + DotSize + DotGap + Mathf.Ceil(UiKit.TextWidth(name ?? "", fontSize, true)) + (isNew ? DotGap + BadgeWidth(fontSize, height) : 0f) + Pad;

        static float BadgeWidth(float fontSize, float height) => Mathf.Ceil(UiKit.TextWidth("New", fontSize - 2f, true)) + 12f;

        // How many pills fit on a line of the given width, with "+N more" after them when not all do
        public static int Fitting(IList<float> widths, float lineWidth, System.Func<int, float> moreWidth)
        {
            float total = 0f;
            for (int i = 0; i < widths.Count; i++) total += widths[i] + (i > 0 ? Between : 0f);
            if (total <= lineWidth) return widths.Count;
            int k = widths.Count;
            while (k > 0)
            {
                k--;
                float used = 0f;
                for (int i = 0; i < k; i++) used += widths[i] + (i > 0 ? Between : 0f);
                if (used + (k > 0 ? Between : 0f) + moreWidth(widths.Count - k) <= lineWidth) return k;
            }
            return 0;
        }

        static string MoreWords(int n) => "+" + n + " more";

        float MoreWidth(int n) => Pad + Mathf.Ceil(UiKit.TextWidth(MoreWords(n), font, true)) + 6f + 10f + Pad + (anyNew ? DotGap + BadgeWidth(font, height) : 0f);
        bool anyNew;

        void Lay()
        {
            var widths = new List<float>();
            anyNew = false;
            foreach (var p in pills)
            {
                widths.Add(PillWidth(p.Name, p.New, font, height));
                anyNew |= p.New;
            }
            shownCount = Fitting(widths, width, MoreWidth);
            MoreNew = MoreInView = false;
            for (int i = shownCount; i < pills.Count; i++)
            {
                MoreNew |= pills[i].New;
                MoreInView |= pills[i].Look == Look.InView;
            }
            float x = 0f;
            for (int i = 0; i < pills.Count; i++)
            {
                bool on = i < shownCount;
                var v = ViewAt(i);
                if (v.Root.gameObject.activeSelf != on) v.Root.gameObject.SetActive(on);
                if (!on) continue;
                Draw(v, pills[i], widths[i]);
                v.Root.anchoredPosition = new Vector2(x, 0f);
                x += widths[i] + Between;
            }
            for (int i = pills.Count; i < views.Count; i++)
                if (views[i].Root.gameObject.activeSelf) views[i].Root.gameObject.SetActive(false);
            bool more = shownCount < pills.Count;
            if (more)
            {
                if (morePill == null) morePill = BuildPill(-1);
                float w = MoreWidth(pills.Count - shownCount);
                DrawMore(morePill, MoreWords(pills.Count - shownCount), w);
                morePill.Root.anchoredPosition = new Vector2(x, 0f);
            }
            if (morePill != null && morePill.Root.gameObject.activeSelf != more) morePill.Root.gameObject.SetActive(more);
            if (!more) Close();
        }

        PillView ViewAt(int i)
        {
            while (views.Count <= i) views.Add(BuildPill(views.Count));
            return views[i];
        }

        PillView BuildPill(int index)
        {
            var v = new PillView { Index = index };
            v.Root = UiKit.Rect(root, index < 0 ? "More" : "Pill " + (index + 1), Vector2.zero, new Vector2(40f, height));
            v.Outer = v.Root.gameObject.AddComponent<Image>();
            v.Outer.raycastTarget = true;
            UiSprites.Round(v.Outer, height / 2f);
            v.Fill = UiKit.Rect(v.Root, "Fill", Vector2.zero, v.Root.sizeDelta).gameObject.AddComponent<Image>();
            v.Fill.raycastTarget = false;
            UiSprites.Round(v.Fill, height / 2f - 1f);
            UiKit.InsetIn(v.Fill.rectTransform, 1f);
            v.Dash = UiKit.Shapes(v.Root, "Dashed", Vector2.zero, v.Root.sizeDelta);
            v.Dot = UiKit.Shapes(v.Root, "Dot", new Vector2(Pad, (height - DotSize) / 2f), new Vector2(DotSize + 10f, DotSize));
            v.Dot.Feather = 0.5f;
            v.Name = UiKit.OneLine(v.Root, "Name", "", new Vector2(Pad + DotSize + DotGap, 0f), new Vector2(20f, height), font, UiKit.Text, true);
            v.Name.overflowMode = TextOverflowModes.Overflow;
            var badge = UiKit.Block(v.Root, "New", Vector2.zero, new Vector2(BadgeWidth(font, height), height - 10f), UiKit.Accent, (height - 10f) / 2f);
            v.Badge = badge.rectTransform;
            var bt = UiKit.OneLine(v.Badge, "Word", "New", Vector2.zero, v.Badge.sizeDelta, font - 2f, UiKit.AccentInk, true, TextAlignmentOptions.Center);
            bt.overflowMode = TextOverflowModes.Overflow;
            v.Badge.gameObject.SetActive(false);
            v.Button = v.Root.gameObject.AddComponent<Button>();
            v.Button.targetGraphic = v.Outer;
            v.Button.transition = Selectable.Transition.None;
            v.Button.navigation = new Navigation { mode = Navigation.Mode.None };
            int at = index;
            v.Button.onClick.AddListener(() =>
            {
                if (at < 0) Toggle();
                else Pressed?.Invoke(at);
            });
            return v;
        }

        void Draw(PillView v, Pill p, float w)
        {
            v.Root.sizeDelta = new Vector2(w, height);
            Color border, fill, text;
            switch (p.Look)
            {
                case Look.InView: border = UiKit.LineStrong; fill = UiKit.Surface3; text = UiKit.Text; break;
                case Look.OutOfView: border = UiKit.Line; fill = UiKit.Surface; text = MainMenu.Text2; break;
                default: border = UiKit.Surface; fill = UiKit.Surface; text = UiKit.Muted; break;
            }
            if (p.New) border = UiKit.Accent;
            v.Outer.color = border;
            v.Fill.color = fill;
            v.Dash.rectTransform.sizeDelta = v.Root.sizeDelta;
            v.Dash.Clear();
            if (p.Look == Look.NotConnected && !p.New) DashedPill(v.Dash, w, height, UiKit.LineStrong);
            v.Dash.Commit();
            v.Dot.Clear();
            Color dot = p.Look == Look.NotConnected ? UiKit.Faint : p.Dot == UiTone.Safe ? UiKit.Safe : p.Dot == UiTone.Caution ? UiKit.Caution : UiKit.Faint;
            v.Dot.Disc(new Vector2(DotSize / 2f, DotSize / 2f), DotSize / 2f, dot);
            v.Dot.Commit();
            v.Dot.gameObject.SetActive(true);
            if (v.Name.text != p.Name) v.Name.text = p.Name;
            v.Name.color = text;
            float nw = Mathf.Ceil(UiKit.TextWidth(p.Name ?? "", font, true)) + 2f;
            v.Name.rectTransform.anchoredPosition = new Vector2(Pad + DotSize + DotGap, 0f);
            v.Name.rectTransform.sizeDelta = new Vector2(nw, height);
            if (v.Badge.gameObject.activeSelf != p.New) v.Badge.gameObject.SetActive(p.New);
            if (p.New) v.Badge.anchoredPosition = new Vector2(Pad + DotSize + DotGap + nw - 2f + DotGap, -5f);
        }

        void DrawMore(PillView v, string words, float w)
        {
            v.Root.sizeDelta = new Vector2(w, height);
            v.Outer.color = MoreNew ? UiKit.Accent : UiKit.LineStrong;
            v.Fill.color = MoreInView ? UiKit.Surface3 : UiKit.Surface;
            v.Dash.Clear();
            v.Dash.Commit();
            if (v.Name.text != words) v.Name.text = words;
            v.Name.color = UiKit.Accent;
            float nw = Mathf.Ceil(UiKit.TextWidth(words, font, true)) + 2f;
            v.Name.rectTransform.anchoredPosition = new Vector2(Pad, 0f);
            v.Name.rectTransform.sizeDelta = new Vector2(nw, height);
            if (v.Badge.gameObject.activeSelf != MoreNew) v.Badge.gameObject.SetActive(MoreNew);
            if (MoreNew) v.Badge.anchoredPosition = new Vector2(Pad + nw - 2f + DotGap, -5f);
            float chevronX = Pad + nw + 4f + (MoreNew ? DotGap + BadgeWidth(font, height) : 0f);
            v.Dot.rectTransform.anchoredPosition = new Vector2(chevronX, -(height - 6f) / 2f);
            v.Dot.rectTransform.sizeDelta = new Vector2(10f, 6f);
            v.Dot.Clear();
            v.Dot.Line(new Vector2(1f, 1f), new Vector2(5f, 5f), 1.6f, UiKit.Accent);
            v.Dot.Line(new Vector2(5f, 5f), new Vector2(9f, 1f), 1.6f, UiKit.Accent);
            v.Dot.Commit();
        }

        static void DashedPill(UiShapes g, float w, float h, Color c)
        {
            float r = h / 2f - 0.75f, top = 0.75f, bottom = h - 0.75f;
            for (float x = r + 0.75f; x < w - r - 0.75f; x += 7f)
            {
                float end = Mathf.Min(w - r - 0.75f, x + 4f);
                g.Line(new Vector2(x, top), new Vector2(end, top), 1f, c, false);
                g.Line(new Vector2(x, bottom), new Vector2(end, bottom), 1f, c, false);
            }
            g.Arc(new Vector2(h / 2f, h / 2f), r, 90f, 270f, 1f, c);
            g.Arc(new Vector2(w - h / 2f, h / 2f), r, -90f, 90f, 1f, c);
        }

        // the list of the rest

        void Toggle()
        {
            if (DropdownOpen) Close();
            else Open();
        }

        public void Close()
        {
            if (dropdown != null && dropdown.gameObject.activeSelf) dropdown.gameObject.SetActive(false);
            if (blocker != null && blocker.gameObject.activeSelf) blocker.gameObject.SetActive(false);
        }

        float RowH => height + 12f;
        float DropW => Mathf.Max(260f, height * 11f);

        void Open()
        {
            if (overlay == null || morePill == null) return;
            if (dropdown == null)
            {
                blocker = UiKit.Rect(overlay, "Index Blocker", Vector2.zero, overlay.sizeDelta);
                var bi = blocker.gameObject.AddComponent<Image>();
                bi.color = new Color(0f, 0f, 0f, 0f);
                bi.raycastTarget = true;
                var bb = blocker.gameObject.AddComponent<Button>();
                bb.transition = Selectable.Transition.None;
                bb.navigation = new Navigation { mode = Navigation.Mode.None };
                bb.onClick.AddListener(Close);
                dropdown = UiKit.Card(overlay, "Index More", Vector2.zero, new Vector2(DropW, 100f), UiKit.Surface2, 12f, UiKit.LineStrong).rectTransform;
                dropList = TileList.Build(dropdown, "Rows", new Vector2(8f, 8f), new Vector2(DropW - 16f - TileList.Gutter, RowH * 6f),
                    TileList.Geometry.Grid(1, new Vector2(DropW - 16f - TileList.Gutter, RowH), 0f, RowH * 6f), height > 32f ? 12f : 6f);
            }
            FillDropdown();
            blocker.gameObject.SetActive(true);
            blocker.SetAsLastSibling();
            dropdown.gameObject.SetActive(true);
            dropdown.SetAsLastSibling();
        }

        void FillDropdown()
        {
            int rest = pills.Count - shownCount;
            if (rest <= 0) { Close(); return; }
            float rowW = DropW - 16f - TileList.Gutter;
            int visible = Mathf.Min(6, rest);
            float viewH = visible * RowH;
            dropdown.sizeDelta = new Vector2(DropW, viewH + 16f);
            Vector3 corner = overlay.InverseTransformPoint(morePill.Root.TransformPoint(new Vector3(morePill.Root.sizeDelta.x, -height - 6f, 0f)));
            float x = Mathf.Clamp(corner.x - DropW, 0f, Mathf.Max(0f, overlay.sizeDelta.x - DropW));
            dropdown.anchoredPosition = new Vector2(x, corner.y);
            dropList.Viewport.sizeDelta = new Vector2(rowW, viewH);
            dropList.SetCount(rest);
            for (int k = 0; k < rest; k++)
            {
                while (dropRows.Count <= k) dropRows.Add(BuildRow(dropRows.Count, rowW));
                var row = dropRows[k];
                if (!row.gameObject.activeSelf) row.gameObject.SetActive(true);
                var p = pills[shownCount + k];
                row.anchoredPosition = new Vector2(0f, -dropList.At(k).y);
                var dot = row.Find("Dot").GetComponent<UiShapes>();
                dot.Clear();
                Color dc = p.Look == Look.NotConnected ? UiKit.Faint : p.Dot == UiTone.Safe ? UiKit.Safe : p.Dot == UiTone.Caution ? UiKit.Caution : UiKit.Faint;
                dot.Disc(new Vector2(DotSize / 2f, DotSize / 2f), DotSize / 2f, dc);
                dot.Commit();
                var n = row.Find("Name").GetComponent<TMP_Text>();
                n.text = p.Name;
                n.color = p.Look == Look.NotConnected ? UiKit.Muted : UiKit.Text;
                var st = row.Find("State").GetComponent<TMP_Text>();
                st.text = p.State ?? "";
                var badge = (RectTransform)row.Find("New");
                if (badge.gameObject.activeSelf != p.New) badge.gameObject.SetActive(p.New);
                float nameX = n.rectTransform.anchoredPosition.x;
                float nameRoom = NameRoom(st.rectTransform.anchoredPosition.x - nameX, p.New ? badge.sizeDelta.x : 0f);
                if (Mathf.Abs(n.rectTransform.sizeDelta.x - nameRoom) > 0.5f) n.rectTransform.sizeDelta = new Vector2(nameRoom, n.rectTransform.sizeDelta.y);
                if (p.New)
                {
                    float nameW = Mathf.Min(nameRoom, Mathf.Ceil(UiKit.TextWidth(p.Name ?? "", font, true)) + 2f);
                    badge.anchoredPosition = new Vector2(nameX + nameW + NewGap, -(RowH - badge.sizeDelta.y) / 2f);
                }
            }
            for (int k = rest; k < dropRows.Count; k++) dropRows[k].gameObject.SetActive(false);
        }

        // A list row's name
        public const float NewGap = 8f, StateGap = 4f;
        public static float NameRoom(float toState, float badgeWidth) =>
            Mathf.Max(0f, toState - StateGap - (badgeWidth > 0f ? badgeWidth + NewGap : 0f));

        RectTransform BuildRow(int k, float w)
        {
            var row = UiKit.Rect(dropList.Items, "Row " + (k + 1), Vector2.zero, new Vector2(w, RowH));
            var bg = row.gameObject.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0f);
            bg.raycastTarget = true;
            var b = row.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            int at = k;
            b.onClick.AddListener(() =>
            {
                Close();
                Pressed?.Invoke(shownCount + at);
            });
            var dot = UiKit.Shapes(row, "Dot", new Vector2(12f, (RowH - DotSize) / 2f), new Vector2(DotSize, DotSize));
            dot.Feather = 0.5f;
            float stateW = Mathf.Ceil(UiKit.TextWidth("Not connected", font - 1f, false)) + 4f;
            UiKit.OneLine(row, "Name", "", new Vector2(12f + DotSize + 10f, 0f), new Vector2(w - 12f - DotSize - 10f - stateW - 16f, RowH), font, UiKit.Text, true);
            UiKit.OneLine(row, "State", "", new Vector2(w - 12f - stateW, 0f), new Vector2(stateW, RowH), font - 1f, UiKit.Muted, false, TextAlignmentOptions.MidlineRight);
            var badge = UiKit.Block(row, "New", Vector2.zero, new Vector2(BadgeWidth(font, height), height - 10f), UiKit.Accent, (height - 10f) / 2f);
            var bt = UiKit.OneLine(badge.rectTransform, "Word", "New", Vector2.zero, badge.rectTransform.sizeDelta, font - 2f, UiKit.AccentInk, true, TextAlignmentOptions.Center);
            bt.overflowMode = TextOverflowModes.Overflow;
            badge.gameObject.SetActive(false);
            return row;
        }
    }
}
