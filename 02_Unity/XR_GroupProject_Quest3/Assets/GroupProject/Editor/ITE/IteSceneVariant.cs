using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace XRE.GroupProject.EditorTools
{
    // The objects the shared scene builder made, handed to a scene variant so it can add or change its own parts
    public sealed class IteBuildContext
    {
        public Transform Root;              // "GroupProject"
        public Transform Room;              // "Training Room"
        public Transform Lighting;
        public Transform TrackingSpace;     // the XR rig's floor offset
        public Transform Rig;               // the XR Origin
        public Camera Camera;               // the rig's camera
        public ViveControllerModel LeftController, RightController;
        public TrainingFlowManager Flow;
        public TrainerTablet Tablet;
        public RoomAligner Aligner;
        public TutorialEditor Editor;
        public SkeletonView Learner, Ghost, Demonstrator;
        public BodyDiagram Monitor;
        public VirtualKeyboard Keyboard;
        public IteScene Scene;
        public TMP_FontAsset Font;

        // Sets a serialized field of a component, as the builder does for its own references
        public void Set(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(property);
            if (p == null)
            {
                Debug.LogWarning($"[XRE] {target.GetType().Name} has no field '{property}'.");
                return;
            }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // A scene built by the shared scene builder
    public abstract class IteSceneVariant
    {
        public abstract string SceneName { get; }
        public abstract IteScene.Kind Kind { get; }
        // Virtual so a variant can save elsewhere
        public virtual string ScenePath => $"Assets/GroupProject/Scenes/{SceneName}.unity";
        // Whether the room's lighting is baked after the build
        public virtual bool Bake => true;
        public virtual void Build(IteBuildContext ctx) { }
    }

    // The three scenes, their menu items and their place in the build settings
    public static class IteScenes
    {
        public static readonly IteSceneVariant VR = new IteSceneVR();
        public static readonly IteSceneVariant AR = new IteSceneAR();
        public static readonly IteSceneVariant Desktop = new IteSceneDesktop();
        public static IEnumerable<IteSceneVariant> All => new[] { VR, AR, Desktop };

        [MenuItem("ITE/Build ITE_Final_VR", priority = 1)]
        public static void BuildVR() => GroupProjectSetup.BuildScene(VR);

        [MenuItem("ITE/Build ITE_Final_AR", priority = 2)]
        public static void BuildAR() => GroupProjectSetup.BuildScene(AR);

        [MenuItem("ITE/Build ITE_Final_Desktop", priority = 3)]
        public static void BuildDesktop() => GroupProjectSetup.BuildScene(Desktop);

        [MenuItem("ITE/Build All Three Scenes", priority = 20)]
        public static void BuildAll()
        {
            foreach (var v in All) GroupProjectSetup.BuildScene(v);
            EditorSceneManagerOpen(VR.ScenePath);
        }

        // Batch entry points
        public static void BatchBuild()
        {
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-iteScene");
            string list = at >= 0 && at + 1 < args.Length ? args[at + 1] : "VR";
            foreach (var key in list.Split(','))
            {
                var v = All.FirstOrDefault(x => string.Equals(x.Kind.ToString(), key.Trim(), System.StringComparison.OrdinalIgnoreCase));
                if (v == null) Debug.LogWarning("[XRE] No ITE scene called " + key);
                else GroupProjectSetup.BuildScene(v);
            }
        }

        public static void BatchBuildPlayer()
        {
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-iteScene"), outAt = System.Array.IndexOf(args, "-iteOut");
            string key = at >= 0 && at + 1 < args.Length ? args[at + 1] : "VR";
            var v = All.FirstOrDefault(x => string.Equals(x.Kind.ToString(), key.Trim(), System.StringComparison.OrdinalIgnoreCase));
            if (v == null)
            {
                Debug.LogError("[XRE] No ITE scene called " + key);
                EditorApplication.Exit(1);
                return;
            }
            string folder = outAt >= 0 && outAt + 1 < args.Length ? args[outAt + 1] : System.IO.Path.Combine("Builds", v.SceneName);
            EditorApplication.Exit(BuildPlayer(v, folder) ? 0 : 1);
        }

        public static bool BuildPlayer(IteSceneVariant v, string folder)
        {
            if (!System.IO.File.Exists(v.ScenePath))
            {
                Debug.LogError("[XRE] " + v.ScenePath + " is not built yet.");
                return false;
            }
            System.IO.Directory.CreateDirectory(folder);
            PlayerSettings.enableFrameTimingStats = true;
            var options = new BuildPlayerOptions
            {
                scenes = new[] { v.ScenePath },
                locationPathName = System.IO.Path.Combine(folder, v.SceneName + ".exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = UnityEditor.BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            bool ok = summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
            Debug.Log($"[XRE] Player of {v.SceneName}: {summary.result}, {summary.totalSize / (1024f * 1024f):0} MB in {summary.totalTime.TotalSeconds:0} s, " +
                      $"{summary.totalErrors} errors, {summary.totalWarnings} warnings, at {options.locationPathName}");
            return ok;
        }

        public static void BatchBuildAll() => BuildAll();
        public static void BatchBuildVR() => BuildVR();
        public static void BatchBuildAR() => BuildAR();
        public static void BatchBuildDesktop() => BuildDesktop();

        // The three scenes first in the build settings, VR first, others kept after them
        public static void RegisterInBuildSettings()
        {
            var ours = All.Select(v => v.ScenePath).Where(p => System.IO.File.Exists(p)).ToList();
            var rest = EditorBuildSettings.scenes.Where(s => !ours.Contains(s.path) && !s.path.EndsWith("/MidtermSlice.unity")).ToList();
            EditorBuildSettings.scenes = ours.Select(p => new EditorBuildSettingsScene(p, true)).Concat(rest).ToArray();
        }

        static void EditorSceneManagerOpen(string path)
        {
            if (System.IO.File.Exists(path)) UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
        }
    }
}
