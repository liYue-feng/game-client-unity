using System.Collections.Generic;
using UnityEngine;

/// <summary>按战斗状态播放新帧；缺稿的动作逐项回退到 CombatArt，不改变物理坐标。</summary>
[RequireComponent(typeof(SpriteRenderer))]
public sealed class CombatSpriteFrameAnimator : MonoBehaviour
{
    public string roleName;
    public float defaultFps = 8f;
    private static readonly Dictionary<(Sprite, float, float), Sprite> AlignedFrames = new();
    private readonly Dictionary<string, Sprite[]> _clips = new();
    private readonly HashSet<string> _newClips = new();
    private SpriteRenderer _renderer;
    private PlayerStateMachine _player;
    private CharacterStats _stats;
    private EnemyBase _enemy;
    private Rigidbody2D _body;
    private PlayerState? _previousPlayerState;
    private EnemyState? _previousEnemyState;
    private int _blocks;
    private float _blockUntil;
    private Sprite[] _frames;
    private bool _loop;
    private float _fps;
    private float _elapsed;

    public string CurrentAction { get; private set; }
    public int CurrentFrameIndex { get; private set; }
    public int LoadedClipCount => _clips.Count;
    public static int PlayerCellPixels => CombatArtMetrics.NormalCell;
    public static int LargeCellPixels => CombatArtMetrics.LargeCell;

    public void ConfigureForPlayer()
    {
        roleName = "Player";
        _player = GetComponent<PlayerStateMachine>();
        _stats = GetComponent<CharacterStats>();
        LoadClips("Idle", "Run", "Attack", "HeavyAttack", "Dash", "Hurt", "Die", "Parry", "ParrySuccess");
    }

    public void ConfigureForEnemy(string enemyRole)
    {
        roleName = (enemyRole ?? "").Trim().ToLowerInvariant() switch
        {
            "archer" => "Archer", "elite" => "Elite", "boss" => "Boss",
            "paper_doll" or "paper" => "Paper", "ink_monk" or "monk" => "Monk", "bell_soul" or "bell" => "Bell",
            _ => "Grunt"
        };
        _enemy = GetComponent<EnemyBase>();
        switch (roleName)
        {
            case "Grunt": LoadClips("Idle", "Walk", "Attack", "Hurt", "Die"); break;
            case "Paper": LoadClips("Idle", "Walk", "Attack", "Die"); break;
            case "Monk": LoadClips("Idle", "Attack", "Block", "Hurt", "Die"); break;
            case "Bell": LoadClips("Idle", "Charge", "Ring", "Hurt", "Die"); break;
            default: LoadClips("Idle", "Attack", "Hurt", "Die"); break;
        }
    }

    public void ResetPlayback()
    {
        CurrentAction = null;
        _blocks = 0;
        _blockUntil = 0f;
        SyncState();
    }

    private void OnEnable()
    {
        if (_clips.Count > 0) ResetPlayback();
        else if (roleName == "Player") ConfigureForPlayer();
        else if (!string.IsNullOrEmpty(roleName)) ConfigureForEnemy(roleName);
    }

    private void LateUpdate()
    {
        if (_clips.Count == 0) return;
        SyncState();
        if (_frames == null) return;
        if (_enemy != null)
        {
            int direction = _enemy.FacingDirection;
            if ((_enemy.CurrentState == EnemyState.Patrol || _enemy.CurrentState == EnemyState.Chase)
                && _body != null && Mathf.Abs(_body.velocity.x) > 0.02f)
                direction = _body.velocity.x > 0f ? 1 : -1;
            _renderer.flipX = _newClips.Contains(CurrentAction) ? direction > 0 : direction < 0;
        }
        _elapsed += CurrentAction == "Die" && _player != null ? Time.unscaledDeltaTime : Time.deltaTime;
        int next = Mathf.FloorToInt(_elapsed * _fps);
        CurrentFrameIndex = _loop ? next % _frames.Length : Mathf.Min(next, _frames.Length - 1);
        if (_renderer.sprite != _frames[CurrentFrameIndex]) _renderer.sprite = _frames[CurrentFrameIndex];
    }

    private void LoadClips(params string[] actions)
    {
        _renderer = GetComponent<SpriteRenderer>();
        _body = GetComponent<Rigidbody2D>();
        _clips.Clear();
        _newClips.Clear();
        var rolePath = roleName == "Player" ? "Player" : $"Enemies/{roleName}";
        var box = GetComponent<BoxCollider2D>();
        float offset = box == null ? 0f : Mathf.Min(0f, box.offset.y - box.size.y * 0.5f);
        foreach (var action in actions)
        {
            var frames = AiSpriteLoader.LoadAnimationFrames($"BattleAnimation/{rolePath}/{action}");
            bool isNew = frames != null && frames.Length > 0;
            if (isNew) _newClips.Add(action);
            else frames = AiSpriteLoader.LoadAnimationFrames($"CombatArt/{rolePath}/{action}");
            if (frames == null || frames.Length == 0) continue;
            var placed = new Sprite[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                float ppu = frames[i].pixelsPerUnit / (!isNew && roleName == "Grunt" ? 0.84f : 1f);
                placed[i] = PlaceAtFeet(frames[i], offset, ppu);
            }
            _clips[action] = placed;
        }
        ResetPlayback();
    }

    // 资产保留脚底 Pivot；运行时 SpriteRenderer 仍在原有物理根上，避免移动技能、AI 和特效坐标。
    private static Sprite PlaceAtFeet(Sprite source, float offset, float ppu)
    {
        if (Mathf.Approximately(offset, 0f) && Mathf.Approximately(ppu, source.pixelsPerUnit)) return source;
        var key = (source, offset, ppu);
        if (AlignedFrames.TryGetValue(key, out var cached) && cached != null) return cached;
        var pivot = new Vector2(source.pivot.x / source.rect.width, (source.pivot.y - offset * ppu) / source.rect.height);
        var sprite = Sprite.Create(source.texture, source.rect, pivot, ppu, 0, SpriteMeshType.FullRect);
        sprite.name = source.name;
        AlignedFrames[key] = sprite;
        return sprite;
    }

    private void SyncState()
    {
        var (action, rate, loop) = ResolveAction();
        if (!_clips.TryGetValue(action, out var frames))
        {
            action = "Idle";
            rate = 6f;
            loop = true;
            if (!_clips.TryGetValue(action, out frames)) return;
        }
        var playerState = _player?.CurrentState;
        var enemyState = _enemy?.CurrentState;
        if (CurrentAction == action && _previousPlayerState == playerState && _previousEnemyState == enemyState) return;
        _previousPlayerState = playerState;
        _previousEnemyState = enemyState;
        CurrentAction = action;
        _frames = frames;
        _fps = rate;
        _loop = loop;
        _elapsed = 0f;
        CurrentFrameIndex = 0;
        _renderer.sprite = _frames[0];
    }

    private (string, float, bool) ResolveAction()
    {
        if (_player != null)
        {
            return _player.CurrentState switch
            {
                PlayerState.Run => ("Run", 10f, true),
                PlayerState.Attack1 => Timed("Attack", _player.attackDurations[0]),
                PlayerState.Attack2 => Timed("Attack", _player.attackDurations[1]),
                PlayerState.Attack3 => Timed("Attack", _player.attackDurations[2]),
                PlayerState.HeavyAttack => Timed("HeavyAttack", _player.attackDurations[3]),
                PlayerState.Dash => Timed("Dash", _stats != null ? _stats.dashDuration : 0.2f),
                PlayerState.Parry => Timed("Parry", _player.parryWindowDuration),
                PlayerState.ParrySuccess => ("ParrySuccess", 12f, false),
                PlayerState.Hurt => Timed("Hurt", _player.hurtDuration),
                PlayerState.Die => ("Die", 11f, false),
                _ => ("Idle", 6f, true)
            };
        }
        if (_enemy is InkMonk monk && monk.BlockFeedbackCount != _blocks)
        {
            _blocks = monk.BlockFeedbackCount;
            if (_blocks > 0) _blockUntil = Time.time + 0.19f;
        }
        if (_enemy != null)
        {
            if (Time.time < _blockUntil && !_enemy.IsDead && _enemy.CurrentState != EnemyState.Stunned)
                return ("Block", 12f, false);
            var plan = _enemy.CurrentAttackPlan;
            var attack = roleName != "Bell" ? "Attack" : plan.AttackId == "bell_charge" ? "Charge" : "Ring";
            return _enemy.CurrentState switch
            {
                EnemyState.Patrol or EnemyState.Chase when _clips.ContainsKey("Walk") => ("Walk", 8f, true),
                EnemyState.Telegraph => (attack, 0f, false),
                EnemyState.Attack => Timed(attack, plan.CommitDuration + plan.RecoveryDuration),
                EnemyState.Hurt or EnemyState.Stunned => ("Hurt", 8f, false),
                EnemyState.Die => Timed("Die", 0.5f),
                _ => ("Idle", 6f, true)
            };
        }
        return ("Idle", defaultFps, true);
    }

    private (string, float, bool) Timed(string action, float duration)
        => (action, duration > 0.01f && _clips.TryGetValue(action, out var frames) ? frames.Length / duration : 10f, false);
}
