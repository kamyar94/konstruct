using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace XRE.GroupProject.Tests
{
    // Tests that the trainer finds its own set's folder from the editor and from a built player
    public class ProjectPathsTests
    {
        [Test]
        public void TheQuestSetFolderIsFoundFromTheEditorAndFromAPlayer()
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
            string set = Path.Combine(project, ProjectPaths.SetFolder);
            if (!Directory.Exists(Path.Combine(set, "05_Data"))) Assert.Ignore("No Quest3\\05_Data beside this copy of the project.");
            Assert.AreEqual(set, ProjectPaths.Root, "the editor: Assets three levels down, then Quest3");
            Assert.AreEqual(Path.Combine(set, "05_Data"), ProjectPaths.Data);
            Assert.AreNotEqual(Path.Combine(project, "05_Data"), ProjectPaths.Data, "never the VIVE set's 05_Data");
            string player = Path.Combine(project, "02_Unity", "XR_GroupProject_Quest3", "Builds", "ITE_Quest3", "ITE_Quest3_Data");
            Assert.AreEqual(set, ProjectPaths.Find(player), "a player under XR_GroupProject_Quest3\\Builds: five levels down");
            Assert.IsNull(ProjectPaths.Find(Path.GetPathRoot(project)), "nothing above the project");
        }
    }
}
