using System;
using Game.Gameplay;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨风格设置弹窗（方案乙装裱画框，960x540 参考分辨率）：
/// - 使用 InkModal 暖宣半透明淡墨遮罩 + 200ms 墨晕淡入；
/// - 装裱画框 ScrollPanel（panel-mounted），志莽行书“设  置”标题；
/// - 音量 / 画质（选中态朱砂高亮）/ 操作说明，所有文字 >= 16px，按钮统一采用 InkButton。
/// </summary>
public class SettingsUI : MonoBehaviour
{
    private ScrollPanel _panel;
    private GameObject _root;
    private InkModal _modal;
    private Text _masterVolumeLabel;
    private Text _sfxVolumeLabel;
    private InkButton[] _qualityButtons;
    private int _currentQuality;

    private float _masterVolume = 0.8f;
    private float _bgmVolume = 0.6f;
    private float _sfxVolume = 0.8f;
    private readonly string[] _qualityNames = { "低", "中", "高" };

    private void Awake()
    {
        _masterVolume = PlayerPrefs.GetFloat(AudioManager.MasterVolumePrefKey, 0.8f);
        _bgmVolume = PlayerPrefs.GetFloat(AudioManager.BgmVolumePrefKey, 0.6f);
        _sfxVolume = PlayerPrefs.GetFloat(AudioManager.SfxVolumePrefKey, 0.8f);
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

    private void OnDestroy()
    {
        var onboarding = OnboardingHost.ExistingInstance;
        if (onboarding != null)
        {
            onboarding.SetSuspended("settings", false);
            if (!onboarding.InBattle)
            {
                onboarding.RefreshMetaProgressFromState();
            }
        }
    }

    private void BuildUI()
    {
        OnboardingHost.Instance.SetSuspended("settings", true);

        var canvasGo = new GameObject("SettingsCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        InkUiLayout.EnsureCanvasScaler(canvasGo);
        canvasGo.AddComponent<GraphicRaycaster>();
        var canvasRect = canvasGo.GetComponent<RectTransform>();

        int panelW = InkUiLayout.ClampPanelWidth(560, canvasRect, 20f);
        const int panelH = 496;
        _panel = ScrollPanel.Create(canvasGo.transform, "SettingsPanel", ScrollPanelStyle.MountedPanel, new Vector2(panelW, panelH));
        _root = _panel.gameObject;
        _root.transform.localPosition = Vector3.zero;
        Transform inner = _panel.ContentRoot;

        _modal = InkModal.Attach(canvasGo.transform, _root, InkModal.DefaultFadeDuration, false, null, "Mask");

        // 志莽行书标题
        var title = CreateText(inner, "Title", "设  置", CombatUiFontProvider.FontSizeTitle, TextAnchor.MiddleCenter, UiFontRole.HeroTitle);
        title.color = ShuiMoPalette.InkBlack;
        title.rectTransform.anchoredPosition = new Vector2(0f, 176f);
        title.rectTransform.sizeDelta = new Vector2(240f, 40f);

        // 音量
        var audioTitle = CreateText(inner, "AudioLabel", "— 音量 —", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontRole.Calligraphy);
        audioTitle.color = ShuiMoPalette.InkMedium;
        audioTitle.rectTransform.anchoredPosition = new Vector2(0f, 138f);
        audioTitle.rectTransform.sizeDelta = new Vector2(200f, 26f);

        _masterVolumeLabel = CreateVolumeRow(inner, "主音量", _masterVolume, new Vector2(0f, 104f),
            v => { _masterVolume = v; PlayerPrefs.SetFloat(AudioManager.MasterVolumePrefKey, v); AudioManager.SetMasterVolumeIfReady(v); });
        CreateVolumeRow(inner, "音乐", _bgmVolume, new Vector2(0f, 70f),
            v => { _bgmVolume = v; PlayerPrefs.SetFloat(AudioManager.BgmVolumePrefKey, v); AudioManager.SetBgmVolumeIfReady(v); });
        _sfxVolumeLabel = CreateVolumeRow(inner, "音效", _sfxVolume, new Vector2(0f, 36f),
            v => { _sfxVolume = v; PlayerPrefs.SetFloat(AudioManager.SfxVolumePrefKey, v); AudioManager.SetSfxVolumeIfReady(v); });

        // 画质
        var gfxTitle = CreateText(inner, "GfxLabel", "— 画质 —", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontRole.Calligraphy);
        gfxTitle.color = ShuiMoPalette.InkMedium;
        gfxTitle.rectTransform.anchoredPosition = new Vector2(0f, 2f);
        gfxTitle.rectTransform.sizeDelta = new Vector2(200f, 26f);

        CreatePresetButtons(inner, "QualityBtns", _qualityNames, _currentQuality,
            idx =>
            {
                _currentQuality = idx;
                QualitySettings.SetQualityLevel(idx);
                PlayerPrefs.SetInt("graphics_quality", idx);
                RefreshQualityHighlight();
            }, new Vector2(0f, -32f));

        // 操作说明（标题与三行正文、底部按钮均留足垂直间距，彻底杜绝文字重叠）
        var ctrlTitle = CreateText(inner, "CtrlLabel", "— 操作说明 —", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontRole.Calligraphy);
        ctrlTitle.color = ShuiMoPalette.InkMedium;
        ctrlTitle.rectTransform.anchoredPosition = new Vector2(0f, -66f);
        ctrlTitle.rectTransform.sizeDelta = new Vector2(200f, 26f);

        var guideText = CreateText(inner, "Guide", "移动：WASD / 摇杆   攻击：J   弹反：K\n冲刺：L   重击：I   暂停：ESC\n右侧轻点攻击，上划重击，横划冲刺，长按弹反", CombatUiFontProvider.FontSizeBody, TextAnchor.UpperCenter, UiFontRole.Body);
        guideText.color = ShuiMoPalette.InkDeep;
        guideText.lineSpacing = 1.18f;
        guideText.horizontalOverflow = HorizontalWrapMode.Overflow;
        guideText.rectTransform.anchoredPosition = new Vector2(0f, -118f);
        guideText.rectTransform.sizeDelta = new Vector2(panelW - 88f, 66f);

        // 底部按钮：重看引导 / 跳过引导 / 关闭（水平均匀分布，与上方操作说明保持充足间距）
        var tutorial = InkButton.Create(
            inner,
            "BtnResetTutorial",
            "重看引导",
            InkButtonStyle.Secondary,
            new Vector2(132f, 40f),
            () => OnboardingHost.Instance.ResetAllAndRefresh(),
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        tutorial.GetComponent<RectTransform>().anchoredPosition = new Vector2(-148f, -186f);

        var skipBtn = InkButton.Create(
            inner,
            "BtnSkipOnboarding",
            "跳过引导",
            InkButtonStyle.Secondary,
            new Vector2(132f, 40f),
            () => OnboardingHost.Instance.SkipAll(),
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkDeep);
        skipBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -186f);

        var closeBtn = InkButton.Create(
            inner,
            "BtnClose",
            "关闭",
            InkButtonStyle.Secondary,
            new Vector2(132f, 40f),
            Close,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        closeBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(148f, -186f);
    }

    private Text CreateVolumeRow(Transform parent, string label, float initialValue, Vector2 pos, Action<float> onChange)
    {
        float currentValue = Mathf.Clamp01(initialValue);

        var labelText = CreateText(parent, $"VolLabel_{label}", label, CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleLeft, UiFontRole.Calligraphy);
        labelText.color = ShuiMoPalette.InkBlack;
        labelText.rectTransform.anchoredPosition = pos + new Vector2(-128f, 0f);
        labelText.rectTransform.sizeDelta = new Vector2(96f, 30f);

        var valText = CreateText(parent, $"VolVal_{label}", $"{Mathf.RoundToInt(currentValue * 100)}%", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontRole.BodyBold);
        valText.color = ShuiMoPalette.InkDeep;
        valText.rectTransform.anchoredPosition = pos + new Vector2(36f, 0f);
        valText.rectTransform.sizeDelta = new Vector2(72f, 30f);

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
        }, pos + new Vector2(100f, 0f));

        return valText;
    }

    private void CreatePresetButtons(Transform parent, string name, string[] presets, int current, Action<int> onSelect, Vector2 pos)
    {
        var groupGo = new GameObject(name);
        groupGo.transform.SetParent(parent, false);
        var groupRt = groupGo.AddComponent<RectTransform>();
        groupRt.anchoredPosition = pos;
        groupRt.sizeDelta = new Vector2(312f, 38f);

        _qualityButtons = new InkButton[presets.Length];
        const float spacing = 92f;
        for (int i = 0; i < presets.Length; i++)
        {
            var idx = i;
            var btn = CreateSmallBtn(groupGo.transform, presets[i], () => onSelect(idx),
                new Vector2((i - (presets.Length - 1) / 2f) * spacing, 0f));
            _qualityButtons[i] = btn.GetComponent<InkButton>();
        }

        RefreshQualityHighlight();
    }

    private void RefreshQualityHighlight()
    {
        if (_qualityButtons == null)
        {
            return;
        }

        for (int i = 0; i < _qualityButtons.Length; i++)
        {
            if (_qualityButtons[i] == null) continue;
            bool selected = i == _currentQuality;
            _qualityButtons[i].ConfigureStyle(
                InkButtonStyle.Secondary,
                _qualityNames[i],
                CombatUiFontProvider.FontSizeLabel,
                selected ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkDeep,
                TextAnchor.MiddleCenter,
                selected ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkPale);
        }
    }

    private static Button CreateSmallBtn(Transform parent, string text, Action onClick, Vector2 pos)
    {
        var btn = InkButton.Create(parent, $"Btn_{text}", text, InkButtonStyle.Secondary, new Vector2(56f, 36f), onClick, CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.InkBlack);
        btn.GetComponent<RectTransform>().anchoredPosition = pos;
        return btn;
    }

    private static Text CreateText(Transform parent, string name, string content, int size, TextAnchor align, UiFontRole role = UiFontRole.Body)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        var t = go.AddComponent<Text>();
        t.text = content;
        t.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, size);
        t.alignment = align;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        CombatUiFontProvider.ApplyRole(t, role);
        return t;
    }
}
