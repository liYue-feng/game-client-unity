using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 天赋修正属性类型（供 CharacterStats / 战斗系统按属性查询加法和乘法修正）。
/// </summary>
public enum TalentStatType
{
    Attack = 0,
    MaxHp = 1,
    MoveSpeed = 2,
    ExpGain = 3,
    CritChance = 4,
    Lifesteal = 5,
    CooldownReduction = 6,
    StartingLevel = 7
}

/// <summary>
/// 单项属性的只读修正值（加法 + 乘法）。
/// 推荐公式：(baseValue + Flat) * (1f + Multiplier)
/// </summary>
public readonly struct StatModifierValue
{
    public static readonly StatModifierValue Zero = new StatModifierValue(0f, 0f);

    /// <summary>固定加法修正值</summary>
    public float Flat { get; }

    /// <summary>乘法比例修正值（例如 0.25 表示 +25%）</summary>
    public float Multiplier { get; }

    public StatModifierValue(float flat, float multiplier = 0f)
    {
        Flat = flat;
        Multiplier = multiplier;
    }

    public float Apply(float baseValue)
    {
        return (baseValue + Flat) * (1f + Multiplier);
    }

    public int ApplyToInt(int baseValue)
    {
        return Mathf.RoundToInt(Apply(baseValue));
    }
}

/// <summary>
/// 天赋系统产出的全量只读战斗修正器快照。
/// 供 CharacterStats.RecalculateSecondaryStats / UpdateMoveSpeed / AddExp 及战斗结算统一读取，
/// 确保升级重算属性时天赋加成不会被覆盖。
/// </summary>
public readonly struct TalentStatModifiers
{
    public const float MaxCooldownReduction = 0.5f;
    public static readonly TalentStatModifiers Zero = new TalentStatModifiers(
        StatModifierValue.Zero,
        StatModifierValue.Zero,
        StatModifierValue.Zero,
        StatModifierValue.Zero,
        StatModifierValue.Zero,
        StatModifierValue.Zero,
        StatModifierValue.Zero,
        0);

    public StatModifierValue Attack { get; }
    public StatModifierValue MaxHp { get; }
    public StatModifierValue MoveSpeed { get; }
    public StatModifierValue ExpGain { get; }
    public StatModifierValue CritChance { get; }
    public StatModifierValue Lifesteal { get; }
    public StatModifierValue CooldownReduction { get; }
    public int StartingLevelBonus { get; }

    public TalentStatModifiers(
        StatModifierValue attack,
        StatModifierValue maxHp,
        StatModifierValue moveSpeed,
        StatModifierValue expGain,
        StatModifierValue critChance,
        StatModifierValue lifesteal,
        StatModifierValue cooldownReduction,
        int startingLevelBonus)
    {
        Attack = attack;
        MaxHp = maxHp;
        MoveSpeed = moveSpeed;
        ExpGain = expGain;
        CritChance = critChance;
        Lifesteal = lifesteal;
        CooldownReduction = new StatModifierValue(
            Mathf.Clamp(cooldownReduction.Flat, 0f, MaxCooldownReduction),
            cooldownReduction.Multiplier);
        StartingLevelBonus = Mathf.Max(0, startingLevelBonus);
    }

    /// <summary>攻击力固定加成</summary>
    public int AttackBonus => Mathf.RoundToInt(Attack.Flat);

    /// <summary>最大生命固定加成</summary>
    public int MaxHpBonus => Mathf.RoundToInt(MaxHp.Flat);

    /// <summary>移动速度固定加成</summary>
    public float MoveSpeedBonus => MoveSpeed.Flat;

    /// <summary>经验获取总倍率（例如 1.25f 表示 +25%）</summary>
    public float ExpGainMultiplier => 1f + ExpGain.Multiplier;

    /// <summary>暴击率比例加成（例如 0.05f 表示 +5%）</summary>
    public float CritChanceBonus => CritChance.Flat;

    /// <summary>吸血比例（例如 0.04f 表示 4% 吸血）</summary>
    public float LifestealRate => Lifesteal.Flat;

    /// <summary>冷却缩减比例（0~0.5，例如 0.15f 表示冷却缩减 15%）</summary>
    public float CooldownReductionRate => CooldownReduction.Flat;

    /// <summary>冷却时间倍率（0.5~1.0，例如 0.85f 表示技能冷却为原来的 85%）</summary>
    public float CooldownMultiplier => Mathf.Clamp(1f - CooldownReduction.Flat, 1f - MaxCooldownReduction, 1f);

    public StatModifierValue Get(TalentStatType statType)
    {
        switch (statType)
        {
            case TalentStatType.Attack:
                return Attack;
            case TalentStatType.MaxHp:
                return MaxHp;
            case TalentStatType.MoveSpeed:
                return MoveSpeed;
            case TalentStatType.ExpGain:
                return ExpGain;
            case TalentStatType.CritChance:
                return CritChance;
            case TalentStatType.Lifesteal:
                return Lifesteal;
            case TalentStatType.CooldownReduction:
                return CooldownReduction;
            case TalentStatType.StartingLevel:
                return new StatModifierValue(StartingLevelBonus, 0f);
            default:
                return StatModifierValue.Zero;
        }
    }
}

/// <summary>
/// 天赋节点定义
/// </summary>
[Serializable]
public class TalentNode
{
    public string id;                // 唯一ID
    public string displayName;       // 显示名称
    public string description;       // 描述
    public string branch;            // 分支: sword/shield/speed/wisdom
    public int maxLevel = 5;         // 最大等级
    public int currentLevel;         // 当前等级
    public int costPerLevel = 1;     // 每级消耗天赋点
    public List<string> prerequisites = new List<string>(); // 前置天赋ID

    // 每级加成
    public float attackPerLevel;
    public float maxHpPerLevel;
    public float moveSpeedPerLevel;
    public float expGainPerLevel;
    public float critChancePerLevel;
    public float lifestealPerLevel;
    public float cooldownPerLevel;
    public float startingLevelPerLevel;  // 开局等级加成

    public bool IsMaxLevel => currentLevel >= maxLevel;
    public bool IsUnlocked => currentLevel > 0;

    public float TotalAttack => attackPerLevel * currentLevel;
    public float TotalMaxHp => maxHpPerLevel * currentLevel;
    public float TotalMoveSpeed => moveSpeedPerLevel * currentLevel;
    public float TotalExpGain => expGainPerLevel * currentLevel;
    public float TotalCritChance => critChancePerLevel * currentLevel;
    public float TotalLifesteal => lifestealPerLevel * currentLevel;
    public float TotalCooldown => cooldownPerLevel * currentLevel;
    public int TotalStartingLevel => Mathf.RoundToInt(startingLevelPerLevel * currentLevel);
}

/// <summary>
/// 天赋管理器：局外长线成长系统。
/// - 离线模式持久化到 PlayerPrefs；
/// - 在线模式与服务器 PlayerArchive.talent_points 统一同步；
/// - 通过只读 TalentStatModifiers 接口向战斗属性系统提供修正值，避免被 RecalculateSecondaryStats 覆盖。
///
/// 四个分支:
///   sword(剑) — 攻击/暴击
///   shield(盾) — 生命/吸血
///   speed(风) — 速度/冷却
///   wisdom(智) — 经验/开局等级
/// </summary>
public class TalentManager : MonoBehaviour
{
    public const int DefaultInitialPoints = 5;
    private const string PointsPrefKey = "talent_points";
    private const string SpentPrefKey = "talent_spent";

    private static TalentManager _instance;

    /// <summary>是否存在已创建的实例（不会触发隐式实例化）</summary>
    public static bool HasInstance => _instance != null;

    /// <summary>当前已存在的实例（不触发隐式创建）</summary>
    public static TalentManager CurrentInstance => _instance;

    public static TalentManager Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("[TalentManager]");
                if (Application.isPlaying) DontDestroyOnLoad(go);
                _instance = go.AddComponent<TalentManager>();
            }
            _instance.EnsureInitialized();
            return _instance;
        }
    }

    public List<TalentNode> AllTalents = new List<TalentNode>();

    /// <summary>可用天赋点</summary>
    public int AvailablePoints { get; private set; }

    /// <summary>已花费天赋点总数</summary>
    public int TotalSpentPoints { get; private set; }

    /// <summary>当前是否处于在线权威模式（以服务器存档为权威）</summary>
    public bool IsOnlineAuthoritative { get; private set; }

    public event Action OnTalentChanged;

    /// <summary>当天赋点发生变化且需要回写在线存档时触发（参数：最新可用天赋点）</summary>
    public event Action<int> OnOnlineSaveRequested;

    private bool _talentsInitialized;

    void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        if (Application.isPlaying) DontDestroyOnLoad(gameObject);

        EnsureInitialized();
    }

    public void EnsureInitialized()
    {
        if (_instance == null)
        {
            _instance = this;
        }

        if (_talentsInitialized)
        {
            return;
        }

        _talentsInitialized = true;
        InitializeTalents();
        LoadFromPrefs();
    }

    void OnDestroy()
    {
        if (ReferenceEquals(_instance, this))
        {
            _instance = null;
        }
    }

    /// <summary>
    /// 静态安全查询当前全量天赋修正器（若 TalentManager 尚未创建则返回零修正，不隐式建对象）。
    /// 推荐供 CharacterStats.RecalculateSecondaryStats / UpdateMoveSpeed / AddExp 调用。
    /// </summary>
    public static TalentStatModifiers GetActiveModifiers()
    {
        return _instance != null ? _instance.GetModifiers() : TalentStatModifiers.Zero;
    }

    /// <summary>
    /// 静态安全按属性查询单个天赋修正值（加法 + 乘法）。
    /// </summary>
    public static StatModifierValue GetActiveModifier(TalentStatType statType)
    {
        return _instance != null ? _instance.GetModifier(statType) : StatModifierValue.Zero;
    }

    /// <summary>
    /// 汇总当前所有已解锁天赋的只读修正器快照。
    /// </summary>
    public TalentStatModifiers GetModifiers()
    {
        float attackFlat = 0f;
        float maxHpFlat = 0f;
        float moveSpeedFlat = 0f;
        float expGainPercent = 0f;
        float critChancePercent = 0f;
        float lifestealPercent = 0f;
        float cooldownPercent = 0f;
        int startingLevelBonus = 0;

        for (int i = 0; i < AllTalents.Count; i++)
        {
            var node = AllTalents[i];
            if (node == null || !node.IsUnlocked)
            {
                continue;
            }

            attackFlat += node.TotalAttack;
            maxHpFlat += node.TotalMaxHp;
            moveSpeedFlat += node.TotalMoveSpeed;
            expGainPercent += node.TotalExpGain;
            critChancePercent += node.TotalCritChance;
            lifestealPercent += node.TotalLifesteal;
            cooldownPercent += node.TotalCooldown;
            startingLevelBonus += node.TotalStartingLevel;
        }

        return new TalentStatModifiers(
            attack: new StatModifierValue(attackFlat, 0f),
            maxHp: new StatModifierValue(maxHpFlat, 0f),
            moveSpeed: new StatModifierValue(moveSpeedFlat, 0f),
            expGain: new StatModifierValue(0f, expGainPercent / 100f),
            critChance: new StatModifierValue(critChancePercent / 100f, 0f),
            lifesteal: new StatModifierValue(lifestealPercent / 100f, 0f),
            cooldownReduction: new StatModifierValue(cooldownPercent / 100f, 0f),
            startingLevelBonus: startingLevelBonus);
    }

    /// <summary>
    /// 按属性返回对应的加法和乘法修正值。
    /// </summary>
    public StatModifierValue GetModifier(TalentStatType statType)
    {
        return GetModifiers().Get(statType);
    }

    /// <summary>按玩家本局等级计算应获得的战斗结算天赋点</summary>
    public static int CalculateBattleTalentPoints(int playerLevel)
    {
        return Mathf.Max(1, playerLevel / 5);
    }

    void InitializeTalents()
    {
        AllTalents.Clear();

        // === 剑分支 (攻击) ===
        AllTalents.Add(new TalentNode
        {
            id = "sword_edge", displayName = "剑锋", description = "攻击力 +3",
            branch = "sword", maxLevel = 5, attackPerLevel = 3
        });
        AllTalents.Add(new TalentNode
        {
            id = "sword_momentum", displayName = "剑势", description = "攻击力 +5，暴击率 +1%",
            branch = "sword", maxLevel = 5, attackPerLevel = 5, critChancePerLevel = 1,
            prerequisites = new List<string> { "sword_edge" }
        });
        AllTalents.Add(new TalentNode
        {
            id = "sword_mastery", displayName = "剑道", description = "攻击力 +8，暴击率 +3%",
            branch = "sword", maxLevel = 3, attackPerLevel = 8, critChancePerLevel = 3,
            prerequisites = new List<string> { "sword_momentum" }
        });
        AllTalents.Add(new TalentNode
        {
            id = "sword_blood", displayName = "饮血", description = "攻击力 +4，吸血 +2%",
            branch = "sword", maxLevel = 5, attackPerLevel = 4, lifestealPerLevel = 2,
            prerequisites = new List<string> { "sword_edge" }
        });

        // === 盾分支 (防御) ===
        AllTalents.Add(new TalentNode
        {
            id = "shield_body", displayName = "锻体", description = "最大生命 +15",
            branch = "shield", maxLevel = 5, maxHpPerLevel = 15
        });
        AllTalents.Add(new TalentNode
        {
            id = "shield_fortress", displayName = "铁壁", description = "最大生命 +25",
            branch = "shield", maxLevel = 5, maxHpPerLevel = 25,
            prerequisites = new List<string> { "shield_body" }
        });
        AllTalents.Add(new TalentNode
        {
            id = "shield_undying", displayName = "不死", description = "生命 +30，吸血 +2%",
            branch = "shield", maxLevel = 3, maxHpPerLevel = 30, lifestealPerLevel = 2,
            prerequisites = new List<string> { "shield_fortress" }
        });
        AllTalents.Add(new TalentNode
        {
            id = "shield_regen", displayName = "回生", description = "生命 +10，吸血 +0.5%",
            branch = "shield", maxLevel = 5, maxHpPerLevel = 10, lifestealPerLevel = 0.5f,
            prerequisites = new List<string> { "shield_body" }
        });

        // === 风分支 (速度) ===
        AllTalents.Add(new TalentNode
        {
            id = "speed_footwork", displayName = "步法", description = "移动速度 +0.3",
            branch = "speed", maxLevel = 5, moveSpeedPerLevel = 0.3f
        });
        AllTalents.Add(new TalentNode
        {
            id = "speed_gust", displayName = "阵风", description = "移速 +0.5，冷却缩减 +3%",
            branch = "speed", maxLevel = 5, moveSpeedPerLevel = 0.5f, cooldownPerLevel = 3,
            prerequisites = new List<string> { "speed_footwork" }
        });
        AllTalents.Add(new TalentNode
        {
            id = "speed_flash", displayName = "一闪", description = "移速 +0.8，冷却缩减 +5%",
            branch = "speed", maxLevel = 3, moveSpeedPerLevel = 0.8f, cooldownPerLevel = 5,
            prerequisites = new List<string> { "speed_gust" }
        });

        // === 智分支 (经验/功能) ===
        AllTalents.Add(new TalentNode
        {
            id = "wisdom_learn", displayName = "好学", description = "经验获取 +10%",
            branch = "wisdom", maxLevel = 5, expGainPerLevel = 10
        });
        AllTalents.Add(new TalentNode
        {
            id = "wisdom_insight", displayName = "顿悟", description = "经验获取 +15%",
            branch = "wisdom", maxLevel = 5, expGainPerLevel = 15,
            prerequisites = new List<string> { "wisdom_learn" }
        });
        AllTalents.Add(new TalentNode
        {
            id = "wisdom_prep", displayName = "备战", description = "开局等级 +1",
            branch = "wisdom", maxLevel = 3, startingLevelPerLevel = 1,
            prerequisites = new List<string> { "wisdom_insight" }
        });
        AllTalents.Add(new TalentNode
        {
            id = "wisdom_master", displayName = "宗师", description = "全属性强化",
            branch = "wisdom", maxLevel = 1,
            attackPerLevel = 3, maxHpPerLevel = 10, moveSpeedPerLevel = 0.2f,
            expGainPerLevel = 5, critChancePerLevel = 2,
            prerequisites = new List<string> { "wisdom_prep", "sword_mastery" }
        });

        Debug.Log($"[TalentManager] 初始化 {AllTalents.Count} 个天赋节点");
    }

    /// <summary>尝试解锁/升级天赋</summary>
    public bool TryUpgradeTalent(string talentId)
    {
        var node = AllTalents.Find(t => t.id == talentId);
        if (node == null) return false;
        if (node.IsMaxLevel) return false;
        if (AvailablePoints < node.costPerLevel) return false;

        // 检查前置
        foreach (var preId in node.prerequisites)
        {
            var pre = AllTalents.Find(t => t.id == preId);
            if (pre == null || !pre.IsUnlocked) return false;
        }

        AvailablePoints -= node.costPerLevel;
        TotalSpentPoints += node.costPerLevel;
        node.currentLevel++;

        PersistAfterMutation(deferOnlineSave: false);
        OnTalentChanged?.Invoke();
        Debug.Log($"[TalentManager] 天赋升级: {node.displayName} Lv.{node.currentLevel}");
        return true;
    }

    /// <summary>重置所有天赋（退还点数）</summary>
    public void ResetAll()
    {
        foreach (var node in AllTalents)
            node.currentLevel = 0;

        AvailablePoints += TotalSpentPoints;
        TotalSpentPoints = 0;
        PersistAfterMutation(deferOnlineSave: false);
        OnTalentChanged?.Invoke();
    }

    /// <summary>游戏结算时按玩家等级发放天赋点，返回实际获得的点数</summary>
    public int AddBattleTalentPoints(int playerLevel, bool deferOnlineSave = false)
    {
        int points = CalculateBattleTalentPoints(playerLevel);
        AvailablePoints += points;
        Debug.Log($"[TalentManager] 获得 {points} 天赋点 (等级{playerLevel})");
        PersistAfterMutation(deferOnlineSave);
        OnTalentChanged?.Invoke();
        return points;
    }

    /// <summary>游戏结算时添加天赋点（保留原有签名以向后兼容）</summary>
    public void AddTalentPoints(int playerLevel)
    {
        AddBattleTalentPoints(playerLevel, deferOnlineSave: false);
    }

    /// <summary>
    /// 直接发放精确数量的天赋点（用于成就领奖等固定点数奖励，不按等级折算）。
    /// 返回实际发放点数。
    /// </summary>
    public int GrantTalentPoints(int points, bool deferOnlineSave = false)
    {
        if (points <= 0)
        {
            return 0;
        }

        AvailablePoints += points;
        Debug.Log($"[TalentManager] 直接获得 {points} 天赋点");
        PersistAfterMutation(deferOnlineSave);
        OnTalentChanged?.Invoke();
        return points;
    }

    /// <summary>
    /// 由在线存档同步桥接器调用：将服务器存档中的可用天赋点应用到本地运行态。
    /// </summary>
    public void ApplySyncedAvailablePoints(int syncedPoints, bool onlineAuthoritative)
    {
        IsOnlineAuthoritative = onlineAuthoritative;
        AvailablePoints = Mathf.Max(0, syncedPoints);
        SaveToPrefs();
        OnTalentChanged?.Invoke();
    }

    /// <summary>退出在线模式时切回离线存储模式</summary>
    public void SetOfflineMode()
    {
        IsOnlineAuthoritative = false;
    }

    /// <summary>
    /// 兼容旧调用路径：开局将修正器应用到玩家。
    /// 待 CharacterStats 接入 GetActiveModifiers() 后，开局等级仍由本方法或初始化流程应用。
    /// </summary>
    public void ApplyToPlayer(CharacterStats stats)
    {
        if (stats == null)
        {
            return;
        }

        var modifiers = GetModifiers();
        if (modifiers.StartingLevelBonus > 0)
        {
            stats.level += modifiers.StartingLevelBonus;
            stats.RecalculateSecondaryStats();
        }

        stats.attack = modifiers.Attack.ApplyToInt(stats.attack);
        int hpBefore = stats.maxHp;
        stats.maxHp = modifiers.MaxHp.ApplyToInt(stats.maxHp);
        if (stats.maxHp > hpBefore)
        {
            stats.Heal(stats.maxHp - hpBefore);
        }

        stats.UpdateMoveSpeed();
        stats.moveSpeed = modifiers.MoveSpeed.Apply(stats.moveSpeed);
        Debug.Log($"[TalentManager] 天赋加成已应用 (Atk+{modifiers.AttackBonus}, HP+{modifiers.MaxHpBonus}, Spd+{modifiers.MoveSpeedBonus:F1}, Lv+{modifiers.StartingLevelBonus})");
    }

    /// <summary>检查某天赋的前置是否满足</summary>
    public bool CanUnlock(string talentId)
    {
        var node = AllTalents.Find(t => t.id == talentId);
        if (node == null || node.IsMaxLevel) return false;
        foreach (var preId in node.prerequisites)
        {
            var pre = AllTalents.Find(t => t.id == preId);
            if (pre == null || !pre.IsUnlocked) return false;
        }
        return true;
    }

    /// <summary>测试辅助：重置内存与 PlayerPrefs 状态</summary>
    public void ResetForTests(int initialPoints = DefaultInitialPoints)
    {
        EnsureInitialized();
        IsOnlineAuthoritative = false;
        AvailablePoints = Mathf.Max(0, initialPoints);
        TotalSpentPoints = 0;
        for (int i = 0; i < AllTalents.Count; i++)
        {
            AllTalents[i].currentLevel = 0;
        }

        SaveToPrefs();
        OnTalentChanged?.Invoke();
    }

    private void PersistAfterMutation(bool deferOnlineSave)
    {
        SaveToPrefs();
        if (IsOnlineAuthoritative && !deferOnlineSave)
        {
            OnOnlineSaveRequested?.Invoke(AvailablePoints);
        }
    }

    // ===== 持久化 =====

    void SaveToPrefs()
    {
        PlayerPrefs.SetInt(PointsPrefKey, AvailablePoints);
        PlayerPrefs.SetInt(SpentPrefKey, TotalSpentPoints);
        foreach (var node in AllTalents)
        {
            PlayerPrefs.SetInt($"talent_{node.id}", node.currentLevel);
        }
        PlayerPrefs.Save();
    }

    void LoadFromPrefs()
    {
        AvailablePoints = PlayerPrefs.GetInt(PointsPrefKey, DefaultInitialPoints); // 初始送5点
        TotalSpentPoints = PlayerPrefs.GetInt(SpentPrefKey, 0);
        foreach (var node in AllTalents)
        {
            node.currentLevel = PlayerPrefs.GetInt($"talent_{node.id}", 0);
        }
        Debug.Log($"[TalentManager] 加载天赋: 可用{AvailablePoints}点, 已花{TotalSpentPoints}点");
    }
}
