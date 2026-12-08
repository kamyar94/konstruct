using TMPro;
using UnityEngine;
using UnityEngine.UI;
using XRE.GroupProject.Anatomy;

namespace XRE.GroupProject
{
    // Draws the heads-up display's joint rows in the Posture view, riskiest joint first
    public sealed class HudJointRows
    {
        public const float ListX = 86f, ListRight = 231f, ListTop = 33f, ListBottom = 143f;
        public const float HeaderX = 128f, HeaderTop = 7f, HeaderHeight = 22f, HeaderSize = 12f;
        public const float FiguresX = 6f, FiguresWidth = 76f;
        // Inside a row in the corner
        public const float Pad = 5f, Gap = 4f, ValueBox = 56f, RowRadius = 6f;

        sealed class Row
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Back;
            public TMP_Text Name, Guide, Value;
        }

        readonly Row[] rows = new Row[Joints.Count];
        readonly HudRowMotion motion = new HudRowMotion(Joints.Count);
        RectTransform root;
        TMP_Text header;
        int laid = -1;

        public HudRowMotion Motion => motion;
        public int Count => Mathf.Max(0, laid);
        public bool Shown => root != null && root.gameObject.activeSelf;
        public string Header => header != null ? header.text : "";

        public static Rect FillArea => new Rect(ListX, ListTop, HudMath.PostureWidth / HeadsUpDisplay.Unit - HeadsUpDisplay.InsetUnits - ListX, ListBottom - ListTop);

        // The distance from one row's top to the next for a number of rows
        public static float Pitch(int count) => (ListBottom - ListTop) / Mathf.Max(1, count);

        // The figures' picture's place in the rectangle
        public static Vector2 FiguresSize => new Vector2(FiguresWidth, FiguresWidth * HudPostureCopy.Figures.height / HudPostureCopy.Figures.width);
        public static Vector2 FiguresTopLeft => new Vector2(FiguresX, (ListTop + ListBottom - FiguresSize.y) / 2f);

        // The joint's name as a row shows it
        public static string NameOf(JointId id)
        {
            var kind = Joints.Of(id);
            return kind.Side >= 0 ? kind.Name + " " + kind.SideLetter : kind.Name;
        }

        // The rows under the display's canvas, hidden until the "Posture" view shows
        public static HudJointRows Build(RectTransform canvas)
        {
            var set = new HudJointRows();
            set.root = UiKit.Rect(canvas, "Joint Rows", Vector2.zero, new Vector2(HudMath.PostureWidth / HeadsUpDisplay.Unit, HeadsUpDisplay.HeightUnits));
            var fill = UiKit.Surface;
            fill.a = HeadsUpDisplay.FillAlpha;
            var area = FillArea;
            UiKit.Block(set.root, "Rows Fill", area.position, area.size, fill, RowRadius);
            for (int j = 0; j < Joints.Count; j++) set.rows[j] = set.Make((JointId)j);
            set.header = UiKit.OneLine(set.root, "Joints Caption", HudRows.Caption(HudRows.Corner), new Vector2(HeaderX, HeaderTop),
                new Vector2(ListRight - HeaderX, HeaderHeight), HeaderSize, UiKit.Muted, false, TextAlignmentOptions.MidlineRight);
            set.header.overflowMode = TextOverflowModes.Overflow;
            UiKit.SemiBold(set.header);
            set.Lay(HudRows.Corner);
            set.root.gameObject.SetActive(false);
            return set;
        }

        Row Make(JointId id)
        {
            string name = NameOf(id);
            var back = UiKit.Block(root, name + " Row", new Vector2(ListX, ListTop), new Vector2(ListRight - ListX, 30f), UiKit.Surface2, RowRadius);
            var row = new Row
            {
                Rect = back.rectTransform,
                Group = back.gameObject.AddComponent<CanvasGroup>(),
                Back = back,
                Name = UiKit.OneLine(back.transform, "Name", name, Vector2.zero, new Vector2(10f, 10f), HudRows.NameSize, UiKit.Text, true),
                Guide = UiKit.OneLine(back.transform, "Guide", "", Vector2.zero, new Vector2(10f, 10f), HudRows.GuideSize, UiKit.Muted),
                Value = UiKit.OneLine(back.transform, "Value", "–", Vector2.zero, new Vector2(10f, 10f), HudRows.ValueSize, UiKit.Faint, true, TextAlignmentOptions.MidlineRight),
            };
            UiKit.SemiBold(row.Guide);
            foreach (var t in new[] { row.Name, row.Guide, row.Value })
            {
                t.overflowMode = TextOverflowModes.Overflow;
                t.raycastTarget = false;
            }
            row.Group.interactable = false;
            row.Group.blocksRaycasts = false;
            row.Group.alpha = 0f;
            back.gameObject.SetActive(false);
            return row;
        }

        // The rows at the size for a number of them
        void Lay(int count)
        {
            laid = count;
            float pitch = Pitch(count), h = HudRows.Fill * pitch, w = ListRight - ListX, k = HudRows.TextScale(count);
            float nameBox = HudRows.NameSize * k * UiKit.LineHeight, guideBox = HudRows.GuideSize * k * UiKit.LineHeight;
            float top = (h - nameBox - guideBox) / 2f, words = w - 2f * Pad - (ValueBox + Gap) * k;
            foreach (var row in rows)
            {
                row.Rect.sizeDelta = new Vector2(w, h);
                UiSprites.Round(row.Back, RowRadius * k);
                Size(row.Name, HudRows.NameSize * k, new Vector2(Pad, top), new Vector2(words, nameBox));
                Size(row.Guide, HudRows.GuideSize * k, new Vector2(Pad, top + nameBox), new Vector2(words, guideBox));
                Size(row.Value, HudRows.ValueSize * k, new Vector2(w - Pad - ValueBox * k, 0f), new Vector2(ValueBox * k, h));
            }
            header.text = HudRows.Caption(count);
        }

        static void Size(TMP_Text t, float size, Vector2 topLeft, Vector2 box)
        {
            t.fontSize = size;
            t.margin = Vector4.zero;
            UiKit.Place(t.rectTransform, topLeft, box);
            UiKit.RoomForLine(t, box.y);
        }

        // Each frame of the "Posture" view
        public void Show(BodyDiagram copy, int count, double now)
        {
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            if (count != laid) Lay(count);
            var cards = copy != null && copy.Built ? copy.Cards : null;
            if (cards == null)
            {
                motion.Reset();
                foreach (var row in rows) if (row.Rect.gameObject.activeSelf) row.Rect.gameObject.SetActive(false);
                return;
            }
            motion.Step(cards.Ranking.Order, count, now);
            float pitch = Pitch(count);
            for (int j = 0; j < rows.Length; j++)
            {
                var row = rows[j];
                float a = motion.Alpha(j);
                bool on = a > 0.001f;
                if (row.Rect.gameObject.activeSelf != on) row.Rect.gameObject.SetActive(on);
                if (!on) continue;
                var at = new Vector2(ListX, -(ListTop + motion.Y(j) * pitch));
                if ((row.Rect.anchoredPosition - at).sqrMagnitude > 1e-4f) row.Rect.anchoredPosition = at;
                if (Mathf.Abs(row.Group.alpha - a) > 1e-3f) row.Group.alpha = a;
                var card = cards.For((JointId)j);
                Copy(row.Guide, card.Sub != null ? card.Sub.text : "");
                Copy(row.Value, card.Value != null ? card.Value.text : "–");
                if (card.Value != null && row.Value.color != card.Value.color) row.Value.color = card.Value.color;
            }
        }

        // The view is not shown
        public void Hide()
        {
            if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
            motion.Reset();
        }

        static void Copy(TMP_Text t, string text)
        {
            if (t.text != text) t.text = text;
        }
    }
}
