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

        /// <summary>
        /// Release (non-development) Linux player, to check that the uGUI desk is drawn in a release build too (UI spec §8/§9;
        /// stripEngineCode stays 0). The bridge still starts under -batchmode, so the batch check and /screenshot work.
        /// </summary>
        public static void BuildLinuxRelease()
        {
            Build(BuildTarget.StandaloneLinux64, "Build/LinuxRelease/StatuteCity.x86_64", ScriptingImplementation.Mono2x, BuildOptions.None);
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

        /// <summary>
        /// Release Android App Bundle (non-development, IL2CPP, ARM64). The bridge does not start in this build and the
        /// INTERNET permission is not requested. Output: Build/AndroidRelease/StatuteCity.aab.
        /// Env (all optional): STATUTECITY_VERSION (bundle version name), STATUTECITY_VERSION_CODE (integer),
        /// STATUTECITY_KEYSTORE / STATUTECITY_KEYSTORE_PASS / STATUTECITY_KEY_ALIAS / STATUTECITY_KEY_PASS (release signing;
        /// without them Unity signs with the debug keystore, which is fine for tester builds only).
        /// </summary>
        public static void BuildAndroidRelease()
        {
            // Version and signing come from the environment per build; the project settings are put back afterwards
            // so that a release build does not leave a version bump or key path in the working tree.
            string oldVersion = PlayerSettings.bundleVersion;
            int oldCode = PlayerSettings.Android.bundleVersionCode;
            bool oldCustom = PlayerSettings.Android.useCustomKeystore;
            string oldKeystore = PlayerSettings.Android.keystoreName;
            string oldAlias = PlayerSettings.Android.keyaliasName;
            try
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidApplicationId);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.Android.forceInternetPermission = false;
                string version = Environment.GetEnvironmentVariable("STATUTECITY_VERSION");
                if (!string.IsNullOrEmpty(version)) PlayerSettings.bundleVersion = version;
                if (int.TryParse(Environment.GetEnvironmentVariable("STATUTECITY_VERSION_CODE"), out int code) && code > 0) PlayerSettings.Android.bundleVersionCode = code;
                string keystore = Environment.GetEnvironmentVariable("STATUTECITY_KEYSTORE");
                if (!string.IsNullOrEmpty(keystore))
                {
                    PlayerSettings.Android.useCustomKeystore = true;
                    PlayerSettings.Android.keystoreName = keystore;
                    PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("STATUTECITY_KEYSTORE_PASS");
                    PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("STATUTECITY_KEY_ALIAS");
                    PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("STATUTECITY_KEY_PASS");
                }
                EditorUserBuildSettings.buildAppBundle = true;
                Build(BuildTarget.Android, "Build/AndroidRelease/StatuteCity.aab", ScriptingImplementation.IL2CPP, BuildOptions.None);
            }
            finally
            {
                PlayerSettings.bundleVersion = oldVersion;
                PlayerSettings.Android.bundleVersionCode = oldCode;
                PlayerSettings.Android.useCustomKeystore = oldCustom;
                PlayerSettings.Android.keystoreName = oldKeystore;
                PlayerSettings.Android.keyaliasName = oldAlias;
            }
        }

        private static void Build(BuildTarget target, string output, ScriptingImplementation backend = ScriptingImplementation.Mono2x, BuildOptions options = BuildOptions.Development)
        {
            EnsureScene();
            UiAssetSetup.Ensure();   // TMP essentials, Japanese font assets, texture settings of the desk UI
            // Pinned per build so that the result does not depend on what the project settings happen to hold.
            var group = target == BuildTarget.Android ? NamedBuildTarget.Android : NamedBuildTarget.Standalone;
            PlayerSettings.SetScriptingBackend(group, backend);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = target,
                options = options,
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
