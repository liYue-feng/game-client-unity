using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Game.Editor.Build
{
    public static class DeferredBundleBuild
    {
        public static string Build(BuildTarget target)
        {
            if (target != EditorUserBuildSettings.activeBuildTarget)
                throw new BuildFailedException("Switch to the target platform before building deferred assets.");
            var output = Path.GetFullPath(Path.Combine("Library", "InkBundles", target.ToString(), DeferredGameAssets.BundleFolder));
            Directory.CreateDirectory(output);

            var entries = AssetDatabase.GetAllAssetPaths()
                .Where(path => path.StartsWith(DeferredGameAssets.AssetRoot, StringComparison.Ordinal))
                .Where(path => path.EndsWith(".png", StringComparison.Ordinal) || path.EndsWith(".wav", StringComparison.Ordinal)
                    || path.EndsWith(".prefab", StringComparison.Ordinal))
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => (path, key: path.Substring(DeferredGameAssets.AssetRoot.Length, path.Length - DeferredGameAssets.AssetRoot.Length - Path.GetExtension(path).Length)))
                .ToArray();
            if (entries.Length == 0) throw new BuildFailedException("Missing deferred assets.");
            var definitions = entries.GroupBy(entry => DeferredGameAssets.GroupFor(entry.key)).Select(group => new AssetBundleBuild
            {
                assetBundleName = group.Key ?? throw new BuildFailedException("Missing bundle mapping: " + group.First().path),
                assetNames = group.Select(entry => entry.path).ToArray(),
                addressableNames = group.Select(entry => entry.key.ToLowerInvariant()).ToArray(),
            }).ToArray();
            var manifest = BuildPipeline.BuildAssetBundles(output, definitions, BuildAssetBundleOptions.ChunkBasedCompression, target);
            if (manifest == null) throw new BuildFailedException("Deferred asset bundle build failed.");
            var expectedBundles = new System.Collections.Generic.HashSet<string>(
                definitions.Select(group => group.assetBundleName), StringComparer.Ordinal);
            foreach (var file in Directory.EnumerateFiles(output))
            {
                var name = Path.GetFileName(file);
                if (name == DeferredGameAssets.BundleFolder || name == DeferredGameAssets.BundleFolder + ".manifest"
                    || name == "cdn.txt") continue;
                var baseName = name.EndsWith(".manifest", StringComparison.Ordinal)
                    ? name.Substring(0, name.Length - ".manifest".Length) : name;
                if (!expectedBundles.Contains(baseName)) File.Delete(file);
            }
            foreach (var group in definitions)
            {
                if (manifest.GetAllDependencies(group.assetBundleName).Length != 0)
                    throw new BuildFailedException("Unexpected bundle dependency: " + group.assetBundleName);
                var path = Path.Combine(output, group.assetBundleName);
                Debug.Log($"[DeferredBundleBuild] {group.assetBundleName}: {new FileInfo(path).Length} bytes");
            }
            // Avoid 404s in offline builds. Deployments can replace this with an HTTPS root.
            var config = Path.Combine(output, "cdn.txt");
            File.WriteAllText(config, string.Empty);
            return output;
        }
    }

    public sealed class StageDeferredBundles : BuildPlayerProcessor
    {
        internal static string PreparedDirectory;

        [InitializeOnLoadMethod]
        private static void RegisterEditorBuild()
        {
            BuildPlayerWindow.RegisterBuildPlayerHandler(options =>
            {
                try
                {
                    if (options.target != EditorUserBuildSettings.activeBuildTarget
                        && !EditorUserBuildSettings.SwitchActiveBuildTarget(
                            BuildPipeline.GetBuildTargetGroup(options.target), options.target))
                        throw new BuildFailedException("Could not switch platform for deferred bundle generation.");
                    PreparedDirectory = DeferredBundleBuild.Build(options.target);
                    BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);
                }
                finally { PreparedDirectory = null; }
            });
        }

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            // AssetBundle generation must not be nested inside BuildPlayer (Unity 2022 native crash).
            if (string.IsNullOrEmpty(PreparedDirectory))
                throw new BuildFailedException("Prepare deferred bundles before BuildPlayer, or use the Build Settings window.");
            foreach (var file in Directory.EnumerateFiles(PreparedDirectory))
            {
                var name = Path.GetFileName(file);
                if (name.EndsWith(".manifest", StringComparison.Ordinal) || name == DeferredGameAssets.BundleFolder
                    || (!File.Exists(file + ".manifest") && name != "cdn.txt")) continue;
                context.AddAdditionalPathToStreamingAssets(file, DeferredGameAssets.BundleFolder + "/" + name);
            }
        }
    }
}
