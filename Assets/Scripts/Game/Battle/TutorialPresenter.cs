using Game.Gameplay;
using Game.Gameplay.Onboarding;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 战斗场景新手引导驱动器：
/// - 替换旧的四步本地 TutorialSequence 路径，全面改为由 OnboardingHost.Instance.Director 驱动；
/// - 逐帧同步 InputMediator 的脚本输入来源，自动游玩或注入输入时隐藏且不写进度；
/// - 仅在可操作帧把真实输入转给 Director.ObserveTutorialInput，并用非缩放时间推进可见计时；
/// - 视觉容器与纸条由水墨引导展示层统一渲染（步骤 3 进一步补全水墨视觉与指向圈）。
/// </summary>
public sealed class TutorialPresenter : MonoBehaviour
{
    private OnboardingHost _host;
    private OnboardingDirector _director;
    private InputMediator _input;
    private PlayerInputBridge _inputBridge;
    private CharacterStats _playerStats;

    private GameObject _canvasObject;
    private GameObject _strip;
    private Text _label;
    private Texture2D _paper;
    private bool _subscribed;
    private bool _isHintPresented;

    private void Start()
    {
        _host = OnboardingHost.Instance;
        _director = _host.Director;
        ResolvePlayerReferences();
        BuildStrip();
        Subscribe();
        SyncAutomationAndRefresh();
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (_paper != null)
        {
            Destroy(_paper);
            _paper = null;
        }
    }

    private void Update()
    {
        if (_host == null)
        {
            _host = OnboardingHost.Instance;
            _director = _host.Director;
            Subscribe();
        }

        if (_input == null || _inputBridge == null || _playerStats == null)
        {
            ResolvePlayerReferences();
        }

        _host.SyncAutomatedFromInput(_input);

        if (CanObservePlayerInput())
        {
            _director.ObserveTutorialInput(
                _input.MoveInput,
                _input.AttackPressed,
                _input.DashPressed,
                _input.ParryPressed,
                Time.deltaTime);
        }

        Refresh();

        if (_isHintPresented && _strip != null && _strip.activeInHierarchy)
        {
            _director.TickVisibleHint(Time.unscaledDeltaTime);
        }
    }

    private void ResolvePlayerReferences()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            _input = player.GetComponent<InputMediator>();
            _inputBridge = player.GetComponent<PlayerInputBridge>();
            _playerStats = player.GetComponent<CharacterStats>();
        }
        else if (_input == null)
        {
            _input = FindObjectOfType<InputMediator>();
        }
    }

    private bool CanObservePlayerInput()
    {
        if (_director == null || _input == null)
        {
            return false;
        }

        if (_input.ScriptedInputSupplier != null || _host.IsAutomated)
        {
            return false;
        }

        if (Time.timeScale <= 0f)
        {
            return false;
        }

        if (_inputBridge != null && !_inputBridge.InputEnabled)
        {
            return false;
        }

        if (_playerStats != null && _playerStats.IsDead)
        {
            return false;
        }

        return true;
    }

    private void Subscribe()
    {
        if (_subscribed || _director == null)
        {
            return;
        }

        _director.HintChanged += HandleHintChanged;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_subscribed || _director == null)
        {
            return;
        }

        _director.HintChanged -= HandleHintChanged;
        _subscribed = false;
    }

    private void HandleHintChanged(OnboardingStep _)
    {
        Refresh();
    }

    private void SyncAutomationAndRefresh()
    {
        _host.SyncAutomatedFromInput(_input);
        Refresh();
    }

    private void Refresh()
    {
        if (_strip == null || _label == null || _director == null)
        {
            _isHintPresented = false;
            return;
        }

        var step = _director.CurrentHint;
        if (step == null || _host.IsAutomated)
        {
            _isHintPresented = false;
            if (_strip.activeSelf)
            {
                _strip.SetActive(false);
            }
            return;
        }

        if (!_strip.activeSelf)
        {
            _strip.SetActive(true);
        }

        var scheme = InkTouchControls.PreferTouchHints ? InputScheme.Touch : InputScheme.Keyboard;
        var hint = step.TextFor(scheme);
        _label.text = _director.IsTutorialLingering ? hint + "  ·  已成" : hint;
        _isHintPresented = true;
    }

    private void BuildStrip()
    {
        _canvasObject = new GameObject("TutorialCanvas");
        _canvasObject.transform.SetParent(transform, false);
        var canvas = _canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        InkUiLayout.EnsureCanvasScaler(_canvasObject);
        _canvasObject.AddComponent<GraphicRaycaster>();

        _strip = new GameObject("TutorialStrip");
        _strip.transform.SetParent(_canvasObject.transform, false);
        var rect = _strip.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(80f, -92f);
        rect.sizeDelta = new Vector2(420f, 72f);

        var image = _strip.AddComponent<RawImage>();
        _paper = CreateStrip(196, 36);
        image.texture = _paper;
        image.raycastTarget = false;

        var labelObject = new GameObject("Hint");
        labelObject.transform.SetParent(_strip.transform, false);
        var labelRect = labelObject.AddComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(20f, 8f);
        labelRect.offsetMax = new Vector2(-16f, -8f);
        _label = labelObject.AddComponent<Text>();
        CombatUiFontProvider.ApplyRole(_label, UiFontRole.Calligraphy);
        _label.fontSize = 20;
        _label.alignment = TextAnchor.MiddleLeft;
        _label.color = InkArtColors.Sumi;
        _label.raycastTarget = false;
        _label.horizontalOverflow = HorizontalWrapMode.Overflow;
        _strip.SetActive(false);
    }

    private static Texture2D CreateStrip(int width, int height)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var nx = x / (float)(width - 1);
                var ny = y / (float)(height - 1);
                var insetX = 0.02f + 0.015f * Mathf.Abs(Mathf.Sin(ny * 11f));
                var insetY = 0.08f + 0.05f * Mathf.Abs(Mathf.Sin(nx * 7f));
                if (nx < insetX || nx > 1f - insetX || ny < insetY || ny > 1f - insetY)
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                pixels[y * width + x] = ny > 0.82f ? InkArtColors.Aged : InkArtColors.Paper;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }
}
