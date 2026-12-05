using UnityEngine;

/// <summary>
/// 冲刺时忽略和玩家的实体碰撞，让绕背和穿过墨环走得通。平时仍然挡住走位。
/// </summary>
public sealed class Chapter2DashPassage : MonoBehaviour
{
    private Collider2D _body;
    private Collider2D _playerBody;
    private bool _ignoring;

    private void OnDisable()
    {
        SetIgnored(false);
    }

    private void Update()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            SetIgnored(false);
            return;
        }

        if (_body == null)
        {
            _body = GetComponent<Collider2D>();
        }

        if (_playerBody == null)
        {
            _playerBody = player.GetComponent<Collider2D>();
        }

        var state = player.GetComponent<PlayerStateMachine>();
        var dashing = state != null && state.CurrentState == PlayerState.Dash;
        SetIgnored(dashing);
    }

    private void SetIgnored(bool ignore)
    {
        if (_ignoring == ignore || _body == null || _playerBody == null)
        {
            _ignoring = ignore && _body != null && _playerBody != null;
            return;
        }

        Physics2D.IgnoreCollision(_body, _playerBody, ignore);
        _ignoring = ignore;
    }
}
