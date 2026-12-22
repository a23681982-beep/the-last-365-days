using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLast365Days.EditorTools
{
    /// <summary>
    /// Entry points for the CI build. Called by game-ci as
    /// TheLast365Days.EditorTools.BuildScript.BuildWebGL.
    /// Exits non-zero on any failure so GitHub Actions fails loudly instead of
    /// reporting a green run with no player.
    /// </summary>
    public static class BuildScript
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";

        /// <summary>
        /// The playable street. When it is present it is the scene the build ships:
        /// a street you can walk down is worth more to look at than a plane and a capsule.
        /// The smoke scene stays as the fallback for a checkout that has no street yet.
        /// </summary>
        public const string StreetScenePath = "Assets/Scenes/Street.unity";

        [MenuItem("365 Days/Build/WebGL")]
        public static void BuildWebGLMenu()
        {
            Build(BuildTarget.WebGL, OutputPath(BuildTarget.WebGL));
        }

        [MenuItem("365 Days/Build/Windows 64")]
        public static void BuildWindowsMenu()
        {
            Build(BuildTarget.StandaloneWindows64, OutputPath(BuildTarget.StandaloneWindows64));
        }

        // ---- CI entry points -------------------------------------------------

        /// <summary>
        /// Unity Build Automation's auto-detected entry point. The service looks for a
        /// static method named PerformBuild on a class named BuildScript; without it the
        /// runner falls back to a default build that reads an empty scene list and fails
        /// with "There were no scenes configured to build!".
        /// The target comes from -buildTarget on the command line, defaulting to WebGL.
        /// </summary>
        public static void PerformBuild()
        {
            BuildTarget target = TargetFromCommandLine();
            Debug.Log("[TL365] PerformBuild target=" + target);
            Build(target, OutputPath(target));
        }

        static BuildTarget TargetFromCommandLine()
        {
            string value = CommandLineValue("-buildTarget");
            if (string.IsNullOrEmpty(value)) return BuildTarget.WebGL;

            switch (value.Trim().ToLowerInvariant())
            {
                case "webgl": return BuildTarget.WebGL;
                case "win64":
                case "windows64":
                case "standalonewindows64": return BuildTarget.StandaloneWindows64;
                case "android": return BuildTarget.Android;
                default:
                    Debug.LogWarning("[TL365] Unrecognised -buildTarget '" + value + "', building WebGL.");
                    return BuildTarget.WebGL;
            }
        }

        public static void BuildWebGL()
        {
            Build(BuildTarget.WebGL, OutputPath(BuildTarget.WebGL));
        }

        public static void BuildWindows()
        {
            Build(BuildTarget.StandaloneWindows64, OutputPath(BuildTarget.StandaloneWindows64));
        }

        public static void BuildAndroid()
        {
            Build(BuildTarget.Android, OutputPath(BuildTarget.Android));
        }

        // ---- internals -------------------------------------------------------

        static string OutputPath(BuildTarget target)
        {
            string fromCi = CommandLineValue("-customBuildPath");
            if (!string.IsNullOrEmpty(fromCi)) return fromCi;
            return Path.Combine("build", target.ToString());
        }

        static void Build(BuildTarget target, string outputPath)
        {
            int exitCode = 1;
            try
            {
                Directory.CreateDirectory(outputPath);
                ConfigurePlayer();
                EnsureProceduralSkyMaterial();
                string scene = EnsureScene();
                if (string.IsNullOrEmpty(scene) || !File.Exists(scene))
                {
                    Debug.LogError("[TL365] No scene to build at " + ScenePath + " - aborting before the player build.");
                    if (Application.isBatchMode) EditorApplication.Exit(1);
                    return;
                }
                string location = LocationFor(target, outputPath);

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { scene },
                    locationPathName = location,
                    target = target,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;
                WriteReport(outputPath, target, summary);

                if (summary.result == BuildResult.Succeeded && summary.totalErrors == 0)
                {
                    File.WriteAllText(Path.Combine(outputPath, "BUILD_OK.txt"),
                        "target=" + target + Environment.NewLine +
                        "unity=" + Application.unityVersion + Environment.NewLine +
                        "utc=" + DateTime.UtcNow.ToString("o") + Environment.NewLine);
                    Debug.Log("[TL365] BUILD SUCCEEDED target=" + target +
                              " size=" + summary.totalSize + " errors=" + summary.totalErrors +
                              " warnings=" + summary.totalWarnings);
                    exitCode = 0;
                }
                else
                {
                    Debug.LogError("[TL365] BUILD FAILED target=" + target +
                                   " result=" + summary.result +
                                   " errors=" + summary.totalErrors +
                                   " - the project did not compile or the player was not produced.");
                }
            }
            catch (Exception exception)
            {
                Debug.LogError("[TL365] BUILD THREW: " + exception);
            }

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(exitCode);
            }
        }

        static string LocationFor(BuildTarget target, string outputPath)
        {
            switch (target)
            {
                case BuildTarget.WebGL:
                    return outputPath;
                case BuildTarget.StandaloneWindows64:
                    return Path.Combine(outputPath, "TheLast365Days.exe");
                case BuildTarget.Android:
                    return Path.Combine(outputPath, "TheLast365Days.apk");
                default:
                    return Path.Combine(outputPath, "TheLast365Days");
            }
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "The Last 365 Days";
            PlayerSettings.productName = "The Last 365 Days";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.runInBackground = true;
            // Linear, not Gamma. In Gamma space lighting is computed on gamma values, so
            // bright light clips and shadow crushes and the whole picture reads as flat
            // mud no matter how the lights are tuned. Every daylight look depends on this.
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
        }

        /// <summary>
        /// Writes the project settings and generated assets a plain CLI build relies on
        /// (the CLI build does not run Build, so colour space and the sky material have to
        /// exist in the project itself). Run once per change with -executeMethod.
        /// </summary>
        public static void GenerateAssets()
        {
            ConfigurePlayer();
            EnsureProceduralSkyMaterial();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TL365] GenerateAssets done. colorSpace=" + PlayerSettings.colorSpace +
                      " scene=" + StreetScenePath);
        }

        /// <summary>
        /// Built-in shaders are stripped from player builds unless something inside the
        /// build references them, and Shader.Find("Skybox/Procedural") at runtime finds
        /// nothing in a player. A material asset under Resources is a reference the build
        /// keeps, so the sky survives. Generated once, then it is just another asset.
        /// </summary>
        static void EnsureProceduralSkyMaterial()
        {
            const string directory = "Assets/Resources/Sky";
            const string path = directory + "/ProceduralSky.mat";
            if (File.Exists(path)) return;
            Shader shader = Shader.Find("Skybox/Procedural");
            if (shader == null)
            {
                Debug.LogWarning("[TL365] Skybox/Procedural not found; the game falls back to gradient ambient.");
                return;
            }
            if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
            Material sky = new Material(shader);
            sky.name = "ProceduralSky";
            AssetDatabase.CreateAsset(sky, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TL365] Generated " + path + " so the procedural sky is in the build.");
        }

        static string EnsureScene()
        {
            if (File.Exists(StreetScenePath))
            {
                RegisterFirst(StreetScenePath);
                Debug.Log("[TL365] Building the street scene: " + StreetScenePath);
                return StreetScenePath;
            }
            return EnsureSmokeScene();
        }

        static void RegisterFirst(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(e => e.path == path);
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static string EnsureSmokeScene()
        {
            string directory = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                TheLast365Days.Boot.BootScene.Build();
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
                Debug.Log("[TL365] Generated " + ScenePath + " from code.");
            }

            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool present = false;
            foreach (EditorBuildSettingsScene entry in scenes)
            {
                if (entry.path == ScenePath)
                {
                    present = true;
                    break;
                }
            }
            if (!present)
            {
                scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            return ScenePath;
        }

        static void WriteReport(string outputPath, BuildTarget target, BuildSummary summary)
        {
            var data = new BuildReportData
            {
                target = target.ToString(),
                result = summary.result.ToString(),
                totalErrors = (ulong)summary.totalErrors,
                totalWarnings = (ulong)summary.totalWarnings,
                totalSize = (ulong)summary.totalSize,
                durationSeconds = summary.totalTime.TotalSeconds,
                unityVersion = Application.unityVersion,
                outputPath = outputPath,
                finishedAtUtc = DateTime.UtcNow.ToString("o")
            };
            File.WriteAllText(Path.Combine(outputPath, "build-report.json"), JsonUtility.ToJson(data, true));
        }

        static string CommandLineValue(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name) return args[i + 1];
            }
            return null;
        }

        [Serializable]
        public class BuildReportData
        {
            public string target;
            public string result;
            public ulong totalErrors;
            public ulong totalWarnings;
            public ulong totalSize;
            public double durationSeconds;
            public string unityVersion;
            public string outputPath;
            public string finishedAtUtc;
        }
    }
}
