using UnityEngine;

namespace XRE.GroupProject
{
    // The guide faces the way the trainee faces
    public sealed class GuideHeading
    {
        public const float TraineeSeconds = 0.3f;
        public const float TurnSeconds = 0.6f;
        public const float CutDegrees = 30f;
        // Hip lines shorter than this along the floor give no heading, in metres
        public const float MinLineMetres = 0.08f;

        float turn;
        bool ready;
        float lastOwn = float.NaN;

        // The turn applied to the guide, in degrees about the vertical
        public float Degrees => turn;
        public bool Ready => ready;

        public void Reset()
        {
            turn = 0f;
            ready = false;
            lastOwn = float.NaN;
        }

        public float Step(float own, float trainee, float dt)
        {
            if (float.IsNaN(own)) return turn;
            bool cut = !float.IsNaN(lastOwn) && Mathf.Abs(Mathf.DeltaAngle(lastOwn, own)) > CutDegrees;
            lastOwn = own;
            if (float.IsNaN(trainee)) return turn;
            float target = Mathf.DeltaAngle(own, trainee);
            if (!ready || cut)
            {
                turn = target;
                ready = true;
            }
            else turn = Ease(turn, target, dt, TurnSeconds);
            return turn;
        }

        // The heading of a body in a figure's view frame, in degrees
        public static float Of(Vector3[] p, JointQuality[] q)
        {
            float h = Line(p, q, KJ.HipLeft, KJ.HipRight);
            return float.IsNaN(h) ? Line(p, q, KJ.ShoulderLeft, KJ.ShoulderRight) : h;
        }

        static float Line(Vector3[] p, JointQuality[] q, int left, int right)
        {
            if (q != null && (q[left] == JointQuality.Lost || q[right] == JointQuality.Lost)) return float.NaN;
            float x = p[right].x - p[left].x, z = p[right].z - p[left].z;
            if (x * x + z * z < MinLineMetres * MinLineMetres) return float.NaN;
            return Mathf.Atan2(x, z) * Mathf.Rad2Deg;
        }

        public static float Ease(float current, float target, float dt, float seconds)
        {
            if (float.IsNaN(current)) return target;
            if (float.IsNaN(target)) return current;
            float k = seconds > 0f ? 1f - Mathf.Exp(-Mathf.Max(0f, dt) / seconds) : 1f;
            return Mathf.DeltaAngle(0f, current + Mathf.DeltaAngle(current, target) * k);
        }

        // Turns points about the vertical through the view origin, by degrees
        public static void Turn(Vector3[] p, float degrees)
        {
            if (degrees == 0f) return;
            float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            for (int k = 0; k < p.Length; k++)
            {
                Vector3 v = p[k];
                p[k] = new Vector3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c);
            }
        }
    }

    // The trainee's own figure faces the viewer whenever the person faces the training
    public sealed class TraineeFacing
    {
        public const int CaptureFrames = 6;
        public const float CaptureSeconds = 3f;

        float turn;
        bool pending;
        float pendingSince, sumSin, sumCos;
        int count;

        public float Degrees => turn;
        // Whether a recentre is waiting for the body's heading
        public bool Pending => pending;

        // Starts taking the body's heading as facing the training
        public void Capture(float now)
        {
            pending = true;
            pendingSince = now;
            sumSin = sumCos = 0f;
            count = 0;
        }

        public float Step(float heading, float front, float now)
        {
            if (!pending) return turn;
            if (!float.IsNaN(heading))
            {
                float r = heading * Mathf.Deg2Rad;
                sumSin += Mathf.Sin(r);
                sumCos += Mathf.Cos(r);
                count++;
            }
            bool late = now - pendingSince > CaptureSeconds;
            if (count >= CaptureFrames || (late && count > 0))
                turn = Mathf.DeltaAngle(Mathf.Atan2(sumSin, sumCos) * Mathf.Rad2Deg, front);
            if (count >= CaptureFrames || late) pending = false;
            return turn;
        }

        static readonly float[] fronts = { float.NaN, float.NaN };

        // The heading of a body facing the sensor in a figure's view frame, mirrored or not
        public static float FrontHeading(bool mirror)
        {
            int i = mirror ? 1 : 0;
            if (float.IsNaN(fronts[i]))
            {
                var s = new BodySample();
                DemoBodySource.Pose(0f, s);
                Vector3 d = s.Positions[KJ.HipRight] - s.Positions[KJ.HipLeft];
                fronts[i] = Mathf.Atan2(mirror ? d.x : -d.x, d.z) * Mathf.Rad2Deg;
            }
            return fronts[i];
        }
    }
}
