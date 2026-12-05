using System.Collections;
using Game.Gameplay;
using UnityEngine;

/// <summary>
/// 纸人。任何一次有效伤害都会倒下，并在原地留下一小团墨。
/// </summary>
public class PaperDoll : EnemyBase
{
    private bool _burstSpawned;

    protected override void ApplyArchetypeStats()
    {
        hp = Chapter2EnemyBalance.PaperDollMaxHp;
        maxHp = Chapter2EnemyBalance.PaperDollMaxHp;
        moveSpeed = Chapter2EnemyBalance.PaperDollMoveSpeed;
        damage = Chapter2EnemyBalance.PaperDollDamage;
        attackRange = Chapter2EnemyBalance.PaperDollAttackRange;
        chaseRange = Chapter2EnemyBalance.PaperDollChaseRange;
        telegraphDuration = Chapter2EnemyBalance.PaperDollTelegraphSeconds;
        attackDuration = Chapter2EnemyBalance.PaperDollCommitSeconds;
        isCurrentAttackParryable = true;
    }

    protected override void ResetSubclassState()
    {
        _burstSpawned = false;
    }

    protected override EnemyAttackPlan PrepareAttackPlan()
    {
        return Chapter2AttackPlans.PaperDollLunge(_facingDirection, damage);
    }

    protected override IEnumerator ExecuteAttackPlan(EnemyAttackPlan plan)
    {
        ResolvePlanHit(plan, CombatFeedbackStrength.Light);
        yield break;
    }

    protected override void Die()
    {
        var origin = transform.position;
        var spawnBurst = !IsDead && !_burstSpawned;
        base.Die();
        if (!spawnBurst || !Application.isPlaying)
        {
            return;
        }

        _burstSpawned = true;
        Chapter2FrozenHazard.Spawn(
            origin,
            Chapter2AttackPlans.PaperDollInkBurst(Chapter2EnemyBalance.InkBurstDamage),
            Chapter2EnemyBalance.InkBurstLingerSeconds,
            0f);
    }
}
