using System.Globalization;
using TMPro;
using UnityEngine;

namespace XRE.GroupProject
{
    // How a virtual object is let go of, on its card in Objects in this step, 856 by 214
    public sealed class LettingGoCard : MonoBehaviour
    {
        public const float Width = 856f, Height = 214f, PictureW = 220f, PictureH = 160f, TextLeft = 256f, RingSize = 44f;
        public const float HoldFullSeconds = 1f;
        public const string Title = "Drops when a hand slips", Longer = "for longer than", RealLine = "A real box falls for real: this is for virtual boxes only.";

        const float BoxLeft = 40f, BoxRight = 180f, BoxTop = 40f, BoxBottom = 104f, BracketY = 134f;

        UiShapes picture, ring;
        TMP_Text share, shareWords, seconds;
        ObjectSpec spec;
        string drawnKey;
        float drawnFill = -1f;

        public ObjectSpec Spec => spec;
        // The words as shown, for the tests
        public string ShareShown => share != null ? share.text : "";
        public string OfShown => shareWords != null ? shareWords.text : "";
        public string SecondsShown => seconds != null ? seconds.text : "";

        public static LettingGoCard Build(Transform parent, string name, Vector2 at)
        {
            var rt = UiKit.Rect(parent, name, at, new Vector2(Width, Height));
            var card = rt.gameObject.AddComponent<LettingGoCard>();
            card.picture = UiKit.Shapes(rt, "Picture", new Vector2(16f, (Height - PictureH) / 2f), new Vector2(PictureW, PictureH));
            card.picture.Design = new Vector2(PictureW, PictureH);
            UiKit.OneLine(rt, "Title", Title, new Vector2(TextLeft, 14f), new Vector2(420f, 30f), UiKit.SizeCaption, UiKit.Muted);
            card.share = UiKit.OneLine(rt, "Share", "", new Vector2(TextLeft, 46f), new Vector2(120f, 54f), 40f, UiKit.AccentHover, true, TextAlignmentOptions.BaselineLeft);
            card.share.overflowMode = TextOverflowModes.Overflow;
            card.shareWords = UiKit.OneLine(rt, "Share Words", "", new Vector2(TextLeft + 100f, 46f), new Vector2(280f, 54f), UiKit.SizeCaption, MainMenu.Text2, false, TextAlignmentOptions.BaselineLeft);
            UiKit.OneLine(rt, "Longer", Longer, new Vector2(TextLeft, 112f), new Vector2(260f, 30f), UiKit.SizeCaption, UiKit.Muted);
            card.seconds = UiKit.OneLine(rt, "Seconds", "", new Vector2(TextLeft, 150f), new Vector2(120f, 54f), 40f, UiKit.Caution, true, TextAlignmentOptions.BaselineLeft);
            card.seconds.overflowMode = TextOverflowModes.Overflow;
            card.ring = UiKit.Shapes(rt, "Ring", new Vector2(TextLeft + 100f, 141f), new Vector2(RingSize, RingSize));
            card.ring.Design = new Vector2(RingSize, RingSize);
            var own = card.ring.gameObject.AddComponent<Canvas>();
            own.vertexColorAlwaysGammaSpace = true;
            var real = UiKit.Paragraph(rt, "Real", RealLine, new Vector2(530f, 124f), new Vector2(310f, 62f), 20f, UiKit.Muted);
            real.lineSpacing = 0f;
            return card;
        }

        // "20%"
        public static string ShareWords(float share) => Mathf.RoundToInt(share * 100f).ToString(CultureInfo.InvariantCulture) + "%";

        // "0.4 s"
        public static string SecondsWords(float seconds) => seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s";

        // What the object is called in the words
        public static string Noun(ObjectSpec o)
        {
            var kind = ObjectLibrary.Get(o != null ? o.kind : "box");
            return kind.Key == "box" ? "box" : kind.Name.Split(' ')[0].ToLowerInvariant();
        }

        // "of the box"
        public static string OfWords(ObjectSpec o) =>
            $"of the {Noun(o)} ({(HandHeldObjects.SlipMetres(o) * 100f).ToString("0.#", CultureInfo.InvariantCulture)} cm)";

        public void Show(ObjectSpec o)
        {
            spec = o;
            Refresh();
        }

        public void Refresh()
        {
            if (spec == null) return;
            float s = spec.ReleaseShare, t = spec.ReleaseSeconds;
            string key = s + "|" + t + "|" + spec.kind + "|" + OfWords(spec);
            if (key == drawnKey) return;
            drawnKey = key;
            share.text = ShareWords(s);
            float w = Mathf.Ceil(share.GetPreferredValues(share.text).x);
            UiKit.Place(share.rectTransform, new Vector2(TextLeft, 46f), new Vector2(w + 4f, 54f));
            shareWords.text = OfWords(spec);
            UiKit.Place(shareWords.rectTransform, new Vector2(TextLeft + w + 12f, 46f), new Vector2(Width - 16f - (TextLeft + w + 12f), 54f));
            seconds.text = SecondsWords(t);
            float sw = Mathf.Ceil(seconds.GetPreferredValues(seconds.text).x);
            UiKit.Place(seconds.rectTransform, new Vector2(TextLeft, 150f), new Vector2(sw + 4f, 54f));
            UiKit.Place(ring.rectTransform, new Vector2(TextLeft + sw + 18f, 141f), new Vector2(RingSize, RingSize));
            DrawPicture(picture, s);
            drawnFill = -1f;
        }

        // The ring's fill at a time
        public static float RingFill(float time, float seconds)
        {
            seconds = Mathf.Max(0.05f, seconds);
            float t = Mathf.Repeat(time, seconds + HoldFullSeconds);
            return Mathf.Clamp01(t / seconds);
        }

        void Update()
        {
            if (spec == null) return;
            float f = RingFill(Time.unscaledTime, spec.ReleaseSeconds);
            if (Mathf.Abs(f - drawnFill) < 0.02f && !(f >= 1f && drawnFill < 1f)) return;
            drawnFill = f;
            DrawRing(ring, f);
        }

        public static void DrawRing(UiShapes g, float fill)
        {
            var c = new Vector2(RingSize / 2f, RingSize / 2f);
            float r = RingSize / 2f - 4f;
            g.Clear();
            g.Ring(c, r, 4f, UiKit.CautionFill);
            if (fill > 0.001f) g.Arc(c, r, -90f, -90f + 360f * Mathf.Clamp01(fill), 4f, UiKit.Caution);
            g.Commit();
        }

        public static void DrawPicture(UiShapes g, float share)
        {
            float length = BoxRight - BoxLeft, mid = (BoxTop + BoxBottom) / 2f, r = share * length;
            g.Clear();
            g.Line(new Vector2(BoxLeft, mid), new Vector2(BoxRight, mid), BoxBottom - BoxTop, Cardboard, false);
            g.Line(new Vector2(BoxLeft, BoxTop + 4f), new Vector2(BoxRight, BoxTop + 4f), 8f, CardboardTop, false);
            foreach (float x in new[] { BoxLeft, BoxRight })
            {
                UiDashes.Ring(g, new Vector2(x, mid), r, 2.5f, UiKit.Accent);
                g.Disc(new Vector2(x, mid), 5f, Color.white);
            }
            g.Line(new Vector2(BoxLeft, BracketY), new Vector2(BoxLeft + r, BracketY), 2.5f, UiKit.Accent, false);
            g.Line(new Vector2(BoxLeft, BracketY - 7f), new Vector2(BoxLeft, BracketY + 7f), 2.5f, UiKit.Accent, false);
            g.Line(new Vector2(BoxLeft + r, BracketY - 7f), new Vector2(BoxLeft + r, BracketY + 7f), 2.5f, UiKit.Accent, false);
            UiDashes.Line(g, new Vector2(BoxLeft + r + 6f, BracketY), new Vector2(BoxRight, BracketY), 2f, UiKit.Faint);
            g.Commit();
        }

        public static readonly Color Cardboard = UiKit.Hex("#B08654"), CardboardTop = UiKit.Hex("#C9A06A"), CardboardSide = UiKit.Hex("#8C6A3F");
    }

    // Dashed rings and lines for the pictures of moving and letting go
    public static class UiDashes
    {
        public static void Ring(UiShapes g, Vector2 centre, float radius, float width, Color colour, float dash = 6f, float gap = 5f)
        {
            if (radius <= 0f) return;
            int n = Mathf.Max(6, Mathf.RoundToInt(2f * Mathf.PI * radius / (dash + gap)));
            float step = 360f / n, on = step * dash / (dash + gap);
            for (int i = 0; i < n; i++) g.Arc(centre, radius, i * step, i * step + on, width, colour);
        }

        public static void Line(UiShapes g, Vector2 a, Vector2 b, float width, Color colour, float dash = 4f, float gap = 4f)
        {
            float length = (b - a).magnitude;
            if (length <= 0f) return;
            Vector2 d = (b - a) / length;
            for (float s = 0f; s < length; s += dash + gap)
                g.Line(a + d * s, a + d * Mathf.Min(length, s + dash), width, colour, false);
        }
    }
}
