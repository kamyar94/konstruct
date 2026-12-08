using UnityEngine;

namespace XRE.GroupProject
{
    // Refine on the Teach pages
    public sealed partial class TrainerTablet
    {
        public const string RefineInMenuLine = "To refine these steps, open Refine in the main menu.";

        string refineHintFor = "";

        // A step row's meta line
        public static string StepMetaText(TutorialStep s, bool recorded, float seconds, bool usesRefined, out Color colour)
        {
            colour = recorded ? UiKit.Safe : UiKit.Muted;
            if (!recorded) return "Not recorded";
            return $"{seconds:0.0} s" + (usesRefined ? " · Refined" : "");
        }

        void SetStepMeta(TutorialEditor ed, int i)
        {
            if (i >= stepMetas.Count) return;
            var s = ed.Current.steps[i];
            bool recorded = ed.HasFrames(i);
            string text = StepMetaText(s, recorded, ed.StepSeconds(i), recorded && ed.UsesRefined(i), out var colour);
            if (stepMetas[i].text != text) stepMetas[i].text = text;
            stepMetas[i].color = colour;
        }

        // Every 0.1 s on the tutorial page
        void UpdateTeachStatus(TutorialEditor ed)
        {
            if (ed == null || teachStatus == null) return;
            string status = ed.Status ?? "";
            if (refineHintFor.Length > 0 && refineHintFor == status) status = RefineInMenuLine;
            else refineHintFor = "";
            if (teachStatus.text != status) teachStatus.text = status;
        }

        // Saved on the panel
        void SavedForRefine()
        {
            var ed = flow != null ? flow.Editor : null;
            if (ed == null || ed.Current == null) return;
            bool videos = false;
            for (int i = 0; i < ed.Current.steps.Count; i++) videos |= ed.HasFrames(i) && !string.IsNullOrEmpty(ed.Current.steps[i].take);
            refineHintFor = videos ? ed.Status ?? "" : "";
        }

        public string TeachStatusShown => teachStatus != null ? teachStatus.text : "";
    }
}
