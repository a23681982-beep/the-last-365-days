using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace TLD.EditorTools
{
    /// The build, with every setting forced in code immediately before BuildPlayer runs.
    /// Editing ProjectSettings.asset between runs did not take effect in batchmode - the build
    /// log still showed IL2CPP - so the settings are applied here and printed, so the log says
    /// what was actually live rather than what a file claimed.
    ///
    /// Run:
    ///   unity build <project> ... -executeMethod TLD.EditorTools.TLDBuild.Linux
    /// or with a plain editor:
    ///   Unity -batchmode -quit -projectPath <project> -executeMethod TLD.EditorTools.TLDBuild.Linux
    public static class TLDBuild
    {
        const string Scene = "Assets/Scenes/Street.unity";

        public static void Linux()
        {
            Build(BuildTarget.StandaloneLinux64, "/workspace/build-linux/TL365.x86_64");
        }

        public static void Windows()
        {
            Build(BuildTarget.StandaloneWindows64, "/workspace/build-win/TL365.exe");
        }

        static void Build(BuildTarget target, string output)
        {
            // Mono, not IL2CPP: the IL post-processor is what pushed this box past its 2 GB.
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Standalone, ApiCompatibilityLevel.NET_Standard_2_0);
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Standalone, ManagedStrippingLevel.Minimal);
            PlayerSettings.stripEngineCode = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
            PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.OpenGLCore });
            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.allowDebugging = false;
            EditorUserBuildSettings.connectProfiler = false;

            Debug.Log("[TLDBuild] target=" + target +
                      " backend=" + PlayerSettings.GetScriptingBackend(BuildTargetGroup.Standalone) +
                      " api=" + PlayerSettings.GetApiCompatibilityLevel(BuildTargetGroup.Standalone) +
                      " stripping=" + PlayerSettings.GetManagedStrippingLevel(BuildTargetGroup.Standalone) +
                      " apis=" + string.Join(",", PlayerSettings.GetGraphicsAPIs(target)) +
                      " development=" + EditorUserBuildSettings.development);

            BuildPlayerOptions options = new BuildPlayerOptions();
            options.scenes = new[] { Scene };
            options.locationPathName = output;
            options.target = target;
            options.options = BuildOptions.None;

            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[TLDBuild] result " + report.summary.result +
                      " size " + report.summary.totalSize +
                      " errors " + report.summary.totalErrors);
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
