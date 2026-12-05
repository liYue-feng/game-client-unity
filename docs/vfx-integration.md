# 水墨特效接线清单

`VfxLibrary` 与 Prefab 已提供资源查找和对象池入口。接线待 grok 玩法分支合并后进行。

| 触发点 | 文件与方法 | 特效 ID |
| --- | --- | --- |
| 轻击/重击挥刀 | `Game/Weapons/InkSlashSpawner.cs`，生成斩击物体处 | `ink-slash-light`，重击后续补 `ink-slash-heavy` |
| 命中 | `Game/Combat/CombatHit.cs` 对应命中确认处 | `ink-splash-a` |
| 墨滴散射 | 命中后追加表现处 | `ink-drops` |
| 冲刺残影 | `Game/Character/` 冲刺状态进入处 | `ink-dash-trail` |
| 弹反成功 | `Game/Combat/CombatHit.cs` 弹反成功分支 | `ink-parry-bloom` |
| Boss 预警 | `Game/Enemy/Boss.cs` 进入 Telegraph 处 | `boss-telegraph-ring` |
| 技能扩散圆环 | 技能释放位置 | `ink-ripple` |
| 墨旋 | 技能持续旋转表现 | `ink-swirl` |
| 墨弹 | `Game/Weapons/InkBoltSpawner.cs` 发射表现 | `ink-bolt` |
| 敌人死亡 | `Game/Enemy/EnemyBase.cs` 死亡结算处 | `enemy-death-dissolve` |
| 升级 | 升级选择确认处 | `level-up-ink-glow` |
| 经验拾取 | 经验对象被收取处 | `xp-pickup-spark` |
| Boss 砸地 | `Game/Enemy/Boss.cs` 砸地命中结算处 | `boss-ground-ink-wave` |

播放方式为 `VfxLibrary.Instance.Play(effectId, worldPosition, lifetime)`。资源缺失时返回 `false`，调用方可保留原表现。
