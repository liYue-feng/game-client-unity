using Game.Managers;
using Game.Network;
using UnityEngine;

/// <summary>
/// 流派解锁与上次使用记录。刃默认解锁。
/// 在线且已登录时解锁走 UnlockStyle，上次流派写入存档；否则记在本机 PlayerPrefs。
/// </summary>
public static class StyleUnlockStore
{
    public const string UnlockedKey = "style_unlocked_ids";
    public const string LastStyleKey = "style_last_id";
    public const string GoldKey = "style_offline_gold";
    public const int UnlockGoldCost = 100;

    public static bool IsUnlocked(CombatStyleID style)
    {
        if (style == CombatStyleID.Blade)
        {
            return true;
        }

        int id = (int)style;
        var archive = OnlineArchive();
        if (archive != null)
        {
            return archive.UnlockedStyles.Contains(id);
        }

        return ListContains(PlayerPrefs.GetString(UnlockedKey, string.Empty), id);
    }

    public static CombatStyleID ResolveStartStyle()
    {
        int id = PlayerPrefs.GetInt(LastStyleKey, (int)CombatStyleID.Blade);
        var archive = OnlineArchive();
        if (archive != null && archive.LastStyleId > 0)
        {
            id = archive.LastStyleId;
        }

        var style = (CombatStyleID)id;
        if (!System.Enum.IsDefined(typeof(CombatStyleID), style) || !IsUnlocked(style))
        {
            return CombatStyleID.Blade;
        }

        return style;
    }

    public static void Remember(CombatStyleID style)
    {
        PlayerPrefs.SetInt(LastStyleKey, (int)style);
        PlayerPrefs.Save();
        if (OnlineProgressSyncBridge.Instance != null) return;

        var archiveManager = ArchiveManager.ExistingInstance;
        var archive = OnlineArchive();
        if (archiveManager == null || archive == null)
        {
            return;
        }

        archive.LastStyleId = (int)style;
        archiveManager.SaveArchive(archive);
    }

    public static void SetOfflineGold(int gold)
    {
        PlayerPrefs.SetInt(GoldKey, Mathf.Max(0, gold));
        PlayerPrefs.Save();
    }

    public static int OfflineGold => PlayerPrefs.GetInt(GoldKey, 0);

    /// <summary>离线扣金币解锁。在线只发 UnlockStyle，等服务器存档回来再生效。</summary>
    public static bool TryUnlock(CombatStyleID style, out string reason)
    {
        if (style == CombatStyleID.Blade || IsUnlocked(style))
        {
            reason = "已解锁";
            return true;
        }

        if (NetworkClient.Instance.IsLoggedIn)
        {
            CombatManager.Instance.RequestUnlockStyle((int)style);
            reason = "已向服务器请求解锁";
            return false;
        }

        if (OfflineGold < UnlockGoldCost)
        {
            reason = "金币不足";
            return false;
        }

        PlayerPrefs.SetInt(GoldKey, OfflineGold - UnlockGoldCost);
        string raw = PlayerPrefs.GetString(UnlockedKey, string.Empty);
        raw = string.IsNullOrEmpty(raw) ? ((int)style).ToString() : raw + "," + (int)style;
        PlayerPrefs.SetString(UnlockedKey, raw);
        PlayerPrefs.Save();
        StyleManager.ExistingInstance?.NotifyStyleUnlocked();
        OnboardingHost.ExistingInstance?.NotifyStyleNewlyUnlocked(style);
        reason = "已解锁";
        return true;
    }

    static Game.Protocol.PlayerArchive OnlineArchive()
    {
        var session = Game.Online.OnlineSessionHost.Instance;
        if (session?.IsOnlineReady == true) return session.Archive;
        if (!NetworkClient.Instance.IsLoggedIn)
        {
            return null;
        }

        return ArchiveManager.ExistingInstance != null
            ? ArchiveManager.ExistingInstance.CurrentArchive
            : null;
    }

    static bool ListContains(string raw, int id)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return false;
        }

        var parts = raw.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            if (int.TryParse(parts[i], out int value) && value == id)
            {
                return true;
            }
        }

        return false;
    }
}
