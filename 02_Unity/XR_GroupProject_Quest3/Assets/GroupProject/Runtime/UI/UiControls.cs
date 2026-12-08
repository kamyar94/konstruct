using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // A status chip
    public sealed class UiChip
    {
        public readonly RectTransform Root;
        readonly Image outer, fill, dot;
        readonly TMP_Text label;
        readonly float height, pad, dotSize, anchorX;
        readonly bool right;
        string text;
        UiTone tone = (UiTone)(-1);

        public string Text => text;
        public UiTone Tone => tone;

        public UiChip(Transform parent, string name, Vector2 at, float height = 40f, bool anchorRight = false)
        {
            this.height = height;
            right = anchorRight;
            anchorX = at.x;
            pad = height >= 48f ? 18f : 16f;
            dotSize = height >= 56f ? 16f : 12f;
            float font = height >= 56f ? 44f : height >= 48f ? 24f : 22f;
            Root = UiKit.Rect(parent, name, at, new Vector2(height * 3f, height));
            outer = Root.gameObject.AddComponent<Image>();
            outer.raycastTarget = false;
            UiSprites.Round(outer, height / 2f);
            fill = UiKit.Rect(Root, "Fill", Vector2.zero, Root.sizeDelta).gameObject.AddComponent<Image>();
            fill.raycastTarget = false;
            UiSprites.Round(fill, height / 2f - 2f);
            UiKit.InsetIn(fill.rectTransform, 2f);
            dot = UiKit.Circle(Root, "Dot", new Vector2(pad, (height - dotSize) / 2f), dotSize, UiKit.Muted);
            label = UiKit.OneLine(Root, "Word", "", new Vector2(pad + dotSize + 12f, 0f), new Vector2(400f, height), font, UiKit.Muted);
            label.overflowMode = TextOverflowModes.Overflow;
        }

        public bool Visible
        {
            get => Root.gameObject.activeSelf;
            set { if (Root.gameObject.activeSelf != value) Root.gameObject.SetActive(value); }
        }

        public float Width => Root.sizeDelta.x;

        public void Set(string word, UiTone t)
        {
            if (word == text && t == tone) return;
            text = word;
            tone = t;
            outer.color = UiKit.ToneBorder(t);
            fill.color = UiKit.ToneFill(t);
            dot.color = t == UiTone.Resting ? UiKit.Resting : UiKit.ToneColor(t);
            label.color = UiKit.ToneText(t);
            label.text = word;
            float w = Mathf.Ceil(label.GetPreferredValues(word).x);
            label.rectTransform.sizeDelta = new Vector2(w + 4f, height);
            float width = pad + dotSize + 12f + w + pad;
            Root.sizeDelta = new Vector2(width, height);
            Root.anchoredPosition = new Vector2(right ? anchorX - width : anchorX, Root.anchoredPosition.y);
        }
    }

    // A row with a word on the left and a switch on the right
    public sealed class UiSwitchRow
    {
        public readonly Button Button;
        readonly Image track, trackFill, knob;
        readonly TMP_Text state;
        bool? on;

        public UiSwitchRow(Transform parent, string name, string text, Vector2 at, Vector2 size, UnityAction onClick, bool showState = true)
        {
            Button = UiKit.Button(parent, name, text, at, size, UiVariant.Row, onClick, UiKit.SizeButton);
            var label = Button.GetComponent<UiSkin>().Text;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.fontStyle = FontStyles.Normal;
            label.margin = new Vector4(24f, 0f, showState ? 200f : 20f + 72f + 16f, 0f);
            float trackX = size.x - 20f - 72f, y = (size.y - 40f) / 2f;
            state = UiKit.OneLine(Button.transform, "State", "", new Vector2(trackX - 16f - 80f, 0f), new Vector2(80f, size.y), 24f, UiKit.Muted, false, TextAlignmentOptions.MidlineRight);
            state.gameObject.SetActive(showState);
            track = UiKit.Block(Button.transform, "Switch", new Vector2(trackX, y), new Vector2(72f, 40f), UiKit.LineStrong, 20f);
            trackFill = UiKit.Block(track.transform, "Track", Vector2.zero, new Vector2(72f, 40f), UiKit.Surface3, 18f);
            UiKit.InsetIn(trackFill.rectTransform, 2f);
            knob = UiKit.Circle(track.transform, "Knob", new Vector2(5f, 5f), 30f, UiKit.Muted);
        }

        public bool On => on == true;

        public void Set(bool value)
        {
            if (on == value) return;
            on = value;
            track.color = value ? UiKit.Accent : UiKit.LineStrong;
            trackFill.color = value ? UiKit.Accent : UiKit.Surface3;
            knob.color = value ? UiKit.AccentInk : UiKit.Muted;
            knob.rectTransform.anchoredPosition = new Vector2(value ? 72f - 5f - 30f : 5f, -5f);
            state.text = value ? "On" : "Off";
        }
    }

    // A segmented control
    public sealed class UiSegments
    {
        public readonly RectTransform Root;
        public readonly List<Button> Buttons = new List<Button>();
        int selected = -2;

        public int Selected => selected;

        public UiSegments(Transform parent, string name, Vector2 at, Vector2 size, IList<string> labels, IList<string> names,
            System.Action<int> onChoose, float fontSize = UiKit.SizeLabel, bool multiLine = false)
        {
            var track = UiKit.Card(parent, name, at, size, UiKit.Inset, UiKit.RadiusButton, UiKit.Line, UiKit.BorderWidth);
            Root = track.rectTransform;
            int n = labels.Count;
            const float pad = 4f, gap = 4f;
            float w = (size.x - 2f * pad - gap * (n - 1)) / n, h = size.y - 2f * pad;
            for (int i = 0; i < n; i++)
            {
                int index = i;
                var b = UiKit.Button(Root, names != null ? names[i] : labels[i], labels[i],
                    new Vector2(pad + i * (w + gap), pad), new Vector2(w, h), UiVariant.Segment,
                    () => onChoose?.Invoke(index), fontSize, UiKit.RadiusSegment);
                var skin = b.GetComponent<UiSkin>();
                skin.Backing = UiKit.Inset;
                if (multiLine)
                {
                    skin.Text.textWrappingMode = TextWrappingModes.Normal;
                    skin.Text.margin = new Vector4(8f, 2f, 8f, 2f);
                    skin.Text.lineSpacing = -8f;
                }
                else
                {
                    skin.Text.margin = new Vector4(8f, 0f, 8f, 0f);
                    skin.Text.fontSizeMin = Mathf.Min(fontSize, UiKit.MinTextSize);
                    skin.Text.fontSizeMax = fontSize;
                    skin.Text.enableAutoSizing = true;
                }
                Buttons.Add(b);
            }
        }

        // Marks a segment as chosen
        public void Select(int index)
        {
            if (index == selected) return;
            selected = index;
            for (int i = 0; i < Buttons.Count; i++) UiKit.SetVariant(Buttons[i], i == index ? UiVariant.Chosen : UiVariant.Segment);
        }
    }

    // Larger pieces made of the parts above
    public static class UiParts
    {
        public static Button Tile(Transform parent, string name, string title, string subtitle, Vector2 at, Vector2 size,
            System.Action<UiShapes> icon, UnityAction onClick)
        {
            var b = UiKit.Button(parent, name, title, at, size, UiVariant.Tile, onClick, UiKit.SizeTitle, UiKit.RadiusCard);
            var skin = b.GetComponent<UiSkin>();
            var t = skin.Text;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.margin = Vector4.zero;
            t.characterSpacing = -1f;
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = new Vector2(0f, 1f);
            UiKit.Place(t.rectTransform, new Vector2(28f, 96f), new Vector2(size.x - 56f, 56f));
            var sub = UiKit.OneLine(b.transform, "Subtitle", subtitle, new Vector2(28f, 156f), new Vector2(size.x - 56f, 34f), UiKit.SizeLabel, UiKit.Muted);
            sub.alignment = TextAlignmentOptions.TopLeft;
            if (icon != null)
            {
                var g = UiKit.Shapes(b.transform, "Icon", new Vector2(28f, 28f), new Vector2(56f, 56f));
                g.Design = new Vector2(56f, 56f);
                icon(g);
                g.Commit();
            }
            return b;
        }

        // A list row with a bold title and a muted line under it
        public static Button Row(Transform parent, string name, Vector2 at, Vector2 size, UnityAction onClick, out TMP_Text title, out TMP_Text meta,
            float left = 28f, float titleSize = UiKit.SizeBody, float metaSize = 24f)
        {
            var b = UiKit.Button(parent, name, "", at, size, UiVariant.Row, onClick, titleSize);
            title = b.GetComponent<UiSkin>().Text;
            title.alignment = TextAlignmentOptions.BottomLeft;
            title.margin = Vector4.zero;
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = title.rectTransform.pivot = new Vector2(0f, 1f);
            float half = size.y / 2f;
            UiKit.Place(title.rectTransform, new Vector2(left, 6f), new Vector2(size.x - left - 24f, half + 2f));
            meta = UiKit.OneLine(b.transform, "Meta", "", new Vector2(left, half + 6f), new Vector2(size.x - left - 24f, half - 10f), metaSize, UiKit.Muted);
            meta.alignment = TextAlignmentOptions.TopLeft;
            return b;
        }

        // icons, in a 56-unit box

        public static void TeachIcon(UiShapes g)
        {
            g.Ring(new Vector2(28, 28), 24, 4, UiKit.Accent);
            g.Disc(new Vector2(28, 28), 11, UiKit.Accent);
        }

        public static void LearnIcon(UiShapes g)
        {
            g.Ring(new Vector2(28, 28), 24, 4, UiKit.Accent);
            Vector2 a = new Vector2(23, 18), b = new Vector2(38, 28), c = new Vector2(23, 38);
            g.Triangle(a, b, c, UiKit.Accent);
            g.Line(a, b, 3, UiKit.Accent);
            g.Line(b, c, 3, UiKit.Accent);
            g.Line(c, a, 3, UiKit.Accent);
        }

        // A microphone, in a 32-unit box, in the given colour
        public static void MicIcon(UiShapes g, Color c)
        {
            g.Design = new Vector2(32, 32);
            g.Clear();
            g.Line(new Vector2(16, 7), new Vector2(16, 15), 8, c);
            g.Arc(new Vector2(16, 14), 9, 0, 180, 2.5f, c);
            g.Line(new Vector2(16, 23), new Vector2(16, 28), 2.5f, c);
            g.Line(new Vector2(11, 28), new Vector2(21, 28), 2.5f, c);
            g.Commit();
        }
    }
}
