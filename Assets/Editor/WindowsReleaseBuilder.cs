using System;
using System.IO;
using System.Linq;
using Game.Core;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Windows 64 位正式独立包批处理构建入口。
/// 命令行示例：
/// Unity.exe -batchmode -quit -projectPath &lt;repo&gt; -executeMethod WindowsReleaseBuilder.BuildWin64 -buildOutput F:\builds\jian-win64
/// </summary>
public static class WindowsReleaseBuilder
{
    private const string RuntimeSettingsAssetPath = "Assets/Resources/GameRuntimeSettings.asset";
    private const string GraphicsSettingsAssetPath = "ProjectSettings/GraphicsSettings.asset";
    private const string ExecutableName = "JianGame.exe";

    private static readonly string[] RequiredAlwaysIncludedShaders =
    {
        "UI/Default",
        "UI/DefaultETC1",
        "UI/Default Font",
        "Sprites/Default",
        "Sprites/Mask",
        "Particles/Standard Unlit",
        "Legacy Shaders/Particles/Alpha Blended",
        "Legacy Shaders/Diffuse"
    };

    public static void EnsureAlwaysIncludedShaders()
    {
        var graphicsSettings = AssetDatabase.LoadAssetAtPath<GraphicsSettings>(GraphicsSettingsAssetPath);
        if (graphicsSettings == null)
        {
            throw new InvalidOperationException($"找不到图形配置资产：{GraphicsSettingsAssetPath}");
        }

        var so = new SerializedObject(graphicsSettings);
        var prop = so.FindProperty("m_AlwaysIncludedShaders");
        if (prop == null || !prop.isArray)
        {
            throw new InvalidOperationException("GraphicsSettings 缺少 m_AlwaysIncludedShaders 字段。");
        }

        var changed = false;
        foreach (var shaderName in RequiredAlwaysIncludedShaders)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[WindowsReleaseBuilder] 未找到内置着色器：{shaderName}");
                continue;
            }

            var exists = false;
            for (var i = 0; i < prop.arraySize; i++)
            {
                if (prop.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                {
                    exists = true;
                    break;
                }
            }

            if (!exists)
            {
                var idx = prop.arraySize;
                prop.InsertArrayElementAtIndex(idx);
                prop.GetArrayElementAtIndex(idx).objectReferenceValue = shader;
                changed = true;
                Debug.Log($"[WindowsReleaseBuilder] 已将必需着色器加入 AlwaysIncludedShaders：{shaderName}");
            }
        }

        if (changed)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }

    [MenuItem("Build/Build Windows x64 Release")]
    public static void BuildWin64()
    {
        EnsureAlwaysIncludedShaders();
        var outputDir = ResolveOutputDirectory();
        Directory.CreateDirectory(outputDir);
        var executablePath = Path.Combine(outputDir, ExecutableName);

        var scenes = EditorBuildSettings.scenes
            .Where(s => s != null && s.enabled && !string.IsNullOrEmpty(s.path))
            .Select(s => s.path)
            .ToArray();
        if (scenes.Length == 0)
        {
            scenes = new[]
            {
                "Assets/Scenes/MenuScene.unity",
                "Assets/Scenes/BattleScene.unity"
            };
        }

        var settingsFullPath = Path.GetFullPath(RuntimeSettingsAssetPath);
        byte[] originalSettingsBytes = File.Exists(settingsFullPath) ? File.ReadAllBytes(settingsFullPath) : null;

        var prevWidth = PlayerSettings.defaultScreenWidth;
        var prevHeight = PlayerSettings.defaultScreenHeight;
        var prevFullscreenMode = PlayerSettings.fullScreenMode;
        var prevNativeRes = PlayerSettings.defaultIsNativeResolution;
        var prevResizable = PlayerSettings.resizableWindow;

        try
        {
            ConfigureStandaloneOfflineMenuStartup();
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.resizableWindow = true;

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = executablePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            Debug.Log($"[WindowsReleaseBuilder] 开始构建 Windows x64 正式包：{executablePath}");
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[WindowsReleaseBuilder] 构建结果={summary.result}，总大小={summary.totalSize} 字节，错误数={summary.totalErrors}，警告数={summary.totalWarnings}，耗时={summary.totalTime}");

            if (summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Windows x64 正式包构建失败：{summary.result}（错误数：{summary.totalErrors}）");
            }
        }
        finally
        {
            PlayerSettings.defaultScreenWidth = prevWidth;
            PlayerSettings.defaultScreenHeight = prevHeight;
            PlayerSettings.fullScreenMode = prevFullscreenMode;
            PlayerSettings.defaultIsNativeResolution = prevNativeRes;
            PlayerSettings.resizableWindow = prevResizable;

            if (originalSettingsBytes != null)
            {
                File.WriteAllBytes(settingsFullPath, originalSettingsBytes);
                AssetDatabase.ImportAsset(RuntimeSettingsAssetPath, ImportAssetOptions.ForceUpdate);
            }
        }
    }

    private static void ConfigureStandaloneOfflineMenuStartup()
    {
        var settings = AssetDatabase.LoadAssetAtPath<GameRuntimeSettings>(RuntimeSettingsAssetPath);
        if (settings == null)
        {
            throw new InvalidOperationException($"找不到运行时配置资产：{RuntimeSettingsAssetPath}");
        }

        var so = new SerializedObject(settings);
        so.FindProperty("_runtimeMode").enumValueIndex = (int)RuntimeMode.Offline;
        so.FindProperty("_offlineStartupSceneName").stringValue = "MenuScene";
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
    }

    private static string ResolveOutputDirectory()
    {
        var args = Environment.GetCommandLineArgs();
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "-buildOutput", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(args[i + 1]))
            {
                return Path.GetFullPath(args[i + 1]);
            }
        }

        return Path.GetFullPath(Path.Combine("Builds", "jian-win64"));
    }
}
