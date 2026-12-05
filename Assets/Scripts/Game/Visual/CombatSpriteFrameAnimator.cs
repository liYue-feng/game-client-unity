using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 逐帧精灵图集播放器：按当前战斗状态从 Resources/CombatArt/ 播放水墨逐帧动画。
/// 只写入 SpriteRenderer.sprite，不改变 Transform、Collider、Hitbox 或战斗状态真值；
/// 资源缺失时自动保持现有 Sprite（由 AiSpriteLoader/PlaceholderSpriteFactory 提供回退）。
/// 帧像素和 PPU 在 CombatArtMetrics。这里不写死 64 或 96，只按切片顺序播放。
/// 世界尺寸保持 1，精英和 Boss 为 1.5，因为像素和 PPU 一起乘 4。
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public sealed class CombatSpriteFrameAnimator : MonoBehaviour
{
    public string roleName;
    public float defaultFps = 8f;

    private SpriteRenderer _renderer;
    private PlayerStateMachine _playerStateMachine;
    private EnemyBase _enemyBase;
    private readonly Dictionary<string, Sprite[]> _clips = new Dictionary<string, Sprite[]>();
    private string _currentAction;
    private Sprite[] _currentFrames;
    private bool _currentLoop = true;
    private float _currentFps = 8f;
    private float _elapsed;
    private int _frameIndex;

    public string CurrentAction => _currentAction;
    public int CurrentFrameIndex => _frameIndex;
    public int LoadedClipCount => _clips.Count;

    /// <summary>普通角色一帧的目标边长。播放时不读取这个值。</summary>
    public static int PlayerCellPixels => CombatArtMetrics.NormalCell;

    /// <summary>精英和 Boss 一帧的目标边长。播放时不读取这个值。</summary>
    public static int LargeCellPixels => CombatArtMetrics.LargeCell;

    public void ConfigureForPlayer()
    {
        roleName = "Player";
        EnsureComponents();
        _playerStateMachine = GetComponent<PlayerStateMachine>();
        _enemyBase = null;
        LoadClips(new[]
        {
            "Idle", "Run", "Attack", "HeavyAttack", "Dash",
            "Hurt", "Die", "Parry", "ParrySuccess"
        });
        SyncToCurrentState(true);
    }

    public void ConfigureForEnemy(string enemyRole)
    {
        roleName = NormalizeEnemyRole(enemyRole);
        EnsureComponents();
        _enemyBase = GetComponent<EnemyBase>();
        _playerStateMachine = null;
        if (roleName == "Grunt")
        {
            LoadClips(new[] { "Idle", "Walk", "Attack", "Hurt", "Die" });
        }
        else
        {
            LoadClips(new[] { "Idle", "Attack", "Hurt", "Die" });
        }

        SyncToCurrentState(true);
    }

    public void ResetPlayback()
    {
        _currentAction = null;
        _elapsed = 0f;
        _frameIndex = 0;
        SyncToCurrentState(true);
    }

    private void Awake()
    {
        EnsureComponents();
    }

    private void OnEnable()
    {
        if (_clips.Count == 0 && !string.IsNullOrEmpty(roleName))
        {
            if (roleName == "Player")
            {
                ConfigureForPlayer();
            }
            else
            {
                ConfigureForEnemy(roleName);
            }
        }
        else
        {
            ResetPlayback();
        }
    }

    private void Update()
    {
        if (_clips.Count == 0 || _renderer == null)
        {
            return;
        }

        SyncToCurrentState(false);
        if (_currentFrames == null || _currentFrames.Length == 0)
        {
            return;
        }

        _elapsed += Time.deltaTime;
        int nextIndex = Mathf.FloorToInt(Mathf.Max(0f, _elapsed) * _currentFps);
        if (_currentLoop)
        {
            nextIndex %= _currentFrames.Length;
        }
        else
        {
            nextIndex = Mathf.Min(nextIndex, _currentFrames.Length - 1);
        }

        if (nextIndex != _frameIndex || _renderer.sprite != _currentFrames[nextIndex])
        {
            _frameIndex = nextIndex;
            _renderer.sprite = _currentFrames[_frameIndex];
        }
    }

    private void EnsureComponents()
    {
        if (_renderer == null)
        {
            _renderer = GetComponent<SpriteRenderer>();
        }
    }

    private void LoadClips(string[] actions)
    {
        _clips.Clear();
        string basePath = roleName == "Player"
            ? "CombatArt/Player"
            : $"CombatArt/Enemies/{roleName}";

        foreach (var action in actions)
        {
            var frames = AiSpriteLoader.LoadAnimationFrames($"{basePath}/{action}");
            if (frames != null && frames.Length > 0)
            {
                _clips[action] = frames;
            }
        }
    }

    private void SyncToCurrentState(bool force)
    {
        string targetAction = ResolveAction(out bool loop, out float fps);
        if (string.IsNullOrEmpty(targetAction))
        {
            return;
        }

        if (!force && targetAction == _currentAction)
        {
            return;
        }

        if (!_clips.TryGetValue(targetAction, out var frames) || frames.Length == 0)
        {
            if (!_clips.TryGetValue("Idle", out frames) || frames.Length == 0)
            {
                return;
            }
        }

        _currentAction = targetAction;
        _currentFrames = frames;
        _currentLoop = loop;
        _currentFps = fps;
        _elapsed = 0f;
        _frameIndex = 0;
        if (_renderer != null)
        {
            _renderer.sprite = _currentFrames[0];
        }
    }

    private string ResolveAction(out bool loop, out float fps)
    {
        loop = true;
        fps = defaultFps;

        if (_playerStateMachine != null)
        {
            switch (_playerStateMachine.CurrentState)
            {
                case PlayerState.Idle:
                    fps = 6f;
                    return "Idle";
                case PlayerState.Run:
                    fps = 10f;
                    return "Run";
                case PlayerState.Attack1:
                case PlayerState.Attack2:
                case PlayerState.Attack3:
                    loop = false;
                    fps = 14f;
                    return "Attack";
                case PlayerState.HeavyAttack:
                    loop = false;
                    fps = 10f;
                    return "HeavyAttack";
                case PlayerState.Dash:
                    loop = false;
                    fps = 16f;
                    return "Dash";
                case PlayerState.Parry:
                    loop = false;
                    fps = 12f;
                    return "Parry";
                case PlayerState.ParrySuccess:
                    loop = false;
                    fps = 12f;
                    return "ParrySuccess";
                case PlayerState.Hurt:
                    loop = false;
                    fps = 10f;
                    return "Hurt";
                case PlayerState.Die:
                    loop = false;
                    fps = 10f;
                    return "Die";
                default:
                    return "Idle";
            }
        }

        if (_enemyBase != null)
        {
            switch (_enemyBase.CurrentState)
            {
                case EnemyState.Idle:
                    fps = 6f;
                    return "Idle";
                case EnemyState.Patrol:
                case EnemyState.Chase:
                    fps = 8f;
                    return _clips.ContainsKey("Walk") ? "Walk" : "Idle";
                case EnemyState.Telegraph:
                case EnemyState.Attack:
                    loop = false;
                    fps = 10f;
                    return "Attack";
                case EnemyState.Hurt:
                case EnemyState.Stunned:
                    loop = false;
                    fps = 8f;
                    return "Hurt";
                case EnemyState.Die:
                    loop = false;
                    fps = 10f;
                    return "Die";
                default:
                    return "Idle";
            }
        }

        return "Idle";
    }

    private static string NormalizeEnemyRole(string enemyType)
    {
        if (string.IsNullOrEmpty(enemyType)) return "Grunt";
        switch (enemyType.Trim().ToLowerInvariant())
        {
            case "archer": return "Archer";
            case "elite": return "Elite";
            case "boss": return "Boss";
            default: return "Grunt";
        }
    }
}
