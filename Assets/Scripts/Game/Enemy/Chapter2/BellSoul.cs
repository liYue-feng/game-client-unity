using System.Collections;
using System.Collections.Generic;
using Game.Gameplay;
using UnityEngine;

/// <summary>
/// 钟魂。阶段一是震波和撞钟，生命严格低于一半后才下雨、召纸人。
/// 伤害几何在预警前冻结，冲锋位移不带走判定。
/// </summary>
public class BellSoul : EnemyBase
{
    private readonly List<Chapter2FrozenHazard> _liveHazards = new List<Chapter2FrozenHazard>();
    private int _patternCursor;
    private string _forcedAttackId;
    private string _committedAttackId;
    private Color _phaseOneColor = Color.white;

    public int CurrentPhase { get; private set; } = 1;
    public event System.Action<int> OnPhaseChanged;
    public System.Action<Vector3> SpawnPaperDoll { get; set; }

    protected override void ApplyArchetypeStats()
    {
        hp = Chapter2EnemyBalance.BellSoulMaxHp;
        maxHp = Chapter2EnemyBalance.BellSoulMaxHp;
        moveSpeed = Chapter2EnemyBalance.BellSoulMoveSpeed;
        damage = Chapter2EnemyBalance.BellSoulContactDamage;
        attackRange = Chapter2EnemyBalance.BellSoulAttackRange;
        chaseRange = Chapter2EnemyBalance.BellSoulChaseRange;
        telegraphDuration = Chapter2EnemyBalance.BellChargeTelegraphSeconds;
        attackDuration = Chapter2EnemyBalance.BellChargeCommitSeconds;
        isCurrentAttackParryable = true;
    }

    protected override void ResetSubclassState()
    {
        _patternCursor = 0;
        _forcedAttackId = null;
        _committedAttackId = null;
        _liveHazards.Clear();
        if (CurrentPhase != 1)
        {
            SetPhase(1);
        }
    }

    protected override void Update()
    {
        RefreshPhaseFromHealth();
        base.Update();
    }

    public void RefreshPhaseFromHealth()
    {
        var phase = Chapter2EnemyBalance.ResolveBellSoulPhase(hp, maxHp);
        if (phase != CurrentPhase)
        {
            SetPhase(phase);
        }
    }

    public void ForceNextAttack(string attackId)
    {
        _forcedAttackId = attackId;
    }

    protected override void UpdateIdle()
    {
        if (_player != null)
        {
            ChangeState(EnemyState.Chase);
        }
    }

    protected override void UpdatePatrol()
    {
        if (_player != null)
        {
            ChangeState(EnemyState.Chase);
        }
    }

    protected override bool TryStartPreparedAttack()
    {
        var started = base.TryStartPreparedAttack();
        if (started)
        {
            ArmPatternHazards(_committedAttackId);
        }

        return started;
    }

    protected override EnemyAttackPlan PrepareAttackPlan()
    {
        _committedAttackId = ConsumeAttackId();
        switch (_committedAttackId)
        {
            case "bell_charge":
                return Chapter2AttackPlans.BellCharge(
                    _facingDirection,
                    Chapter2EnemyBalance.BellChargeDamage);
            case "bell_rain":
                return Chapter2AttackPlans.BellRainCast();
            case "bell_summon":
                return Chapter2AttackPlans.BellSummonMark();
            default:
                _committedAttackId = "bell_wave";
                return Chapter2AttackPlans.BellWaveCast();
        }
    }

    protected override IEnumerator ExecuteAttackPlan(EnemyAttackPlan plan)
    {
        switch (plan.AttackId)
        {
            case "bell_charge":
                yield return MoveCharge();
                ResolvePlanHit(plan, CombatFeedbackStrength.Heavy);
                break;
            case "bell_summon":
                SummonPaperDolls();
                break;
        }
    }

    protected override void OnOwnedAttackCancelled()
    {
        for (var index = 0; index < _liveHazards.Count; index++)
        {
            var hazard = _liveHazards[index];
            if (hazard != null)
            {
                Destroy(hazard.gameObject);
            }
        }

        _liveHazards.Clear();
    }

    private string ConsumeAttackId()
    {
        if (!string.IsNullOrEmpty(_forcedAttackId))
        {
            var forced = _forcedAttackId;
            _forcedAttackId = null;
            return forced;
        }

        if (CurrentPhase <= 1)
        {
            var id = _patternCursor % 2 == 0 ? "bell_wave" : "bell_charge";
            _patternCursor++;
            return id;
        }

        var cycle = new[] { "bell_wave", "bell_charge", "bell_rain", "bell_summon" };
        var next = cycle[_patternCursor % cycle.Length];
        _patternCursor++;
        return next;
    }

    private void ArmPatternHazards(string attackId)
    {
        if (attackId == "bell_wave")
        {
            var distances = Chapter2EnemyBalance.WaveDistances;
            for (var index = 0; index < distances.Length; index++)
            {
                SpawnPulse(-1, distances[index], index * Chapter2EnemyBalance.WaveStepDelay);
                SpawnPulse(1, distances[index], index * Chapter2EnemyBalance.WaveStepDelay);
            }

            return;
        }

        if (attackId != "bell_rain" || _player == null)
        {
            if (attackId == "bell_rain")
            {
                SpawnRainAround(transform.position);
            }

            return;
        }

        SpawnRainAround(_player.position);
    }

    private void SpawnPulse(int direction, float distance, float delay)
    {
        var hazard = Chapter2FrozenHazard.Spawn(
            transform.position,
            Chapter2AttackPlans.BellWavePulse(
                direction,
                distance,
                Chapter2EnemyBalance.BellWaveDamage),
            0.12f,
            delay);
        _liveHazards.Add(hazard);
    }

    private void SpawnRainAround(Vector3 origin)
    {
        var offsets = Chapter2EnemyBalance.RainOffsets;
        for (var index = 0; index < offsets.Length; index++)
        {
            var position = origin + (Vector3)offsets[index];
            position.x = Mathf.Clamp(position.x, -12f, 12f);
            var hazard = Chapter2FrozenHazard.Spawn(
                position,
                Chapter2AttackPlans.BellRainDrop(Chapter2EnemyBalance.BellRainDamage),
                0.2f,
                0f);
            _liveHazards.Add(hazard);
        }
    }

    private void SummonPaperDolls()
    {
        var count = Chapter2EnemyBalance.BellSummonCount;
        for (var index = 0; index < count; index++)
        {
            var side = index % 2 == 0 ? -1f : 1f;
            var slot = 1 + index / 2;
            var x = Mathf.Clamp(transform.position.x + side * (1.8f + slot * 0.85f), -12f, 12f);
            var position = new Vector3(x, transform.position.y, 0f);
            if (SpawnPaperDoll != null) SpawnPaperDoll(position);
            else Chapter2EnemyRegistry.Spawn(Chapter2EnemyBalance.PaperDollId, position);
        }
    }

    protected override void UpdateAttack()
    {
        if (CurrentAttackPlan.IsValid && CurrentAttackPlan.AttackId == "bell_charge")
        {
            return;
        }

        base.UpdateAttack();
    }

    private IEnumerator MoveCharge()
    {
        var elapsed = 0f;
        const float duration = 0.3f;
        while (elapsed < duration && CurrentAttackPhase == EnemyAttackPhase.Commit)
        {
            var speed = Mathf.Abs(transform.position.x) > 13f
                ? 0f
                : _facingDirection * Chapter2EnemyBalance.BellChargeSpeed;
            _rb.velocity = new Vector2(speed, 0f);
            yield return null;
            elapsed += Time.deltaTime;
        }

        if (_rb != null)
        {
            _rb.velocity = Vector2.zero;
        }
    }

    private void SetPhase(int phase)
    {
        if (CurrentPhase == phase)
        {
            return;
        }

        var mark = transform.Find("PhaseMark");
        if (phase == 2)
        {
            if (_sprite != null)
            {
                _phaseOneColor = _sprite.color;
                _sprite.color = Color.Lerp(_phaseOneColor, Chapter2ArtPalette.CinnabarColor, 0.22f);
            }

            if (mark != null)
            {
                mark.gameObject.SetActive(true);
            }
        }
        else if (_sprite != null)
        {
            _sprite.color = _phaseOneColor;
            if (mark != null)
            {
                mark.gameObject.SetActive(false);
            }
        }

        CurrentPhase = phase;
        OnPhaseChanged?.Invoke(phase);
    }
}
