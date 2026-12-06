using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Stable logical asset addresses shared by the bundle builder and runtime.</summary>
public static class DeferredGameAssets
{
    public const string AssetRoot = "Assets/DeferredAssets/";
    public const string BundleFolder = "ink-content-v1";
    public const string ChapterOneMap = "chapter-one-map";
    public const string ChapterTwoMap = "chapter-two-map";
    public const string UiBackdrop = "ui-backdrop";
    public const string MenuMusic = "menu-music";
    public const string BattleMusic = "battle-music";
    public const string BattleSfx = "battle-sfx";
    public const string BattleUi = "battle-ui";
    private static readonly Dictionary<string, AssetBundle> Bundles = new Dictionary<string, AssetBundle>();
    private static readonly HashSet<string> Loading = new HashSet<string>();
    private static readonly Dictionary<string, string[]> BundleAddresses = new Dictionary<string, string[]>();
    private static string _remoteRoot;
#if UNITY_EDITOR
    internal static Func<string, bool> EditorReadyOverride;
    internal static Func<string, IEnumerator> EditorEnsureOverride;
#endif

    public static string GroupFor(string key)
    {
        if (key == "Sounds/bgm_menu") return MenuMusic;
        if (key.StartsWith("VFX/", StringComparison.Ordinal)) return "battle-vfx";
        if (key.StartsWith("Sounds/bgm_", StringComparison.Ordinal)) return BattleMusic;
        if (key.StartsWith("Sounds/", StringComparison.Ordinal)
            && key != "Sounds/ui_tap" && key != "Sounds/ui_confirm"
            && key != "Sounds/ui_cancel" && key != "Sounds/coin_pickup") return BattleSfx;
        if (key == "UIKit/backgrounds/bg1-far") return UiBackdrop;
        if (key == "UIKit/plates/plate-levels" || key == "UIKit/maps/map1"
            || key.StartsWith("UIKit/maps/vignettes/vig1-", StringComparison.Ordinal)) return ChapterOneMap;
        if (key.StartsWith("UIKit/backgrounds/bg2-", StringComparison.Ordinal) || key == "UIKit/maps/map2"
            || key == "UIKit/panels/scroll-h"
            || key.StartsWith("UIKit/maps/vignettes/vig2-", StringComparison.Ordinal)) return ChapterTwoMap;
        if (key.StartsWith("UIKit/hud/", StringComparison.Ordinal) && key != "UIKit/hud/hero-standing"
            || key == "UIKit/panels/panel-torn"
            || key == "UIKit/plates/plate-victory" || key == "UIKit/plates/plate-defeat") return BattleUi;
        if (key == "BattlePlates/plate-hud-ch2-final") return "battle-plate-two";
        if (key.StartsWith("BattlePlates/", StringComparison.Ordinal)) return "battle-plate-one";
        if (!key.StartsWith("BattleAnimation/", StringComparison.Ordinal)) return null;
        var parts = key.Split('/');
        return parts.Length >= 4 && parts[1] == "Enemies" ? "animation-" + parts[2].ToLowerInvariant() : "animation-player";
    }

    public static IEnumerable<string> BattleGroups(int chapter)
    {
        yield return "battle-vfx";
        yield return BattleUi;
        yield return BattleMusic;
        yield return BattleSfx;
        yield return "battle-plate-one";
        yield return "animation-player";
        // Both chapters use the archer and grunt in their campaign waves.
        yield return "animation-grunt";
        yield return "animation-archer";
        if (chapter == 2)
        {
            yield return "battle-plate-two";
            yield return "animation-paper";
            yield return "animation-monk";
            yield return "animation-bell";
        }
        else
        {
            yield return "animation-elite";
            yield return "animation-boss";
        }
    }

    public static bool IsReady(string group)
    {
#if UNITY_EDITOR
        return EditorReadyOverride == null || EditorReadyOverride(group);
#else
        return Bundles.ContainsKey(group);
#endif
    }

    public static T Load<T>(string key) where T : UnityEngine.Object
    {
        string group = GroupFor(key);
        if (group == null) return Resources.Load<T>(key);
#if UNITY_EDITOR
        if (EditorReadyOverride != null && !EditorReadyOverride(group)) return null;
        var extension = typeof(T) == typeof(AudioClip) ? ".wav" : typeof(T) == typeof(GameObject) ? ".prefab" : ".png";
        return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(AssetRoot + key + extension);
#else
        return Bundles.TryGetValue(group, out var bundle) ? bundle.LoadAsset<T>(key.ToLowerInvariant()) : null;
#endif
    }

    public static Sprite[] LoadFrames(string key)
    {
        string group = GroupFor(key);
        if (group == null) return Resources.LoadAll<Sprite>(key);
#if UNITY_EDITOR
        var path = AssetRoot + key;
        if (File.Exists(path + ".png"))
            return UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path + ".png").OfType<Sprite>().ToArray();
        if (!Directory.Exists(path)) return Array.Empty<Sprite>();
        return Directory.EnumerateFiles(path, "*.png", SearchOption.TopDirectoryOnly)
            .Select(file => UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(file.Replace('\\', '/')))
            .Where(sprite => sprite != null).ToArray();
#else
        if (!Bundles.TryGetValue(group, out var bundle)) return Array.Empty<Sprite>();
        var prefix = key.ToLowerInvariant() + "/";
        var frames = BundleAddresses[group].Where(address => address.StartsWith(prefix, StringComparison.Ordinal))
            .Select(address => bundle.LoadAsset<Sprite>(address)).Where(sprite => sprite != null).ToArray();
        return frames.Length != 0 ? frames : bundle.LoadAssetWithSubAssets<Sprite>(key.ToLowerInvariant());
#endif
    }

    public static IEnumerator EnsureAll(MonoBehaviour host, IEnumerable<string> groups)
    {
        var requests = groups.Where(group => !IsReady(group)).Select(group => host.StartCoroutine(Ensure(group))).ToArray();
        foreach (var request in requests)
            if (request != null) yield return request;
    }

    // All starts are owned by the caller's coroutine; concurrent requests for the
    // same bundle share the result, and failed requests never poison retries.
    public static IEnumerator Ensure(string group)
    {
#if !UNITY_EDITOR
        if (IsReady(group)) yield break;
        if (!Loading.Add(group))
        {
            while (Loading.Contains(group)) yield return null;
            yield break;
        }
        try
        {
            var localRoot = Application.streamingAssetsPath.TrimEnd('/') + "/" + BundleFolder;
            if (_remoteRoot == null)
            {
                // Optional deployment file beside the offline bundles; no URL is shipped by default.
                using (var config = UnityWebRequest.Get(ToUrl(localRoot + "/cdn.txt")))
                {
                    config.timeout = 5;
                    yield return config.SendWebRequest();
                    var text = config.result == UnityWebRequest.Result.Success ? config.downloadHandler.text.Trim() : string.Empty;
                    _remoteRoot = Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
                        ? text.TrimEnd('/') : string.Empty;
                }
            }
            if (_remoteRoot.Length != 0) yield return Download(group, _remoteRoot);
            if (!IsReady(group)) yield return Download(group, localRoot);
        }
        finally { Loading.Remove(group); }
#else
        if (EditorEnsureOverride != null) yield return EditorEnsureOverride(group);
        yield break;
#endif
    }

    private static string ToUrl(string path) => path.Contains("://") ? path : new Uri(Path.GetFullPath(path)).AbsoluteUri;

    private static IEnumerator Download(string group, string root)
    {
        using (var request = UnityWebRequestAssetBundle.GetAssetBundle(ToUrl(root + "/" + group)))
        {
            request.timeout = 20;
            yield return request.SendWebRequest();
            if (request.result == UnityWebRequest.Result.Success)
            {
                var bundle = DownloadHandlerAssetBundle.GetContent(request);
                if (bundle != null)
                {
                    Bundles[group] = bundle;
                    BundleAddresses[group] = bundle.GetAllAssetNames();
                    yield break;
                }
            }
            Debug.LogWarning($"[DeferredAssets] {group}: {request.error ?? "invalid bundle"}");
        }
    }
}
