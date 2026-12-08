using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace XRE.GroupProject
{
    // What is shown during training
    [Serializable]
    public sealed class CueSettings : ISerializationCallbackReceiver
    {
        public bool headsUp = true;
        public string hudView = "";
        public bool voiceGuide = true;
        public bool guide = true;
        public bool you = true;            // the mirror figure and its disc
        public bool demonstrator = true;
        public bool coloursOnYou = true;
        public bool stayInView = true;
        public bool dockHud;
        public bool onBody;
        public bool corrections;
        public int correctionDegrees = JointCorrectionRule.DefaultThreshold;
        // Hands-free control
        public bool lookSelect = true;
        public float lookSeconds = LookSelect.DefaultSeconds;
        public bool voiceControl = true;
        public bool mirrorPanel = true, posturePanel = true;

        public HudView View
        {
            get => string.IsNullOrEmpty(hudView) ? HudContent.ViewFromPanels(mirrorPanel, posturePanel) : HudContent.ViewOf(hudView);
            set
            {
                hudView = HudContent.WordOf(value);
                mirrorPanel = posturePanel = true;
            }
        }

        public CueSettings Copy() => (CueSettings)MemberwiseClone();

        public bool Same(CueSettings o) =>
            o != null && headsUp == o.headsUp && View == o.View && voiceGuide == o.voiceGuide && guide == o.guide && you == o.you &&
            demonstrator == o.demonstrator && coloursOnYou == o.coloursOnYou && onBody == o.onBody && stayInView == o.stayInView && dockHud == o.dockHud && corrections == o.corrections &&
            lookSelect == o.lookSelect && Mathf.Approximately(LookSelect.ClampSeconds(lookSeconds), LookSelect.ClampSeconds(o.lookSeconds)) && voiceControl == o.voiceControl &&
            JointCorrectionRule.ClampThreshold(correctionDegrees) == JointCorrectionRule.ClampThreshold(o.correctionDegrees);

        public void OnBeforeSerialize() => Settle();
        public void OnAfterDeserialize() => Settle();

        // The view as a word in the file
        void Settle()
        {
            if (string.IsNullOrEmpty(hudView))
            {
                if (HudContent.OffFromPanels(mirrorPanel, posturePanel)) headsUp = false;
                hudView = HudContent.WordOf(HudContent.ViewFromPanels(mirrorPanel, posturePanel));
            }
            mirrorPanel = posturePanel = true;
        }

        // What a whole try showed, noted as it goes
        public void NoteDuring(CueSettings now)
        {
            if (now == null) return;
            headsUp &= now.headsUp;
            voiceGuide &= now.voiceGuide;
            guide &= now.guide;
            you &= now.you;
            demonstrator &= now.demonstrator;
            coloursOnYou &= now.coloursOnYou;
            onBody &= now.onBody;
            stayInView &= now.stayInView;
            dockHud &= now.dockHud;
            lookSelect &= now.lookSelect;
            voiceControl &= now.voiceControl;
            if (!now.corrections) return;
            int t = JointCorrectionRule.ClampThreshold(now.correctionDegrees);
            correctionDegrees = corrections ? Math.Min(JointCorrectionRule.ClampThreshold(correctionDegrees), t) : t;
            corrections = true;
        }
    }

    // One spoken joint correction during a try, as kept in its record
    [Serializable]
    public sealed class SpokenCorrection
    {
        public float at;
        public int step;
        public string joint = "";          // back, neck, arm, elbow or knee
        public string side = "";
        public string direction = "";
        public float degrees;              // the trainee's angle less the teaching's
        public int threshold;
        public string phrase = "";
    }

    [Serializable]
    public sealed class RecordName
    {
        public string id = "";
        public string name = "";
    }

    // One trainee
    [Serializable]
    public sealed class TraineeProfile
    {
        public string format = "ite-trainee-1";
        public string name = "";
        public string created = "";        // yyyy-MM-dd HH:mm:ss
        public string lastTrained = "";
        public CueSettings cues = new CueSettings();
        public bool onBodyOffOnce;
        public List<string> formerNames = new List<string>();
        public List<RecordName> recordNames = new List<RecordName>();

        // The profile's folder, and whether it is on disk yet
        [NonSerialized] public string Folder = "";
        [NonSerialized] public bool OnDisk;
        // Filled when the profiles are listed
        [NonSerialized] public int SessionCount;
        [NonSerialized] public DateTime? LastSessionAt;

        public CueSettings Cues => cues ??= new CueSettings();

        public DateTime? LastActive
        {
            get
            {
                var chosen = ProfileText.ParseStamp(lastTrained);
                if (LastSessionAt == null) return chosen;
                if (chosen == null) return LastSessionAt;
                return chosen.Value > LastSessionAt.Value ? chosen : LastSessionAt;
            }
        }

        public string Initial => ProfileText.InitialOf(name);

        public string RecordNameOf(string id)
        {
            if (recordNames == null || string.IsNullOrEmpty(id)) return "";
            foreach (var r in recordNames) if (r != null && r.id == id) return r.name ?? "";
            return "";
        }

        public void SetRecordName(string id, string recordName)
        {
            if (string.IsNullOrEmpty(id)) return;
            recordNames ??= new List<RecordName>();
            recordNames.RemoveAll(r => r == null || r.id == id);
            if (!string.IsNullOrWhiteSpace(recordName)) recordNames.Add(new RecordName { id = id, name = recordName.Trim() });
        }
    }

    // A joint's peak in one try
    [Serializable]
    public sealed class JointPeak
    {
        public string joint = "";
        public float degrees;
        public float at;
        public bool hasCorrect;
        public float correct;
    }

    // Seconds spent in each risk band
    [Serializable]
    public sealed class BandSeconds
    {
        public float safe, caution, high;

        public void Add(Band b, float dt)
        {
            if (b == Band.Good) safe += dt;
            else if (b == Band.Warn) caution += dt;
            else if (b == Band.Bad) high += dt;
        }
    }

    [Serializable]
    public sealed class TryRecord
    {
        public int step;                    // the tutorial's step, from 0
        public int attempt;
        public string stepTitle = "";
        public string start = "", end = ""; // yyyy-MM-dd HH:mm:ss
        public float seconds;               // the recording's length
        public float trackedSeconds;
        public float reached = -1f;
        public string pace = "";
        public List<JointPeak> peaks = new List<JointPeak>();
        public BandSeconds back = new BandSeconds(), knees = new BandSeconds();
        // The back and both knees together
        public BandSeconds backAndKnees = new BandSeconds();
        public List<string> muscles = new List<string>();
        public CueSettings shown = new CueSettings();
        public List<string> notes = new List<string>();
        public List<SpokenCorrection> corrections = new List<SpokenCorrection>();
        public string framesFile = "";
        public string objectsFolder = "";

        public JointPeak Peak(string joint) => peaks?.Find(p => p.joint == joint);

        public float PeakBack
        {
            get
            {
                var p = Peak(StepCompare.NameOf(CompareJoint.Back));
                return p != null ? p.degrees : float.NaN;
            }
        }
    }

    [Serializable]
    public sealed class ProfileSession
    {
        public string format = "ite-trainee-session-1";
        public string id = "";
        public string name = "";           // given on History
        public string trainee = "";
        public string started = "", ended = "";
        public string taskId = "", taskTitle = "";
        public string computer = "";
        public int score = -1;
        public string[] sensors = new string[0];
        public List<TryRecord> tries = new List<TryRecord>();

        [NonSerialized] public string Folder = "";
        [NonSerialized] public bool Earlier;

        public DateTime StartedAt => ProfileText.ParseStamp(started) ?? DateTime.MinValue;

        public float PeakBack
        {
            get
            {
                float best = float.NaN;
                if (tries == null) return best;
                foreach (var t in tries)
                {
                    float v = t.PeakBack;
                    if (!float.IsNaN(v) && (float.IsNaN(best) || v > best)) best = v;
                }
                return best;
            }
        }
    }

    // The profile pages' words, as the trainee reads them
    public static class ProfileText
    {
        public const string Stamp = "yyyy-MM-dd HH:mm:ss";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string StampOf(DateTime t) => t.ToString(Stamp, Inv);

        public static DateTime? ParseStamp(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            if (DateTime.TryParseExact(s.Trim(), new[] { Stamp, "yyyy-MM-dd HH:mm" }, Inv, DateTimeStyles.None, out var t)) return t;
            return DateTime.TryParse(s, Inv, DateTimeStyles.None, out t) ? t : (DateTime?)null;
        }

        // The first letter of the name, as a capital
        public static string InitialOf(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            foreach (char c in name.Trim())
                if (char.IsLetterOrDigit(c)) return char.ToUpperInvariant(c).ToString();
            return "?";
        }

        public static string TraineeMeta(DateTime? last, int sessions, DateTime now)
        {
            string when = LastTrained(last, now);
            return sessions > 0 ? when + " · " + UiCopy.Plural(sessions, "session") : when;
        }

        public static string LastTrained(DateTime? last, DateTime now)
        {
            if (last == null) return "Not trained yet";
            int days = (now.Date - last.Value.Date).Days;
            if (days <= 0) return "Last trained today";
            if (days == 1) return "Last trained yesterday";
            if (days < 7) return $"Last trained {days} days ago";
            return "Last trained " + last.Value.ToString(last.Value.Year == now.Year ? "d MMM" : "d MMM yyyy", Inv);
        }

        public static string SessionWhen(DateTime t) => t == DateTime.MinValue ? "Earlier session" : t.ToString("d MMM HH:mm", Inv);

        // A record's name
        public static string SessionName(ProfileSession s) =>
            s == null ? "" : !string.IsNullOrWhiteSpace(s.name) ? s.name.Trim() : SessionWhen(s.StartedAt);

        // "Box lift from the floor · 3 tries"
        public static string SessionMeta(string task, int tries) =>
            (string.IsNullOrWhiteSpace(task) ? "Task" : task.Trim()) + " · " + UiCopy.Plural(tries, "try", "tries");
    }
}
