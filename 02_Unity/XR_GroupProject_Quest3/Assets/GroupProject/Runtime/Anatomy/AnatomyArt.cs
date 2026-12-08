using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace XRE.GroupProject.Anatomy
{
    public enum FigureView { Front, Back }
    public enum ArtLayer { Base, Muscle, Line, Bone, Glow, Highlight }
    public enum ArtKind { Fill, Stroke, Ellipse, Circle, Rect, Glow, Soft }

    // One shape of the drawing
    public sealed class ArtShape
    {
        public bool OnFront, OnBack;
        public ArtLayer Layer;
        public string Paint;
        public bool Half;
        public ArtKind Kind;
        public float Width;          // strokes
        public List<VectorPath.SubPath> Paths;
        public Vector2 Centre, Radii;   // ellipse, circle, glow
        public Rect Box;             // rectangle
        public float Corner;         // rectangle corner radius
        public int SourceLine;

        public bool On(FigureView v) => v == FigureView.Front ? OnFront : OnBack;
    }

    // The anatomy figures' drawing
    public static partial class AnatomyArt
    {
        public const float BoxWidth = 200f, BoxHeight = 520f;

        static List<ArtShape> shapes;

        public static IReadOnlyList<ArtShape> Shapes => shapes ??= Parse(Source);

        public static List<ArtShape> Parse(string source)
        {
            var list = new List<ArtShape>();
            var lines = source.Split('\n');
            for (int n = 0; n < lines.Length; n++)
            {
                string line = lines[n].Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                try { list.Add(ParseLine(line, n + 1)); }
                catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException || e is ArgumentException)
                {
                    throw new FormatException($"Anatomy drawing, line {n + 1}: {e.Message}");
                }
            }
            return list;
        }

        static ArtShape ParseLine(string line, int number)
        {
            var parts = line.Split(new[] { ' ', '\t' }, 6, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 5) throw new FormatException("too few fields");
            var s = new ArtShape { SourceLine = number, Paint = parts[2] };
            s.OnFront = parts[0].IndexOf('F') >= 0;
            s.OnBack = parts[0].IndexOf('B') >= 0;
            switch (parts[1])
            {
                case "base": s.Layer = ArtLayer.Base; break;
                case "musc": s.Layer = ArtLayer.Muscle; break;
                case "line": s.Layer = ArtLayer.Line; break;
                case "bone": s.Layer = ArtLayer.Bone; break;
                case "glow": s.Layer = ArtLayer.Glow; break;
                case "hi": s.Layer = ArtLayer.Highlight; break;
                default: throw new FormatException("unknown layer " + parts[1]);
            }
            if (parts[3] != "H" && parts[3] != "C") throw new FormatException("side must be H or C");
            s.Half = parts[3] == "H";
            string rest = parts.Length > 5 ? parts[5] : "";
            switch (parts[4])
            {
                case "fill":
                    s.Kind = ArtKind.Fill;
                    s.Paths = VectorPath.Parse(rest);
                    break;
                case "stroke":
                case "soft":
                {
                    s.Kind = parts[4] == "soft" ? ArtKind.Soft : ArtKind.Stroke;
                    var wp = rest.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                    s.Width = F(wp[0]);
                    s.Paths = VectorPath.Parse(wp[1]);
                    break;
                }
                case "ellipse":
                case "glow":
                {
                    var a = Numbers(rest, 4);
                    s.Kind = parts[4] == "glow" ? ArtKind.Glow : ArtKind.Ellipse;
                    s.Centre = new Vector2(a[0], a[1]);
                    s.Radii = new Vector2(a[2], a[3]);
                    break;
                }
                case "circle":
                {
                    var a = Numbers(rest, 3);
                    s.Kind = ArtKind.Circle;
                    s.Centre = new Vector2(a[0], a[1]);
                    s.Radii = new Vector2(a[2], a[2]);
                    break;
                }
                case "rect":
                {
                    var a = Numbers(rest, 5);
                    s.Kind = ArtKind.Rect;
                    s.Box = new Rect(a[0], a[1], a[2], a[3]);
                    s.Corner = a[4];
                    break;
                }
                default:
                    throw new FormatException("unknown shape " + parts[4]);
            }
            if ((s.Kind == ArtKind.Fill || s.Kind == ArtKind.Stroke || s.Kind == ArtKind.Soft) && (s.Paths == null || s.Paths.Count == 0))
                throw new FormatException("empty path");
            return s;
        }

        static float F(string t) => float.Parse(t, NumberStyles.Float, CultureInfo.InvariantCulture);

        static float[] Numbers(string text, int count)
        {
            var t = text.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (t.Length < count) throw new FormatException($"{count} numbers expected");
            var a = new float[count];
            for (int i = 0; i < count; i++) a[i] = F(t[i]);
            return a;
        }

        public const float GlowSpread = 1.7f;

        // Adds a shape to a mesh, in box units, mirrored for the right side
        public static void Draw(ArtShape s, bool mirror, VectorMesh mesh)
        {
            switch (s.Kind)
            {
                case ArtKind.Fill:
                    foreach (var p in s.Paths) mesh.Fill(Mirror(p.Points, mirror), s.Layer != ArtLayer.Muscle);
                    break;
                case ArtKind.Stroke:
                    foreach (var p in s.Paths) mesh.Stroke(Mirror(p.Points, mirror), p.Closed, s.Width);
                    break;
                case ArtKind.Soft:
                {
                    float keep = mesh.Feather;
                    mesh.Feather = s.Width;
                    foreach (var p in s.Paths) mesh.Fill(Mirror(p.Points, mirror));
                    mesh.Feather = keep;
                    break;
                }
                case ArtKind.Ellipse:
                case ArtKind.Circle:
                    mesh.Fill(VectorPath.Ellipse(M(s.Centre, mirror), s.Radii));
                    break;
                case ArtKind.Rect:
                {
                    var pts = VectorPath.RoundedRect(s.Box.x, s.Box.y, s.Box.width, s.Box.height, s.Corner, 4);
                    mesh.Fill(Mirror(pts, mirror));
                    break;
                }
                case ArtKind.Glow:
                    mesh.Glow(M(s.Centre, mirror), s.Radii * GlowSpread);
                    break;
            }
        }

        // The outline of a muscle shape, for its separation line
        public static void Outline(ArtShape s, bool mirror, VectorMesh mesh, float width)
        {
            if (s.Kind != ArtKind.Fill) return;
            foreach (var p in s.Paths) mesh.Stroke(Mirror(p.Points, mirror), true, width);
        }

        static Vector2 M(Vector2 p, bool mirror) => mirror ? new Vector2(BoxWidth - p.x, p.y) : p;

        static List<Vector2> Mirror(List<Vector2> pts, bool mirror)
        {
            if (!mirror) return pts;
            var o = new List<Vector2>(pts.Count);
            foreach (var p in pts) o.Add(M(p, true));
            return o;
        }
    }

    // Colour slots of the figures
    public static class AnatomySlots
    {
        public const int Body = 0, Separation = 1, Dark = 2, Bone = 3, BoneShade = 4, Tissue = 5, FixedCount = 6;

        public static int Muscle(MuscleGroup g, int side) => FixedCount + side * MuscleModel.GroupCount + (int)g;
        public static int Region(BoneRegion r, int side) => FixedCount + 3 * MuscleModel.GroupCount + side * MuscleModel.RegionCount + (int)r;
        public static int Glow(BoneRegion r, int side) => FixedCount + 3 * MuscleModel.GroupCount + (3 + side) * MuscleModel.RegionCount + (int)r;
        public static int Outline(MuscleGroup g, int side) => FixedCount + 3 * MuscleModel.GroupCount + 6 * MuscleModel.RegionCount + side * MuscleModel.GroupCount + (int)g;
        public static int Count => FixedCount + 6 * MuscleModel.GroupCount + 6 * MuscleModel.RegionCount;

        // Slot of a paint name on a side, or -1 for an unknown name
        public static int Resolve(string paint, int side)
        {
            switch (paint)
            {
                case "body": return Body;
                case "sep": return Separation;
                case "dark": return Dark;
                case "bone": return Bone;
                case "boneshade": return BoneShade;
                case "tissue": return Tissue;
            }
            if (paint.Length > 2 && paint[1] == '.' && (paint[0] == 'b' || paint[0] == 'g'))
            {
                if (!MuscleModel.TryParseRegion(paint.Substring(2), out var r)) return -1;
                if (MuscleModel.IsCentreRegion(r)) side = 2;
                return paint[0] == 'b' ? Region(r, side) : Glow(r, side);
            }
            return MuscleModel.TryParseArtName(paint, out var g) ? Muscle(g, side) : -1;
        }
    }
}
