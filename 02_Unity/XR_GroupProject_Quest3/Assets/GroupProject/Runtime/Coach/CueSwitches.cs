namespace XRE.GroupProject
{
    // The show and hide switches of a trial, in the order the watch panel and the tablet show them
    public enum Cue { HeadsUp, VoiceGuide, Corrections, Guide, You, Demonstrator, ColoursOnYou, OnBody }

    // The switches as words and as fields of the trainee's CueSettings
    public static class CueSwitches
    {
        // The watch panel's rows
        public static readonly Cue[] Watch = { Cue.HeadsUp, Cue.VoiceGuide, Cue.Corrections, Cue.Guide, Cue.You, Cue.Demonstrator };
        // The tablet's chips
        public static readonly Cue[] Chips =
            { Cue.HeadsUp, Cue.VoiceGuide, Cue.Corrections, Cue.Guide, Cue.You, Cue.Demonstrator, Cue.ColoursOnYou, Cue.OnBody };

        public static string Label(Cue c)
        {
            switch (c)
            {
                case Cue.HeadsUp: return "Heads-up display";
                case Cue.VoiceGuide: return "Voice guide";
                case Cue.Corrections: return "Joint corrections";
                case Cue.Guide: return "Guide";
                case Cue.You: return "You";
                case Cue.Demonstrator: return "Demonstrator";
                case Cue.OnBody: return "Avatar on my body";
                default: return "Colours on you";
            }
        }

        public static bool Get(CueSettings s, Cue c)
        {
            if (s == null) return true;
            switch (c)
            {
                case Cue.HeadsUp: return s.headsUp;
                case Cue.VoiceGuide: return s.voiceGuide;
                case Cue.Corrections: return s.corrections;
                case Cue.Guide: return s.guide;
                case Cue.You: return s.you;
                case Cue.Demonstrator: return s.demonstrator;
                case Cue.OnBody: return s.onBody;
                default: return s.coloursOnYou;
            }
        }

        public static void Set(CueSettings s, Cue c, bool on)
        {
            if (s == null) return;
            switch (c)
            {
                case Cue.HeadsUp: s.headsUp = on; break;
                case Cue.VoiceGuide: s.voiceGuide = on; break;
                case Cue.Corrections: s.corrections = on; break;
                case Cue.Guide: s.guide = on; break;
                case Cue.You: s.you = on; break;
                case Cue.Demonstrator: s.demonstrator = on; break;
                case Cue.OnBody: s.onBody = on; break;
                default: s.coloursOnYou = on; break;
            }
        }

        // The figure a switch shows and hides, if it is a figure's switch
        public static bool IsFigure(Cue c, out FigurePlatform.Role role)
        {
            role = c == Cue.Guide ? FigurePlatform.Role.Guide : c == Cue.You ? FigurePlatform.Role.You : FigurePlatform.Role.Demonstrator;
            return c == Cue.Guide || c == Cue.You || c == Cue.Demonstrator;
        }

        // Whether a figure shows under the settings
        public static bool Shows(CueSettings s, FigurePlatform.Role role) =>
            s == null || (role == FigurePlatform.Role.Guide ? s.guide : role == FigurePlatform.Role.You ? s.you : s.demonstrator);

        // The heads-up display's view, and the view chosen
        public static HudView View(CueSettings s) => s != null ? s.View : HudView.Avatar;

        public static void SetView(CueSettings s, HudView view)
        {
            if (s != null) s.View = view;
        }

        public static bool Usable(CueSettings s, Cue c) => c != Cue.Corrections || s == null || s.voiceGuide;

        public static bool CorrectionsSpeak(CueSettings s) => s != null && s.voiceGuide && s.corrections;

        // The threshold of the joint corrections in degrees, one of the knob's steps
        public static int Threshold(CueSettings s) => JointCorrectionRule.ClampThreshold(s != null ? s.correctionDegrees : 0);

        // The knob turned by a number of steps
        public static void StepThreshold(CueSettings s, int steps)
        {
            if (s != null) s.correctionDegrees = JointCorrectionRule.StepThreshold(s.correctionDegrees, steps);
        }
    }
}
