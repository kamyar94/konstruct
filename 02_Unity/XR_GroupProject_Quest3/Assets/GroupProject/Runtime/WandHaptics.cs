using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Feedback;

namespace XRE.GroupProject
{
    // Defines when the wands may buzz: only for deliberate actions, never for hover
    public static class WandHaptics
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Apply();
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode) => Apply();

        public static int Apply()
        {
            int changed = 0;
            foreach (var f in Object.FindObjectsByType<SimpleHapticFeedback>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (f == null) continue;
                if (f.playHoverEntered || f.playHoverExited || f.playHoverCanceled) changed++;
                f.playHoverEntered = false;
                f.playHoverExited = false;
                f.playHoverCanceled = false;
            }
            return changed;
        }
    }
}
