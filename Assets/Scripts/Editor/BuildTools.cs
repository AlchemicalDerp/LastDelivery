using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using static LastDelivery.EditorTools.EditorAssetUtil;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Player builds. Batch:
    /// -executeMethod LastDelivery.EditorTools.BuildTools.BuildWindows
    /// Output goes to Builds/Windows (ignored by git).
    /// </summary>
    public static class BuildTools
    {
        public const string WindowsPlayerPath = "Builds/Windows/LastDelivery.exe";

        [MenuItem("Last Delivery/Build/Windows Player")]
        public static void BuildWindows()
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
                Fail("[Build] No scenes in the build settings. Build the test scene first.");

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = WindowsPlayerPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });

            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
                Fail($"[Build] {summary.result}: {summary.totalErrors} errors.");
            Debug.Log($"[Build] Windows player built: {WindowsPlayerPath}, {summary.totalSize / (1024 * 1024)} MB, {summary.totalTime.TotalSeconds:0}s.");
        }
    }
}
