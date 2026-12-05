using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 玩家血条：水墨风格，朱砂红毛笔笔刷。
/// 订阅 CharacterStats.OnHpChanged 事件更新显示。
/// </summary>
public class PlayerHPBar : MonoBehaviour
{
    [Tooltip("血条滑块")]
    public Slider hpSlider;
    [Tooltip("填充图片")]
    public Image fillImage;
    [Tooltip("背景图片")]
    public Image backgroundImage;
    [Tooltip("边框图片")]
    public Image borderImage;
    [Tooltip("当使用已带朱砂笔刷着色的 UIKit bar-hp 精灵时设为 true，避免二次乘色发黑")]
    public bool usePrecoloredSprite;

    private CharacterStats _stats;

    public void Initialize(CharacterStats stats)
    {
        _stats = stats;
        _stats.OnHpChanged += UpdateBar;
        UpdateBar(_stats.currentHp, _stats.maxHp);
    }

    private void UpdateBar(int current, int max)
    {
        if (hpSlider == null) return;

        hpSlider.maxValue = max;
        hpSlider.value = current;

        if (fillImage != null)
        {
            float percent = max > 0 ? (float)current / max : 0f;
            if (usePrecoloredSprite)
            {
                if (percent > 0.6f)
                    fillImage.color = Color.white;
                else if (percent > 0.3f)
                    fillImage.color = new Color(0.88f, 0.80f, 0.78f, 1f);
                else
                    fillImage.color = new Color(0.76f, 0.62f, 0.60f, 1f);
            }
            else
            {
                if (percent > 0.6f)
                    fillImage.color = ShuiMoPalette.CinnabarRed;
                else if (percent > 0.3f)
                    fillImage.color = ShuiMoPalette.Interpolate(ShuiMoPalette.CinnabarRed, ShuiMoPalette.ThickInk, 0.3f);
                else
                    fillImage.color = ShuiMoPalette.Interpolate(ShuiMoPalette.CinnabarRed, ShuiMoPalette.ThickInk, 0.6f);
            }
        }
    }

    private void OnDestroy()
    {
        if (_stats != null)
            _stats.OnHpChanged -= UpdateBar;
    }
}
