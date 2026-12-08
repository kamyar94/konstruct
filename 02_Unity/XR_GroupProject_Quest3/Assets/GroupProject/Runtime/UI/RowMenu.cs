using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The three dots on a row
    public sealed class RowMenu
    {
        public const float DotsSize = 64f, DotsRadius = 16f, MenuWidth = 336f, MenuRow = 64f, MenuPad = 8f, MenuRadius = 16f, MenuGap = 8f;
        public const float AskRadius = 18f, AskPad = 24f, AskButtonHeight = 64f, AskRemoveWidth = 224f, AskKeepWidth = 200f;
        public const float GlyphSize = 28f;
        public static readonly Color AskFill = UiKit.Hex("#392C35"), AskBorder = UiKit.Hex("#804348");

        readonly RectTransform page, elsewhere, menu, ask;
        readonly Image askBorder;
        readonly Button askRemove, keep;
        readonly TMP_Text askTitle, askLine;
        Button openDots;
        Action onEdit, onRemove, onClose;

        public bool MenuOpen => menu.gameObject.activeSelf;
        public bool Asking => ask.gameObject.activeSelf;
        public RectTransform MenuCard => menu;
        public RectTransform AskCard => ask;
        public string AskTitle => askTitle.text;
        public string AskLine => askLine.text;

        public RowMenu(RectTransform page)
        {
            this.page = page;
            elsewhere = UiKit.Rect(page, "Elsewhere", Vector2.zero, page.rect.size);
            UiKit.Fill(elsewhere);
            var hit = elsewhere.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
            elsewhere.gameObject.AddComponent<PressElsewhere>().Pressed = Close;
            elsewhere.gameObject.SetActive(false);

            var card = UiKit.Card(page, "Row Menu", Vector2.zero, new Vector2(MenuWidth, MenuHeight), UiKit.Surface3, MenuRadius, UiKit.LineStrong);
            card.raycastTarget = true;
            menu = card.rectTransform;
            float w = MenuWidth - 2f * MenuPad;
            MenuButton(menu, "Edit", new Vector2(MenuPad, MenuPad), w, UiVariant.Secondary, RowGlyphs.Pencil, () => Pick(onEdit));
            MenuButton(menu, "Remove", new Vector2(MenuPad, MenuPad + MenuRow + MenuGap), w, UiVariant.LinkDanger, RowGlyphs.Bin, () => Pick(onRemove));
            menu.gameObject.SetActive(false);

            askBorder = UiKit.Card(page, "Remove Card", Vector2.zero, new Vector2(904f, 196f), AskFill, AskRadius, AskBorder);
            askBorder.raycastTarget = true;
            ask = askBorder.rectTransform;
            askTitle = UiKit.OneLine(ask, "Question", "", new Vector2(AskPad, 18f), new Vector2(904f - 2f * AskPad, 40f), 30f, UiKit.Text, true);
            askLine = UiKit.Paragraph(ask, "Line", "", new Vector2(AskPad, 64f), new Vector2(904f - 2f * AskPad, 30f), UiKit.SizeCaption, UiKit.Text);
            askLine.lineSpacing = 0f;
            askRemove = UiKit.Button(ask, "Remove", "Remove", Vector2.zero, new Vector2(AskRemoveWidth, AskButtonHeight), UiVariant.QuietDanger, Confirmed, 26f);
            WithGlyph(askRemove, RowGlyphs.Bin, AskButtonHeight);
            keep = UiKit.Button(ask, "Keep", "Keep", Vector2.zero, new Vector2(AskKeepWidth, AskButtonHeight), UiVariant.Secondary, Close, 26f);
            ask.gameObject.SetActive(false);
        }

        public static float MenuHeight => 2f * MenuRow + MenuGap + 2f * MenuPad;

        // The 64 button with three dots, at a row's right
        public static Button Dots(Transform row, Vector2 topLeft, UnityAction onClick)
        {
            var b = UiKit.Button(row, "Dots", "", topLeft, new Vector2(DotsSize, DotsSize), UiVariant.Quiet, onClick, 0f, DotsRadius);
            var skin = b.GetComponent<UiSkin>();
            skin.Backing = UiKit.Surface2;
            float g = 36f;
            var glyph = UiKit.Shapes(b.transform, "Glyph", new Vector2((DotsSize - g) / 2f, (DotsSize - g) / 2f), new Vector2(g, g));
            RowGlyphs.Dots(glyph);
            skin.Tinted.Add(glyph);
            skin.Refresh(true);
            return b;
        }

        // A menu row
        static void MenuButton(Transform card, string word, Vector2 at, float width, UiVariant variant, Action<UiShapes> glyph, UnityAction onClick)
        {
            var b = UiKit.Button(card, word, word, at, new Vector2(width, MenuRow), variant, onClick, 26f, 12f);
            var skin = b.GetComponent<UiSkin>();
            skin.Backing = UiKit.Surface3;
            skin.Text.alignment = TextAlignmentOptions.MidlineLeft;
            skin.Text.margin = new Vector4(20f + GlyphSize + 14f, 0f, 16f, 0f);
            var g = UiKit.Shapes(b.transform, "Glyph", new Vector2(20f, (MenuRow - GlyphSize) / 2f), new Vector2(GlyphSize, GlyphSize));
            glyph(g);
            skin.Tinted.Add(g);
            skin.Refresh(true);
        }

        public static void WithGlyph(Button b, Action<UiShapes> glyph, float height)
        {
            var skin = b.GetComponent<UiSkin>();
            skin.Text.margin = new Vector4(18f + GlyphSize + 10f, 0f, 18f, 0f);
            var g = UiKit.Shapes(b.transform, "Glyph", new Vector2(18f, (height - GlyphSize) / 2f), new Vector2(GlyphSize, GlyphSize));
            glyph(g);
            skin.Tinted.Add(g);
            skin.Refresh(true);
        }

        // Opens the menu under the dots, its right edge on the row's
        public void Open(Button dots, Action edit, Action remove)
        {
            Close();
            if (dots == null) return;
            onEdit = edit;
            onRemove = remove;
            openDots = dots;
            UiKit.SetVariant(dots, UiVariant.Chosen);
            var d = TopLeftOn(page, (RectTransform)dots.transform);
            var row = dots.transform.parent as RectTransform;
            float right = row != null ? TopLeftOn(page, row).x + row.rect.width : d.x + DotsSize;
            float top = d.y + DotsSize + MenuGap;
            if (top + MenuHeight > page.rect.height - 16f) top = d.y - MenuGap - MenuHeight;
            UiKit.Place(menu, new Vector2(right - MenuWidth, top), new Vector2(MenuWidth, MenuHeight));
            Show(menu);
        }

        void Pick(Action action)
        {
            Close();
            action?.Invoke();
        }

        // Remove asks first

        // The row turns into the Remove card
        public void Confirm(RectTransform row, string title, string line, Action remove, Action<float> layout)
        {
            Close();
            if (row == null) return;
            float width = row.rect.width;
            askTitle.text = title;
            askLine.text = line;
            float lineH = Mathf.Max(30f, Mathf.Ceil(askLine.GetPreferredValues(line, width - 2f * AskPad, 0f).y));
            float buttonsY = 64f + lineH + 20f, height = buttonsY + AskButtonHeight + 18f;
            UiKit.Place(askTitle.rectTransform, new Vector2(AskPad, 18f), new Vector2(width - 2f * AskPad, 40f));
            UiKit.Place(askLine.rectTransform, new Vector2(AskPad, 64f), new Vector2(width - 2f * AskPad, lineH));
            UiKit.Place((RectTransform)askRemove.transform, new Vector2(AskPad, buttonsY), new Vector2(AskRemoveWidth, AskButtonHeight));
            UiKit.Place((RectTransform)keep.transform, new Vector2(AskPad + AskRemoveWidth + 16f, buttonsY), new Vector2(AskKeepWidth, AskButtonHeight));
            layout?.Invoke(height);
            onRemove = remove;
            onClose = layout != null ? () => layout(0f) : (Action)null;
            UiKit.Place(ask, TopLeftOn(page, row), new Vector2(width, height));
            Show(ask);
        }

        void Confirmed()
        {
            var remove = onRemove;
            Close();
            remove?.Invoke();
        }

        void Show(RectTransform card)
        {
            elsewhere.gameObject.SetActive(true);
            elsewhere.SetAsLastSibling();
            card.gameObject.SetActive(true);
            card.SetAsLastSibling();
        }

        public void Close()
        {
            bool asked = ask.gameObject.activeSelf;
            if (menu.gameObject.activeSelf) menu.gameObject.SetActive(false);
            if (asked) ask.gameObject.SetActive(false);
            if (elsewhere.gameObject.activeSelf) elsewhere.gameObject.SetActive(false);
            if (openDots != null) UiKit.SetVariant(openDots, UiVariant.Quiet);
            openDots = null;
            var close = onClose;
            onEdit = onRemove = onClose = null;
            if (asked) close?.Invoke();
        }

        // A rectangle's top-left corner in the page's units
        public static Vector2 TopLeftOn(RectTransform page, RectTransform r)
        {
            var corners = new Vector3[4];
            r.GetWorldCorners(corners);
            Vector3 local = page.InverseTransformPoint(corners[1]);
            var rect = page.rect;
            return new Vector2(local.x - rect.xMin, rect.yMax - local.y);
        }

        public static void LayRows(IList<RectTransform> rows, int count, float pitch, float rowHeight, RectTransform content, ScrollRect scroll,
            float listHeight, float listRoom, int at = -1, float cardHeight = 0f)
        {
            bool room = at >= 0 && at < count && cardHeight > 0f;
            float extra = room ? Mathf.Max(0f, cardHeight - rowHeight) : 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (i < count) r.anchoredPosition = new Vector2(r.anchoredPosition.x, -(i * pitch + (room && i > at ? extra : 0f)));
                bool on = i < count && !(room && i == at);
                if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on);
            }
            float height = Mathf.Max(0f, count * pitch - (pitch - rowHeight) + extra);
            if (scroll == null)
            {
                content.sizeDelta = new Vector2(content.sizeDelta.x, height);
                return;
            }
            scroll.StopMovement();
            var view = (RectTransform)scroll.transform;
            float viewHeight = room ? Mathf.Clamp(height, listHeight, Mathf.Max(listHeight, listRoom)) : listHeight;
            view.sizeDelta = new Vector2(view.sizeDelta.x, viewHeight);
            float y = content.anchoredPosition.y;
            if (height <= viewHeight) y = 0f;
            else if (room)
            {
                float need = at * pitch + Mathf.Max(cardHeight, rowHeight) - viewHeight;
                int first = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(0f, need) / pitch - 1e-4f), 0, at);
                y = Mathf.Clamp(Mathf.RoundToInt(y / pitch), first, at) * pitch;
            }
            else y = Mathf.Clamp(y, 0f, height - viewHeight);
            content.sizeDelta = new Vector2(content.sizeDelta.x, Mathf.Max(height, y + viewHeight));
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, y);
        }
    }

    // A press on the page around an open menu or Remove card
    public sealed class PressElsewhere : MonoBehaviour, IPointerClickHandler
    {
        public Action Pressed;

        public void OnPointerClick(PointerEventData e) => Pressed?.Invoke();
    }

    // Glyphs drawn in white on a 24-unit outline for button skins and tinting
    public static class RowGlyphs
    {
        const float Stroke = 2f;
        static readonly Color W = Color.white;

        static void Begin(UiShapes g)
        {
            g.Clear();
            g.Design = new Vector2(24f, 24f);
            g.Feather = 0.5f;
        }

        // Three dots in a row
        public static void Dots(UiShapes g)
        {
            Begin(g);
            foreach (float x in new[] { 5f, 12f, 19f }) g.Disc(new Vector2(x, 12f), 2f, W);
            g.Commit();
        }

        // A pencil
        public static void Pencil(UiShapes g)
        {
            Begin(g);
            g.Polyline(new[] { new Vector2(4f, 20f), new Vector2(5f, 15.5f), new Vector2(15.5f, 5f), new Vector2(19f, 8.5f), new Vector2(8.5f, 19f), new Vector2(4f, 20f) }, Stroke, W);
            g.Line(new Vector2(13f, 7.5f), new Vector2(16.5f, 11f), Stroke, W);
            g.Commit();
        }

        // A bin
        public static void Bin(UiShapes g)
        {
            Begin(g);
            g.Line(new Vector2(4f, 7f), new Vector2(20f, 7f), Stroke, W);
            g.Polyline(new[] { new Vector2(9f, 7f), new Vector2(9f, 4.5f), new Vector2(15f, 4.5f), new Vector2(15f, 7f) }, Stroke, W);
            g.Polyline(new[] { new Vector2(6f, 7f), new Vector2(7f, 20f), new Vector2(17f, 20f), new Vector2(18f, 7f) }, Stroke, W);
            g.Line(new Vector2(10f, 11f), new Vector2(10f, 16f), Stroke, W);
            g.Line(new Vector2(14f, 11f), new Vector2(14f, 16f), Stroke, W);
            g.Commit();
        }

        public static void Restore(UiShapes g)
        {
            Begin(g);
            var pts = new List<Vector2>();
            for (int a = 60; a <= 330; a += 10)
            {
                float r = a * Mathf.Deg2Rad;
                pts.Add(new Vector2(12f + 7.5f * Mathf.Cos(r), 12f - 7.5f * Mathf.Sin(r)));
            }
            g.Polyline(pts, Stroke, W);
            float a0 = 60f * Mathf.Deg2Rad;
            var tip = new Vector2(12f + 7.5f * Mathf.Cos(a0), 12f - 7.5f * Mathf.Sin(a0));
            var along = new Vector2(Mathf.Sin(a0), Mathf.Cos(a0));
            var outward = new Vector2(Mathf.Cos(a0), -Mathf.Sin(a0));
            g.Triangle(tip - along * 3.5f, tip + outward * 3.2f, tip - outward * 3.2f, W);
            g.Commit();
        }

        // A trainee
        public static void Person(UiShapes g)
        {
            Begin(g);
            g.Ring(new Vector2(12f, 8.5f), 3.8f, Stroke, W);
            g.Arc(new Vector2(12f, 20.5f), 7f, 180f, 360f, Stroke, W);
            g.Commit();
        }

        // A training
        public static void Steps(UiShapes g)
        {
            Begin(g);
            foreach (float y in new[] { 7f, 12f, 17f })
            {
                g.Disc(new Vector2(5f, y), 1.4f, W);
                g.Line(new Vector2(9.5f, y), new Vector2(19.5f, y), Stroke, W);
            }
            g.Commit();
        }

        // A record
        public static void Record(UiShapes g)
        {
            Begin(g);
            g.Arc(new Vector2(12f, 17.33f), 11.33f, 208.07f, 331.93f, Stroke, W);
            g.Arc(new Vector2(12f, 6.67f), 11.33f, 28.07f, 151.93f, Stroke, W);
            g.Ring(new Vector2(12f, 12f), 2.8f, Stroke, W);
            g.Commit();
        }

        // The glyph of a removed item's kind
        public static void OfKind(UiShapes g, string kind)
        {
            if (kind == RecycleBin.Trainee) Person(g);
            else if (kind == RecycleBin.Training) Steps(g);
            else Record(g);
        }
    }
}
