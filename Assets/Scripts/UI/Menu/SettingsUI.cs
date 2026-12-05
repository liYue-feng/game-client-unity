using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨风格设置弹窗（960x540 参考分辨率）：
/// - 使用 InkModal 淡墨晕染遮罩 + 200ms 墨晕淡入；
/// - 音量 / 画质 / 操作说明，所有文字 >= 16px，按钮统一采用 InkButton 主次样式。
/// </summary>
public class SettingsUI : MonoBehaviour
{
    private GameObject _root;
    private InkModal _modal;
    private Text _masterVolumeLabel;
    private Text _sfxVolumeLabel;
    private Text _qualityLabel;
    private int _currentQuality;

    private float _masterVolume = 0.8f;
    private float _sfxVolume = 0.8f;
    private readonly string[] _qualityNames = { "低", "中", "高" };

    void Awake()
    {
        _masterVolume = PlayerPrefs.GetFloat("audio_master", 0.8f);
        _sfxVolume = PlayerPrefs.GetFloat("audio_sfx", 0.8f);
        _currentQuality = Mathf.Clamp(PlayerPrefs.GetInt("graphics_quality", QualitySettings.GetQualityLevel()), 0, _qualityNames.Length - 1);
    }

    public event Action OnClose;

    public static SettingsUI Show()
    {
        var go = new GameObject("SettingsUI_Runtime");
        var ui = go.AddComponent<SettingsUI>();
        ui.BuildUI();
        return ui;
    }

    public void Close()
    {
        OnClose?.Invoke();
        Destroy(gameObject);
    }

    void BuildUI()
    {
        var canvasGo = new GameObject("SettingsCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        InkUiLayout.EnsureCanvasScaler(canvasGo);
        canvasGo.AddComponent<GraphicRaycaster>();
        var canvasRect = canvasGo.GetComponent<RectTransform>();

        int panelW = InkUiLayout.ClampPanelWidth(496, canvasRect, 20f);
        const int panelH = 448;
        _root = CreatePanel(canvasGo.transform, "SettingsPanel", panelW, panelH);
        _root.transform.localPosition = Vector3.zero;

        _modal = InkModal.Attach(canvasGo.transform, _root, InkModal.DefaultFadeDuration, false, null, "Mask");

        // 标题
        var title = CreateText(_root.transform, "Title", "设  置", CombatUiFontProvider.FontSizeTitle, TextAnchor.MiddleCenter, UiFontWeight.Bold);
        title.color = ShuiMoPalette.InkBlack;
        title.rectTransform.anchoredPosition = new Vector2(0f, 184f);
        title.rectTransform.sizeDelta = new Vector2(240f, 44f);

        // 音量
        var audioTitle = CreateText(_root.transform, "AudioLabel", "— 音量 —", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontWeight.Bold);
        audioTitle.color = ShuiMoPalette.InkMedium;
        audioTitle.rectTransform.anchoredPosition = new Vector2(0f, 136f);
        audioTitle.rectTransform.sizeDelta = new Vector2(200f, 32f);

        _masterVolumeLabel = CreateVolumeRow(_root.transform, "主音量", _masterVolume, new Vector2(0f, 92f),
            v => { _masterVolume = v; PlayerPrefs.SetFloat("audio_master", v); AudioManager.Instance?.SetMasterVolume(v); });

        _sfxVolumeLabel = CreateVolumeRow(_root.transform, "音效", _sfxVolume, new Vector2(0f, 48f),
            v => { _sfxVolume = v; PlayerPrefs.SetFloat("audio_sfx", v); AudioManager.Instance?.SetSfxVolume(v); });

        // 画质
        var gfxTitle = CreateText(_root.transform, "GfxLabel", "— 画质 —", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontWeight.Bold);
        gfxTitle.color = ShuiMoPalette.InkMedium;
        gfxTitle.rectTransform.anchoredPosition = new Vector2(0f, 0f);
        gfxTitle.rectTransform.sizeDelta = new Vector2(200f, 32f);

        CreatePresetButtons(_root.transform, "QualityBtns", _qualityNames, _currentQuality,
            idx =>
            {
                _currentQuality = idx;
                QualitySettings.SetQualityLevel(idx);
                PlayerPrefs.SetInt("graphics_quality", idx);
                if (_qualityLabel != null)
                    _qualityLabel.text = $"画质：{_qualityNames[idx]}";
            }, new Vector2(0f, -44f));

        // 操作说明
        var ctrlTitle = CreateText(_root.transform, "CtrlLabel", "— 操作说明 —", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontWeight.Bold);
        ctrlTitle.color = ShuiMoPalette.InkMedium;
        ctrlTitle.rectTransform.anchoredPosition = new Vector2(0f, -88f);
        ctrlTitle.rectTransform.sizeDelta = new Vector2(200f, 28f);

        var guideText = CreateText(_root.transform, "Guide", "移动：WASD / 摇杆   攻击：左键 / J\n闪避：右键 / K   弹反：空格   暂停：ESC", CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleCenter);
        guideText.color = ShuiMoPalette.InkDeep;
        guideText.lineSpacing = 1.2f;
        guideText.rectTransform.anchoredPosition = new Vector2(0f, -132f);
        guideText.rectTransform.sizeDelta = new Vector2(panelW - 48f, 48f);

        // 关闭按钮（次按钮）
        var closeBtn = InkButton.Create(_root.transform, "BtnClose", "关闭", InkButtonStyle.Secondary, new Vector2(144f, 40f), Close, CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.InkBlack);
        closeBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -188f);
    }

    Text CreateVolumeRow(Transform parent, string label, float initialValue, Vector2 pos, Action<float> onChange)
    {
        float currentValue = Mathf.Clamp01(initialValue);

        var labelText = CreateText(parent, $"VolLabel_{label}", label, CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleLeft, UiFontWeight.Bold);
        labelText.color = ShuiMoPalette.InkBlack;
        labelText.rectTransform.anchoredPosition = pos + new Vector2(-136f, 0f);
        labelText.rectTransform.sizeDelta = new Vector2(96f, 32f);

        var valText = CreateText(parent, $"VolVal_{label}", $"{Mathf.RoundToInt(currentValue * 100)}%", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontWeight.Regular);
        valText.color = ShuiMoPalette.InkDeep;
        valText.rectTransform.anchoredPosition = pos + new Vector2(40f, 0f);
        valText.rectTransform.sizeDelta = new Vector2(72f, 32f);

        CreateSmallBtn(parent, "-", () =>
        {
            currentValue = Mathf.Clamp01(Mathf.Round((currentValue - 0.1f) * 10f) / 10f);
            valText.text = $"{Mathf.RoundToInt(currentValue * 100)}%";
            onChange(currentValue);
        }, pos + new Vector2(-28f, 0f));

        CreateSmallBtn(parent, "+", () =>
        {
            currentValue = Mathf.Clamp01(Mathf.Round((currentValue + 0.1f) * 10f) / 10f);
            valText.text = $"{Mathf.RoundToInt(currentValue * 100)}%";
            onChange(currentValue);
        }, pos + new Vector2(108f, 0f));

        return valText;
    }

    void CreatePresetButtons(Transform parent, string name, string[] presets, int current, Action<int> onSelect, Vector2 pos)
    {
        var groupGo = new GameObject(name);
        groupGo.transform.SetParent(parent, false);
        var groupRt = groupGo.AddComponent<RectTransform>();
        groupRt.anchoredPosition = pos;
        groupRt.sizeDelta = new Vector2(320f, 40f);

        const float spacing = 96f;
        for (int i = 0; i < presets.Length; i++)
        {
            var idx = i;
            CreateSmallBtn(groupGo.transform, presets[i], () => onSelect(idx),
                new Vector2((i - (presets.Length - 1) / 2f) * spacing, 0f));
        }
    }

    void CreateSmallBtn(Transform parent, string text, Action onClick, Vector2 pos)
    {
        var btn = InkButton.Create(parent, $"Btn_{text}", text, InkButtonStyle.Secondary, new Vector2(56f, 36f), onClick, CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.InkBlack);
        btn.GetComponent<RectTransform>().anchoredPosition = pos;
    }

    private static GameObject CreatePanel(Transform parent, string name, int w, int h)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>().sizeDelta = new Vector2(w, h);
        var panel = go.AddComponent<InkPanel>();
        panel.Configure(w, h);
        return go;
    }

    private static Text CreateText(Transform parent, string name, string content, int size, TextAnchor align, UiFontWeight weight = UiFontWeight.Regular)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        var t = go.AddComponent<Text>();
        t.text = content;
        t.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, size);
        t.alignment = align;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        CombatUiFontProvider.Apply(t, weight);
        return t;
    }
}
