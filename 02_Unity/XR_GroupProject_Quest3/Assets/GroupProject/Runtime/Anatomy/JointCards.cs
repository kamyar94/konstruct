using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject.Anatomy
{
    // The posture display's joint cards
    public sealed class JointCards
    {
        public const float X = 872f, Y = 176f, Step = 148f, W = 664f, H = 136f, Pict = 124f;
        public const float FadeEase = 0.08f, DialEase = 0.12f, RingWidth = 3f, MaxStep = 1f / 30f;
        const float TextX = 12f + Pict + 16f, ValueW = 236f, NameW = W - TextX - ValueW - 12f, PillW = 56f, MarkSize = 30f;
        // A card covers H of its Step
        public const float Fill = H / Step, BelowGap = 40f;

        // The cards' movement, as the heads-up display's rows move, with the cards' own fill
        public static HudRowMotion NewMotion() => new HudRowMotion(Joints.Count, Fill, BelowGap / Step);

        // The movement's clock after a frame of dt seconds
        public static double Advance(double clock, float dt) => clock + Mathf.Clamp(dt, 0f, MaxStep);

        public static float TopOf(float place) => Y + place * Step;

        public sealed class Card
        {
            public JointKind Kind;
            public RectTransform Rect;
            public CanvasGroup Group;
            public ShapeGraphic Back, SidePill;
            public AngleDial Graphic;
            public TMP_Text Name, Side, Sub, Value;
            public RisingMark Mark;
            public float Y = float.NaN, Alpha, Shown = float.NaN;
            public AngleDial.Spec SpecShown;
            public string ValueShown;
        }

        readonly List<Card> cards = new List<Card>();
        readonly JointRanking ranking = new JointRanking();
        readonly HudRowMotion motion = NewMotion();
        double clock;
        JointId? focused;
        public JointRanking Ranking => ranking;
        public HudRowMotion Motion => motion;
        public IReadOnlyList<Card> Cards => cards;
        public Card For(JointId id) => cards[(int)id];

        public delegate TMP_Text TextMaker(Transform parent, string name, string text, Rect r, float size, Color colour, TextAlignmentOptions align, bool bold);

        // The cards under parent, all hidden until the first posture is ranked
        public static JointCards Build(RectTransform parent, TextMaker text, Action<JointId?> hover)
        {
            var set = new JointCards();
            foreach (var kind in Joints.All) set.cards.Add(set.Make(parent, kind, text, hover));
            return set;
        }

        Card Make(RectTransform parent, JointKind kind, TextMaker text, Action<JointId?> hover)
        {
            string label = kind.Name + (kind.Side >= 0 ? " " + kind.SideLetter : "");
            var back = Shape(parent, label + " Card", new Rect(X, Y + Joints.Count * Step, W, H), AnatomyColors.Surface2, 24f);
            back.raycastTarget = true;
            var group = back.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            var relay = back.gameObject.AddComponent<HoverRelay>();
            relay.Changed = on => hover?.Invoke(on ? kind.Id : (JointId?)null);
            var pictRect = Rect(back.rectTransform, "Pictogram", new Rect(12, (H - Pict) / 2f, Pict, Pict));
            pictRect.gameObject.AddComponent<Canvas>();
            var pict = pictRect.gameObject.AddComponent<AngleDial>();
            pict.Kind = kind.Spec;
            pict.raycastTarget = false;
            var card = new Card
            {
                Kind = kind, Rect = back.rectTransform, Group = group, Back = back, Graphic = pict, SpecShown = kind.Spec,
                Name = text(back.rectTransform, "Name", kind.Name, new Rect(TextX, 12, NameW, 56), 48f, AnatomyColors.Text, TextAlignmentOptions.MidlineLeft, false),
                Sub = text(back.rectTransform, "Guide", kind.Spec.ZeroText, new Rect(TextX, 72, NameW, 52), 44f, AnatomyColors.Muted, TextAlignmentOptions.MidlineLeft, false),
                Value = text(back.rectTransform, "Value", "–", new Rect(W - ValueW - 12f, 14, ValueW, 108), 96f, AnatomyColors.Faint, TextAlignmentOptions.MidlineRight, true),
            };
            card.Sub.enableAutoSizing = true;
            card.Sub.fontSizeMin = 34f;
            card.Sub.fontSizeMax = 44f;
            card.Name.enableAutoSizing = true;
            card.Name.fontSizeMin = 44f;
            card.Name.fontSizeMax = 48f;
            if (kind.Side >= 0)
            {
                float nameW = Mathf.Min(NameW - PillW - 12f, Mathf.Ceil(card.Name.GetPreferredValues(kind.Name).x) + 2f);
                card.Name.rectTransform.sizeDelta = new Vector2(nameW, 56f);
                card.SidePill = Shape(back.rectTransform, "Side", new Rect(TextX + nameW + 12f, 14, PillW, 52), AnatomyColors.Surface3, 26f);
                card.Side = text(card.SidePill.rectTransform, "Letter", kind.SideLetter, new Rect(0, 0, PillW, 52), 44f, AnatomyColors.Muted, TextAlignmentOptions.Center, true);
            }
            var markRect = Rect(back.rectTransform, "Rising", new Rect(W - 12f - 120f - 10f - MarkSize, (H - MarkSize) / 2f, MarkSize, MarkSize));
            card.Mark = markRect.gameObject.AddComponent<RisingMark>();
            card.Mark.raycastTarget = false;
            card.Mark.color = new Color(1f, 1f, 1f, 0f);
            return card;
        }

        // Ranks the posture and writes the cards' words and colours
        public void Refresh(PostureInput p, bool demonstrating, bool snap, double now)
        {
            ranking.Update(p, now, !demonstrating);
            foreach (var c in cards)
            {
                var id = c.Kind.Id;
                var spec = c.Kind.SpecFor(p);
                if (spec != c.SpecShown)
                {
                    c.SpecShown = spec;
                    c.Graphic.Kind = spec;
                }
                float v = ranking.Value(id);
                float g = p != null && p.HasBody && !demonstrating ? c.Kind.GuideOf(p) : float.NaN;
                if (snap) c.Shown = v;
                if (p == null || !p.HasBody || float.IsNaN(v))
                {
                    c.Value.text = "–";
                    c.ValueShown = null;
                    c.Value.color = AnatomyColors.Faint;
                }
                else
                {
                    string shownText = $"<mspace=0.6em>{Mathf.RoundToInt(v)}</mspace>°";
                    if (shownText != c.ValueShown)
                    {
                        c.ValueShown = shownText;
                        c.Value.text = shownText;
                        float w = Mathf.Min(ValueW, c.Value.GetPreferredValues(shownText).x);
                        ((RectTransform)c.Mark.transform).anchoredPosition = new Vector2(W - 12f - w - 10f - MarkSize, -(H - MarkSize) / 2f);
                    }
                    c.Value.color = ranking.Held(id) ? AnatomyColors.Muted : AnatomyColors.Tone(ranking.BandOf(id));
                }
                c.Sub.text = float.IsNaN(g) ? spec.ZeroText : $"guide {Mathf.RoundToInt(g)}°";
                if (snap) c.Graphic.Show(float.IsNaN(v) ? float.NaN : v, g, !demonstrating);
            }
            if (snap) Tick(p, demonstrating, 1f, now, true);
        }

        // Every frame
        public void Tick(PostureInput p, bool demonstrating, float dt, double now, bool snap = false)
        {
            dt = Mathf.Min(dt, MaxStep);
            float fade = snap ? 1f : 1f - Mathf.Exp(-dt / FadeEase);
            float dial = snap ? 1f : 1f - Mathf.Exp(-dt / DialEase);
            if (snap) motion.Reset();
            else clock = Advance(clock, dt);
            motion.Step(ranking.Order, JointRanking.Shown, clock);
            foreach (var c in cards)
            {
                var id = c.Kind.Id;
                bool shown = motion.Slot((int)id) >= 0;
                c.Y = TopOf(motion.Y((int)id));
                c.Alpha = motion.Alpha((int)id);
                var at = new Vector2(X, -c.Y);
                if ((c.Rect.anchoredPosition - at).sqrMagnitude > 1e-4f) c.Rect.anchoredPosition = at;
                if (Mathf.Abs(c.Group.alpha - c.Alpha) > 1e-3f) c.Group.alpha = c.Alpha;
                bool active = c.Alpha > 0.001f;
                if (c.Rect.gameObject.activeSelf != active) c.Rect.gameObject.SetActive(active);
                c.Group.blocksRaycasts = shown;
                if (!active) continue;
                float v = ranking.Value(id);
                c.Shown = float.IsNaN(v) ? float.NaN : float.IsNaN(c.Shown) ? v : Mathf.Lerp(c.Shown, v, dial);
                float g = p != null && p.HasBody && !demonstrating ? c.Kind.GuideOf(p) : float.NaN;
                c.Graphic.Show(c.Shown, g, !demonstrating);
                Color tone = AnatomyColors.Tone(ranking.BandOf(id));
                if (!(focused.HasValue && focused.Value == id))
                {
                    float glow = shown ? ranking.Glow(id, now) : 0f;
                    float border = glow > 0.01f ? RingWidth : 0f;
                    if (Mathf.Abs(c.Back.Border - border) > 1e-3f || (border > 0f && Mathf.Abs(c.Back.BorderColor.a - glow) > 0.01f))
                        c.Back.Set(AnatomyColors.Surface2, 24f, border, new Color(tone.r, tone.g, tone.b, glow));
                }
                float mark = shown && ranking.Rising(id) ? 1f : 0f;
                var mc = c.Mark.color;
                float ma = Mathf.Lerp(mc.a, mark, fade);
                if (Mathf.Abs(ma - mc.a) > 1e-3f || mc.r != tone.r) c.Mark.color = new Color(tone.r, tone.g, tone.b, ma < 0.01f ? 0f : ma);
            }
        }

        // The accent outline of the card pointed at
        public void Focus(JointId? id)
        {
            focused = id;
            foreach (var c in cards)
            {
                bool on = id.HasValue && c.Kind.Id == id.Value;
                c.Back.Set(AnatomyColors.Surface2, 24f, on ? RingWidth : 0f, on ? AnatomyColors.Accent : (Color?)null);
            }
        }

        static RectTransform Rect(Transform parent, string name, Rect r)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(r.x, -r.y);
            rt.sizeDelta = new Vector2(r.width, r.height);
            return rt;
        }

        static ShapeGraphic Shape(Transform parent, string name, Rect r, Color fill, float radius)
        {
            var g = Rect(parent, name, r).gameObject.AddComponent<ShapeGraphic>();
            g.Set(fill, radius);
            g.raycastTarget = false;
            return g;
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RisingMark : MaskableGraphic
    {
        readonly VectorMesh mesh = new VectorMesh { Feather = 1.1f };
        static readonly Vector2[] Chevron = { new Vector2(4f, 22f), new Vector2(15f, 9f), new Vector2(26f, 22f) };

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            mesh.Clear();
            mesh.Tag = 0;
            mesh.Stroke(Chevron, false, 5f, true);
            Rect r = rectTransform.rect;
            float s = Mathf.Min(r.width, r.height) / 30f;
            Vector2 o = new Vector2(r.center.x - 15f * s, r.center.y + 15f * s);
            var vert = UIVertex.simpleVert;
            for (int i = 0; i < mesh.VertexCount; i++)
            {
                Color c = color;
                c.a *= mesh.Cover[i];
                vert.position = new Vector3(o.x + mesh.Points[i].x * s, o.y - mesh.Points[i].y * s, 0f);
                vert.color = c;
                vh.AddVert(vert);
            }
            for (int i = 0; i < mesh.Triangles.Count; i += 3) vh.AddTriangle(mesh.Triangles[i], mesh.Triangles[i + 1], mesh.Triangles[i + 2]);
        }
    }
}
