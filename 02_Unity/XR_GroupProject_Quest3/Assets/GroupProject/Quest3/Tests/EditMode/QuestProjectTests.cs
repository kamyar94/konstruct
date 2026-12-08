using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using XRE.GroupProject.Quest3.EditorTools;

namespace XRE.GroupProject.Quest3.Tests
{
    // The Quest project is for the Quest only
    public class QuestProjectTests
    {
        const string Settings = "Assets/XR/Settings/OpenXRPackageSettings.asset";

        // Each Windows feature's id and whether it is on, read from the settings file
        static Dictionary<string, bool> WindowsFeatures()
        {
            var on = new Dictionary<string, bool>();
            foreach (var block in File.ReadAllText(Settings).Split(new[] { "--- !u!" }, StringSplitOptions.None))
            {
                var name = Regex.Match(block, @"m_Name: (.+) Standalone\r?\n");
                var id = Regex.Match(block, @"featureIdInternal: (\S+)");
                var enabled = Regex.Match(block, @"m_enabled: (\d)");
                if (name.Success && id.Success && enabled.Success) on[id.Groups[1].Value] = enabled.Groups[1].Value == "1";
            }
            return on;
        }

        [Test]
        public void OnlyTheQuestsControllersAndHandsAreOn()
        {
            var on = WindowsFeatures();
            Assert.Greater(on.Count, 20, "the Windows features are read");
            foreach (var other in new[] { "com.unity.openxr.feature.input.htcvive", "com.unity.openxr.feature.input.valveindex",
                         "com.unity.openxr.feature.input.hpreverb", "com.unity.openxr.feature.input.microsoftmotioncontroller" })
                Assert.IsFalse(on.TryGetValue(other, out bool o) && o, other + " is off");
            foreach (var quest in new[] { "com.unity.openxr.feature.input.oculustouch", "com.unity.openxr.feature.input.metaquestplus",
                         "com.unity.openxr.feature.input.handtrackingsubsystem", "com.unity.openxr.feature.input.handinteraction",
                         "com.unity.openxr.feature.input.metahandtrackingaim", "com.meta.openxr.feature.metaxr",
                         "com.unity.openxr.feature.arfoundation-meta-session", "com.unity.openxr.feature.arfoundation-meta-camera",
                         "com.unity.openxr.feature.meta-boundary-visibility" })
                Assert.IsTrue(on.TryGetValue(quest, out bool q) && q, quest + " is on");
        }

        [Test]
        public void PlayUsesMetasLinkRuntimeWithoutAnyoneChoosingIt()
        {
            string link = QuestLinkRuntime.LinkJson;
            if (link.Length == 0) Assert.Ignore("The Meta Horizon Link app is not installed on this computer.");
            Assert.AreEqual(link, Environment.GetEnvironmentVariable("XR_SELECTED_RUNTIME_JSON"), "chosen when the editor loaded");
        }
    }
}
