using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 流派管理器：管理当前流派、流派资源、切换逻辑。
/// 单例模式，战斗中实时切换流派。
///
/// 流派切换规则：
/// - 可在战斗中切换，0.3s切换动画
/// - 可中断当前连击（牺牲连击换流派）
/// - Hurt/Die/Dash期间不可切换
/// </summary>
public class StyleManager : MonoBehaviour
{
    public const float SwitchCooldownSeconds = 0.3f;

    private static StyleManager _instance;
    public static StyleManager ExistingInstance => _instance;
    public static StyleManager CurrentInstance => _instance;
    public IReadOnlyList<int> UnlockedStyleIds => ReadLocalUnlockedStylesFromPrefs();
    public event System.Action<IReadOnlyList<int>> OnUnlockedStylesChanged;

    public static StyleManager Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("[StyleManager]");
                if (Application.isPlaying)
                {
                    DontDestroyOnLoad(go);
                }

                _instance = go.AddComponent<StyleManager>();
            }
            return _instance;
        }
    }

    /// <summary>当前流派ID</summary>
    public CombatStyleID CurrentStyleID { get; private set; } = CombatStyleID.Blade;
    /// <summary>当前流派数据</summary>
    public StyleData CurrentStyleData { get; private set; }
    /// <summary>当前流派行为</summary>
    public IStyleBehaviour CurrentBehaviour { get; private set; }
    /// <summary>流派特殊资源当前值</summary>
    public int SpecialResource { get; private set; }

    /// <summary>流派切换事件</summary>
    public event System.Action<CombatStyleID> OnStyleChanged;
    /// <summary>特殊资源变化事件</summary>
    public event System.Action<int, int> OnSpecialResourceChanged; // current, max

    private Dictionary<CombatStyleID, IStyleBehaviour> _behaviours = new Dictionary<CombatStyleID, IStyleBehaviour>();

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        if (Application.isPlaying)
        {
            DontDestroyOnLoad(gameObject);
        }

        RegisterBehaviours();
        ApplyStyle(StyleUnlockStore.ResolveStartStyle(), false);
    }

    void OnDestroy()
    {
        if (ReferenceEquals(_instance, this))
        {
            _instance = null;
        }
    }

    void RegisterBehaviours()
    {
        if (_behaviours.Count > 0)
        {
            return;
        }

        _behaviours[CombatStyleID.Blade] = new BladeStyle();
        _behaviours[CombatStyleID.Seal] = new SealStyle();
        _behaviours[CombatStyleID.Poison] = new PoisonStyle();
        _behaviours[CombatStyleID.Blood] = new BloodStyle();
        _behaviours[CombatStyleID.Sword] = new SwordStyle();
    }

    /// <summary>战斗开局按存档或本机记录装上流派，不计入切换次数。</summary>
    public void PrepareForBattle()
    {
        RegisterBehaviours();
        _nextSwitchTime = 0f;
        ApplyStyle(StyleUnlockStore.ResolveStartStyle(), false);
    }

    public void EnsureInitialized()
    {
        if (CurrentStyleData == null) PrepareForBattle();
    }

    public bool IsStyleUnlocked(CombatStyleID style) => StyleUnlockStore.IsUnlocked(style);
    public bool UnlockStyle(CombatStyleID style) => !IsStyleUnlocked(style) && StyleUnlockStore.TryUnlock(style, out _);
    internal void NotifyStyleUnlocked() => OnUnlockedStylesChanged?.Invoke(UnlockedStyleIds);

    public static int[] ReadLocalUnlockedStylesFromPrefs()
    {
        var ids = new SortedSet<int> { (int)CombatStyleID.Blade };
        foreach (var value in PlayerPrefs.GetString(StyleUnlockStore.UnlockedKey, "").Split(','))
            if (int.TryParse(value, out var id) && System.Enum.IsDefined(typeof(CombatStyleID), id)) ids.Add(id);
        var result = new int[ids.Count];
        ids.CopyTo(result);
        return result;
    }

    public static int ReadLocalLastStyleIdFromPrefs() => PlayerPrefs.GetInt(StyleUnlockStore.LastStyleKey, (int)CombatStyleID.Blade);

    public void ResetForTests(IEnumerable<int> unlockedIds = null, CombatStyleID currentStyle = CombatStyleID.Blade)
    {
        ApplySyncedStyles(unlockedIds == null ? null : new List<int>(unlockedIds), (int)currentStyle);
        _nextSwitchTime = 0f;
    }

    public void ApplySyncedStyles(IReadOnlyList<int> unlockedStyleIds, int lastStyleId)
    {
        var ids = new SortedSet<int> { (int)CombatStyleID.Blade };
        if (unlockedStyleIds != null)
            foreach (var id in unlockedStyleIds)
                if (System.Enum.IsDefined(typeof(CombatStyleID), id)) ids.Add(id);
        var style = ids.Contains(lastStyleId) ? (CombatStyleID)lastStyleId : CombatStyleID.Blade;
        PlayerPrefs.SetString(StyleUnlockStore.UnlockedKey, string.Join(",", ids));
        PlayerPrefs.SetInt(StyleUnlockStore.LastStyleKey, (int)style);
        PlayerPrefs.Save();
        if (CurrentStyleData == null || CurrentStyleID != style) ApplyStyle(style, false);
    }

    private void Update()
    {
        // 被动逻辑
        if (CurrentBehaviour != null)
        {
            CurrentBehaviour.PassiveUpdate();
        }
    }

    float _nextSwitchTime;

    /// <summary>切换到已解锁流派。相同流派或冷却中返回 false，不重复发事件。</summary>
    public bool SwitchStyle(CombatStyleID newStyle)
    {
        RegisterBehaviours();
        if (!StyleUnlockStore.IsUnlocked(newStyle))
        {
            return false;
        }

        if (newStyle == CurrentStyleID && CurrentStyleData != null && CurrentBehaviour != null)
        {
            return false;
        }

        if (Time.time < _nextSwitchTime)
        {
            return false;
        }

        _nextSwitchTime = Time.time + SwitchCooldownSeconds;
        ApplyStyle(newStyle, true);
        StyleUnlockStore.Remember(newStyle);
        return true;
    }

    public void NotifyAttackHit(EnemyBase enemy)
    {
        if (enemy == null)
        {
            return;
        }

        RegisterBehaviours();
        CurrentBehaviour?.OnAttackHit(enemy);
    }

    public void NotifyParrySuccess()
    {
        RegisterBehaviours();
        CurrentBehaviour?.OnParrySuccess();
    }

    void ApplyStyle(CombatStyleID newStyle, bool notify)
    {
        RegisterBehaviours();
        CurrentStyleID = newStyle;
        CurrentStyleData = StyleDatabase.GetStyle(newStyle);
        if (_behaviours.TryGetValue(newStyle, out var behaviour))
        {
            CurrentBehaviour = behaviour;
        }

        SpecialResource = 0;
        int max = CurrentStyleData != null ? CurrentStyleData.specialResourceMax : 0;
        OnSpecialResourceChanged?.Invoke(SpecialResource, max);
        if (notify)
        {
            OnStyleChanged?.Invoke(newStyle);
        }
    }

    /// <summary>增加特殊资源</summary>
    public void AddSpecialResource(int amount)
    {
        if (CurrentStyleData == null)
        {
            ApplyStyle(CurrentStyleID, false);
        }

        if (CurrentStyleData == null || amount == 0)
        {
            return;
        }

        SpecialResource = Mathf.Clamp(SpecialResource + amount, 0, CurrentStyleData.specialResourceMax);
        OnSpecialResourceChanged?.Invoke(SpecialResource, CurrentStyleData.specialResourceMax);
    }

    /// <summary>尝试使用特殊技能</summary>
    public bool TryUseSpecial(GameObject player)
    {
        if (CurrentStyleData == null)
        {
            ApplyStyle(CurrentStyleID, false);
        }

        if (player == null || CurrentStyleData == null)
        {
            return false;
        }

        if (SpecialResource < CurrentStyleData.specialResourceMax)
        {
            return false;
        }

        SpecialResource = 0;
        OnSpecialResourceChanged?.Invoke(SpecialResource, CurrentStyleData.specialResourceMax);
        CurrentBehaviour?.ActivateSpecial(player);
        VfxLibrary.PlayIfReady("ink-ripple", player.transform.position);
        return true;
    }
}
