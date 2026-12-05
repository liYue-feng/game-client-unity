using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 第 2 章敌人数值。第 1 章 Boss 基线是 300 血、25 伤害、砸地 30。
    /// 钟魂血量和冲锋伤害都高于这条基线，阶段二靠新招而不是再乘一套狂暴系数。
    /// </summary>
    public static class Chapter2EnemyBalance
    {
        public const string PaperDollId = "paper_doll";
        public const string InkMonkId = "ink_monk";
        public const string BellSoulId = "bell_soul";

        public const int PaperDollMaxHp = 1;
        public const int PaperDollDamage = 8;
        public const float PaperDollMoveSpeed = 5.1f;
        public const float PaperDollAttackRange = 0.85f;
        public const float PaperDollChaseRange = 11f;
        public const float PaperDollTelegraphSeconds = 0.28f;
        public const float PaperDollCommitSeconds = 0.16f;
        public const int PaperDollExp = 0;
        public const int SwarmPerSide = 3;

        public const float InkBurstRadius = 0.58f;
        public const float InkBurstTelegraphSeconds = 0.42f;
        public const float InkBurstLingerSeconds = 0.5f;
        public const int InkBurstDamage = 14;

        public const int InkMonkMaxHp = 160;
        public const int InkMonkDamage = 22;
        public const float InkMonkMoveSpeed = 1.2f;
        public const float InkMonkAttackRange = 1.45f;
        public const float InkMonkChaseRange = 9f;
        public const float InkMonkTelegraphSeconds = 0.95f;
        public const float InkMonkCommitSeconds = 0.35f;
        public const float InkMonkRecoverySeconds = 0.4f;
        public const float GuardBreakSeconds = 1.5f;
        public const float GuardBreakDamageMultiplier = 1.5f;
        public const int InkMonkExp = 8;

        public const int BellSoulMaxHp = 440;
        public const int BellSoulContactDamage = 28;
        public const float BellSoulMoveSpeed = 2.15f;
        public const float BellSoulAttackRange = 2.3f;
        public const float BellSoulChaseRange = 12f;
        public const int BellSoulExp = 24;

        public const int BellChargeDamage = 34;
        public const float BellChargeTelegraphSeconds = 0.85f;
        public const float BellChargeCommitSeconds = 0.45f;
        public const float BellChargeSpeed = 8f;

        public const int BellWaveDamage = 20;
        public const float WaveTelegraphSeconds = 0.42f;
        public const float WaveRadius = 0.82f;
        public const float WaveStepDelay = 0.3f;
        public const float WaveCommitHoldSeconds = 0.85f;

        public const int BellRainDamage = 16;
        public const float RainTelegraphSeconds = 0.7f;
        public const float RainRadius = 0.95f;
        public const int BellRainCount = 4;

        public const int BellSummonCount = 4;
        public const float BellSummonTelegraphSeconds = 0.65f;

        public static readonly float[] WaveDistances = { 1.05f, 2.55f, 4.15f };

        public static readonly Vector2[] RainOffsets =
        {
            new Vector2(-1.5f, 0.2f),
            new Vector2(1.35f, 0.15f),
            new Vector2(0.1f, 0.35f),
            new Vector2(2.4f, 0.05f)
        };

        /// <summary>
        /// 严格低于 50% 才进入阶段二。正好一半仍停留在阶段一。
        /// </summary>
        public static int ResolveBellSoulPhase(int hp, int maxHp)
        {
            if (maxHp <= 0)
            {
                return 1;
            }

            return hp * 2 < maxHp ? 2 : 1;
        }
    }
}
