using Game.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 主菜单上的选关卷轴。单独一块画布，不改主菜单其他按钮。
/// 关卡按钮名叫 LevelButton_关卡号，避免和主菜单的 BtnStart 重名。
/// </summary>
public sealed class LevelSelectUI : MonoBehaviour
{
    private static LevelSelectUI _instance;

    private readonly System.Collections.Generic.List<Texture2D> _owned = new System.Collections.Generic.List<Texture2D>();

    public static LevelSelectUI Show()
    {
        if (_instance != null)
        {
            return _instance;
        }

        var host = new GameObject("LevelSelectUI");
        return host.AddComponent<LevelSelectUI>();
    }

    private void Awake()
    {
        if (_instance != null && !ReferenceEquals(_instance, this))
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        EnsureEventSystem();
        Build(LevelCatalog.LoadProduction());
    }

    private void OnDestroy()
    {
        if (ReferenceEquals(_instance, this))
        {
            _instance = null;
        }

        for (var i = 0; i < _owned.Count; i++)
        {
            if (_owned[i] != null)
            {
                Destroy(_owned[i]);
            }
        }

        _owned.Clear();
    }

    private void Build(LevelCatalog catalog)
    {
        var canvasObject = new GameObject("LevelSelectCanvas");
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960f, 540f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();

        var paper = CreateImage(canvasObject.transform, "Paper", Vector2.zero, new Vector2(960f, 540f), CreatePaper(192, 112));
        Stretch(paper.rectTransform);
        paper.raycastTarget = true;

        var wash = CreateImage(canvasObject.transform, "InkWash", new Vector2(-300f, 40f), new Vector2(280f, 420f), CreateWash(64, 96));
        wash.raycastTarget = false;

        var title = CreateLabel(canvasObject.transform, "Title", "择关", InkUiFont.Display, InkUiFont.TitleFont(), TextAnchor.MiddleLeft);
        Place(title.rectTransform, new Vector2(-336f, 196f), new Vector2(240f, 56f));
        title.color = InkArtColors.Sumi;

        var highest = LevelAccess.HighestCleared();
        var cursorY = 104f;
        foreach (var chapter in catalog.Chapters)
        {
            var chapterLabel = CreateLabel(
                canvasObject.transform,
                "Chapter_" + chapter.chapter,
                "第 " + chapter.chapter + " 章 · " + chapter.title,
                InkUiFont.Button,
                InkUiFont.TitleFont(),
                TextAnchor.MiddleLeft);
            Place(chapterLabel.rectTransform, new Vector2(-248f, cursorY), new Vector2(420f, 40f));
            chapterLabel.color = InkArtColors.Dense;

            var levels = chapter.levels ?? System.Array.Empty<LevelData>();
            var cardWidth = 136f;
            var gap = 16f;
            var rowWidth = levels.Length * cardWidth + Mathf.Max(0, levels.Length - 1) * gap;
            var origin = -24f - rowWidth * 0.5f + cardWidth * 0.5f;
            for (var i = 0; i < levels.Length; i++)
            {
                var x = origin + i * (cardWidth + gap);
                CreateCard(canvasObject.transform, levels[i], highest, new Vector2(x, cursorY - 128f));
            }

            cursorY -= 248f;
        }

        var status = CreateLabel(
            canvasObject.transform,
            "ProgressSource",
            LevelAccess.UsesOnlineRecord ? "进度以名册为准" : "进度记于本机",
            InkUiFont.Body,
            InkUiFont.BodyFont(),
            TextAnchor.MiddleLeft);
        Place(status.rectTransform, new Vector2(-280f, -216f), new Vector2(280f, 32f));
        status.color = InkArtColors.Mid;

        CreateTextButton(canvasObject.transform, "BtnLevelSelectBack", "返回", new Vector2(328f, -216f), new Vector2(160f, 48f), Close);
    }

    private void CreateCard(Transform parent, LevelData level, int highestCleared, Vector2 position)
    {
        var unlocked = LevelProgressRules.IsUnlocked(level.level, highestCleared);
        var cleared = LevelProgressRules.IsCleared(level.level, highestCleared);
        var card = new GameObject("LevelButton_" + level.level);
        card.transform.SetParent(parent, false);
        var rect = card.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(136f, 184f);
        rect.anchoredPosition = position;
        var image = card.AddComponent<RawImage>();
        var texture = CreateCardPaper(136, 184);
        _owned.Add(texture);
        image.texture = texture;
        image.raycastTarget = true;
        var button = card.AddComponent<Button>();
        button.targetGraphic = image;
        button.interactable = unlocked;
        var captured = level.level;
        button.onClick.AddListener(() => Enter(captured));

        var code = CreateLabel(card.transform, "Code", level.DisplayCode, InkUiFont.Body, InkUiFont.BodyFont(), TextAnchor.MiddleLeft);
        Place(code.rectTransform, new Vector2(-28f, 64f), new Vector2(72f, 24f));
        code.color = unlocked ? InkArtColors.Mid : InkArtColors.Pale;

        var name = CreateLabel(card.transform, "Name", level.title, InkUiFont.Label, InkUiFont.TitleFont(), TextAnchor.MiddleCenter);
        Place(name.rectTransform, new Vector2(0f, 8f), new Vector2(120f, 64f));
        name.color = unlocked ? InkArtColors.Sumi : InkArtColors.Pale;
        name.horizontalOverflow = HorizontalWrapMode.Wrap;
        name.verticalOverflow = VerticalWrapMode.Truncate;

        var state = cleared ? "已破" : unlocked ? "可入" : "未启";
        var stateLabel = CreateLabel(card.transform, "State", state, InkUiFont.Body, InkUiFont.BodyFont(), TextAnchor.MiddleCenter);
        Place(stateLabel.rectTransform, new Vector2(0f, -56f), new Vector2(112f, 24f));
        stateLabel.color = unlocked ? InkArtColors.Dense : InkArtColors.Pale;

        if (cleared)
        {
            var seal = CreateLabel(card.transform, "Seal", "破", InkUiFont.Label, InkUiFont.TitleFont(), TextAnchor.MiddleCenter);
            Place(seal.rectTransform, new Vector2(40f, 64f), new Vector2(32f, 32f));
            seal.color = InkArtColors.Cinnabar;
        }
    }

    private void Enter(int level)
    {
        var catalog = LevelCatalog.LoadProduction();
        if (catalog.Find(level) == null || !LevelProgressRules.IsUnlocked(level, LevelAccess.HighestCleared()))
        {
            return;
        }

        LevelRunContext.Select(level);
        SceneManager.LoadScene("BattleScene");
    }

    private void Close()
    {
        Destroy(gameObject);
    }

    private Text CreateLabel(Transform parent, string name, string content, int size, Font font, TextAnchor anchor)
    {
        var textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);
        textObject.AddComponent<RectTransform>();
        var text = textObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = anchor;
        text.color = InkArtColors.Sumi;
        text.text = content;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    private void CreateTextButton(Transform parent, string name, string label, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction click)
    {
        var buttonObject = new GameObject(name);
        buttonObject.transform.SetParent(parent, false);
        var rect = buttonObject.AddComponent<RectTransform>();
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        var image = buttonObject.AddComponent<RawImage>();
        var texture = CreateCardPaper(Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.y));
        _owned.Add(texture);
        image.texture = texture;
        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(click);
        var text = CreateLabel(buttonObject.transform, "Label", label, InkUiFont.Button, InkUiFont.TitleFont(), TextAnchor.MiddleCenter);
        Stretch(text.rectTransform);
        text.color = InkArtColors.Sumi;
    }

    private RawImage CreateImage(Transform parent, string name, Vector2 position, Vector2 size, Texture2D texture)
    {
        var imageObject = new GameObject(name);
        imageObject.transform.SetParent(parent, false);
        var rect = imageObject.AddComponent<RectTransform>();
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        var image = imageObject.AddComponent<RawImage>();
        image.texture = texture;
        _owned.Add(texture);
        return image;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null)
        {
            return;
        }

        var eventSystem = new GameObject("EventSystem");
        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<StandaloneInputModule>();
    }

    private static Texture2D CreatePaper(int width, int height)
    {
        var texture = NewTexture(width, height);
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var nx = x / (float)width;
                var ny = y / (float)height;
                var stain = Mathf.Sin(nx * 3.1f + 0.4f) * Mathf.Sin(ny * 2.2f);
                var color = stain > 0.72f ? InkArtColors.Aged : InkArtColors.Paper;
                var edge = Torn(nx, ny);
                pixels[y * width + x] = edge ? color : new Color32(0, 0, 0, 0);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static Texture2D CreateWash(int width, int height)
    {
        var texture = NewTexture(width, height);
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var nx = x / (float)(width - 1);
                var ny = y / (float)(height - 1);
                var falloff = Mathf.Clamp01(1f - nx * 1.15f) * Mathf.Clamp01(1f - Mathf.Abs(ny - 0.45f) * 1.4f);
                var broken = Mathf.Sin(ny * 18f + nx * 4f) > 0.82f ? 0.25f : 1f;
                var alpha = (byte)Mathf.Clamp(falloff * broken * 90f, 0f, 90f);
                pixels[y * width + x] = InkArtColors.WithAlpha(InkArtColors.Dense, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static Texture2D CreateCardPaper(int width, int height)
    {
        var texture = NewTexture(width, height);
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var nx = x / (float)Mathf.Max(1, width - 1);
                var ny = y / (float)Mathf.Max(1, height - 1);
                if (!InsideTornRect(nx, ny))
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                var color = ny > 0.86f ? InkArtColors.Aged : InkArtColors.Paper;
                pixels[y * width + x] = color;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static bool Torn(float nx, float ny)
    {
        var margin = 0.012f + 0.008f * Mathf.Sin(ny * 40f) + 0.006f * Mathf.Sin(nx * 28f);
        return nx > margin && nx < 1f - margin && ny > margin && ny < 1f - margin;
    }

    private static bool InsideTornRect(float nx, float ny)
    {
        var inset = 0.04f + 0.03f * Mathf.Abs(Mathf.Sin(nx * 9f + ny * 13f));
        return nx > inset && nx < 1f - inset && ny > inset * 0.8f && ny < 1f - inset * 0.8f;
    }

    private static Texture2D NewTexture(int width, int height)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        return texture;
    }
}
