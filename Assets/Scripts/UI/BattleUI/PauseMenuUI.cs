using UnityEngine;
using UnityEngine.UI;
using System;

/// <summary>
/// 暂停菜单：战斗中按 ESC 或点击右上角触控暂停按钮打开，水墨风格覆层。
/// 暂停时间由场景级 BattleTimeController 统一管理。
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    public static PauseMenuUI ActiveInstance { get; private set; }

    private Canvas _canvas;
    private bool _isPaused;
    private BattleTimeController _battleTimeController;
    private Game.Gameplay.TimeScaleRequestToken _pauseToken;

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

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
    }

    private void BuildPanel()
    {
        var overlay = new GameObject("Overlay");
        overlay.transform.SetParent(transform, false);
        var overlayImg = overlay.AddComponent<Image>();
        overlayImg.color = new Color(0x1A / 255f, 0x19 / 255f, 0x17 / 255f, 0.68f);
        var overlayRect = overlayImg.rectTransform;
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.sizeDelta = Vector2.zero;

        var panel = new GameObject("Panel");
        panel.transform.SetParent(transform, false);
        var panelRect = panel.AddComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        var inkPanel = panel.AddComponent<InkPanel>();
        inkPanel.Configure(528, 448);

        var title = CreateText("title", "暂 停", CombatUiFontProvider.FontSizeTitle, panel.transform, UiFontWeight.Bold);
        var titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.sizeDelta = new Vector2(320f, 64f);
        titleRect.anchoredPosition = new Vector2(0f, 144f);

        CreateButton("btn_resume", "继续游戏", new Vector2(0f, 40f), panel.transform, InkButtonStyle.PrimaryFrame, () =>
        {
            AudioManager.Instance?.PlaySFX("ui_click");
            Resume();
        });

        CreateButton("btn_settings", "设  置", new Vector2(0f, -48f), panel.transform, InkButtonStyle.BrushUnderline, () =>
        {
            AudioManager.Instance?.PlaySFX("ui_click");
            OnSettings?.Invoke();
        });

        CreateButton("btn_quit", "返回主菜单", new Vector2(0f, -136f), panel.transform, InkButtonStyle.BrushUnderlineSubtle, () =>
        {
            AudioManager.Instance?.PlaySFX("ui_click");
            Close(false);
            OnBackToMenu?.Invoke();
        });

        _canvas.enabled = false;
    }

    private void CreateButton(
        string name,
        string label,
        Vector2 pos,
        Transform parent,
        InkButtonStyle style,
        Action onClick)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(288f, 64f);
        rect.anchoredPosition = pos;

        var inkBtn = go.AddComponent<InkButton>();
        inkBtn.ConfigureStyle(style, label, CombatUiFontProvider.FontSizeBody);
        go.GetComponent<Button>().onClick.AddListener(() => onClick());
    }

    private Text CreateText(string name, string label, int fontSize, Transform parent, UiFontWeight weight = UiFontWeight.Regular)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var txt = go.AddComponent<Text>();
        txt.text = label;
        txt.fontSize = fontSize;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = ShuiMoPalette.InkBlack;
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
