using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CastleWars.Client.EditorTools
{
    /// <summary>
    /// Batchmode Android build: IL2CPP, ARM64, signed APK. The keystore and its passwords come from
    /// environment variables (CW_KEYSTORE, CW_KEYSTORE_PASS, CW_KEY_ALIAS, CW_KEY_PASS) so nothing
    /// secret is stored in the repository. Output path: CW_APK_OUT.
    /// </summary>
    public static class AndroidBuild
    {
        public static void Run()
        {
            string keystore = Env("CW_KEYSTORE");
            string output = Environment.GetEnvironmentVariable("CW_APK_OUT") ?? "/workspace/castlewars3d/apk/CastleWars.apk";
            if (!File.Exists(keystore)) throw new Exception("keystore not found");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystore;
            PlayerSettings.Android.keystorePass = Env("CW_KEYSTORE_PASS");
            PlayerSettings.Android.keyaliasName = Env("CW_KEY_ALIAS");
            PlayerSettings.Android.keyaliasPass = Env("CW_KEY_PASS");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Icon/castle_icon.png");
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            PlayerSettings.productName = "Castle Wars";
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) scenes = new[] { "Assets/Scenes/Bootstrap.unity" };
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            });
            // never leave the passwords in ProjectSettings
            PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasPass = "";
            PlayerSettings.Android.keystoreName = "";
            PlayerSettings.Android.useCustomKeystore = false;
            AssetDatabase.SaveAssets();
            var s = report.summary;
            Debug.Log("[apk] result=" + s.result + " size=" + s.totalSize + " errors=" + s.totalErrors + " time=" + s.totalTime + " path=" + output);
            EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 2);
        }

        private static string Env(string key)
        {
            var v = Environment.GetEnvironmentVariable(key);
            if (string.IsNullOrEmpty(v)) throw new Exception(key + " is not set");
            return v;
        }
    }
}
