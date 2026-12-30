using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LestingCraft.Editor
{
    // GameCI custom build entry point. Keeping scene/pipeline creation here,
    // after editor initialization and script compilation, avoids the old
    // InitializeOnLoad race and makes the build fail loudly on invalid output.
    public static class CIBuild
    {
        public static void BuildWindows()
        {
            try
            {
                PipelineBootstrap.EnsureProject();

                string location = Path.GetFullPath(
                    Path.Combine("build", "StandaloneWindows64", "StandaloneWindows64.exe"));
                Directory.CreateDirectory(Path.GetDirectoryName(location));

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { PipelineBootstrap.ScenePath },
                    locationPathName = location,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                };

                Debug.Log("[LestingCraft] Building Windows player -> " + location);
                var report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Unity build failed: {report.summary.result}; errors={report.summary.totalErrors}, warnings={report.summary.totalWarnings}");
                }
                Debug.Log($"[LestingCraft] Windows build succeeded in {report.summary.totalTime.TotalSeconds:F1}s");
            }
            catch (Exception e)
            {
                Debug.LogError("[LestingCraft] CI build exception: " + e);
                EditorApplication.Exit(1);
            }
        }
    }
}
