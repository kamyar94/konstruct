using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace XRE.GroupProject.EditorTools
{
    // Reports which assets the scene needs lie in folders the archive leaves out, with sizes
    public static class ArchiveCheck
    {
        public const string Scene = "Assets/GroupProject/Scenes/ITE_Final_VR.unity";

        public static readonly string[] LeftOut =
        {
            "Library/", "Temp/", "Logs/", "obj/", "UserSettings/", "Assets/Environment/Unfinished Building/",
        };

        [MenuItem("ITE/Check Archive Dependencies")]
        public static void Run()
        {
            var roots = new List<string> { Scene };
            string[] resourceFolders = AssetDatabase.GetAllAssetPaths()
                .Where(p => p.StartsWith("Assets/") && AssetDatabase.IsValidFolder(p) && Path.GetFileName(p) == "Resources")
                .OrderBy(p => p).ToArray();
            if (resourceFolders.Length > 0)
                roots.AddRange(AssetDatabase.FindAssets("", resourceFolders).Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => !AssetDatabase.IsValidFolder(p)).Distinct());
            string[] deps = AssetDatabase.GetDependencies(roots.ToArray(), true).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToArray();
            var inLeftOut = deps.Where(d => LeftOut.Any(x => d.StartsWith(x, StringComparison.OrdinalIgnoreCase))).ToList();

            var sb = new StringBuilder();
            sb.AppendLine($"Roots: the scene {Scene} and {roots.Count - 1} assets in {resourceFolders.Length} Resources folders:");
            foreach (var f in resourceFolders) sb.AppendLine("  " + f);
            sb.AppendLine($"Dependencies: {deps.Length} assets.");
            sb.AppendLine($"In a folder the archive leaves out: {inLeftOut.Count}.");
            foreach (var d in inLeftOut) sb.AppendLine("  LEFT OUT BUT NEEDED: " + d);
            sb.AppendLine();
            sb.AppendLine("Size by folder (megabytes, the files on disk):");
            foreach (var g in deps.GroupBy(Folder).OrderByDescending(g => g.Sum(Size)))
                sb.AppendLine($"  {g.Sum(Size) / 1048576.0,9:0.0}  {g.Count(),5}  {g.Key}");
            sb.AppendLine();
            sb.AppendLine("Every dependency:");
            foreach (var d in deps) sb.AppendLine("  " + d);
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Path.GetFullPath("Logs/archive_check.txt"), sb.ToString());
            Debug.Log($"[XRE] Archive check: {deps.Length} dependencies of the scene and the Resources folders, {inLeftOut.Count} in a left-out folder. Logs/archive_check.txt");
        }

        // The first three levels of a path, for the size table
        static string Folder(string path)
        {
            string[] parts = path.Split('/');
            return string.Join("/", parts.Take(Math.Min(3, parts.Length - 1)));
        }

        static long Size(string path)
        {
            try { return new FileInfo(path).Length; }
            catch (Exception) { return 0; }
        }
    }
}
