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
        /// <summary>For the Apple TV simulator on this Mac: shows the screens, says nothing about speed.</summary>
        public static void TvosSimulator()
        {
            PlayerSettings.tvOS.sdkVersion = tvOSSdkVersion.Simulator; // only in the throwaway clone
            Build(BuildTarget.tvOS, "../Builds/tvos-sim");
        }
        public static void Visionos() => Build(BuildTarget.VisionOS, "../Builds/visionos");

        /// <summary>Tells the store that full controllers work too. Unity only lists the remote.</summary>
        static void Controllers(string file)
        {
            var p = new UnityEditor.iOS.Xcode.PlistDocument(); p.ReadFromFile(file);
            var list = p.root.CreateArray("GCSupportedGameControllers");
            foreach (var kind in new[] { "MicroGamepad", "ExtendedGamepad" }) list.AddDict().SetString("ProfileName", kind);
            p.WriteToFile(file);
        }

        /// <summary>What iOS shows when it asks whether the game may add pictures to the Photos app.</summary>
        static void Photos(string file)
        {
            var p = new UnityEditor.iOS.Xcode.PlistDocument(); p.ReadFromFile(file);
            p.root.SetString("NSPhotoLibraryAddUsageDescription", "SixCity adds the pictures you take in photo mode to your photo library.");
            p.WriteToFile(file);
        }

        static void Build(BuildTarget target, string path)
        {
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
            {
                Debug.LogError($"BUILD_BLOCKED {target}: the platform module is not installed");
                EditorApplication.Exit(3);
                return;
            }
            Packs.Clean();
            // The tiles are addressable content and are built for this platform first.
            UnityEditor.AddressableAssets.Settings.AddressableAssetSettings.BuildPlayerContent(out var content);
            if (!string.IsNullOrEmpty(content.Error)) { Debug.LogError($"BUILD_CONTENT_FAILED {content.Error}"); EditorApplication.Exit(1); return; }
            Debug.Log($"BUILD_CONTENT_OK {content.Duration:F0}s bundles={content.FileRegistry.GetFilePaths().Count(p => p.EndsWith(".bundle"))} MB={content.FileRegistry.GetFilePaths().Where(System.IO.File.Exists).Sum(p => new System.IO.FileInfo(p).Length) / 1e6:F0}");
            Packs.Write(target);
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) scenes = new[] { $"{ProjectSetup.Scenes}/QA_Toolchain.unity" };
            var dev = Environment.GetCommandLineArgs().Contains("-release") ? BuildOptions.None : BuildOptions.Development;
            var r = BuildPipeline.BuildPlayer(scenes, path, target, dev);
            if (target == BuildTarget.tvOS && r.summary.result == BuildResult.Succeeded) Controllers(path + "/Info.plist");
            if (target == BuildTarget.iOS && r.summary.result == BuildResult.Succeeded) Photos(path + "/Info.plist");
            Debug.Log($"BUILD_{r.summary.result} {target} {r.summary.totalSize / 1e6:F0} MB errors={r.summary.totalErrors}");
            EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
