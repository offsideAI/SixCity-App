using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SixCity.Editor
{
    /// <summary>Command-line builds. Output goes to sixcity-app-src/Builds.</summary>
    public static class Builds
    {
        public static void Mac() => Build(BuildTarget.StandaloneOSX, "../Builds/mac/SixCity.app");
        public static void Ios() => Build(BuildTarget.iOS, "../Builds/ios");
        public static void Tvos() => Build(BuildTarget.tvOS, "../Builds/tvos");
        public static void Visionos() => Build(BuildTarget.VisionOS, "../Builds/visionos");

        static void Build(BuildTarget target, string path)
        {
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
            {
                Debug.LogError($"BUILD_BLOCKED {target}: the platform module is not installed");
                EditorApplication.Exit(3);
                return;
            }
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) scenes = new[] { $"{ProjectSetup.Scenes}/QA_Toolchain.unity" };
            var dev = Environment.GetCommandLineArgs().Contains("-release") ? BuildOptions.None : BuildOptions.Development;
            var r = BuildPipeline.BuildPlayer(scenes, path, target, dev);
            Debug.Log($"BUILD_{r.summary.result} {target} {r.summary.totalSize / 1e6:F0} MB errors={r.summary.totalErrors}");
            EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
