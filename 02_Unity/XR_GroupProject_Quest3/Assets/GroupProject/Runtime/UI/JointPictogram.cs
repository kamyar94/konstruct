using System.Collections.Generic;
using UnityEngine;
using XRE.GroupProject.Anatomy;

namespace XRE.GroupProject
{
    // The angle dial
    public static class JointPictogram
    {
        public const float Box = 112f;

        // Strokes of the drawing, in the 112-unit box
        public const float FixedWidth = 10f, MovingWidth = 12f, ArcWidth = 10f, ActiveArcWidth = 14f, ArcAlpha = 0.55f;

        public enum End { None, Head, Foot }

        public readonly struct Band
        {
            public readonly float From, To;
            public readonly UiTone Tone;
            public Band(float from, float to, UiTone tone) { From = from; To = to; Tone = tone; }
        }

        public sealed class Spec
        {
            public string Name;
            public Vector2 Pivot;
            public float FixedDeg, FixedLength, FixedDx;   // the part that stays
            public float Length, Radius;                    // the moving part and the arc
            public float ZeroDeg, Direction;
            public float Min, Max;
            public End End;
            public Band[] Bands;
            public string ZeroText;
            public bool FollowsGuide;                       // the knee
            public AngleDial.Spec Dial;
        }

        public static readonly Spec Back = new Spec
        {
            Name = "Back bend", Pivot = new Vector2(40, 84), FixedDeg = 90, FixedLength = 24, Length = 64, Radius = 44,
            ZeroDeg = -90, Direction = 1, Min = -30, Max = 100, End = End.Head, ZeroText = "0° upright", Dial = AngleDial.BackBend,
            Bands = new[] { new Band(-30, -20, UiTone.Caution), new Band(-20, 20, UiTone.Safe), new Band(20, 60, UiTone.Caution), new Band(60, 100, UiTone.High) },
        };

        public static readonly Spec Knee = new Spec
        {
            Name = "Knee", Pivot = new Vector2(64, 52), FixedDeg = -90, FixedLength = 44, Length = 48, Radius = 30,
            ZeroDeg = 90, Direction = 1, Min = 0, Max = 150, End = End.Foot, ZeroText = "0° straight", FollowsGuide = true, Dial = AngleDial.Knee,
            Bands = new[] { new Band(0, 30, UiTone.Safe), new Band(30, 60, UiTone.Caution), new Band(60, 150, UiTone.High) },
        };

        public static readonly Spec Neck = new Spec
        {
            Name = "Neck", Pivot = new Vector2(56, 72), FixedDeg = 90, FixedLength = 36, Length = 36, Radius = 26,
            ZeroDeg = -90, Direction = 1, Min = -30, Max = 60, End = End.Head, ZeroText = "0° upright", Dial = AngleDial.Neck,
            Bands = new[] { new Band(-30, -5, UiTone.Caution), new Band(-5, 20, UiTone.Safe), new Band(20, 60, UiTone.Caution) },
        };

        public static readonly Spec Arms = new Spec
        {
            Name = "Upper arms", Pivot = new Vector2(44, 56), FixedDeg = 90, FixedLength = 52, FixedDx = -6, Length = 52, Radius = 36,
            ZeroDeg = 90, Direction = -1, Min = -30, Max = 180, End = End.None, ZeroText = "0° arms down", Dial = AngleDial.UpperArms,
            Bands = new[] { new Band(-30, 45, UiTone.Safe), new Band(45, 90, UiTone.Caution), new Band(90, 180, UiTone.High) },
        };

        // The knee's bands around a guide angle
        static readonly Dictionary<int, Band[]> kneeBands = new Dictionary<int, Band[]>();

        public static Band[] KneeBandsAround(float guide)
        {
            int key = Mathf.RoundToInt(Mathf.Clamp(guide, -90f, 240f));
            if (kneeBands.TryGetValue(key, out var known)) return known;
            float g = key;
            var raw = new[]
            {
                new Band(0, g - 30, UiTone.High), new Band(g - 30, g - 15, UiTone.Caution), new Band(g - 15, g + 15, UiTone.Safe),
                new Band(g + 15, g + 30, UiTone.Caution), new Band(g + 30, 150, UiTone.High),
            };
            var list = new List<Band>(5);
            foreach (var b in raw)
            {
                float from = Mathf.Max(0f, b.From), to = Mathf.Min(150f, b.To);
                if (to > from) list.Add(new Band(from, to, b.Tone));
            }
            var bands = list.ToArray();
            kneeBands[key] = bands;
            return bands;
        }

        public static Band[] BandsOf(Spec spec, float? guide) => spec.FollowsGuide && guide.HasValue ? KneeBandsAround(guide.Value) : spec.Bands;

        public static UiTone ToneOf(Band[] bands, float value)
        {
            foreach (var b in bands) if (value >= b.From && value <= b.To) return b.Tone;
            return UiTone.High;
        }

        // The tone of a value on a dial, with the guide when there is one
        public static UiTone ToneOf(Spec spec, float value, float? guide)
        {
            float v = Mathf.Clamp(value, spec.Min, spec.Max);
            if (spec.FollowsGuide && guide.HasValue) return UiKit.ToneOf(MuscleModel.KneeMatchBand(v, guide.Value));
            if (spec.Dial != null) return UiKit.ToneOf(AngleDial.BandOf(spec.Dial, v, float.NaN));
            return ToneOf(spec.Bands, v);
        }

        public static float DegreesOf(Spec spec, float angle) => spec.ZeroDeg + spec.Direction * Mathf.Clamp(angle, spec.Min, spec.Max);

        // Where the moving part ends for an angle, in the 112-unit box
        public static Vector2 TipOf(Spec spec, float angle) => UiShapes.OnCircle(spec.Pivot, spec.Length, DegreesOf(spec, angle));

        public static void Draw(UiShapes g, Spec spec, float? value, float? guide, UiTone? tone = null)
        {
            g.Design = new Vector2(Box, Box);
            g.Clear();
            var bands = BandsOf(spec, guide);
            bool has = value.HasValue;
            float v = has ? Mathf.Clamp(value.Value, spec.Min, spec.Max) : 0f;
            UiTone current = has ? tone ?? ToneOf(spec, v, guide) : UiTone.Resting;
            foreach (var b in bands)
            {
                bool on = has && v >= b.From && v <= b.To && b.Tone == current;
                Color c = UiKit.ToneColor(b.Tone);
                if (!on) c.a = ArcAlpha;
                g.Arc(spec.Pivot, spec.Radius, DegreesOf(spec, b.From), DegreesOf(spec, b.To), on ? ActiveArcWidth : ArcWidth, c);
            }
            var fixedFrom = spec.Pivot + new Vector2(spec.FixedDx, 0f);
            g.Line(fixedFrom, UiShapes.OnCircle(fixedFrom, spec.FixedLength, spec.FixedDeg), FixedWidth, UiKit.Faint);
            Color col = has ? UiKit.ToneColor(current) : UiKit.Resting;
            float deg = DegreesOf(spec, v);
            Vector2 tip = UiShapes.OnCircle(spec.Pivot, spec.Length, deg);
            g.Line(spec.Pivot, tip, MovingWidth, col);
            if (spec.End == End.Head) g.Disc(tip, 10f, col);
            if (spec.End == End.Foot) g.Line(tip, UiShapes.OnCircle(tip, 12f, deg - 90f), 8f, col);
            if (has && guide.HasValue)
            {
                float gd = DegreesOf(spec, guide.Value);
                g.Line(spec.Pivot, UiShapes.OnCircle(spec.Pivot, spec.Length, gd), 4f, UiKit.Reference);
                g.Line(UiShapes.OnCircle(spec.Pivot, spec.Radius - 10f, gd), UiShapes.OnCircle(spec.Pivot, spec.Radius + 10f, gd), 6f, UiKit.Reference);
            }
            g.Disc(spec.Pivot, 8f, UiKit.Text);
            g.Commit();
        }
    }
}
