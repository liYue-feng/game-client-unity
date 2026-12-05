using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 气/耐力条：水墨风格，浓墨笔刷（低气量闪烁提示）。
/// 订阅 CharacterStats.OnStaminaChanged 事件更新显示。
/// </summary>
public class StaminaBar : MonoBehaviour
{
    [Tooltip("耐力条滑块")]
    public Slider staminaSlider;
    [Tooltip("填充图片")]
    public Image fillImage;
    [Tooltip("警告闪烁速度")]
    public float flashSpeed = 3f;
    [Tooltip("当使用已带浓墨笔刷着色的 UIKit bar-qi 精灵时设为 true，避免二次乘色发黑")]
    public bool usePrecoloredSprite;

    private CharacterStats _stats;
    private bool _isWarning;

    public void Initialize(CharacterStats stats)
    {
        _stats = stats;
        _stats.OnStaminaChanged += UpdateBar;
        UpdateBar(_stats.currentStamina, _stats.maxStamina);
    }

    private void UpdateBar(int current, int max)
    {
        if (staminaSlider == null) return;

        staminaSlider.maxValue = max;
        staminaSlider.value = current;

        float percent = max > 0 ? (float)current / max : 0f;
        _isWarning = percent < 0.25f;

        if (fillImage != null)
        {
            if (usePrecoloredSprite)
            {
                fillImage.color = _isWarning
                    ? new Color(0.95f, 0.45f, 0.40f, 1f)
                    : Color.white;
            }
            else
            {
                fillImage.color = _isWarning
                    ? ShuiMoPalette.CinnabarRed
                    : ShuiMoPalette.InkDeep;
            }
        }
    }

    private void Update()
    {
        if (_isWarning && fillImage != null)
        {
            float alpha = Mathf.PingPong(Time.time * flashSpeed, 1f);
            Color c = fillImage.color;
            c.a = 0.4f + alpha * 0.6f;
            fillImage.color = c;
        }
        else if (fillImage != null)
        {
            Color c = fillImage.color;
            c.a = 1f;
            fillImage.color = c;
        }
    }

    private void OnDestroy()
    {
        if (_stats != null)
            _stats.OnStaminaChanged -= UpdateBar;
    }
}
