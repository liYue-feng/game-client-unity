using System.Collections.Generic;
using Game.Gameplay;

/// <summary>
/// 默认 10 波战役。波次数据集中在这里，后续短关卡可以直接换成外部配置。
/// </summary>
public static class BattleWaveCatalog
{
    public static EnemySpawnGroup[] CreateDefaultCampaign()
    {
        var waves = new EnemySpawnGroup[10];
        for (int w = 0; w < waves.Length; w++)
        {
            var wave = new EnemySpawnGroup();
            wave.spawnDelay = UnityEngine.Mathf.Max(0.3f, 0.8f - w * 0.05f);

            int gruntCount = 3 + w * 2;
            int archerCount = w >= 2 ? w : 0;
            int eliteCount = w >= 5 ? (w - 4) : 0;
            int bossCount = (w + 1) % 5 == 0 ? 1 : 0;

            var entries = new List<EnemySpawnEntry>();
            ArenaSpawnSide NextSide() => ((w + entries.Count) & 1) == 0
                ? ArenaSpawnSide.Right
                : ArenaSpawnSide.Left;

            if (gruntCount > 0)
            {
                entries.Add(new EnemySpawnEntry
                {
                    enemyType = "grunt",
                    count = gruntCount,
                    preferredSide = NextSide()
                });
            }

            if (archerCount > 0)
            {
                entries.Add(new EnemySpawnEntry
                {
                    enemyType = "archer",
                    count = archerCount,
                    preferredSide = NextSide()
                });
            }

            if (eliteCount > 0)
            {
                entries.Add(new EnemySpawnEntry
                {
                    enemyType = "elite",
                    count = eliteCount,
                    preferredSide = NextSide()
                });
            }

            if (bossCount > 0)
            {
                entries.Add(new EnemySpawnEntry
                {
                    enemyType = "boss",
                    count = bossCount,
                    preferredSide = NextSide()
                });
            }

            wave.enemies = entries.ToArray();
            waves[w] = wave;
        }

        return waves;
    }
}
