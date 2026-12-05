using UnityEngine;

/// <summary>离线流派货币；真正接触后才入账，不修改在线结算。</summary>
public sealed class GoldBagPickup : MonoBehaviour
{
    private int _value;

    public static void Spawn(Vector3 position, int value)
    {
        var bag = new GameObject("GoldBag");
        bag.transform.position = new Vector3(position.x, 0.26f, 0f);
        var renderer = bag.AddComponent<SpriteRenderer>();
        renderer.sprite = PlaceholderSpriteFactory.CreateCircle(18, ShuiMoPalette.BurntSienna, 1f);
        renderer.sortingOrder = 8;
        var trigger = bag.AddComponent<CircleCollider2D>();
        trigger.radius = 0.42f;
        trigger.isTrigger = true;
        bag.AddComponent<GoldBagPickup>()._value = value;
    }

    private void OnTriggerEnter2D(Collider2D other) => TryCollect(other);
    private void OnTriggerStay2D(Collider2D other) => TryCollect(other);

    private void TryCollect(Collider2D other)
    {
        if (_value <= 0 || Time.timeScale <= 0f || LevelAccess.UsesOnlineRecord) return;
        var player = other.GetComponentInParent<CharacterStats>();
        if (player == null || player.IsDead || !player.CompareTag("Player")) return;
        var amount = _value;
        _value = 0;
        StyleUnlockStore.SetOfflineGold(StyleUnlockStore.OfflineGold + amount);
        AudioManager.PlaySfxIfReady("ui_coin");
        VfxLibrary.PlayIfReady("xp-pickup-spark", transform.position);
        Destroy(gameObject);
    }
}
