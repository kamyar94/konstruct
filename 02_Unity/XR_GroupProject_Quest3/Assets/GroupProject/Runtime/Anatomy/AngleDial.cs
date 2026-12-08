using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject.Anatomy
{
    // A small side view of one joint
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class AngleDial : MaskableGraphic
    {
        public enum End { None, Head, Foot, Hand }

        public sealed class Spec
        {
            public string Name, ZeroText;
            public Vector2 Pivot;
            public float FixedPhi, FixedLength, FixedOffset;
            public float Length, ArcRadius, Zero, Direction, Min, Max;
            public End End;
            public (float from, float to, Band band)[] Bands;
            public bool KneeRule;
        }

        public static readonly Spec BackBend = new Spec
        {
            Name = "Back bend", ZeroText = "0° upright", Pivot = new Vector2(40, 84), FixedPhi = 90, FixedLength = 24,
            Length = 64, ArcRadius = 44, Zero = -90, Direction = 1, Min = -30, Max = 100, End = End.Head,
            Bands = new[] { (-30f, -20f, Band.Warn), (-20f, 20f, Band.Good), (20f, 60f, Band.Warn), (60f, 100f, Band.Bad) },
        };
        public static readonly Spec Knee = new Spec
        {
            Name = "Knee", ZeroText = "0° straight", Pivot = new Vector2(64, 52), FixedPhi = -90, FixedLength = 44,
            Length = 48, ArcRadius = 30, Zero = 90, Direction = 1, Min = 0, Max = 150, End = End.Foot, KneeRule = true,
            Bands = new[] { (0f, 30f, Band.Good), (30f, 60f, Band.Warn), (60f, 150f, Band.Bad) },
        };
        public static readonly Spec Neck = new Spec
        {
            Name = "Neck", ZeroText = "0° upright", Pivot = new Vector2(56, 72), FixedPhi = 90, FixedLength = 36,
            Length = 36, ArcRadius = 26, Zero = -90, Direction = 1, Min = -30, Max = 60, End = End.Head,
            Bands = new[] { (-30f, -5f, Band.Warn), (-5f, 20f, Band.Good), (20f, 60f, Band.Warn) },
        };
        public static readonly Spec UpperArms = new Spec
        {
            Name = "Upper arms", ZeroText = "0° arms down", Pivot = new Vector2(44, 56), FixedPhi = 90, FixedLength = 52, FixedOffset = -6,
            Length = 52, ArcRadius = 36, Zero = 90, Direction = -1, Min = -30, Max = 180, End = End.None,
            Bands = new[] { (-30f, 45f, Band.Good), (45f, 90f, Band.Warn), (90f, 180f, Band.Bad) },
        };
        // One upper arm, for the joint cards
        public static readonly Spec UpperArm = new Spec
        {
            Name = "Upper arm", ZeroText = "0° arm down", Pivot = new Vector2(44, 56), FixedPhi = 90, FixedLength = 52, FixedOffset = -6,
            Length = 52, ArcRadius = 36, Zero = 90, Direction = -1, Min = -30, Max = 180, End = End.None,
            Bands = new[] { (-30f, 45f, Band.Good), (45f, 90f, Band.Warn), (90f, 180f, Band.Bad) },
        };
        public static readonly Spec Elbow = new Spec
        {
            Name = "Elbow", ZeroText = "0° straight", Pivot = new Vector2(50, 48), FixedPhi = -90, FixedLength = 38,
            Length = 44, ArcRadius = 28, Zero = 90, Direction = -1, Min = 0, Max = 150, End = End.Hand,
            Bands = new[] { (0f, 60f, Band.Warn), (60f, 100f, Band.Good), (100f, 150f, Band.Warn) },
        };
        // The elbow with empty hands
        public static readonly Spec ElbowRelaxed = new Spec
        {
            Name = "Elbow", ZeroText = "0° straight", Pivot = new Vector2(50, 48), FixedPhi = -90, FixedLength = 38,
            Length = 44, ArcRadius = 28, Zero = 90, Direction = -1, Min = 0, Max = 150, End = End.Hand,
            Bands = new[] { (0f, 100f, Band.Good), (100f, 150f, Band.Warn) },
        };
        public static readonly Spec Wrist = new Spec
        {
            Name = "Wrist", ZeroText = "0° straight", Pivot = new Vector2(56, 44), FixedPhi = 180, FixedLength = 44,
            Length = 32, ArcRadius = 24, Zero = 0, Direction = 1, Min = 0, Max = 60, End = End.Hand,
            Bands = new[] { (0f, 15f, Band.Good), (15f, 60f, Band.Warn) },
        };
        public static readonly Spec Ankle = new Spec
        {
            Name = "Ankle", ZeroText = "0° standing", Pivot = new Vector2(40, 86), FixedPhi = 0, FixedLength = 44,
            Length = 58, ArcRadius = 30, Zero = -90, Direction = 1, Min = -30, Max = 55, End = End.None,
            Bands = new[] { (-30f, -15f, Band.Warn), (-15f, 30f, Band.Good), (30f, 40f, Band.Warn), (40f, 55f, Band.Bad) },
        };

        public const float Box = 112f;
        public const float RedrawDegrees = 0.3f;
        // Line widths in the box
        public const float FixedWidth = 8f, BandWidth = 10f, ActiveBandWidth = 14f, BandAlpha = 0.55f;

        Spec spec = BackBend;
        float value = float.NaN, guide = float.NaN, drawnValue = float.NaN, drawnGuide = float.NaN;
        bool guideShown = true, drawnGuideShown = true;
        Band drawnBand = Band.Neutral;
        readonly VectorMesh mesh = new VectorMesh { Feather = 1.1f };
        readonly List<Color> palette = new List<Color>();
        readonly List<Vector2> arc = new List<Vector2>(), ellipse = new List<Vector2>();
        readonly Vector2[] seg = new Vector2[2];
        readonly List<(float from, float to, Band band)> bands = new List<(float, float, Band)>();
        float bandsGuide = float.NaN;
        Spec bandsSpec;

        public Spec Kind { get => spec; set { spec = value; bandsSpec = null; SetVerticesDirty(); } }
        public float Value => value;
        public float Guide => guide;
        // Whether the guide's line and tick are drawn
        public bool GuideShown => guideShown;
        public int Redraws { get; private set; }

        public Band CurrentBand => float.IsNaN(value) ? Band.Neutral : BandOf(spec, value, guide);

        public void Show(float angle, float guideAngle, bool showGuide = true)
        {
            bool redraw = NeedsRedraw(angle, guideAngle, showGuide);
            value = angle;
            guide = guideAngle;
            guideShown = showGuide;
            if (redraw) SetVerticesDirty();
        }

        public bool NeedsRedraw(float angle, float guideAngle, bool showGuide = true)
        {
            Band band = float.IsNaN(angle) ? Band.Neutral : BandOf(spec, angle, guideAngle);
            return !(Near(angle, drawnValue) && Near(guideAngle, drawnGuide) && band == drawnBand && showGuide == drawnGuideShown);
        }

        static bool Near(float a, float b) => float.IsNaN(a) ? float.IsNaN(b) : !float.IsNaN(b) && Mathf.Abs(a - b) < RedrawDegrees;

        public static (float from, float to, Band band)[] BandsFor(Spec spec, float guide) =>
            spec.KneeRule && !float.IsNaN(guide) ? KneeBandsAround(guide, spec.Min, spec.Max) : spec.Bands;

        // Knee bands around the guide
        public static (float from, float to, Band band)[] KneeBandsAround(float g, float min, float max)
        {
            var list = new List<(float, float, Band)>();
            KneeBandsAround(g, min, max, list);
            return list.ToArray();
        }

        static void KneeBandsAround(float g, float min, float max, List<(float from, float to, Band band)> into)
        {
            into.Clear();
            Add(into, min, g - 30f, Band.Bad, min, max);
            Add(into, g - 30f, g - 15f, Band.Warn, min, max);
            Add(into, g - 15f, g + 15f, Band.Good, min, max);
            Add(into, g + 15f, g + 30f, Band.Warn, min, max);
            Add(into, g + 30f, max, Band.Bad, min, max);
        }

        static void Add(List<(float from, float to, Band band)> into, float a, float b, Band band, float min, float max)
        {
            float lo = Mathf.Max(min, a), hi = Mathf.Min(max, b);
            if (hi > lo) into.Add((lo, hi, band));
        }

        // The band of an angle
        public static Band BandOf(Spec spec, float v, float guide)
        {
            v = Mathf.Clamp(v, spec.Min, spec.Max);
            if (spec.KneeRule && !float.IsNaN(guide)) return MuscleModel.KneeMatchBand(v, Mathf.Clamp(guide, spec.Min, spec.Max));
            foreach (var (a, b, band) in spec.Bands)
                if (v >= a && v <= b) return band;
            return Band.Bad;
        }

        // Direction in the box at which an angle is drawn
        public static float Phi(Spec spec, float angle) => spec.Zero + spec.Direction * angle;

        static Vector2 At(Vector2 c, float r, float phiDeg) => c + new Vector2(Mathf.Cos(phiDeg * Mathf.Deg2Rad), Mathf.Sin(phiDeg * Mathf.Deg2Rad)) * r;

        int Paint(Color c)
        {
            palette.Add(c);
            mesh.Tag = palette.Count - 1;
            return mesh.Tag;
        }

        void Line(Vector2 a, Vector2 b, float width, bool round = true)
        {
            seg[0] = a;
            seg[1] = b;
            mesh.Stroke(seg, false, width, round);
        }

        List<(float from, float to, Band band)> CurrentBands()
        {
            float g = spec.KneeRule ? guide : float.NaN;
            if (bandsSpec == spec && (float.IsNaN(g) ? float.IsNaN(bandsGuide) : !float.IsNaN(bandsGuide) && Mathf.Abs(g - bandsGuide) < 1e-3f))
                return bands;
            bandsSpec = spec;
            bandsGuide = g;
            if (float.IsNaN(g))
            {
                bands.Clear();
                bands.AddRange(spec.Bands);
            }
            else KneeBandsAround(g, spec.Min, spec.Max, bands);
            return bands;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            mesh.Clear();
            palette.Clear();
            Redraws++;
            drawnValue = value;
            drawnGuide = guide;
            drawnGuideShown = guideShown;
            drawnBand = CurrentBand;
            Vector2 p = spec.Pivot;
            bool has = !float.IsNaN(value);
            var list = CurrentBands();
            Band band = drawnBand;
            float v = has ? Mathf.Clamp(value, spec.Min, spec.Max) : 0f;

            foreach (var (a, b, bb) in list)
            {
                bool on = has && bb == band && v >= a && v <= b;
                Color c = AnatomyColors.Tone(bb);
                c.a = on ? 1f : BandAlpha;
                Paint(c);
                float p1 = Phi(spec, a), p2 = Phi(spec, b);
                mesh.Stroke(VectorPath.Arc(arc, p, spec.ArcRadius, Mathf.Min(p1, p2), Mathf.Max(p1, p2)), false, on ? ActiveBandWidth : BandWidth, false);
            }
            Paint(AnatomyColors.Faint);
            Vector2 f0 = p + new Vector2(spec.FixedOffset, 0f);
            Line(f0, At(f0, spec.FixedLength, spec.FixedPhi), FixedWidth);
            Color tone = has ? AnatomyColors.Tone(band) : AnatomyColors.Resting;
            Paint(tone);
            float m = Phi(spec, v);
            Vector2 tip = At(p, spec.Length, m);
            Line(p, tip, 12f);
            if (spec.End == End.Head) mesh.Fill(VectorPath.Ellipse(ellipse, tip, new Vector2(10f, 10f)));
            if (spec.End == End.Foot) Line(tip, At(tip, 12f, m - 90f), 8f);
            if (spec.End == End.Hand) mesh.Fill(VectorPath.Ellipse(ellipse, tip, new Vector2(6f, 6f)));
            if (has && guideShown && !float.IsNaN(guide))
            {
                Paint(AnatomyColors.Reference);
                float gp = Phi(spec, Mathf.Clamp(guide, spec.Min, spec.Max));
                Line(p, At(p, spec.Length, gp), 4f);
                Line(At(p, spec.ArcRadius - 9f, gp), At(p, spec.ArcRadius + 9f, gp), 6f);
            }
            // The pivot
            Paint(AnatomyColors.Text);
            mesh.Fill(VectorPath.Ellipse(ellipse, p, new Vector2(8f, 8f)));

            Rect r = rectTransform.rect;
            float s = Mathf.Min(r.width, r.height) / Box;
            Vector2 o = new Vector2(r.center.x - Box / 2f * s, r.center.y + Box / 2f * s);
            var vert = UIVertex.simpleVert;
            for (int i = 0; i < mesh.VertexCount; i++)
            {
                Color c = palette[mesh.Tags[i]];
                c.a *= mesh.Cover[i] * color.a;
                vert.position = new Vector3(o.x + mesh.Points[i].x * s, o.y - mesh.Points[i].y * s, 0f);
                vert.color = c;
                vh.AddVert(vert);
            }
            for (int i = 0; i < mesh.Triangles.Count; i += 3) vh.AddTriangle(mesh.Triangles[i], mesh.Triangles[i + 1], mesh.Triangles[i + 2]);
        }
    }
}
