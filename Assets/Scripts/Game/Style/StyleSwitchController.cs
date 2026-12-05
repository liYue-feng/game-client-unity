using UnityEngine;

/// <summary>
/// 流派切换与特殊技能。键盘 1 到 5 和 U 由 InputMediator 读入，这里只消费结果。
/// 手机按钮尚未接入。
/// </summary>
public class StyleSwitchController : MonoBehaviour
{
    private PlayerStateMachine _stateMachine;
    private InputMediator _input;

    private void Awake()
    {
        _stateMachine = GetComponent<PlayerStateMachine>();
        _input = GetComponent<InputMediator>();
    }

    private void LateUpdate()
    {
        if (_input == null)
        {
            _input = GetComponent<InputMediator>();
        }

        if (_input == null || _stateMachine == null)
        {
            return;
        }

        var state = _stateMachine.CurrentState;
        if (state == PlayerState.Hurt || state == PlayerState.Die || state == PlayerState.Dash)
        {
            return;
        }

        if (_input.StyleSwitchDigit >= 1 && _input.StyleSwitchDigit <= 5)
        {
            StyleManager.Instance.SwitchStyle((CombatStyleID)_input.StyleSwitchDigit);
        }

        if (_input.StyleSpecialPressed)
        {
            StyleManager.Instance.TryUseSpecial(gameObject);
        }
    }
}
