using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BusAway.EditorTools
{
    public static class BusAwayAndroidBuildMenu
    {
        private const string CompanyName = "BusAway";
        private const string ProductName = "Bus Away";
        private const string ApplicationId = "com.busaway.puzzleclone";
        private const string OutputDirectory = "Builds/Android";
        private const string OutputFileName = "BusAway.apk";

        [MenuItem("Tools/Bus Away/Build/Prepare Android Settings", false, 220)]
        public static void PrepareAndroidSettings()
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ApplicationId);

            if (PlayerSettings.Android.bundleVersionCode < 1)
            {
                PlayerSettings.Android.bundleVersionCode = 1;
            }

            if (string.IsNullOrWhiteSpace(PlayerSettings.bundleVersion))
            {
                PlayerSettings.bundleVersion = "0.1.0";
            }

            Debug.Log($"Prepared Android settings for {ProductName} ({ApplicationId}).");
        }

        [MenuItem("Tools/Bus Away/Build/Switch To Android", false, 221)]
        public static void SwitchToAndroid()
        {
            PrepareAndroidSettings();

            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
            {
                Debug.Log("Android is already the active build target.");
                return;
            }

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        }

        [MenuItem("Tools/Bus Away/Build/Build Android APK", false, 222)]
        public static void BuildAndroidApk()
        {
            PrepareAndroidSettings();
            SwitchToAndroid();

            var scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                EditorUtility.DisplayDialog("Build Android APK", "Khong tim thay scene nao dang duoc enable trong Build Settings.", "OK");
                return;
            }

            Directory.CreateDirectory(OutputDirectory);
            var outputPath = Path.Combine(OutputDirectory, OutputFileName);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });

            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"Android APK built successfully: {outputPath}");
                EditorUtility.RevealInFinder(OutputDirectory);
                return;
            }

            throw new BuildFailedException($"Android APK build failed with result: {report.summary.result}");
        }
    }
}
