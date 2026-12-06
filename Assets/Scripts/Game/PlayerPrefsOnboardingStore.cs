using Game.Gameplay;
using Game.Gameplay.Onboarding;
using UnityEngine;

/// <summary>用本机存档保存引导完成与跳过状态。</summary>
public sealed class PlayerPrefsOnboardingStore : IOnboardingStore
{
    private const string Prefix = "jian.onboarding."; // 引导专用存档前缀

    // ----------------------------------------------------
    // @doc
    //      读取本机一次性引导键。
    // @end
    // ----------------------------------------------------
    public bool IsSeen(string key) => PlayerPrefs.GetInt(Prefix + key, 0) != 0;

    // ----------------------------------------------------
    // @doc
    //      写入并保存指定的引导键。
    // @end
    // ----------------------------------------------------
    public void MarkSeen(string key)
    {
        PlayerPrefs.SetInt(Prefix + key, 1);
        PlayerPrefs.Save();
    }

    // ----------------------------------------------------
    // @doc
    //      清除引导和旧初阵步数，保留游戏进度。
    // @end
    // ----------------------------------------------------
    public void ResetAll()
    {
        foreach (var step in OnboardingCatalog.All)
        {
            PlayerPrefs.DeleteKey(Prefix + step.OnceKey);
        }

        PlayerPrefs.DeleteKey(Prefix + OnboardingCatalog.SkipKey);
        PlayerPrefs.DeleteKey(LevelProgressStore.TutorialKey);
        PlayerPrefs.Save();
    }
}
