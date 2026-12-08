using System.IO;
using NUnit.Framework;
using UnityEngine;
using XRE.GroupProject.Anatomy;

namespace XRE.GroupProject.Tests
{
    // The avatar heat map
    public class HeatmapTests
    {
        static BodyAngles Pose(float trunk, float hip, float knee, float arm = 20f, float elbow = 20f, float neck = 10f, float side = 0f, float twist = 0f)
        {
            var a = new BodyAngles
            {
                TrunkFlexion = new Angle(trunk, JointQuality.Ok),
                TrunkSideBend = new Angle(side, JointQuality.Ok),
                TrunkTwist = new Angle(twist, JointQuality.Ok),
                NeckFlexion = new Angle(neck, JointQuality.Ok),
            };
            for (int s = 0; s < 2; s++)
            {
                a.UpperArmFlexion[s] = new Angle(arm, JointQuality.Ok);
                a.UpperArmAbduction[s] = new Angle(10f, JointQuality.Ok);
                a.ElbowFlexion[s] = new Angle(elbow, JointQuality.Ok);
                a.HipFlexion[s] = new Angle(hip, JointQuality.Ok);
                a.KneeFlexion[s] = new Angle(knee, JointQuality.Ok);
            }
            return a;
        }

        static float Target(HeatModel m, HeatRegion r) => m.Target[(int)r];

        [Test]
        public void HeatFollowsTheBandAndTheInvolvement()
        {
            Assert.AreEqual(0f, HeatModel.HeatOf(Band.Neutral, 1f), "no valid angle: at rest");
            Assert.AreEqual(0f, HeatModel.HeatOf(Band.Good, 0.14f), "barely involved: at rest");
            Assert.AreEqual(HeatPalette.SafeFrom, HeatModel.HeatOf(Band.Good, 1f), 1e-5f);
            Assert.AreEqual(2f / 3f - 0.02f, HeatModel.HeatOf(Band.Warn, 0.5f), 1e-5f);
            Assert.AreEqual(1f, HeatModel.HeatOf(Band.Bad, 1f), 1e-5f);
            Assert.Less(HeatModel.HeatOf(Band.Good, 0.2f), HeatModel.HeatOf(Band.Good, 0.9f), "a helper shows a dimmer shade");
            Assert.AreEqual(0f, HeatModel.HeatOf(Band.Bad, float.NaN), "no involvement: at rest");
            float justWorking = AnatomyColors.ShadeFrom + 1e-4f;
            Assert.AreEqual(HeatPalette.SafeFrom * 0.25f, HeatModel.HeatOf(Band.Good, justWorking), 1e-3f,
                "a safe muscle just past resting is a slate-teal, a quarter of the way to green");
        }

        [Test]
        public void TheAvatarShadesSafeMusclesLikeTheAnatomyFigures()
        {
            float lastHeat = -1f, lastLight = -1f;
            for (float i = 0f; i <= 1.0001f; i += 0.05f)
            {
                float heat = HeatModel.HeatOf(Band.Good, i);
                Color figure = AnatomyColors.Muscle(i, Band.Good);
                bool figureRests = AnatomyColors.IsResting(i, Band.Good);
                Assert.AreEqual(figureRests, heat == 0f, $"resting on both at involvement {i:0.00}");
                if (figureRests) continue;
                float light = AnatomyColors.Luminance(figure);
                Assert.GreaterOrEqual(heat, lastHeat, "the avatar brightens with the involvement");
                Assert.GreaterOrEqual(light, lastLight - 1e-5f, "as the figure does");
                Assert.LessOrEqual(heat, HeatPalette.SafeStop + 1e-5f, "a safe muscle never reads amber");
                lastHeat = heat;
                lastLight = light;
            }
            Assert.AreEqual(HeatPalette.SafeFrom, HeatModel.HeatOf(Band.Good, 1f), 1e-5f, "a main mover reaches the flat safe part");
            Assert.AreEqual("3FCF8E", ColorUtility.ToHtmlStringRGB(HeatPalette.Ramp(HeatModel.HeatOf(Band.Good, 1f))), "a main mover is full green");
            Assert.Greater(HeatModel.HeatOf(Band.Warn, 0.3f), HeatModel.HeatOf(Band.Good, 1f), "caution always reads hotter than safe");
            Assert.Greater(HeatModel.HeatOf(Band.Bad, 0.3f), HeatModel.HeatOf(Band.Warn, 1f), "and high hotter than caution");
        }

        [Test]
        public void RampHitsTheRiskColoursAtItsStops()
        {
            Assert.AreEqual("3B4A63", ColorUtility.ToHtmlStringRGB(HeatPalette.Ramp(0f)));
            Assert.AreEqual("3FCF8E", ColorUtility.ToHtmlStringRGB(HeatPalette.Ramp(1f / 3f)));
            Assert.AreEqual("F5B942", ColorUtility.ToHtmlStringRGB(HeatPalette.Ramp(2f / 3f)));
            Assert.AreEqual("FF6B6B", ColorUtility.ToHtmlStringRGB(HeatPalette.Ramp(1f)));
            Color yellowGreen = HeatPalette.Ramp(0.5f);
            Assert.Greater(yellowGreen.r, HeatPalette.Safe.r);
            Assert.Less(yellowGreen.r, HeatPalette.Caution.r);
            Assert.AreEqual("FF6B6B", ColorUtility.ToHtmlStringRGB(HeatPalette.Ramp(3f)), "clamped above");
            Assert.AreEqual(HeatPalette.Of(Band.Warn), HeatPalette.Caution);
        }

        static float Hue(Color c)
        {
            Color.RGBToHSV(c, out float h, out _, out _);
            return h * 360f;
        }

        [Test]
        public void EachBandReadsItsOwnColourOnTheAvatar()
        {
            foreach (float d in new[] { -0.059f, 0f, 0.059f })
            {
                Assert.AreEqual("3FCF8E", ColorUtility.ToHtmlStringRGB(HeatPalette.Ramp(1f / 3f + d)), $"safe held at {d:+0.000;-0.000}");
                Assert.AreEqual("F5B942", ColorUtility.ToHtmlStringRGB(HeatPalette.Ramp(2f / 3f + d)), $"caution held at {d:+0.000;-0.000}");
                if (d <= 0f) Assert.AreEqual("FF6B6B", ColorUtility.ToHtmlStringRGB(HeatPalette.Ramp(1f + d)), $"high held at {d:+0.000;-0.000}");
            }
            float amber = Hue(HeatPalette.Caution);
            for (float i = 0f; i <= 1.0001f; i += 0.05f)
            {
                if (!HeatModel.Resting(Band.Warn, i))
                {
                    Color caution = HeatPalette.Ramp(HeatModel.HeatOf(Band.Warn, i));
                    Assert.AreEqual("F5B942", ColorUtility.ToHtmlStringRGB(caution), $"caution at involvement {i:0.00}");
                    Assert.AreEqual(amber, Hue(caution), 1f);
                }
                if (!HeatModel.Resting(Band.Bad, i))
                    Assert.AreEqual("FF6B6B", ColorUtility.ToHtmlStringRGB(HeatPalette.Ramp(HeatModel.HeatOf(Band.Bad, i))), $"high at involvement {i:0.00}");
            }
            Assert.Less(HeatModel.HeatOf(Band.Good, 1f), HeatModel.HeatOf(Band.Warn, AnatomyColors.ShadeFrom), "safe stays below caution");
        }

        [Test]
        public void BandsChangeOnlyThreeDegreesPastTheirEdge()
        {
            System.Func<float, Band> trunk = JointAngles.TrunkFlexionBand;
            Assert.AreEqual(Band.Good, HeatModel.Hold(trunk, 21f, Band.Good), "just past the edge: kept");
            Assert.AreEqual(Band.Warn, HeatModel.Hold(trunk, 24f, Band.Good), "3 degrees past: changed");
            Assert.AreEqual(Band.Warn, HeatModel.Hold(trunk, 19f, Band.Warn), "just back: kept");
            Assert.AreEqual(Band.Good, HeatModel.Hold(trunk, 16f, Band.Warn));
            Assert.AreEqual(Band.Warn, HeatModel.Hold(trunk, 21f, Band.Neutral), "no earlier band: taken as it is");
            Assert.AreEqual(Band.Good, HeatModel.KneeGuideBand(12f));
            Assert.AreEqual(Band.Warn, HeatModel.KneeGuideBand(25f));
            Assert.AreEqual(Band.Bad, HeatModel.KneeGuideBand(40f));
        }

        [Test]
        public void StoopedLiftHeatsTheLowerBackAndHamstrings()
        {
            var m = new HeatModel();
            m.Evaluate(Pose(trunk: 70f, hip: 75f, knee: 10f), false, null);
            Assert.AreEqual(Band.Bad, m.Bands[(int)HeatRegion.LowerBack]);
            Assert.AreEqual(1f, Target(m, HeatRegion.LowerBack), 1e-4f);
            Assert.AreEqual(Band.Bad, m.Bands[(int)HeatRegion.HamstringLeft], "the trunk band is worse than the knees'");
            Assert.Greater(Target(m, HeatRegion.HamstringRight), 0.95f);
            Assert.Greater(Target(m, HeatRegion.GlutealLeft), 0.95f);
            Assert.AreEqual(0f, Target(m, HeatRegion.QuadricepsLeft), "straight knees: the quadriceps rest");
            Assert.AreEqual(0f, Target(m, HeatRegion.CalfRight));
            Assert.AreEqual(0f, Target(m, HeatRegion.Rest));
        }

        [Test]
        public void SquatLiftHeatsTheLegsGreenWithAGuide()
        {
            var m = new HeatModel();
            var guide = Pose(trunk: 15f, hip: 90f, knee: 95f);
            m.Evaluate(Pose(trunk: 15f, hip: 95f, knee: 100f), false, guide);
            Assert.AreEqual(Band.Good, m.KneeBand(0), "the knees match the guide");
            Assert.AreEqual(HeatPalette.SafeFrom, Target(m, HeatRegion.QuadricepsLeft), 1e-4f);
            Assert.AreEqual(HeatPalette.SafeFrom, Target(m, HeatRegion.GlutealRight), 1e-4f);
            Assert.AreEqual(HeatModel.HeatOf(Band.Good, 0.5f), Target(m, HeatRegion.CalfLeft), 1e-4f, "calves a mid green");
            Assert.Greater(Target(m, HeatRegion.CalfLeft), 0.1f);
            float back = Target(m, HeatRegion.LowerBack);
            Assert.Greater(back, 0f, "the lower back works a little");
            Assert.Less(back, Target(m, HeatRegion.QuadricepsLeft), "and shows a dimmer green");

            var noGuide = new HeatModel();
            noGuide.Evaluate(Pose(trunk: 15f, hip: 95f, knee: 100f), false, null);
            Assert.AreEqual(Band.Bad, noGuide.KneeBand(1), "without a guide the knees follow REBA");
            Assert.AreEqual(1f, Target(noGuide, HeatRegion.QuadricepsRight), 1e-4f);
        }

        [Test]
        public void OneSideIsJudgedOnItsOwn()
        {
            var a = Pose(trunk: 10f, hip: 30f, knee: 10f);
            a.KneeFlexion[1] = new Angle(80f, JointQuality.Ok);
            a.UpperArmFlexion[0] = new Angle(100f, JointQuality.Ok);
            a.UpperArmFlexion[1] = new Angle(5f, JointQuality.Ok);
            a.KneeFlexion[0] = new Angle(10f, JointQuality.Lost);
            var m = new HeatModel();
            m.Evaluate(a, false, null);
            Assert.AreEqual(0f, Target(m, HeatRegion.QuadricepsLeft), "a lost knee rests");
            Assert.AreEqual(Band.Bad, m.KneeBand(1));
            Assert.Greater(Target(m, HeatRegion.QuadricepsRight), 0.9f);
            Assert.AreEqual(Band.Bad, m.Bands[(int)HeatRegion.DeltoidLeft], "arm raised past 90 degrees");
            Assert.AreEqual(0f, Target(m, HeatRegion.DeltoidRight), "the other arm hangs");
        }

        [Test]
        public void HoldingTheBoxWorksTheArmsAndBack()
        {
            var a = Pose(trunk: 10f, hip: 10f, knee: 10f, arm: 20f, elbow: 80f);
            var free = new HeatModel();
            free.Evaluate(a, false, null);
            var held = new HeatModel();
            held.Evaluate(a, true, null);
            Assert.AreEqual(0f, Target(free, HeatRegion.TricepsLeft));
            Assert.Greater(Target(held, HeatRegion.TricepsLeft), 0.05f, "the triceps work a little");
            Assert.Greater(Target(held, HeatRegion.ForearmRight), Target(free, HeatRegion.ForearmRight));
            Assert.Greater(Target(held, HeatRegion.BicepsLeft), Target(free, HeatRegion.BicepsLeft));
            Assert.Greater(Target(held, HeatRegion.TrapeziusLeft), 0f, "the trapezius carries the load");
            Assert.GreaterOrEqual(Target(held, HeatRegion.UpperBackLeft), Target(held, HeatRegion.TrapeziusLeft),
                "the back of the chest shows the hotter of upper back and trapezius");
        }

        [Test]
        public void HeatEasesAndIsWorkedOutTenTimesASecond()
        {
            var m = new HeatModel();
            var stoop = Pose(trunk: 70f, hip: 75f, knee: 10f);
            m.Update(stoop, false, null, 0.0, 0f);
            Assert.AreEqual(0f, m.Heat[(int)HeatRegion.LowerBack], "nothing jumps");
            m.Ease(HeatModel.EaseSeconds);
            Assert.AreEqual(1f - Mathf.Exp(-1f), m.Heat[(int)HeatRegion.LowerBack], 1e-3f, "one time constant: 63% of the way");

            var standing = Pose(trunk: 5f, hip: 5f, knee: 5f);
            m.Update(standing, false, null, 0.05, 0.05f);
            Assert.AreEqual(1f, m.Target[(int)HeatRegion.LowerBack], 1e-4f, "not yet worked out again");
            m.Update(standing, false, null, 0.11, 0.06f);
            Assert.AreEqual(0f, m.Target[(int)HeatRegion.LowerBack], "worked out again after 0.1 s");

            m.Evaluate(stoop, false, null);
            m.Snap();
            m.Rest(10f);
            Assert.Less(m.Hottest, 0.01f, "with no body everything rests");
        }

        [Test]
        public void AMirrorImageSwapsLeftAndRight()
        {
            Assert.AreEqual(HeatRegion.QuadricepsRight, HeatRegions.Mirror(HeatRegion.QuadricepsLeft));
            Assert.AreEqual(HeatRegion.TrapeziusLeft, HeatRegions.Mirror(HeatRegion.TrapeziusRight));
            Assert.AreEqual(HeatRegion.Abdominals, HeatRegions.Mirror(HeatRegion.Abdominals));
            Assert.AreEqual(HeatRegion.Rest, HeatRegions.Mirror(HeatRegion.Rest));
            for (int r = 0; r < HeatRegions.Count; r++)
            {
                Assert.AreEqual(r, HeatRegions.Mirror(HeatRegions.Mirror(r)));
                var region = (HeatRegion)r;
                if (r >= HeatRegions.FirstPaired)
                    Assert.AreEqual(region.ToString().EndsWith("Right"), HeatRegions.IsRight(region), region.ToString());
            }
            Assert.LessOrEqual(HeatRegions.Count, HeatRegions.Slots);
            Assert.AreEqual(HeatRegions.Slots, 4 * HeatRegions.Vectors);
        }

        [Test]
        public void BonesFallIntoTheirGroups()
        {
            Assert.AreEqual(HeatBake.Group.LowerArm, HeatBake.GroupOf(HumanBodyBones.LeftIndexProximal, out bool right));
            Assert.IsFalse(right);
            Assert.AreEqual(HeatBake.Group.Foot, HeatBake.GroupOf(HumanBodyBones.RightToes, out right));
            Assert.IsTrue(right);
            Assert.AreEqual(HeatBake.Group.Torso, HeatBake.GroupOf(HumanBodyBones.UpperChest, out _));
            Assert.AreEqual(HeatBake.Group.Head, HeatBake.GroupOf(HumanBodyBones.Jaw, out _));
            Assert.AreEqual(HeatBake.Group.UpperLeg, HeatBake.GroupOf(HumanBodyBones.RightUpperLeg, out right));
            Assert.IsTrue(right);
        }

        // A figure facing +z in a T-pose
        static HeatBake.Frame TPose(Vector3? toes = null) => HeatBake.Frame.Make(
            new Vector3(-0.1f, 0.95f, 0f), new Vector3(0.1f, 0.95f, 0f), new Vector3(0f, 1.5f, 0f),
            new Vector3(-0.2f, 1.45f, 0f), new Vector3(-0.5f, 1.45f, 0f), new Vector3(0.2f, 1.45f, 0f), new Vector3(0.5f, 1.45f, 0f),
            toes ?? new Vector3(0f, 0f, 1f));

        static HeatRegion Main(HeatBake.Group g, bool right, Vector3 p, Vector3 n, out float weight)
        {
            var shares = new HeatBake.Shares();
            var frame = TPose();
            HeatBake.Add(g, right, p, n.normalized, frame, 1f, shares);
            shares.Top(out var regions, out var weights);
            weight = weights.x;
            return (HeatRegion)Mathf.RoundToInt(regions.x);
        }

        [Test]
        public void TheBindPoseFrameFacesTheToes()
        {
            var f = TPose();
            Assert.Less(Vector3.Distance(f.Forward, Vector3.forward), 1e-4f);
            Assert.Less(Vector3.Distance(f.Left, Vector3.left), 1e-4f);
            Assert.AreEqual(0.55f, f.TorsoLength, 1e-4f);
            var back = TPose(new Vector3(0f, 0f, -1f));
            Assert.Less(Vector3.Distance(back.Forward, Vector3.back), 1e-4f, "a figure whose toes point back faces back");
        }

        [Test]
        public void VerticesTakeTheRegionWhereTheyLieAndFace()
        {
            Vector3 front = Vector3.forward, back = Vector3.back;
            Assert.AreEqual(HeatRegion.QuadricepsLeft, Main(HeatBake.Group.UpperLeg, false, new Vector3(-0.1f, 0.7f, 0.08f), front, out float w));
            Assert.AreEqual(1f, w, 1e-4f);
            Assert.AreEqual(HeatRegion.HamstringLeft, Main(HeatBake.Group.UpperLeg, false, new Vector3(-0.1f, 0.6f, -0.08f), back, out _));
            Assert.AreEqual(HeatRegion.GlutealRight, Main(HeatBake.Group.UpperLeg, true, new Vector3(0.1f, 0.88f, -0.1f), back, out _), "the buttock");
            Assert.AreEqual(HeatRegion.AdductorRight, Main(HeatBake.Group.UpperLeg, true, new Vector3(0.05f, 0.7f, 0f), Vector3.left, out _), "the inner thigh");
            Assert.AreEqual(HeatRegion.ShinLeft, Main(HeatBake.Group.LowerLeg, false, new Vector3(-0.1f, 0.3f, 0.05f), front, out _));
            Assert.AreEqual(HeatRegion.CalfRight, Main(HeatBake.Group.LowerLeg, true, new Vector3(0.1f, 0.3f, -0.05f), back, out _));
            Assert.AreEqual(HeatRegion.Abdominals, Main(HeatBake.Group.Torso, false, new Vector3(0.05f, 1.05f, 0.1f), front, out _));
            Assert.AreEqual(HeatRegion.ChestLeft, Main(HeatBake.Group.Torso, false, new Vector3(-0.08f, 1.33f, 0.1f), front, out _));
            Assert.AreEqual(HeatRegion.ChestRight, Main(HeatBake.Group.Torso, false, new Vector3(0.08f, 1.33f, 0.1f), front, out _));
            Assert.AreEqual(HeatRegion.GlutealRight, Main(HeatBake.Group.Torso, false, new Vector3(0.08f, 0.98f, -0.1f), back, out _));
            Assert.AreEqual(HeatRegion.LowerBack, Main(HeatBake.Group.Torso, false, new Vector3(0.0f, 1.2f, -0.1f), back, out _));
            Assert.AreEqual(HeatRegion.UpperBackLeft, Main(HeatBake.Group.Torso, false, new Vector3(-0.08f, 1.36f, -0.1f), back, out _));
            Assert.AreEqual(HeatRegion.TrapeziusLeft, Main(HeatBake.Group.Torso, false, new Vector3(-0.1f, 1.47f, 0f), Vector3.up, out _), "the top of the shoulder");
            Assert.AreEqual(HeatRegion.DeltoidLeft, Main(HeatBake.Group.UpperArm, false, new Vector3(-0.25f, 1.45f, 0.03f), front, out _), "the upper arm by the shoulder");
            Assert.AreEqual(HeatRegion.BicepsLeft, Main(HeatBake.Group.UpperArm, false, new Vector3(-0.4f, 1.45f, 0.04f), front, out _));
            Assert.AreEqual(HeatRegion.TricepsRight, Main(HeatBake.Group.UpperArm, true, new Vector3(0.4f, 1.45f, -0.04f), back, out _));
            Assert.AreEqual(HeatRegion.ForearmRight, Main(HeatBake.Group.LowerArm, true, new Vector3(0.6f, 1.45f, 0f), front, out _));
            Assert.AreEqual(HeatRegion.NeckFront, Main(HeatBake.Group.Neck, false, new Vector3(0f, 1.55f, 0.05f), front, out _));
            Assert.AreEqual(HeatRegion.Rest, Main(HeatBake.Group.Head, false, new Vector3(0f, 1.7f, 0.1f), front, out _));
            Assert.AreEqual(HeatRegion.Rest, Main(HeatBake.Group.Foot, true, new Vector3(0.1f, 0.05f, 0.1f), front, out _));
        }

        [Test]
        public void SkinWeightsBlendTheRegionsAcrossAJoint()
        {
            var vertices = new[] { new Vector3(-0.1f, 0.5f, 0.06f), new Vector3(-0.1f, 0.7f, 0.06f), new Vector3(0.1f, 0.5f, 0.06f) };
            var normals = new[] { Vector3.forward, Vector3.forward, new Vector3(1f, 0f, 1f) };
            var skin = new[]
            {
                new BoneWeight { boneIndex0 = 0, weight0 = 0.5f, boneIndex1 = 1, weight1 = 0.5f },   // the front of the left knee
                new BoneWeight { boneIndex0 = 0, weight0 = 1f },
                new BoneWeight { boneIndex0 = 2, weight0 = 0.7f, boneIndex1 = 3, weight1 = 0.3f },   // the right knee, facing out
            };
            var groups = new[] { HeatBake.Group.UpperLeg, HeatBake.Group.LowerLeg, HeatBake.Group.UpperLeg, HeatBake.Group.LowerLeg };
            var rights = new[] { false, false, true, true };
            var regions = new Vector4[3];
            var weights = new Vector4[3];
            HeatBake.Bake(vertices, normals, skin, groups, rights, TPose(), regions, weights);

            Assert.AreEqual(1f, weights[0].x + weights[0].y + weights[0].z + weights[0].w, 1e-4f);
            Assert.AreEqual(0.5f, Share(regions[0], weights[0], HeatRegion.QuadricepsLeft), 1e-3f);
            Assert.AreEqual(0.5f, Share(regions[0], weights[0], HeatRegion.ShinLeft), 1e-3f);
            Assert.AreEqual(1f, Share(regions[1], weights[1], HeatRegion.QuadricepsLeft), 1e-3f);
            for (int v = 0; v < 3; v++)
            {
                Assert.GreaterOrEqual(weights[v].x, weights[v].y, "heaviest first");
                Assert.GreaterOrEqual(weights[v].y, weights[v].z);
            }
            Assert.Greater(Share(regions[2], weights[2], HeatRegion.QuadricepsRight), Share(regions[2], weights[2], HeatRegion.ShinRight));
        }

        [Test]
        public void AVertexKeepsItsFourLargestShares()
        {
            var shares = new HeatBake.Shares();
            shares.Add(HeatRegion.ChestLeft, 0.1f);
            shares.Add(HeatRegion.DeltoidLeft, 0.4f);
            shares.Add(HeatRegion.TrapeziusLeft, 0.3f);
            shares.Add(HeatRegion.BicepsLeft, 0.15f);
            shares.Add(HeatRegion.UpperBackLeft, 0.05f);
            shares.Top(out var regions, out var weights);
            Assert.AreEqual((float)(int)HeatRegion.DeltoidLeft, regions.x);
            Assert.AreEqual((float)(int)HeatRegion.TrapeziusLeft, regions.y);
            Assert.AreEqual(0f, Share(regions, weights, HeatRegion.UpperBackLeft), "the smallest of five is left out");
            Assert.AreEqual(1f, weights.x + weights.y + weights.z + weights.w, 1e-5f);
            Assert.AreEqual(0.4f / 0.95f, weights.x, 1e-5f);

            shares.Clear();
            shares.Top(out regions, out weights);
            Assert.AreEqual(0f, regions.x);
            Assert.AreEqual(1f, weights.x, "nothing: at rest");
        }

        // The band a muscle is drawn in on the posture display
        static Band Shown(MuscleModel m, MuscleGroup g, int side) =>
            AnatomyColors.IsResting(m.InvolvementOf(g, side), m.BandOf(g, side)) ? Band.Neutral : m.BandOf(g, side);

        static void AssertAgrees(HeatModel heat, MuscleModel display, string moment)
        {
            for (int r = 1; r < HeatRegions.Count; r++)
            {
                var region = (HeatRegion)r;
                int side = HeatModel.SideOf(region);
                Band avatar = heat.Bands[r];
                if (region == HeatRegion.Abdominals)
                {
                    Band a = Shown(display, MuscleGroup.Abdominals, side), o = Shown(display, MuscleGroup.Obliques, side);
                    Assert.IsTrue(avatar == a || avatar == o, $"{moment}: {region} is {avatar}, the display {a} and {o}");
                    continue;
                }
                Band shown = Shown(display, HeatModel.GroupOf(region), side);
                Assert.AreEqual(shown, avatar, $"{moment}: {region} against the display's {HeatModel.GroupOf(region)} side {side}");
            }
        }

        [Test]
        public void TheAvatarAndThePostureDisplayAgree()
        {
            foreach (string moment in new[] { "standing", "squat", "stoop" })
            {
                var p = PostureInput.Moment(moment);
                var display = new MuscleModel();
                display.Evaluate(p);
                var heat = new HeatModel();
                heat.Evaluate(p);
                AssertAgrees(heat, display, moment);
            }

            var standing = new HeatModel();
            standing.Evaluate(PostureInput.Moment("standing"));
            for (int r = 0; r < HeatRegions.Count; r++)
                Assert.LessOrEqual(standing.Target[r], 0.12f, $"standing: {(HeatRegion)r} stays dim");

            foreach (float t in new[] { 0f, DemoBodySource.HalfwayDownAt, DemoBodySource.DeepAt, DemoBodySource.CarryingAt })
            {
                var sample = new BodySample();
                DemoBodySource.Pose(t, sample);
                var quality = new JointQuality[KJ.Count];
                for (int k = 0; k < KJ.Count; k++) quality[k] = JointQuality.Ok;
                var angles = new BodyAngles();
                JointAngles.Compute(sample.Positions, quality, new Ground(sample.Floor, sample.Positions).Up, angles);
                var input = new PostureInput();
                input.Set(angles, angles, false);
                var display = new MuscleModel();
                display.Evaluate(input);
                var heat = new HeatModel();
                heat.Evaluate(angles, false, angles);
                AssertAgrees(heat, display, $"demonstration at {t:0.0} s");
            }
        }

        [Test]
        public void TheTrunkBlendsOverTenCentimetresOrMore()
        {
            var frame = TPose();
            var sides = new[] { (Vector3.forward, 0.1f), (Vector3.back, -0.1f) };
            foreach (var (n, z) in sides)
            {
                float[] last = null;
                for (float y = 0.9f; y <= 1.5f; y += 0.01f)
                {
                    var shares = new HeatBake.Shares();
                    HeatBake.Add(HeatBake.Group.Torso, false, new Vector3(0.05f, y, z), n, frame, 1f, shares);
                    var now = (float[])shares.Weight.Clone();
                    if (last != null)
                        for (int r = 0; r < HeatRegions.Count; r++)
                            Assert.Less(Mathf.Abs(now[r] - last[r]), 0.15f, $"{(HeatRegion)r} at {y:0.00} m on the {(z > 0f ? "front" : "back")}");
                    last = now;
                }
            }
            Assert.GreaterOrEqual((HeatBake.ChestTo - HeatBake.ChestFrom) * frame.TorsoLength, 0.12f);
            Assert.GreaterOrEqual((HeatBake.GluteTo - HeatBake.GluteFrom) * frame.TorsoLength, 0.10f);
            Assert.GreaterOrEqual((HeatBake.UpperBackTo - HeatBake.UpperBackFrom) * frame.TorsoLength, 0.12f);
        }

        [Test]
        public void BakedCopiesAreReleased()
        {
            var copy = new Mesh { name = "Check heat", hideFlags = HideFlags.DontSave };
            var keep = new Mesh { name = "Check", hideFlags = HideFlags.DontSave };
            HeatBake.ReleaseAll();
            Assert.IsTrue(copy == null, "a baked copy left from an earlier session is destroyed");
            Assert.IsFalse(keep == null, "other meshes stay");
            Assert.AreEqual(0, HeatBake.CopiesAlive);
            Object.DestroyImmediate(keep);
        }

        [Test]
        public void TheFigureCaptionIsATitleAndAMutedSubtitle()
        {
            Assert.AreEqual("You", SkeletonView.CaptionText("You", ""));
            Assert.AreEqual("Squat and lift", SkeletonView.CaptionText("Squat and lift", null));
            string two = SkeletonView.CaptionText("Squat and lift", "Step 2 of 3");
            StringAssert.StartsWith("Squat and lift\n", two);
            StringAssert.Contains("<color=#9AA9BA>Step 2 of 3</color>", two);
            StringAssert.Contains("<size=60>", two);
            Assert.AreEqual(2.05f, SkeletonView.CaptionHeight, 1e-4f);
        }

        // The render state of one pass of a shader source, from its name to its program
        static string PassState(string shader, string pass)
        {
            int at = shader.IndexOf($"Name \"{pass}\"", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, $"the pass {pass}");
            int end = shader.IndexOf("HLSLPROGRAM", at, System.StringComparison.Ordinal);
            return shader.Substring(at, end - at);
        }

        [Test]
        public void TheGuideShaderDrawsAnOutline()
        {
            var ghost = Shader.Find("XRE/Avatar Ghost");
            if (ghost == null) ghost = Resources.Load<Shader>("AvatarGhost");
            if (ghost == null) Assert.Ignore("the guide shader is not loaded in this run");
            var m = new Material(ghost);
            Assert.AreEqual(0.06f, m.GetFloat("_Alpha"), 1e-4f, "a faint fill");
            Assert.AreEqual(0.55f, m.GetFloat("_RimAlpha"), 1e-4f, "a clear rim where the guide stands apart");
            Assert.AreEqual(3f, m.GetFloat("_RimPower"), 1e-4f);
            Assert.AreEqual(0.45f, m.GetFloat("_OverRimAlpha"), 1e-4f, "a fainter outline over the learner");
            Assert.AreEqual(6f, m.GetFloat("_OverRimPower"), 1e-4f, "and a narrower one: only the silhouette");
            Assert.AreEqual(1f, m.GetFloat("_RimOver"), "every part outlined over the learner by default");
            Assert.AreEqual(3010, m.renderQueue, "drawn after the heat avatar");
            Object.DestroyImmediate(m);

            var cards = new Texture2D(2, 2);
            var hair = AvatarHeatmap.GhostMaterial(cards, 0.4f, 0f);
            var whole = AvatarHeatmap.GhostMaterial(null, 0f, 2f);
            Assert.AreEqual(0.4f, hair.GetFloat("_Cutoff"), 1e-4f);
            Assert.AreEqual(0f, hair.GetFloat("_RimOver"), "no outline from the hair cards over the learner");
            Assert.AreEqual(0f, whole.GetFloat("_Cutoff"));
            Assert.AreEqual(1f, whole.GetFloat("_RimOver"));
            Object.DestroyImmediate(hair);
            Object.DestroyImmediate(whole);
            Object.DestroyImmediate(cards);

            string path = Path.GetFullPath("Assets/GroupProject/Shaders/Resources/AvatarGhost.shader");
            if (!File.Exists(path)) Assert.Ignore("the guide shader source is not in this project");
            string source = File.ReadAllText(path);
            string rim = PassState(source, "GhostRim"), fill = PassState(source, "GhostFill");
            StringAssert.Contains("ZTest LEqual", rim);
            StringAssert.Contains("Offset -1, -1", rim);
            StringAssert.Contains("Cull Back", rim);
            StringAssert.Contains("ZWrite Off", rim);
            StringAssert.Contains("Ref 8", rim);
            StringAssert.Contains("ReadMask 8", rim);
            StringAssert.Contains("Comp Equal", rim);
            StringAssert.DoesNotContain("ZTest Always", rim);
            StringAssert.Contains("Cull Back", fill);
            StringAssert.Contains("Comp NotEqual", fill);
        }

        static float Share(Vector4 regions, Vector4 weights, HeatRegion r)
        {
            float s = 0f;
            for (int k = 0; k < 4; k++)
                if (weights[k] > 0f && Mathf.RoundToInt(regions[k]) == (int)r) s += weights[k];
            return s;
        }
    }
}
