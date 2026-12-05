using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Data
{
    [Serializable]
    public sealed class StyleConfigEntry
    {
        public CombatStyleID styleId;
        public string styleName;
        public float damageMultiplier = 1f;
        public float speedMultiplier = 1f;
        public float parryMultiplier = 1f;
        public float dashSpeedMultiplier = 1f;
        public float dashCostMultiplier = 1f;
        public int specialResourceMax = 100;
        public string specialResourceName;
        [TextArea] public string description;
        public Sprite icon;
    }

    [CreateAssetMenu(fileName = "StyleDatabase", menuName = "Game/Data/Style Database")]
    public sealed class StyleDatabaseAsset : ScriptableObject
    {
        public List<StyleConfigEntry> styles = new List<StyleConfigEntry>();

        public StyleConfigEntry FindById(CombatStyleID styleId)
        {
            return styles.Find(s => s != null && s.styleId == styleId);
        }
    }
}
