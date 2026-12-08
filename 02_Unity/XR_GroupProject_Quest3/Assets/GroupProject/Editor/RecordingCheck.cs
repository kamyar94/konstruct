using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace XRE.GroupProject.EditorTools
{
    // Replays the newest tutorial and logs per-joint jumps in raw and cleaned data and how often lost
    public static class RecordingCheck
    {
        [MenuItem("ITE/Setup/Check Newest Recording")]
        public static void Run()
        {
            var tutorial = TutorialStore.All().Where(t => !t.BuiltIn).OrderBy(t => t.created).LastOrDefault();
            if (tutorial == null) { Debug.Log("[XRE] No saved tutorial to check."); return; }
            var frames = TutorialStore.LoadFrames(tutorial, 0);
            var stab = new SkeletonStabilizer();
            var outP = new Vector3[KJ.Count];
            var smooth = new Vector3[KJ.Count];
            var q = new JointQuality[KJ.Count];
            int[] watch = { KJ.KneeLeft, KJ.AnkleLeft, KJ.FootLeft, KJ.KneeRight, KJ.AnkleRight, KJ.FootRight };
            var rawJump = new float[KJ.Count];
            var cleanJump = new float[KJ.Count];
            var lost = new int[KJ.Count];
            Vector3[] prevRaw = null, prevClean = null;
            for (int i = 0; i < frames.Count; i++)
            {
                var f = frames[i];
                stab.Update(1, f.Joints, f.States, new Ground(f.Floor, f.Joints).Up, f.t, outP, q);
                for (int k = 0; k < KJ.Count; k++)
                    smooth[k] = i == 0 ? outP[k] : smooth[k] + (outP[k] - smooth[k]) * (q[k] == JointQuality.Ok ? 0.45f : 0.2f);
                foreach (int k in watch)
                {
                    if (q[k] == JointQuality.Lost) lost[k]++;
                    if (prevRaw != null)
                    {
                        rawJump[k] = Mathf.Max(rawJump[k], Vector3.Distance(f.Joints[k], prevRaw[k]));
                        cleanJump[k] = Mathf.Max(cleanJump[k], Vector3.Distance(smooth[k], prevClean[k]));
                    }
                }
                prevRaw = (Vector3[])f.Joints.Clone();
                prevClean = (Vector3[])smooth.Clone();
            }
            var sb = new StringBuilder($"[XRE] Recording check of \"{tutorial.title}\" ({frames.Count} frames)\n");
            string[] names = { "KneeLeft", "AnkleLeft", "FootLeft", "KneeRight", "AnkleRight", "FootRight" };
            for (int i = 0; i < watch.Length; i++)
                sb.AppendLine($"  {names[i],-10} largest jump raw {rawJump[watch[i]]:0.00} m, cleaned {cleanJump[watch[i]]:0.00} m, lost in {lost[watch[i]] * 100f / frames.Count:0}% of frames");
            Debug.Log(sb.ToString());
        }
    }
}
