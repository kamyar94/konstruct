using System;
using System.IO;
using UnityEngine;

namespace XRE.GroupProject
{
    // The main menu's settings, from 05_Data/Settings/main_menu.json
    [Serializable]
    public sealed class MenuSettings
    {
        public bool calibrate_fallback_views = false;
        public int wand_slope_limit_deg = WandBoardFit.DefaultSlopeLimitDeg;
        public string laptop_view = "none";
        public int real_move_cm = RealMove.DefaultCm;
        public bool spoken_go = true;
        public string hands_only = "auto";
        public bool predict_hands = true;
        // Where the trainer's sound plays
        public string sound_out = "";
        public bool refine = false;

        public static int RealMoveCm => RealMove.Clamp(Current.real_move_cm);

        public static void StepRealMove(int steps)
        {
            int before = RealMoveCm, after = Mathf.Clamp(before + steps, RealMove.MinCm, RealMove.MaxCm);
            if (after == before) return;
            Current.real_move_cm = after;
            Current.Save(FilePath);
        }

        public static void SetLaptopView(string key) => Change(s => s.laptop_view = key);
        public static void SetSpokenGo(bool on) => Change(s => s.spoken_go = on);
        public static void SetHandsOnly(string choice) => Change(s => s.hands_only = choice);
        public static void SetPredictHands(bool on) => Change(s => s.predict_hands = on);
        public static void SetRefine(bool on) => Change(s => s.refine = on);

        // Refine switched on
        public static bool RefineOn => RefineOverride ?? Current.refine;
        // Tests of Refine itself turn it on
        public static bool? RefineOverride;

        static void Change(Action<MenuSettings> set)
        {
            set(Current);
            Current.Save(FilePath);
        }

        // Tests that cover the fallback views force them on
        public static bool? FallbackOverride;
        public static string OverridePath;

        static MenuSettings loaded;

        public static string DefaultPath => Path.Combine(ProjectPaths.Root, "05_Data", "Settings", "main_menu.json");
        static string FilePath => OverridePath ?? DefaultPath;

        public static bool CalibrateFallbackViews => FallbackOverride ?? Current.calibrate_fallback_views;

        public static int SlopeLimitDeg => WandBoardFit.ClampSlopeLimit(Current.wand_slope_limit_deg);

        // The knob's step
        public static void StepSlopeLimit(int steps)
        {
            int before = SlopeLimitDeg, after = Mathf.Clamp(before + steps, WandBoardFit.MinSlopeLimitDeg, WandBoardFit.MaxSlopeLimitDeg);
            if (after == before) return;
            Current.wand_slope_limit_deg = after;
            Current.Save(FilePath);
        }

        public static MenuSettings Current => loaded ??= Load(FilePath);

        public static MenuSettings Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var s = JsonUtility.FromJson<MenuSettings>(File.ReadAllText(path));
                    if (s != null) return s;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] main_menu.json not read: " + e.Message);
            }
            return new MenuSettings();
        }

        public bool Save(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonUtility.ToJson(this, true));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] main_menu.json not saved: " + e.Message);
                return false;
            }
        }

        public static void Reload() => loaded = null;
    }
}
