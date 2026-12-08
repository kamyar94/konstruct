using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace XRE.GroupProject.Quest3
{
    // A log of what the hands do, for finding why a press or a grab did not land
    [DefaultExecutionOrder(100)]
    public sealed class QuestHandsLog : MonoBehaviour
    {
        public const float RowSeconds = 0.1f, QuietSeconds = 5f;

        public static string LastFile { get; private set; } = "";

        StreamWriter writer;
        float nextRow, started;
        bool said;
        static readonly CultureInfo C = CultureInfo.InvariantCulture;

        void Start()
        {
            if (!Application.isPlaying || Application.isBatchMode) return;
            try
            {
                string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", "quest_hands");
                Directory.CreateDirectory(folder);
                LastFile = Path.Combine(folder, DateTime.Now.ToString("yyyyMMdd_HHmmss", C) + ".csv");
                writer = new StreamWriter(LastFile, false, new UTF8Encoding(false));
                writer.WriteLine("t,side,subsystem,tracked,counts,controller,menu_up,aim,strength,index_pinch,gap_m,pinched,two_fingers,poke_near,depth_m,poke_u,poke_v,ray_on_menu,ray_u,ray_v,panel_hands,panel_two,pointing,other_hand_click,edge_grab,panel_clicked_by_other,panel_carrying");
                started = Time.unscaledTime;
            }
            catch (Exception e)
            {
                Debug.Log("[XRE] Hands log not written: " + e.Message);
            }
        }

        void OnDestroy()
        {
            writer?.Flush();
            writer?.Dispose();
            writer = null;
        }

        static string F(float v) => float.IsNaN(v) ? "" : v.ToString("0.####", C);
        static string B(bool v) => v ? "1" : "0";

        void LateUpdate()
        {
            if (writer == null) return;
            var hands = QuestHands.Instance;
            bool running = hands != null && hands.SubsystemRunning;
            if (!said && (running || Time.unscaledTime - started > 30f))
            {
                said = true;
                Debug.Log($"[XRE] Hands: the hand tracking subsystem {(running ? "runs" : "has not started after 30 s")}; the hands log is {LastFile}.");
            }
            bool any = hands != null && (hands.RawTracked(true) || hands.RawTracked(false));
            if (Time.unscaledTime < nextRow) return;
            nextRow = Time.unscaledTime + (any ? RowSeconds : QuietSeconds);
            var menu = HeadsetMenuPanel.Instance;
            bool menuUp = menu != null && menu.Up;
            var panel = QuestPanelHands.Instance;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 1;
                var h = menu != null ? menu.Hands[i] : default;
                var line = new StringBuilder();
                line.Append(F(Time.unscaledTime - started)).Append(',').Append(left ? "left" : "right").Append(',')
                    .Append(B(running)).Append(',').Append(B(hands != null && hands.RawTracked(left))).Append(',')
                    .Append(B(hands != null && hands.Tracked(left))).Append(',').Append(B(QuestHands.ControllerTracked(left))).Append(',')
                    .Append(B(menuUp)).Append(',').Append(B(h.Aim)).Append(',').Append(F(h.Strength)).Append(',')
                    .Append(B(h.IndexPinch)).Append(',').Append(F(h.Gap)).Append(',').Append(B(h.Pinched)).Append(',')
                    .Append(B(h.TwoFingers)).Append(',').Append(B(h.PokeNear)).Append(',').Append(F(h.Depth)).Append(',')
                    .Append(F(h.PokeUv.x)).Append(',').Append(F(h.PokeUv.y)).Append(',').Append(B(h.RayOnPanel)).Append(',')
                    .Append(F(h.RayUv.x)).Append(',').Append(F(h.RayUv.y)).Append(',')
                    .Append(B(panel != null && panel.HandsAllowed)).Append(',').Append(B(panel != null && panel.TwoFingers(left))).Append(',')
                    .Append(B(h.Pointing)).Append(',').Append(B(h.OtherClick)).Append(',').Append(B(h.EdgeGrab)).Append(',')
                    .Append(B(panel != null && panel.ClickedByOther == i)).Append(',').Append(B(panel != null && panel.CarryingHand == i));
                writer.WriteLine(line.ToString());
            }
            if (!any) writer.Flush();
        }
    }
}
