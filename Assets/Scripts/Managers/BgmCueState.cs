/// <summary>
/// 菜单 / 战斗 / Boss 三首 BGM 的切换状态。
/// 只记 Boss 数量和目标曲目，不播放音频，EditMode 可以直接断言。
/// </summary>
public sealed class BgmCueState
{
    public const string Menu = "bgm_menu";
    public const string Battle = "bgm_battle";
    public const string Boss = "bgm_boss";
    public const float DefaultCrossfadeSeconds = 1.25f;

    public int ActiveBosses { get; private set; }

    public string CurrentCue { get; private set; } = Battle;

    public string EnterMenu()
    {
        ActiveBosses = 0;
        CurrentCue = Menu;
        return CurrentCue;
    }

    public string EnterBattle()
    {
        ActiveBosses = 0;
        CurrentCue = Battle;
        return CurrentCue;
    }

    public string NotifyBossSpawned()
    {
        ActiveBosses++;
        CurrentCue = Boss;
        return CurrentCue;
    }

    public string NotifyBossRemoved()
    {
        if (ActiveBosses > 0)
        {
            ActiveBosses--;
        }

        CurrentCue = ActiveBosses > 0 ? Boss : Battle;
        return CurrentCue;
    }

    public void ClearBosses()
    {
        ActiveBosses = 0;
    }
}
