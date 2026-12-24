using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Sightless.BuildPackaging
{
    /// <summary>Places the player documentation beside the Windows executable.</summary>
    internal sealed class DemoPackageDocuments : IPostprocessBuildWithReport
    {
        /// <summary>Runs after the player files have been written.</summary>
        public int callbackOrder => 0;

        /// <summary>Copies the current project documents into the Windows build directory.</summary>
        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneWindows64)
                return;

            string projectDirectory = Path.GetDirectoryName(Application.dataPath);
            string playerDirectory = Path.GetDirectoryName(Path.GetFullPath(report.summary.outputPath));
            foreach (string name in new[] { "README.md", "THIRD_PARTY_NOTICES.txt" })
                File.Copy(Path.Combine(projectDirectory, name), Path.Combine(playerDirectory, name), overwrite: true);
        }
    }
}
