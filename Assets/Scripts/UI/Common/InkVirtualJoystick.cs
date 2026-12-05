using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 可复用水墨虚拟摇杆组件（用于 BattleHUD 左下角移动端操控，对应 UIKit hud/joy-base + hud/joy-knob）。
/// 玩法输入分支可直接读取 BattleHUD.VirtualJoystick.Direction / Horizontal，或订阅 OnDirectionChanged 事件。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public sealed class InkVirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public const float DefaultDiameter = 112f;
    public const float DefaultKnobRatio = 0.42f;
    public const float DefaultHandleRangeRatio = 0.34f;

    public event Action<Vector2> OnDirectionChanged;

    private RectTransform _baseRect;
    private RectTransform _knobRect;
    private Image _baseImage;
    private Image _knobImage;
    private Sprite _ownedBaseFallback;
    private Sprite _ownedKnobFallback;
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

        _baseImage = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
        _baseImage.raycastTarget = true;

        Sprite kitBase = InkUiKitAssets.JoyBase;
        if (kitBase != null)
        {
            _baseImage.sprite = kitBase;
            _baseImage.color = new Color(1f, 1f, 1f, 0.88f);
            _baseImage.preserveAspect = true;
        }
        else
        {
            _ownedBaseFallback = InkUiArtFactory.CreateTalentNodeCircleSprite(
                128,
                new Color(ShuiMoPalette.RicePaper.r, ShuiMoPalette.RicePaper.g, ShuiMoPalette.RicePaper.b, 0.25f),
                new Color(ShuiMoPalette.InkDeep.r, ShuiMoPalette.InkDeep.g, ShuiMoPalette.InkDeep.b, 0.82f),
                filled: false,
                vermillionCue: false,
                selectedRing: false);
            _baseImage.sprite = _ownedBaseFallback;
            _baseImage.color = Color.white;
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

        Sprite kitKnob = InkUiKitAssets.JoyKnob;
        if (kitKnob != null)
        {
            _knobImage.sprite = kitKnob;
            _knobImage.color = new Color(1f, 1f, 1f, 0.92f);
            _knobImage.preserveAspect = true;
        }
        else
        {
            _ownedKnobFallback = InkUiArtFactory.CreateTalentNodeCircleSprite(
                64,
                ShuiMoPalette.InkDeep,
                ShuiMoPalette.InkBlack,
                filled: true,
                vermillionCue: false,
                selectedRing: false);
            _knobImage.sprite = _ownedKnobFallback;
            _knobImage.color = Color.white;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _isDragging = true;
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
        if (_ownedBaseFallback != null)
        {
            if (_ownedBaseFallback.texture != null) Destroy(_ownedBaseFallback.texture);
            Destroy(_ownedBaseFallback);
            _ownedBaseFallback = null;
        }

        if (_ownedKnobFallback != null)
        {
            if (_ownedKnobFallback.texture != null) Destroy(_ownedKnobFallback.texture);
            Destroy(_ownedKnobFallback);
            _ownedKnobFallback = null;
        }
    }
}
