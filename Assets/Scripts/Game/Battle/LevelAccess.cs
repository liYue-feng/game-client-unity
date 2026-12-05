using Game.Gameplay;
using Game.Online;
using UnityEngine;

/// <summary>
/// 选关和结算用的进度入口。在线时只读服务器存档里的 highest_cleared_dungeon，
/// 离线时读写本机记录。不改 Online 的存档字段结构。
/// </summary>
public static class LevelAccess
{
    public static bool UsesOnlineRecord
    {
        get
        {
            var host = OnlineSessionHost.Instance;
            return host != null && host.State == OnlineSessionState.Ready;
        }
    }

    public static int HighestCleared()
    {
        if (!UsesOnlineRecord)
        {
            return LevelProgressStore.OfflineHighestCleared;
        }

        return Mathf.Max(0, OnlineSessionHost.Instance.Progress.HighestClearedDungeon);
    }

    public static void CommitVictory(int level)
    {
        if (UsesOnlineRecord)
        {
            return;
        }

        LevelProgressStore.CommitOfflineVictory(level);
    }

    public static bool HasFollowingLevel(int level)
    {
        if (level < 1)
        {
            level = LevelRunContext.SelectedLevel;
        }

        return LevelCatalog.LoadProduction().Next(level) != null;
    }
}
