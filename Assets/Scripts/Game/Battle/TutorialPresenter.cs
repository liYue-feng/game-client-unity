using Game.Gameplay.Onboarding;
using UnityEngine;

/// <summary>
/// 战斗场景新手引导驱动器：
/// - 替换旧的四步本地 TutorialSequence 路径，全面由 OnboardingHost.Instance.Director 驱动；
/// - 逐帧同步 InputMediator 的脚本输入来源，自动游玩或注入输入时隐藏且不写进度；
/// - 仅在可操作帧把真实输入送给 Director.ObserveTutorialInput；
/// - 持有水墨展示层 OnboardingOverlayView（Canvas 名称沿用 TutorialCanvas，层级 160 可叠于升级弹窗之上）。
/// </summary>
public sealed class TutorialPresenter : MonoBehaviour
{
    private OnboardingHost _host;
    private OnboardingDirector _director;
    private OnboardingOverlayView _overlay;
    private InputMediator _input;
    private PlayerInputBridge _inputBridge;
    private CharacterStats _playerStats;

    public OnboardingOverlayView Overlay => _overlay;

    private void Start()
    {
        _host = OnboardingHost.Instance;
        _director = _host.Director;
        ResolvePlayerReferences();
        _host.SyncAutomatedFromInput(_input);

        _overlay = gameObject.AddComponent<OnboardingOverlayView>();
        _overlay.Configure("TutorialCanvas", 160, isBattleView: true);
    }

    private void Update()
    {
        if (_host == null)
        {
            _host = OnboardingHost.Instance;
            _director = _host.Director;
        }

        if (_input == null || _inputBridge == null || _playerStats == null)
        {
            ResolvePlayerReferences();
        }

        _host.SyncAutomatedFromInput(_input);

        if (CanObservePlayerInput())
        {
            _director.ObserveTutorialInput(
                _input.MoveInput,
                _input.AttackPressed,
                _input.DashPressed,
                _input.ParryPressed,
                Time.deltaTime);
        }
    }

    private void ResolvePlayerReferences()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            _input = player.GetComponent<InputMediator>();
            _inputBridge = player.GetComponent<PlayerInputBridge>();
            _playerStats = player.GetComponent<CharacterStats>();
        }
        else if (_input == null)
        {
            _input = FindObjectOfType<InputMediator>();
        }
    }

    private bool CanObservePlayerInput()
    {
        if (_director == null || _input == null)
        {
            return false;
        }

        if (_input.ScriptedInputSupplier != null || _host.IsAutomated)
        {
            return false;
        }

        if (Time.timeScale <= 0f)
        {
            return false;
        }

        if (_inputBridge != null && !_inputBridge.InputEnabled)
        {
            return false;
        }

        if (_playerStats != null && _playerStats.IsDead)
        {
            return false;
        }

        return true;
    }
}
