using System;
using System.IO;
using Microsoft.Win32;
using UnityEditor;
using UnityEngine;

namespace XRE.GroupProject.Quest3.EditorTools
{
    // Selects Meta's Link runtime for Play every time the editor loads
    [InitializeOnLoad]
    public static class QuestLinkRuntime
    {
        const string Selected = "XR_SELECTED_RUNTIME_JSON";
        const string Runtime = "XR_RUNTIME_JSON";

        public static string LinkJson
        {
            get
            {
                if (Application.platform != RuntimePlatform.WindowsEditor) return "";
                var folder = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Oculus", "InstallLocation", "") as string;
                if (string.IsNullOrEmpty(folder)) return "";
                var json = Path.Combine(folder, @"Support\oculus-runtime\oculus_openxr_64.json");
                return File.Exists(json) ? json : "";
            }
        }

        static QuestLinkRuntime()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Selected)))
            {
                var link = LinkJson;
                if (link.Length > 0) Environment.SetEnvironmentVariable(Selected, link);
            }
            EditorApplication.playModeStateChanged += Changed;
        }

        static void Changed(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingEditMode) return;
            var chosen = Environment.GetEnvironmentVariable(Selected);
            if (!string.IsNullOrEmpty(chosen) && File.Exists(chosen)) Environment.SetEnvironmentVariable(Runtime, chosen);
        }
    }
}
