using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // The steps of placing the TV
    public sealed class TvPlacer
    {
        public enum Step { Off, Corner, Check }

        public static readonly string[] CornerNames = { "top left", "top right", "bottom right", "bottom left" };
        public const float MinCornerGap = 0.2f;      // metres between any two corners
        public const float MaxFitRms = 0.035f;       // metres

        readonly List<Vector3> corners = new List<Vector3>();

        public Step Current { get; private set; } = Step.Off;
        public int CornerIndex => corners.Count;
        public IReadOnlyList<Vector3> Corners => corners;
        public TvScreen Result { get; private set; }
        // What the screen says under the step
        public string Message { get; private set; } = "";
        public bool Running => Current != Step.Off;
        public Vector3? Viewer { get; set; }

        public void Begin()
        {
            corners.Clear();
            Result = null;
            Current = Step.Corner;
            Message = "";
        }

        public void Cancel()
        {
            corners.Clear();
            Current = Step.Off;
            Message = "";
        }

        public void Finish()
        {
            corners.Clear();
            Current = Step.Off;
        }

        public bool Offer(Vector3 tip)
        {
            if (Current != Step.Corner) return false;
            foreach (var c in corners)
                if ((c - tip).magnitude < MinCornerGap)
                {
                    Message = "That point is close to a corner already taken. Touch the " + CornerNames[corners.Count] + " corner.";
                    return false;
                }
            corners.Add(tip);
            Message = "";
            if (corners.Count < 4) return true;
            try
            {
                var tv = TvScreen.Fit(corners.ToArray(), Viewer);
                if (tv.fitRms > MaxFitRms)
                {
                    Message = $"The four corners do not make a rectangle (they are {tv.fitRms * 100f:0} cm out). Start again at the top left.";
                    corners.Clear();
                    return true;
                }
                Result = tv;
                Current = Step.Check;
            }
            catch (System.ArgumentException)
            {
                Message = "The corners were not taken in order. Start again at the top left.";
                corners.Clear();
            }
            return true;
        }
    }
}
