using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 可复用水墨弹窗遮罩与墨晕淡入控制器（严格遵守 docs/art-direction.md 第 6 节）：
/// - 背后使用半透明淡墨晕染遮罩（四周深墨、中间通透淡墨 + 纸纹），彻底替代平涂深灰；
/// - 弹窗显示时以 200ms（150~250ms 规范区间）墨晕平滑淡入，使用 unscaledDeltaTime 支持暂停态，绝无弹跳/过冲；
/// - 供排行榜、结算、暂停、设置、选关等弹窗统一复用。
/// </summary>
public sealed class InkModal : MonoBehaviour
{
    public const float DefaultFadeDuration = 0.20f;

    [Tooltip("墨晕淡入时长（规范区间 0.15~0.25 秒）")]
    public float fadeDuration = DefaultFadeDuration;

    private RawImage _backdropImage;
    private Texture2D _backdropTexture;
    private CanvasGroup _backdropGroup;
    private CanvasGroup _panelGroup;
    private RectTransform _panelRect;
    private float _elapsed;
    private bool _animating;

    /// <summary>淡墨晕染遮罩对象（供外部或测试按需访问）</summary>
    public GameObject BackdropObject => _backdropImage != null ? _backdropImage.gameObject : null;

    /// <summary>将遮罩置为全透明（用于全屏概念底图结算页，避免压暗底图，同时保留点击拦截与淡入动画）。</summary>
    public void SetBackdropTransparent(bool transparent)
    {
        if (_backdropImage != null)
        {
            _backdropImage.color = transparent ? new Color(1f, 1f, 1f, 0f) : Color.white;
        }
    }

    /// <summary>
    /// 在指定画布下创建淡墨晕染遮罩并挂载 InkModal 动效控制器。
    /// 遮罩将自动置于 panelRoot 之前（底层）。
    /// </summary>
    public static InkModal Attach(
        Transform canvasRoot,
        GameObject panelRoot,
        float duration = DefaultFadeDuration,
        bool clickBackdropToClose = false,
        Action onBackdropClick = null,
        string backdropName = "InkModalBackdrop")
    {
        if (canvasRoot == null)
        {
            throw new ArgumentNullException(nameof(canvasRoot));
        }

        var modal = canvasRoot.GetComponent<InkModal>();
        if (modal == null)
        {
            modal = canvasRoot.gameObject.AddComponent<InkModal>();
        }

        modal.fadeDuration = Mathf.Clamp(duration, 0.15f, 0.25f);
        modal.SetupBackdrop(canvasRoot, panelRoot, clickBackdropToClose, onBackdropClick, backdropName);
        modal.BindPanel(panelRoot);
        modal.PlayFadeIn();
        return modal;
    }

    private void SetupBackdrop(
        Transform canvasRoot,
        GameObject panelRoot,
        bool clickBackdropToClose,
        Action onBackdropClick,
        string backdropName)
    {
        if (_backdropImage == null)
        {
            var backdropGo = new GameObject(backdropName);
            backdropGo.transform.SetParent(canvasRoot, false);
            if (panelRoot != null && panelRoot.transform.parent == canvasRoot)
            {
                backdropGo.transform.SetSiblingIndex(panelRoot.transform.GetSiblingIndex());
            }
            else
            {
                backdropGo.transform.SetAsFirstSibling();
            }

            var rt = backdropGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _backdropImage = backdropGo.AddComponent<RawImage>();
            _backdropTexture = InkUiArtFactory.CreateInkWashBackdropTexture(256, 144);
            _backdropImage.texture = _backdropTexture;
            _backdropImage.color = Color.white;
            _backdropImage.raycastTarget = true;

            _backdropGroup = backdropGo.AddComponent<CanvasGroup>();

            if (clickBackdropToClose && onBackdropClick != null)
            {
                var btn = backdropGo.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => onBackdropClick());
            }
        }
    }

    public void BindPanel(GameObject panelRoot)
    {
        if (panelRoot == null)
        {
            return;
        }

        _panelRect = panelRoot.GetComponent<RectTransform>();
        _panelGroup = panelRoot.GetComponent<CanvasGroup>();
        if (_panelGroup == null)
        {
            _panelGroup = panelRoot.AddComponent<CanvasGroup>();
        }
    }

    /// <summary>触发 200ms 墨晕平滑淡入（无弹跳/过冲）</summary>
    public void PlayFadeIn()
    {
        _elapsed = 0f;
        _animating = true;
        ApplyProgress(0f);
    }

    /// <summary>立即完成淡入至完全清晰状态</summary>
    public void SnapVisible()
    {
        _elapsed = fadeDuration;
        _animating = false;
        ApplyProgress(1f);
    }

    private void Update()
    {
        if (!_animating)
        {
            return;
        }

        _elapsed += Time.unscaledDeltaTime;
        float t = fadeDuration > 0.001f ? Mathf.Clamp01(_elapsed / fadeDuration) : 1f;
        ApplyProgress(t);
        if (t >= 1f)
        {
            _animating = false;
        }
    }

    private void ApplyProgress(float linearT)
    {
        // 平滑缓出，墨晕自然散开，绝不使用过冲或果冻弹跳
        float eased = 1f - (1f - linearT) * (1f - linearT);
        if (_backdropGroup != null)
        {
            _backdropGroup.alpha = Mathf.Lerp(0.76f, 1f, eased);
        }

        if (_panelGroup != null)
        {
            _panelGroup.alpha = Mathf.Lerp(0.86f, 1f, eased);
        }

        if (_panelRect != null)
        {
            float scale = Mathf.Lerp(0.985f, 1f, eased);
            _panelRect.localScale = new Vector3(scale, scale, 1f);
        }
    }

    private void OnDestroy()
    {
        if (_backdropTexture != null)
        {
            if (_backdropImage != null && _backdropImage.texture == _backdropTexture)
            {
                _backdropImage.texture = null;
            }
            Destroy(_backdropTexture);
            _backdropTexture = null;
        }
    }
}
