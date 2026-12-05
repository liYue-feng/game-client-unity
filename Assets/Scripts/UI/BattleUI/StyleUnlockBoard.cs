using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 局外流派解锁的最小界面。正式水墨页交给菜单侧替换。
/// 结算页会打开它；主菜单不改。
/// </summary>
public class StyleUnlockBoard : MonoBehaviour
{
    public static StyleUnlockBoard Open(Transform parent)
    {
        var host = new GameObject("StyleUnlockBoard");
        if (parent != null)
        {
            host.transform.SetParent(parent, false);
        }

        var board = host.AddComponent<StyleUnlockBoard>();
        board.Build();
        return board;
    }

    void Build()
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        var rect = gameObject.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(280f, 220f);
        var background = gameObject.AddComponent<Image>();
        background.color = ShuiMoPalette.AgedPaper;
        background.raycastTarget = true;

        var styles = new[]
        {
            CombatStyleID.Seal,
            CombatStyleID.Poison,
            CombatStyleID.Blood,
            CombatStyleID.Sword
        };
        for (int i = 0; i < styles.Length; i++)
        {
            var style = styles[i];
            var data = StyleDatabase.GetStyle(style);
            var buttonObject = new GameObject(data.styleName);
            buttonObject.transform.SetParent(transform, false);
            var buttonRect = buttonObject.AddComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 1f);
            buttonRect.anchorMax = new Vector2(0.5f, 1f);
            buttonRect.anchoredPosition = new Vector2(0f, -36f - i * 48f);
            buttonRect.sizeDelta = new Vector2(240f, 40f);
            var image = buttonObject.AddComponent<Image>();
            image.color = StyleUnlockStore.IsUnlocked(style) ? ShuiMoPalette.RicePaper : ShuiMoPalette.InkPale;
            var button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            var captured = style;
            button.onClick.AddListener(() =>
            {
                StyleUnlockStore.TryUnlock(captured, out _);
                image.color = StyleUnlockStore.IsUnlocked(captured) ? ShuiMoPalette.RicePaper : ShuiMoPalette.InkPale;
            });

            var labelObject = new GameObject("Label");
            labelObject.transform.SetParent(buttonObject.transform, false);
            var labelRect = labelObject.AddComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            var label = labelObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = 18;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = ShuiMoPalette.InkBlack;
            label.text = StyleUnlockStore.IsUnlocked(style)
                ? data.styleName + " 已解锁"
                : data.styleName + "  " + StyleUnlockStore.UnlockGoldCost + "金";
        }
    }
}
