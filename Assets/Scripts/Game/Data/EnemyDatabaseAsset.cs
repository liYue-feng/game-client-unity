using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Data
{
    [Serializable]
    public sealed class EnemyConfigEntry
    {
        public string enemyId;
        public string displayName;
        public int maxHp;
        public int damage;
        public float moveSpeed;
        public float attackRange;
        public float chaseRange;
        public float telegraphDuration;
        public float attackDuration;
        public int expValue;
        public bool isBoss;
        public Sprite portrait;
    }

    [CreateAssetMenu(fileName = "EnemyDatabase", menuName = "Game/Data/Enemy Database")]
    public sealed class EnemyDatabaseAsset : ScriptableObject
    {
        public List<EnemyConfigEntry> enemies = new List<EnemyConfigEntry>();

        public EnemyConfigEntry FindById(string enemyId)
        {
            return enemies.Find(e => e != null && string.Equals(e.enemyId, enemyId, StringComparison.OrdinalIgnoreCase));
        }
    }
}
