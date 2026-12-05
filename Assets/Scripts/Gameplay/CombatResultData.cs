namespace Game.Gameplay
{
    public sealed class CombatResultData
    {
        public int killCount;
        /// <summary>本局关卡号。0 表示调用方没填，结算时按 1 上报以保持旧契约。</summary>
        public int dungeonLevel;
        public int expGained;
        public int maxCombo;
        public int survivalTime;
        public int playerLevel;
        public int bossKills;
        public int elementalUpgradeCount;
        public int summonUpgradeCount;
        public int styleSwitchCount;
        public int styleId;
        public int[] obtainedUpgradeIds;
    }
}
