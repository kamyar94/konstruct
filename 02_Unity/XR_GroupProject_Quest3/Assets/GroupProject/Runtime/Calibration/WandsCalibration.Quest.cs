using System;
using UnityEngine;

namespace XRE.GroupProject
{
    // The Quest's one Calibrate press
    public sealed partial class WandsCalibration
    {
        public const float HeadsetSeconds = 30f, LookSeconds = 10f;
        public const string QuestStarted = "Look at the board and hold still.";

        bool quest;
        string lookShown = "";

        // The press's line while the headset reads
        public static string LookLine(float elapsed)
        {
            int left = Mathf.CeilToInt(LookSeconds - elapsed);
            return left > 0 ? $"Look at the board and hold still · {left} s" : QuestStarted;
        }

        public bool QuestPress => quest;

        public bool StartQuest(TrackingHub trackingHub)
        {
            if (Running) return false;
            quest = true;
            hub = trackingHub;
            Fit = null;
            Board = null;
            Calibrated = false;
            answer = null;
            boardSeenRunning = boardDone = false;
            before = after = default;
            SideLine = RoomLine = "";
            side = null;
            if (hub == null) return Finish("The tracking is not set up in this scene.", UiTone.Caution);
            if (!hub.BoardRunning) hub.ReadBoard();
            boardSince = Time.unscaledTime;
            State = Phase.Reading;
            lookShown = LookLine(0f);
            Say(lookShown, UiTone.Resting);
            Debug.Log("[XRE] Calibrate (board): started.");
            QuestSetup.AskCalibrating();
            return true;
        }

        void TickQuest()
        {
            if (!boardDone)
            {
                if (hub.BoardRunning) boardSeenRunning = true;
                else if (boardSeenRunning || Time.unscaledTime - boardSince > 3f)
                {
                    boardDone = true;
                    Board = hub.BoardResult;
                }
                if (Time.unscaledTime - boardSince > BoardTimeoutSeconds)
                {
                    Finish("The board reading took too long: start the camera service and calibrate again.", UiTone.Caution);
                    return;
                }
            }
            bool headsetDone = HeadsetLinkStatus.HeadsetReadBoard.HasValue || Time.unscaledTime - boardSince > HeadsetSeconds;
            if (!headsetDone)
            {
                string press = HeadsetLinkStatus.PressMessage;
                string look = !string.IsNullOrEmpty(press) ? UiCopy.MenuText(UiCopy.Clean(press)) : LookLine(Time.unscaledTime - boardSince);
                if (look != lookShown)
                {
                    lookShown = look;
                    Say(look, UiTone.Resting);
                }
            }
            if (!boardDone || !headsetDone) return;
            string line = QuestOutcome(Board, hub.BoardStatus, out UiTone tone, out bool placed);
            Finish(line, tone, placed);
        }

        public static string QuestOutcome(BoardResult board, string boardStatus, out UiTone tone, out bool placed)
        {
            placed = false;
            tone = UiTone.Caution;
            if (board == null || !board.saved)
            {
                string why = UiCopy.Clean(board != null && board.message.Length > 0 ? board.message : boardStatus ?? "");
                return "The cameras did not read the board" + (why.Length > 0 ? ": " + why : ".") + " Lay it flat where every camera sees all of it and calibrate again.";
            }
            if (!board.KinectFound)
                return "The Kinect did not find the board. Nothing was changed: clear the board in the Kinect's picture and calibrate again.";
            placed = true;
            tone = UiTone.Safe;
            var missed = new System.Collections.Generic.List<string>();
            if (board.cameras != null)
                foreach (var c in board.cameras)
                    if (c == null || !c.found) missed.Add(UiCopy.DeviceName(c != null ? c.name : ""));
            if (missed.Count == 0) return "Calibrated.";
            tone = UiTone.Caution;
            return $"Calibrated. {string.Join(" and ", missed)} did not find the board: the others were placed. Move the board toward the middle of {(missed.Count == 1 ? "its picture" : "their pictures")} to include {(missed.Count == 1 ? "it" : "them")}.";
        }
    }
}
