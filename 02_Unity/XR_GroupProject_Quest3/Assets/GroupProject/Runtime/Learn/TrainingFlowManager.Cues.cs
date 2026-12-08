using UnityEngine;

namespace XRE.GroupProject
{
    // The show and hide switches during training
    public sealed partial class TrainingFlowManager
    {
        bool cuesApplied, coloursForced;

        // The parts that show and use the switches
        void AttachCues()
        {
            JointCorrections.Of(this, true);
            if (GetComponent<HeadsUpDisplay>() == null) gameObject.AddComponent<HeadsUpDisplay>();
            if (GetComponent<WatchPanel>() == null) gameObject.AddComponent<WatchPanel>();
        }

        public bool CueOn(Cue c) => CueSwitches.Get(Cues, c);

        // A switch turned during training
        public void SetCue(Cue c, bool on)
        {
            CueSwitches.Set(Cues, c, on);
            if (Mode != TrainingMode.None) ApplyCue(c);
            if (Mode == TrainingMode.Learn) SaveCues();
        }

        public void ToggleCue(Cue c) => SetCue(c, !CueOn(c));

        // The heads-up display from the tablet's home page
        public HudView HeadsUpView => CueSwitches.View(Cues);

        public void SetHeadsUp(bool on)
        {
            if (Cues.headsUp == on) return;
            Cues.headsUp = on;
            SaveCues();
        }

        // The tablet frame's two tabs
        public void SetStayInView(bool on)
        {
            if (Cues.stayInView == on) return;
            Cues.stayInView = on;
            SaveCues();
        }

        public void SetDockHud(bool on)
        {
            if (Cues.dockHud == on && (!on || Cues.headsUp)) return;
            Cues.dockHud = on;
            if (on) Cues.headsUp = true;
            SaveCues();
        }

        // Hands-free control
        public void SetLookSelect(bool on)
        {
            if (Cues.lookSelect == on) return;
            Cues.lookSelect = on;
            SaveCues();
        }

        public void StepLookSeconds(int halfSteps)
        {
            float before = LookSelect.ClampSeconds(Cues.lookSeconds), after = LookSelect.ClampSeconds(before + halfSteps * LookSelect.StepSeconds);
            if (Mathf.Approximately(after, Cues.lookSeconds)) return;
            Cues.lookSeconds = after;
            SaveCues();
        }

        public void SetVoiceControl(bool on)
        {
            if (Cues.voiceControl == on) return;
            Cues.voiceControl = on;
            SaveCues();
        }

        public void SetHeadsUpView(HudView view)
        {
            if (HeadsUpView == view) return;
            CueSwitches.SetView(Cues, view);
            SaveCues();
        }

        public int CorrectionThreshold => CueSwitches.Threshold(Cues);

        public void StepCorrectionThreshold(int steps)
        {
            int before = CorrectionThreshold;
            CueSwitches.StepThreshold(Cues, steps);
            if (CorrectionThreshold != before && Mode == TrainingMode.Learn) SaveCues();
        }

        // One figure back to its own size, turn and place, or all three
        public void ResetFigure(FigurePlatform.Role role) => FigurePlatforms.Reset(role);
        public void ResetFigures() => FigurePlatforms.ResetAll();

        public void ApplyCues()
        {
            var c = Cues;
            FigurePlatforms.SetShown(FigurePlatform.Role.Guide, c.guide);
            FigurePlatforms.SetShown(FigurePlatform.Role.You, c.you);
            FigurePlatforms.SetShown(FigurePlatform.Role.Demonstrator, c.demonstrator);
            Narrator.GuideOff = Mode == TrainingMode.Learn && !c.voiceGuide;
            cuesApplied = true;
            ApplyColours();
        }

        void ApplyCue(Cue c)
        {
            cuesApplied = true;
            if (CueSwitches.IsFigure(c, out var role)) FigurePlatforms.SetShown(role, CueSwitches.Shows(Cues, role));
            else if (c == Cue.VoiceGuide) Narrator.GuideOff = Mode == TrainingMode.Learn && !Cues.voiceGuide;
            else if (c == Cue.ColoursOnYou) ApplyColours();
        }

        // Back in the menu
        void RestoreCues()
        {
            if (!cuesApplied) return;
            cuesApplied = false;
            FigurePlatforms.SetShown(FigurePlatform.Role.Guide, true);
            FigurePlatforms.SetShown(FigurePlatform.Role.You, true);
            FigurePlatforms.SetShown(FigurePlatform.Role.Demonstrator, true);
            Narrator.GuideOff = false;
            if (coloursForced && learner != null && learner.Heatmap != null) learner.Heatmap.Override = null;
            coloursForced = false;
        }

        // Each frame
        void TickCues()
        {
            if (Mode == TrainingMode.None)
            {
                RestoreCues();
                return;
            }
            if (cuesApplied) ApplyColours();
            if (Mode == TrainingMode.Learn && State == TrainingState.Practice && tryShown != null) tryShown.NoteDuring(Cues);
        }

        void ApplyColours()
        {
            var heat = learner != null ? learner.Heatmap : null;
            if (heat == null || learner.SeeThrough) return;
            bool plain = !Cues.coloursOnYou;
            if (plain && heat.Override != AvatarHeatmap.Look.Off)
            {
                heat.Override = AvatarHeatmap.Look.Off;
                coloursForced = true;
            }
            else if (!plain && coloursForced)
            {
                heat.Override = null;
                coloursForced = false;
            }
        }
    }
}
