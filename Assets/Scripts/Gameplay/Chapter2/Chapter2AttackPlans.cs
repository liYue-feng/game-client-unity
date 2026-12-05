using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 第 2 章攻击快照。几何在开战前写死，预警和结算读同一份计划。
    /// </summary>
    public static class Chapter2AttackPlans
    {
        public static EnemyAttackPlan PaperDollLunge(int facingDirection, int damage)
        {
            var facing = facingDirection < 0 ? -1 : 1;
            return EnemyAttackPlan.Box(
                "paper_doll_lunge",
                Chapter2EnemyBalance.PaperDollTelegraphSeconds,
                Chapter2EnemyBalance.PaperDollCommitSeconds,
                0.08f,
                true,
                new Vector2(facing * 0.45f, 0.2f),
                new Vector2(0.7f, 0.55f),
                facing,
                new Vector2(facing, 0f),
                1,
                0f,
                damage,
                4f);
        }

        public static EnemyAttackPlan PaperDollInkBurst(int damage)
        {
            return EnemyAttackPlan.Circle(
                "paper_ink",
                Chapter2EnemyBalance.InkBurstTelegraphSeconds,
                0.05f,
                0f,
                false,
                new Vector2(0f, 0.2f),
                Chapter2EnemyBalance.InkBurstRadius,
                1,
                Vector2.right,
                1,
                0f,
                damage,
                2f);
        }

        public static EnemyAttackPlan InkMonkSweep(int facingDirection, int damage)
        {
            var facing = facingDirection < 0 ? -1 : 1;
            return EnemyAttackPlan.Box(
                "ink_monk_sweep",
                Chapter2EnemyBalance.InkMonkTelegraphSeconds,
                Chapter2EnemyBalance.InkMonkCommitSeconds,
                Chapter2EnemyBalance.InkMonkRecoverySeconds,
                true,
                new Vector2(facing * 0.9f, 0.35f),
                new Vector2(1.8f, 1f),
                facing,
                new Vector2(facing, 0f),
                1,
                0f,
                damage,
                6f);
        }

        public static EnemyAttackPlan BellCharge(int facingDirection, int damage)
        {
            var facing = facingDirection < 0 ? -1 : 1;
            return EnemyAttackPlan.Box(
                "bell_charge",
                Chapter2EnemyBalance.BellChargeTelegraphSeconds,
                Chapter2EnemyBalance.BellChargeCommitSeconds,
                0.35f,
                true,
                new Vector2(facing * 1.7f, 0.4f),
                new Vector2(3.1f, 1.25f),
                facing,
                new Vector2(facing, 0f),
                1,
                0f,
                damage,
                11f);
        }

        public static EnemyAttackPlan BellWavePulse(int direction, float distance, int damage)
        {
            var facing = direction < 0 ? -1 : 1;
            return EnemyAttackPlan.Circle(
                "bell_wave",
                Chapter2EnemyBalance.WaveTelegraphSeconds,
                0.08f,
                0f,
                false,
                new Vector2(facing * distance, 0.45f),
                Chapter2EnemyBalance.WaveRadius,
                facing,
                new Vector2(facing, 0f),
                1,
                0f,
                damage,
                7f);
        }

        public static EnemyAttackPlan BellWaveCast()
        {
            return EnemyAttackPlan.Circle(
                "bell_wave",
                Chapter2EnemyBalance.WaveTelegraphSeconds,
                Chapter2EnemyBalance.WaveCommitHoldSeconds,
                0.25f,
                false,
                new Vector2(0f, 0.7f),
                0.45f,
                1,
                Vector2.right,
                1,
                0f,
                0,
                0f);
        }

        public static EnemyAttackPlan BellRainDrop(int damage)
        {
            return EnemyAttackPlan.Circle(
                "bell_rain",
                Chapter2EnemyBalance.RainTelegraphSeconds,
                0.08f,
                0f,
                false,
                Vector2.zero,
                Chapter2EnemyBalance.RainRadius,
                1,
                Vector2.down,
                1,
                0f,
                damage,
                3f);
        }

        public static EnemyAttackPlan BellRainCast()
        {
            return EnemyAttackPlan.Circle(
                "bell_rain",
                Chapter2EnemyBalance.RainTelegraphSeconds,
                0.2f,
                0.25f,
                false,
                new Vector2(0f, 0.7f),
                0.45f,
                1,
                Vector2.down,
                1,
                0f,
                0,
                0f);
        }

        public static EnemyAttackPlan BellSummonMark()
        {
            return EnemyAttackPlan.Circle(
                "bell_summon",
                Chapter2EnemyBalance.BellSummonTelegraphSeconds,
                0.2f,
                0.35f,
                false,
                new Vector2(0f, 0.55f),
                1.15f,
                1,
                Vector2.right,
                1,
                0f,
                0,
                0f);
        }
    }
}
