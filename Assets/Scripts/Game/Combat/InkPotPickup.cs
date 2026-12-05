using System.Collections;
using UnityEngine;

/// <summary>
/// 墨壶：敌人低概率掉落，拾取后回复最大生命的一部分。
/// </summary>
public class InkPotPickup : MonoBehaviour
{
    public float healFraction = BattleArenaSafety.InkPotHealFraction;
    public float attractRange = 3f;
    public float lifetime = 12f;

    private Transform _player;
    private CharacterStats _playerStats;
    private bool _collected;
    private Rigidbody2D _rb;
    private float _speed;

    private void Start()
    {
        _rb = gameObject.AddComponent<Rigidbody2D>();
        _rb.gravityScale = 0f;
        _rb.drag = 6f;

        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            _player = playerObj.transform;
            _playerStats = playerObj.GetComponent<CharacterStats>();
        }

        var sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = PlaceholderSpriteFactory.CreateCircle(8, ShuiMoPalette.InkBlack, 0.7f);
        sr.sortingOrder = 50;

        var col = gameObject.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.3f;

        if (Application.isPlaying)
        {
            StartCoroutine(SafetyTimeout(lifetime));
        }
    }

    private void Update()
    {
        if (_collected || _player == null || _rb == null)
        {
            return;
        }

        float dist = Vector2.Distance(transform.position, _player.position);
        if (dist > attractRange)
        {
            return;
        }

        _speed = Mathf.Min(16f, _speed + 8f * Time.deltaTime);
        Vector2 dir = (_player.position - transform.position).normalized;
        _rb.velocity = dir * _speed;
    }

    private IEnumerator SafetyTimeout(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (this != null && gameObject != null && !_collected)
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryCollect(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryCollect(other);
    }

    private void TryCollect(Collider2D other)
    {
        if (_collected || _player == null || other == null)
        {
            return;
        }

        if (!other.CompareTag("Player") && other.gameObject != _player.gameObject)
        {
            return;
        }

        _collected = true;
        if (_playerStats != null && !_playerStats.IsDead)
        {
            int amount = Mathf.Max(1, Mathf.RoundToInt(_playerStats.maxHp * healFraction));
            _playerStats.Heal(amount);
        }

        Destroy(gameObject);
    }
}
