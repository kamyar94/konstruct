using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // Cuts the set-up moments from a recorded step
    public static class StepTrim
    {
        public const float MoveCm = 6f;
        public const float MoveSeconds = 0.2f;
        public const float OnsetCm = 1f, OnsetBackSeconds = 1f;
        public const float Margin = 0.75f;

        static readonly int[] Main =
        {
            KJ.SpineBase, KJ.SpineMid, KJ.SpineShoulder, KJ.Head, KJ.ShoulderLeft, KJ.ElbowLeft, KJ.WristLeft, KJ.ShoulderRight,
            KJ.ElbowRight, KJ.WristRight, KJ.HipLeft, KJ.KneeLeft, KJ.AnkleLeft, KJ.HipRight, KJ.KneeRight, KJ.AnkleRight,
        };

        public static List<RecordedFrame> Trim(List<RecordedFrame> frames, out float cutStart, out float cutEnd) => Trim(frames, out cutStart, out cutEnd, Margin);

        public static List<RecordedFrame> Trim(List<RecordedFrame> frames, out float cutStart, out float cutEnd, float endMargin) =>
            Trim(frames, out cutStart, out cutEnd, endMargin, float.NaN, float.NaN);

        public static List<RecordedFrame> Trim(List<RecordedFrame> frames, out float cutStart, out float cutEnd, float endMargin, float boxFirst, float boxLast)
        {
            cutStart = cutEnd = 0f;
            if (frames == null || frames.Count < 3) return frames;
            int n = frames.Count;
            bool box = !float.IsNaN(boxFirst) && !float.IsNaN(boxLast);
            var fromStart = new float[n];
            var fromEnd = new float[n];
            for (int i = 0; i < n; i++)
            {
                float a = 0f, b = 0f;
                foreach (int k in Main)
                {
                    a = Mathf.Max(a, (frames[i].Joints[k] - frames[0].Joints[k]).magnitude);
                    b = Mathf.Max(b, (frames[i].Joints[k] - frames[n - 1].Joints[k]).magnitude);
                }
                fromStart[i] = a;
                fromEnd[i] = b;
            }
            int first = FirstMove(frames, fromStart, true), last = FirstMove(frames, fromEnd, false);
            if (first < 0 && !box) return frames;
            float moveFrom = first >= 0 ? frames[first].t : float.PositiveInfinity, moveTo = last >= 0 ? frames[last].t : float.NegativeInfinity;
            if (box)
            {
                moveFrom = Mathf.Min(moveFrom, boxFirst);
                moveTo = Mathf.Max(moveTo, boxLast);
            }
            float from = Mathf.Max(frames[0].t, moveFrom - Margin), to = Mathf.Min(frames[n - 1].t, moveTo + endMargin);
            if (to <= from) return frames;
            var kept = new List<RecordedFrame>();
            foreach (var f in frames)
                if (f.t >= from - 1e-5f && f.t <= to + 1e-5f) kept.Add(f);
            if (kept.Count < 2) return frames;
            float start = kept[0].t;
            cutStart = start - frames[0].t;
            cutEnd = Mathf.Max(0f, frames[n - 1].t - kept[kept.Count - 1].t);
            foreach (var f in kept) f.t -= start;
            return kept;
        }

        // The first frame of the movement, from the start or from the end
        static int FirstMove(List<RecordedFrame> frames, float[] away, bool forward)
        {
            int n = frames.Count, step = forward ? 1 : -1;
            for (int i = forward ? 0 : n - 1; i >= 0 && i < n; i += step)
            {
                if (away[i] < MoveCm / 100f) continue;
                int j = i;
                while (j + step >= 0 && j + step < n && away[j + step] >= MoveCm / 100f && Mathf.Abs(frames[j + step].t - frames[i].t) < MoveSeconds) j += step;
                bool lasting = Mathf.Abs(frames[j].t - frames[i].t) >= MoveSeconds - 1e-4f
                               || (j + step >= 0 && j + step < n && away[j + step] >= MoveCm / 100f);
                if (!lasting)
                {
                    i = j;
                    continue;
                }
                int k = i;
                while (k - step >= 0 && k - step < n && away[k - step] > OnsetCm / 100f && Mathf.Abs(frames[i].t - frames[k - step].t) <= OnsetBackSeconds) k -= step;
                if (k - step >= 0 && k - step < n && away[k - step] <= OnsetCm / 100f) k -= step;
                return k;
            }
            return -1;
        }
    }

    // Detects whether the person stands still on the STAND mark within Radius and Jitter over Hold seconds
    public sealed class MarkWatch
    {
        public float Hold = 1.2f, Radius = 0.25f, Jitter = 0.04f;
        readonly Queue<(double t, Vector3 p)> recent = new Queue<(double, Vector3)>();

        public void Clear() => recent.Clear();

        public static bool OnMark(Vector3 spineBase, Vector3 markInKinect, float radius) =>
            new Vector2(spineBase.x - markInKinect.x, spineBase.z - markInKinect.z).magnitude <= radius;

        // Adds a reading
        public bool Add(double now, Vector3 spineBase, Vector3 markInKinect)
        {
            if (!OnMark(spineBase, markInKinect, Radius))
            {
                recent.Clear();
                return false;
            }
            recent.Enqueue((now, spineBase));
            while (recent.Count > 0 && now - recent.Peek().t > Hold + 0.5) recent.Dequeue();
            if (recent.Count < 2 || now - recent.Peek().t < Hold) return false;
            foreach (var r in recent)
                if (now - r.t <= Hold && (r.p - spineBase).magnitude > Jitter) return false;
            return true;
        }
    }
}
