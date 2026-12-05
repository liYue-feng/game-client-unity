using System.Collections;
using Game.Gameplay;
using UnityEngine;

/// <summary>
/// 墨僧。正面轻击被禅杖格开，重击、背后或弹反才会打进破防。
/// </summary>
public class InkMonk : EnemyBase
{
    private float _guardBrokenUntil;
    private Color _bodyColor = Color.white;
    private bool _guardVisual;
    private Coroutine _flashRoutine;

    public int BlockFeedbackCount { get; private set; }
    public bool IsGuardBroken => Time.time < _guardBrokenUntil;

    protected override void ApplyArchetypeStats()
    {
        hp = Chapter2EnemyBalance.InkMonkMaxHp;
        maxHp = Chapter2EnemyBalance.InkMonkMaxHp;
        moveSpeed = Chapter2EnemyBalance.InkMonkMoveSpeed;
        damage = Chapter2EnemyBalance.InkMonkDamage;
        attackRange = Chapter2EnemyBalance.InkMonkAttackRange;
        chaseRange = Chapter2EnemyBalance.InkMonkChaseRange;
        telegraphDuration = Chapter2EnemyBalance.InkMonkTelegraphSeconds;
        attackDuration = Chapter2EnemyBalance.InkMonkCommitSeconds;
        isCurrentAttackParryable = true;
    }

    protected override void ResetSubclassState()
    {
        _guardBrokenUntil = 0f;
        _guardVisual = false;
        BlockFeedbackCount = 0;
        if (_flashRoutine != null)
        {
            StopCoroutine(_flashRoutine);
            _flashRoutine = null;
        }

        _bodyColor = _sprite != null ? _sprite.color : Color.white;
    }

    protected override void Update()
    {
        if (_guardVisual && !IsGuardBroken && _sprite != null)
        {
            _sprite.color = _bodyColor;
            _guardVisual = false;
        }

        base.Update();
    }

    public override EnemyIncomingHitAction EvaluateIncomingHit(CombatHit hit)
    {
        var fromFront = Chapter2InkMonkGuard.IsFrontHit(_facingDirection, hit.KnockbackDirectionX);
        var verdict = Chapter2InkMonkGuard.Evaluate(IsGuardBroken, fromFront, hit.IsHeavy);
        if (verdict == Chapter2GuardVerdict.Blocked)
        {
            return EnemyIncomingHitAction.Negate;
        }

        if (verdict == Chapter2GuardVerdict.BreakAndHit)
        {
            BreakGuard();
        }

        return EnemyIncomingHitAction.Apply;
    }

    public override void OnIncomingHitNegated(CombatHit hit)
    {
        BlockFeedbackCount++;
        PlayBlockPlaceholder();
        if (!isActiveAndEnabled)
        {
            return;
        }

        if (_flashRoutine != null)
        {
            StopCoroutine(_flashRoutine);
        }

        _flashRoutine = StartCoroutine(FlashBlock());
    }

    public override void OnParried()
    {
        if (IsDead)
        {
            return;
        }

        if (_rb != null)
        {
            _rb.velocity = Vector2.zero;
        }

        BreakGuard();
    }

    public override void TakeDamage(int amount, float knockbackDirX = 0f, float knockbackForce = 5f)
    {
        var broken = IsGuardBroken;
        var scaled = broken
            ? Mathf.Max(1, Mathf.RoundToInt(amount * Chapter2EnemyBalance.GuardBreakDamageMultiplier))
            : amount;
        base.TakeDamage(scaled, knockbackDirX, knockbackForce);
        if (!broken || IsDead)
        {
            return;
        }

        var remain = _guardBrokenUntil - Time.time;
        if (remain > 0f)
        {
            Stun(remain);
        }
    }

    /// <summary>截图用：把格挡提亮停住，不自动淡回。</summary>
    public void HoldBlockPresentation()
    {
        BlockFeedbackCount++;
        if (_sprite != null)
        {
            _sprite.color = Chapter2ArtPalette.LightInkColor;
        }
    }

    protected override EnemyAttackPlan PrepareAttackPlan()
    {
        return Chapter2AttackPlans.InkMonkSweep(_facingDirection, damage);
    }

    protected override IEnumerator ExecuteAttackPlan(EnemyAttackPlan plan)
    {
        ResolvePlanHit(plan, CombatFeedbackStrength.Heavy);
        yield break;
    }

    private void BreakGuard()
    {
        _guardBrokenUntil = Time.time + Chapter2EnemyBalance.GuardBreakSeconds;
        _guardVisual = true;
        if (_sprite != null)
        {
            _sprite.color = Color.Lerp(
                Chapter2ArtPalette.ThickInkColor,
                Chapter2ArtPalette.CinnabarColor,
                0.45f);
        }

        Stun(Chapter2EnemyBalance.GuardBreakSeconds);
    }

    private void PlayBlockPlaceholder()
    {
        var listeners = FindObjectsOfType<AudioManager>();
        if (listeners.Length == 0)
        {
            return;
        }

        listeners[0].PlaySFX("parry");
    }

    private IEnumerator FlashBlock()
    {
        if (_sprite != null && !IsGuardBroken)
        {
            _sprite.color = Chapter2ArtPalette.LightInkColor;
        }

        yield return new WaitForSeconds(0.12f);
        if (_sprite != null && !IsGuardBroken)
        {
            _sprite.color = _bodyColor;
        }

        _flashRoutine = null;
    }
}
