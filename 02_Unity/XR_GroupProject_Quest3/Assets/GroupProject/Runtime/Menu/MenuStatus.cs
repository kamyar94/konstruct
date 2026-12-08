using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace XRE.GroupProject
{
    // What each section of the main menu says
    public static class MenuStatus
    {
        public struct Chip
        {
            public string Word, Line;
            public UiTone Tone;
            public Chip(string line, UiTone tone)
            {
                Word = "";
                Line = line;
                Tone = tone;
            }
            public Chip(string word, string line, UiTone tone)
            {
                Word = word;
                Line = line;
                Tone = tone;
            }
        }

        static string ToFix(int n) => n == 1 ? "1 to fix" : $"{n} to fix";

        // Status
        public static Chip Status(IList<(string name, TrackingHub.PartState state)> parts, CheckVerdict posture, CheckVerdict voice)
        {
            var down = new List<string>();
            bool starting = false;
            if (parts != null)
                foreach (var (name, state) in parts)
                {
                    if (state == TrackingHub.PartState.Starting || state == TrackingHub.PartState.Stopping) starting = true;
                    else if (state != TrackingHub.PartState.Running) down.Add(name);
                }
            int warns = (posture.Warns ? 1 : 0) + (voice.Warns ? 1 : 0);
            if (down.Count > 0)
                return new Chip(ToFix(down.Count + warns), down.Count == 1 ? down[0] + " is not running" : $"{down.Count} services are not running: {string.Join(", ", down)}", UiTone.High);
            if (starting) return new Chip("Starting", "Starting the services", UiTone.Caution);
            if (posture.Warns) return new Chip(ToFix(warns), UiCopy.Clean(!string.IsNullOrEmpty(posture.Problem) ? posture.Problem : posture.Line ?? ""), posture.Tone);
            if (voice.Warns) return new Chip(ToFix(warns), UiCopy.Clean(!string.IsNullOrEmpty(voice.Problem) ? voice.Problem : voice.Line ?? ""), voice.Tone);
            bool none = parts == null || parts.Count == 0;
            return new Chip(none ? "Not checked" : "Ready", none ? "Not checked yet" : "Every service is running", none ? UiTone.Resting : UiTone.Safe);
        }

        // Room
        public static Chip Room(bool readerAnswering, int boundaryCorners, int baseStations, bool spaceChecked, bool spaceMatches, string spaceLine) =>
            Room(readerAnswering, boundaryCorners, baseStations, spaceChecked, spaceMatches, spaceLine, false, "");

        public static Chip Room(bool readerAnswering, int boundaryCorners, int baseStations, bool spaceChecked, bool spaceMatches, string spaceLine,
            bool baseMoved, string basesText)
        {
            if (!readerAnswering) return new Chip("Not seen", "The headset's poses are not coming: wake it and connect it to this laptop", UiTone.High);
            if (boundaryCorners < 3) return new Chip("No boundary", "No boundary: set your boundary in the headset", UiTone.Caution);
            if (baseStations == 0 && !HeadsetLinkStatus.Active) return new Chip("Not seen", "No base station is seen", UiTone.High);
            if (baseMoved && !HeadsetLinkStatus.Active) return new Chip("Moved", UiCopy.Clean(!string.IsNullOrEmpty(basesText) ? basesText : "A base station moved since the calibration. Calibrate again."), UiTone.Caution);
            if (spaceChecked && !spaceMatches) return new Chip("Off", UiCopy.Clean(!string.IsNullOrEmpty(spaceLine) ? spaceLine : "Unity's tracking space differs from the posture service's"), UiTone.Caution);
            string stations = baseStations == 1 ? "1 base station" : $"{baseStations} base stations";
            return new Chip("Ready", $"Boundary read, {stations}", UiTone.Safe);
        }

        // Cameras
        public static Chip Cameras(CameraServiceState state, IList<BoardView> boards, bool calibrating, int placed)
        {
            var shown = MainMenu.CamerasView.ShownCameras(state);
            var missing = new List<string>();
            int n = 0;
            foreach (var c in shown)
                if ((c.state ?? "").ToLowerInvariant() == "disconnected") missing.Add(UiCopy.DeviceName(c.Label));
                else n++;
            if (calibrating || state == null || state.cams == null || n == 0) return Cameras(state, boards);
            placed = Mathf.Clamp(placed, 0, n);
            string word = $"{placed} of {n}";
            string gone = missing.Count > 0 ? $" · {string.Join(", ", missing)} not connected" : "";
            if (placed == n) return new Chip(word, $"{placed} of {n} placed" + gone, UiTone.Safe);
            int left = n - placed;
            return new Chip(word, (left == 1 ? "1 camera is" : $"{left} cameras are") + " not placed yet: calibrate" + gone, UiTone.Caution);
        }

        // Cameras while calibrating
        public static Chip Cameras(CameraServiceState state, IList<BoardView> boards)
        {
            if (state == null || state.cams == null) return new Chip("Off", "The camera service is not answering", UiTone.High);
            var shown = MainMenu.CamerasView.ShownCameras(state);
            int n = shown.Count, off = 0;
            var missing = new List<string>();
            foreach (var c in shown)
                if ((c.state ?? "").ToLowerInvariant() == "disconnected")
                {
                    off++;
                    missing.Add(UiCopy.DeviceName(c.Label));
                }
            if (n == 0) return new Chip("None", "No camera is connected", UiTone.High);
            int readable = 0;
            if (boards != null) foreach (var b in boards) if (b != null && b.Readable) readable++;
            string cams = n == 1 ? "1 camera" : $"{n} cameras";
            string word = $"{Mathf.Min(readable, n)} of {n}";
            if (off > 0) return new Chip(word, $"{string.Join(", ", missing)} not connected", UiTone.Caution);
            if (boards == null || boards.Count == 0) return new Chip($"{n - off} of {n}", cams + " connected", UiTone.Safe);
            return new Chip(word, readable == n ? $"{cams}, all read the board" : $"{cams}, {readable} read the board", readable == n ? UiTone.Safe : UiTone.Caution);
        }

        // Calibrate
        public static Chip Calibrate(bool running, string runLine, string statusWord, UiTone statusTone, string statusSentence)
        {
            if (running) return new Chip("Calibrating", string.IsNullOrEmpty(runLine) ? "Calibrating" : UiCopy.Clean(runLine), UiTone.Accent);
            string word = (statusWord ?? "").Trim(), sentence = UiCopy.Clean(statusSentence ?? "").Trim();
            if (word.Length == 0 && sentence.Length == 0) return new Chip("Not yet", "Not calibrated yet", UiTone.Resting);
            return new Chip(word, sentence.Length == 0 ? word : word.Length == 0 ? sentence : word + ": " + sentence, statusTone);
        }

        public static (string word, UiTone tone) CalibrateWord(bool running, bool ever, bool holds, float errorCm)
        {
            if (running) return ("Calibrating", UiTone.Accent);
            if (holds) return (float.IsNaN(errorCm) || errorCm <= 0f ? "Done" : errorCm.ToString("0.0", CultureInfo.InvariantCulture) + " cm", UiTone.Safe);
            return ever ? ("Redo", UiTone.Caution) : ("Not yet", UiTone.Caution);
        }

        // Real objects
        public static Chip Objects(int registered, string line) =>
            new Chip(registered.ToString(CultureInfo.InvariantCulture), string.IsNullOrEmpty(line) ? (registered == 0 ? "No real object registered" : "") : line, UiTone.Resting);

        // Trainee and task
        public static Chip Trainee(string trainee, string task)
        {
            trainee = (trainee ?? "").Trim();
            task = (task ?? "").Trim();
            if (trainee.Length == 0) return new Chip("", task.Length > 0 ? task + ": choose who trains" : "Choose who trains and the task", UiTone.Resting);
            return new Chip("", task.Length > 0 ? trainee + ", " + task : trainee + ": choose the task", task.Length > 0 ? UiTone.Safe : UiTone.Resting);
        }

        // Start VR's line
        public static Chip Start(Chip status, Chip calibrate)
        {
            if (status.Tone == UiTone.High) return new Chip("A service is not running: " + LowerFirst(status.Line) + ".", UiTone.High);
            if (calibrate.Tone == UiTone.Safe) return new Chip("Ready. Press Start VR, then put on the headset.", UiTone.Safe);
            return new Chip("Not calibrated yet: the sensors' twins wait in grey until you calibrate. You can still start.", UiTone.Caution);
        }

        public enum Where { Status, Room, Cameras, Calibrate, Objects, Trainee, Place }

        public struct Fix
        {
            public string Text;
            public Where Section;
            public bool Required;
        }

        public struct Needs
        {
            public bool PostureAnswering, KinectStreaming, HeadsetTracked, LeftWand, RightWand, CalibrationHolds, CalibratedEver, TraineeChosen, TaskChosen;
            public bool VoiceWarns, ListeningWarns;
            public string PhonesLine;
            public string PlaceLine;
        }

        public struct Readiness
        {
            public bool Ready;                      // nothing required is missing
            public string Word;
            public UiTone Tone;
            public List<Fix> Fixes;
        }

        // Ready for VR
        public static Readiness Ready(Needs n)
        {
            var fixes = new List<Fix>();
            void Add(bool missing, string text, Where where, bool required)
            {
                if (missing) fixes.Add(new Fix { Text = text, Section = where, Required = required });
            }
            Add(!n.PostureAnswering, "The posture model is not answering.", Where.Status, true);
            Add(!n.KinectStreaming, "The Kinect is not streaming.", Where.Cameras, true);
            Add(!n.HeadsetTracked, "The headset is not tracked.", Where.Room, true);
            Add(!n.LeftWand && !n.RightWand, "Neither wand is tracked: switch them on.", Where.Room, true);
            Add(n.LeftWand != n.RightWand, $"The {(n.LeftWand ? "right" : "left")} wand is not tracked: press its system button.", Where.Room, true);
            Add(!n.CalibrationHolds, n.CalibratedEver ? "The calibration no longer holds: calibrate again." : "Not calibrated yet.", Where.Calibrate, true);
            Add(!n.TraineeChosen || !n.TaskChosen, !n.TraineeChosen ? "Choose who trains and the task." : "Choose the task.", Where.Trainee, true);
            Add(n.VoiceWarns, "The trainer's voice needs a look.", Where.Status, false);
            Add(n.ListeningWarns, "Listening needs a look.", Where.Status, false);
            Add(!string.IsNullOrEmpty(n.PhonesLine), n.PhonesLine, Where.Cameras, false);
            foreach (var line in (n.PlaceLine ?? "").Split('\n')) Add(line.Length > 0, line, Where.Place, false);
            bool ready = !fixes.Exists(f => f.Required);
            return new Readiness
            {
                Ready = ready,
                Word = fixes.Count == 0 ? "Ready for VR" : ToFix(fixes.Count),
                Tone = fixes.Count == 0 ? UiTone.Safe : UiTone.Caution,
                Fixes = fixes,
            };
        }

        static string LowerFirst(string s) => string.IsNullOrEmpty(s) ? "" : char.ToLowerInvariant(s[0]) + s.Substring(1).TrimEnd('.');
    }
}
