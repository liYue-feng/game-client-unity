using System;
using System.Collections.Generic;
using Game.Core;
using Game.Online;
using Game.Protocol;
using UnityEngine;

/// <summary>
/// 短关卡与流派上下文桥接（供后续短关卡制直接注入当前关卡号与流派 ID）。
/// 未显式配置时自动尝试读取场景内的 DungeonManager / StyleManager，否则安全回退为 (1, 1)。
/// </summary>
public static class BattleStageContext
{
    private static int _overrideDungeonLevel;
    private static int _overrideStyleId;

    public static void SetCurrentDungeonLevel(int dungeonLevel)
    {
        _overrideDungeonLevel = dungeonLevel > 0 ? dungeonLevel : 0;
    }

    public static void SetCurrentStyleId(int styleId)
    {
        _overrideStyleId = styleId > 0 ? styleId : 0;
    }

    public static void ClearOverrides()
    {
        _overrideDungeonLevel = 0;
        _overrideStyleId = 0;
    }

    public static BattleSettlementContext ResolveCurrent()
    {
        int dungeonLevel = _overrideDungeonLevel;
        if (dungeonLevel <= 0)
        {
            var dungeonManager = UnityEngine.Object.FindObjectOfType<DungeonManager>();
            if (dungeonManager != null && dungeonManager.DungeonLevel > 0)
            {
                dungeonLevel = dungeonManager.DungeonLevel;
            }
        }

        if (dungeonLevel <= 0)
        {
            dungeonLevel = 1;
        }

        int styleId = _overrideStyleId;
        if (styleId <= 0 && StyleManager.CurrentInstance != null)
        {
            styleId = (int)StyleManager.CurrentInstance.CurrentStyleID;
        }

        if (styleId <= 0 && OnlineSessionHost.Instance != null && OnlineSessionHost.Instance.Progress.LastStyleId > 0)
        {
            styleId = OnlineSessionHost.Instance.Progress.LastStyleId;
        }

        if (styleId <= 0)
        {
            styleId = OnlineProgressMerger.DefaultStyleId;
        }

        return new BattleSettlementContext(dungeonLevel, styleId);
    }
}

/// <summary>
/// 在线存档与局外成长同步桥接器：
/// - 在线模式就绪/重载存档时：将服务器 PlayerProgressState 中的 talent_points、unlocked_styles、last_style_id
///   通过 OnlineProgressMerger 同步到 TalentManager / StyleManager（含首次本机迁移合并）；
/// - 在线模式本地修改天赋点或解锁/切换流派时：写回服务器 PlayerArchive 的客户端可写字段，保留服务端权威字段；
/// - 战斗结算保存前：通过 ClientArchiveMerger 将最新客户端字段合入服务器返回的 Archive，避免并发写覆盖；
/// - 离线模式：保持 TalentManager / StyleManager 使用本机 PlayerPrefs。
/// </summary>
public sealed class OnlineProgressSyncBridge : MonoBehaviour, IGameService, IBattleSettlementContextProvider
{
    public const string MigrationPrefKeyPrefix = "online_progress_migrated_v1_";

    private static OnlineProgressSyncBridge _instance;
    public static OnlineProgressSyncBridge Instance => _instance;

    private OnlineSessionHost _onlineSession;
    private TalentManager _boundTalentManager;
    private StyleManager _boundStyleManager;
    private bool _initialized;
    private bool _isApplyingServerSync;

    public string ServiceName => nameof(OnlineProgressSyncBridge);

    internal static OnlineProgressSyncBridge Install(Transform parent, OnlineSessionHost onlineSession)
    {
        if (_instance != null)
        {
            return _instance;
        }

        var go = new GameObject("[OnlineProgressSyncBridge]");
        go.transform.SetParent(parent, false);
        var bridge = go.AddComponent<OnlineProgressSyncBridge>();
        bridge._onlineSession = onlineSession;
        return bridge;
    }

    internal static void ResetStaticState()
    {
        _instance = null;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
    }

    public void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        if (_onlineSession == null)
        {
            _onlineSession = OnlineSessionHost.Instance;
        }

        if (_onlineSession != null)
        {
            AchievementManager.ExistingInstance?.SetOnlineMode(true);
            _onlineSession.StateChanged += HandleOnlineStateChanged;
            _onlineSession.ArchiveReloaded += HandleArchiveReloaded;
            _onlineSession.BattleArchiveApplied += SyncFromOnlineSession;
            _onlineSession.ConfigureSettlementContextProvider(this);
            _onlineSession.ConfigureClientArchiveMerger(PrepareSettlementArchive);
            if (_onlineSession.State == OnlineSessionState.Ready)
            {
                SyncFromOnlineSession();
            }
        }

        BindTalentAndStyleEvents();
    }

    public void Shutdown()
    {
        if (!_initialized)
        {
            return;
        }

        _initialized = false;
        if (_onlineSession != null)
        {
            _onlineSession.StateChanged -= HandleOnlineStateChanged;
            _onlineSession.ArchiveReloaded -= HandleArchiveReloaded;
            _onlineSession.BattleArchiveApplied -= SyncFromOnlineSession;
            _onlineSession.ConfigureClientArchiveMerger(null);
            _onlineSession.ConfigureSettlementContextProvider(null);
            _onlineSession = null;
        }

        UnbindTalentAndStyleEvents();
        if (TalentManager.HasInstance)
        {
            TalentManager.CurrentInstance.SetOfflineMode();
        }
        AchievementManager.ExistingInstance?.SetOnlineMode(false);
    }

    private void OnDestroy()
    {
        Shutdown();
        if (ReferenceEquals(_instance, this))
        {
            _instance = null;
        }
    }

    public BattleSettlementContext GetCurrentContext()
    {
        return BattleStageContext.ResolveCurrent();
    }

    /// <summary>确保事件已绑定到当前运行期创建的 TalentManager / StyleManager</summary>
    public void EnsureLocalManagersBound()
    {
        BindTalentAndStyleEvents();
    }

    /// <summary>将服务器存档同步到 TalentManager 与 StyleManager（含首次迁移合并）</summary>
    public void SyncFromOnlineSession()
    {
        if (_onlineSession == null || _onlineSession.State != OnlineSessionState.Ready)
        {
            return;
        }

        var talentManager = TalentManager.Instance;
        var styleManager = StyleManager.Instance;
        BindTalentAndStyleEvents();

        string migrationKey = BuildMigrationPrefKey(_onlineSession.Nickname);
        bool hasMigrated = PlayerPrefs.GetInt(migrationKey, 0) == 1;

        var previousUnlockedStyles = new HashSet<int>(styleManager.UnlockedStyleIds);

        var localSnapshot = new LocalProgressSnapshot(
            availableTalentPoints: talentManager.AvailablePoints,
            spentTalentPoints: talentManager.TotalSpentPoints,
            unlockedStyles: styleManager.UnlockedStyleIds,
            lastStyleId: (int)styleManager.CurrentStyleID,
            hasMigrated: hasMigrated);

        var mergeResult = OnlineProgressMerger.Merge(_onlineSession.Progress, localSnapshot);

        _isApplyingServerSync = true;
        try
        {
            talentManager.ApplySyncedAvailablePoints(mergeResult.MergedTalentPoints, onlineAuthoritative: true);
            styleManager.ApplySyncedStyles(mergeResult.MergedUnlockedStyles, mergeResult.MergedLastStyleId);
            AchievementManager.ExistingInstance?.ApplyServerAwards(_onlineSession.Progress.UnlockedAchievements);
        }
        finally
        {
            _isApplyingServerSync = false;
        }

        if (mergeResult.ShouldMarkMigrated)
        {
            PlayerPrefs.SetInt(migrationKey, 1);
            PlayerPrefs.Save();
        }

        if (mergeResult.ShouldSaveToServer)
        {
            PushClientFieldsToServer();
        }

        var onboarding = OnboardingHost.ExistingInstance;
        if (onboarding != null)
        {
            var latestUnlocked = styleManager.UnlockedStyleIds;
            for (int i = 0; i < latestUnlocked.Count; i++)
            {
                int id = latestUnlocked[i];
                if (id != (int)CombatStyleID.Blade && !previousUnlockedStyles.Contains(id) && Enum.IsDefined(typeof(CombatStyleID), id))
                {
                    onboarding.NotifyStyleNewlyUnlocked((CombatStyleID)id);
                }
            }

            onboarding.RefreshMetaProgressFromState();
        }
    }

    private PlayerArchive PrepareSettlementArchive(PlayerArchive serverArchive)
    {
        // 服务端余额已经含本局及成就奖励。旧本地余额会被服务器解释为消费。
        return BuildClientArchiveUpdate(serverArchive, serverArchive.TalentPoints);
    }

    public PlayerArchive MergeClientFieldsIntoArchive(PlayerArchive serverArchive)
    {
        int talentPoints = TalentManager.HasInstance
            ? TalentManager.CurrentInstance.AvailablePoints
            : (serverArchive?.TalentPoints ?? 0);
        return BuildClientArchiveUpdate(serverArchive, talentPoints);
    }

    private static PlayerArchive BuildClientArchiveUpdate(PlayerArchive serverArchive, int talentPoints)
    {
        IReadOnlyList<int> unlockedStyles = StyleManager.CurrentInstance != null
            ? StyleManager.CurrentInstance.UnlockedStyleIds
            : (IReadOnlyList<int>)StyleManager.ReadLocalUnlockedStylesFromPrefs();

        int lastStyleId = StyleManager.CurrentInstance != null
            ? (int)StyleManager.CurrentInstance.CurrentStyleID
            : StyleManager.ReadLocalLastStyleIdFromPrefs();

        return OnlineProgressMerger.BuildClientArchiveUpdate(
            serverArchive,
            talentPoints,
            unlockedStyles,
            lastStyleId);
    }

    private void HandleOnlineStateChanged(OnlineSessionState state)
    {
        if (state == OnlineSessionState.Ready)
        {
            SyncFromOnlineSession();
        }
        else if (state == OnlineSessionState.Stopped || state == OnlineSessionState.Failed)
        {
            if (TalentManager.HasInstance)
            {
                TalentManager.CurrentInstance.SetOfflineMode();
            }
        }
    }

    private void HandleArchiveReloaded()
    {
        SyncFromOnlineSession();
    }

    private void HandleTalentOnlineSaveRequested(int latestAvailablePoints)
    {
        if (_isApplyingServerSync)
        {
            return;
        }

        PushClientFieldsToServer();
    }

    private void HandleStyleProgressChanged(IReadOnlyList<int> _)
    {
        if (_isApplyingServerSync)
        {
            return;
        }

        PushClientFieldsToServer();
    }

    private void HandleStyleSwitched(CombatStyleID _)
    {
        if (_isApplyingServerSync)
        {
            return;
        }

        PushClientFieldsToServer();
    }

    private void PushClientFieldsToServer()
    {
        if (_onlineSession == null || !_onlineSession.IsOnlineReady)
        {
            return;
        }

        var updated = MergeClientFieldsIntoArchive(_onlineSession.Archive);
        _onlineSession.SaveArchive(updated);
    }

    private void BindTalentAndStyleEvents()
    {
        if (TalentManager.HasInstance && _boundTalentManager != TalentManager.CurrentInstance)
        {
            if (_boundTalentManager != null)
            {
                _boundTalentManager.OnOnlineSaveRequested -= HandleTalentOnlineSaveRequested;
            }

            _boundTalentManager = TalentManager.CurrentInstance;
            _boundTalentManager.OnOnlineSaveRequested += HandleTalentOnlineSaveRequested;
        }

        if (StyleManager.CurrentInstance != null && _boundStyleManager != StyleManager.CurrentInstance)
        {
            if (_boundStyleManager != null)
            {
                _boundStyleManager.OnUnlockedStylesChanged -= HandleStyleProgressChanged;
                _boundStyleManager.OnStyleChanged -= HandleStyleSwitched;
            }

            _boundStyleManager = StyleManager.CurrentInstance;
            _boundStyleManager.OnUnlockedStylesChanged += HandleStyleProgressChanged;
            _boundStyleManager.OnStyleChanged += HandleStyleSwitched;
        }
    }

    private void UnbindTalentAndStyleEvents()
    {
        if (_boundTalentManager != null)
        {
            _boundTalentManager.OnOnlineSaveRequested -= HandleTalentOnlineSaveRequested;
            _boundTalentManager = null;
        }

        if (_boundStyleManager != null)
        {
            _boundStyleManager.OnUnlockedStylesChanged -= HandleStyleProgressChanged;
            _boundStyleManager.OnStyleChanged -= HandleStyleSwitched;
            _boundStyleManager = null;
        }
    }

    public static string BuildMigrationPrefKey(string nickname)
    {
        string suffix = string.IsNullOrWhiteSpace(nickname) ? "default" : nickname.Trim();
        return MigrationPrefKeyPrefix + suffix;
    }
}
