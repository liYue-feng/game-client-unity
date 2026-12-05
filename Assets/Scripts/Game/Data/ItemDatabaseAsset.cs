using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Data
{
    [Serializable]
    public sealed class ItemConfigEntry
    {
        public string itemId;
        public string itemName;
        public ItemData.ItemType type;
        public ItemData.Rarity rarity = ItemData.Rarity.Common;
        [TextArea] public string description;
        public int maxLevel = 5;
        public int attackBonus;
        public int maxHpBonus;
        public float moveSpeedBonus;
        public float critChanceBonus;
        public float cooldownReduction;
        public float expGainBonus;
        public bool isWeapon;
        public string weaponBehaviourId;
        public string specialEffect;
    }

    [CreateAssetMenu(fileName = "ItemDatabase", menuName = "Game/Data/Item Database")]
    public sealed class ItemDatabaseAsset : ScriptableObject
    {
        public List<ItemConfigEntry> items = new List<ItemConfigEntry>();

        public ItemConfigEntry FindById(string itemId)
        {
            return items.Find(i => i != null && string.Equals(i.itemId, itemId, StringComparison.OrdinalIgnoreCase));
        }
    }
}
