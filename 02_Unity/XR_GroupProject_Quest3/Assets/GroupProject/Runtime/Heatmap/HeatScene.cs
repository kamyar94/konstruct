using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace XRE.GroupProject
{
    // What the heat map needs from the rest of the trainer
    public static class HeatScene
    {
        public enum Role { Other, Learner, Demonstrator, Ghost }

        static TrainingFlowManager flow;
        static XRBaseInteractable box;
        static bool boxSearched;
        static float nextSearch = float.NegativeInfinity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLookups()
        {
            flow = null;
            box = null;
            boxSearched = false;
            nextSearch = float.NegativeInfinity;
        }

        public static TrainingFlowManager Flow
        {
            get
            {
                Find();
                return flow;
            }
        }

        static void Find()
        {
            if (flow != null && (box != null || boxSearched)) return;
            float now = Time.unscaledTime;
            if (now >= nextSearch || now < nextSearch - 1f)
            {
                nextSearch = now + 0.5f;
                if (flow == null) flow = Object.FindFirstObjectByType<TrainingFlowManager>();
                if (box == null)
                {
                    var b = Object.FindFirstObjectByType<GrabbableBox>();
                    box = b != null ? b.GetComponent<XRBaseInteractable>() : null;
                    boxSearched = flow != null;
                }
            }
        }

        public static Role RoleOf(SkeletonView view)
        {
            var f = Flow;
            if (f == null || view == null) return Role.Other;
            return view == f.Learner ? Role.Learner : view == f.Demonstrator ? Role.Demonstrator : view == f.Ghost ? Role.Ghost : Role.Other;
        }

        // The person holds the box
        public static bool Holding(SkeletonView view)
        {
            if (view != null && RoleOf(view) == Role.Demonstrator)
            {
                var carton = view.GetComponentInChildren<DemoBoxCarry>();
                return (carton != null && carton.Carrying) || TrainingObjects.HeldBy(view);
            }
            if (view == null || view.Source != SkeletonView.SourceKind.Kinect || RoleOf(view) != Role.Learner) return false;
            Find();
            return (box != null && box.isSelected) || TrainingObjects.LearnerHoldsBox;
        }

        // The angles whose knees set the knee band, or null for the REBA bands
        public static BodyAngles GuideFor(SkeletonView view)
        {
            var f = Flow;
            if (f == null || view == null) return null;
            if (view == f.Demonstrator) return view.Angles;
            if (view != f.Learner) return null;
            if ((f.State == TrainingState.Practice || f.State == TrainingState.Retry) && Shown(f.Ghost)) return f.Ghost.Angles;
            if (f.State == TrainingState.Demonstration && Shown(f.Demonstrator)) return f.Demonstrator.Angles;
            return null;
        }

        // The learner's heat map is on during Learn and Teach
        public static bool HeatShownFor(SkeletonView view)
        {
            var f = Flow;
            if (f == null || view == null) return true;
            return view != f.Learner || f.Mode != TrainingMode.None;
        }

        static bool Shown(SkeletonView v) => v != null && v.isActiveAndEnabled && v.HasBody;
    }
}
