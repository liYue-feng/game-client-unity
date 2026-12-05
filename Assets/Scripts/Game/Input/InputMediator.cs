using UnityEngine;

/// <summary>
/// 输入中介器：统一键盘/新手柄/手势输入到同一接口。
/// PlayerStateMachine 和 PlayerController 只从这里读取输入，
/// 不关心输入来自哪里。
///
/// 自动检测：优先用 NewInputHandler（新InputSystem），
/// 如果没有则回退到老 InputHandler。
/// </summary>
public class InputMediator : MonoBehaviour
{
    private InputHandler _inputHandler;
    // 阶段5: private GestureInput _gesture;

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
        // 阶段5: _gesture = GetComponent<GestureInput>();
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

        // 临时添加ESC和Tab检测 since old InputHandler doesn't have them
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

        // 阶段5 加入手势时取消注释：
        // if (_gesture != null)
        // {
        //     if (_gesture.AttackPressed) AttackPressed = true;
        //     if (_gesture.ParryPressed) ParryPressed = true;
        //     if (_gesture.DashPressed) DashPressed = true;
        //     if (_gesture.HeavyAttackPressed) HeavyAttackPressed = true;
        // }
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
