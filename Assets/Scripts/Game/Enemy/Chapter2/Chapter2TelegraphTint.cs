using Game.Gameplay;
using UnityEngine;

/// <summary>
/// 把通用预警线的黄/红改成赭石和朱砂。原组件仍负责形状，这里只在出画前换色。
/// </summary>
public sealed class Chapter2TelegraphTint : MonoBehaviour
{
    private LineRenderer _line;

    private void LateUpdate()
    {
        if (_line == null)
        {
            _line = GetComponentInChildren<LineRenderer>(true);
        }

        if (_line == null || !_line.enabled)
        {
            return;
        }

        var current = _line.startColor;
        var parryable = current.g > current.r * 0.6f;
        var ink = parryable ? Chapter2ArtPalette.OchreColor : Chapter2ArtPalette.CinnabarColor;
        var tinted = new Color(ink.r, ink.g, ink.b, current.a);
        _line.startColor = tinted;
        _line.endColor = tinted;
    }
}
