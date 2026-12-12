using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DeliveryLife.EditorTools
{
    public static class BuildScript
    {
        static string[] Scenes()
        {
            var scenes = EditorBuildSettings.scenes;
            var paths = new string[scenes.Length];
            for (int i = 0; i < scenes.Length; i++) paths[i] = scenes[i].path;
            if (paths.Length == 0) paths = new[] { SceneBuilder.ScenePath };
            return paths;
        }

        [MenuItem("Delivery Life/Build WebGL")]
        public static void BuildWebGL()
        {
            try
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                string output = Path.Combine(Directory.GetCurrentDirectory(), "Builds", "WebGL");
                Directory.CreateDirectory(output);
                var options = new BuildPlayerOptions
                {
                    scenes = Scenes(),
                    locationPathName = output,
                    target = BuildTarget.WebGL,
                    options = BuildOptions.None
                };
                var report = BuildPipeline.BuildPlayer(options);
                LogReport("WebGL", report, output);
            }
            catch (Exception e)
            {
                Debug.LogError("[BuildScript] WebGL FAILED: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        [MenuItem("Delivery Life/Build Android APK")]
        public static void BuildAndroid()
        {
            try
            {
                EditorUserBuildSettings.buildAppBundle = false;
                string dir = Path.Combine(Directory.GetCurrentDirectory(), "Builds", "Android");
                Directory.CreateDirectory(dir);
                string output = Path.Combine(dir, "DeliveryLife3D.apk");
                var options = new BuildPlayerOptions
                {
                    scenes = Scenes(),
                    locationPathName = output,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };
                var report = BuildPipeline.BuildPlayer(options);
                LogReport("Android", report, output);
            }
            catch (Exception e)
            {
                Debug.LogError("[BuildScript] Android FAILED: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        static void LogReport(string label, BuildReport report, string output)
        {
            var summary = report.summary;
            Debug.Log("[BuildScript] " + label + " result=" + summary.result +
                      " size=" + summary.totalSize + " errors=" + summary.totalErrors +
                      " warnings=" + summary.totalWarnings + " output=" + output);
            if (summary.result != BuildResult.Succeeded && Application.isBatchMode)
                EditorApplication.Exit(1);
        }
    }
}
