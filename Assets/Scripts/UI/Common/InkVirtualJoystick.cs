using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 可复用水墨虚拟摇杆组件（用于 BattleHUD 左下角移动端操控）。
/// 玩法输入分支可直接读取 BattleHUD.VirtualJoystick.Direction / Horizontal，或订阅 OnDirectionChanged 事件。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public sealed class InkVirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public const float DefaultDiameter = 112f;
    public const float DefaultKnobRatio = 0.42f;
    public const float DefaultHandleRangeRatio = 0.34f;
    internal const float IdlePaperOpacity = 0.53f;
    internal const float PressedPaperOpacity = 0.60f;

    public event Action<Vector2> OnDirectionChanged;

    private RectTransform _baseRect;
    private RectTransform _knobRect;
    private Image _baseImage;
    private Image _knobImage;
    private Image _paperImage;
    private Sprite _ownedBase;
    private Sprite _ownedKnob;
    private Sprite _ownedPaper;
    private Vector2 _direction;
    private bool _isDragging;

    public Vector2 Direction => _direction;
    public float Horizontal => _direction.x;
    public float Vertical => _direction.y;
    public bool IsDragging => _isDragging;

    public static InkVirtualJoystick Create(
        Transform parent,
        string name,
        Vector2 anchoredPosition,
        float diameter = DefaultDiameter)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = anchoredPosition;
        rt.sizeDelta = new Vector2(diameter, diameter);

        var joystick = go.AddComponent<InkVirtualJoystick>();
        joystick.Configure(diameter);
        return joystick;
    }

    public void Configure(float diameter = DefaultDiameter)
    {
        _baseRect = GetComponent<RectTransform>();
        _baseRect.sizeDelta = new Vector2(diameter, diameter);

        // 保留原命中区，绘制层不参与事件命中。
        var target = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
        target.color = Color.clear;
        target.raycastTarget = true;
        if (_paperImage == null)
        {
            _ownedPaper = InkUiArtFactory.CreateControlInkSprite(128, paper: true);
            _paperImage = AddControlLayer(transform, "PaperWash", _ownedPaper);
            _paperImage.transform.SetAsFirstSibling();
        }
        if (_baseImage == null)
        {
            _ownedBase = InkUiArtFactory.CreateControlInkSprite(128, paper: false);
            _baseImage = AddControlLayer(transform, "InkRing", _ownedBase);
            _baseImage.transform.SetSiblingIndex(1);
        }

        var knobTransform = transform.Find("JoystickKnob");
        GameObject knobGo;
        if (knobTransform != null)
        {
            knobGo = knobTransform.gameObject;
            _knobRect = knobGo.GetComponent<RectTransform>();
            _knobImage = knobGo.GetComponent<Image>() ?? knobGo.AddComponent<Image>();
        }
        else
        {
            knobGo = new GameObject("JoystickKnob");
            knobGo.transform.SetParent(transform, false);
            _knobRect = knobGo.AddComponent<RectTransform>();
            _knobImage = knobGo.AddComponent<Image>();
        }

        _knobRect.anchorMin = new Vector2(0.5f, 0.5f);
        _knobRect.anchorMax = new Vector2(0.5f, 0.5f);
        _knobRect.pivot = new Vector2(0.5f, 0.5f);
        _knobRect.anchoredPosition = Vector2.zero;
        float knobSize = diameter * DefaultKnobRatio;
        _knobRect.sizeDelta = new Vector2(knobSize, knobSize);
        _knobImage.raycastTarget = false;

        if (_ownedKnob == null) _ownedKnob = InkUiArtFactory.CreateControlInkSprite(80, paper: false, knob: true);
        _knobImage.sprite = _ownedKnob;
        _knobImage.color = Color.white;
        _knobImage.preserveAspect = true;
        ResetHandle();
    }

    internal static Image AddControlLayer(Transform parent, string name, Sprite sprite)
    {
        var child = new GameObject(name, typeof(RectTransform), typeof(Image));
        child.transform.SetParent(parent, false);
        var rect = (RectTransform)child.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        var image = child.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private void ApplyPressedVisual(bool pressed)
    {
        if (_paperImage != null)
            _paperImage.color = new Color(1f, 1f, 1f, pressed ? PressedPaperOpacity : IdlePaperOpacity);
        if (_baseImage != null)
            _baseImage.color = new Color(1f, 1f, 1f, pressed ? 0.90f : 1f);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _isDragging = true;
        ApplyPressedVisual(true);
        UpdateHandle(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        UpdateHandle(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        ResetHandle();
    }

    public void ResetHandle()
    {
        _isDragging = false;
        ApplyPressedVisual(false);
        if (_knobRect != null)
        {
            _knobRect.anchoredPosition = Vector2.zero;
        }

        SetDirection(Vector2.zero);
    }

    private void UpdateHandle(PointerEventData eventData)
    {
        if (_baseRect == null || _knobRect == null)
        {
            return;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _baseRect,
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 localPoint))
        {
            return;
        }

        Vector2 centerOffset = localPoint - _baseRect.rect.center;
        float maxRadius = Mathf.Max(16f, _baseRect.rect.width * DefaultHandleRangeRatio);
        Vector2 clamped = Vector2.ClampMagnitude(centerOffset, maxRadius);
        _knobRect.anchoredPosition = clamped;
        SetDirection(clamped / maxRadius);
    }

    private void SetDirection(Vector2 dir)
    {
        if ((_direction - dir).sqrMagnitude < 0.0001f)
        {
            return;
        }

        _direction = dir;
        OnDirectionChanged?.Invoke(_direction);
    }

    private void OnDisable()
    {
        ResetHandle();
    }

    private void OnDestroy()
    {
        DestroyControlSprite(_ownedPaper);
        DestroyControlSprite(_ownedBase);
        DestroyControlSprite(_ownedKnob);
    }

    internal static void DestroyControlSprite(Sprite sprite)
    {
        if (sprite == null) return;
        Destroy(sprite.texture);
        Destroy(sprite);
    }
}
