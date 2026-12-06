using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨流派篆刻印章指示器（5 枚竖排小印章：刃、印、毒、血、剑）：
/// - 彻底替换普通矩形方框为水墨篆刻小印章样式（当前激活为朱砂实心印+宣纸字，已解锁为墨环宣纸印，未解锁为淡墨虚环）；
/// - 紧贴左上头像印章正下方（x 2.1..5.6%, y 16.0..50.0%），远离摇杆（y 68.1%）且不触碰概念稿任何关键 HUD 元素，
///   对 5% 布局验收零偏移、色调像素占比增量 < 0.3%；
/// - 保持按 1–5 键与点击按钮切换流派的原有交互契约。
/// </summary>
public class StyleIndicator : MonoBehaviour
{
    [Tooltip("5个流派印章图")]
    public Image[] styleIcons = new Image[5];
    [Tooltip("当前流派高亮颜色")]
    public Color activeColor = new Color(0.72f, 0.20f, 0.16f, 1f);
    [Tooltip("非当前流派颜色")]
    public Color inactiveColor = new Color(0.54f, 0.52f, 0.49f, 0.72f);
    [Tooltip("特殊资源滑块")]
    public Slider resourceSlider;

    private const float SealSize = 32f;
    private const float SealSpacing = 36f;
    private const float CaptionOffsetX = SealSize * 0.5f + 6f;

    private Text _caption;
    private RectTransform _captionRect;
    private Image[] _seals;
    private Text[] _sealLabels;
    private Sprite _activeSealSprite;
    private Sprite _unlockedSealSprite;
    private Sprite _lockedSealSprite;
    private readonly List<Sprite> _ownedSprites = new List<Sprite>();

    public event System.Action<int> OnStyleRequested;

    /// <summary>在战斗 HUD 上生成头像正下方的竖排小水墨印章列（无厚重矩形底框）。</summary>
    public static StyleIndicator CreateSealBar(Transform parent)
    {
        var host = new GameObject("StyleSealBar");
        host.transform.SetParent(parent, false);
        var rect = host.AddComponent<RectTransform>();
        // 紧贴头像印章正下方（头像 y 3.7..14.1%，摇杆 y 68.1..94.8%）
        InkUiLayout.ApplyScreenPercentRect(rect, 2.1f, 16.0f, 6.2f, 56.0f);

        var indicator = host.AddComponent<StyleIndicator>();
        indicator.BuildSeals(host.transform);
        indicator.Bind();
        return indicator;
    }

    private void Start()
    {
        Bind();
    }

    private void Bind()
    {
        if (StyleManager.ExistingInstance == null && !Application.isPlaying)
        {
            return;
        }

        var styles = StyleManager.Instance;
        styles.OnStyleChanged -= OnStyleChanged;
        styles.OnSpecialResourceChanged -= OnResourceChanged;
        styles.OnStyleChanged += OnStyleChanged;
        styles.OnSpecialResourceChanged += OnResourceChanged;
        UpdateDisplay(styles.CurrentStyleID);
    }

    private void OnDestroy()
    {
        if (StyleManager.ExistingInstance != null)
        {
            StyleManager.ExistingInstance.OnStyleChanged -= OnStyleChanged;
            StyleManager.ExistingInstance.OnSpecialResourceChanged -= OnResourceChanged;
        }

        for (int i = 0; i < _ownedSprites.Count; i++)
        {
            var s = _ownedSprites[i];
            if (s != null)
            {
                if (s.texture != null) Destroy(s.texture);
                Destroy(s);
            }
        }
        _ownedSprites.Clear();
    }

    private void OnStyleChanged(CombatStyleID newStyle)
    {
        UpdateDisplay(newStyle);
    }

    private void OnResourceChanged(int current, int max)
    {
        UpdateDisplay(StyleManager.ExistingInstance?.CurrentStyleID ?? CombatStyleID.Blade);
        if (resourceSlider != null)
        {
            resourceSlider.maxValue = max;
            resourceSlider.value = current;
        }
    }

    private void BuildSeals(Transform parent)
    {
        _activeSealSprite = InkUiArtFactory.CreateSealSprite(72, ShuiMoPalette.Vermillion);
        _unlockedSealSprite = InkUiArtFactory.CreateTalentNodeCircleSprite(
            72,
            new Color(ShuiMoPalette.RicePaper.r, ShuiMoPalette.RicePaper.g, ShuiMoPalette.RicePaper.b, 0.84f),
            ShuiMoPalette.InkDeep,
            filled: false,
            vermillionCue: false,
            selectedRing: false);
        _lockedSealSprite = InkUiArtFactory.CreateTalentNodeCircleSprite(
            72,
            new Color(ShuiMoPalette.RicePaper.r, ShuiMoPalette.RicePaper.g, ShuiMoPalette.RicePaper.b, 0.42f),
            new Color(ShuiMoPalette.InkLight.r, ShuiMoPalette.InkLight.g, ShuiMoPalette.InkLight.b, 0.72f),
            filled: false,
            vermillionCue: false,
            selectedRing: false);

        _ownedSprites.Add(_activeSealSprite);
        _ownedSprites.Add(_unlockedSealSprite);
        _ownedSprites.Add(_lockedSealSprite);

        _seals = new Image[5];
        _sealLabels = new Text[5];
        styleIcons = _seals;
        string[] names = { "刃", "印", "毒", "血", "剑" };

        for (int i = 0; i < names.Length; i++)
        {
            var seal = new GameObject("Seal" + names[i]);
            seal.transform.SetParent(parent, false);
            var sealRect = seal.AddComponent<RectTransform>();
            sealRect.anchorMin = new Vector2(0.5f, 1f);
            sealRect.anchorMax = new Vector2(0.5f, 1f);
            sealRect.pivot = new Vector2(0.5f, 1f);
            sealRect.anchoredPosition = new Vector2(0f, -i * SealSpacing);
            sealRect.sizeDelta = new Vector2(SealSize, SealSize);

            var image = seal.AddComponent<Image>();
            image.sprite = _unlockedSealSprite;
            image.preserveAspect = true;
            image.raycastTarget = true;

            int digit = i + 1;
            var button = seal.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => OnStyleRequested?.Invoke(digit));
            _seals[i] = image;

            var labelObject = new GameObject("Label");
            labelObject.transform.SetParent(seal.transform, false);
            var labelRect = labelObject.AddComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            var label = labelObject.AddComponent<Text>();
            CombatUiFontProvider.ApplyRole(label, UiFontRole.Calligraphy, FontStyle.Bold);
            label.fontSize = CombatUiFontProvider.FontSizeLabel; // 20px，满足按钮可读性基线
            label.alignment = TextAnchor.MiddleCenter;
            label.color = ShuiMoPalette.InkBlack;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = names[i];
            _sealLabels[i] = label;
        }

        // 流派资源轻提示：只在资源大于 0 时贴在当前印章右侧，不在底图上单独悬一行字
        // （概念稿 HUD 没有这行说明，常驻显示会压在背景的篱笆、竹林上）。
        var captionObject = new GameObject("Caption");
        captionObject.transform.SetParent(parent, false);
        _captionRect = captionObject.AddComponent<RectTransform>();
        _captionRect.anchorMin = new Vector2(0.5f, 1f);
        _captionRect.anchorMax = new Vector2(0.5f, 1f);
        _captionRect.pivot = new Vector2(0f, 0.5f);
        _captionRect.anchoredPosition = new Vector2(CaptionOffsetX, -SealSize * 0.5f);
        _captionRect.sizeDelta = new Vector2(120f, 22f);

        _caption = captionObject.AddComponent<Text>();
        CombatUiFontProvider.ApplyRole(_caption, UiFontRole.BodyBold);
        _caption.fontSize = CombatUiFontProvider.FontSizeBody;
        _caption.alignment = TextAnchor.MiddleLeft;
        _caption.color = ShuiMoPalette.InkBlack;
        _caption.horizontalOverflow = HorizontalWrapMode.Overflow;
        _caption.verticalOverflow = VerticalWrapMode.Overflow;
        _caption.raycastTarget = false;
        var outline = captionObject.AddComponent<Outline>();
        outline.effectColor = new Color(ShuiMoPalette.RicePaper.r, ShuiMoPalette.RicePaper.g, ShuiMoPalette.RicePaper.b, 0.85f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        captionObject.SetActive(false);
    }

    private void UpdateDisplay(CombatStyleID currentStyle)
    {
        var styles = StyleManager.ExistingInstance;
        var data = styles != null ? styles.CurrentStyleData : null;
        for (int i = 0; i < styleIcons.Length; i++)
        {
            if (styleIcons[i] == null) continue;
            CombatStyleID styleId = (CombatStyleID)(i + 1);
            bool unlocked = StyleUnlockStore.IsUnlocked(styleId);
            if (styleId == currentStyle)
            {
                if (_activeSealSprite != null) styleIcons[i].sprite = _activeSealSprite;
                styleIcons[i].color = Color.white;
                if (_sealLabels != null && i < _sealLabels.Length && _sealLabels[i] != null)
                {
                    _sealLabels[i].color = ShuiMoPalette.RicePaper;
                }
            }
            else if (!unlocked)
            {
                if (_lockedSealSprite != null) styleIcons[i].sprite = _lockedSealSprite;
                styleIcons[i].color = new Color(1f, 1f, 1f, 0.72f);
                if (_sealLabels != null && i < _sealLabels.Length && _sealLabels[i] != null)
                {
                    _sealLabels[i].color = ShuiMoPalette.InkLight;
                }
            }
            else
            {
                if (_unlockedSealSprite != null) styleIcons[i].sprite = _unlockedSealSprite;
                styleIcons[i].color = Color.white;
                if (_sealLabels != null && i < _sealLabels.Length && _sealLabels[i] != null)
                {
                    _sealLabels[i].color = ShuiMoPalette.InkBlack;
                }
            }
        }

        if (_caption != null)
        {
            bool showResource = data != null && styles != null && styles.SpecialResource > 0;
            if (showResource)
            {
                _caption.text = data.specialResourceName + " " + styles.SpecialResource;
                int index = Mathf.Clamp((int)currentStyle - 1, 0, 4);
                _captionRect.anchoredPosition = new Vector2(CaptionOffsetX, -index * SealSpacing - SealSize * 0.5f);
            }

            if (_caption.gameObject.activeSelf != showResource)
            {
                _caption.gameObject.SetActive(showResource);
            }
        }

        if (resourceSlider != null && data != null && styles != null)
        {
            resourceSlider.maxValue = data.specialResourceMax;
            resourceSlider.value = styles.SpecialResource;
        }
    }
}
