using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 流派管理器：管理当前流派、已解锁流派、流派资源与切换逻辑。
/// 离线模式持久化到 PlayerPrefs，在线模式由 OnlineProgressSyncBridge 统一与服务器存档同步。
/// </summary>
public class StyleManager : MonoBehaviour
{
    private const string UnlockedStylesPrefKey = "style_unlocked_ids";
    private const string LastStylePrefKey = "style_last_id";

    private static StyleManager _instance;

    /// <summary>当前已存在的实例（不会隐式创建 GameObject）</summary>
    public static StyleManager CurrentInstance => _instance;

    public static StyleManager Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("[StyleManager]");
                if (Application.isPlaying) DontDestroyOnLoad(go);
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

    /// <summary>已解锁流派 ID 列表（升序去重，至少包含默认流派 1）</summary>
    public IReadOnlyList<int> UnlockedStyleIds => _unlockedStyleIds.AsReadOnly();

    /// <summary>流派切换事件</summary>
    public event Action<CombatStyleID> OnStyleChanged;
    /// <summary>特殊资源变化事件</summary>
    public event Action<int, int> OnSpecialResourceChanged; // current, max
    /// <summary>已解锁流派变化事件</summary>
    public event Action<IReadOnlyList<int>> OnUnlockedStylesChanged;

    private readonly Dictionary<CombatStyleID, IStyleBehaviour> _behaviours = new Dictionary<CombatStyleID, IStyleBehaviour>();
    private readonly List<int> _unlockedStyleIds = new List<int>();
    private bool _stylesInitialized;

    private void Awake()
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

        if (_stylesInitialized)
        {
            return;
        }

        _stylesInitialized = true;
        // 注册所有流派行为
        _behaviours[CombatStyleID.Blade] = new BladeStyle();
        _behaviours[CombatStyleID.Seal] = new SealStyle();
        _behaviours[CombatStyleID.Poison] = new PoisonStyle();
        _behaviours[CombatStyleID.Blood] = new BloodStyle();
        _behaviours[CombatStyleID.Sword] = new SwordStyle();

        LoadUnlockedStylesFromPrefs();
        ApplyCurrentStyleInternal(CurrentStyleID, notify: false);
    }

    private void OnDestroy()
    {
        if (ReferenceEquals(_instance, this))
        {
            _instance = null;
        }
    }

    private void Update()
    {
        // 被动逻辑
        if (CurrentBehaviour != null)
        {
            CurrentBehaviour.PassiveUpdate();
        }
    }

    /// <summary>是否已解锁指定流派</summary>
    public bool IsStyleUnlocked(CombatStyleID styleId)
    {
        return _unlockedStyleIds.Contains((int)styleId);
    }

    /// <summary>解锁指定流派并持久化</summary>
    public bool UnlockStyle(CombatStyleID styleId)
    {
        int rawId = (int)styleId;
        if (rawId <= 0 || _unlockedStyleIds.Contains(rawId))
        {
            return false;
        }

        _unlockedStyleIds.Add(rawId);
        _unlockedStyleIds.Sort();
        SaveUnlockedStylesToPrefs();
        OnUnlockedStylesChanged?.Invoke(UnlockedStyleIds);
        return true;
    }

    /// <summary>由在线存档同步调用，覆盖已解锁流派与上次流派（不触发重复写回）</summary>
    public void ApplySyncedStyles(IReadOnlyList<int> unlockedStyleIds, int lastStyleId)
    {
        _unlockedStyleIds.Clear();
        if (unlockedStyleIds != null)
        {
            for (int i = 0; i < unlockedStyleIds.Count; i++)
            {
                int id = unlockedStyleIds[i];
                if (id > 0 && !_unlockedStyleIds.Contains(id))
                {
                    _unlockedStyleIds.Add(id);
                }
            }
        }

        if (_unlockedStyleIds.Count == 0)
        {
            _unlockedStyleIds.Add((int)CombatStyleID.Blade);
        }
        else
        {
            _unlockedStyleIds.Sort();
        }

        int resolvedStyleId = lastStyleId > 0 && _unlockedStyleIds.Contains(lastStyleId)
            ? lastStyleId
            : _unlockedStyleIds[0];

        if (Enum.IsDefined(typeof(CombatStyleID), resolvedStyleId))
        {
            ApplyCurrentStyleInternal((CombatStyleID)resolvedStyleId, notify: false);
        }

        SaveUnlockedStylesToPrefs();
    }

    /// <summary>切换流派</summary>
    public void SwitchStyle(CombatStyleID newStyle)
    {
        if (newStyle == CurrentStyleID && CurrentStyleData != null)
        {
            return;
        }

        ApplyCurrentStyleInternal(newStyle, notify: true);
        SaveUnlockedStylesToPrefs();
    }

    private void ApplyCurrentStyleInternal(CombatStyleID styleId, bool notify)
    {
        CurrentStyleID = styleId;
        CurrentStyleData = StyleDatabase.GetStyle(styleId);

        if (_behaviours.TryGetValue(styleId, out var behaviour))
        {
            CurrentBehaviour = behaviour;
        }

        SpecialResource = 0;
        if (CurrentStyleData != null)
        {
            OnSpecialResourceChanged?.Invoke(SpecialResource, CurrentStyleData.specialResourceMax);
        }

        if (notify)
        {
            OnStyleChanged?.Invoke(styleId);
        }
    }

    /// <summary>增加特殊资源</summary>
    public void AddSpecialResource(int amount)
    {
        if (CurrentStyleData == null)
        {
            CurrentStyleData = StyleDatabase.GetStyle(CurrentStyleID);
        }

        SpecialResource = Mathf.Min(CurrentStyleData.specialResourceMax, SpecialResource + amount);
        OnSpecialResourceChanged?.Invoke(SpecialResource, CurrentStyleData.specialResourceMax);
    }

    /// <summary>尝试使用特殊技能</summary>
    public bool TryUseSpecial(GameObject player)
    {
        if (CurrentStyleData == null)
        {
            CurrentStyleData = StyleDatabase.GetStyle(CurrentStyleID);
        }

        // 简化：特殊技能消耗满资源
        if (SpecialResource < CurrentStyleData.specialResourceMax) return false;

        SpecialResource = 0;
        OnSpecialResourceChanged?.Invoke(SpecialResource, CurrentStyleData.specialResourceMax);

        if (CurrentBehaviour != null)
        {
            CurrentBehaviour.ActivateSpecial(player);
        }
        return true;
    }

    /// <summary>测试辅助：重置已解锁流派状态</summary>
    public void ResetForTests(IEnumerable<int> unlockedIds = null, CombatStyleID currentStyle = CombatStyleID.Blade)
    {
        EnsureInitialized();
        _unlockedStyleIds.Clear();
        if (unlockedIds != null)
        {
            foreach (var id in unlockedIds)
            {
                if (id > 0 && !_unlockedStyleIds.Contains(id))
                {
                    _unlockedStyleIds.Add(id);
                }
            }
        }

        if (_unlockedStyleIds.Count == 0)
        {
            _unlockedStyleIds.Add((int)CombatStyleID.Blade);
        }
        else
        {
            _unlockedStyleIds.Sort();
        }

        ApplyCurrentStyleInternal(currentStyle, notify: false);
        SaveUnlockedStylesToPrefs();
    }

    public static int[] ReadLocalUnlockedStylesFromPrefs()
    {
        string raw = PlayerPrefs.GetString(UnlockedStylesPrefKey, string.Empty);
        var ids = new List<int>();
        if (!string.IsNullOrEmpty(raw))
        {
            var parts = raw.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                if (int.TryParse(parts[i], out int parsed) && parsed > 0 && !ids.Contains(parsed))
                {
                    ids.Add(parsed);
                }
            }
        }

        if (ids.Count == 0)
        {
            ids.Add((int)CombatStyleID.Blade);
        }
        else
        {
            ids.Sort();
        }

        return ids.ToArray();
    }

    public static int ReadLocalLastStyleIdFromPrefs()
    {
        int lastId = PlayerPrefs.GetInt(LastStylePrefKey, (int)CombatStyleID.Blade);
        return lastId > 0 ? lastId : (int)CombatStyleID.Blade;
    }

    private void LoadUnlockedStylesFromPrefs()
    {
        _unlockedStyleIds.Clear();
        _unlockedStyleIds.AddRange(ReadLocalUnlockedStylesFromPrefs());

        int lastId = ReadLocalLastStyleIdFromPrefs();
        if (Enum.IsDefined(typeof(CombatStyleID), lastId) && _unlockedStyleIds.Contains(lastId))
        {
            CurrentStyleID = (CombatStyleID)lastId;
        }
        else
        {
            CurrentStyleID = (CombatStyleID)_unlockedStyleIds[0];
        }
    }

    private void SaveUnlockedStylesToPrefs()
    {
        PlayerPrefs.SetString(UnlockedStylesPrefKey, string.Join(",", _unlockedStyleIds));
        PlayerPrefs.SetInt(LastStylePrefKey, (int)CurrentStyleID);
        PlayerPrefs.Save();
    }
}
