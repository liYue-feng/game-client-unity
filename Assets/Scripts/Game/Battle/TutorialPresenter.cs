using Game.Gameplay;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 第 1 关第一次进入时，在左上角依次提示移动、攻击、冲刺、弹反。
/// 不暂停、不挡操作。自动游玩注入脚本输入时不出现，也不写进度。
/// </summary>
public sealed class TutorialPresenter : MonoBehaviour
{
    private TutorialSequence _sequence;
    private InputMediator _input;
    private GameObject _strip;
    private Text _label;
    private Texture2D _paper;

    private void Start()
    {
        _sequence = new TutorialSequence(LevelProgressStore.SavedTutorialStep);
        _input = FindObjectOfType<InputMediator>();
        BuildStrip();
        Refresh();
    }

    private void OnDestroy()
    {
        if (_paper != null)
        {
            Destroy(_paper);
            _paper = null;
        }
    }

    private void Update()
    {
        if (_input == null)
        {
            _input = FindObjectOfType<InputMediator>();
        }

        if (!ShouldTeach())
        {
            if (_strip != null)
            {
                _strip.SetActive(false);
            }

            return;
        }

        _sequence.Observe(
            _input.MoveInput,
            _input.AttackPressed,
            _input.DashPressed,
            _input.ParryPressed,
            Time.deltaTime);
        if (_sequence.PersistedStep != LevelProgressStore.SavedTutorialStep)
        {
            LevelProgressStore.SavedTutorialStep = _sequence.PersistedStep;
        }

        Refresh();
    }

    private bool ShouldTeach()
    {
        return _sequence != null
            && !_sequence.IsDone
            && LevelRunContext.SelectedLevel == 1
            && (_input == null || _input.ScriptedInputSupplier == null);
    }

    private void Refresh()
    {
        if (_strip == null || _label == null || _sequence == null)
        {
            return;
        }

        if (!ShouldTeach())
        {
            _strip.SetActive(false);
            return;
        }

        _strip.SetActive(true);
        var scheme = InkTouchControls.PreferTouchHints ? InputScheme.Touch : InputScheme.Keyboard;
        var hint = TutorialSequence.Hint(_sequence.Current, scheme);
        _label.text = _sequence.IsLingering ? hint + "  ·  已成" : hint;
    }

    private void BuildStrip()
    {
        var canvasObject = new GameObject("TutorialCanvas");
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960f, 540f);
        scaler.matchWidthOrHeight = 0.5f;

        _strip = new GameObject("TutorialStrip");
        _strip.transform.SetParent(canvasObject.transform, false);
        var rect = _strip.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(32f, -32f);
        rect.sizeDelta = new Vector2(392f, 72f);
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
        _label.font = InkUiFont.BodyFont();
        _label.fontSize = InkUiFont.Label;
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
