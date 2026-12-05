using Game.Gameplay;
using UnityEngine;

public sealed class BattleTimeController : MonoBehaviour
{
    public const string PauseReason = "Pause";
    public const string LevelUpReason = "LevelUp";
    public const string HitStopReason = "HitStop";
    public const string ParrySlowMotionReason = "ParrySlowMotion";
    public const string BattleResultReason = "BattleResult";

    private static BattleTimeController _authoritativeController;
    private readonly TimeScaleRequestSet _requests = new TimeScaleRequestSet();

    public int ActiveRequestCount => _requests.Count;
    public float EffectiveScale => _requests.EffectiveScale;

    /// <summary>
    /// 测试和自动游玩用的播放倍率。命中停顿、升级暂停仍乘在这个倍率上，0 保持暂停。
    /// </summary>
    public float PlaybackMultiplier { get; private set; } = 1f;

    public void SetPlaybackMultiplier(float multiplier)
    {
        if (float.IsNaN(multiplier) || float.IsInfinity(multiplier))
        {
            multiplier = 1f;
        }

        PlaybackMultiplier = Mathf.Clamp(multiplier, 0f, 12f);
        ApplyEffectiveScale();
    }

    private void Awake()
    {
        _authoritativeController = this;
        ApplyEffectiveScale();
    }

    public TimeScaleRequestToken RequestTimeScale(string reason, float scale)
    {
        var token = _requests.Add(reason, scale);
        ApplyEffectiveScale();
        return token;
    }

    public bool UpdateTimeScale(TimeScaleRequestToken token, float scale)
    {
        var updated = _requests.Update(token, scale);
        if (updated)
        {
            ApplyEffectiveScale();
        }

        return updated;
    }

    public bool ReleaseTimeScale(TimeScaleRequestToken token)
    {
        var released = _requests.Release(token);
        if (released)
        {
            ApplyEffectiveScale();
        }

        return released;
    }

    private void ApplyEffectiveScale()
    {
        if (_authoritativeController == this)
        {
            Time.timeScale = _requests.EffectiveScale * PlaybackMultiplier;
        }
    }

    private void OnDestroy()
    {
        _requests.Clear();
        if (_authoritativeController == this)
        {
            _authoritativeController = null;
            Time.timeScale = 1f;
        }
    }
}
