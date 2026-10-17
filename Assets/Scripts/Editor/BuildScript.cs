using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Mothlight.EditorTools
{
    public static class BuildScript
    {
        private const string OutputFolder = "Builds";
        private const float BytesPerMegabyte = 1024f * 1024f;

        [MenuItem("Mothlight/Build Android Release APK")]
        public static void BuildAndroidRelease() => BuildAndroid(false);

        [MenuItem("Mothlight/Build Android Test APK (debug tools)")]
        public static void BuildAndroidDevelopment() => BuildAndroid(true);

        private static void BuildAndroid(bool development)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Fail("Модуль Android Build Support не установлен (Unity Hub → Installs → Add modules).");
                return;
            }

            ProjectSetup.Apply();
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.development = development;

            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Directory.CreateDirectory(OutputFolder);
            string suffix = development ? "-test" : string.Empty;
            string path = Path.Combine(OutputFolder, $"{ProjectSetup.ProductName}-{ProjectSetup.Version}{suffix}.apk");

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = BuildTarget.Android,
                options = development ? BuildOptions.Development : BuildOptions.None
            });

            if (report.summary.result != BuildResult.Succeeded)
            {
                Fail($"Сборка не удалась: {report.summary.result}, ошибок: {report.summary.totalErrors}.");
                return;
            }

            float sizeMb = new FileInfo(path).Length / BytesPerMegabyte;
            Debug.Log($"[BuildScript] Готово: {path}, {sizeMb:0.0} МБ, сцен: {scenes.Length}, время {report.summary.totalTime:mm\\:ss}.");
        }

        private static void Fail(string message)
        {
            Debug.LogError($"[BuildScript] {message}");
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
