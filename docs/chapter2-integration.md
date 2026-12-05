# 第 2 章敌人接线清单

关卡框架负责波次和选关。本文件只说明怎么把纸人、墨僧、钟魂接进那套数据，不改 `WaveSpawner` 或 `BattleSceneSetup`。

对象池和生成入口在 `Assets/Scripts/Game/Enemy/Chapter2/Chapter2EnemyRegistry.cs`。类型字符串：

| 类型字符串 | 组件 | 说明 |
| --- | --- | --- |
| `paper_doll` | `PaperDoll` | 快攻小怪，生命 1，死亡留下墨区 |
| `ink_monk` | `InkMonk` | 持盾精英 |
| `bell_soul` | `BellSoul` | 第 2 章 Boss。不继承 `Boss` |

数值在 `Assets/Scripts/Gameplay/Chapter2/Chapter2EnemyBalance.cs`。

## WaveSpawner 需要加的代码

`CreateEnemy` 的 `switch` 在 `default` 之前加上：

```csharp
case "paper_doll":
case "ink_monk":
case "bell_soul":
    if (!Chapter2EnemyRegistry.TryPopulate(obj, enemyType))
    {
        break;
    }
    enemyBase = obj.GetComponent<EnemyBase>();
    break;
```

`TryPopulate` 会补精灵、碰撞尺寸、经验和 `Chapter2TelegraphTint`。`WaveSpawner` 里已经加过的 `SpriteRenderer`、`Rigidbody2D`、`BoxCollider2D`、`Enemy` 标签可以留着，`TryPopulate` 会改碰撞尺寸和精灵。

不要对这三类再调用 `Chapter2EnemyRegistry.RegisterPools`。`WaveSpawner.RegisterPools` 自己会用 `CreateEnemy` 注册池。两边同时注册同一个 key，后一次会被 `ObjectPool.Register` 拒绝。

## 关卡数据

`EnemySpawnEntry.enemyType` 填上表里的字符串。`preferredSide` 对纸人请左右交替，让他们从两侧进场。建议一小波 3 到 5 只纸人再跟 1 个墨僧。钟魂单独成波，`count = 1`。

纸人死亡墨区、钟魂震波和墨雨不是波次敌人，不要写进 `enemies`。它们由敌人自己生成。

## Boss HUD

`WaveSpawner` 只在 `enemyBase is Boss` 时触发 `OnBossSpawned` / `OnBossRemoved`。`BellSoul` 故意不继承 `Boss`，避免带上第 1 章墨灵的招式和狂暴变色。

关卡框架要另加一条：

```csharp
if (enemyBase is BellSoul bellSoul)
{
    // 绑定第 2 章 Boss 血条。阶段用 bellSoul.CurrentPhase，变化走 bellSoul.OnPhaseChanged。
}
```

死亡退池仍走现有的 `OnDeath` 监听。`BellSoul` 是 `EnemyBase`，这条不用改。

## 独立生成

不经过波次时：

```csharp
Chapter2EnemyRegistry.RegisterPools();
Chapter2EnemyRegistry.Spawn(Chapter2EnemyBalance.PaperDollId, position);
Chapter2EnemyRegistry.SpawnPaperSwarm(origin, Chapter2EnemyBalance.SwarmPerSide);
Chapter2EnemyRegistry.Spawn(Chapter2EnemyBalance.InkMonkId, monkPosition);
Chapter2EnemyRegistry.Spawn(Chapter2EnemyBalance.BellSoulId, bossPosition);
```

这条路径自己建池，不会归还到 `WaveSpawner` 的租约里。正式关卡请走上一节的 `CreateEnemy`，让现有死亡退池继续生效。

## 战斗手感（接关卡时不要另写一套判定）

- 没有跳跃。墨环、墨雨、纸人墨区都靠冲刺无敌帧穿过。
- 墨僧冲刺时会暂时忽略和玩家的碰撞，方便绕到背后。平时碰撞还在，不能走着穿过去。
- 钟魂攻击沿用 `EnemyAttackPlan`：预警前冻结位置，结算用冻结时的几何。撞钟冲锋会位移，伤害留在预警框里。
- 阶段二条件是生命严格低于 50%。正好一半仍是阶段一。
- 正式波次每侧纸人数量用 `SwarmPerSide`（3）。自动战斗脚本每侧只生成 2 只，避免脚本玩家被扑击连进受击。
- 自动战斗开局对玩家 `PayHealth(InkBurstDamage)`，记下一团死亡墨区。脚本玩家的纸人冲刺无敌会把整场墨区挡掉，这一下用来保留挑战，不改变敌人自己的结算。
- 钟魂不走 `Boss`，血条要听 `BellSoul` 自己的阶段事件。
