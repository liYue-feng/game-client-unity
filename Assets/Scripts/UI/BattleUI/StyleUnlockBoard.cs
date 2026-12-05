using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 局外流派解锁水墨装裱面板（保留 Open 静态接口兼容旧调用，样式升级为 ScrollPanel + InkButton；
/// 完整交互与主菜单入口由 StyleScrollUI 提供，不再在结算页自动弹出）。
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

    private void Build()
    {
        var rect = gameObject.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(312f, 292f);

        var scroll = ScrollPanel.Create(transform, "StyleBoardScroll", ScrollPanelStyle.MountedPanel, new Vector2(312f, 292f));
        var inner = scroll.ContentRoot;

        var titleGo = new GameObject("Title");
        titleGo.transform.SetParent(inner, false);
        var titleRt = titleGo.AddComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0.5f, 1f);
        titleRt.anchorMax = new Vector2(0.5f, 1f);
        titleRt.anchoredPosition = new Vector2(0f, -14f);
        titleRt.sizeDelta = new Vector2(200f, 28f);
        var title = titleGo.AddComponent<Text>();
        title.text = "流派解封";
        title.alignment = TextAnchor.MiddleCenter;
        title.color = ShuiMoPalette.InkBlack;
        title.fontSize = CombatUiFontProvider.FontSizeLabel;
        CombatUiFontProvider.ApplyRole(title, UiFontRole.Calligraphy);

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
            bool unlocked = StyleUnlockStore.IsUnlocked(style);
            string caption = unlocked
                ? data.styleName + "流 · 已解锁"
                : data.styleName + "流 · " + StyleUnlockStore.UnlockGoldCost + "金";

            var btn = InkButton.Create(
                inner,
                data.styleName,
                caption,
                unlocked ? InkButtonStyle.Secondary : InkButtonStyle.PrimaryVermilion,
                new Vector2(216f, 38f),
                null,
                CombatUiFontProvider.FontSizeLabel,
                unlocked ? ShuiMoPalette.InkDeep : ShuiMoPalette.RicePaper);
            var brt = btn.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 1f);
            brt.anchorMax = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -52f - i * 48f);

            var captured = style;
            var inkBtn = btn.GetComponent<InkButton>();
            btn.onClick.AddListener(() =>
            {
                StyleUnlockStore.TryUnlock(captured, out _);
                bool nowUnlocked = StyleUnlockStore.IsUnlocked(captured);
                inkBtn.ConfigureStyle(
                    nowUnlocked ? InkButtonStyle.Secondary : InkButtonStyle.PrimaryVermilion,
                    nowUnlocked ? data.styleName + "流 · 已解锁" : data.styleName + "流 · " + StyleUnlockStore.UnlockGoldCost + "金",
                    CombatUiFontProvider.FontSizeLabel,
                    nowUnlocked ? ShuiMoPalette.InkDeep : ShuiMoPalette.RicePaper);
            });
        }
    }
}
