using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace XRE.GroupProject
{
    // Finds the board in SteamVR's room from two wands laid along its edge
    public static class WandBoardFit
    {
        public static readonly Vector3 ModelHandleEnd = new Vector3(0f, -0.014f, 0.1735f);
        public const float RestPitchDeg = 14.45f, HandleEndHeight = 0.0074f;
        // Where it then touches the floor, in its own frame
        public static readonly Vector3 ModelHandleContact = new Vector3(0f, -0.0233f, 0.1655f), ModelRingContact = new Vector3(0f, -0.0759f, -0.0371f);
        public const float EdgeGap = 0.0117f, ToeInDeg = 3.2f, BoardThickness = 0.005f;
        public const float PaperMargin = 0.0297f;

        public const float ApartTolerance = 0.03f;
        public const float ToeInMinDeg = 0.5f, ToeInMaxDeg = 7f, ParallelToleranceDeg = 2.5f, RingsTowardDeg = 25f;
        public const float PitchToleranceDeg = 6f, RollToleranceDeg = 10f, MinUp = 0.85f;
        public const float AlikeTolerance = 0.0035f, FloorTolerance = 0.025f;
        // The steepest floor taken along the edge
        public const int DefaultSlopeLimitDeg = 4, MinSlopeLimitDeg = 1, MaxSlopeLimitDeg = 6;

        public static int ClampSlopeLimit(int degrees) => degrees <= 0 ? DefaultSlopeLimitDeg : Mathf.Clamp(degrees, MinSlopeLimitDeg, MaxSlopeLimitDeg);
        public const float StillMetres = 0.003f, StillDegrees = 0.6f;
        // The expected error's parts
        public const float LevelSigma = 0.005f, GapSigma = 0.003f, TrackSigma = 0.001f, HeightSigma = 0.003f;
        public const float EndSigmaMeasured = 0.002f, EndSigmaModel = 0.01f, CrossSigma = 0.002f, AxesSigmaDeg = 0.8f;

        public static float Length => BoardTouch.Length;   // corner 1 to corner 4
        public static float Width => BoardTouch.Width;     // corner 1 to corner 2

        // One wand as it lies: role, mean pose and handle end in its own frame
        public struct Wand
        {
            public string Role;
            public SteamVrSpace.Device Pose;
            public Vector3 HandleEnd;
            public bool Measured;

            public static Wand Of(string role, SteamVrSpace.Device pose, WandTips tips)
            {
                var own = tips != null ? tips.HandleOf(role) : null;
                return new Wand { Role = role, Pose = pose, HandleEnd = own != null ? own.Tip : ModelHandleEnd, Measured = own != null };
            }

            public string Name => Role == "left" ? "left wand" : Role == "right" ? "right wand" : "wand";
        }

        public sealed class Check
        {
            public string Key = "", Line = "";
            public bool Ok = true, Warning;
        }

        public sealed class Result
        {
            public bool Ok;
            public string Message = "";
            public Vector3[] Corners;
            public Quaternion Rotation = Quaternion.identity;
            public Vector3 Origin;
            public float ExpectedErrorCm = float.NaN, ExpectedTurnDeg = float.NaN;
            public float SlopeDeg = float.NaN, TiltDeg = float.NaN, SlopeLimitDeg = DefaultSlopeLimitDeg;
            public float PitchSlopeDeg = float.NaN, AlikeM = float.NaN, CrossSlopeDeg = float.NaN;
            public float ApartM = float.NaN, BetweenWandsDeg = float.NaN, AxesVsEndsDeg = float.NaN, FloorY = float.NaN;
            public float[] ToeIn = { float.NaN, float.NaN }, PitchDeg = { float.NaN, float.NaN }, RollDeg = { float.NaN, float.NaN };
            public string Corner1Wand = "", Corner4Wand = "";
            public string SideFrom = "";
            public bool HandleEndsMeasured;
            public readonly List<Check> Checks = new List<Check>();

            public Check Failed => Checks.Find(c => !c.Ok);
            public Check Warned => Checks.Find(c => c.Ok && c.Warning);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static float SignedAngle(Vector3 from, Vector3 to)
        {
            from = Flat(from).normalized;
            to = Flat(to).normalized;
            float a = Vector3.Angle(from, to);
            return Vector3.Cross(from, to).y >= 0f ? a : -a;
        }

        static string Cm(float metres) => (metres * 100f).ToString("0", CultureInfo.InvariantCulture);
        static string Deg(float d) => d.ToString("0.0", CultureInfo.InvariantCulture);

        public static string NotSeen(bool left, bool right) =>
            !left && !right ? "Neither wand is seen: press each one's system button until its light turns green, and lay them beside the board."
            : !left ? "The left wand is not seen: press its system button until the light turns green."
            : !right ? "The right wand is not seen: press its system button until the light turns green." : "";

        static string CornerName(int corner) => corner == 1 ? "wand at corner 1" : "wand at corner 4";

        public static Result Fit(Wand a, Wand b, float slopeLimitDeg = DefaultSlopeLimitDeg)
        {
            var r = new Result { HandleEndsMeasured = a.Measured && b.Measured, SlopeLimitDeg = ClampSlopeLimit(Mathf.RoundToInt(slopeLimitDeg)) };
            if (a.Pose.R == null || b.Pose.R == null || a.Pose.R.Length < 9 || b.Pose.R.Length < 9)
            {
                r.Message = NotSeen(a.Pose.R != null && a.Pose.R.Length >= 9 && a.Role == "left" || b.Pose.R != null && b.Pose.R.Length >= 9 && b.Role == "left",
                    a.Pose.R != null && a.Pose.R.Length >= 9 && a.Role == "right" || b.Pose.R != null && b.Pose.R.Length >= 9 && b.Role == "right");
                if (r.Message.Length == 0) r.Message = NotSeen(false, false);
                r.Checks.Add(new Check { Key = "tracked", Ok = false, Line = r.Message });
                return r;
            }
            Vector3 endA = SteamVrSpace.PointOn(a.Pose, a.HandleEnd), endB = SteamVrSpace.PointOn(b.Pose, b.HandleEnd);
            Vector3 fwdA = -SteamVrSpace.Rotate(a.Pose.R, Vector3.forward), fwdB = -SteamVrSpace.Rotate(b.Pose.R, Vector3.forward);

            var flat = new Check { Key = "flat" };
            var notFlat = new bool[2];
            float[] pitch = new float[2], roll = new float[2];
            for (int i = 0; i < 2; i++)
            {
                var w = i == 0 ? a : b;
                Vector3 up = SteamVrSpace.Rotate(w.Pose.R, Vector3.up), right = SteamVrSpace.Rotate(w.Pose.R, Vector3.right);
                Vector3 f = i == 0 ? fwdA : fwdB;
                pitch[i] = Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
                roll[i] = Mathf.Asin(Mathf.Clamp(right.y, -1f, 1f)) * Mathf.Rad2Deg;
                notFlat[i] = up.y < MinUp || Mathf.Abs(pitch[i] - RestPitchDeg) > PitchToleranceDeg || Mathf.Abs(roll[i]) > RollToleranceDeg;
            }
            r.Checks.Add(flat);

            Vector3 d = Flat(endB - endA);
            r.ApartM = d.magnitude;
            if (r.ApartM < 0.2f)
            {
                r.Message = "Lay one wand at corner 1 and the other at corner 4, along the board's long edge.";
                r.Checks.Add(new Check { Key = "apart", Ok = false, Line = r.Message });
                return r;
            }
            Vector3 u0 = d / r.ApartM;
            r.BetweenWandsDeg = Vector3.Angle(Flat(fwdA), -Flat(fwdB));

            var rings = new Check { Key = "rings" };
            float toward = Mathf.Cos(RingsTowardDeg * Mathf.Deg2Rad);
            if (Vector3.Dot(Flat(fwdA).normalized, u0) < toward || Vector3.Dot(Flat(fwdB).normalized, -u0) < toward)
            {
                rings.Ok = false;
                rings.Line = "Turn the wands so their rings point toward each other, the handle ends at corners 1 and 4.";
            }
            r.Checks.Add(rings);

            float leanA = SignedAngle(u0, fwdA), leanB = -SignedAngle(-u0, fwdB);
            bool clear = Mathf.Abs(leanA) >= ToeInMinDeg && Mathf.Abs(leanB) >= ToeInMinDeg && Mathf.Sign(leanA) == Mathf.Sign(leanB);
            Vector3 left0 = Vector3.Cross(Vector3.up, u0);          // u0's left, seen from above
            Vector3 boardSide;
            if (clear)
            {
                boardSide = leanA > 0f ? -left0 : left0;
                r.SideFrom = "wands";
            }
            else
            {
                var leftWand = a.Role == "left" ? a : b.Role == "left" ? b : a;
                Vector3 uL = leftWand.Role == a.Role ? u0 : -u0;
                boardSide = Vector3.Cross(uL, Vector3.down);
                r.SideFrom = "roles";
            }
            Vector3 down = Vector3.down;
            bool aFirst = Vector3.Dot(Vector3.Cross(u0, down), boardSide) > 0f;
            Vector3 uEnds = aFirst ? u0 : -u0;
            Wand w1 = aFirst ? a : b, w4 = aFirst ? b : a;
            Vector3 end1 = aFirst ? endA : endB, end4 = aFirst ? endB : endA;
            Vector3 fwd1 = aFirst ? fwdA : fwdB, fwd4 = aFirst ? fwdB : fwdA;
            r.Corner1Wand = w1.Role;
            r.Corner4Wand = w4.Role;
            bool flat1 = aFirst ? notFlat[0] : notFlat[1], flat4 = aFirst ? notFlat[1] : notFlat[0];
            if (flat1 || flat4)
            {
                flat.Ok = false;
                flat.Line = flat1 && flat4 ? "Lay both wands flat on the carpet, trackpad up." : $"Lay the {CornerName(flat1 ? 1 : 4)} flat, trackpad up.";
            }
            r.PitchDeg = aFirst ? new[] { pitch[0], pitch[1] } : new[] { pitch[1], pitch[0] };
            r.RollDeg = aFirst ? new[] { roll[0], roll[1] } : new[] { roll[1], roll[0] };
            Vector3 x = Vector3.Cross(uEnds, down);

            float toe1 = Mathf.Asin(Mathf.Clamp(Vector3.Dot(Flat(fwd1).normalized, -x), -1f, 1f)) * Mathf.Rad2Deg;
            float toe4 = Mathf.Asin(Mathf.Clamp(Vector3.Dot(Flat(fwd4).normalized, -x), -1f, 1f)) * Mathf.Rad2Deg;
            r.ToeIn = new[] { toe1, toe4 };

            Vector3 uAxes = (Flat(fwd1).normalized - Flat(fwd4).normalized).normalized;
            r.AxesVsEndsDeg = Vector3.Angle(uEnds, uAxes);
            float sigmaEnds = Mathf.Atan(Mathf.Sqrt(2f) * CrossSigma / r.ApartM), sigmaAxes = AxesSigmaDeg * Mathf.Deg2Rad;
            float wEnds = 1f / (sigmaEnds * sigmaEnds), wAxes = 1f / (sigmaAxes * sigmaAxes);
            Vector3 u = (wEnds * uEnds + wAxes * uAxes).normalized;
            float sigmaTurn = 1f / Mathf.Sqrt(wEnds + wAxes);
            r.ExpectedTurnDeg = sigmaTurn * Mathf.Rad2Deg;
            x = Vector3.Cross(u, down);

            float rise = end4.y - end1.y;
            r.SlopeDeg = Mathf.Atan2(rise, r.ApartM) * Mathf.Rad2Deg;
            r.TiltDeg = Mathf.Abs(r.SlopeDeg);
            r.PitchSlopeDeg = (r.PitchDeg[0] - r.PitchDeg[1]) / 2f;
            r.AlikeM = rise - r.ApartM * Mathf.Tan(r.PitchSlopeDeg * Mathf.Deg2Rad);
            // Across the edge, from the rolls
            float Facing(Wand w) => Vector3.Dot(SteamVrSpace.Rotate(w.Pose.R, Vector3.right), x) >= 0f ? 1f : -1f;
            r.CrossSlopeDeg = (r.RollDeg[0] * Facing(w1) + r.RollDeg[1] * Facing(w4)) / 2f;

            var flush = new Check { Key = "flush" };
            bool off1 = toe1 < ToeInMinDeg || toe1 > ToeInMaxDeg, off4 = toe4 < ToeInMinDeg || toe4 > ToeInMaxDeg;
            if (off1 || off4)
            {
                flush.Ok = false;
                flush.Line = off1 && off4 ? "Press both wands flat against the edge, then calibrate again." : $"Press the {CornerName(off1 ? 1 : 4)} flat against the edge, then calibrate again.";
            }
            r.Checks.Add(flush);
            var parallel = new Check { Key = "parallel" };
            if (flush.Ok && (Mathf.Abs(toe1 - toe4) > ParallelToleranceDeg || r.AxesVsEndsDeg > ParallelToleranceDeg))
            {
                parallel.Ok = false;
                int worse = Mathf.Abs(toe1 - ToeInDeg) >= Mathf.Abs(toe4 - ToeInDeg) ? 1 : 4;
                parallel.Line = $"Press the {CornerName(worse)} flat against the edge, then calibrate again: the wands are {Deg(Mathf.Abs(toe1 - toe4))}° from parallel.";
            }
            r.Checks.Add(parallel);

            var apart = new Check { Key = "apart" };
            if (Mathf.Abs(r.ApartM - Length) > ApartTolerance)
            {
                apart.Ok = false;
                apart.Line = $"Slide the wands {(r.ApartM < Length ? "apart" : "closer")} until each handle end is level with its corner ({Cm(Length)} cm apart, now {Cm(r.ApartM)} cm).";
            }
            r.Checks.Add(apart);

            var alike = new Check { Key = "alike" };
            if (Mathf.Abs(r.AlikeM) > AlikeTolerance)
            {
                alike.Ok = false;
                int raised = r.AlikeM < 0f ? 4 : 1;
                alike.Line = $"The wands do not lie alike: lift the {CornerName(raised)} off the board's edge or its strap, or the {CornerName(5 - raised)} off the board.";
            }
            r.Checks.Add(alike);
            var slope = new Check { Key = "slope" };
            if (r.TiltDeg > r.SlopeLimitDeg)
            {
                slope.Ok = false;
                slope.Line = $"The floor slopes {Deg(r.TiltDeg)}° under the wands, beyond the {r.SlopeLimitDeg.ToString("0", CultureInfo.InvariantCulture)}° limit: run SteamVR's Room Setup again if the floor is level, or raise the limit.";
            }
            r.Checks.Add(slope);
            r.FloorY = (end1.y + end4.y) * 0.5f - HandleEndHeight;
            var floor = new Check { Key = "floor" };
            if (Mathf.Abs(r.FloorY) > FloorTolerance)
            {
                floor.Warning = true;
                floor.Line = $"SteamVR's floor is on average {Cm(Mathf.Abs(r.FloorY))} cm {(r.FloorY > 0f ? "below" : "above")} the real floor at the board: set the floor again in SteamVR's Room Setup.";
            }
            r.Checks.Add(floor);

            Vector3 edge = (u + Mathf.Tan(r.SlopeDeg * Mathf.Deg2Rad) * Vector3.up).normalized;
            Vector3 mid = Flat((end1 + end4) * 0.5f) + (EdgeGap + PaperMargin) * x + (r.FloorY + BoardThickness) * Vector3.up;
            Vector3 c1 = mid - 0.5f * Length * edge, c4 = mid + 0.5f * Length * edge;
            r.Corners = new[] { c1, c1 + Width * x, c4 + Width * x, c4 };
            r.Origin = c1;
            r.Rotation = Quaternion.LookRotation(Vector3.Cross(x, edge), edge);

            float along = Mathf.Sqrt(LevelSigma * LevelSigma / 2f + Mathf.Pow((r.ApartM - Length) / 2f, 2f));
            float across = Mathf.Sqrt(GapSigma * GapSigma + TrackSigma * TrackSigma);
            float reach = 0.5f * Mathf.Sqrt(Length * Length + Width * Width);
            float end = r.HandleEndsMeasured ? EndSigmaMeasured : EndSigmaModel;
            float total = Mathf.Sqrt(along * along + across * across + Mathf.Pow(sigmaTurn * reach, 2f) + HeightSigma * HeightSigma + end * end);
            r.ExpectedErrorCm = total * 100f;

            var failed = r.Failed;
            r.Ok = failed == null;
            if (!r.Ok) r.Message = failed.Line;
            else
            {
                r.Message = $"Board placed from the wands, within about {r.ExpectedErrorCm.ToString("0.0", CultureInfo.InvariantCulture)} cm: "
                    + $"{Cm(r.ApartM)} cm apart, parallel within {Deg(Mathf.Abs(toe1 - toe4))}°, floor slope {Deg(r.TiltDeg)}°.";
                if (!r.HandleEndsMeasured) r.Message += " Measure each wand's handle end once to bring it under 1 cm.";
                var warned = r.Warned;
                if (warned != null) r.Message += " " + warned.Line;
            }
            return r;
        }

        public static Result Fit(IReadOnlyDictionary<string, SteamVrSpace.Device> rest, WandTips tips, float slopeLimitDeg = DefaultSlopeLimitDeg)
        {
            bool hasLeft = rest != null && rest.ContainsKey("left"), hasRight = rest != null && rest.ContainsKey("right");
            if (!hasLeft || !hasRight || !rest.TryGetValue("left", out var l) || !rest.TryGetValue("right", out var rr))
            {
                var r = new Result { Message = NotSeen(hasLeft, hasRight) };
                r.Checks.Add(new Check { Key = "tracked", Ok = false, Line = r.Message });
                return r;
            }
            return Fit(Wand.Of("left", l, tips), Wand.Of("right", rr, tips), slopeLimitDeg);
        }

        public static bool Rest(IReadOnlyList<SteamVrSpace.Device> poses, out SteamVrSpace.Device mean, out float spreadMetres, out float spreadDegrees)
        {
            mean = default;
            spreadMetres = spreadDegrees = float.PositiveInfinity;
            if (poses == null || poses.Count < 3) return false;
            Vector3 p = Vector3.zero;
            var m = new float[9];
            foreach (var d in poses)
            {
                p += d.P;
                for (int i = 0; i < 9; i++) m[i] += d.R[i];
            }
            p /= poses.Count;
            Vector3 cx = new Vector3(m[0], m[3], m[6]).normalized, cy = new Vector3(m[1], m[4], m[7]);
            cy = (cy - Vector3.Dot(cy, cx) * cx).normalized;
            Vector3 cz = Vector3.Cross(cx, cy);
            mean = new SteamVrSpace.Device { P = p, R = new[] { cx.x, cy.x, cz.x, cx.y, cy.y, cz.y, cx.z, cy.z, cz.z } };
            spreadMetres = spreadDegrees = 0f;
            foreach (var d in poses)
            {
                spreadMetres = Mathf.Max(spreadMetres, (d.P - p).magnitude);
                spreadDegrees = Mathf.Max(spreadDegrees, SteamVrSpace.AngleBetween(d.R, mean.R));
            }
            return true;
        }

        public static bool Still(float spreadMetres, float spreadDegrees) => spreadMetres <= StillMetres && spreadDegrees <= StillDegrees;

        // The message for POST /board_steamvr
        public static string Json(Result r, DateTime when)
        {
            var c = CultureInfo.InvariantCulture;
            string body = BoardTouch.Json(r.Corners, r.Rotation, r.Origin, 0f, 0f, when);
            var sb = new StringBuilder(body, 0, body.Length - 1, body.Length + 400);
            sb.Append(",\"by\":\"wands\"");
            sb.Append(string.Format(c, ",\"expected_error_m\":{0:0.####}", r.ExpectedErrorCm / 100f));
            sb.Append(string.Format(c, ",\"wands\":{{\"apart_m\":{0:0.####},\"toe_in_deg\":[{1:0.##},{2:0.##}],\"axes_vs_ends_deg\":{3:0.##},\"floor_y_m\":{4:0.####}",
                r.ApartM, r.ToeIn[0], r.ToeIn[1], r.AxesVsEndsDeg, r.FloorY));
            sb.Append(string.Format(c, ",\"slope_deg\":{0:0.###},\"slope_limit_deg\":{1:0},\"pitch_slope_deg\":{2:0.###},\"alike_m\":{3:0.#####},\"cross_slope_deg_rolls\":{4:0.##}",
                r.SlopeDeg, r.SlopeLimitDeg, r.PitchSlopeDeg, r.AlikeM, r.CrossSlopeDeg));
            sb.Append(string.Format(c, ",\"pitch_deg\":[{0:0.##},{1:0.##}],\"roll_deg\":[{2:0.##},{3:0.##}]", r.PitchDeg[0], r.PitchDeg[1], r.RollDeg[0], r.RollDeg[1]));
            sb.Append(",\"corner1\":\"").Append(r.Corner1Wand).Append("\",\"corner4\":\"").Append(r.Corner4Wand);
            sb.Append("\",\"side_from\":\"").Append(r.SideFrom).Append("\",\"handle_ends\":\"").Append(r.HandleEndsMeasured ? "measured" : "model").Append("\"}}");
            return sb.ToString();
        }
    }
}
