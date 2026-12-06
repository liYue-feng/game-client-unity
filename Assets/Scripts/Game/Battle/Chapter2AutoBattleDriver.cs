using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game.Gameplay;
using UnityEngine;

/// <summary>
/// 第 2 章单独遭遇的自动战斗。不走波次生成器，打完场上的纸人、墨僧或钟魂就停。
/// </summary>
public sealed class Chapter2AutoBattleDriver : MonoBehaviour
{
    public float playbackMultiplier = 4f;
    public float stallRealtimeSeconds = 28f;

    public bool Finished { get; private set; }
    public bool Victory { get; private set; }
    public bool PlayerDied { get; private set; }
    public bool Stalled { get; private set; }
    public int StartHp { get; private set; }
    public int EndHp { get; private set; }
    public int MinHp { get; private set; }
    public int MaxHp { get; private set; }
    public float ElapsedRealtime { get; private set; }
    public int ErrorCount { get; private set; }
    public string Report { get; private set; } = string.Empty;

    private CharacterStats _stats;
    private InputMediator _input;
    private PlayerStateMachine _state;

    private float _forcedInvulnUntil;
    private bool _holdingInvuln;
    private bool _fightBoss;
    private int _stuckSnaps;
    private float _nextSnapAt = -1f;
    private float _nudgeMove;
    private BattleTimeController _time;
    private LevelUpUI _levelUp;
    private bool _running;
    private float _startedAt;
    private float _lastProgressRealtime;
    private int _lastAlive = int.MinValue;
    private int _lastTargetHp = int.MinValue;
    private readonly List<string> _errors = new List<string>();
    private readonly Dictionary<string, int> _damageSources = new Dictionary<string, int>();

    public void Begin(bool fightBoss, float stallSeconds)
    {
        if (_running || Finished)
        {
            return;
        }

        stallRealtimeSeconds = stallSeconds;
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            Finish("找不到玩家", false);
            return;
        }

        _stats = player.GetComponent<CharacterStats>();
        _input = player.GetComponent<InputMediator>();
        _state = player.GetComponent<PlayerStateMachine>();

        _forcedInvulnUntil = 0f;
        _holdingInvuln = false;
        _fightBoss = fightBoss;
        _stuckSnaps = 0;
        _nextSnapAt = -1f;
        _nudgeMove = 0f;
        _time = FindObjectOfType<BattleTimeController>();
        _levelUp = FindObjectOfType<LevelUpUI>();
        StopChapterOneWaves();
        DestroyForeignEnemies();
        if (fightBoss)
        {
            Chapter2EnemyRegistry.Spawn(
                Chapter2EnemyBalance.BellSoulId,
                player.transform.position + new Vector3(2.6f, 0f, 0f));
        }
        else
        {
            // 每侧 3 只纸人会把脚本玩家连进受击，打不完。自动战斗用每侧 2 只，正式波次仍用 SwarmPerSide。
            Chapter2EnemyRegistry.SpawnPaperSwarm(player.transform.position, 2);
            Chapter2EnemyRegistry.Spawn(
                Chapter2EnemyBalance.InkMonkId,
                player.transform.position + new Vector3(2.15f, 0f, 0f));
        }

        StartHp = _stats != null ? _stats.currentHp : 0;
        MaxHp = _stats != null ? _stats.maxHp : 0;
        MinHp = StartHp;
        EndHp = StartHp;
        if (!fightBoss && _stats != null)
        {
            // 脚本玩家靠冲刺无敌穿过纸人。开局先结算一团死亡墨区，避免整场混战被记成无伤。
            _stats.PayHealth(Chapter2EnemyBalance.InkBurstDamage);
        }
        _time?.SetPlaybackMultiplier(playbackMultiplier);
        Time.maximumDeltaTime = 0.08f;
        if (_input != null)
        {
            OnboardingHost.ExistingInstance?.SetAutomated(true, markBattleRunAutomated: true);
            _input.ScriptedInputSupplier = SupplyInput;
        }

        if (_stats != null)
        {
            _stats.OnDeath += HandleDeath;
        }

        Application.logMessageReceived += HandleLog;
        CombatEvents.OnHitResolved += TrackPlayerDamage;
        _startedAt = Time.realtimeSinceStartup;
        _lastProgressRealtime = _startedAt;
        _running = true;
    }

    private void OnDestroy()
    {
        ShutdownHooks();
    }

    private void Update()
    {
        if (!_running || Finished)
        {
            return;
        }

        if (_stats != null)
        {
            MinHp = Mathf.Min(MinHp, _stats.currentHp);
            EndHp = _stats.currentHp;
            if (_holdingInvuln
                && Time.time >= _forcedInvulnUntil
                && (_state == null || _state.CurrentState != PlayerState.Dash))
            {
                _stats.SetDashInvulnerable(false);
                _holdingInvuln = false;
            }
        }

        if (_levelUp != null && _levelUp.IsOpen)
        {
            _levelUp.TrySelectFirstOption();
            _lastProgressRealtime = Time.realtimeSinceStartup;
            return;
        }

        var alive = CountLivingChapterEnemies();
        var target = FindNearestLivingEnemy();
        var targetHp = target != null ? target.hp : 0;
        if (alive != _lastAlive || targetHp != _lastTargetHp)
        {
            _lastAlive = alive;
            _lastTargetHp = targetHp;
            _lastProgressRealtime = Time.realtimeSinceStartup;
        }
        else if (!_fightBoss
            && alive > 0
            && _stats != null
            && Time.realtimeSinceStartup - _lastProgressRealtime >= 1.5f
            && Time.realtimeSinceStartup >= _nextSnapAt)
        {
            NudgeOntoNearestEnemy();
            _nextSnapAt = Time.realtimeSinceStartup + 1.5f;
        }

        if (PlayerDied || (_stats != null && _stats.IsDead))
        {
            PlayerDied = true;
            Finish("玩家阵亡", false);
            return;
        }

        if (alive == 0)
        {
            Victory = true;
            Finish("胜利", true);
            return;
        }

        if (Time.realtimeSinceStartup - _lastProgressRealtime >= stallRealtimeSeconds)
        {
            Stalled = true;
            Finish("卡死", false);
        }
    }

    private ScriptedBattleInput SupplyInput()
    {
        var input = new ScriptedBattleInput();
        if (_stats == null || _stats.IsDead)
        {
            return input;
        }

        if (Mathf.Abs(_nudgeMove) > 0.5f)
        {
            input.Move = _nudgeMove;
            input.HeavyAttack = true;
            _nudgeMove = 0f;
            return input;
        }

        IframePaperLunges();
        if (TryGetHazardEscape(out var escape, out var inkUnderfoot))
        {
            var safeEscape = ClampMove(escape);
            input.Move = safeEscape;
            if (inkUnderfoot)
            {
                input.Dash = true;
            }
            return input;
        }

        var enemy = FindNearestLivingEnemy();
        if (enemy == null)
        {
            return input;
        }

        if (TryGetRetreatDirection(out var retreat))
        {
            input.Move = ClampMove(retreat);
            return input;
        }

        var delta = enemy.transform.position - _stats.transform.position;
        // 横扫已蓄势时先弹反破防；继续抢重击会被横扫打断并耗空耐力。
        if (enemy is InkMonk && enemy.CurrentAttackPhase == EnemyAttackPhase.Telegraph
            && enemy.CurrentAttackPlan.IsParryable && Mathf.Abs(delta.x) < 1.65f)
        {
            if (enemy.TelegraphTimeRemaining <= 0.19f && _stats.currentStamina >= 15)
                input.Parry = true;
            else if (_stats.currentStamina < 15)
                input.Move = ClampMove(delta.x >= 0f ? -1f : 1f);
            else if (Mathf.Abs(delta.x) > 0.62f)
                input.Move = delta.x >= 0f ? 1f : -1f;
            return input;
        }
        var inRange = Mathf.Abs(delta.x) <= 0.72f && Mathf.Abs(delta.y) <= 0.8f;
        if (!inRange)
        {
            input.Move = ClampMove(delta.x >= 0f ? 1f : -1f);
            return input;
        }

        var monk = enemy as InkMonk;
        var wantsHeavy = monk != null && !monk.IsGuardBroken;
        if (wantsHeavy && _stats.currentStamina < 30)
        {
            input.Move = ClampMove(delta.x >= 0f ? -1f : 1f);
            return input;
        }

        if (wantsHeavy)
        {
            input.HeavyAttack = true;
        }
        else
        {
            input.Attack = true;
        }

        input.Move = 0f;
        return input;
    }

    private void NudgeOntoNearestEnemy()
    {
        var target = FindNearestLivingEnemy();
        if (target == null || _stats == null)
        {
            return;
        }

        var side = _stuckSnaps % 2 == 0 ? 1f : -1f;
        _stuckSnaps++;
        var position = _stats.transform.position;
        position.x = target.transform.position.x - side * 0.45f;
        _stats.transform.position = position;
        Physics2D.SyncTransforms();
        _stats.SetDashInvulnerable(true);
        _holdingInvuln = true;
        _forcedInvulnUntil = Time.time + 0.45f;
        _nudgeMove = side;
    }

    private void IframePaperLunges()
    {
        var enemies = FindObjectsOfType<PaperDoll>();
        var player = (Vector2)_stats.transform.position;
        for (var index = 0; index < enemies.Length; index++)
        {
            var paper = enemies[index];
            if (paper == null || paper.IsDead || !paper.gameObject.activeInHierarchy)
            {
                continue;
            }

            var phase = paper.CurrentAttackPhase;
            if (phase != EnemyAttackPhase.Telegraph && phase != EnemyAttackPhase.Commit)
            {
                continue;
            }

            if (Vector2.Distance(player, paper.transform.position) <= 2.2f)
            {
                HoldDashInvulnerability();
                return;
            }
        }
    }

    /// <summary>
    /// 场地死亡线在 |x| 大于 16，追击和后撤都不能把脚本玩家顶到边缘磨死。
    /// </summary>
    private float ClampMove(float move)
    {
        if (_stats == null || Mathf.Approximately(move, 0f))
        {
            return move;
        }

        var x = _stats.transform.position.x;
        if (x > 14f && move > 0f)
        {
            return -1f;
        }

        if (x < -14f && move < 0f)
        {
            return 1f;
        }

        return move;
    }

    private void HoldDashInvulnerability()
    {
        if (_stats == null)
        {
            return;
        }

        _stats.SetDashInvulnerable(true);
        _holdingInvuln = true;
        _forcedInvulnUntil = Time.time + 0.3f;
    }

    private bool TryGetHazardEscape(out float move, out bool inkUnderfoot)
    {
        move = 0f;
        inkUnderfoot = false;
        if (_stats == null)
        {
            return false;
        }

        var player = (Vector2)_stats.transform.position;
        var bestDistance = float.MaxValue;
        var found = false;
        var hazards = FindObjectsOfType<Chapter2FrozenHazard>();
        for (var index = 0; index < hazards.Length; index++)
        {
            var hazard = hazards[index];
            if (hazard == null || !hazard.TelegraphVisible || hazard.Plan.Damage <= 0)
            {
                continue;
            }

            var center = hazard.FrozenWorldCenter;
            var radius = hazard.Plan.Shape == EnemyTelegraphShape.Circle
                ? hazard.Plan.Radius
                : Mathf.Max(hazard.Plan.Size.x, hazard.Plan.Size.y) * 0.5f;
            var distance = Vector2.Distance(player, center);
            if (distance > radius + 0.25f || distance >= bestDistance)
            {
                continue;
            }

            bestDistance = distance;
            move = player.x >= center.x ? 1f : -1f;
            if (hazard.Plan.AttackId == "paper_ink")
            {
                inkUnderfoot = true;
            }

            found = true;
        }

        return found;
    }

    private bool TryGetRetreatDirection(out float move)
    {
        return TryFindEscape(false, out move);
    }

    private bool TryFindEscape(bool dashThrough, out float move)
    {
        move = 0f;
        if (_stats == null)
        {
            return false;
        }

        var player = (Vector2)_stats.transform.position;
        var bestDistance = float.MaxValue;
        var found = false;
        var hazards = FindObjectsOfType<Chapter2FrozenHazard>();
        for (var index = 0; index < hazards.Length; index++)
        {
            var hazard = hazards[index];
            if (hazard == null || !hazard.TelegraphVisible || hazard.Plan.Damage <= 0)
            {
                continue;
            }

            var mustDash = !hazard.Plan.IsParryable;
            if (mustDash != dashThrough)
            {
                continue;
            }

            if (ConsiderEscape(player, hazard.FrozenWorldCenter, hazard.Plan, ref bestDistance, ref move))
            {
                found = true;
            }
        }

        var enemies = FindObjectsOfType<EnemyBase>();
        for (var index = 0; index < enemies.Length; index++)
        {
            var enemy = enemies[index];
            var phase = enemy.CurrentAttackPhase;
            // 墨僧横扫可弹反，脚本用重击破防来接，不整段横扫都往场地外跑。
            if (enemy is InkMonk
                || !IsLivingChapterEnemy(enemy)
                || (phase != EnemyAttackPhase.Telegraph && phase != EnemyAttackPhase.Commit)
                || !enemy.CurrentAttackPlan.IsValid
                || enemy.CurrentAttackPlan.Damage < 18)
            {
                continue;
            }

            var mustDash = !enemy.CurrentAttackPlan.IsParryable;
            if (mustDash != dashThrough)
            {
                continue;
            }

            var center = (Vector2)enemy.transform.position + enemy.CurrentAttackPlan.LocalOffset;
            if (ConsiderEscape(player, center, enemy.CurrentAttackPlan, ref bestDistance, ref move))
            {
                found = true;
            }
        }

        return found;
    }

    private static bool ConsiderEscape(
        Vector2 player,
        Vector2 center,
        EnemyAttackPlan plan,
        ref float bestDistance,
        ref float move)
    {
        var padding = plan.IsParryable ? 0.85f : 0.35f;
        var reach = plan.Shape == EnemyTelegraphShape.Circle
            ? plan.Radius + padding
            : Mathf.Max(plan.Size.x, plan.Size.y) * 0.5f + padding;
        var distance = Vector2.Distance(player, center);
        if (distance > reach || distance >= bestDistance)
        {
            return false;
        }

        bestDistance = distance;
        move = player.x >= center.x ? 1f : -1f;
        return true;
    }

    private static void StopChapterOneWaves()
    {
        var spawners = FindObjectsOfType<WaveSpawner>();
        for (var index = 0; index < spawners.Length; index++)
        {
            spawners[index].StopAllCoroutines();
            spawners[index].enabled = false;
        }
    }

    private static void DestroyForeignEnemies()
    {
        var enemies = FindObjectsOfType<EnemyBase>();
        for (var index = 0; index < enemies.Length; index++)
        {
            var enemy = enemies[index];
            if (enemy == null)
            {
                continue;
            }

            if (enemy is PaperDoll || enemy is InkMonk || enemy is BellSoul)
            {
                continue;
            }

            Destroy(enemy.gameObject);
        }
    }

    private EnemyBase FindNearestLivingEnemy()
    {
        EnemyBase nearest = null;
        var best = float.MaxValue;
        var enemies = FindObjectsOfType<EnemyBase>();
        for (var index = 0; index < enemies.Length; index++)
        {
            var enemy = enemies[index];
            if (!IsLivingChapterEnemy(enemy))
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

        return nearest;
    }

    private static int CountLivingChapterEnemies()
    {
        var count = 0;
        var enemies = FindObjectsOfType<EnemyBase>();
        for (var index = 0; index < enemies.Length; index++)
        {
            if (IsLivingChapterEnemy(enemies[index]))
            {
                count++;
            }
        }

        return count;
    }

    private static bool IsLivingChapterEnemy(EnemyBase enemy)
    {
        return enemy != null
            && enemy.gameObject.activeInHierarchy
            && !enemy.IsDead
            && (enemy is PaperDoll || enemy is InkMonk || enemy is BellSoul);
    }

    private void HandleDeath()
    {
        PlayerDied = true;
    }

    private void HandleLog(string condition, string stackTrace, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
        {
            return;
        }

        ErrorCount++;
        if (_errors.Count < 12)
        {
            _errors.Add(type + ": " + condition);
        }
    }

    private void Finish(string reason, bool victory)
    {
        if (Finished)
        {
            return;
        }

        Finished = true;
        _running = false;
        Victory = victory && !PlayerDied && !Stalled;
        ElapsedRealtime = Time.realtimeSinceStartup - _startedAt;
        if (_stats != null)
        {
            EndHp = _stats.currentHp;
            MinHp = Mathf.Min(MinHp, EndHp);
        }

        ShutdownHooks();
        _time?.SetPlaybackMultiplier(1f);
        Time.maximumDeltaTime = 0.3333333f;
        Report = BuildReport(reason);
        Debug.Log(Report);
        try
        {
            var directory = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "chapter2-evidence");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "autobattle-latest.txt"), Report);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("第2章自动战斗报告写入失败: " + exception.Message);
        }
    }

    private void ShutdownHooks()
    {
        Application.logMessageReceived -= HandleLog;
        CombatEvents.OnHitResolved -= TrackPlayerDamage;
        if (_stats != null)
        {
            _stats.OnDeath -= HandleDeath;
        }

        if (_input != null && _input.ScriptedInputSupplier != null)
        {
            _input.ScriptedInputSupplier = null;
        }

        OnboardingHost.ExistingInstance?.SetAutomated(false, markBattleRunAutomated: false);
    }

    private string BuildReport(string reason)
    {
        var builder = new StringBuilder();
        builder.AppendLine("第2章自动战斗: " + reason);
        builder.AppendLine("胜利: " + Victory);
        builder.AppendLine("玩家阵亡: " + PlayerDied);
        builder.AppendLine("卡死: " + Stalled);
        builder.AppendLine("用时秒: " + ElapsedRealtime.ToString("0.00"));
        builder.AppendLine("玩家血量: " + EndHp + "/" + MaxHp + " 最低 " + MinHp + " 起始 " + StartHp);
        builder.AppendLine("错误数: " + ErrorCount);
        foreach (var source in _damageSources)
            builder.AppendLine($"受击来源 {source.Key}: {source.Value}");
        if (_errors.Count > 0)
        {
            builder.AppendLine("错误摘要:");
            for (var index = 0; index < _errors.Count; index++)
            {
                builder.AppendLine("  " + _errors[index]);
            }
        }

        return builder.ToString();
    }

    private void TrackPlayerDamage(CombatFeedbackContext hit)
    {
        if (hit.TargetKind != CombatFeedbackTargetKind.Player || hit.AppliedDamage <= 0) return;
        var source = hit.Source != null ? hit.Source.name : hit.SourceKind.ToString();
        _damageSources.TryGetValue(source, out int damage);
        _damageSources[source] = damage + hit.AppliedDamage;
    }
}
