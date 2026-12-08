using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace XRE.GroupProject.Quest3.EditorTools
{
    // Plays a scene of the Quest project over Link by itself, for tests nobody watches
    [InitializeOnLoad]
    public static class QuestAutoPlay
    {
        const string Key = "XRE.QuestAutoPlay.";
        const string LinkRuntime = @"D:\Meta Horizon\Support\oculus-runtime\oculus_openxr_64.json";
        const string DefaultScene = "Assets/GroupProject/Quest3Tests/HeadsetCameraLinkTest.unity";
        const string DefaultThen = "Assets/GroupProject/Quest3/Scenes/ITE_Quest.unity";
        static readonly string[] ViveLayers =
        {
            "DISABLE_XR_APILAYER_VIVE_HAND_TRACKING_1", "DISABLE_XR_APILAYER_VIVE_FACIAL_TRACKING_1",
            "DISABLE_XR_APILAYER_VIVE_SRWORKS_1", "DISABLE_XR_APILAYER_VIVE_XRTRACKER_1",
        };

        static QuestAutoPlay()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += PlayModeChanged;
        }

        static int Phase { get => SessionState.GetInt(Key + "phase", 0); set => SessionState.SetInt(Key + "phase", value); }

        const string RequestFile = "Temp/QuestAutoPlay.request";
        public const string StopFile = "Temp/QuestAutoPlay.stop";
        static double nextLook;
        static bool refreshed;
        const float StartSeconds = 60f;

        public static Action<string, float, string, bool, float> SimulatedStart;
        // For tests
        public static Action SimulatedRefresh;
        public static int CurrentPhase => Phase;
        public static bool LooksForRequests => Phase == 0;
        public static bool QuitsAfterTheRun => SessionState.GetBool(Key + "quit", false);
        // For tests
        public static void SetPhaseForTests(int phase, double asked = 0, bool quit = false)
        {
            Phase = phase;
            SessionState.SetFloat(Key + "asked", (float)asked);
            SessionState.SetBool(Key + "quit", quit);
        }
        // For tests
        public static void ResetForTests()
        {
            Phase = 0;
            refreshed = false;
            Forget();
            SimulatedStart = null;
            SimulatedRefresh = null;
        }

        static void LookForRequest()
        {
            if (EditorApplication.timeSinceStartup < nextLook) return;
            nextLook = EditorApplication.timeSinceStartup + 2;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            ReadRequest(RequestFile);
        }

        public static bool ReadRequest(string path)
        {
            if (!System.IO.File.Exists(path)) return false;
            if (!refreshed)
            {
                refreshed = true;
                Say("request seen: refreshing the project's files first");
                if (SimulatedRefresh != null) SimulatedRefresh();
                else AssetDatabase.Refresh();
                return false;
            }
            refreshed = false;
            string scene = DefaultScene, then = DefaultThen;
            float seconds = 60f, press = -1f;
            bool quit = false;
            foreach (var line in System.IO.File.ReadAllLines(path))
            {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string k = line.Substring(0, eq).Trim().ToLowerInvariant(), v = line.Substring(eq + 1).Trim();
                if (k == "scene" && v.Length > 0) scene = v;
                else if (k == "then") then = v;
                else if (k == "seconds") float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out seconds);
                else if (k == "quit") quit = v == "true" || v == "1" || v == "yes";
                else if (k == "press") float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out press);
                else if (k == "pages") SessionState.SetString(Key + "pages", v);
            }
            System.IO.File.Delete(path);
            if (seconds <= 0) seconds = 60f;
            Say("request found");
            if (SimulatedStart != null)
            {
                SessionState.SetBool(Key + "quit", quit);
                SimulatedStart(scene, seconds, then, quit, press);
            }
            else Start(scene, seconds, then, quit, press);
            return true;
        }

        public static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string name, string fallback)
            {
                int i = Array.IndexOf(args, name);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
            }
            string scene = Arg("-questScene", DefaultScene), then = Arg("-questThen", DefaultThen);
            float seconds = float.TryParse(Arg("-questSeconds", "60"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s) ? s : 60f;
            float press = float.TryParse(Arg("-questPress", "-1"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float pr) ? pr : -1f;
            SessionState.SetString(Key + "pages", Arg("-questPages", ""));
            Start(scene, seconds, then, Array.IndexOf(args, "-questQuit") >= 0, press);
        }

        public static void Start(string scene, float seconds, string then, bool quit, float press = -1f)
        {
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                {
                    Say("not run: an open scene has unsaved changes (" + UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).name + ")");
                    return;
                }
            UseLink();
            try { if (System.IO.File.Exists(StopFile)) System.IO.File.Delete(StopFile); } catch (Exception) { }
            SessionState.SetString(Key + "then", then ?? "");
            SessionState.SetFloat(Key + "seconds", seconds);
            SessionState.SetBool(Key + "quit", quit);
            SessionState.SetFloat(Key + "press", press);
            Say($"opening {scene}, playing it {seconds:0} s over Link, then {(string.IsNullOrEmpty(then) ? "staying" : then)}{(quit ? " and quitting" : "")}");
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            Phase = 1;
            SessionState.SetFloat(Key + "asked", (float)EditorApplication.timeSinceStartup);
            EditorApplication.EnterPlaymode();
        }

        // Unity's play-mode runtime choice lives in this process's environment
        static void UseLink()
        {
            if (System.IO.File.Exists(LinkRuntime))
            {
                Environment.SetEnvironmentVariable("XR_SELECTED_RUNTIME_JSON", LinkRuntime);
                Environment.SetEnvironmentVariable("XR_RUNTIME_JSON", LinkRuntime);
            }
            else Say("Meta's Link runtime not found at " + LinkRuntime);
            foreach (var v in ViveLayers) Environment.SetEnvironmentVariable(v, "1");
        }

        // The editor's Play state changed
        public static void PlayModeChanged(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.ExitingEditMode && Phase == 1) UseLink();
            if (s == PlayModeStateChange.EnteredPlayMode && Phase == 1)
            {
                Phase = 2;
                SessionState.SetFloat(Key + "start", (float)EditorApplication.timeSinceStartup);
                Say("playing");
            }
            if (s == PlayModeStateChange.EnteredEditMode && (Phase == 1 || Phase == 2))
            {
                Phase = 0;
                Forget();
                Say("stopped by hand");
            }
            if (s == PlayModeStateChange.EnteredEditMode && Phase == 3)
            {
                Phase = 0;
                string then = SessionState.GetString(Key + "then", "");
                Say("stopped");
                if (!string.IsNullOrEmpty(then) && System.IO.File.Exists(then)) EditorSceneManager.OpenScene(then, OpenSceneMode.Single);
                if (SessionState.GetBool(Key + "quit", false)) EditorApplication.Exit(0);
            }
        }

        // A run that ended by hand leaves nothing behind for the next Play someone starts
        static void Forget()
        {
            SessionState.SetFloat(Key + "press", -1f);
            SessionState.SetString(Key + "pages", "");
            SessionState.SetBool(Key + "quit", false);
        }

        public static bool GiveUpIfNotStarted(bool playingOrWillPlay, double now)
        {
            if (Phase != 1 || playingOrWillPlay || now - SessionState.GetFloat(Key + "asked", 0f) <= StartSeconds) return false;
            Phase = 0;
            Forget();
            Say("the Play did not start (are there compile errors?): ready for the next request");
            return true;
        }

        static void Tick()
        {
            GiveUpIfNotStarted(EditorApplication.isPlayingOrWillChangePlaymode, EditorApplication.timeSinceStartup);
            if (Phase == 0) LookForRequest();
            if (Phase != 2 || !EditorApplication.isPlaying) return;
            float since = (float)EditorApplication.timeSinceStartup - SessionState.GetFloat(Key + "start", 0f);
            float press = SessionState.GetFloat(Key + "press", -1f);
            if (press >= 0f && since >= press)
            {
                SessionState.SetFloat(Key + "press", -1f);
                Say("pressing Calibrate after " + since.ToString("0") + " s");
                QuestSetup.AskCalibrating();
            }
            Pages(since);
            bool stopAsked = System.IO.File.Exists(StopFile);
            if (stopAsked)
            {
                try { System.IO.File.Delete(StopFile); } catch (Exception) { }
                Say("stop asked after " + since.ToString("0") + " s");
            }
            if (!stopAsked && since < SessionState.GetFloat(Key + "seconds", 60f)) return;
            Phase = 3;
            Say("stopping after " + since.ToString("0") + " s");
            EditorApplication.ExitPlaymode();
        }

        // "Objects:40,Place:70"
        static void Pages(float since)
        {
            string plan = SessionState.GetString(Key + "pages", "");
            if (string.IsNullOrEmpty(plan)) return;
            var left = new System.Collections.Generic.List<string>();
            foreach (var item in plan.Split(','))
            {
                var bits = item.Split(':');
                if (bits.Length < 2 || !float.TryParse(bits[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float at)) continue;
                bool shot = bits.Length > 2;
                if (!shot && since >= at)
                {
                    if (Enum.TryParse(bits[0], out MainMenu.Section section) && MainMenu.Active != null)
                    {
                        MainMenu.Active.Open(section);
                        Say("opened " + section);
                    }
                    left.Add(bits[0] + ":" + (at + 4f).ToString(System.Globalization.CultureInfo.InvariantCulture) + ":shot");
                }
                else if (shot && since >= at)
                {
                    Say("menu picture: " + SavePicture(bits[0]));
                }
                else left.Add(item);
            }
            SessionState.SetString(Key + "pages", string.Join(",", left));
        }

        static string SavePicture(string name)
        {
            var rt = MainMenu.Picture;
            if (rt == null) return "no picture";
            var keep = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = keep;
            string folder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", "quest_menu_shots");
            System.IO.Directory.CreateDirectory(folder);
            string path = System.IO.Path.Combine(folder, DateTime.Now.ToString("HHmmss") + "_" + name + ".png");
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return path;
        }

        static void Say(string m) => Debug.Log("[QuestAutoPlay] " + m);
    }
}
