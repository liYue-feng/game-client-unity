using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 水墨 UIKit 精灵统一缓存加载器（对应 Assets/Resources/UIKit/ 目录）。
/// 所有新建及改版界面应通过本类获取笔刷按钮、卷轴装裱、印章底纹、血气条、摇杆、地图长卷与场景分层图；
/// 若运行环境暂未导入目标图片，则返回 null 以便组件平滑回退至程序化水墨纹理。
/// </summary>
public static class InkUiKitAssets
{
    public const string RootPath = "UIKit/";

    private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
    private static readonly HashSet<string> Attempted = new HashSet<string>();

    public static Sprite GetSprite(string relativePath)
    {
        if (string.IsNullOrEmpty(relativePath))
        {
            return null;
        }

        if (Cache.TryGetValue(relativePath, out var cached) && cached != null)
        {
            return cached;
        }

        if (Attempted.Contains(relativePath) && cached == null)
        {
            return null;
        }

        Attempted.Add(relativePath);
        var loaded = DeferredGameAssets.Load<Sprite>(RootPath + relativePath);
        if (loaded != null)
        {
            Cache[relativePath] = loaded;
        }
        else if (DeferredGameAssets.GroupFor(RootPath + relativePath) != null)
        {
            // This miss may be from an unloaded bundle, not a missing asset.
            Attempted.Remove(relativePath);
        }

        return loaded;
    }

    public static void ClearCache()
    {
        Cache.Clear();
        Attempted.Clear();
    }

    // ====== 按钮 ======
    public static Sprite BtnInkA => GetSprite("buttons/btn-ink-a");
    public static Sprite BtnInkB => GetSprite("buttons/btn-ink-b");
    public static Sprite BtnVermilion => GetSprite("buttons/btn-vermilion");
    public static Sprite BtnSubA => GetSprite("buttons/btn-sub-a");
    public static Sprite BtnSubB => GetSprite("buttons/btn-sub-b");
    public static Sprite BtnPress => GetSprite("buttons/btn-press");

    // ====== 进度条 ======
    public static Sprite BarTrack => GetSprite("bars/bar-track");
    public static Sprite BarHp => GetSprite("bars/bar-hp");
    public static Sprite BarQi => GetSprite("bars/bar-qi");
    public static Sprite BarExp => GetSprite("bars/bar-exp");

    // ====== 框体与卷轴装裱 ======
    public static Sprite FrameTitle => GetSprite("frames/frame-title");
    public static Sprite FrameWave => GetSprite("frames/frame-wave");
    public static Sprite ScrollHorizontal => GetSprite("panels/scroll-h");
    public static Sprite ScrollVertical => GetSprite("panels/scroll-v");
    public static Sprite PanelMounted => GetSprite("panels/panel-mounted");
    public static Sprite PanelTorn => GetSprite("panels/panel-torn");

    // ====== 印章底纹 ======
    public static Sprite SealSquare => GetSprite("seals/seal-square");
    public static Sprite SealRound => GetSprite("seals/seal-round");
    public static Sprite SealOval => GetSprite("seals/seal-oval");

    // ====== HUD 与角色插画 ======
    public static Sprite AvatarFrame => GetSprite("hud/avatar-frame");
    public static Sprite PlayerAvatar => GetSprite("hud/player-avatar");
    public static Sprite HeroStanding => GetSprite("hud/hero-standing");
    public static Sprite HeroVictory => GetSprite("hud/hero-victory");
    public static Sprite JoyBase => GetSprite("hud/joy-base");
    public static Sprite JoyKnob => GetSprite("hud/joy-knob");
    public static Sprite SkillSlash => GetSprite("hud/skill-slash");
    public static Sprite SkillSwirl => GetSprite("hud/skill-swirl");
    public static Sprite SkillDash => GetSprite("hud/skill-dash");

    // ====== 导航与状态 ======
    public static Sprite BackStroke => GetSprite("nav/back-stroke");
    public static Sprite LockSeal => GetSprite("nav/lock-seal");
    public static Sprite SelectGlow => GetSprite("nav/select-glow");

    // ====== 1:1 概念稿去 UI 全屏底图 ======
    public static Sprite PlateMenu => GetSprite("plates/plate-menu-v2");
    public static Sprite PlateLevels => GetSprite("plates/plate-levels");
    public static Sprite PlateVictory => GetSprite("plates/plate-victory");
    public static Sprite PlateDefeat => GetSprite("plates/plate-defeat");

    // ====== 章节分层山水背景 ======
    public static Sprite GetBackgroundLayer(int chapter, string layer)
    {
        int safeChapter = chapter == 2 ? 2 : 1;
        return GetSprite($"backgrounds/bg{safeChapter}-{layer}");
    }

    // ====== 选关地图长卷与节点小景 ======
    public static Sprite GetChapterMap(int chapter)
    {
        int safeChapter = chapter == 2 ? 2 : 1;
        return GetSprite($"maps/map{safeChapter}");
    }

    public static Sprite GetStageVignette(int chapter, int stageIndexOneBased)
    {
        int safeChapter = chapter == 2 ? 2 : 1;
        int safeStage = Mathf.Clamp(stageIndexOneBased, 1, 5);
        return GetSprite($"maps/vignettes/vig{safeChapter}-{safeStage}");
    }
}
