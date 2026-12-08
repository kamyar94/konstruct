using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace XRE.GroupProject
{
    // Keeps unsaved teaching recordings on disk as drafts and offers them again when Teach opens
    public static class TutorialDrafts
    {
        public static string Root => TutorialStore.DraftsRoot;

        public sealed class Draft
        {
            public Tutorial Tutorial;
            public Dictionary<int, List<RecordedFrame>> Frames = new Dictionary<int, List<RecordedFrame>>();
            public Dictionary<int, List<RecordedFrame>> Live = new Dictionary<int, List<RecordedFrame>>();
            public DateTime Saved;
            public int RecordedSteps => Frames.Count;
        }

        // Writes the tutorial and its recorded steps as a draft
        public static string Write(Tutorial t, IDictionary<int, List<RecordedFrame>> frames, IDictionary<int, List<RecordedFrame>> live = null) =>
            TutorialStore.Save(t, frames, Root, live);

        // The newest draft with at least one recorded step, or null
        public static Draft Newest()
        {
            try
            {
                if (!Directory.Exists(Root)) return null;
                foreach (string dir in Directory.GetDirectories(Root).OrderByDescending(d => Directory.GetLastWriteTimeUtc(d)))
                {
                    string json = Path.Combine(dir, "tutorial.json");
                    if (!File.Exists(json)) continue;
                    var t = JsonUtility.FromJson<Tutorial>(File.ReadAllText(json));
                    if (t == null || t.steps == null) continue;
                    if (string.IsNullOrEmpty(t.id)) t.id = Path.GetFileName(dir);
                    var d = new Draft { Tutorial = t, Saved = File.GetLastWriteTime(json) };
                    for (int i = 0; i < t.steps.Count; i++)
                    {
                        var f = TutorialStore.LoadFrames(t, i, Root);
                        if (f != null && f.Count > 0) d.Frames[i] = f;
                        var l = TutorialStore.LoadLiveFrames(t, i, Root);
                        if (l != null && l.Count > 0) d.Live[i] = l;
                    }
                    if (d.RecordedSteps > 0) return d;
                }
            }
            catch (Exception e)
            {
                Debug.Log("[XRE] Teaching drafts could not be read: " + e.Message);
            }
            return null;
        }

        // Removes a tutorial's draft
        public static void Delete(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            string dir = Path.Combine(Root, id);
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch (Exception e) { Debug.Log("[XRE] A teaching draft could not be removed: " + e.Message); }
        }
    }
}
