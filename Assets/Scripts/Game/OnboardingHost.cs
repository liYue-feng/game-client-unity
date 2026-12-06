using System;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Gameplay.Onboarding;
using UnityEngine;

/// <summary>
/// 跨主菜单与战斗场景的新手引导宿主：
/// - 持有一份全局 OnboardingDirector，在创建时注入本机 PlayerPrefs 存档与旧初阵进度；
/// - 汇总暂停/背包/设置/结算等多层遮挡源，仅当最后一层关闭时恢复展示；
/// - 维护局外前台页面栈、活跃精英列表、新解封流派编号与本局脚本自动化标记；
/// - 在局外挂载统一的水墨引导展示层（战斗场景由 TutorialPresenter 承接输入与展示）。
/// </summary>
public sealed class OnboardingHost : MonoBehaviour
{
    public const string HostObjectName = "[OnboardingHost]";

    private sealed class ScreenEntry
    {
        public string Screen;
        public object Owner;
        public bool CanSpendTalent;
    }

    private static OnboardingHost _instance;

    public static OnboardingHost ExistingInstance => _instance;

    public static OnboardingHost Instance
    {
        get
        {
            if (_instance == null)
            {
                var existing = FindObjectOfType<OnboardingHost>();
                if (existing != null)
                {
                    _instance = existing;
                }
                else
                {
                    var go = new GameObject(HostObjectName);
                    if (Application.isPlaying)
                    {
                        DontDestroyOnLoad(go);
                    }
                    _instance = go.AddComponent<OnboardingHost>();
                }
            }

            _instance.EnsureInitialized();
            return _instance;
        }
    }

    private OnboardingDirector _director;
    private PlayerPrefsOnboardingStore _store;
    private readonly HashSet<string> _suspensionSources = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<ScreenEntry> _screenStack = new List<ScreenEntry>();
    private readonly List<EnemyBase> _activeElites = new List<EnemyBase>();

    private bool _initialized;
    private bool _isAutomated;
    private bool _battleHadAutomation;
    private bool _inBattle;
    private bool _wasLowHp;
    private bool _stageSelectMapReady = true;
    private int _viewedChapter;
    private CombatStyleID? _newlyUnlockedStyle;
    private AchievementManager _boundAchievementManager;
    private CombatManager _boundCombatManager;
    private OnboardingOverlayView _metaOverlay;

    public OnboardingOverlayView MetaOverlay => _metaOverlay;

    public OnboardingDirector Director
    {
        get
        {
            EnsureInitialized();
            return _director;
        }
    }

    public bool IsAutomated => _isAutomated;
    public bool BattleHadAutomation => _battleHadAutomation;
    public bool IsAutomatedOrScriptedRun => _isAutomated || _battleHadAutomation;
    public bool InBattle => _inBattle;
    public bool StageSelectMapReady => _stageSelectMapReady;
    public int ViewedChapter => _viewedChapter;
    public CombatStyleID? NewlyUnlockedStyle => _newlyUnlockedStyle;

    public string CurrentMenuScreen =>
        _screenStack.Count > 0 ? _screenStack[_screenStack.Count - 1].Screen : string.Empty;

    public bool HasActiveElites
    {
        get
        {
            PruneDeadElites();
            return _activeElites.Count > 0;
        }
    }

    /// <summary>前台页面、章节、选中天赋或目标控件发生变化时触发，用于重绑指向圈。</summary>
    public event Action TargetContextChanged;

    /// <summary>脚本自动化切回真人时触发，通知战斗场景重查升级弹窗、精英/Boss 与血量。</summary>
    public event Action OnAutomationResumed;

    public static void ResetStaticState()
    {
        if (_instance != null)
        {
            var obj = _instance.gameObject;
            _instance = null;
            if (obj != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(obj);
                }
                else
                {
                    DestroyImmediate(obj);
                }
            }
        }
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        if (Application.isPlaying)
        {
            DontDestroyOnLoad(gameObject);
        }

        EnsureInitialized();
    }

    private void OnDestroy()
    {
        UnbindExternalManagers();
        if (ReferenceEquals(_instance, this))
        {
            _instance = null;
        }
    }

    private void Update()
    {
        BindExternalManagersIfAvailable();
    }

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        _store = new PlayerPrefsOnboardingStore();
        _director = new OnboardingDirector(
            _store,
            automated: _isAutomated,
            legacyTutorialStep: LevelProgressStore.SavedTutorialStep);
        if (_metaOverlay == null)
        {
            _metaOverlay = gameObject.AddComponent<OnboardingOverlayView>();
            _metaOverlay.Configure("OnboardingCanvas", 160, isBattleView: false);
        }
        BindExternalManagersIfAvailable();
    }

    /// <summary>同步设置自动化状态。自动游玩期间禁止展示与写进度，切回真人时触发状态重查。</summary>
    public void SetAutomated(bool automated, bool markBattleRunAutomated = true)
    {
        EnsureInitialized();
        if (automated && (_inBattle || markBattleRunAutomated))
        {
            _battleHadAutomation = true;
        }

        if (_isAutomated == automated)
        {
            return;
        }

        _isAutomated = automated;
        _director.SetAutomated(automated);
        if (!automated)
        {
            OnAutomationResumed?.Invoke();
        }

        NotifyTargetContextChanged();
    }

    /// <summary>从输入中介器同步脚本输入状态。</summary>
    public void SyncAutomatedFromInput(InputMediator input)
    {
        if (input == null)
        {
            return;
        }

        bool scripted = input.ScriptedInputSupplier != null;
        if (scripted)
        {
            SetAutomated(true, markBattleRunAutomated: true);
        }
        else if (_isAutomated && !HasActiveAutoBattleDriver())
        {
            SetAutomated(false, markBattleRunAutomated: false);
        }
    }

    /// <summary>进入一局战斗前调用：在 NotifyLevelStarted 之前先同步自动模式并清空本局状态。</summary>
    public void BeginBattleRun(int level, bool initialAutomated)
    {
        EnsureInitialized();
        _inBattle = true;
        _wasLowHp = false;
        _activeElites.Clear();
        _screenStack.Clear();
        ClearBattleSuspensions();

        _battleHadAutomation = initialAutomated || _isAutomated;
        if (_isAutomated != _battleHadAutomation)
        {
            _isAutomated = _battleHadAutomation;
            _director.SetAutomated(_isAutomated);
        }

        _director.NotifyLevelStarted(level);
        NotifyTargetContextChanged();
    }

    /// <summary>本局结束或离场时调用：撤下战斗提示，但保留本局脚本标记供异步结算检查。</summary>
    public void EndBattleRun()
    {
        EnsureInitialized();
        if (!_inBattle)
        {
            return;
        }

        _inBattle = false;
        _wasLowHp = false;
        _activeElites.Clear();
        _director.NotifyLevelEnded();
        NotifyTargetContextChanged();
    }

    /// <summary>合并多个遮挡源，仅当最后一层关闭时恢复展示。</summary>
    public void SetSuspended(string source, bool suspended)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(source))
        {
            return;
        }

        if (suspended)
        {
            _suspensionSources.Add(source);
        }
        else
        {
            _suspensionSources.Remove(source);
        }

        _director.SetPresentationSuspended(_suspensionSources.Count > 0);
    }

    public void ClearBattleSuspensions()
    {
        EnsureInitialized();
        _suspensionSources.Remove("pause");
        _suspensionSources.Remove("inventory");
        _suspensionSources.Remove("gameover");
        _director.SetPresentationSuspended(_suspensionSources.Count > 0);
    }

    /// <summary>记录当前局外前台页面（入栈并通知 Director）。</summary>
    public void PushMenuScreen(string screen, object owner, bool canSpendTalent = true)
    {
        EnsureInitialized();
        _inBattle = false;
        _battleHadAutomation = false;
        if (_isAutomated && !HasActiveAutoBattleDriver())
        {
            _isAutomated = false;
            _director.SetAutomated(false);
        }

        if (owner != null)
        {
            for (int i = _screenStack.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(_screenStack[i].Owner, owner))
                {
                    _screenStack.RemoveAt(i);
                }
            }
        }

        _screenStack.Add(new ScreenEntry
        {
            Screen = screen ?? OnboardingCatalog.OtherScreen,
            Owner = owner,
            CanSpendTalent = canSpendTalent
        });

        _director.NotifyMenuOpened(screen ?? OnboardingCatalog.OtherScreen, canSpendTalent);
        NotifyTargetContextChanged();
    }

    /// <summary>局外子页关闭时弹出页面栈并恢复下层真实前台页。</summary>
    public void PopMenuScreen(object owner)
    {
        if (!_initialized || owner == null)
        {
            return;
        }

        bool removed = false;
        for (int i = _screenStack.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(_screenStack[i].Owner, owner))
            {
                _screenStack.RemoveAt(i);
                removed = true;
            }
        }

        if (!removed || _inBattle)
        {
            return;
        }

        if (_screenStack.Count > 0)
        {
            var top = _screenStack[_screenStack.Count - 1];
            bool canSpend = top.Screen == OnboardingCatalog.TalentTreeScreen
                ? HasAffordableUnlockableTalent()
                : top.CanSpendTalent;
            top.CanSpendTalent = canSpend;
            _director.NotifyMenuOpened(top.Screen, canSpend);
            if (top.Screen == OnboardingCatalog.StageSelectScreen && _viewedChapter > 0)
            {
                _director.NotifyChapterViewed(_viewedChapter);
            }
        }
        else
        {
            _director.NotifyMenuOpened(OnboardingCatalog.OtherScreen);
        }

        NotifyTargetContextChanged();
    }

    public void SetStageSelectMapReady(bool ready)
    {
        _stageSelectMapReady = ready;
        NotifyTargetContextChanged();
    }

    public void NotifyChapterViewed(int chapter)
    {
        EnsureInitialized();
        _viewedChapter = chapter;
        _director.NotifyChapterViewed(chapter);
        NotifyTargetContextChanged();
    }

    public void NotifyTargetContextChanged()
    {
        TargetContextChanged?.Invoke();
    }

    public void RegisterActiveElite(EnemyBase elite)
    {
        EnsureInitialized();
        if (elite == null)
        {
            return;
        }

        PruneDeadElites();
        if (!_activeElites.Contains(elite))
        {
            _activeElites.Add(elite);
        }

        _director.NotifyEliteSpawned();
        NotifyTargetContextChanged();
    }

    public void UnregisterActiveElite(EnemyBase elite)
    {
        if (!_initialized)
        {
            return;
        }

        if (elite != null)
        {
            _activeElites.Remove(elite);
        }

        PruneDeadElites();
        if (_activeElites.Count == 0)
        {
            _director.NotifyEliteRemoved();
        }

        NotifyTargetContextChanged();
    }

    public EnemyBase GetPrimaryActiveElite()
    {
        PruneDeadElites();
        return _activeElites.Count > 0 ? _activeElites[0] : null;
    }

    public void ClearActiveElites()
    {
        if (!_initialized)
        {
            return;
        }

        bool hadAny = _activeElites.Count > 0;
        _activeElites.Clear();
        if (hadAny)
        {
            _director.NotifyEliteRemoved();
        }
    }

    public void ObservePlayerHealth(int currentHp, int maxHp)
    {
        EnsureInitialized();
        bool isLow = currentHp > 0 && maxHp > 0 && (long)currentHp * 4L < maxHp;
        if (isLow && !_wasLowHp)
        {
            _wasLowHp = true;
            _director.NotifyLowHp();
        }
        else if (!isLow && _wasLowHp)
        {
            _wasLowHp = false;
            _director.NotifyHealthRecovered();
        }
    }

    public void ReevaluatePlayerHealth(int currentHp, int maxHp)
    {
        EnsureInitialized();
        bool isLow = currentHp > 0 && maxHp > 0 && (long)currentHp * 4L < maxHp;
        _wasLowHp = isLow;
        if (isLow)
        {
            _director.NotifyLowHp();
        }
        else
        {
            _director.NotifyHealthRecovered();
        }
    }

    public void NotifyStyleNewlyUnlocked(CombatStyleID styleId)
    {
        EnsureInitialized();
        if (IsAutomatedOrScriptedRun || styleId == CombatStyleID.Blade)
        {
            return;
        }

        _newlyUnlockedStyle = styleId;
        _director.NotifyStyleUnlocked();
        NotifyTargetContextChanged();
    }

    /// <summary>从真实游戏进度恢复尚未完成的局外引导。</summary>
    public void RefreshMetaProgressFromState()
    {
        EnsureInitialized();
        if (IsAutomatedOrScriptedRun)
        {
            return;
        }

        int highestCleared = LevelAccess.HighestCleared();
        if (highestCleared >= 1 && TalentManager.Instance != null && TalentManager.Instance.AvailablePoints > 0)
        {
            _director.NotifyTalentPointGained();
        }

        CombatStyleID? firstNonDefaultUnlocked = FindFirstNonDefaultUnlockedStyle();
        if (firstNonDefaultUnlocked.HasValue)
        {
            if (!_newlyUnlockedStyle.HasValue)
            {
                _newlyUnlockedStyle = firstNonDefaultUnlocked.Value;
            }
            _director.NotifyStyleUnlocked();
        }

        var achMgr = AchievementManager.ExistingInstance;
        if (achMgr != null && achMgr.CompletedCount > 0)
        {
            _director.NotifyAchievementCompleted();
        }

        if (highestCleared >= 5)
        {
            _director.NotifyChapterCleared(1);
        }

        // 若同步/刷新时天赋树已在前台，用最新可修状态重发打开事件。
        if (!_inBattle && _screenStack.Count > 0)
        {
            var top = _screenStack[_screenStack.Count - 1];
            if (top.Screen == OnboardingCatalog.TalentTreeScreen)
            {
                bool canSpend = HasAffordableUnlockableTalent();
                top.CanSpendTalent = canSpend;
                _director.NotifyMenuOpened(OnboardingCatalog.TalentTreeScreen, canSpend);
            }
        }

        NotifyTargetContextChanged();
    }

    /// <summary>设置页“重看引导”：清空所有引导键与旧初阵进度，并在非战斗页面重建局外提示。</summary>
    public void ResetAllAndRefresh()
    {
        EnsureInitialized();
        if (_isAutomated)
        {
            return;
        }

        _newlyUnlockedStyle = null;
        _director.ResetAll();

        if (!_inBattle && _screenStack.Count > 0)
        {
            var top = _screenStack[_screenStack.Count - 1];
            bool canSpend = top.Screen == OnboardingCatalog.TalentTreeScreen
                ? HasAffordableUnlockableTalent()
                : top.CanSpendTalent;
            top.CanSpendTalent = canSpend;
            _director.NotifyMenuOpened(top.Screen, canSpend);
            if (top.Screen == OnboardingCatalog.StageSelectScreen && _viewedChapter > 0)
            {
                _director.NotifyChapterViewed(_viewedChapter);
            }

            RefreshMetaProgressFromState();
        }

        NotifyTargetContextChanged();
    }

    public void SkipAll()
    {
        EnsureInitialized();
        _director.SkipAll();
        NotifyTargetContextChanged();
    }

    public static bool HasAffordableUnlockableTalent()
    {
        var mgr = TalentManager.Instance;
        if (mgr == null || mgr.AllTalents == null)
        {
            return false;
        }

        for (int i = 0; i < mgr.AllTalents.Count; i++)
        {
            var node = mgr.AllTalents[i];
            if (node != null && !node.IsMaxLevel && mgr.CanUnlock(node.id) && mgr.AvailablePoints >= node.costPerLevel)
            {
                return true;
            }
        }

        return false;
    }

    public static TalentNode FindFirstAffordableUnlockableTalent()
    {
        var mgr = TalentManager.Instance;
        if (mgr == null || mgr.AllTalents == null)
        {
            return null;
        }

        for (int i = 0; i < mgr.AllTalents.Count; i++)
        {
            var node = mgr.AllTalents[i];
            if (node != null && !node.IsMaxLevel && mgr.CanUnlock(node.id) && mgr.AvailablePoints >= node.costPerLevel)
            {
                return node;
            }
        }

        return null;
    }

    private static CombatStyleID? FindFirstNonDefaultUnlockedStyle()
    {
        var all = StyleDatabase.AllStyles;
        if (all == null)
        {
            return null;
        }

        for (int i = 0; i < all.Length; i++)
        {
            var styleId = all[i].styleID;
            if (styleId != CombatStyleID.Blade && StyleUnlockStore.IsUnlocked(styleId))
            {
                return styleId;
            }
        }

        return null;
    }

    private void PruneDeadElites()
    {
        for (int i = _activeElites.Count - 1; i >= 0; i--)
        {
            var elite = _activeElites[i];
            if (elite == null || !elite.gameObject.activeInHierarchy || elite.IsDead)
            {
                _activeElites.RemoveAt(i);
            }
        }
    }

    private static bool HasActiveAutoBattleDriver()
    {
        var auto = FindObjectOfType<BattleAutoPlayer>();
        if (auto != null && !auto.Finished)
        {
            return true;
        }

        var ch2 = FindObjectOfType<Chapter2AutoBattleDriver>();
        return ch2 != null && !ch2.Finished;
    }

    private void BindExternalManagersIfAvailable()
    {
        var ach = AchievementManager.ExistingInstance;
        if (ach != null && !ReferenceEquals(_boundAchievementManager, ach))
        {
            if (_boundAchievementManager != null)
            {
                _boundAchievementManager.OnCompleted -= HandleAchievementCompleted;
            }

            _boundAchievementManager = ach;
            _boundAchievementManager.OnCompleted += HandleAchievementCompleted;
        }

        var combat = FindObjectOfType<CombatManager>();
        if (combat != null && !ReferenceEquals(_boundCombatManager, combat))
        {
            if (_boundCombatManager != null)
            {
                _boundCombatManager.OnStyleUnlocked -= HandleOnlineStyleUnlockedResp;
            }

            _boundCombatManager = combat;
            _boundCombatManager.OnStyleUnlocked += HandleOnlineStyleUnlockedResp;
        }
    }

    private void UnbindExternalManagers()
    {
        if (_boundAchievementManager != null)
        {
            _boundAchievementManager.OnCompleted -= HandleAchievementCompleted;
            _boundAchievementManager = null;
        }

        if (_boundCombatManager != null)
        {
            _boundCombatManager.OnStyleUnlocked -= HandleOnlineStyleUnlockedResp;
            _boundCombatManager = null;
        }
    }

    private void HandleAchievementCompleted(Achievement achievement)
    {
        if (achievement == null || IsAutomatedOrScriptedRun)
        {
            return;
        }

        EnsureInitialized();
        _director.NotifyAchievementCompleted();
    }

    private void HandleOnlineStyleUnlockedResp(Game.Protocol.UnlockStyleResp resp)
    {
        if (resp == null || !resp.Success)
        {
            return;
        }

        var onlineSession = Game.Online.OnlineSessionHost.Instance;
        onlineSession?.ReloadArchive();
    }
}
