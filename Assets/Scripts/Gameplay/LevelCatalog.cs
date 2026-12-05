using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 关卡表根节点。数据放在 Resources/Levels/campaign.json，用 JsonUtility 解析。
    /// 选 JSON 而不是 ScriptableObject：文本可直接 diff 和审查，不依赖编辑器生成 .asset，
    /// 也方便以后由服务器或 CDN 下发同一份配置；纯 C# 模型可以在 EditMode 里直接测。
    /// </summary>
    [Serializable]
    public sealed class LevelCampaignData
    {
        public int version = 1;
        public LevelChapterData[] chapters = Array.Empty<LevelChapterData>();
    }

    [Serializable]
    public sealed class LevelChapterData
    {
        public int chapter;
        public string title;
        public string theme;
        public LevelData[] levels = Array.Empty<LevelData>();
    }

    [Serializable]
    public sealed class LevelData
    {
        /// <summary>全局关卡号，同时就是上报服务器的 dungeon_level（1~100）。</summary>
        public int level;
        /// <summary>章内序号，从 1 开始。</summary>
        public int index;
        public string title;
        public string description;
        public string theme;
        public bool bossLevel;
        public float waveDelay = 3f;
        public LevelScaleData scale = new LevelScaleData();
        public LevelWaveData[] waves = Array.Empty<LevelWaveData>();

        [NonSerialized] public int chapter;

        public string DisplayCode => $"{chapter}-{index}";
    }

    /// <summary>
    /// 关卡整体倍率（hp/damage/speed）和逐波成长（*Growth，第 1 波不乘）。
    /// 缺省或非正值一律按 1 处理，避免漏写字段把敌人变成 0 血。
    /// </summary>
    [Serializable]
    public sealed class LevelScaleData
    {
        public float hp = 1f;
        public float damage = 1f;
        public float speed = 1f;
        public float hpGrowth = 1f;
        public float damageGrowth = 1f;
        public float speedGrowth = 1f;
        /// <summary>攻击节奏。大于 1 缩短前摇和远程冷却，小于 1 放慢。缺省按 1。</summary>
        public float attackTempo = 1f;
        /// <summary>经验掉落倍率，用来把升级摊在这一关的三到四分钟里。缺省按 1。</summary>
        public float expScale = 1f;
        /// <summary>精英和 Boss 的招式伤害倍率，不影响小怪。缺省按 1。</summary>
        public float finisherDamage = 1f;
        /// <summary>持续回血倍率；墨壶、吸血、波清奖励不受影响。</summary>
        public float passiveRecovery = 1f;
    }

    [Serializable]
    public sealed class LevelWaveData
    {
        public string label;
        /// <summary>本波默认出怪间隔（秒）。</summary>
        public float spawnDelay = 1f;
        public LevelSpawnData[] enemies = Array.Empty<LevelSpawnData>();
    }

    [Serializable]
    public sealed class LevelSpawnData
    {
        public string type = "grunt";
        public int count = 1;
        /// <summary>left / right；其余值按出现顺序左右交替。</summary>
        public string side;
        /// <summary>这一组开始前的停顿（秒），用来做"一小股一小股"的节奏。</summary>
        public float delayBefore;
        /// <summary>组内出怪间隔，非正值使用本波 spawnDelay。</summary>
        public float interval;
        /// <summary>只作用于这一组的额外血量倍率（精英、Boss 单独调），非正值按 1。</summary>
        public float hpScale = 1f;
    }

    /// <summary>
    /// 只读关卡目录：解析、校验并按全局关卡号查询。校验失败直接抛异常，
    /// 宁可启动时报错也不让一份坏表进入战斗。
    /// </summary>
    public sealed class LevelCatalog
    {
        public static readonly string[] KnownEnemyTypes = { "grunt", "archer", "elite", "boss", Chapter2EnemyBalance.PaperDollId, Chapter2EnemyBalance.InkMonkId, Chapter2EnemyBalance.BellSoulId };

        private readonly List<LevelData> _levels = new List<LevelData>();
        private readonly LevelCampaignData _data;

        private LevelCatalog(LevelCampaignData data)
        {
            _data = data;
            foreach (var chapter in data.chapters)
            {
                foreach (var level in chapter.levels)
                {
                    level.chapter = chapter.chapter;
                    _levels.Add(level);
                }
            }

            _levels.Sort((a, b) => a.level.CompareTo(b.level));
        }

        public IReadOnlyList<LevelChapterData> Chapters => _data.chapters;
        public IReadOnlyList<LevelData> Levels => _levels;
        public int FirstLevel => _levels.Count > 0 ? _levels[0].level : 1;
        public int LastLevel => _levels.Count > 0 ? _levels[_levels.Count - 1].level : 1;

        private static LevelCatalog _production;

        /// <summary>读取 Resources/Levels/campaign。表在运行期不变，只解析一次。</summary>
        public static LevelCatalog LoadProduction()
        {
            if (_production != null)
            {
                return _production;
            }

            var asset = Resources.Load<TextAsset>("Levels/campaign");
            if (asset == null)
            {
                throw new InvalidOperationException("缺少关卡表 Resources/Levels/campaign。");
            }

            _production = Parse(asset.text);
            return _production;
        }

        public static LevelCatalog Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new FormatException("关卡表为空。");
            }

            var data = JsonUtility.FromJson<LevelCampaignData>(json);
            if (data == null)
            {
                throw new FormatException("关卡表无法解析。");
            }

            Validate(data);
            return new LevelCatalog(data);
        }

        public LevelData Find(int level)
        {
            foreach (var item in _levels)
            {
                if (item.level == level)
                {
                    return item;
                }
            }

            return null;
        }

        public LevelData Find(int chapter, int index)
        {
            foreach (var item in _levels)
                if (item.chapter == chapter && item.index == index) return item;
            return null;
        }

        /// <summary>下一关；已是表中最后一关时返回 null。</summary>
        public LevelData Next(int level)
        {
            foreach (var item in _levels)
            {
                if (item.level > level)
                {
                    return item;
                }
            }

            return null;
        }

        public static int TotalEnemies(LevelData level)
        {
            var total = 0;
            foreach (var wave in level.waves)
            {
                foreach (var spawn in wave.enemies)
                {
                    total += Math.Max(0, spawn.count);
                }
            }

            return total;
        }

        /// <summary>
        /// 按表计算的出怪排程时长（秒）：所有停顿、组内间隔与波间延迟之和，不含清怪时间。
        /// 与 WaveSpawner 的协程节奏一一对应，用来约束"每关 3~4 分钟"。
        /// </summary>
        public static float ScheduledSpawnSeconds(LevelData level)
        {
            var seconds = 0f;
            for (var w = 0; w < level.waves.Length; w++)
            {
                var wave = level.waves[w];
                foreach (var spawn in wave.enemies)
                {
                    seconds += Math.Max(0f, spawn.delayBefore);
                    seconds += Math.Max(0, spawn.count) * EffectiveInterval(wave, spawn);
                }

                if (w < level.waves.Length - 1)
                {
                    seconds += Math.Max(0f, level.waveDelay);
                }
            }

            return seconds;
        }

        public static float EffectiveInterval(LevelWaveData wave, LevelSpawnData spawn)
        {
            return spawn.interval > 0f ? spawn.interval : Math.Max(0.05f, wave.spawnDelay);
        }

        public static float Positive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value) ? value : 1f;
        }

        private static void Validate(LevelCampaignData data)
        {
            if (data.chapters == null || data.chapters.Length == 0)
            {
                throw new FormatException("关卡表至少需要一章。");
            }

            var seen = new HashSet<int>();
            foreach (var chapter in data.chapters)
            {
                if (chapter == null || chapter.levels == null || chapter.levels.Length == 0)
                {
                    throw new FormatException("每章至少需要一关。");
                }

                foreach (var level in chapter.levels)
                {
                    ValidateLevel(chapter, level, seen);
                }
            }

            var expected = 1;
            var ordered = new List<int>(seen);
            ordered.Sort();
            foreach (var number in ordered)
            {
                if (number != expected)
                {
                    throw new FormatException($"关卡号必须从 1 连续编号，缺少第 {expected} 关。");
                }

                expected++;
            }
        }

        private static void ValidateLevel(LevelChapterData chapter, LevelData level, HashSet<int> seen)
        {
            if (level == null)
            {
                throw new FormatException($"第 {chapter.chapter} 章存在空关卡。");
            }

            if (level.level < 1 || level.level > 100)
            {
                throw new FormatException($"关卡号 {level.level} 超出服务器 dungeon_level 范围 1~100。");
            }

            if (!seen.Add(level.level))
            {
                throw new FormatException($"关卡号 {level.level} 重复。");
            }

            if (level.waves == null || level.waves.Length == 0)
            {
                throw new FormatException($"第 {level.level} 关没有波次。");
            }

            if (level.scale == null)
            {
                level.scale = new LevelScaleData();
            }

            var bossCount = 0;
            foreach (var wave in level.waves)
            {
                if (wave == null || wave.enemies == null || wave.enemies.Length == 0)
                {
                    throw new FormatException($"第 {level.level} 关存在空波次。");
                }

                foreach (var spawn in wave.enemies)
                {
                    if (spawn == null || spawn.count <= 0)
                    {
                        throw new FormatException($"第 {level.level} 关存在数量非正的出怪组。");
                    }

                    if (Array.IndexOf(KnownEnemyTypes, spawn.type) < 0)
                    {
                        throw new FormatException($"第 {level.level} 关使用了未知敌人类型 {spawn.type}。");
                    }

                    if (spawn.type == "boss" || spawn.type == Chapter2EnemyBalance.BellSoulId)
                    {
                        bossCount += spawn.count;
                    }
                }
            }

            if (level.bossLevel && bossCount != 1)
            {
                throw new FormatException($"Boss 关第 {level.level} 关必须恰好有 1 个 Boss。");
            }

            if (!level.bossLevel && bossCount != 0)
            {
                throw new FormatException($"非 Boss 关第 {level.level} 关不能出现 Boss。");
            }
        }
    }

    /// <summary>
    /// 解锁规则：第 1 关始终可玩，第 n 关在第 n-1 关通关后解锁。
    /// highestCleared 在线时来自服务器 highest_cleared_dungeon，离线时来自本机记录。
    /// </summary>
    public static class LevelProgressRules
    {
        public static bool IsUnlocked(int level, int highestCleared)
        {
            return level >= 1 && level <= Math.Max(0, highestCleared) + 1;
        }

        public static bool IsCleared(int level, int highestCleared)
        {
            return level >= 1 && level <= highestCleared;
        }

        /// <summary>和服务器 store/settlement.go 一致：只有胜利才推进，且只增不减。</summary>
        public static int AfterOutcome(int highestCleared, int level, bool victory)
        {
            return victory && level > highestCleared ? level : highestCleared;
        }

        /// <summary>选关界面默认选中：最高已解锁关，且不超过表中最后一关。</summary>
        public static int DefaultSelection(int highestCleared, int lastLevel)
        {
            return Math.Max(1, Math.Min(Math.Max(0, highestCleared) + 1, lastLevel));
        }

        /// <summary>上报给服务器的 dungeon_level。缺省或 0 仍按旧契约报 1，避免空数据被拒绝。</summary>
        public static int ReportedDungeonLevel(int level)
        {
            if (level < 1)
            {
                return 1;
            }

            return level > 100 ? 100 : level;
        }
    }

    /// <summary>
    /// 服务器 internal/combat/validator.go 的结算上限镜像。关卡表的敌人总数必须落在上限内，
    /// 否则胜利结算会被服务器以"击杀数异常"拒绝。修改服务器公式时必须同步这里。
    /// </summary>
    public static class BackendSettlementLimits
    {
        public const int MaxScorePerLevel = 10000;
        public const double MaxKillsMultiplier = 3.0;
        public const int ScorePerKill = 100;

        public static int MaxKills(int dungeonLevel)
        {
            // config.go：房间数 8+level*2，上限 20；密度 1+(level-1)*0.15，上限 3。
            // 密度写入 protobuf 时是 float32。validator.go 再转回 float64 相乘，向零截断。
            // 第 10 关是 20 * float32(2.35) * 3 = 140，不是十进制 141。
            var roomCount = 8 + dungeonLevel * 2;
            if (roomCount > 20)
            {
                roomCount = 20;
            }

            var density = 1.0 + (dungeonLevel - 1) * 0.15;
            if (density > 3.0)
            {
                density = 3.0;
            }

            var kills = roomCount * (double)(float)density * MaxKillsMultiplier;
            if (double.IsNaN(kills) || kills <= 0)
            {
                return 0;
            }

            return kills >= int.MaxValue ? int.MaxValue : (int)kills;
        }

        public static long MaxScore(int dungeonLevel)
        {
            return (long)MaxScorePerLevel * dungeonLevel;
        }
    }

    /// <summary>关卡整体倍率作用在基线上，再交给 EnemyWaveScaling 做逐波成长。</summary>
    public static class EnemyLevelScaling
    {
        public static EnemyStatBaseline Scale(EnemyStatBaseline baseline, float hp, float damage, float speed)
        {
            return new EnemyStatBaseline(
                (int)Math.Round(baseline.MaxHp * (double)LevelCatalog.Positive(hp), MidpointRounding.AwayFromZero),
                (int)Math.Round(baseline.Damage * (double)LevelCatalog.Positive(damage), MidpointRounding.AwayFromZero),
                baseline.MoveSpeed * LevelCatalog.Positive(speed),
                baseline.DamageReduction,
                baseline.TelegraphDuration,
                baseline.AttackDuration);
        }
    }
}
