using System;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Online;
using UnityEngine;

/// <summary>
/// 战斗连击纯逻辑追踪器：与 ComboCounter 保持一致的 3 秒超时规则，用于可靠统计单局最大连击。
/// </summary>
public sealed class BattleComboTracker
{
    public const float DefaultTimeoutSeconds = 3f;

    private readonly float _timeoutSeconds;
    private float _lastHitTime = float.NegativeInfinity;

    public BattleComboTracker(float timeoutSeconds = DefaultTimeoutSeconds)
    {
        _timeoutSeconds = timeoutSeconds > 0f ? timeoutSeconds : DefaultTimeoutSeconds;
    }

    public int CurrentCombo { get; private set; }
    public int MaxCombo { get; private set; }

    public void RecordHit(float currentTime)
    {
        if (CurrentCombo <= 0 || currentTime - _lastHitTime > _timeoutSeconds)
        {
            CurrentCombo = 1;
        }
        else
        {
            CurrentCombo++;
        }

        _lastHitTime = currentTime;
        if (CurrentCombo > MaxCombo)
        {
            MaxCombo = CurrentCombo;
        }
    }

    public void Reset()
    {
        CurrentCombo = 0;
        MaxCombo = 0;
        _lastHitTime = float.NegativeInfinity;
    }
}

public sealed class BattleRunController : MonoBehaviour, IDisposable
{
    private readonly BattleRunStateMachine _runState = new BattleRunStateMachine();
    private readonly BattleComboTracker _comboTracker = new BattleComboTracker();
    private readonly HashSet<CombatStyleID> _usedStyles = new HashSet<CombatStyleID>();

    private GameObject _player;
    private CharacterStats _playerStats;
    private PlayerStateMachine _playerStateMachine;
    private PlayerInputBridge _playerInputBridge;
    private PlayerController _playerController;
    private Rigidbody2D _playerBody;
    private WaveSpawner _waveSpawner;
    private BattleTimeController _battleTimeController;
    private GameOverUI _gameOverUI;
    private BattleSceneSetup _battleHotkeyOwner;
    private Func<CombatResultData> _resultDataProvider;
    private TimeScaleRequestToken _battleResultToken;
    private bool _configured;
    private bool _cameraRigConfigured;
    private bool _combatFeedbackConfigured;
    private bool _disposed;
    private bool _hitEventSubscribed;
    private StyleManager _subscribedStyleManager;
    private BattleCameraRig _cameraRig;
    private CombatFeedbackController _combatFeedback;
    private IBattleSettlementGateway _settlementGateway;
    private int _dungeonLevel = 1;

    public BattleRunState State => _runState.State;
    public BattleRunOutcome Outcome => _runState.Outcome;
    public bool IsDisposed => _disposed;
    public int TrackedMaxCombo => _comboTracker.MaxCombo;
    public int TrackedStyleCount => _usedStyles.Count;

    public void Configure(
        GameObject player,
        CharacterStats playerStats,
        PlayerStateMachine playerStateMachine,
        PlayerInputBridge playerInputBridge,
        WaveSpawner waveSpawner,
        BattleTimeController battleTimeController,
        GameOverUI gameOverUI,
        BattleSceneSetup battleHotkeyOwner,
        Func<CombatResultData> resultDataProvider)
    {
        if (_configured)
        {
            throw new InvalidOperationException("BattleRunController can only be configured once.");
        }

        _player = player != null ? player : throw new ArgumentNullException(nameof(player));
        _playerStats = playerStats != null ? playerStats : throw new ArgumentNullException(nameof(playerStats));
        _playerStateMachine = playerStateMachine != null
            ? playerStateMachine
            : throw new ArgumentNullException(nameof(playerStateMachine));
        _playerInputBridge = playerInputBridge != null
            ? playerInputBridge
            : throw new ArgumentNullException(nameof(playerInputBridge));
        _playerController = _player.GetComponent<PlayerController>();
        _playerBody = _player.GetComponent<Rigidbody2D>();
        if (_playerController == null || _playerBody == null)
        {
            throw new InvalidOperationException(
                "BattleRunController requires PlayerController and Rigidbody2D on Player.");
        }

        _waveSpawner = waveSpawner != null ? waveSpawner : throw new ArgumentNullException(nameof(waveSpawner));
        _battleTimeController = battleTimeController != null
            ? battleTimeController
            : throw new ArgumentNullException(nameof(battleTimeController));
        _gameOverUI = gameOverUI != null ? gameOverUI : throw new ArgumentNullException(nameof(gameOverUI));
        _battleHotkeyOwner = battleHotkeyOwner != null
            ? battleHotkeyOwner
            : throw new ArgumentNullException(nameof(battleHotkeyOwner));
        _resultDataProvider = resultDataProvider ?? throw new ArgumentNullException(nameof(resultDataProvider));
        _settlementGateway = OnlineSessionHost.Instance?.BattleSettlement ?? new OfflineBattleSettlementGateway();

        _comboTracker.Reset();
        _usedStyles.Clear();
        CombatEvents.OnHitLanded += HandleHitLanded;
        _hitEventSubscribed = true;
        TryBindStyleManager();

        _playerStats.OnDeath += HandlePlayerDeath;
        _waveSpawner.OnAllWavesComplete += HandleAllWavesComplete;
        _dungeonLevel = _waveSpawner.ActiveDungeonLevel;
        _gameOverUI.OnRestart += Restart;
        _gameOverUI.OnNextStage += ContinueToNextLevel;
        _gameOverUI.OnBackToMenu += ReturnToMainMenu;
        _gameOverUI.OnRetry += RetrySettlement;
        _configured = true;
    }

    private void Update()
    {
        if (_configured && !_disposed && _subscribedStyleManager == null)
        {
            TryBindStyleManager();
        }
    }

    /// <summary>
    /// 在既有战局配置后注入场景相机所有者，保持 B1 Configure 契约不变并让终局先停止跟随。
    /// </summary>
    public void ConfigureCameraRig(BattleCameraRig rig)
    {
        if (!_configured)
        {
            throw new InvalidOperationException(
                "BattleRunController must be configured before its camera rig.");
        }

        if (_cameraRigConfigured)
        {
            throw new InvalidOperationException("BattleRunController camera rig can only be configured once.");
        }

        _cameraRig = rig != null ? rig : throw new ArgumentNullException(nameof(rig));
        _cameraRigConfigured = true;
    }

    public void ConfigureCombatFeedback(CombatFeedbackController controller)
    {
        if (!_configured)
        {
            throw new InvalidOperationException(
                "BattleRunController must be configured before combat feedback.");
        }

        if (_combatFeedbackConfigured)
        {
            throw new InvalidOperationException(
                "BattleRunController combat feedback can only be configured once.");
        }

        _combatFeedback = controller != null
            ? controller
            : throw new ArgumentNullException(nameof(controller));
        _combatFeedbackConfigured = true;
    }

    private void HandleHitLanded(Vector3 _, int __)
    {
        if (_disposed || _runState.State != BattleRunState.Running)
        {
            return;
        }

        _comboTracker.RecordHit(Time.time);
    }

    private void HandleStyleChanged(CombatStyleID styleId)
    {
        if (_disposed || _runState.State != BattleRunState.Running)
        {
            return;
        }

        _usedStyles.Add(styleId);
    }

    private void TryBindStyleManager()
    {
        var manager = StyleManager.CurrentInstance;
        if (manager == null || _subscribedStyleManager == manager)
        {
            return;
        }

        _subscribedStyleManager = manager;
        _usedStyles.Add(manager.CurrentStyleID);
        _subscribedStyleManager.OnStyleChanged += HandleStyleChanged;
    }

    private void HandlePlayerDeath()
    {
        Complete(BattleRunOutcome.Defeat);
    }

    private void HandleAllWavesComplete()
    {
        Complete(BattleRunOutcome.Victory);
    }

    private void Complete(BattleRunOutcome outcome)
    {
        if (_disposed || !_runState.TryComplete(outcome))
        {
            return;
        }

        var onboarding = OnboardingHost.ExistingInstance;
        if (onboarding != null)
        {
            onboarding.SyncAutomatedFromInput(_player != null ? _player.GetComponent<InputMediator>() : null);
            onboarding.EndBattleRun();
            onboarding.SetSuspended("gameover", true);
        }

        _waveSpawner.CancelActiveCombatActions();
        if (_combatFeedback != null)
        {
            _combatFeedback.ClearTransient();
        }
        _playerInputBridge.SetInputEnabled(false);
        _playerController.enabled = false;
        _playerBody.velocity = Vector2.zero;
        _battleHotkeyOwner.BattleHotkeysEnabled = false;
        if (_cameraRig != null)
        {
            _cameraRig.SetFollowEnabled(false);
        }
        _battleResultToken = _battleTimeController.RequestTimeScale(
            BattleTimeController.BattleResultReason,
            0f);

        var resultData = _resultDataProvider() ?? new CombatResultData();
        resultData.maxCombo = Mathf.Max(resultData.maxCombo, _comboTracker.MaxCombo);
        if (_usedStyles.Count > 0)
        {
            resultData.styleSwitchCount = Mathf.Max(resultData.styleSwitchCount, _usedStyles.Count);
        }

        var achievements = AchievementManager.Instance;
        bool isOnlineSession = achievements.IsOnline;
        int earnedTalentPoints = isOnlineSession
            ? TalentManager.CalculateBattleTalentPoints(resultData.playerLevel)
            : TalentManager.Instance.AddBattleTalentPoints(resultData.playerLevel);
        var newlyCompletedAchievements = achievements.ReportBattleResult(resultData);

        if (outcome == BattleRunOutcome.Defeat)
        {
            _playerStateMachine.ForceDie();
            CombatEvents.InvokePlayerDeath();
        }

        _gameOverUI.SetRunRewards(earnedTalentPoints, newlyCompletedAchievements, isOnlineSession);
        _gameOverUI.DisplayGameOver(
            outcome == BattleRunOutcome.Victory,
            resultData);
        _settlementGateway.Settle(outcome, resultData, HandleSettlementCompleted);
    }

    public void ContinueToNextLevel()
    {
        if (_disposed)
        {
            return;
        }

        var next = LevelCatalog.LoadProduction().Next(LevelRunContext.SelectedLevel);
        if (next == null)
        {
            return;
        }

        LevelRunContext.Select(next.level);
        Restart();
    }

    public void Restart()
    {
        if (_disposed)
        {
            return;
        }

        var transition = SceneTransitionManager.Instance;
        if (transition == null || !_runState.BeginRestart())
        {
            return;
        }

        Dispose();
        transition.LoadScene("BattleScene");
    }

    public void ReturnToMainMenu()
    {
        if (_disposed)
        {
            return;
        }

        var transition = SceneTransitionManager.Instance;
        if (transition == null || !_runState.BeginRestart())
        {
            return;
        }

        Dispose();
        transition.GoToMainMenu();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_hitEventSubscribed)
        {
            CombatEvents.OnHitLanded -= HandleHitLanded;
            _hitEventSubscribed = false;
        }

        if (_subscribedStyleManager != null)
        {
            _subscribedStyleManager.OnStyleChanged -= HandleStyleChanged;
            _subscribedStyleManager = null;
        }

        if (_combatFeedback != null)
        {
            _combatFeedback.Dispose();
        }
        if (_cameraRig != null)
        {
            _cameraRig.SetFollowEnabled(false);
        }

        if (_configured)
        {
            _playerStats.OnDeath -= HandlePlayerDeath;
            _waveSpawner.OnAllWavesComplete -= HandleAllWavesComplete;
            _gameOverUI.OnRestart -= Restart;
            _gameOverUI.OnNextStage -= ContinueToNextLevel;
            _gameOverUI.OnBackToMenu -= ReturnToMainMenu;
            _gameOverUI.OnRetry -= RetrySettlement;
        }

        if (_battleResultToken.IsValid)
        {
            _battleTimeController.ReleaseTimeScale(_battleResultToken);
            _battleResultToken = default;
        }

        if (_playerInputBridge != null)
        {
            _playerInputBridge.SetInputEnabled(true);
        }

        if (_playerController != null)
        {
            _playerController.enabled = true;
        }

        if (_battleHotkeyOwner != null)
        {
            _battleHotkeyOwner.BattleHotkeysEnabled = true;
        }

        if (_waveSpawner != null)
        {
            _waveSpawner.Dispose();
        }

        _runState.Dispose();
        _resultDataProvider = null;

        var onboarding = OnboardingHost.ExistingInstance;
        if (onboarding != null)
        {
            onboarding.SetSuspended("gameover", false);
            onboarding.EndBattleRun();
        }
    }

    private void HandleSettlementCompleted(BattleSettlementResult result)
    {
        if (_disposed)
        {
            return;
        }

        if (result != null
            && result.State == BattleSettlementState.Saved
            && _runState.Outcome == BattleRunOutcome.Victory)
        {
            LevelAccess.CommitVictory(_dungeonLevel);

            var onboarding = OnboardingHost.ExistingInstance;
            if (onboarding != null)
            {
                onboarding.SyncAutomatedFromInput(_player != null ? _player.GetComponent<InputMediator>() : null);
                if (!onboarding.IsAutomatedOrScriptedRun)
                {
                    if (TalentManager.Instance != null && TalentManager.Instance.AvailablePoints > 0)
                    {
                        onboarding.Director.NotifyTalentPointGained();
                    }

                    if (_dungeonLevel == 5 && LevelProgressRules.IsUnlocked(6, LevelAccess.HighestCleared()))
                    {
                        onboarding.Director.NotifyChapterCleared(1);
                    }
                }
            }
        }

        _gameOverUI.SetSettlementResult(result);
    }

    private bool RetrySettlement()
    {
        return !_disposed && _settlementGateway.Retry();
    }

    private void OnDestroy()
    {
        Dispose();
    }
}
