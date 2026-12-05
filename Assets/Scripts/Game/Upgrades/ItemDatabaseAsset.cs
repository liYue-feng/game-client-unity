using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 局内升级数据表。放到 Resources/ItemDatabase 后，UpgradeManager 会优先读它。
/// </summary>
[CreateAssetMenu(fileName = "ItemDatabase", menuName = "Game/Item Database")]
public class ItemDatabaseAsset : ScriptableObject
{
    public List<ItemData> items = new List<ItemData>();
}
