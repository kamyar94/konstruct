using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using XRE.GroupProject.Anatomy;

namespace XRE.GroupProject.Tests
{
    // The anatomy view of the posture display
    public class AnatomyTests
    {
        [Test]
        public void DrawingParsesAndEveryPaintIsKnown()
        {
            var shapes = AnatomyArt.Shapes;
            Assert.Greater(shapes.Count, 100);
            foreach (var s in shapes)
            {
                Assert.IsTrue(s.OnFront || s.OnBack, $"line {s.SourceLine} is on a figure");
                for (int side = 0; side < 3; side++)
                    Assert.GreaterOrEqual(AnatomySlots.Resolve(s.Paint, side), 0, $"paint {s.Paint} on line {s.SourceLine}");
            }
        }

        [Test]
        public void EveryMuscleGroupIsDrawnAndOnTheRightFigures()
        {
            var front = new HashSet<string>(AnatomyArt.Shapes.Where(s => s.Layer == ArtLayer.Muscle && s.OnFront).Select(s => s.Paint));
            var back = new HashSet<string>(AnatomyArt.Shapes.Where(s => s.Layer == ArtLayer.Muscle && s.OnBack).Select(s => s.Paint));
            foreach (var link in MuscleModel.Table)
                Assert.IsTrue(front.Contains(link.ArtName) || back.Contains(link.ArtName), $"{link.Group} is drawn");
            foreach (var name in new[] { "neck", "pectorals", "biceps", "abdominals", "quadriceps", "shins", "deltoids", "forearms" })
                Assert.IsTrue(front.Contains(name), name + " on the front");
            foreach (var name in new[] { "trapezius", "latissimus", "erectors", "gluteals", "hamstrings", "calves", "triceps", "deltoids" })
                Assert.IsTrue(back.Contains(name), name + " on the back");
        }

        [Test]
        public void EveryBoneRegionIsDrawnOnBothFigures()
        {
            foreach (BoneRegion r in Enum.GetValues(typeof(BoneRegion)))
                foreach (var view in new[] { FigureView.Front, FigureView.Back })
                {
                    string name = AnatomySlots.Resolve("b." + RegionName(r), 0) >= 0 ? "b." + RegionName(r) : null;
                    Assert.IsNotNull(name);
                    Assert.IsTrue(AnatomyArt.Shapes.Any(s => s.On(view) && s.Layer == ArtLayer.Bone && s.Paint == name), $"{r} on the {view} skeleton");
                    Assert.IsTrue(AnatomyArt.Shapes.Any(s => s.On(view) && s.Layer == ArtLayer.Glow && s.Paint == "g." + RegionName(r)), $"{r} glows on the {view}");
                }
        }

        static string RegionName(BoneRegion r) =>
            r == BoneRegion.CervicalSpine ? "neck" : r == BoneRegion.LumbarSpine ? "lumbar" : r.ToString().ToLowerInvariant();

        [Test]
        public void EveryFilledShapeTriangulatesToItsArea()
        {
            int checkedShapes = 0;
            foreach (var s in AnatomyArt.Shapes.Where(s => s.Kind == ArtKind.Fill || s.Kind == ArtKind.Soft))
                foreach (var p in s.Paths)
                {
                    var pts = new List<Vector2>(p.Points);
                    if (VectorPath.SignedArea(pts) < 0f) pts.Reverse();
                    var tris = new List<int>();
                    Assert.IsTrue(VectorMesh.Triangulate(pts, tris), $"line {s.SourceLine}");
                    float area = Mathf.Abs(VectorPath.SignedArea(pts)), sum = VectorMesh.TriangleArea(pts, tris);
                    Assert.AreEqual(area, sum, 0.01f * area + 0.05f, $"triangles cover the outline of line {s.SourceLine}");
                    checkedShapes++;
                }
            Assert.Greater(checkedShapes, 60);
        }

        [Test]
        public void TriangulationHandlesAConcaveOutline()
        {
            var pts = new List<Vector2> { new Vector2(0, 0), new Vector2(4, 0), new Vector2(4, 1), new Vector2(1, 1), new Vector2(1, 3), new Vector2(0, 3) };
            if (VectorPath.SignedArea(pts) < 0f) pts.Reverse();
            var tris = new List<int>();
            Assert.IsTrue(VectorMesh.Triangulate(pts, tris));
            Assert.AreEqual(4 * 3, tris.Count, "n - 2 triangles");
            Assert.AreEqual(6f, VectorMesh.TriangleArea(pts, tris), 1e-4f);
        }

        [Test]
        public void FigureMeshesFitOneUiMeshAndCarryEverySlotTheyNeed()
        {
            foreach (var view in new[] { FigureView.Front, FigureView.Back })
                foreach (var layer in new[] { AnatomyFigure.Layer.Skeleton, AnatomyFigure.Layer.Muscles, AnatomyFigure.Layer.Focus })
                {
                    var mesh = AnatomyFigure.Build(view, layer, out var shade);
                    Assert.Greater(mesh.VertexCount, 1000, $"{view} {layer}");
                    Assert.Less(mesh.VertexCount, 65000, "one UI mesh holds it");
                    Assert.AreEqual(mesh.VertexCount, shade.Length);
                    Assert.AreEqual(0, mesh.Triangles.Count % 3);
                    Assert.IsTrue(mesh.Triangles.All(i => i >= 0 && i < mesh.VertexCount));
                    Assert.IsTrue(mesh.Tags.All(t => t >= 0 && t < AnatomySlots.Count));
                    Assert.IsTrue(mesh.Points.All(p => p.x > -10f && p.x < 210f && p.y > -10f && p.y < 530f), "inside the box");
                }
            var frontMuscles = AnatomyFigure.Build(FigureView.Front, AnatomyFigure.Layer.Muscles, out _);
            Assert.IsTrue(frontMuscles.Tags.Contains(AnatomySlots.Muscle(MuscleGroup.Quadriceps, 0)), "the left quadriceps");
            Assert.IsTrue(frontMuscles.Tags.Contains(AnatomySlots.Muscle(MuscleGroup.Quadriceps, 1)), "the right quadriceps, mirrored");
            var focus = AnatomyFigure.Build(FigureView.Back, AnatomyFigure.Layer.Focus, out _);
            Assert.IsTrue(focus.Tags.Contains(AnatomySlots.Outline(MuscleGroup.Hamstrings, 0)), "the left hamstrings can be outlined");
            Assert.IsTrue(focus.Tags.All(t => t >= AnatomySlots.Outline(0, 0)), "the focus layer holds only outlines");
        }

        // The muscles are sculpted full masses
        [Test]
        public void MusclesHaveBelliesAndTheThighItsHeads()
        {
            var muscles = AnatomyArt.Shapes.Where(s => s.Layer == ArtLayer.Muscle).ToList();
            var bellies = AnatomyArt.Shapes.Where(s => s.Layer == ArtLayer.Highlight).ToList();
            Assert.Greater(bellies.Count, muscles.Count / 2, "most muscles carry a belly highlight");
            Assert.IsTrue(bellies.All(b => b.Kind == ArtKind.Soft && b.Width > 0f), "bellies fade out toward the edges");
            foreach (var b in bellies)
                Assert.IsTrue(MuscleModel.TryParseArtName(b.Paint, out _), $"the belly on line {b.SourceLine} takes its muscle's colour");
            Assert.AreEqual(3, muscles.Count(s => s.OnFront && s.Paint == "quadriceps"), "vastus lateralis, rectus femoris and vastus medialis");
            Assert.AreEqual(1, muscles.Count(s => s.OnFront && s.Paint == "adductors"), "one adductor wedge; the sartorius is a line");
            Assert.GreaterOrEqual(muscles.Count(s => s.OnBack && s.Paint == "calves"), 3, "two heads of the calf over the soleus");

            var tissue = Crossing(FigureView.Front, 300f, ArtLayer.Base).Where(c => c.paint == "tissue" && c.from < 80f && c.to > 80f).ToList();
            Assert.AreEqual(1, tissue.Count);
            float thigh = tissue[0].to - tissue[0].from;
            var across = Crossing(FigureView.Front, 300f, ArtLayer.Muscle).Where(c => c.from > tissue[0].from - 1f && c.to < tissue[0].to + 1f).ToList();
            Assert.AreEqual(3, across.Count, "vastus lateralis, rectus femoris and the adductors");
            Assert.IsTrue(across.All(c => c.to - c.from > 0.2f * thigh), "each a readable mass, not a sliver");
            Assert.AreEqual("quadriceps", across[0].paint);
            Assert.AreEqual(0.4f, (across[0].to - across[0].from) / thigh, 0.05f, "the vastus lateralis");

            // No dark tissue shows between neighbours
            NoTissueBetween(FigureView.Front, 300f, 80f);
            NoTissueBetween(FigureView.Front, 345f, 80f);
            NoTissueBetween(FigureView.Front, 410f, 80f);
            NoTissueBetween(FigureView.Back, 230f, 90f);

            var knee = Crossing(FigureView.Front, 372f, ArtLayer.Base).First(c => c.paint == "tissue" && c.from < 80f && c.to > 80f);
            float shin = Crossing(FigureView.Front, 410f, ArtLayer.Muscle).Where(c => c.from > 60f && c.to < 100f).Sum(c => c.to - c.from);
            Assert.GreaterOrEqual(shin, 0.7f * (knee.to - knee.from));
            var bone = Crossing(FigureView.Front, 410f, ArtLayer.Base).Where(c => c.paint == "body" && c.from > 60f && c.to < 100f).ToList();
            Assert.AreEqual(1, bone.Count, "the shin bone shows in the body colour");
            Assert.Less(bone[0].to - bone[0].from, 4f);

            var waist = Crossing(FigureView.Back, 230f, ArtLayer.Muscle).Where(c => c.paint == "erectors").ToList();
            Assert.AreEqual(1, waist.Count);
            Assert.AreEqual(26f, 100f - waist[0].from, 3f, "out to the latissimus");
            Assert.IsTrue(Crossing(FigureView.Back, 230f, ArtLayer.Base).Any(c => c.paint == "body" && c.to > 99.5f && waist[0].to > c.from - 0.5f),
                "the fascia diamond lies on the spine beside them");

            Assert.GreaterOrEqual(AnatomyFigure.TrunkSeparationWidth * 1.31f, 3f, "at least 3 display units on the trunk");
            Assert.AreEqual(1.6f, AnatomyFigure.LimbSeparationWidth, 1e-5f);
            Assert.AreEqual(AnatomyFigure.LimbSeparationWidth, AnatomyFigure.SeparationWidthOf(MuscleGroup.Quadriceps));
            Assert.AreEqual(AnatomyFigure.LimbSeparationWidth, AnatomyFigure.SeparationWidthOf(MuscleGroup.Calves));
            Assert.AreEqual(AnatomyFigure.TrunkSeparationWidth, AnatomyFigure.SeparationWidthOf(MuscleGroup.ErectorSpinae));
            Assert.AreEqual(AnatomyFigure.TrunkSeparationWidth, AnatomyFigure.SeparationWidthOf(MuscleGroup.Pectorals));
        }

        static List<(float from, float to, string paint)> Crossing(FigureView view, float y, ArtLayer layer)
        {
            var spans = new List<(float from, float to, string paint)>();
            foreach (var s in AnatomyArt.Shapes)
            {
                if (!s.On(view) || s.Layer != layer || s.Kind != ArtKind.Fill || !s.Half) continue;
                foreach (var p in s.Paths)
                {
                    var xs = new List<float>();
                    for (int i = 0; i < p.Points.Count; i++)
                    {
                        Vector2 a = p.Points[i], b = p.Points[(i + 1) % p.Points.Count];
                        if ((a.y <= y) != (b.y <= y)) xs.Add(a.x + (y - a.y) / (b.y - a.y) * (b.x - a.x));
                    }
                    xs.Sort();
                    for (int i = 0; i + 1 < xs.Count; i += 2) spans.Add((xs[i], xs[i + 1], s.Paint));
                }
            }
            spans.Sort((a, b) => a.from.CompareTo(b.from));
            return spans;
        }

        static void NoTissueBetween(FigureView view, float y, float x)
        {
            var body = Crossing(view, y, ArtLayer.Base).First(c => c.paint == "tissue" && c.from < x && c.to > x);
            var cover = Crossing(view, y, ArtLayer.Muscle).Concat(Crossing(view, y, ArtLayer.Base).Where(c => c.paint == "body"))
                .Where(c => c.to > body.from && c.from < body.to).OrderBy(c => c.from).ToList();
            float reached = body.from;
            foreach (var c in cover)
            {
                Assert.LessOrEqual(c.from - reached, 0.5f, $"{view} figure at y {y}: dark tissue shows from x {reached:F1} to {c.from:F1}");
                reached = Mathf.Max(reached, c.to);
            }
            Assert.LessOrEqual(body.to - reached, 0.5f, $"{view} figure at y {y}: dark tissue shows from x {reached:F1} to the edge");
        }

        // A muscle's lit belly keeps the muscle's hue
        [Test]
        public void ABellyKeepsItsMusclesHue()
        {
            foreach (var band in new[] { Band.Good, Band.Warn, Band.Bad })
                foreach (float involvement in new[] { 0.4f, 0.7f, 1f })
                {
                    Color muscle = AnatomyColors.Muscle(involvement, band);
                    Color belly = AnatomyFigure.Lit(muscle, AnatomyFigure.HighlightGain);
                    Color.RGBToHSV(muscle, out float h0, out _, out float v0);
                    Color.RGBToHSV(belly, out float h1, out _, out float v1);
                    Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(h0 * 360f, h1 * 360f)), 3f, $"{band} at {involvement} keeps its hue");
                    Assert.GreaterOrEqual(v1, v0 - 1e-5f, "and is no darker");
                    Assert.LessOrEqual(Mathf.Max(belly.r, Mathf.Max(belly.g, belly.b)), 1f);
                }
            Color amber = AnatomyFigure.Lit(AnatomyColors.Caution, AnatomyFigure.HighlightGain);
            Assert.AreEqual(1f, amber.r, 1e-4f, "about #FFC145");
            Assert.AreEqual(0xC1 / 255f, amber.g, 1.5f / 255f);
            Assert.AreEqual(0x45 / 255f, amber.b, 1.5f / 255f);
        }

        [Test]
        public void TheRightHalfMirrorsTheLeft()
        {
            var mesh = AnatomyFigure.Build(FigureView.Back, AnatomyFigure.Layer.Muscles, out _);
            Vector2 Centre(int slot)
            {
                var pts = Enumerable.Range(0, mesh.VertexCount).Where(i => mesh.Tags[i] == slot).Select(i => mesh.Points[i]).ToList();
                return new Vector2(pts.Average(p => p.x), pts.Average(p => p.y));
            }
            Vector2 l = Centre(AnatomySlots.Muscle(MuscleGroup.Gluteals, 0)), r = Centre(AnatomySlots.Muscle(MuscleGroup.Gluteals, 1));
            Assert.Less(l.x, 100f, "the learner's left is on the left");
            Assert.AreEqual(200f - l.x, r.x, 0.01f);
            Assert.AreEqual(l.y, r.y, 0.01f);
        }

        [Test]
        public void PathsReadRelativeAndShorthandCommands()
        {
            var a = VectorPath.Parse("M10,10 h5 v5 l-5,0 z");
            Assert.AreEqual(1, a.Count);
            Assert.IsTrue(a[0].Closed);
            CollectionAssert.AreEqual(new[] { new Vector2(10, 10), new Vector2(15, 10), new Vector2(15, 15), new Vector2(10, 15) }, a[0].Points);
            var b = VectorPath.Parse("M0,0 C0,10 10,10 10,0 S20,-10 20,0 M30,0 L31,1");
            Assert.AreEqual(2, b.Count);
            Assert.AreEqual(new Vector2(20, 0), b[0].Points[b[0].Points.Count - 1]);
            Assert.IsFalse(b[0].Closed);
            Assert.Throws<FormatException>(() => VectorPath.Parse("M0,0 X5,5"));
        }

        [Test]
        public void TheTableNamesEachGroupOnceWithItsJoints()
        {
            Assert.AreEqual(MuscleModel.GroupCount, MuscleModel.Table.Length);
            for (int i = 0; i < MuscleModel.Table.Length; i++)
            {
                var link = MuscleModel.Table[i];
                Assert.AreEqual((MuscleGroup)i, link.Group, "in the order of the groups");
                Assert.AreNotEqual(Driver.None, link.Drivers, link.Group + " has a driver");
                Assert.IsNotEmpty(link.LeftJoints);
                Assert.AreEqual(link.LeftJoints.Length, link.RightJoints.Length);
                Assert.IsTrue(link.LeftJoints.Concat(link.RightJoints).All(j => j >= 0 && j < KJ.Count));
                Assert.IsTrue(MuscleModel.TryParseArtName(link.ArtName, out var g) && g == link.Group);
                Assert.IsFalse(string.IsNullOrEmpty(link.Label));
            }
            Assert.Contains(KJ.KneeLeft, MuscleModel.Of(MuscleGroup.Quadriceps).LeftJoints);
            Assert.Contains(KJ.KneeRight, MuscleModel.Of(MuscleGroup.Quadriceps).RightJoints);
            Assert.Contains(KJ.HipLeft, MuscleModel.Of(MuscleGroup.Gluteals).LeftJoints);
            Assert.Contains(KJ.SpineBase, MuscleModel.Of(MuscleGroup.ErectorSpinae).LeftJoints);
            Assert.Contains(KJ.ShoulderRight, MuscleModel.Of(MuscleGroup.Deltoids).RightJoints);
            Assert.Contains(KJ.ElbowLeft, MuscleModel.Of(MuscleGroup.Biceps).LeftJoints);
        }

        static PostureInput Base()
        {
            var p = new PostureInput { HasBody = true, TrunkFlexion = 10, TrunkSideBend = 2, TrunkTwist = 2, NeckFlexion = 5 };
            for (int s = 0; s < 2; s++)
            {
                p.UpperArmFlexion[s] = 20; p.ElbowFlexion[s] = 30; p.HipFlexion[s] = 30; p.KneeFlexion[s] = 20;
            }
            return p;
        }

        static void Push(PostureInput p, Driver d)
        {
            switch (d)
            {
                case Driver.TrunkFlexion: p.TrunkFlexion = 70; break;
                case Driver.SideBendOrTwist: p.TrunkSideBend = 25; break;
                case Driver.NeckFlexion: p.NeckFlexion = 35; break;
                case Driver.Holding: p.Holding = true; break;
                default:
                    for (int s = 0; s < 2; s++)
                    {
                        if (d == Driver.UpperArmFlexion) p.UpperArmFlexion[s] = 100;
                        if (d == Driver.ElbowFlexion) p.ElbowFlexion[s] = 80;
                        if (d == Driver.HipFlexion) p.HipFlexion[s] = 85;
                        if (d == Driver.KneeFlexion) p.KneeFlexion[s] = 85;
                    }
                    break;
            }
        }

        // Every group responds to exactly the drivers the table gives it
        [Test]
        public void EachGroupRespondsToExactlyItsDrivers()
        {
            var baseModel = new MuscleModel { Hysteresis = false };
            baseModel.Evaluate(Base());
            foreach (Driver d in Enum.GetValues(typeof(Driver)))
            {
                if (d == Driver.None) continue;
                var p = Base();
                Push(p, d);
                var m = new MuscleModel { Hysteresis = false };
                m.Evaluate(p);
                foreach (var link in MuscleModel.Table)
                    for (int side = 0; side < 2; side++)
                    {
                        bool changed = Mathf.Abs(m.InvolvementOf(link.Group, side) - baseModel.InvolvementOf(link.Group, side)) > 1e-4f ||
                                       m.BandOf(link.Group, side) != baseModel.BandOf(link.Group, side);
                        Assert.AreEqual((link.Drivers & d) != 0, changed, $"{link.Group} and {d}");
                    }
            }
        }

        [Test]
        public void SidesAreKeptApart()
        {
            var p = Base();
            p.KneeFlexion[1] = 95;
            var m = new MuscleModel { Hysteresis = false };
            m.Evaluate(p);
            Assert.Greater(m.InvolvementOf(MuscleGroup.Quadriceps, 1), m.InvolvementOf(MuscleGroup.Quadriceps, 0) + 0.5f, "the right thigh works");
            Assert.AreEqual(Band.Bad, m.BandOf(MuscleGroup.Quadriceps, 1));
            Assert.AreEqual(Band.Good, m.BandOf(MuscleGroup.Quadriceps, 0));
            Assert.AreEqual(Band.Bad, m.BandOf(MuscleGroup.Quadriceps, 2), "the centre takes the worse side");
            Assert.AreEqual(Band.Bad, m.RegionBandOf(BoneRegion.Knee, 1));
            Assert.AreEqual(Band.Good, m.RegionBandOf(BoneRegion.Knee, 0));
        }

        [Test]
        public void StandingRestsAlmostEverything()
        {
            var m = new MuscleModel { Hysteresis = false };
            m.Evaluate(PostureInput.Moment("standing"));
            int lit = 0;
            for (int g = 0; g < MuscleModel.GroupCount; g++)
                if (m.Involvement[0, g] >= MuscleModel.RestingBelow) lit++;
            Assert.LessOrEqual(lit, 2, "at most a couple of helpers light up while standing");
            Assert.AreEqual(Band.Neutral, m.RegionBandOf(BoneRegion.LumbarSpine, 2));
            Assert.AreEqual(Band.Neutral, m.RegionBandOf(BoneRegion.Knee, 0));
        }

        [Test]
        public void ASquatLightsTheLegsGreenAndTheLowerBackDimly()
        {
            var m = new MuscleModel { Hysteresis = false };
            m.Evaluate(PostureInput.Moment("squat"));
            foreach (var g in new[] { MuscleGroup.Quadriceps, MuscleGroup.Gluteals })
                for (int s = 0; s < 2; s++)
                {
                    Assert.AreEqual(Band.Good, m.BandOf(g, s), g + " safe: the knees follow the guide");
                    Assert.Greater(m.InvolvementOf(g, s), 0.9f, g + " works hard");
                }
            Assert.AreEqual(Band.Good, m.BandOf(MuscleGroup.Calves, 0));
            Assert.Greater(m.InvolvementOf(MuscleGroup.Calves, 0), 0.5f);
            float low = m.InvolvementOf(MuscleGroup.ErectorSpinae, 0);
            Assert.Greater(low, MuscleModel.RestingBelow, "the lower back works a little");
            Assert.Less(low, 0.5f);
            Color quad = AnatomyColors.Muscle(m.InvolvementOf(MuscleGroup.Quadriceps, 0), Band.Good);
            Color back = AnatomyColors.Muscle(low, m.BandOf(MuscleGroup.ErectorSpinae, 0));
            Assert.Greater(quad.g, back.g, "the thighs are a brighter green than the lower back");
        }

        [Test]
        public void AStoopTurnsTheBackChainRedAndRestsTheThighs()
        {
            var m = new MuscleModel { Hysteresis = false };
            m.Evaluate(PostureInput.Moment("stoop"));
            foreach (var g in new[] { MuscleGroup.ErectorSpinae, MuscleGroup.Gluteals, MuscleGroup.Hamstrings })
                Assert.AreEqual(Band.Bad, m.BandOf(g, 0), g + " high");
            Assert.Less(m.InvolvementOf(MuscleGroup.Quadriceps, 0), MuscleModel.RestingBelow, "the quadriceps rest");
            Assert.AreEqual(Band.Bad, m.RegionBandOf(BoneRegion.LumbarSpine, 2), "the lumbar spine is strained");
            Assert.AreEqual(Band.Neutral, m.RegionBandOf(BoneRegion.Knee, 0), "straight knees carry nothing");
            Assert.AreEqual(Band.Bad, AngleDial.BandOf(AngleDial.Knee, 10f, 90f), "the knee dial is far from the guide");
        }

        // Only the main movers glow
        [Test]
        public void InASquatOnlyTheMainMoversGlow()
        {
            var m = new MuscleModel { Hysteresis = false };
            m.Evaluate(PostureInput.Moment("squat"));
            float rest = AnatomyColors.Luminance(AnatomyColors.Resting);
            float Lift(MuscleGroup g) => Mathf.Abs(AnatomyColors.Luminance(AnatomyColors.Muscle(m.InvolvementOf(g, 0), m.BandOf(g, 0))) - rest);
            float helpers = Mathf.Max(Lift(MuscleGroup.Abdominals), Lift(MuscleGroup.Biceps));
            foreach (var g in new[] { MuscleGroup.Quadriceps, MuscleGroup.Gluteals })
                Assert.GreaterOrEqual(Lift(g), 2f * helpers, g + " glows against the helpers");
            Assert.Greater(Lift(MuscleGroup.Quadriceps), 0.2f);
        }

        // The abdominals and the obliques follow one formula, the one the avatar's heat map uses
        [Test]
        public void AbdominalsAndObliquesAgreeWithTheAvatar()
        {
            var p = Base();
            p.TrunkFlexion = 0f;
            p.TrunkSideBend = 0f;
            p.TrunkTwist = 20f;
            var m = new MuscleModel { Hysteresis = false };
            m.Evaluate(p);
            Assert.AreEqual(20f / 30f, m.InvolvementOf(MuscleGroup.Abdominals, 0), 1e-4f);
            Assert.AreEqual(m.InvolvementOf(MuscleGroup.Abdominals, 0), m.InvolvementOf(MuscleGroup.Obliques, 0), 1e-5f);
            p.TrunkFlexion = 60f;
            p.TrunkTwist = 3f;
            m.Evaluate(p);
            Assert.AreEqual(0.35f + 0.1f, m.InvolvementOf(MuscleGroup.Obliques, 1), 1e-4f);
        }

        [Test]
        public void TheDemonstrationLiftLightsTheLegsAtItsBottom()
        {
            var s = new BodySample();
            DemoBodySource.Pose(DemoBodySource.DeepAt, s);   // bottom of the squat lift
            var angles = new BodyAngles();
            JointAngles.Compute(s.Positions, new JointQuality[KJ.Count], new Ground(s.Floor, s.Positions).Up, angles);
            var p = new PostureInput();
            p.Set(angles, null, true);
            var m = new MuscleModel { Hysteresis = false };
            m.Evaluate(p);
            Assert.IsTrue(p.HasBody && p.Holding);
            Assert.Greater(m.InvolvementOf(MuscleGroup.Quadriceps, 0), 0.75f);
            Assert.AreEqual(Band.Bad, m.BandOf(MuscleGroup.Quadriceps, 0), "a deep knee bend is high by REBA without a guide");
            Assert.AreEqual(Band.Warn, m.BandOf(MuscleGroup.ErectorSpinae, 0), "50 degrees of back bend is caution");
            Assert.Greater(m.InvolvementOf(MuscleGroup.Forearms, 0), 0.5f, "the hands hold the box");
        }

        [Test]
        public void NoBodyMeansEverythingRests()
        {
            var m = new MuscleModel();
            m.Evaluate(PostureInput.Moment("none"));
            for (int s = 0; s < 3; s++)
            {
                for (int g = 0; g < MuscleModel.GroupCount; g++)
                {
                    Assert.AreEqual(0f, m.Involvement[s, g]);
                    Same(AnatomyColors.Resting, AnatomyColors.Muscle(m.Involvement[s, g], m.Bands[s, g]));
                }
                for (int r = 0; r < MuscleModel.RegionCount; r++) Assert.AreEqual(Band.Neutral, m.RegionBands[s, r]);
            }
        }

        [Test]
        public void AnUntrackedAngleLeavesItsMusclesResting()
        {
            var p = PostureInput.Moment("squat");
            p.KneeFlexion[0] = float.NaN;
            var m = new MuscleModel { Hysteresis = false };
            m.Evaluate(p);
            Assert.AreEqual(0f, m.InvolvementOf(MuscleGroup.Quadriceps, 0));
            Assert.Greater(m.InvolvementOf(MuscleGroup.Quadriceps, 1), 0.9f);
        }

        [Test]
        public void BandsHoldUntilTheAngleIsClearlyPastTheEdge()
        {
            var m = new MuscleModel();
            var p = Base();
            Band Lower(float trunk)
            {
                p.TrunkFlexion = trunk;
                m.Evaluate(p);
                return m.BandOf(MuscleGroup.ErectorSpinae, 0);
            }
            Assert.AreEqual(Band.Warn, Lower(58f));
            Assert.AreEqual(Band.Warn, Lower(61f), "one degree past the edge is not enough");
            Assert.AreEqual(Band.Warn, Lower(62.5f));
            Assert.AreEqual(Band.Bad, Lower(64f), "three degrees past it is");
            Assert.AreEqual(Band.Bad, Lower(58.5f), "and it holds on the way back");
            Assert.AreEqual(Band.Warn, Lower(56f));
            m.Hysteresis = false;
            Assert.AreEqual(Band.Bad, Lower(61f), "without hysteresis the band follows at once");
        }

        static void Same(Color expected, Color actual, string message = "")
        {
            Assert.AreEqual(expected.r, actual.r, 1e-4f, message);
            Assert.AreEqual(expected.g, actual.g, 1e-4f, message);
            Assert.AreEqual(expected.b, actual.b, 1e-4f, message);
            Assert.AreEqual(expected.a, actual.a, 1e-4f, message);
        }

        [Test]
        public void MusclesShadeFromRestingToTheirToneWithInvolvement()
        {
            Same(AnatomyColors.Resting, AnatomyColors.Muscle(0.1f, Band.Bad), "below 0.25 it rests");
            Same(AnatomyColors.Resting, AnatomyColors.Muscle(0.24f, Band.Good));
            Same(AnatomyColors.Safe, AnatomyColors.Muscle(1f, Band.Good));
            Same(AnatomyColors.High, AnatomyColors.Muscle(1f, Band.Bad));
            Color start = AnatomyColors.Muscle(0.2501f, Band.Warn);
            Assert.AreEqual(AnatomyColors.Caution.r * AnatomyColors.DimShare, start.r, 0.01f);
            Assert.AreEqual(AnatomyColors.Caution.g * AnatomyColors.DimShare, start.g, 0.01f);
            Assert.AreEqual(AnatomyColors.Caution.b * AnatomyColors.DimShare, start.b, 0.01f);
            Color dim = AnatomyColors.Muscle(0.35f, Band.Good), bright = AnatomyColors.Muscle(0.8f, Band.Good);
            Assert.Greater(bright.g, dim.g);
            Assert.Greater(dim.g, AnatomyColors.Resting.g, "a lightly involved muscle shows a dim shade");
            Assert.Less(dim.r, dim.g, "and keeps its own hue");
            Same(AnatomyColors.Bone, AnatomyColors.BoneTint(Band.Neutral));
            Assert.AreNotEqual(AnatomyColors.Bone, AnatomyColors.BoneTint(Band.Bad));
        }

        [Test]
        public void HeatFollowsTheRampStops()
        {
            Assert.AreEqual(0f, AnatomyColors.Heat(0.1f, Band.Bad));
            Assert.AreEqual(1f / 3f, AnatomyColors.Heat(1f, Band.Good), 1e-5f);
            Assert.AreEqual(2f / 3f, AnatomyColors.Heat(1f, Band.Warn), 1e-5f);
            Assert.AreEqual(1f, AnatomyColors.Heat(1f, Band.Bad), 1e-5f);
            Assert.AreEqual(1f - 0.12f * 0.5f, AnatomyColors.Heat(0.5f, Band.Bad), 1e-5f);
            Same(AnatomyColors.Resting, AnatomyColors.Ramp(0f));
            Same(AnatomyColors.Safe, AnatomyColors.Ramp(1f / 3f));
            Same(AnatomyColors.High, AnatomyColors.Ramp(1f));
        }

        [Test]
        public void SlotsAreDistinct()
        {
            var all = new HashSet<int> { AnatomySlots.Body, AnatomySlots.Separation, AnatomySlots.Dark, AnatomySlots.Bone, AnatomySlots.BoneShade, AnatomySlots.Tissue };
            for (int side = 0; side < 3; side++)
            {
                foreach (MuscleGroup g in Enum.GetValues(typeof(MuscleGroup)))
                {
                    Assert.IsTrue(all.Add(AnatomySlots.Muscle(g, side)));
                    Assert.IsTrue(all.Add(AnatomySlots.Outline(g, side)));
                }
                foreach (BoneRegion r in Enum.GetValues(typeof(BoneRegion)))
                {
                    Assert.IsTrue(all.Add(AnatomySlots.Region(r, side)));
                    Assert.IsTrue(all.Add(AnatomySlots.Glow(r, side)));
                }
            }
            Assert.AreEqual(AnatomySlots.Count, all.Count);
            Assert.IsTrue(all.All(i => i >= 0 && i < AnatomySlots.Count));
            Assert.AreEqual(AnatomySlots.Region(BoneRegion.LumbarSpine, 2), AnatomySlots.Resolve("b.lumbar", 0), "the spine is on the centre line");
        }

        [Test]
        public void DialsPointTheWayTheBodyMoves()
        {
            Assert.AreEqual(-90f, AngleDial.Phi(AngleDial.BackBend, 0f), 1e-4f, "upright trunk points up");
            Assert.AreEqual(0f, AngleDial.Phi(AngleDial.BackBend, 90f), 1e-4f, "a 90 degree bend points forward");
            Assert.AreEqual(90f, AngleDial.Phi(AngleDial.Knee, 0f), 1e-4f, "a straight shank hangs down");
            Assert.AreEqual(180f, AngleDial.Phi(AngleDial.Knee, 90f), 1e-4f, "a bent knee swings the shank back");
            Assert.AreEqual(0f, AngleDial.Phi(AngleDial.UpperArms, 90f), 1e-4f, "a raised arm points forward");
        }

        [Test]
        public void DialBandsMatchTheRiskBands()
        {
            foreach (float v in new[] { -25f, 0f, 30f, 59f, 61f, 95f })
                Assert.AreEqual(JointAngles.TrunkFlexionBand(v), AngleDial.BandOf(AngleDial.BackBend, v, float.NaN), "back " + v);
            foreach (float v in new[] { 10f, 40f, 70f, 140f })
                Assert.AreEqual(JointAngles.KneeBand(v), AngleDial.BandOf(AngleDial.Knee, v, float.NaN), "knee " + v);
            foreach (float v in new[] { -20f, 10f, 30f })
                Assert.AreEqual(JointAngles.NeckBand(v), AngleDial.BandOf(AngleDial.Neck, v, float.NaN), "neck " + v);
            foreach (float v in new[] { 20f, 60f, 120f })
                Assert.AreEqual(JointAngles.UpperArmFlexionBand(v), AngleDial.BandOf(AngleDial.UpperArms, v, float.NaN), "arms " + v);
            Assert.AreEqual(Band.Good, AngleDial.BandOf(AngleDial.Knee, 85f, 90f));
            Assert.AreEqual(Band.Warn, AngleDial.BandOf(AngleDial.Knee, 65f, 90f));
            Assert.AreEqual(Band.Bad, AngleDial.BandOf(AngleDial.Knee, 20f, 90f));
            Assert.AreEqual(MuscleModel.KneeMatchBand(65f, 90f), AngleDial.BandOf(AngleDial.Knee, 65f, 90f));
            var around = AngleDial.KneeBandsAround(10f, 0f, 150f);
            Assert.AreEqual(0f, around[0].from, "bands are clipped to the dial");
            Assert.AreEqual(150f, around[around.Length - 1].to);
            foreach (float v in new[] { 0f, 20f, 70f, 100f, 150f })
                Assert.AreEqual(MuscleModel.KneeMatchBand(v, 90f), AngleDial.BandOf(AngleDial.Knee, v, 90f), "knee " + v + " against the guide");
        }

        [Test]
        public void ADialRedrawsOnlyForARealChange()
        {
            var go = new GameObject("Dial", typeof(RectTransform));
            try
            {
                var dial = go.AddComponent<AngleDial>();
                dial.Kind = AngleDial.Knee;
                var vh = new UnityEngine.UI.VertexHelper();
                dial.Show(40f, 45f);
                var populate = typeof(UnityEngine.UI.Graphic).GetMethod("OnPopulateMesh", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(UnityEngine.UI.VertexHelper) }, null);
                populate.Invoke(dial, new object[] { vh });
                int drawn = dial.Redraws;
                Assert.Greater(vh.currentVertCount, 50);
                Assert.IsFalse(Dirty(dial, 40.2f, 45f), "a fifth of a degree is not drawn");
                Assert.IsTrue(Dirty(dial, 40.4f, 45f), "0.4 degrees is");
                Assert.IsTrue(Dirty(dial, 40f, 47f), "a moved guide is");
                Assert.IsTrue(Dirty(dial, 40f, 45f, false), "a hidden guide is");
                Assert.AreEqual(drawn, dial.Redraws, "no drawing without a canvas update");
                vh.Dispose();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static bool Dirty(AngleDial dial, float angle, float guide, bool showGuide = true) => dial.NeedsRedraw(angle, guide, showGuide);
    }
}
