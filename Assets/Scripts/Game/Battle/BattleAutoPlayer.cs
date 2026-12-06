using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game.Gameplay;
using UnityEngine;

public enum BattleAutoPlayStyle
{
    Perfect = 0,
    Normal = 1
}

/// <summary>
/// 回归用自动游玩。Perfect 贴近后稳定攻击；Normal 使用普通玩家参数。
/// 不进入正式战斗搭建，只由 PlayMode 测试挂上。
/// </summary>
public sealed class BattleAutoPlayer : MonoBehaviour
{
    // 命中距离内相近目标的轻微碰撞位移不应不断重置反应延迟。
    private const float NormalTargetSwitchMargin = 0.10f;
    public float playbackMultiplier = 4f;
    public float stallRealtimeSeconds = 40f;
    public BattleAutoPlayStyle style = BattleAutoPlayStyle.Perfect;
    public int randomSeed = 1;

    public bool Finished { get; private set; }
    public bool Stalled { get; private set; }
    public bool Victory { get; private set; }
    public bool PlayerDied { get; private set; }
    public int DeathWaveNumber { get; private set; }
    public int HighestWaveNumber { get; private set; }
    public int ErrorCount { get; private set; }
    public bool StyleRoundSucceeded { get; private set; }
    public string StyleRoundNote { get; private set; } = "未执行";
    public string Report { get; private set; } = string.Empty;
    public int RemainingHp => _stats != null ? _stats.currentHp : 0;
    public int MaxHp => _stats != null ? _stats.maxHp : 0;
    public float ElapsedRealtime { get; private set; }
    public float ElapsedGameTime { get; private set; }

    private CharacterStats _stats;
    private InputMediator _input;
    private PlayerStateMachine _state;
    private WaveSpawner _spawner;
    private BattleRunController _run;
    private BattleTimeController _time;
    private LevelUpUI _levelUp;
    private float _startedRealtime;
    private float _startedGameTime;
    private float _lastProgressRealtime;
    private NormalPlayerBrain _normalBrain;
    private EnemyBase _normalTarget;
    private int _lastAlive = int.MinValue;
    private int _lastWave = int.MinValue;
    private int _lastEnemyHp = int.MinValue;
    private readonly List<string> _errors = new List<string>();
    private float _nextDashRealtime;
    private int _levelUpCount;

    private void OnEnable()
    {
        Application.logMessageReceived += HandleLog;
        OnboardingHost.ExistingInstance?.SetAutomated(true, markBattleRunAutomated: true);
    }

    private void OnDisable()
    {
        Application.logMessageReceived -= HandleLog;
    }

    private void Start()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            _stats = player.GetComponent<CharacterStats>();
            _input = player.GetComponent<InputMediator>();
            _state = player.GetComponent<PlayerStateMachine>();
        }

        _spawner = FindObjectOfType<WaveSpawner>();
        _run = FindObjectOfType<BattleRunController>();
        _time = FindObjectOfType<BattleTimeController>();
        _levelUp = FindObjectOfType<LevelUpUI>();
        _time?.SetPlaybackMultiplier(playbackMultiplier);
        // 限制单帧模拟长度，避免批量模式下高速播放把角色打穿地面。
        Time.maximumDeltaTime = 0.08f;
        if (_input != null)
        {
            OnboardingHost.ExistingInstance?.SetAutomated(true, markBattleRunAutomated: true);
            _input.ScriptedInputSupplier = SupplyInput;
        }

        if (_stats != null)
        {
            _stats.OnDeath += HandleDeath;
            _stats.OnLevelUp += HandleLevelUp;
        }

        if (_spawner != null)
        {
            _spawner.OnWaveStarted += HandleWaveStarted;
            NoteWave(Mathf.Max(0, _spawner.CurrentWaveIndex));
        }

        _startedRealtime = Time.realtimeSinceStartup;
        _startedGameTime = Time.time;
        _lastProgressRealtime = _startedRealtime;
    }

    private void OnDestroy()
    {
        if (_stats != null)
        {
            _stats.OnDeath -= HandleDeath;
        }

        if (_spawner != null)
        {
            _spawner.OnWaveStarted -= HandleWaveStarted;
        }

        if (_input != null && _input.ScriptedInputSupplier != null)
        {
            _input.ScriptedInputSupplier = null;
        }

        OnboardingHost.ExistingInstance?.SetAutomated(false, markBattleRunAutomated: false);
    }

    private void HandleWaveStarted(int waveIndex, int totalWaves)
    {
        NoteWave(waveIndex);
        _lastProgressRealtime = Time.realtimeSinceStartup;
    }

    private void HandleDeath()
    {
        PlayerDied = true;
        DeathWaveNumber = _spawner != null ? DisplayWave(_spawner.CurrentWaveIndex) : HighestWaveNumber;
    }

    private ScriptedBattleInput SupplyInput()
    {
        if (style == BattleAutoPlayStyle.Normal)
        {
            return SupplyNormal();
        }

        return SupplyPerfect();
    }

    private ScriptedBattleInput SupplyNormal()
    {
        if (_normalBrain == null)
        {
            _normalBrain = new NormalPlayerBrain(randomSeed);
        }

        var input = new ScriptedBattleInput();
        if (_stats == null || _stats.IsDead)
        {
            return input;
        }

        var enemy = FindNearestLivingEnemy(_normalTarget, NormalTargetSwitchMargin);
        _normalTarget = enemy;
        if (enemy == null)
        {
            _normalBrain.Decide(default);
            return input;
        }

        var command = _normalBrain.Decide(new AutoplaySense
        {
            HasThreat = true,
            ThreatId = enemy.GetInstanceID(),
            DeltaX = enemy.transform.position.x - _stats.transform.position.x,
            DeltaY = enemy.transform.position.y - _stats.transform.position.y,
            Stimulus = ClassifyStimulus(enemy),
            Now = Time.time,
            Swinging = IsSwinging()
        });
        input.Move = command.Move;
        input.Attack = command.Attack;
        input.Dash = command.Dash;
        input.Parry = command.Parry;
        // 普通玩家可以从一次成功格挡反馈识别墨僧，随后尝试正式重击破防。
        if (input.Attack && enemy is InkMonk monk && !monk.IsGuardBroken && monk.BlockFeedbackCount > 0
            && Mathf.Abs(enemy.transform.position.x - _stats.transform.position.x) <= NormalPlayerProfile.Default.HitRangeX
            && _stats.currentStamina >= 30)
        {
            input.Attack = false;
            input.HeavyAttack = true;
        }
        return input;
    }

    private static AutoplayStimulus ClassifyStimulus(EnemyBase enemy)
    {
        if (enemy is Archer)
        {
            return AutoplayStimulus.Ranged;
        }

        if (enemy.CurrentAttackPhase != EnemyAttackPhase.Telegraph)
        {
            return AutoplayStimulus.Melee;
        }

        var plan = enemy.CurrentAttackPlan;
        var wide = enemy is Boss
            || plan.Shape == EnemyTelegraphShape.Circle
            || (plan.Shape == EnemyTelegraphShape.Box && plan.Size.x >= 1.3f);
        return wide ? AutoplayStimulus.WideTelegraph : AutoplayStimulus.MeleeTelegraph;
    }

    private ScriptedBattleInput SupplyPerfect()
    {
        var input = new ScriptedBattleInput();
        if (_stats == null || _stats.IsDead)
        {
            return input;
        }

        var enemy = FindNearestLivingEnemy();
        if (enemy == null)
        {
            return input;
        }

        var dx = enemy.transform.position.x - _stats.transform.position.x;
        var dy = enemy.transform.position.y - _stats.transform.position.y;
        var absX = Mathf.Abs(dx);
        // 攻击盒中心在身前 0.5、半宽 0.3，停在 1.05 会整段空挥。
        var inRange = absX <= 0.72f && Mathf.Abs(dy) <= 0.8f;
        var hpRatio = _stats.maxHp <= 0 ? 1f : (float)_stats.currentHp / _stats.maxHp;
        var swinging = IsSwinging();
        if (!swinging && enemy.CurrentAttackPhase == EnemyAttackPhase.Telegraph && absX < 2.4f)
        {
            if (enemy.TelegraphTimeRemaining > 0.18f)
            {
                if (!inRange && enemy.CurrentAttackPlan.IsParryable) input.Move = dx >= 0f ? 1f : -1f;
                return input;
            }
            if (enemy.CurrentAttackPlan.IsParryable && _stats.currentStamina >= 15)
            {
                input.Parry = true;
                return input;
            }
            if (_stats.currentStamina >= 25)
            {
                input.Dash = true;
                input.Move = dx >= 0f ? -1f : 1f;
                return input;
            }
        }
        if (!swinging
            && hpRatio < 0.55f
            && absX < 2.6f
            && Time.realtimeSinceStartup >= _nextDashRealtime)
        {
            input.Dash = true;
            input.Move = dx >= 0f ? -1f : 1f;
            _nextDashRealtime = Time.realtimeSinceStartup + 0.75f;
            return input;
        }

        if (inRange)
        {
            input.HeavyAttack = enemy is InkMonk monk && !monk.IsGuardBroken && _stats.currentStamina >= 30;
            input.Attack = !input.HeavyAttack;
            return input;
        }

        input.Move = dx >= 0f ? 1f : -1f;
        return input;
    }

    void RunStyleRound()
    {
        if (_stats == null)
        {
            StyleRoundNote = "没有玩家";
            return;
        }

        var styles = StyleManager.ExistingInstance;
        if (styles == null)
        {
            StyleRoundNote = "没有 StyleManager";
            return;
        }

        PlayerPrefs.SetInt(StyleUnlockStore.LastStyleKey, (int)CombatStyleID.Blade);
        styles.PrepareForBattle();
        StyleUnlockStore.SetOfflineGold(StyleUnlockStore.UnlockGoldCost);
        if (!StyleUnlockStore.TryUnlock(CombatStyleID.Poison, out var reason))
        {
            StyleRoundNote = "解锁毒失败: " + reason;
            return;
        }

        if (!styles.SwitchStyle(CombatStyleID.Poison))
        {
            StyleRoundNote = "切换毒失败";
            return;
        }

        styles.AddSpecialResource(9999);
        bool used = styles.TryUseSpecial(_stats.gameObject);
        bool cloud = GameObject.Find("PoisonCloud") != null;
        StyleRoundSucceeded = used && cloud;
        StyleRoundNote = StyleRoundSucceeded ? "已切到毒并放出毒雾" : "特殊技能未生效";
    }

    private bool IsSwinging()
    {
        if (_state == null)
        {
            return false;
        }

        return _state.CurrentState == PlayerState.Attack1
            || _state.CurrentState == PlayerState.Attack2
            || _state.CurrentState == PlayerState.Attack3
            || _state.CurrentState == PlayerState.HeavyAttack;
    }

    private void NoteWave(int waveIndex)
    {
        HighestWaveNumber = Mathf.Max(HighestWaveNumber, DisplayWave(waveIndex));
    }

    private int DisplayWave(int waveIndex)
    {
        var number = waveIndex + 1;
        if (_spawner != null && _spawner.TotalWaves > 0)
        {
            number = Mathf.Min(number, _spawner.TotalWaves);
        }

        return Mathf.Max(1, number);
    }

    private EnemyBase FindNearestLivingEnemy(EnemyBase previous = null, float switchMargin = 0f)
    {
        if (_stats == null)
        {
            return null;
        }

        EnemyBase nearest = null;
        var best = float.MaxValue;
        var enemies = FindObjectsOfType<EnemyBase>();
        for (var index = 0; index < enemies.Length; index++)
        {
            var enemy = enemies[index];
            if (enemy == null || !enemy.gameObject.activeInHierarchy || enemy.IsDead)
            {
                continue;
            }

            var distance = Vector2.Distance(_stats.transform.position, enemy.transform.position);
            if (distance < best)
            {
                best = distance;
                nearest = enemy;
            }
        }

        if (previous != null && previous.gameObject.activeInHierarchy && !previous.IsDead
            && Vector2.Distance(_stats.transform.position, previous.transform.position) <= best + switchMargin)
        {
            return previous;
        }

        return nearest;
    }

    private void Update()
    {
        if (Finished)
        {
            return;
        }

        // 普通玩家校准不能由测试探针免费解锁流派、充满资源或改变构筑。
        if (style == BattleAutoPlayStyle.Perfect && !StyleRoundSucceeded && StyleRoundNote == "未执行")
        {
            RunStyleRound();
        }

        if (_levelUp != null && _levelUp.IsOpen)
        {
            _levelUp.TrySelectFirstOption();
            _lastProgressRealtime = Time.realtimeSinceStartup;
            return;
        }

        var alive = _spawner != null ? _spawner.AliveEnemyCount : 0;
        var wave = _spawner != null ? _spawner.CurrentWaveIndex : 0;
        var nearest = FindNearestLivingEnemy();
        var enemyHp = nearest != null ? nearest.hp : int.MinValue;
        if (alive != _lastAlive || wave != _lastWave || enemyHp != _lastEnemyHp)
        {
            _lastAlive = alive;
            _lastWave = wave;
            _lastEnemyHp = enemyHp;
            _lastProgressRealtime = Time.realtimeSinceStartup;
            NoteWave(wave);
        }

        if (_run != null && _run.State == Game.Gameplay.BattleRunState.Victory)
        {
            Victory = true;
            Finish("胜利");
            return;
        }

        if (PlayerDied || (_run != null && _run.State == Game.Gameplay.BattleRunState.Defeat))
        {
            PlayerDied = true;
            if (DeathWaveNumber <= 0)
            {
                DeathWaveNumber = DisplayWave(wave);
            }

            Finish("玩家阵亡");
            return;
        }

        if (alive > 0 && Time.realtimeSinceStartup - _lastProgressRealtime >= stallRealtimeSeconds)
        {
            Stalled = true;
            Finish("卡死");
        }
    }

    private void Finish(string reason)
    {
        if (Finished)
        {
            return;
        }

        Finished = true;
        ElapsedRealtime = Mathf.Max(0f, Time.realtimeSinceStartup - _startedRealtime);
        ElapsedGameTime = Mathf.Max(0f, Time.time - _startedGameTime);
        if (_input != null)
        {
            _input.ScriptedInputSupplier = null;
        }

        OnboardingHost.ExistingInstance?.SetAutomated(false, markBattleRunAutomated: false);

        _time?.SetPlaybackMultiplier(1f);
        Time.maximumDeltaTime = 0.3333333f;
        Report = BuildReport(reason);
        Debug.Log(Report);
        try
        {
            var directory = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "autoplay-latest.txt"), Report);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("自动游玩报告写入失败: " + exception.Message);
        }
    }

    private string BuildReport(string reason)
    {
        var builder = new StringBuilder();
        builder.AppendLine("自动游玩结果: " + reason);
        builder.AppendLine("机器人: " + (style == BattleAutoPlayStyle.Normal ? "普通" : "完美"));
        builder.AppendLine("种子: " + randomSeed);
        builder.AppendLine("关卡: " + Game.Gameplay.LevelRunContext.SelectedLevel);
        builder.AppendLine("游戏用时: " + ElapsedGameTime.ToString("F1") + "s");
        builder.AppendLine("墙钟: " + ElapsedRealtime.ToString("F1") + "s");
        builder.AppendLine("卡死: " + Stalled);
        builder.AppendLine("胜利: " + Victory);
        builder.AppendLine("玩家阵亡: " + PlayerDied + " 波次: " + DeathWaveNumber);
        builder.AppendLine("到达波次: " + HighestWaveNumber);
        builder.AppendLine("当前波索引: " + (_spawner != null ? _spawner.CurrentWaveIndex.ToString() : "?"));
        builder.AppendLine("存活敌人数: " + (_spawner != null ? _spawner.AliveEnemyCount.ToString() : "?"));
        builder.AppendLine("玩家血量: " + (_stats != null ? _stats.currentHp + "/" + _stats.maxHp : "?"));
        builder.AppendLine("玩家位置: " + (_stats != null ? _stats.transform.position.ToString() : "?"));
        builder.AppendLine("升级次数: " + _levelUpCount);
        builder.AppendLine("最终等级: " + (_stats != null ? _stats.level.ToString() : "?"));
        builder.AppendLine("构筑: " + DescribeBuild());
        builder.AppendLine("流派回合: " + StyleRoundNote);
        builder.AppendLine("错误数: " + ErrorCount);
        if (Stalled || PlayerDied)
        {
            builder.AppendLine("存活敌人:");
            var enemies = FindObjectsOfType<EnemyBase>();
            foreach (var enemy in enemies)
            {
                if (enemy == null || !enemy.gameObject.activeInHierarchy || enemy.IsDead)
                {
                    continue;
                }

                builder.AppendLine(
                    "  " + enemy.GetType().Name
                    + " pos=" + enemy.transform.position
                    + " state=" + enemy.CurrentState
                    + " hp=" + enemy.hp + "/" + enemy.maxHp
                    + " enabled=" + enemy.enabled);
            }
        }

        if (_errors.Count > 0)
        {
            builder.AppendLine("错误摘要:");
            var shown = Mathf.Min(_errors.Count, 12);
            for (var index = 0; index < shown; index++)
            {
                builder.AppendLine("  " + _errors[index]);
            }
        }

        return builder.ToString();
    }

    private void HandleLevelUp(int newLevel)
    {
        _levelUpCount++;
    }

    private static string DescribeBuild()
    {
        var inventory = Inventory.ExistingInstance;
        if (inventory == null)
        {
            return "无";
        }

        var parts = new List<string>();
        for (int i = 0; i < inventory.Count; i++)
        {
            var item = inventory.Items[i];
            if (item == null)
            {
                continue;
            }

            parts.Add(item.displayName + " Lv." + item.currentLevel);
        }

        foreach (var weapon in inventory.Weapons)
        {
            parts.Add(weapon.Key + " Lv." + weapon.Value);
        }

        return parts.Count == 0 ? "无" : string.Join("，", parts);
    }

    private void HandleLog(string condition, string stackTrace, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
        {
            return;
        }

        ErrorCount++;
        if (_errors.Count < 20)
        {
            _errors.Add(type + ": " + condition);
        }
    }
}
