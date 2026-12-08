using System.Collections.Generic;
using UnityEngine;

namespace XRE.GroupProject
{
    // The setup's state in the log whenever it changes
    public sealed partial class MainMenu
    {
        string loggedRoom = "", loggedCameras = "", loggedFixes = "";

        void LogSetupChanges(CameraServiceState state)
        {
            var room = chips[(int)Section.Room];
            string r = Said(room.Word, room.Line);
            if (Quest)
                r += QuestSetup.Boundary != null ? $"; the headset's boundary: {QuestSetup.Boundary.Length} corners"
                    : QuestSetup.HeadsetHasBoundary == true ? "; the headset's boundary is on, its outline not given (over the cable)"
                    : QuestSetup.HeadsetHasBoundary == false ? "; the headset has no boundary" : "; the headset has not said whether its boundary is on";
            if (r != loggedRoom)
            {
                loggedRoom = r;
                Debug.Log("[XRE] Setup: Room " + r + ".");
            }

            var cams = chips[(int)Section.Cameras];
            string c = Said(cams.Word, cams.Line);
            var notPlaced = new List<string>();
            if (state != null && state.cams != null)
                foreach (var cam in CamerasView.ShownCameras(state))
                {
                    if (CamOff(cam) || PlacedNow(cam, cam.IsKinect) == true) continue;
                    notPlaced.Add($"{UiCopy.DeviceName(cam.Label)} (camera service: {(string.IsNullOrEmpty(cam.state) ? "no state" : cam.state)}; skeleton service: {StandWords(cam)})");
                }
            if (notPlaced.Count > 0) c += "; not placed: " + string.Join(", ", notPlaced);
            if (c != loggedCameras)
            {
                loggedCameras = c;
                Debug.Log("[XRE] Setup: Cameras " + c + ".");
            }

            var fixes = new List<string>();
            if (readiness.Fixes != null) foreach (var f in readiness.Fixes) fixes.Add(f.Text);
            string x = fixes.Count == 0 ? "nothing to fix" : $"{fixes.Count} to fix: " + string.Join(" | ", fixes);
            if (x != loggedFixes)
            {
                loggedFixes = x;
                Debug.Log("[XRE] Setup: " + x);
            }
        }

        static string Said(string word, string line) => string.IsNullOrEmpty(line) ? $"\"{word}\"" : $"\"{word}\" ({line})";

        // What the skeleton service's placements say of a camera
        static string StandWords(CameraEntry cam)
        {
            if (cam.IsKinect) return KinectTwin.Active == null ? "no Kinect twin" : "the Kinect not placed";
            if (CameraStands.Active == null) return "placements not read";
            foreach (var s in CameraStands.Active.Stands)
                if (s != null && s.Place != null && SameCamera(s.Place, cam))
                    return !s.Place.HasPose ? "listed without a pose" : s.Place.State == CameraPlace.Look.PlaceAgain ? "listed, not aligned" : s.Place.State.ToString().ToLowerInvariant();
            return "not in its list";
        }
    }
}
