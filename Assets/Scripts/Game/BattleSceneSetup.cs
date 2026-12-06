using System.Collections.Generic;
using System.Linq;
using Game.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 战斗场景搭建器：运行时动态创建场景中的所有对象。
/// 为什么不在编辑器中手动搭建：项目还没有场景文件，
/// 代码生成更灵活，方便后续接入地牢系统的房间生成。
///
/// 创建内容：
/// - 主相机（含屏幕震动 + 卡帧）
/// - 宣纸与章节底图、不可见的地面碰撞体
/// - 玩家和波次敌人
/// </summary>
public class BattleSceneSetup : MonoBehaviour
{
    private const float BattleCameraOrthographicSize = 2.5f;

    [Header("场景参数")]
    [Tooltip("地面宽度")]
    public float groundWidth = 30f;
    [Tooltip("地面厚度")]
    public float groundHeight = 1f;
    [Tooltip("玩家出生位置")]
    public Vector3 playerSpawnPos = new Vector3(0f, 1f, 0f);
    [Tooltip("敌人出生位置")]
    public Vector3 enemySpawnPos = new Vector3(5f, 1f, 0f);

    // 运行时引用
    private GameObject _player;
    private UpgradeManager _upgradeManager;
    private WaveSpawner _waveSpawner;
    private BattleRunController _battleRunController;
    private GameOverUI _gameOverUI;
    private BattleCameraRig _battleCameraRig;
    private InkParticlePool _inkParticlePool;
    private CombatFeedbackController _combatFeedbackController;

    // 战斗统计
    private int _killCount;
    private int _bossKills;
    private float _startTime;
    private int _elementalUpgradeCount;
    private int _summonUpgradeCount;
    private int _styleSwitchCount;
    private readonly HashSet<int> _stylesUsed = new HashSet<int>();

    // 运行时引用
    private InputMediator _inputMediator;
    private BattleTimeController _battleTimeController;
    private PauseMenuUI _pauseMenu;
    private InventoryUI _inventoryUI;
    private InkHitEffect _inkEffect;
    private InkSlashEffect _slashEffect;
    private Inventory _inventory;
    private CharacterStats _playerStats;
    private bool _combatEventsSubscribed;
    private bool _playerHpSubscribed;
    private bool _onboardingAutomationSubscribed;
    private bool _inventoryEventSubscribed;
    private bool _pauseMenuEventsSubscribed;
    private bool _isPaused;
    private bool _isInventoryOpen;

    public bool BattleHotkeysEnabled { get; set; } = true;

    private System.Collections.IEnumerator Start()
    {
        var catalog = LevelCatalog.LoadProduction();
        var level = catalog.Find(LevelRunContext.SelectedLevel) ?? catalog.Find(catalog.FirstLevel);
        var groups = DeferredGameAssets.BattleGroups(level?.chapter ?? 1).ToArray();
        if (System.Array.Exists(groups, group => !DeferredGameAssets.IsReady(group)))
        {
            var loading = RequireService(LoadingScreen.Instance, nameof(LoadingScreen));
            loading.ShowAndWait(0f);
            yield return null;
            yield return DeferredGameAssets.EnsureAll(this, groups);
            // A failed download is retryable; remain out of combat rather than
            // starting a run with a partially loaded scene and invisible art.
            if (System.Array.Exists(groups, group => !DeferredGameAssets.IsReady(group)))
            {
                loading.Hide();
                SceneTransitionManager.Instance.GoToMainMenu();
                yield break;
            }
        }
        InitializeBattle();
    }

    private void InitializeBattle()
    {
        _startTime = Time.time;

        // 初始化全局系统
        AiSpriteLoader.PreloadAllSprites();
        RequireService(AudioManager.Instance, nameof(AudioManager)).PlayBGM("bgm_battle");
        var _ = DamageNumberPool.Instance;
        var __ = ElementalEffectManager.Instance;
        var ___ = SummonManager.Instance;
        RequireService(LoadingScreen.Instance, nameof(LoadingScreen)).Hide();

        EnsureEventSystem();
        CreateBattleTimeController();
        CreateCamera();
        CreateInkParticlePool();
        new GameObject("[VfxLibrary]").AddComponent<VfxLibrary>();
        CreateGround();
        CreateUpgradeManager();  // 先创建UpgradeManager，WeaponSystem可以找到它
        CreatePlayer();
        InitializeUpgradeManager();
        _inputMediator = _player.GetComponent<InputMediator>();
        ApplyTalentBonuses();
        BindBattleStyle();
        SummonManager.Instance.InitializeForBattle(_player);
        CreateWaveSpawner();
        _battleCameraRig.ConfigureBackdrop(_waveSpawner.ActiveTheme == "rain_temple" ? 2 : 1);
        AudioManager.Instance?.PlayBattleAmbience(_waveSpawner.ActiveTheme == "rain_temple" ? "ambient_rain" : "ambient_wind");
        CreateGameOverUI();
        CreateBattleRunController();
        CreateHUD();
        CreateBattlePresentation();
        CreateInventoryUI();
        CreatePauseMenu();
        SetupEffectListeners();
        BeginOnboardingForBattle();
        StartBattleWaves();
    }

    private void BeginOnboardingForBattle()
    {
        var host = OnboardingHost.Instance;
        bool initialAutomated = (_inputMediator != null && _inputMediator.ScriptedInputSupplier != null)
            || FindObjectOfType<BattleAutoPlayer>() != null
            || FindObjectOfType<Chapter2AutoBattleDriver>() != null;
        int activeLevel = _waveSpawner != null ? _waveSpawner.ActiveDungeonLevel : LevelRunContext.SelectedLevel;
        host.BeginBattleRun(activeLevel, initialAutomated);
        if (_playerStats != null)
        {
            host.ReevaluatePlayerHealth(_playerStats.currentHp, _playerStats.maxHp);
        }
    }

    private static T RequireService<T>(T service, string serviceName) where T : UnityEngine.Object
    {
        if (service == null)
        {
            throw new System.InvalidOperationException(
                $"BattleScene initialization requires preinstalled {serviceName} service.");
        }

        return service;
    }

    private void CreateBattleTimeController()
    {
        var controllerObject = new GameObject("BattleTimeController");
        _battleTimeController = controllerObject.AddComponent<BattleTimeController>();
    }

    private void CreateInkParticlePool()
    {
        var poolObject = new GameObject("[InkParticlePool]");
        _inkParticlePool = poolObject.AddComponent<InkParticlePool>();
    }

    private void EnsureEventSystem()
    {
        var activeScene = gameObject.scene;
        EventSystem keeper = null;
        foreach (var eventSystem in Resources.FindObjectsOfTypeAll<EventSystem>())
        {
            if (eventSystem == null || !eventSystem.gameObject.scene.IsValid())
            {
                continue;
            }

            if (keeper == null && eventSystem.gameObject.scene == activeScene)
            {
                keeper = eventSystem;
                continue;
            }

            Destroy(eventSystem.gameObject);
        }

        if (keeper == null)
        {
            var eventSystemObject = new GameObject("EventSystem");
            keeper = eventSystemObject.AddComponent<EventSystem>();
        }

        var modules = keeper.GetComponents<StandaloneInputModule>();
        if (modules.Length == 0)
        {
            keeper.gameObject.AddComponent<StandaloneInputModule>();
        }
        else
        {
            for (var index = 1; index < modules.Length; index++)
            {
                Destroy(modules[index]);
            }
        }
    }

    /// <summary>创建主相机，挂载屏幕震动和卡帧</summary>
    private void CreateCamera()
    {
        // 如果场景中已有 Camera，复用它
        Camera existingCam = Camera.main;
        GameObject camObj;
        if (existingCam != null)
        {
            camObj = existingCam.gameObject;
        }
        else
        {
            camObj = new GameObject("Main Camera");
            camObj.AddComponent<Camera>();
        }

        var rigObject = new GameObject("[BattleCameraRig]");
        _battleCameraRig = rigObject.AddComponent<BattleCameraRig>();
        camObj.transform.SetParent(rigObject.transform, false);
        camObj.transform.localPosition = new Vector3(0f, 0f, -10f);
        camObj.tag = "MainCamera";

        // 水墨风格：相机背景设为宣纸色
        var cam = camObj.GetComponent<Camera>();
        if (cam != null)
        {
            cam.orthographic = true;
            cam.orthographicSize = BattleCameraOrthographicSize;
            cam.backgroundColor = ShuiMoPalette.RicePaper;
        }

        // 打击反馈组件
        if (camObj.GetComponent<CameraShaker>() == null)
            camObj.AddComponent<CameraShaker>();
        var hitStopController = camObj.GetComponent<HitStopController>();
        if (hitStopController == null)
            hitStopController = camObj.AddComponent<HitStopController>();
        hitStopController.ConfigureBattleTimeController(_battleTimeController);
    }


    /// <summary>创建地面平台</summary>
    private void CreateGround()
    {
        GameObject ground = new GameObject("Ground");
        ground.transform.position = new Vector3(0f, -groundHeight * 0.5f, 0f);

        // 碰撞体
        var col = ground.AddComponent<BoxCollider2D>();
        col.size = new Vector2(groundWidth, groundHeight);

        // 静态刚体
        var rb = ground.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Static;

        // 设置层级为 Ground
        ground.layer = LayerMask.NameToLayer("Default");
        CreateBoundaryWall("ArenaWallLeft", -groundWidth * 0.5f);
        CreateBoundaryWall("ArenaWallRight", groundWidth * 0.5f);
    }

    private static void CreateBoundaryWall(string name, float innerX)
    {
        const float thickness = 0.5f;
        const float height = 24f;
        float centerX = innerX < 0f ? innerX - thickness * 0.5f : innerX + thickness * 0.5f;
        var wall = new GameObject(name);
        wall.transform.position = new Vector3(centerX, 11f, 0f);
        var col = wall.AddComponent<BoxCollider2D>();
        col.size = new Vector2(thickness, height);
        var rb = wall.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Static;
    }

    /// <summary>创建玩家角色</summary>
    private void CreatePlayer()
    {
        _player = new GameObject("Player");
        _player.tag = "Player";
        _player.transform.position = playerSpawnPos;

        // 精灵
        var sr = _player.AddComponent<SpriteRenderer>();
        sr.sprite = AiSpriteLoader.PlayerSprite();

        // 物理组件
        var rb = _player.AddComponent<Rigidbody2D>();
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.gravityScale = 3f;

        var col = _player.AddComponent<BoxCollider2D>();
        // 保留脚底相对根节点的高度，让出怪、AI、跌落检测不受高个角色影响。
        col.size = new Vector2(0.38f, 1.02f);
        col.offset = new Vector2(0f, 0.27f);

        // 战斗组件
        _player.AddComponent<CharacterStats>();
        var stateMachine = _player.AddComponent<PlayerStateMachine>();
        stateMachine.ConfigureBattleTimeController(_battleTimeController);
        _player.AddComponent<StaminaController>();
        _player.AddComponent<InputHandler>(); // 用旧输入系统，更稳定
        _player.AddComponent<InputMediator>();
        _player.AddComponent<PlayerInputBridge>();
        var controller = _player.AddComponent<PlayerController>();
        controller.rescuePoint = playerSpawnPos;

        // 受击判定
        var hurtbox = _player.AddComponent<Hurtbox>();
        hurtbox.stats = _player.GetComponent<CharacterStats>();
        hurtbox.stateMachine = stateMachine;

        // 攻击 Hitbox（子物体）
        var hitboxObj = new GameObject("AttackHitbox");
        hitboxObj.transform.SetParent(_player.transform);
        hitboxObj.transform.localPosition = new Vector3(0.58f, 0.24f, 0f);
        var hitboxCol = hitboxObj.AddComponent<BoxCollider2D>();
        var hitbox = hitboxObj.AddComponent<Hitbox>();
        hitbox.damage = 10;
        hitbox.knockbackForce = 1.35f;
        hitbox.owner = _player;
        hitbox.autoDisableTime = 0f;
        hitboxCol.isTrigger = true;
        hitboxCol.size = new Vector2(0.72f, 0.60f);
        hitboxCol.offset = Vector2.zero;
        stateMachine.ConfigureAttackHitbox(hitbox);

        // 受击闪白效果
        _player.AddComponent<HitEffectPlayer>();
        _player.AddComponent<CombatSpriteFrameAnimator>().ConfigureForPlayer();
        sr.sortingOrder = 6;

        // 挥砍墨线
        var slashObj = new GameObject("InkSlash");
        slashObj.transform.SetParent(_player.transform);
        slashObj.transform.localPosition = Vector3.zero;
        slashObj.AddComponent<InkSlashEffect>();

        // 墨迹飞溅
        var inkEffect = _player.AddComponent<InkHitEffect>();

        // 武器系统（监听升级事件，自动激活武器）
        _player.AddComponent<WeaponSystem>();
        _player.AddComponent<StyleSwitchController>();

        // 地面检测层级
        _player.layer = LayerMask.NameToLayer("Default");
    }

    /// <summary>创建水墨风格战斗HUD</summary>
    private void CreateHUD()
    {
        // 创建HUD对象
        var hudObj = new GameObject("[BattleHUD]");
        var hud = hudObj.AddComponent<BattleHUD>();
        var styles = StyleIndicator.CreateSealBar(hud.transform);
        styles.OnStyleRequested += _inputMediator.QueueStyleSwitch;
        hud.OnSkillButtonClicked += _inputMediator.QueueHudAction;

        // 摇杆由 InitializeForBattle 创建；先建视图再绑定，避免输入层拿到空引用。
        hud.InitializeForBattle(_player.GetComponent<CharacterStats>(), _waveSpawner);
        _inputMediator.HudJoystick = hud.VirtualJoystick;
    }

    void BindBattleStyle()
    {
        var styles = StyleManager.Instance;
        styles.PrepareForBattle();
        _stylesUsed.Clear();
        _stylesUsed.Add((int)styles.CurrentStyleID);
        _styleSwitchCount = _stylesUsed.Count;
        styles.OnStyleChanged -= HandleStyleChanged;
        styles.OnStyleChanged += HandleStyleChanged;
    }

    void HandleStyleChanged(CombatStyleID style)
    {
        if (_stylesUsed.Add((int)style))
        {
            _styleSwitchCount = _stylesUsed.Count;
        }
    }


    /// <summary>创建波次刷怪器</summary>
    private void CreateWaveSpawner()
    {
        var spawnerObj = new GameObject("WaveSpawner");
        spawnerObj.transform.position = new Vector3(0f, 1f, 0f);
        _waveSpawner = spawnerObj.AddComponent<WaveSpawner>();

        // 配置波次（代码配置，无需场景文件）
        ConfigureWaves();
        _waveSpawner.OnWaveCleared += HandleWaveCleared;

        var arenaBounds = new BattleArenaBounds(-groundWidth * 0.5f, groundWidth * 0.5f);
        var battleCamera = Camera.main;
        _battleCameraRig.Configure(_player.transform, arenaBounds, battleCamera);
        _waveSpawner.ConfigureArena(arenaBounds, _player.transform, battleCamera);

        // 开始刷怪
    }

    /// <summary>配置测试波次</summary>
    private void StartBattleWaves()
    {
        _waveSpawner.StartWaves();
    }

    private void CreateGameOverUI()
    {
        var gameOverObject = new GameObject("[GameOverUI]");
        _gameOverUI = gameOverObject.AddComponent<GameOverUI>();
    }

    private void CreateBattleRunController()
    {
        var controllerObject = new GameObject("BattleRunController");
        _battleRunController = controllerObject.AddComponent<BattleRunController>();
        _battleRunController.Configure(
            _player,
            _player.GetComponent<CharacterStats>(),
            _player.GetComponent<PlayerStateMachine>(),
            _player.GetComponent<PlayerInputBridge>(),
            _waveSpawner,
            _battleTimeController,
            _gameOverUI,
            this,
            CaptureCombatResultData);
        _battleRunController.ConfigureCameraRig(_battleCameraRig);
        CreateCombatFeedbackController();
    }

    private void CreateCombatFeedbackController()
    {
        _inkEffect = _player.GetComponent<InkHitEffect>();
        _slashEffect = _player.GetComponentInChildren<InkSlashEffect>();
        var cameraObject = Camera.main.gameObject;
        var controllerObject = new GameObject("[CombatFeedbackController]");
        _combatFeedbackController = controllerObject.AddComponent<CombatFeedbackController>();
        _combatFeedbackController.Configure(
            _player,
            _inkParticlePool,
            _inkEffect,
            _slashEffect,
            cameraObject.GetComponent<CameraShaker>(),
            cameraObject.GetComponent<HitStopController>());
        _battleRunController.ConfigureCombatFeedback(_combatFeedbackController);
    }

    private void ConfigureWaves()
    {
        var catalog = LevelCatalog.LoadProduction();
        var level = catalog.Find(LevelRunContext.SelectedLevel) ?? catalog.Find(catalog.FirstLevel);
        _waveSpawner.ApplyLevel(level);
        _player.GetComponent<CharacterStats>().BattleRegenScale = Mathf.Clamp01(level.scale?.passiveRecovery ?? 1f);
    }

    private void CreateBattlePresentation()
    {
        var touchObject = new GameObject("[InkTouchControls]");
        touchObject.AddComponent<InkTouchControls>().HudJoystick = _inputMediator.HudJoystick;
        var tutorialObject = new GameObject("[TutorialPresenter]");
        tutorialObject.AddComponent<TutorialPresenter>();
    }

    private void HandleWaveCleared(int waveIndex)
    {
        if (_player == null)
        {
            return;
        }

        var stats = _player.GetComponent<CharacterStats>();
        if (stats == null || stats.IsDead)
        {
            return;
        }

        stats.Heal(BattleArenaSafety.WaveHealAmount(stats.maxHp));
        if (waveIndex < _waveSpawner.TotalWaves - 1 && !LevelAccess.UsesOnlineRecord)
            GoldBagPickup.Spawn(_player.transform.position, 10 + _waveSpawner.ActiveDungeonLevel * 2);
    }

    /// <summary>设置全局特效监听</summary>
    private void SetupEffectListeners()
    {
        if (!_combatEventsSubscribed)
        {
            CombatEvents.OnPlayerDeath += HandlePlayerDeath;
            CombatEvents.OnEnemyDeath += HandleEnemyDeath;
            _combatEventsSubscribed = true;
        }

        if (!_playerHpSubscribed && _player != null)
        {
            _playerStats = _player.GetComponent<CharacterStats>();
            if (_playerStats != null)
            {
                _playerStats.OnHpChanged += HandlePlayerHpChanged;
                _playerHpSubscribed = true;
            }
        }

        if (!_onboardingAutomationSubscribed)
        {
            OnboardingHost.Instance.OnAutomationResumed += HandleAutomationResumed;
            _onboardingAutomationSubscribed = true;
        }
    }

    private void HandlePlayerHpChanged(int currentHp, int maxHp)
    {
        var host = OnboardingHost.ExistingInstance;
        if (host == null)
        {
            return;
        }

        host.SyncAutomatedFromInput(_inputMediator);
        host.ObservePlayerHealth(currentHp, maxHp);
    }

    private void HandleAutomationResumed()
    {
        var host = OnboardingHost.ExistingInstance;
        if (host == null || !host.InBattle)
        {
            return;
        }

        if (_playerStats != null)
        {
            host.ReevaluatePlayerHealth(_playerStats.currentHp, _playerStats.maxHp);
        }

        if (_upgradeManager != null && _upgradeManager.levelUpUI != null && _upgradeManager.levelUpUI.HasVisibleOptions)
        {
            host.Director.NotifyLevelUpChoiceShown();
        }

        if (_waveSpawner != null)
        {
            if (_waveSpawner.HasAliveElite)
            {
                host.Director.NotifyEliteSpawned();
            }

            if (_waveSpawner.HasAliveBoss)
            {
                host.Director.NotifyBossSpawned();
            }
        }
    }

    private void HandlePlayerDeath()
    {
        AudioManager.Instance?.PlaySFX("game_over");
    }

    private CombatResultData CaptureCombatResultData()
    {
        var stats = _player.GetComponent<CharacterStats>();
        return new CombatResultData
        {
            killCount = _killCount,
            dungeonLevel = _waveSpawner != null ? _waveSpawner.ActiveDungeonLevel : LevelRunContext.SelectedLevel,
            expGained = stats.currentExp + stats.ExpToNextLevel * (stats.level - 1),
            maxCombo = 0,
            survivalTime = Mathf.RoundToInt(Time.time - _startTime),
            playerLevel = stats.level,
            bossKills = _bossKills,
            elementalUpgradeCount = _elementalUpgradeCount,
            summonUpgradeCount = _summonUpgradeCount,
            styleSwitchCount = _styleSwitchCount,
            styleId = (int)(StyleManager.ExistingInstance != null
                ? StyleManager.ExistingInstance.CurrentStyleID
                : CombatStyleID.Blade)
        };
    }

    private void HandleEnemyDeath(GameObject enemy)
    {
        if (enemy == null) return;
        bool isBoss = enemy.GetComponent<Boss>() != null || enemy.GetComponent<BellSoul>() != null;
        VfxLibrary.PlayIfReady("enemy-death-dissolve", enemy.transform.position);
        AudioManager.Instance?.PlaySFX(isBoss ? "boss_death" : "death");
        DamageNumberPool.SpawnText("破", enemy.transform.position, DamageType.Crit);
        _killCount++;
        if (isBoss)
            _bossKills++;
    }

    /// <summary>
    /// 创建升级管理器，使玩家创建期间的武器系统能够找到它。
    /// </summary>
    private void CreateUpgradeManager()
    {
        var managerObj = new GameObject("UpgradeManager");
        _upgradeManager = managerObj.AddComponent<UpgradeManager>();
        _upgradeManager.PrepareNewBattle();
    }

    /// <summary>
    /// 在玩家创建完成后绑定角色属性和升级追踪。
    /// </summary>
    private void InitializeUpgradeManager()
    {
        var stats = _player.GetComponent<CharacterStats>();
        if (stats != null)
        {
            _upgradeManager.Initialize(stats);
            _upgradeManager.levelUpUI.ConfigureBattleTimeController(_battleTimeController);
        }

        // 升级选项被选择后应用加成
        _upgradeManager.OnBeforeGenerateOptions = (options) => { };

        // 追踪升级选择（用于成就统计）
        _inventory = Inventory.Instance;
        if (!_inventoryEventSubscribed)
        {
            _inventory.OnItemChanged += HandleInventoryItemChanged;
            _inventoryEventSubscribed = true;
        }
    }

    private void HandleInventoryItemChanged(int slot, PassiveItem item)
    {
        if (item == null) return;
        string category = item.category ?? string.Empty;
        string itemId = item.id ?? string.Empty;
        if (category.Contains("elemental") || itemId.StartsWith("elem_"))
        {
            _elementalUpgradeCount = Mathf.Max(_elementalUpgradeCount,
                CountCategoryInInventory("elemental"));
        }
        if (category.Contains("summon") || itemId.StartsWith("summon_"))
        {
            _summonUpgradeCount = Mathf.Max(_summonUpgradeCount,
                CountCategoryInInventory("summon"));
        }
    }

    /// <summary>创建背包UI（按Tab查看）</summary>
    private void CreateInventoryUI()
    {
        var invObj = new GameObject("[InventoryUI]");
        _inventoryUI = invObj.AddComponent<InventoryUI>();
    }

    /// <summary>创建暂停菜单</summary>
    private void CreatePauseMenu()
    {
        if (_pauseMenuEventsSubscribed)
        {
            return;
        }

        var pauseObj = new GameObject("[PauseMenu]");
        _pauseMenu = pauseObj.AddComponent<PauseMenuUI>();
        _pauseMenu.ConfigureBattleTimeController(_battleTimeController);
        _pauseMenu.OnResume += HandleResume;
        _pauseMenu.OnBackToMenu += HandleBackToMenu;
        _pauseMenu.OnSettings += HandleSettings;
        _pauseMenuEventsSubscribed = true;
    }

    private void HandleBackToMenu()
    {
        _isPaused = false;
        _isInventoryOpen = false;
        OnboardingHost.ExistingInstance?.ClearBattleSuspensions();
        OnboardingHost.ExistingInstance?.EndBattleRun();
        LoadingScreen.Instance.Show();
        SceneTransitionManager.Instance.GoToMainMenu();
    }

    private void HandleResume()
    {
        _isPaused = false;
        OnboardingHost.ExistingInstance?.SetSuspended("pause", false);
    }

    private void HandleSettings()
    {
        SettingsUI.Show();
    }

    private void OnDestroy()
    {
        if (_battleRunController != null)
        {
            _battleRunController.Dispose();
        }

        if (_waveSpawner != null)
        {
            _waveSpawner.Dispose();
        }

        UnsubscribeSceneListeners();
    }

    private void UnsubscribeSceneListeners()
    {
        if (StyleManager.ExistingInstance != null)
        {
            StyleManager.ExistingInstance.OnStyleChanged -= HandleStyleChanged;
        }

        if (_waveSpawner != null)
        {
            _waveSpawner.OnWaveCleared -= HandleWaveCleared;
        }

        if (_combatEventsSubscribed)
        {
            CombatEvents.OnPlayerDeath -= HandlePlayerDeath;
            CombatEvents.OnEnemyDeath -= HandleEnemyDeath;
            _combatEventsSubscribed = false;
        }

        if (_playerHpSubscribed)
        {
            if (_playerStats != null)
            {
                _playerStats.OnHpChanged -= HandlePlayerHpChanged;
            }
            _playerHpSubscribed = false;
        }

        if (_onboardingAutomationSubscribed)
        {
            if (OnboardingHost.ExistingInstance != null)
            {
                OnboardingHost.ExistingInstance.OnAutomationResumed -= HandleAutomationResumed;
            }
            _onboardingAutomationSubscribed = false;
        }

        if (_inventoryEventSubscribed)
        {
            if (_inventory != null)
            {
                _inventory.OnItemChanged -= HandleInventoryItemChanged;
            }
            _inventoryEventSubscribed = false;
        }

        if (_pauseMenuEventsSubscribed)
        {
            if (_pauseMenu != null)
            {
                _pauseMenu.OnResume -= HandleResume;
                _pauseMenu.OnBackToMenu -= HandleBackToMenu;
                _pauseMenu.OnSettings -= HandleSettings;
            }
            _pauseMenuEventsSubscribed = false;
        }
    }

    private void Update()
    {
        if (!BattleHotkeysEnabled || _inputMediator == null) return;

        // 暂停菜单切换
        if (_inputMediator.PausePressed)
        {
            TogglePause();
        }

        // 背包切换
        if (_inputMediator.InventoryPressed)
        {
            ToggleInventory();
        }
    }

    private void TogglePause()
    {
        _isPaused = !_isPaused;

        if (_pauseMenu != null)
        {
            if (_isPaused)
            {
                _pauseMenu.Show();
            }
            else
            {
                _pauseMenu.Hide();
            }
        }

        OnboardingHost.ExistingInstance?.SetSuspended("pause", _isPaused);
    }

    private void ToggleInventory()
    {
        _isInventoryOpen = !_isInventoryOpen;

        if (_inventoryUI != null)
        {
            if (_isInventoryOpen)
            {
                _inventoryUI.Show();
            }
            else
            {
                _inventoryUI.Hide();
            }
        }

        OnboardingHost.ExistingInstance?.SetSuspended("inventory", _isInventoryOpen);
    }

    int CountCategoryInInventory(string category)
    {
        if (string.IsNullOrEmpty(category) || Inventory.Instance == null) return 0;
        string prefix = category.Length >= 4 ? category.Substring(0, 4) : category;
        int count = 0;
        for (int i = 0; i < Inventory.Instance.Count; i++)
        {
            var item = Inventory.Instance.Items[i];
            if (item != null && (item.category == category ||
                (!string.IsNullOrEmpty(item.id) && item.id.StartsWith(prefix))))
                count++;
        }
        return count;
    }

    /// <summary>将天赋树加成应用到玩家</summary>
    private void ApplyTalentBonuses()
    {
        var stats = _player.GetComponent<CharacterStats>();
        if (stats != null)
        {
            TalentManager.Instance.ApplyToPlayer(stats);
        }
    }
}
