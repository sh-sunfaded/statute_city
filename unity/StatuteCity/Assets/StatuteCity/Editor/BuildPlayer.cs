using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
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

        /// <summary>Same as BuildLinux but with the IL2CPP scripting backend (the Android build uses IL2CPP).</summary>
        public static void BuildLinuxIl2cpp()
        {
            Build(BuildTarget.StandaloneLinux64, "Build/LinuxIl2cpp/StatuteCity.x86_64", ScriptingImplementation.IL2CPP);
        }

        /// <summary>Application id of the Android development build (scripts/android-bridge-launch.sh uses the same value).</summary>
        public const string AndroidApplicationId = "com.DefaultCompany.StatuteCity";

        /// <summary>
        /// Development APK for a connected device: IL2CPP, ARM64, with the INTERNET permission forced on
        /// (the bridge listens on loopback, which still needs it on Android). Output: Build/Android/StatuteCity.apk.
        /// </summary>
        public static void BuildAndroid()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidApplicationId);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.forceInternetPermission = true;
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTarget.Android, "Build/Android/StatuteCity.apk", ScriptingImplementation.IL2CPP);
        }

        private static void Build(BuildTarget target, string output, ScriptingImplementation backend = ScriptingImplementation.Mono2x)
        {
            EnsureScene();
            // Pinned per build so that the result does not depend on what the project settings happen to hold.
            var group = target == BuildTarget.Android ? NamedBuildTarget.Android : NamedBuildTarget.Standalone;
            PlayerSettings.SetScriptingBackend(group, backend);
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
