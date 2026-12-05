using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 流派指示器：5个流派图标，当前流派高亮+资源条。
/// 按1-5键或UI按钮可切换流派。
/// </summary>
public class StyleIndicator : MonoBehaviour
{
    [Tooltip("5个流派图标")]
    public Image[] styleIcons = new Image[5];
    [Tooltip("当前流派高亮颜色")]
    public Color activeColor = new Color(1f, 0.9f, 0.3f);
    [Tooltip("非当前流派颜色")]
    public Color inactiveColor = new Color(0.4f, 0.4f, 0.4f, 0.6f);
    [Tooltip("特殊资源滑块")]
    public Slider resourceSlider;

    Text _caption;
    Image[] _seals;
    public event System.Action<int> OnStyleRequested;

    /// <summary>在战斗 HUD 上生成水墨印章条。手机切换按钮不在这里。</summary>
    public static StyleIndicator CreateSealBar(Transform parent)
    {
        var host = new GameObject("StyleSealBar");
        host.transform.SetParent(parent, false);
        var rect = host.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(16f, -104f);
        rect.sizeDelta = new Vector2(232f, 64f);

        var back = host.AddComponent<Image>();
        back.sprite = PlaceholderSpriteFactory.CreateInkPanelSprite(360, 72);
        back.color = ShuiMoPalette.AgedPaper;
        back.raycastTarget = false;

        var indicator = host.AddComponent<StyleIndicator>();
        indicator.BuildSeals(host.transform);
        indicator.Bind();
        return indicator;
    }

    private void Start()
    {
        Bind();
    }

    void Bind()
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

    void BuildSeals(Transform parent)
    {
        _seals = new Image[5];
        styleIcons = _seals;
        string[] names = { "刃", "印", "毒", "血", "剑" };

        for (int i = 0; i < names.Length; i++)
        {
            var seal = new GameObject("Seal" + names[i]);
            seal.transform.SetParent(parent, false);
            var sealRect = seal.AddComponent<RectTransform>();
            sealRect.anchorMin = new Vector2(0f, 0.5f);
            sealRect.anchorMax = new Vector2(0f, 0.5f);
            sealRect.pivot = new Vector2(0f, 0.5f);
            sealRect.anchoredPosition = new Vector2(8f + i * 44f, 8f);
            sealRect.sizeDelta = new Vector2(40f, 36f);
            var image = seal.AddComponent<Image>();
            image.sprite = PlaceholderSpriteFactory.CreateRect(48, 48, ShuiMoPalette.RicePaper);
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
            CombatUiFontProvider.ApplyRole(label, UiFontRole.Calligraphy);
            label.fontSize = 22;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = ShuiMoPalette.InkBlack;
            label.raycastTarget = false;
            label.text = names[i];
        }

        var captionObject = new GameObject("Caption");
        captionObject.transform.SetParent(parent, false);
        var captionRect = captionObject.AddComponent<RectTransform>();
        captionRect.anchorMin = new Vector2(0f, 0f);
        captionRect.anchorMax = new Vector2(1f, 0f);
        captionRect.pivot = new Vector2(0f, 0f);
        captionRect.anchoredPosition = new Vector2(16f, 4f);
        captionRect.sizeDelta = new Vector2(320f, 20f);
        _caption = captionObject.AddComponent<Text>();
        CombatUiFontProvider.ApplyRole(_caption, UiFontRole.Body);
        _caption.fontSize = 16;
        _caption.alignment = TextAnchor.MiddleLeft;
        _caption.color = ShuiMoPalette.InkDeep;
        _caption.raycastTarget = false;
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
                styleIcons[i].color = ShuiMoPalette.Vermillion;
            }
            else if (!unlocked)
            {
                styleIcons[i].color = ShuiMoPalette.InkPale;
            }
            else
            {
                styleIcons[i].color = ShuiMoPalette.AgedPaper;
            }
        }

        if (_caption != null && data != null && styles != null)
        {
            _caption.text = data.styleName + "  " + data.specialResourceName + " " + styles.SpecialResource + "/" + data.specialResourceMax;
        }

        if (resourceSlider != null && data != null && styles != null)
        {
            resourceSlider.maxValue = data.specialResourceMax;
            resourceSlider.value = styles.SpecialResource;
        }
    }
}
