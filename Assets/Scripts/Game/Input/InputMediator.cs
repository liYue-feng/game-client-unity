using UnityEngine;

/// <summary>
/// 输入中介器：统一键盘/新手柄/手势输入到同一接口。
/// PlayerStateMachine 和 PlayerController 只从这里读取输入，
/// 不关心输入来自哪里。
///
/// 自动检测：优先用 NewInputHandler（新InputSystem），
/// 如果没有则回退到老 InputHandler。
/// </summary>
[DefaultExecutionOrder(-40)]
public class InputMediator : MonoBehaviour
{
    private InputHandler _inputHandler;
    private bool _hudAttack, _hudDash, _hudSpecial;
    private int _hudStyle;
    public InkVirtualJoystick HudJoystick { get; set; }

    public void QueueHudAction(int index)
    {
        if (index == 0) _hudAttack = true;
        if (index == 1) _hudSpecial = true;
        if (index == 2) _hudDash = true;
    }

    public void QueueStyleSwitch(int digit) => _hudStyle = digit;

    /// <summary>水平移动输入 -1~1</summary>
    public float MoveInput { get; private set; }
    /// <summary>本帧是否按了攻击</summary>
    public bool AttackPressed { get; private set; }
    /// <summary>本帧是否按了弹反</summary>
    public bool ParryPressed { get; private set; }
    /// <summary>本帧是否按了冲刺</summary>
    public bool DashPressed { get; private set; }
    /// <summary>本帧是否按了暂停</summary>
    public bool PausePressed { get; private set; }
    /// <summary>本帧是否按了背包</summary>
    public bool InventoryPressed { get; private set; }
    /// <summary>本帧是否按了重击</summary>
    public bool HeavyAttackPressed { get; private set; }
    /// <summary>本帧是否按了流派特殊技能（键盘 U）</summary>
    public bool StyleSpecialPressed { get; private set; }
    /// <summary>本帧要切换的流派序号，0 表示不切，1 到 5 对应键盘 1 到 5</summary>
    public int StyleSwitchDigit { get; private set; }

    /// <summary>
    /// 自动游玩或测试注入的本帧输入。有供应器时不再读键盘。
    /// </summary>
    public System.Func<ScriptedBattleInput> ScriptedInputSupplier;

    private void Awake()
    {
        _inputHandler = GetComponent<InputHandler>();
    }

    private void Update()
    {
        // 重置所有脉冲信号
        MoveInput = 0f;
        AttackPressed = false;
        ParryPressed = false;
        DashPressed = false;
        PausePressed = false;
        InventoryPressed = false;
        HeavyAttackPressed = false;
        StyleSpecialPressed = false;
        StyleSwitchDigit = 0;

        var hudAttack = _hudAttack;
        var hudDash = _hudDash;
        var hudSpecial = _hudSpecial;
        var hudStyle = _hudStyle;
        _hudAttack = _hudDash = _hudSpecial = false;
        _hudStyle = 0;

        if (ScriptedInputSupplier != null)
        {
            var scripted = ScriptedInputSupplier();
            MoveInput = Mathf.Clamp(scripted.Move, -1f, 1f);
            AttackPressed = scripted.Attack;
            DashPressed = scripted.Dash;
            HeavyAttackPressed = scripted.HeavyAttack;
            ParryPressed = scripted.Parry;
            StyleSpecialPressed = scripted.StyleSpecial;
            StyleSwitchDigit = scripted.StyleSwitch;
            return;
        }

        // 使用老输入系统
        if (_inputHandler != null)
        {
            MoveInput = _inputHandler.MoveInput;
            AttackPressed = _inputHandler.AttackPressed;
            ParryPressed = _inputHandler.ParryPressed;
            DashPressed = _inputHandler.DashPressed;
            HeavyAttackPressed = _inputHandler.HeavyAttackPressed;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
            PausePressed = true;
        if (Input.GetKeyDown(KeyCode.Tab))
            InventoryPressed = true;
        if (Input.GetKeyDown(KeyCode.U))
            StyleSpecialPressed = true;
        for (int digit = 0; digit < 5; digit++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + digit))
            {
                StyleSwitchDigit = digit + 1;
                break;
            }
        }

        // GestureInput 的旧语义（滑动冲刺、长按重击）不接入。触摸走 InkTouchControls。
        AttackPressed |= hudAttack;
        DashPressed |= hudDash;
        StyleSpecialPressed |= hudSpecial;
        if (StyleSwitchDigit == 0) StyleSwitchDigit = hudStyle;
        if (Mathf.Abs(MoveInput) < 0.01f && HudJoystick != null) MoveInput = HudJoystick.Direction.x;
        var touch = InkTouchControls.Instance;
        if (touch != null && touch.HasSample)
        {
            var sample = touch.Current;
            if (Mathf.Abs(MoveInput) < 0.01f)
            {
                MoveInput = Mathf.Clamp(sample.Move, -1f, 1f);
            }

            AttackPressed |= sample.Attack;
            HeavyAttackPressed |= sample.HeavyAttack;
            ParryPressed |= sample.Parry;
            DashPressed |= sample.Dash;
            if (sample.Dash && sample.DashDirection != 0 && Mathf.Abs(MoveInput) < 0.01f)
            {
                MoveInput = sample.DashDirection;
            }
        }
    }
}

/// <summary>一帧脚本输入。未赋值的布尔量保持 false。</summary>
public struct ScriptedBattleInput
{
    public float Move;
    public bool Attack;
    public bool Dash;
    public bool HeavyAttack;
    public bool Parry;
    public bool StyleSpecial;
    public int StyleSwitch;
}
