using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Editor.Build
{
    public static class NativeWebGLBuild
    {
        public static void Run()
        {
#if UNITY_WEBGL
            const BuildTarget target = BuildTarget.WebGL;
            if (EditorUserBuildSettings.activeBuildTarget != target)
                throw new BuildFailedException("Start Unity with -buildTarget WebGL.");

            var args = Environment.GetCommandLineArgs();
            int option = Array.IndexOf(args, "-webglOutput");
            if (option < 0 || option + 1 == args.Length || args[option + 1].StartsWith("-", StringComparison.Ordinal))
                throw new BuildFailedException("Pass a fresh output directory with -webglOutput <path>.");
            var output = Path.GetFullPath(args[option + 1]);
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
                throw new BuildFailedException($"Output directory is not empty: {output}");

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0)
                throw new BuildFailedException("No enabled build scenes.");

            var named = NamedBuildTarget.WebGL;
            var backend = PlayerSettings.GetScriptingBackend(named);
            var stripping = PlayerSettings.GetManagedStrippingLevel(named);
            var generation = PlayerSettings.GetIl2CppCodeGeneration(named);
            var stripEngine = PlayerSettings.stripEngineCode;
            var compression = PlayerSettings.WebGL.compressionFormat;
            var fallback = PlayerSettings.WebGL.decompressionFallback;
            var symbols = PlayerSettings.WebGL.debugSymbolMode;
            var splash = PlayerSettings.SplashScreen.show;
            var optimization = UnityEditor.WebGL.UserBuildSettings.codeOptimization;
            try
            {
                PlayerSettings.SetScriptingBackend(named, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetManagedStrippingLevel(named, ManagedStrippingLevel.High);
                PlayerSettings.SetIl2CppCodeGeneration(named, Il2CppCodeGeneration.OptimizeSize);
                PlayerSettings.stripEngineCode = true;
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                PlayerSettings.WebGL.decompressionFallback = false;
                PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
                PlayerSettings.SplashScreen.show = false;
                UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO;

                StageDeferredBundles.PreparedDirectory = DeferredBundleBuild.Build(target);
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    target = target,
                    scenes = scenes,
                    locationPathName = output,
                    options = BuildOptions.DetailedBuildReport | BuildOptions.UncompressedAssetBundle,
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"Native WebGL: {report.summary.result} ({report.summary.totalErrors} errors)");

                foreach (var file in Directory.EnumerateFiles(Path.Combine(output, "Build")))
                    Debug.Log($"[NativeWebGLBuild] {Path.GetFileName(file)}: {new FileInfo(file).Length} bytes");
                Debug.Log($"[NativeWebGLBuild] Succeeded: {output}");
            }
            finally
            {
                StageDeferredBundles.PreparedDirectory = null;
                PlayerSettings.SetScriptingBackend(named, backend);
                PlayerSettings.SetManagedStrippingLevel(named, stripping);
                PlayerSettings.SetIl2CppCodeGeneration(named, generation);
                PlayerSettings.stripEngineCode = stripEngine;
                PlayerSettings.WebGL.compressionFormat = compression;
                PlayerSettings.WebGL.decompressionFallback = fallback;
                PlayerSettings.WebGL.debugSymbolMode = symbols;
                PlayerSettings.SplashScreen.show = splash;
                UnityEditor.WebGL.UserBuildSettings.codeOptimization = optimization;
            }
#else
            throw new BuildFailedException("Start Unity with -buildTarget WebGL and install WebGL Build Support.");
#endif
        }
    }
}
