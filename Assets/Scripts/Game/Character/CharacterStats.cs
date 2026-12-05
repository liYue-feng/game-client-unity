using UnityEngine;
using System;

/// <summary>
/// 角色属性组件：HP、耐力、经验值、战斗数值。
/// 按《代号·剑》设计文档：一级属性(力/内/体/精/悟) → 二级属性转换。
/// 挂在角色 GameObject 上，由 PlayerStateMachine 和 EnemyBase 读取。
/// 所有数值变化通过事件通知 UI 层，实现数据与显示解耦。
/// </summary>
public class CharacterStats : MonoBehaviour
{
    [Header("一级属性（基础，影响所有二级属性）")]
    public PrimaryAttributes primary = PrimaryAttributes.Default;

    [Header("当前战斗流派")]
    public CombatStyle combatStyle = CombatStyle.Sword;

    [Header("生命值")]
    [Tooltip("最大生命值")]
    public int maxHp = 100;
    [Tooltip("当前生命值，运行时由代码修改")]
    public int currentHp;

    [Header("耐力")]
    [Tooltip("最大耐力值")]
    public int maxStamina = 100;
    [Tooltip("当前耐力值")]
    public int currentStamina;
    [Tooltip("耐力回复速率（点/秒）")]
    public float staminaRegenRate = 20f;
    [Tooltip("耐力使用后延迟回复时间（秒）")]
    public float staminaRegenDelay = 1.0f;

    [Header("经验值与等级")]
    [Tooltip("当前等级")]
    public int level = 1;
    [Tooltip("当前经验值")]
    public int currentExp;
    [Tooltip("升级所需基础经验")]
    public int baseExpToLevel = 10;
    [Tooltip("每级经验增量系数")]
    public float expGrowthRate = 1.5f;

    [Header("基础战斗数值")]
    [Tooltip("基础攻击力（由一级属性计算得出，直接修改仅用于测试）")]
    public int attack = 10;
    [Tooltip("基础移动速度")]
    public float moveSpeed = 5f;
    [Tooltip("基础冲刺速度")]
    public float baseDashSpeed = 15f;
    public float dashSpeed => baseDashSpeed;
    [Tooltip("冲刺持续时间")]
    public float dashDuration = 0.2f;
    [Tooltip("冲刺冷却时间")]
    public float dashCooldown = 0.5f;

    [Header("暴击属性")]
    [Tooltip("暴击伤害加成（百分比，0.5=+50%暴击伤害）")]
    public float critDamageBonus = 0f;
    [Tooltip("道具提供的暴击值加成")]
    public int extraCritValue = 0;

    [Tooltip("吸血百分点数。2 表示 2%，由背包和天赋在重算时写入。")]
    public float lifestealPercent;

    [Tooltip("经验获取倍率。1 表示无加成，由背包和天赋在重算时写入。")]
    public float expGainMultiplier = 1f;

    [Header("伤害减免")]
    [Tooltip("全局伤害减免（0-1）")]
    public float damageReduction = 0f;

    /// <summary>二级属性缓存（由一级属性+等级系数计算）</summary>
    public SecondaryAttributes Secondary { get; private set; }

    /// <summary>HP 变化时触发，参数为 (currentHp, maxHp)</summary>
    public event Action<int, int> OnHpChanged;
    /// <summary>耐力变化时触发，参数为 (currentStamina, maxStamina)</summary>
    public event Action<int, int> OnStaminaChanged;
    /// <summary>角色死亡时触发</summary>
    public event Action OnDeath;
    /// <summary>经验值变化时触发，参数为 (currentExp, expToNextLevel)</summary>
    public event Action<int, int> OnExpChanged;
    /// <summary>升级时触发，参数为 (newLevel)</summary>
    public event Action<int> OnLevelUp;

    public const float HurtInvulnerabilitySeconds = 0.5f;

    private float _lastStaminaUseTime;
    private float _hpRegenAccumulator;
    private float _hpRegenResumeAt;
    public float BattleRegenScale { get; set; } = 1f;
    private float _hurtInvulnerableUntil;
    private bool _dashInvulnerable;
    private float _baseDashCooldown = -1f;

    public bool IsInvulnerable => _dashInvulnerable || Time.time < _hurtInvulnerableUntil;

    /// <summary>是否已死亡</summary>
    public bool IsDead => currentHp <= 0;

    /// <summary>获取当前等级升到下一级所需经验</summary>
    public int ExpToNextLevel => Mathf.RoundToInt(baseExpToLevel * Mathf.Pow(expGrowthRate, level - 1));

    private void Awake()
    {
        if (_baseDashCooldown < 0f)
        {
            _baseDashCooldown = dashCooldown;
        }

        currentExp = 0;
        RecalculateSecondaryStats();
        currentHp = maxHp;
        currentStamina = maxStamina;
        OnHpChanged?.Invoke(currentHp, maxHp);
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
    }

    public void SetDashInvulnerable(bool value)
    {
        _dashInvulnerable = value;
    }

    public void GrantInvulnerability(float seconds)
    {
        if (seconds <= 0f)
        {
            return;
        }

        _hurtInvulnerableUntil = Mathf.Max(_hurtInvulnerableUntil, Time.time + seconds);
    }

    /// <summary>
    /// 根据一级属性和等级重新计算所有二级属性。
    /// 在一级属性变化或升级后调用。
    /// </summary>
    public void RecalculateSecondaryStats()
    {
        // 从背包获取一级属性加成
        PrimaryAttributes bonus = PrimaryAttributes.Zero;
        if (Inventory.Instance != null)
        {
            bonus = Inventory.Instance.TotalPrimaryBonus;
        }

        PrimaryAttributes total = primary + bonus;
        Secondary = PrimaryAttributeConverter.Convert(total, level);

        // 更新传统字段（向后兼容）
        maxHp = Secondary.maxHp;
        maxStamina = Secondary.maxStamina;
        staminaRegenRate = Secondary.staminaRegen;
        attack = Secondary.GetAtk(combatStyle);
        ApplyLayeredBonuses();

        // HP 和耐力不低于基础值
        currentHp = Mathf.Min(currentHp, maxHp);
        currentStamina = Mathf.Min(currentStamina, maxStamina);

        OnHpChanged?.Invoke(currentHp, maxHp);
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
    }

    /// <summary>
    /// 背包和天赋的扁平加成只在这里叠一次。升级重算会再次进入，天赋不会丢。
    /// </summary>
    void ApplyLayeredBonuses()
    {
        if (_baseDashCooldown < 0f)
        {
            _baseDashCooldown = dashCooldown;
        }

        var inventory = Inventory.ExistingInstance;
        var talents = TalentModifierAccess.GetActiveModifiers();
        if (inventory != null)
        {
            attack += Mathf.RoundToInt(inventory.TotalAttackBonus);
            maxHp += Mathf.RoundToInt(inventory.TotalMaxHpBonus);
            extraCritValue = Mathf.RoundToInt(inventory.TotalCritBonus);
            critDamageBonus = inventory.TotalCritDamageBonus / 100f;
        }
        else
        {
            extraCritValue = 0;
            critDamageBonus = 0f;
        }

        attack += talents.AttackBonus;
        maxHp += talents.MaxHpBonus;
        int talentCritPoints = Mathf.RoundToInt(
            talents.CritChanceBonus * DamageCalculator.CritLevelCoefficient(Mathf.Max(1, level)));
        extraCritValue += talentCritPoints;

        float lifesteal = inventory != null ? inventory.TotalLifestealBonus : 0f;
        lifesteal += talents.LifestealRate * 100f;
        lifestealPercent = lifesteal;

        float expMultiplier = 1f;
        if (inventory != null)
        {
            expMultiplier += inventory.TotalExpBonus / 100f;
        }

        expMultiplier += talents.ExpGainMultiplier - 1f;
        expGainMultiplier = expMultiplier;

        float cooldown = RunGrowthRules.CooldownFraction(CombinedCooldownPercent());
        dashCooldown = _baseDashCooldown * (1f - cooldown);
    }

    /// <summary>背包冷却百分点数，加上天赋冷却比例换算的百分点数。</summary>
    public float CombinedCooldownPercent()
    {
        float percent = 0f;
        var inventory = Inventory.ExistingInstance;
        if (inventory != null)
        {
            percent += inventory.TotalCooldownBonus;
        }

        percent += TalentModifierAccess.GetActiveModifiers().CooldownReductionRate * 100f;
        return percent;
    }

    /// <summary>
    /// 先重算二级属性（其中已经包含背包和天赋），满血时把当前生命补到新上限。
    /// </summary>
    public void ApplyInventoryBonuses()
    {
        if (_baseDashCooldown < 0f)
        {
            _baseDashCooldown = dashCooldown;
        }

        bool wasFull = maxHp > 0 && currentHp >= maxHp;
        RecalculateSecondaryStats();
        currentHp = wasFull ? maxHp : Mathf.Min(currentHp, maxHp);
        UpdateMoveSpeed();
        OnHpChanged?.Invoke(currentHp, maxHp);
    }

    /// <summary>
    /// 增加一级属性（来自装备/道具加成）。
    /// </summary>
    public void AddPrimaryBonus(int str, int inner, int vit, int spi, int comp)
    {
        primary.strength += str;
        primary.innerForce += inner;
        primary.vitality += vit;
        primary.spirit += spi;
        primary.comprehension += comp;
        RecalculateSecondaryStats();
    }

    /// <summary>
    /// 受到 HP 伤害。扣减 HP 并触发事件。
    /// </summary>
    public void TakeDamage(int amount)
    {
        if (IsDead) return;
        if (amount > 0 && IsInvulnerable) return;
        if (amount > 0 && BattleRegenScale < 1f) _hpRegenResumeAt = Time.time + 4f;

        currentHp = Mathf.Max(0, currentHp - amount);
        OnHpChanged?.Invoke(currentHp, maxHp);

        if (currentHp <= 0)
        {
            OnDeath?.Invoke();
        }
    }

    public void RaiseDeathEvent()
    {
        OnDeath?.Invoke();
    }

    /// <summary>
    /// 受到耐力伤害。
    /// </summary>
    public void TakeStaminaDamage(int amount)
    {
        if (IsDead) return;
        currentStamina = Mathf.Max(0, currentStamina - amount);
        _lastStaminaUseTime = Time.time;
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);

        // 耐力归零 → 破防状态（虚弱）
        if (currentStamina <= 0)
        {
            CombatEvents.InvokeStaminaBreak(transform.position);
        }
    }

    /// <summary>
    /// 恢复生命值。不会超过 maxHp。
    /// </summary>
    public void PayHealth(int amount)
    {
        if (IsDead || amount <= 0) return;

        currentHp = Mathf.Max(0, currentHp - amount);
        OnHpChanged?.Invoke(currentHp, maxHp);
        if (currentHp <= 0)
        {
            OnDeath?.Invoke();
        }
    }

    public void Heal(int amount)
    {
        if (IsDead || amount <= 0) return;

        currentHp = Mathf.Min(maxHp, currentHp + amount);
        OnHpChanged?.Invoke(currentHp, maxHp);
    }

    public void TickHpRegen(float deltaTime)
    {
        if (IsDead || deltaTime <= 0f || currentHp >= maxHp || Time.time < _hpRegenResumeAt) return;

        float rate = Secondary.hpRegen * BattleRegenScale;
        if (rate <= 0f) return;

        _hpRegenAccumulator += rate * deltaTime;
        int whole = Mathf.FloorToInt(_hpRegenAccumulator);
        if (whole <= 0) return;

        _hpRegenAccumulator -= whole;
        Heal(whole);
    }

    public void ApplyLifesteal(int damageDealt)
    {
        if (IsDead || damageDealt <= 0) return;

        if (lifestealPercent <= 0f) return;

        int amount = Mathf.RoundToInt(damageDealt * lifestealPercent / 100f);
        if (amount > 0)
        {
            Heal(amount);
        }
    }

    /// <summary>
    /// 尝试消耗耐力。如果不足返回 false，不扣减。
    /// 成功时扣减并重置回复延迟计时器。
    /// </summary>
    public bool TryUseStamina(int cost)
    {
        if (currentStamina < cost) return false;
        currentStamina -= cost;
        _staminaRegenRemainder = 0f;
        _lastStaminaUseTime = Time.time;
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        return true;
    }

    /// <summary>
    /// 强制消耗耐力，即使不足也扣到 0。
    /// </summary>
    public void ForceUseStamina(int cost)
    {
        currentStamina = Mathf.Max(0, currentStamina - cost);
        _staminaRegenRemainder = 0f;
        _lastStaminaUseTime = Time.time;
        OnStaminaChanged?.Invoke(currentStamina, maxStamina);
    }

    private float _staminaRegenRemainder;

    /// <summary>累积未满一点的回复量，避免高帧率下逐帧取整为零。</summary>
    public void RegenStamina()
    {
        if (IsDead) return;
        if (currentStamina >= maxStamina) return;
        if (Time.time - _lastStaminaUseTime < staminaRegenDelay) return;

        _staminaRegenRemainder += Mathf.Max(0f, staminaRegenRate) * Time.deltaTime;
        int regenAmount = Mathf.FloorToInt(_staminaRegenRemainder);
        if (regenAmount <= 0) return;

        int oldStamina = currentStamina;
        currentStamina = Mathf.Min(maxStamina, currentStamina + regenAmount);
        _staminaRegenRemainder = currentStamina == maxStamina ? 0f : _staminaRegenRemainder - regenAmount;
        if (currentStamina != oldStamina)
        {
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        }
    }

    /// <summary>
    /// 增加经验值，检查是否升级。升级时重新计算二级属性。
    /// </summary>
    public void AddExp(int amount)
    {
        if (amount <= 0) return;

        currentExp += amount;

        while (currentExp >= ExpToNextLevel)
        {
            currentExp -= ExpToNextLevel;
            level++;
            ApplyInventoryBonuses();
            AudioManager.Instance?.PlaySFX("levelup");
            OnLevelUp?.Invoke(level);
        }

        OnExpChanged?.Invoke(currentExp, ExpToNextLevel);
    }

    /// <summary>更新移动速度（调用Inventory总加成）</summary>
    public void UpdateMoveSpeed()
    {
        float bonus = 0f;
        var inventory = Inventory.ExistingInstance;
        if (inventory != null)
        {
            bonus += inventory.TotalSpeedBonus;
        }

        bonus += TalentModifierAccess.GetActiveModifiers().MoveSpeedBonus;
        moveSpeed = 5f + bonus;
    }
}
