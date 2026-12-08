using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // "Moving means" on the Teach step page
    public sealed class MovingMeansCard : MonoBehaviour
    {
        public const float Width = 392f, Height = 220f, Picture = 128f, PictureLeft = 10f, PictureTop = 50f, StepperHeight = 56f, ValueWidth = 72f;
        public const float TextLeft = 150f, StepperTop = 48f, WithinTop = 116f, AfterTop = 148f;
        // The ring's radius at the largest value, in the picture's units
        public const float RingAtMax = 56f, SmallMoveCm = 3f;
        public const string Caption = "Moving means", Within = "in half a second.", After = "Still after moving: the step ends.";

        UiShapes picture;
        TMP_Text value;
        Button minus, plus;
        int drawn = int.MinValue;

        public int Shown => drawn;
        public string ValueShown => value != null ? value.text : "";
        public Button Minus => minus;
        public Button Plus => plus;

        // The dashed ring's radius for a value, in the picture's units
        public static float RingRadius(int cm) => RingAtMax * RealMove.Clamp(cm) / RealMove.MaxCm;

        // "9 cm"
        public static string ValueWords(int cm) => RealMove.Clamp(cm).ToString(CultureInfo.InvariantCulture) + " cm";

        public static MovingMeansCard Build(Transform parent, string name, Vector2 at)
        {
            var rt = UiKit.Card(parent, name, at, new Vector2(Width, Height), UiKit.Surface2, 16f).rectTransform;
            var card = rt.gameObject.AddComponent<MovingMeansCard>();
            card.picture = UiKit.Shapes(rt, "Picture", new Vector2(PictureLeft, PictureTop), new Vector2(Picture, Picture));
            card.picture.Design = new Vector2(Picture, Picture);
            UiKit.OneLine(rt, "Title", Caption, new Vector2(TextLeft, 14f), new Vector2(Width - TextLeft - 16f, 28f), UiKit.SizeCaption, UiKit.Muted);
            float y = StepperTop, b = StepperHeight;
            card.minus = StepButton(rt, "Minus", "–", new Vector2(TextLeft, y), -1);
            card.value = UiKit.OneLine(rt, "Value", "", new Vector2(TextLeft + b, y), new Vector2(ValueWidth, b), 24f, UiKit.AccentHover, true, TextAlignmentOptions.Center);
            card.value.overflowMode = TextOverflowModes.Overflow;
            card.plus = StepButton(rt, "Plus", "+", new Vector2(TextLeft + b + ValueWidth, y), 1);
            UiKit.OneLine(rt, "Within", Within, new Vector2(TextLeft, WithinTop), new Vector2(Width - TextLeft - 12f, 28f), UiKit.SizeCaption, UiKit.Muted);
            var after = UiKit.Paragraph(rt, "After", After, new Vector2(TextLeft, AfterTop), new Vector2(Width - TextLeft - 12f, 60f), UiKit.SizeCaption, MainMenu.Text2);
            after.lineSpacing = 0f;
            card.Refresh();
            return card;
        }

        static Button StepButton(RectTransform card, string name, string sign, Vector2 at, int steps)
        {
            var b = UiKit.Button(card, name, sign, at, new Vector2(StepperHeight, StepperHeight), UiVariant.Secondary, () => MenuSettings.StepRealMove(steps), UiKit.SizeButton, 12f);
            b.GetComponent<UiSkin>().Text.margin = Vector4.zero;
            return b;
        }

        void Update() => Refresh();

        public void Refresh()
        {
            int cm = MenuSettings.RealMoveCm;
            if (cm == drawn) return;
            drawn = cm;
            value.text = ValueWords(cm);
            minus.interactable = cm > RealMove.MinCm;
            plus.interactable = cm < RealMove.MaxCm;
            Draw(picture, cm);
        }

        public static void Draw(UiShapes g, int cm)
        {
            var c = new Vector2(Picture / 2f, Picture / 2f);
            float r = RingRadius(cm), perCm = RingAtMax / RealMove.MaxCm;
            g.Clear();
            UiDashes.Ring(g, c, r, 3f, UiKit.Accent, 7f, 5f);
            g.Line(c, UiShapes.OnCircle(c, Mathf.Min(SmallMoveCm * perCm + 9f, r - 4f), 215f), 3f, UiKit.Muted);
            Vector2 tip = UiShapes.OnCircle(c, r + 12f, -28f);
            g.Line(c, UiShapes.OnCircle(c, r + 4f, -28f), 3.5f, UiKit.Accent);
            g.Triangle(tip, UiShapes.OnCircle(tip, 11f, -28f + 180f - 26f), UiShapes.OnCircle(tip, 11f, -28f + 180f + 26f), UiKit.Accent);
            g.Disc(c, 9f, Color.white);
            g.Commit();
        }
    }
}
