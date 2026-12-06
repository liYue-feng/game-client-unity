using System.Collections.Generic;
using Game.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 左半屏墨点摇杆，右半屏手势。只采样真实触摸，不用鼠标点击代替攻击，
/// 避免编辑器里点界面被当成出剑。落在其他 UI 上的新手指不进入战斗输入。
/// </summary>
[DefaultExecutionOrder(-80)]
public sealed class InkTouchControls : MonoBehaviour
{
    private const float TrailSeconds = 0.2f;
    private const int SpeckPool = 36;

    public static InkTouchControls Instance { get; private set; }
    public static bool ForceMobileChrome;

    private static readonly bool MobileArgument = ScanMobileArgument();

    public static bool PreferTouchHints =>
        ForceMobileChrome || Application.isMobilePlatform || MobileArgument;

    public TouchFrameOutput Current { get; private set; }
    public bool HasSample { get; private set; }
    public InkVirtualJoystick HudJoystick { get; set; }

    private readonly TouchInputRouter _router = new TouchInputRouter();
    private readonly List<TouchSample> _samples = new List<TouchSample>();
    private readonly List<RaycastResult> _raycasts = new List<RaycastResult>();
    private readonly List<float> _speckBorn = new List<float>();
    private readonly List<Vector2> _speckScreen = new List<Vector2>();

    private Canvas _canvas;
    private RectTransform _canvasRect;
    private RectTransform _origin;
    private RectTransform _knob;
    private RectTransform _charge;
    private RawImage _chargeImage;
    private RawImage[] _specks;
    private Sprite _paperSprite;
    private Sprite _ringSprite;
    private Sprite _knobSprite;
    private Image _originPaper;
    private Texture2D _speckTexture;
    private GameObject _hints;

    private void OnEnable()
    {
        Instance = this;
    }

    private void OnDisable()
    {
        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
        }
    }

    private void Start()
    {
        BuildChrome();
    }

    private void OnDestroy()
    {
        InkVirtualJoystick.DestroyControlSprite(_paperSprite);
        InkVirtualJoystick.DestroyControlSprite(_ringSprite);
        InkVirtualJoystick.DestroyControlSprite(_knobSprite);
        DestroyTexture(_speckTexture);
    }

    private void Update()
    {
        CollectTouches();
        var screen = new Vector2(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
        Current = _router.Process(_samples, Time.unscaledTime, screen);
        HasSample = Current.AnyTouch
            || Current.JoystickActive
            || Current.Attack
            || Current.HeavyAttack
            || Current.Dash
            || Current.Parry;
        Paint();
    }

    private void CollectTouches()
    {
        _samples.Clear();
        var touches = Input.touches;
        for (var i = 0; i < touches.Length; i++)
        {
            var touch = touches[i];
            if (touch.phase == TouchPhase.Began && BlockedByForeignUi(touch.position))
            {
                continue;
            }

            _samples.Add(new TouchSample(touch.fingerId, MapPhase(touch.phase), touch.position));
        }
    }

    private bool BlockedByForeignUi(Vector2 screenPosition)
    {
        if (EventSystem.current == null)
        {
            return false;
        }

        _raycasts.Clear();
        var pointer = new PointerEventData(EventSystem.current) { position = screenPosition };
        EventSystem.current.RaycastAll(pointer, _raycasts);
        for (var i = 0; i < _raycasts.Count; i++)
        {
            var hit = _raycasts[i].gameObject;
            if (hit == null)
            {
                continue;
            }

            if (hit.GetComponentInParent<InkTouchControls>() != null)
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private void Paint()
    {
        var showIdle = PreferTouchHints;
        // 固定 HUD 已提供待机标记；只在其它位置开始手势时显示浮动墨圈。
        var showStick = Current.JoystickActive || (showIdle && (HudJoystick == null || !HudJoystick.isActiveAndEnabled));
        if (_origin != null)
        {
            _origin.gameObject.SetActive(showStick);
            _originPaper.color = new Color(1f, 1f, 1f, Current.JoystickActive
                ? InkVirtualJoystick.PressedPaperOpacity : InkVirtualJoystick.IdlePaperOpacity);
        }

        if (_knob != null)
        {
            _knob.gameObject.SetActive(Current.JoystickActive);
        }

        if (_hints != null && _hints.activeSelf != showIdle)
        {
            _hints.SetActive(showIdle);
        }

        if (Current.JoystickActive)
        {
            PlaceScreen(_origin, Current.JoystickOrigin);
            PlaceScreen(_knob, Current.JoystickKnob);
            RememberSpeck(Current.JoystickKnob);
        }
        else if (showIdle && _origin != null)
        {
            _origin.anchoredPosition = new Vector2(-328f, -72f);
        }

        for (var i = 0; i < _router.Events.Count; i++)
        {
            var gesture = _router.Events[i];
            RememberSpeck(gesture.Start);
            RememberSpeck(Vector2.Lerp(gesture.Start, gesture.Position, 0.5f));
            RememberSpeck(gesture.Position);
        }

        var now = Time.unscaledTime;
        var speckIndex = 0;
        for (var i = _speckBorn.Count - 1; i >= 0; i--)
        {
            var age = now - _speckBorn[i];
            if (age > TrailSeconds)
            {
                _speckBorn.RemoveAt(i);
                _speckScreen.RemoveAt(i);
            }
        }

        for (var i = 0; i < _speckBorn.Count && speckIndex < _specks.Length; i++)
        {
            var age = now - _speckBorn[i];
            var image = _specks[speckIndex++];
            image.gameObject.SetActive(true);
            image.color = InkArtColors.WithAlpha(InkArtColors.Mid, (byte)(Mathf.Clamp01(1f - age / TrailSeconds) * 150f));
            PlaceScreen(image.rectTransform, _speckScreen[i]);
        }

        for (var i = speckIndex; i < _specks.Length; i++)
        {
            _specks[i].gameObject.SetActive(false);
        }

        var press = _router.LongPressProgress(now, out var pressPosition);
        if (_charge != null)
        {
            var charging = press > 0.02f && !Current.Parry;
            _charge.gameObject.SetActive(charging);
            if (charging)
            {
                PlaceScreen(_charge, pressPosition);
                _charge.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.15f, press);
                _chargeImage.color = InkArtColors.WithAlpha(InkArtColors.Dense, (byte)(40 + press * 140f));
            }
        }
    }

    private void RememberSpeck(Vector2 screenPoint)
    {
        if (_speckBorn.Count >= SpeckPool)
        {
            _speckBorn.RemoveAt(0);
            _speckScreen.RemoveAt(0);
        }

        _speckBorn.Add(Time.unscaledTime);
        _speckScreen.Add(screenPoint);
    }

    private void PlaceScreen(RectTransform rect, Vector2 screenPoint)
    {
        if (rect == null || _canvasRect == null)
        {
            return;
        }

        var camera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPoint, camera, out var local))
        {
            rect.anchoredPosition = local;
        }
    }

    private void BuildChrome()
    {
        var canvasObject = new GameObject("InkTouchCanvas");
        canvasObject.transform.SetParent(transform, false);
        _canvas = canvasObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 15;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960f, 540f);
        scaler.matchWidthOrHeight = 0.5f;
        _canvasRect = canvasObject.GetComponent<RectTransform>();

        _speckTexture = CreateBlot(28, 2.4f);
        _paperSprite = InkUiArtFactory.CreateControlInkSprite(128, paper: true);
        _ringSprite = InkUiArtFactory.CreateControlInkSprite(128, paper: false);
        _knobSprite = InkUiArtFactory.CreateControlInkSprite(80, paper: false, knob: true);
        _origin = CreateChromeRect("JoystickOrigin", new Vector2(104f, 104f));
        _originPaper = InkVirtualJoystick.AddControlLayer(_origin, "PaperWash", _paperSprite);
        InkVirtualJoystick.AddControlLayer(_origin, "InkRing", _ringSprite);
        _knob = CreateChromeRect("JoystickKnob", new Vector2(56f, 56f));
        InkVirtualJoystick.AddControlLayer(_knob, "InkKnob", _knobSprite);
        _origin.anchoredPosition = new Vector2(-328f, -72f);
        _knob.gameObject.SetActive(false);

        _charge = CreateBlotImage("LongPressInk", _speckTexture, new Vector2(72f, 72f));
        _chargeImage = _charge.GetComponent<RawImage>();
        _charge.gameObject.SetActive(false);

        _specks = new RawImage[SpeckPool];
        for (var i = 0; i < _specks.Length; i++)
        {
            var speckObject = new GameObject("InkSpeck");
            speckObject.transform.SetParent(_canvasRect, false);
            var rect = speckObject.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(22f, 18f);
            var image = speckObject.AddComponent<RawImage>();
            image.texture = _speckTexture;
            image.raycastTarget = false;
            image.color = InkArtColors.WithAlpha(InkArtColors.Mid, 120);
            speckObject.SetActive(false);
            _specks[i] = image;
        }

        _hints = new GameObject("GestureHints");
        _hints.transform.SetParent(_canvasRect, false);
        var hintsRect = _hints.AddComponent<RectTransform>();
        hintsRect.anchorMin = new Vector2(0.5f, 0.5f);
        hintsRect.anchorMax = new Vector2(0.5f, 0.5f);
        hintsRect.anchoredPosition = new Vector2(280f, 152f);
        hintsRect.sizeDelta = new Vector2(200f, 160f);
        var lines = new[] { "轻点出剑", "上划重击", "横划闪身", "长按弹反" };
        for (var i = 0; i < lines.Length; i++)
        {
            var text = CreateHint(_hints.transform, lines[i]);
            text.rectTransform.anchoredPosition = new Vector2(0f, 56f - i * 32f);
        }

        _hints.SetActive(PreferTouchHints);
        _origin.gameObject.SetActive(false);
    }

    private RectTransform CreateChromeRect(string name, Vector2 size)
    {
        var imageObject = new GameObject(name);
        imageObject.transform.SetParent(_canvasRect, false);
        var rect = imageObject.AddComponent<RectTransform>();
        rect.sizeDelta = size;
        return rect;
    }

    private RectTransform CreateBlotImage(string name, Texture2D texture, Vector2 size)
    {
        var rect = CreateChromeRect(name, size);
        var image = rect.gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        image.color = InkArtColors.Sumi;
        return rect;
    }

    private static Text CreateHint(Transform parent, string content)
    {
        var textObject = new GameObject(content);
        textObject.transform.SetParent(parent, false);
        var rect = textObject.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(180f, 28f);
        var text = textObject.AddComponent<Text>();
        text.font = InkUiFont.BodyFont();
        text.fontSize = InkUiFont.Body;
        text.alignment = TextAnchor.MiddleRight;
        text.color = InkArtColors.Dense;
        text.text = content;
        text.raycastTarget = false;
        return text;
    }

    private static Texture2D CreateBlot(int size, float seed)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[size * size];
        var center = (size - 1) * 0.5f;
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var dx = (x - center) / center;
                var dy = (y - center) / center;
                var angle = Mathf.Atan2(dy, dx);
                var edge = 0.58f
                    + 0.16f * Mathf.Sin(angle * 3f + seed)
                    + 0.09f * Mathf.Sin(angle * 5f - seed)
                    + 0.05f * Mathf.Sin(angle * 8f + seed * 0.3f);
                var dist = Mathf.Sqrt(dx * dx + dy * dy);
                byte alpha = 0;
                var ink = InkArtColors.Dense;
                if (dist < edge)
                {
                    var t = dist / edge;
                    var amount = t < 0.42f ? 0.95f : Mathf.Clamp01((1f - t) / 0.58f);
                    if (t > 0.7f && Mathf.Sin(angle * 11f + seed) > 0.45f)
                    {
                        amount *= 0.12f;
                    }

                    alpha = (byte)(amount * 255f);
                    ink = t < 0.38f ? InkArtColors.Sumi : InkArtColors.Dense;
                }

                pixels[y * size + x] = InkArtColors.WithAlpha(ink, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static void DestroyTexture(Texture2D texture)
    {
        if (texture != null)
        {
            Destroy(texture);
        }
    }

    private static TouchSamplePhase MapPhase(TouchPhase phase)
    {
        switch (phase)
        {
            case TouchPhase.Began:
                return TouchSamplePhase.Began;
            case TouchPhase.Moved:
                return TouchSamplePhase.Moved;
            case TouchPhase.Stationary:
                return TouchSamplePhase.Stationary;
            case TouchPhase.Ended:
                return TouchSamplePhase.Ended;
            default:
                return TouchSamplePhase.Canceled;
        }
    }

    private static bool ScanMobileArgument()
    {
        var args = System.Environment.GetCommandLineArgs();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--mobile")
            {
                return true;
            }
        }

        return false;
    }
}
