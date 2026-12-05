using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 暂停菜单（960x540 参考分辨率）：
/// - 背后采用 InkModal 半透明淡墨晕染遮罩 + 200ms 墨晕淡入（unscaledDeltaTime 支持暂停态）；
/// - 主按钮“继续游戏”为浓墨笔刷底+宣纸字，次按钮“设置”/“返回主菜单”为墨字+下方一笔淡墨；
/// - 暂停时间由场景级 BattleTimeController 统一管理。
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    public static PauseMenuUI ActiveInstance { get; private set; }

    private Canvas _canvas;
    private InkModal _modal;
    private bool _isPaused;
    private BattleTimeController _battleTimeController;
    private Game.Gameplay.TimeScaleRequestToken _pauseToken;
    private Texture2D _dividerTex;

    public bool IsPaused => _isPaused;

    public event Action OnResume;
    public event Action OnBackToMenu;
    public event Action OnSettings;

    private void Awake()
    {
        ActiveInstance = this;
        BuildCanvas();
        BuildPanel();
    }

    private void BuildCanvas()
    {
        _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 100;
        gameObject.AddComponent<GraphicRaycaster>();
        InkUiLayout.EnsureCanvasScaler(gameObject);
    }

    private void BuildPanel()
    {
        _dividerTex = InkUiArtFactory.CreateInkDividerTexture(280, 8, ShuiMoPalette.InkLight, opacity: 0.7f);

        var panel = new GameObject("Panel");
        panel.transform.SetParent(transform, false);
        var panelRect = panel.AddComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        var inkPanel = panel.AddComponent<InkPanel>();
        inkPanel.Configure(368, 312);

        // 统一淡墨晕染遮罩 + 200ms 墨晕淡入
        _modal = InkModal.Attach(transform, panel, InkModal.DefaultFadeDuration, false, null, "Overlay");

        var title = CreateText("title", "暂 停", CombatUiFontProvider.FontSizeTitle, panel.transform, UiFontWeight.Bold);
        var titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.sizeDelta = new Vector2(240f, 44f);
        titleRect.anchoredPosition = new Vector2(0f, 108f);

        var divGo = new GameObject("TitleDivider");
        divGo.transform.SetParent(panel.transform, false);
        var divRt = divGo.AddComponent<RectTransform>();
        divRt.anchoredPosition = new Vector2(0f, 76f);
        divRt.sizeDelta = new Vector2(248f, 8f);
        var divImg = divGo.AddComponent<RawImage>();
        divImg.texture = _dividerTex;
        divImg.raycastTarget = false;

        CreateButton("btn_resume", "继续游戏", new Vector2(0f, 24f), new Vector2(224f, 48f), panel.transform, InkButtonStyle.Primary, () =>
        {
            AudioManager.Instance?.PlaySFX("ui_click");
            Resume();
        });

        CreateButton("btn_settings", "设  置", new Vector2(0f, -40f), new Vector2(200f, 40f), panel.transform, InkButtonStyle.Secondary, () =>
        {
            AudioManager.Instance?.PlaySFX("ui_click");
            OnSettings?.Invoke();
        });

        CreateButton("btn_quit", "返回主菜单", new Vector2(0f, -96f), new Vector2(200f, 40f), panel.transform, InkButtonStyle.Secondary, () =>
        {
            AudioManager.Instance?.PlaySFX("ui_click");
            Close(false);
            OnBackToMenu?.Invoke();
        });

        _canvas.enabled = false;
    }

    private static void CreateButton(
        string name,
        string label,
        Vector2 pos,
        Vector2 size,
        Transform parent,
        InkButtonStyle style,
        Action onClick)
    {
        var button = InkButton.Create(parent, name, label, style, size, onClick, CombatUiFontProvider.FontSizeLabel);
        var rect = button.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
    }

    private static Text CreateText(string name, string label, int fontSize, Transform parent, UiFontWeight weight = UiFontWeight.Regular)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var txt = go.AddComponent<Text>();
        txt.text = label;
        txt.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = ShuiMoPalette.InkBlack;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        CombatUiFontProvider.Apply(txt, weight);
        return txt;
    }

    public void Pause()
    {
        _isPaused = true;
        RequestPause();
        if (_canvas != null)
        {
            _canvas.enabled = true;
        }
        _modal?.PlayFadeIn();
    }

    public void Resume()
    {
        Close(true);
    }

    public void TogglePause()
    {
        if (_isPaused)
        {
            Resume();
        }
        else
        {
            Pause();
        }
    }

    public void ConfigureBattleTimeController(BattleTimeController controller)
    {
        if (_battleTimeController == controller)
        {
            return;
        }

        ReleasePauseRequest();
        _battleTimeController = controller;
        if (_isPaused)
        {
            RequestPause();
        }
    }

    private void RequestPause()
    {
        if (_battleTimeController != null && !_pauseToken.IsValid)
        {
            _pauseToken = _battleTimeController.RequestTimeScale(
                BattleTimeController.PauseReason,
                0f);
        }
    }

    private void ReleasePauseRequest()
    {
        if (_pauseToken.IsValid && _battleTimeController != null)
        {
            _battleTimeController.ReleaseTimeScale(_pauseToken);
        }

        _pauseToken = default;
    }

    private void OnDisable()
    {
        Close(true);
    }

    private void OnDestroy()
    {
        Close(false);
        if (_dividerTex != null) { Destroy(_dividerTex); _dividerTex = null; }
        if (ReferenceEquals(ActiveInstance, this))
        {
            ActiveInstance = null;
        }
    }

    private void Close(bool notifyResume)
    {
        var wasPaused = _isPaused;
        _isPaused = false;
        ReleasePauseRequest();
        if (_canvas != null)
        {
            _canvas.enabled = false;
        }

        if (notifyResume && wasPaused)
        {
            OnResume?.Invoke();
        }
    }

    public void Show() => Pause();
    public void Hide() => Resume();
}
