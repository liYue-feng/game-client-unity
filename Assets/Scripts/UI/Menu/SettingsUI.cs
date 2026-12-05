using UnityEngine;
using UnityEngine.UI;
using System;

/// <summary>
/// 水墨风格设置界面 — 音量 / 画质 / 操作说明
/// 通过 SettingsUI.Show() 静态调用
/// </summary>
public class SettingsUI : MonoBehaviour
{
    private Font _font;
    private GameObject _root;
    private Texture2D _maskTexture;
    private Text _masterVolumeLabel;
    private Text _bgmVolumeLabel;
    private Text _sfxVolumeLabel;
    private Text _qualityLabel;
    private int _currentQuality;

    private float _masterVolume = 0.8f;
    private float _bgmVolume = 0.6f;
    private float _sfxVolume = 0.8f;
    private string[] _qualityNames = { "低", "中", "高" };

    void Awake()
    {
        // 加载存档设置
        _masterVolume = PlayerPrefs.GetFloat(AudioManager.MasterVolumePrefKey, 0.8f);
        _bgmVolume = PlayerPrefs.GetFloat(AudioManager.BgmVolumePrefKey, 0.6f);
        _sfxVolume = PlayerPrefs.GetFloat(AudioManager.SfxVolumePrefKey, 0.8f);
        _currentQuality = PlayerPrefs.GetInt("graphics_quality", QualitySettings.GetQualityLevel());
    }

    /// <summary>关闭回调</summary>
    public event Action OnClose;

    /// <summary> 显示设置界面（模态） </summary>
    public static SettingsUI Show()
    {
        var go = new GameObject("SettingsUI_Runtime");
        var ui = go.AddComponent<SettingsUI>();
        ui.BuildUI();
        return ui;
    }

    /// <summary> 关闭设置界面 </summary>
    public void Close()
    {
        OnClose?.Invoke();
        Destroy(gameObject);
    }

    void BuildUI()
    {
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasGo = new GameObject("SettingsCanvas");
        canvasGo.transform.SetParent(transform);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        canvasGo.AddComponent<CanvasScaler>().referenceResolution = new Vector2(1080, 1920);
        canvasGo.AddComponent<GraphicRaycaster>();

        // 暗色遮罩
        var maskGo = new GameObject("Mask");
        maskGo.transform.SetParent(canvasGo.transform, false);
        var mask = maskGo.AddComponent<RawImage>();
        _maskTexture = MakeOverlayTex(4, 4);
        mask.texture = _maskTexture;
        mask.color = new Color(0, 0, 0, 0.5f);
        var maskRect = maskGo.GetComponent<RectTransform>();
        maskRect.anchorMin = Vector2.zero;
        maskRect.anchorMax = Vector2.one;
        maskRect.sizeDelta = Vector2.zero;

        // 设置面板
        _root = CreatePanel(canvasGo.transform, "SettingsPanel", 700, 700);
        _root.transform.localPosition = Vector3.zero;

        // 标题
        var title = CreateText(_root.transform, "Title", "设  置", 56, TextAnchor.MiddleCenter);
        title.color = new Color(0.08f, 0.08f, 0.08f);
        title.rectTransform.anchoredPosition = new Vector2(0, 260);
        title.rectTransform.sizeDelta = new Vector2(400, 80);

        // === 音量 ===
        // 位置、字号按 docs/art-direction.md 第 6 节：8px 网格，正文 24、小标题 32，思源宋体。
        var legacyFont = _font;
        _font = LoadSourceHan(false);
        var audioTitle = CreateText(_root.transform, "AudioLabel", "— 音量 —", 32, TextAnchor.MiddleCenter);
        audioTitle.font = LoadSourceHan(true);
        audioTitle.color = InkDense;
        audioTitle.rectTransform.anchoredPosition = new Vector2(0, 192);
        audioTitle.rectTransform.sizeDelta = new Vector2(200, 32);

        _masterVolumeLabel = CreateVolumeRow(_root.transform, "主音量", _masterVolume, new Vector2(0, 144),
            (v) => { _masterVolume = v; PlayerPrefs.SetFloat(AudioManager.MasterVolumePrefKey, v); AudioManager.SetMasterVolumeIfReady(v); });

        _bgmVolumeLabel = CreateVolumeRow(_root.transform, "音乐", _bgmVolume, new Vector2(0, 96),
            (v) => { _bgmVolume = v; PlayerPrefs.SetFloat(AudioManager.BgmVolumePrefKey, v); AudioManager.SetBgmVolumeIfReady(v); });

        _sfxVolumeLabel = CreateVolumeRow(_root.transform, "音效", _sfxVolume, new Vector2(0, 48),
            (v) => { _sfxVolume = v; PlayerPrefs.SetFloat(AudioManager.SfxVolumePrefKey, v); AudioManager.SetSfxVolumeIfReady(v); });
        _font = legacyFont;

        // === 画质 ===
        var gfxTitle = CreateText(_root.transform, "GfxLabel", "— 画质 —", 32, TextAnchor.MiddleCenter);
        gfxTitle.color = new Color(0.3f, 0.3f, 0.3f);
        gfxTitle.rectTransform.anchoredPosition = new Vector2(0, -16);
        gfxTitle.rectTransform.sizeDelta = new Vector2(200, 32);

        CreatePresetButtons(_root.transform, "QualityBtns", _qualityNames, _currentQuality,
            (idx) =>
            {
                _currentQuality = idx;
                QualitySettings.SetQualityLevel(idx);
                PlayerPrefs.SetInt("graphics_quality", idx);
                if (_qualityLabel != null)
                    _qualityLabel.text = $"画质: {_qualityNames[idx]}";
            }, new Vector2(0, -64));

        // === 操作说明 ===
        var ctrlTitle = CreateText(_root.transform, "CtrlLabel", "— 操作说明 —", 32, TextAnchor.MiddleCenter);
        ctrlTitle.color = new Color(0.3f, 0.3f, 0.3f);
        ctrlTitle.rectTransform.anchoredPosition = new Vector2(0, -100);
        ctrlTitle.rectTransform.sizeDelta = new Vector2(200, 50);

        var guideText = CreateText(_root.transform, "Guide", "移动: WASD / 摇杆\n攻击: 鼠标左键 / J\n闪避: 右键 / K\n弹反: 空格（时机判定）\n暂停: ESC", 22, TextAnchor.MiddleLeft);
        guideText.color = new Color(0.25f, 0.25f, 0.25f);
        guideText.rectTransform.anchoredPosition = new Vector2(-100, -200);
        guideText.rectTransform.sizeDelta = new Vector2(400, 150);

        // 关闭按钮
        CreateInkButton(_root.transform, "BtnClose", "关闭", Close, new Vector2(0, -280), 200, 50);
    }

    Text CreateVolumeRow(Transform parent, string label, float initialValue, Vector2 pos, Action<float> onChange)
    {
        float currentValue = Mathf.Clamp01(initialValue);

        // 标签
        var labelText = CreateText(parent, $"VolLabel_{label}", label, 24, TextAnchor.MiddleLeft);
        labelText.color = InkDense;
        labelText.rectTransform.anchoredPosition = pos + new Vector2(-200, 0);
        labelText.rectTransform.sizeDelta = new Vector2(96, 32);

        // 值显示
        var valText = CreateText(parent, $"VolVal_{label}", $"{Mathf.RoundToInt(currentValue * 100)}%", 24, TextAnchor.MiddleCenter);
        valText.color = InkDense;
        valText.rectTransform.anchoredPosition = pos;
        valText.rectTransform.sizeDelta = new Vector2(80, 32);

        // 减号按钮
        CreateSmallBtn(parent, "−", () =>
        {
            currentValue = Mathf.Clamp01(Mathf.Round((currentValue - 0.1f) * 10f) / 10f);
            valText.text = $"{Mathf.RoundToInt(currentValue * 100)}%";
            onChange(currentValue);
        }, pos + new Vector2(-80, 0), 64, 32, 24, _font);

        // 加号按钮
        CreateSmallBtn(parent, "+", () =>
        {
            currentValue = Mathf.Clamp01(Mathf.Round((currentValue + 0.1f) * 10f) / 10f);
            valText.text = $"{Mathf.RoundToInt(currentValue * 100)}%";
            onChange(currentValue);
        }, pos + new Vector2(80, 0), 64, 32, 24, _font);

        return valText;
    }

    void CreatePresetButtons(Transform parent, string name, string[] presets, int current,
        Action<int> onSelect, Vector2 pos)
    {
        var groupGo = new GameObject(name);
        groupGo.transform.SetParent(parent, false);
        var groupRt = groupGo.AddComponent<RectTransform>();
        groupRt.anchoredPosition = pos;
        groupRt.sizeDelta = new Vector2(400, 50);

        var spacing = 280 / presets.Length;
        for (int i = 0; i < presets.Length; i++)
        {
            var idx = i;
            CreateSmallBtn(groupGo.transform, presets[i], () => onSelect(idx),
                new Vector2((i - (presets.Length - 1) / 2f) * spacing, 0));
        }
    }

    void CreateSmallBtn(Transform parent, string text, Action onClick, Vector2 pos, int width = 70, int height = 40, int fontSize = 22, Font font = null)
    {
        var go = new GameObject($"Btn_{text}");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(width, height);
        var ib = go.AddComponent<InkButton>();
        ib.buttonText = text;
        ib.fontSize = fontSize;
        go.GetComponent<Button>().onClick.AddListener(() => onClick());
        if (font == null)
        {
            return;
        }

        var label = go.GetComponentInChildren<Text>();
        if (label == null)
        {
            return;
        }

        label.font = font;
        label.fontSize = fontSize;
        label.color = InkBlack;
    }

    static readonly Color InkDense = new Color(46f / 255f, 43f / 255f, 40f / 255f, 1f);
    static readonly Color InkBlack = new Color(26f / 255f, 25f / 255f, 23f / 255f, 1f);

    Font LoadSourceHan(bool bold)
    {
        var path = bold
            ? "Fonts/SourceHanSerif/SourceHanSerifCN-Bold"
            : "Fonts/SourceHanSerif/SourceHanSerifCN-Regular";
        var font = Resources.Load<Font>(path);
        if (font != null)
        {
            return font;
        }

        if (bold)
        {
            font = Resources.Load<Font>("Fonts/SourceHanSerif/SourceHanSerifCN-Regular");
            if (font != null)
            {
                return font;
            }
        }

        return _font;
    }

    Texture2D MakeOverlayTex(int w, int h)
    {
        var tex = new Texture2D(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, Color.black);
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply();
        return tex;
    }

    #region 工具方法

    GameObject CreatePanel(Transform p, string n, int w, int h)
    {
        var go = new GameObject(n); go.transform.SetParent(p, false);
        go.AddComponent<RectTransform>().sizeDelta = new Vector2(w, h);
        var panel = go.AddComponent<InkPanel>();
        panel.Configure(w, h);
        return go;
    }

    private void OnDestroy()
    {
        if (_maskTexture != null)
        {
            Destroy(_maskTexture);
            _maskTexture = null;
        }
    }

    Text CreateText(Transform p, string n, string c, int s, TextAnchor a)
    {
        var go = new GameObject(n); go.transform.SetParent(p, false);
        go.AddComponent<RectTransform>();
        var t = go.AddComponent<Text>();
        t.text = c; t.fontSize = s; t.alignment = a; t.font = _font;
        return t;
    }

    void CreateInkButton(Transform p, string n, string t, Action cb, Vector2 pos, int w, int h)
    {
        var go = new GameObject(n); go.transform.SetParent(p, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(w, h);
        var ib = go.AddComponent<InkButton>();
        ib.buttonText = t; ib.fontSize = 28;
        go.GetComponent<Button>().onClick.AddListener(() => cb());
    }

    #endregion
}