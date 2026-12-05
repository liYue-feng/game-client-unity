using System;

namespace Game.Gameplay
{
    public sealed class PlannedWave
    {
        public float spawnDelay;
        public PlannedSpawn[] spawns = Array.Empty<PlannedSpawn>();
    }

    public sealed class PlannedSpawn
    {
        public string type;
        public int count;
        public ArenaSpawnSide side;
        public float delayBefore;
        public float interval;
        public float hpScale;
    }

    /// <summary>
    /// 把关卡表编译成刷怪器能直接执行的排程。间隔和停顿与 LevelCatalog.ScheduledSpawnSeconds 使用同一公式。
    /// </summary>
    public static class LevelWavePlan
    {
        public static PlannedWave[] Compile(LevelData level)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            if (level.waves == null)
            {
                throw new ArgumentException("关卡没有波次。", nameof(level));
            }

            var waves = new PlannedWave[level.waves.Length];
            var alternate = 0;
            for (var w = 0; w < level.waves.Length; w++)
            {
                var source = level.waves[w];
                var planned = new PlannedWave
                {
                    spawnDelay = Math.Max(0.05f, source.spawnDelay),
                    spawns = new PlannedSpawn[source.enemies.Length]
                };
                for (var i = 0; i < source.enemies.Length; i++)
                {
                    var spawn = source.enemies[i];
                    ArenaSpawnSide side;
                    if (spawn.side == "left")
                    {
                        side = ArenaSpawnSide.Left;
                    }
                    else if (spawn.side == "right")
                    {
                        side = ArenaSpawnSide.Right;
                    }
                    else
                    {
                        side = (alternate & 1) == 0 ? ArenaSpawnSide.Right : ArenaSpawnSide.Left;
                        alternate++;
                    }

                    planned.spawns[i] = new PlannedSpawn
                    {
                        type = spawn.type,
                        count = spawn.count,
                        side = side,
                        delayBefore = Math.Max(0f, spawn.delayBefore),
                        interval = LevelCatalog.EffectiveInterval(source, spawn),
                        hpScale = LevelCatalog.Positive(spawn.hpScale)
                    };
                }

                waves[w] = planned;
            }

            return waves;
        }
    }
}
