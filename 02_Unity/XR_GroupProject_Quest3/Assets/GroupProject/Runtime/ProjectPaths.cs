using System.IO;
using UnityEngine;

namespace XRE.GroupProject
{
    // Finds the Quest set's project folder from the editor or a built player
    public static class ProjectPaths
    {
        public const string SetFolder = "Quest3";

        static string root;

        public static string Root
        {
            get
            {
                if (root != null) return root;
                string start = Path.GetFullPath(Application.dataPath);
                return root = Find(start) ?? Path.GetFullPath(Path.Combine(start, "..", "..", "..", SetFolder));
            }
        }

        public static string Data => Path.Combine(Root, "05_Data");

        // The Quest set's folder for the nearest <dir> at or above 'from' that has one, or null
        public static string Find(string from)
        {
            var dir = new DirectoryInfo(from);
            for (int i = 0; i < 10 && dir != null; i++, dir = dir.Parent)
            {
                string set = Path.Combine(dir.FullName, SetFolder);
                if (Directory.Exists(Path.Combine(set, "05_Data")) && Directory.Exists(Path.Combine(set, "02_Unity")))
                    return set;
            }
            return null;
        }
    }
}
