using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRE.GroupProject
{
    // The Calibration page
    public sealed partial class TrainerTablet
    {
        static readonly string[] CalibrationTitles =
        {
            "Room and base stations", "Wand tip", "Board in SteamVR's room", "Cameras from the board", "Check by touching",
        };

        static readonly string[] CalibrationHints =
        {
            "Check the tape lies on your room's lines; if it does not, run SteamVR's Room Setup again.",
            "Hold a wand's tip on a fixed point and turn the wand about it for 15 seconds.",
            "Crouch beside the board, about 1 m from it, and look straight down at it; or touch its corners with the wand tip.",
            "Lay the board flat where every camera sees all of it, then read it.",
            "Touch the Kinect's colour lens or a phone's lens with the wand tip.",
        };

        const float StepTop = 116f, StepPitch = 124f;

        VrCalibration calib;
        readonly TMP_Text[] calibTexts = new TMP_Text[5];
        readonly Button[] calibButtons = new Button[5];
        Button touchCorners;
        RectTransform lookBar, lookFill;
        LineGraphic boardDrawing;
        int drawnCorner = -2;

        public VrCalibration Calib => calib;

        void BuildCalibration()
        {
            calib = VrCalibration.Ensure(gameObject);
            var rt = NewPage(Page.Calibration, "Calibration", "Back", () => Show(Page.Tracking), out _);
            UiKit.Button(rt, "Camera Feeds", "Camera feeds", new Vector2(568f, 32f), new Vector2(224f, 64f), UiVariant.Secondary, () => OpenFeeds(Page.Calibration), UiKit.SizeLabel);
            string[] labels = { "Check the room", "Calibrate the tip", "Look at the board", "Read the board", "Touch to check" };
            for (int i = 0; i < 5; i++)
            {
                float y = StepTop + i * StepPitch;
                if (i > 0) UiKit.Divider(rt, new Vector2(48f, y - 12f), 904f);
                calibTexts[i] = CalibrationStep(rt, i + 1, CalibrationTitles[i], y, i == 2 ? 440f : 584f, 56f);
                var step = i == 2 ? VrCalibration.Step.Look : (VrCalibration.Step)i;
                bool board = i == 2;
                calibButtons[i] = UiKit.Button(rt, "Calibration Step " + (i + 1), labels[i], new Vector2(704f, y + (board ? -4f : 4f)), new Vector2(248f, board ? UiKit.MinTarget : 64f),
                    board ? UiVariant.Primary : UiVariant.Secondary, () => calib.Run(step), UiKit.SizeLabel);
            }
            float boardY = StepTop + 2 * StepPitch;
            touchCorners = UiKit.Button(rt, "Calibration Touch Corners", "Touch corners", new Vector2(704f, boardY + 54f), new Vector2(248f, UiKit.MinTarget), UiVariant.Secondary,
                () => calib.Run(VrCalibration.Step.Board), UiKit.SizeCaption);
            lookBar = UiKit.Rect(rt, "Look Progress", new Vector2(104f, boardY + 104f), new Vector2(440f, 6f));
            lookBar.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.12f);
            lookFill = UiKit.Rect(lookBar, "Fill", Vector2.zero, new Vector2(0f, 6f));
            lookFill.gameObject.AddComponent<Image>().color = UiKit.Accent;
            lookBar.gameObject.SetActive(false);
            var drawing = UiKit.Rect(rt, "Board Drawing", new Vector2(560f, StepTop + 2 * StepPitch + 2f), new Vector2(128f, 96f));
            boardDrawing = drawing.gameObject.AddComponent<LineGraphic>();
            boardDrawing.raycastTarget = false;
            BuildGuided();
            BuildSystemCheck();
            BuildFeeds();
        }

        void RefreshCalibration()
        {
            if (calib == null) return;
            sensors?.Want(1f);
            sensors?.WantBoards(0.5f);
            var rows = CurrentProgress();
            var room = RoomNow();
            for (int i = 0; i < 5; i++)
            {
                var s = calib[(VrCalibration.Step)i];
                var lookStep = calib[VrCalibration.Step.Look];
                if (i == 2 && (lookStep.Running || (!s.Running && string.CompareOrdinal(lookStep.When, s.When) > 0))) s = lookStep;
                string when = s.When.Length > 0 ? s.When + " · " : "";
                string line = s.Running ? (i == 0 ? "Reading SteamVR's room." : i == 3 ? UiCopy.Clean(hub.BoardStatus ?? "Reading the board.")
                        : s == lookStep ? calib.LookLine : calib.Prompt)
                    : i == 2 ? RoomStepLine(room, when)
                    : i == 3 ? CamerasStepLine(s, when, rows)
                    : i == 4 ? CheckStepLine(s, when, room)
                    : s.Line.Length > 0 ? when + s.Line : CalibrationHints[i];
                SetText(calibTexts[i], line);
            }
            UiKit.SetLabel(calibButtons[1], calib[VrCalibration.Step.Tip].Running ? "Stop" : "Calibrate the tip");
            bool looking = calib[VrCalibration.Step.Look].Running;
            UiKit.SetLabel(calibButtons[2], looking ? "Stop" : "Look at the board");
            UiKit.SetLabel(touchCorners, calib[VrCalibration.Step.Board].Running ? "Stop" : "Touch corners");
            calibButtons[2].interactable = TrackingHub.AllowProcesses && !calib[VrCalibration.Step.Board].Running;
            touchCorners.interactable = !looking;
            var progress = looking ? calib.Look.Progress : null;
            bool bar = looking && progress != null && !float.IsNaN(progress.Fraction);
            if (lookBar.gameObject.activeSelf != bar) lookBar.gameObject.SetActive(bar);
            if (bar) lookFill.sizeDelta = new Vector2(440f * progress.Fraction, 6f);
            UiKit.SetLabel(calibButtons[4], calib[VrCalibration.Step.Check].Running ? "Done" : "Touch to check");
            bool reading = hub.BoardRunning;
            calibButtons[3].interactable = !reading && TrackingHub.AllowProcesses;
            UiKit.SetLabel(calibButtons[3], reading ? "Reading" : "Read the board");
            calibButtons[0].interactable = !calib[VrCalibration.Step.Room].Running;
            DrawBoard(calib[VrCalibration.Step.Board].Running ? calib.CornerIndex : -1);
        }

        string RoomStepLine(SensorLine room, string when)
        {
            if (calib[VrCalibration.Step.Tip].Running || (room.Room == RoomState.BoardNotInRoom && calib.LastAttempt() == null)) return CalibrationHints[2];
            return SensorStatus.Join(calib.LastAttempt() != null ? when : "", room.Status, room.Fix);
        }

        string CamerasStepLine(VrCalibration.StepState s, string when, System.Collections.Generic.IList<SensorProgress> rows)
        {
            string first = s.Line.Length > 0 ? when + s.Line.Split('\n')[0] : CalibrationHints[3];
            string cams = SensorStatus.CamerasLine(rows, "(step 3)");
            return cams.Length > 0 ? first + "\n" + cams : first;
        }

        string CheckStepLine(VrCalibration.StepState s, string when, SensorLine room)
        {
            var link = LinkNow();
            string first = SensorStatus.RoomNeededLine(link, "(step 3)");
            if (s.When.Length == 0) return first.Length > 0 ? first : CalibrationHints[4];
            string agree = link == RoomLink.Current && room.Room != RoomState.Checked && aligner != null ? aligner.Agreement : "";
            return when + s.Line + (first.Length > 0 ? " " + first : agree.Length > 0 ? " " + agree : "");
        }

        void DrawBoard(int next)
        {
            if (boardDrawing == null || next == drawnCorner) return;
            drawnCorner = next;
            var g = boardDrawing;
            g.Clear();
            Vector2 size = ((RectTransform)g.transform).rect.size;
            float h = size.y - 16f, w = h * 5f / 7f;
            var at = new Vector2((size.x - w) / 2f, 8f);
            Color line = new Color(1f, 1f, 1f, 0.55f), faint = new Color(1f, 1f, 1f, 0.18f);
            for (int i = 0; i <= 5; i++) g.Line(at + new Vector2(w * i / 5f, 0f), at + new Vector2(w * i / 5f, h), i == 0 || i == 5 ? 2f : 1f, i == 0 || i == 5 ? line : faint);
            for (int k = 0; k <= 7; k++) g.Line(at + new Vector2(0f, h * k / 7f), at + new Vector2(w, h * k / 7f), k == 0 || k == 7 ? 2f : 1f, k == 0 || k == 7 ? line : faint);
            for (int k = 1; k < 6; k++)
            {
                float y = h - h * k / 42f;
                g.Line(at + new Vector2(w / 5f + 2f, y), at + new Vector2(2f * w / 5f - 2f, y), 2f, faint);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector2 c = BoardTouch.CornerOnDrawing(i);
                Vector2 p = at + new Vector2(c.x * w, c.y * h);
                bool done = next >= 0 && i < next;
                bool now = i == next;
                g.Point(p, now ? 9f : 6f, now ? UiKit.Caution : done ? UiKit.Safe : line);
            }
            g.Commit();
        }

        public static string SetupTime(string setup)
        {
            string s = string.Join(" ", (setup ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            return DateTime.TryParseExact(s, "ddd MMM d HH:mm:ss yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime t)
                ? t.ToString("d MMM HH:mm", CultureInfo.InvariantCulture) : s;
        }
    }
}
