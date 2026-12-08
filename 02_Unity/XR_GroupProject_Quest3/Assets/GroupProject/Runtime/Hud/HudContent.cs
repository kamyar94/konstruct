using System;
using UnityEngine;

namespace XRE.GroupProject
{
    // What the heads-up display shows, chosen on the tablet's home page and kept in the trainee's profile
    public enum HudView { Avatar, Posture }

    // The figure the "My avatar" view draws
    public enum HudFigure { None, You, Demonstrator, Guide }

    // The moment of the training as the heads-up display reads it from the flow
    public struct HudMoment
    {
        public TrainingMode Mode;
        public TrainingState State;
        public bool Watching;
        public bool YouReplays;
        public bool DemonstratorPlays;   // the demonstrator shows a body
        public bool GuidePreviews;
        public bool Recording;           // the teacher records a step
    }

    // The heads-up display's choices as rules, so they can be tested without a scene
    public static class HudContent
    {
        // The home page's view choice, in its order
        public static readonly string[] ViewLabels = { "My avatar", "Posture" };
        // The view as kept in the profile
        public const string AvatarWord = "avatar", PostureWord = "posture";
        public const string RecordingWord = "Recording";
        public const string PostureTitle = "Posture";
        public const string YouAndGuideCaption = "You and the guide", YouCaption = "You", YourTryCaption = "Your try",
            CorrectWayCaption = "The correct way", RecordedStepCaption = "Recorded step", WholeTaskCaption = "The whole task";

        public static string WordOf(HudView v) => v == HudView.Posture ? PostureWord : AvatarWord;

        // A kept word as a view
        public static HudView ViewOf(string word) =>
            string.Equals(word?.Trim(), PostureWord, StringComparison.OrdinalIgnoreCase) ? HudView.Posture : HudView.Avatar;

        public static HudView ViewFromPanels(bool mirrorPanel, bool posturePanel) =>
            !mirrorPanel && posturePanel ? HudView.Posture : HudView.Avatar;

        public static bool OffFromPanels(bool mirrorPanel, bool posturePanel) => !mirrorPanel && !posturePanel;

        // A try under way, or about to start
        public static bool Trial(HudMoment m) =>
            m.Mode == TrainingMode.Learn && (m.State == TrainingState.Practice || m.State == TrainingState.Retry);

        // When the display shows
        public static bool Shows(bool headsUp, bool desktopScene, HudView view, HudMoment m)
        {
            if (!headsUp || desktopScene) return false;
            if (m.Mode == TrainingMode.None && !m.Watching) return false;
            return view == HudView.Posture || Figure(m) != HudFigure.None;
        }

        // The figure of the "My avatar" view
        public static HudFigure Figure(HudMoment m)
        {
            if (m.Mode == TrainingMode.None && !m.Watching) return HudFigure.None;
            if (m.GuidePreviews) return HudFigure.Guide;
            if (Trial(m) || m.Recording) return HudFigure.You;
            if (m.YouReplays) return HudFigure.You;
            if (m.DemonstratorPlays) return HudFigure.Demonstrator;
            return m.Mode != TrainingMode.None ? HudFigure.You : HudFigure.None;
        }

        public static bool GuideOverlaid(HudMoment m) => Trial(m) && !m.GuidePreviews;

        // The line at the top of the figures' picture
        public static string Caption(HudView view, HudFigure figure, bool guideShown, HudMoment m)
        {
            if (view == HudView.Posture) return "";
            switch (figure)
            {
                case HudFigure.You:
                    if (Trial(m)) return guideShown ? YouAndGuideCaption : YouCaption;
                    return m.YouReplays && !m.Recording ? YourTryCaption : YouCaption;
                case HudFigure.Demonstrator: return m.Mode == TrainingMode.Teach ? RecordedStepCaption : CorrectWayCaption;
                case HudFigure.Guide: return WholeTaskCaption;
                default: return "";
            }
        }
    }

    // Defines the two layers the heads-up display's cameras draw its figures on
    public static class HudLayers
    {
        public const int Figures = 28, Panel = 29;
        public const int Both = (1 << Figures) | (1 << Panel);

        // A culling mask without the two layers
        public static int Without(int mask) => mask & ~Both;

        // Every enabled camera other than the display's own leaves the two layers out
        public static void KeepOthersOff(Camera a, Camera b)
        {
            foreach (var c in Camera.allCameras)
                if (c != null && c != a && c != b && (c.cullingMask & Both) != 0) c.cullingMask = Without(c.cullingMask);
        }
    }
}
