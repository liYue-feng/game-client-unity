using Game.Gameplay;
using UnityEngine;

public static class CombatHitResolver
{
    public static CombatHitOutcome ResolveAndPublish(
        Hurtbox target,
        CombatHit hit,
        GameObject source,
        CombatFeedbackSourceKind sourceKind,
        CombatFeedbackStrength strength,
        int facingDirection)
    {
        if (target == null)
        {
            return new CombatHitOutcome(CombatHitResult.Ignored, 0);
        }

        var outcome = target.ResolveHit(hit);
        var targetObject = target.gameObject;
        var targetKind = targetObject.CompareTag("Player")
            ? CombatFeedbackTargetKind.Player
            : CombatFeedbackTargetKind.Enemy;
        CombatEvents.InvokeHitResolved(new CombatFeedbackContext(
            source,
            targetObject,
            target.transform.position,
            sourceKind,
            targetKind,
            strength,
            outcome,
            facingDirection));
        if (outcome.Result == CombatHitResult.Damaged
            && sourceKind != CombatFeedbackSourceKind.Style
            && source != null)
        {
            var enemy = targetObject.GetComponent<EnemyBase>() ?? targetObject.GetComponentInParent<EnemyBase>();
            if (enemy != null && IsPlayerSource(source))
            {
                StyleManager.ExistingInstance?.NotifyAttackHit(enemy);
            }
        }

        return outcome;
    }

    static bool IsPlayerSource(GameObject source)
    {
        if (source.CompareTag("Player"))
        {
            return true;
        }

        var parent = source.transform.parent;
        return parent != null && parent.CompareTag("Player");
    }
}
