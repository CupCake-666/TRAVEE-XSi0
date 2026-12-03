using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Travee.TicTacToe.VR.Editor
{
    /// <summary>
    /// Meniul „TRAVEE > Build .apk de probă (Quest)”: build de dezvoltare al scenei VR, in Builds/XSi0-proba.apk.
    /// Fiind „Development Build”, jocul porneste singur (StandaloneTestMode) daca nu il porneste platforma, deci
    /// se poate incerca pe orice casca Quest, instalat direct (de exemplu cu Meta Quest Developer Hub).
    ///
    /// Pentru platforma TRAVEE se face build-ul normal (File > Build Profiles, fara Development Build).
    /// </summary>
    static class VRBuild
    {
        public const string OutputPath = "Builds/XSi0-proba.apk";

        [MenuItem("TRAVEE/Build .apk de probă (Quest)", priority = 21)]
        static void BuildTestApk()
        {
            var report = Build();
            if (report.summary.result == BuildResult.Succeeded)
                EditorUtility.RevealInFinder(OutputPath);
        }

        /// <summary>Pentru linia de comanda: -executeMethod Travee.TicTacToe.VR.Editor.VRBuild.BatchBuild</summary>
        public static void BatchBuild()
        {
            var report = Build();
            if (Application.isBatchMode)
                EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        static BuildReport Build()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { VRSceneSetup.ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.Development,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[TRAVEE] Build .apk de probă: {summary.result}, {summary.totalSize / (1024f * 1024f):F1} MB, " +
                      $"{summary.totalErrors} erori, {summary.totalTime.TotalMinutes:F1} min → {OutputPath}");
            return report;
        }
    }
}
