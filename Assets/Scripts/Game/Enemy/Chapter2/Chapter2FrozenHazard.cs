using System.Collections;
using Game.Gameplay;
using UnityEngine;

/// <summary>
/// 冻结在生成瞬间的圆形或矩形伤害。预警结束才结算，之后只留墨渍。
/// </summary>
public sealed class Chapter2FrozenHazard : MonoBehaviour
{
    private static Sprite _blot;

    private EnemyAttackPlan _plan;
    private float _linger = 0.5f;
    private float _initialDelay;
    private bool _started;
    private Matrix4x4 _frozenMatrix;
    private AttackTelegraphView _view;

    public EnemyAttackPhase Phase { get; private set; } = EnemyAttackPhase.Telegraph;
    public bool HasResolved { get; private set; }
    public bool TelegraphVisible { get; private set; }
    public int AppliedHits { get; private set; }
    public float InitialDelay => _initialDelay;
    public EnemyAttackPlan Plan => _plan;

    public Vector2 FrozenWorldCenter =>
        (Vector2)_frozenMatrix.MultiplyPoint3x4(_plan.LocalOffset);

    public static Chapter2FrozenHazard Spawn(
        Vector3 worldPosition,
        EnemyAttackPlan plan,
        float lingerAfterCommit,
        float initialDelay)
    {
        var hazardObject = new GameObject("Chapter2Hazard_" + plan.AttackId);
        hazardObject.SetActive(false);
        hazardObject.transform.position = worldPosition;
        var hazard = hazardObject.AddComponent<Chapter2FrozenHazard>();
        hazard._plan = plan;
        hazard._linger = Mathf.Max(0f, lingerAfterCommit);
        hazard._initialDelay = Mathf.Max(0f, initialDelay);
        hazardObject.SetActive(true);
        return hazard;
    }

    private void OnEnable()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _frozenMatrix = transform.localToWorldMatrix;
        _view = GetComponent<AttackTelegraphView>();
        if (_view == null)
        {
            _view = gameObject.AddComponent<AttackTelegraphView>();
        }

        if (GetComponent<Chapter2TelegraphTint>() == null)
        {
            gameObject.AddComponent<Chapter2TelegraphTint>();
        }

        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        Phase = EnemyAttackPhase.Telegraph;
        if (_initialDelay > 0f)
        {
            yield return new WaitForSeconds(_initialDelay);
        }

        if (_view == null)
        {
            yield break;
        }

        _view.Show(_plan);
        TelegraphVisible = true;
        var elapsed = 0f;
        while (elapsed < _plan.TelegraphDuration)
        {
            _view.SetProgress(_plan.TelegraphDuration <= 0f ? 1f : elapsed / _plan.TelegraphDuration);
            yield return null;
            elapsed += Time.deltaTime;
        }

        _view.SetProgress(1f);
        _view.Hide();
        TelegraphVisible = false;
        Phase = EnemyAttackPhase.Commit;
        Resolve();
        HasResolved = true;
        ShowBlot();
        if (_linger > 0f)
        {
            yield return new WaitForSeconds(_linger);
        }

        Phase = EnemyAttackPhase.Complete;
        Destroy(gameObject);
    }

    private void Resolve()
    {
        var center = FrozenWorldCenter;
        Collider2D[] hits;
        if (_plan.Shape == EnemyTelegraphShape.Box)
        {
            var forward = _plan.AimDirection.sqrMagnitude > 0f
                ? _plan.AimDirection.normalized
                : Vector2.right;
            var angle = Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg;
            hits = Physics2D.OverlapBoxAll(center, _plan.Size, angle);
        }
        else
        {
            hits = Physics2D.OverlapCircleAll(center, _plan.Radius);
        }

        for (var index = 0; index < hits.Length; index++)
        {
            var hit = hits[index];
            if (hit == null || !hit.CompareTag("Player"))
            {
                continue;
            }

            var hurtbox = hit.GetComponent<Hurtbox>() ?? hit.GetComponentInParent<Hurtbox>();
            if (hurtbox == null)
            {
                continue;
            }

            var outcome = CombatHitResolver.ResolveAndPublish(
                hurtbox,
                new CombatHit(
                    _plan.Damage,
                    _plan.FacingDirection,
                    _plan.Knockback,
                    _plan.IsParryable,
                    null),
                gameObject,
                CombatFeedbackSourceKind.EnemyMelee,
                CombatFeedbackStrength.Heavy,
                _plan.FacingDirection);
            if (outcome.Result == CombatHitResult.Damaged)
            {
                AppliedHits++;
            }

            return;
        }
    }

    private void ShowBlot()
    {
        var blot = new GameObject("InkBlot");
        blot.transform.SetParent(transform, false);
        blot.transform.localPosition = _plan.LocalOffset;
        var renderer = blot.AddComponent<SpriteRenderer>();
        renderer.sprite = BlotSprite();
        renderer.sortingOrder = 3;
        renderer.color = new Color(1f, 1f, 1f, 0.82f);
        var diameter = _plan.Shape == EnemyTelegraphShape.Circle
            ? _plan.Radius * 2f
            : Mathf.Max(_plan.Size.x, _plan.Size.y);
        var spriteDiameter = renderer.sprite.bounds.size.x;
        if (spriteDiameter > 0.01f)
        {
            var scale = diameter / spriteDiameter;
            blot.transform.localScale = new Vector3(scale, scale, 1f);
        }
    }

    private static Sprite BlotSprite()
    {
        if (_blot == null)
        {
            _blot = PlaceholderSpriteFactory.CreateCircle(18, Chapter2ArtPalette.ScorchedInkColor, 0.55f);
        }

        return _blot;
    }
}
