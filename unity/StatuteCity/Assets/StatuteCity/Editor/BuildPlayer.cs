using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

namespace StatuteCity.EditorTools
{
    /// <summary>
    /// Player builds for the batch check. Usage:
    ///   Unity -batchmode -quit -projectPath unity/StatuteCity -executeMethod StatuteCity.EditorTools.BuildPlayer.BuildLinux
    ///   Unity -batchmode -quit -projectPath unity/StatuteCity -executeMethod StatuteCity.EditorTools.BuildPlayer.BuildWindows
    /// The bootstrap scene is created on demand (it is empty; BridgeBootstrap builds everything at runtime).
    /// Development builds are used so the bridge is enabled even without -batchmode.
    /// </summary>
    public static class BuildPlayer
    {
        private const string ScenePath = "Assets/StatuteCity/Scenes/Bootstrap.unity";

        public static void BuildLinux()
        {
            Build(BuildTarget.StandaloneLinux64, "Build/Linux/StatuteCity.x86_64");
        }

        public static void BuildWindows()
        {
            Build(BuildTarget.StandaloneWindows64, "Build/Windows/StatuteCity.exe");
        }

        private static void Build(BuildTarget target, string output)
        {
            EnsureScene();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = target,
                options = BuildOptions.Development,
            });
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new Exception("build failed: " + report.summary.result);
            }
        }

        private static void EnsureScene()
        {
            if (File.Exists(ScenePath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
        }
    }
}
