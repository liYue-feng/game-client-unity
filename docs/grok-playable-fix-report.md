# 一关可玩性修复报告

分支：`liyuefeng/grok-unity-playable`（基于 `2eb3c40`，未 push，未合并 master）。

Unity：本机 `E:\Unity_App\Editor\Unity.exe` 2022.3.62f2。`ProjectSettings/ProjectVersion.txt` 仍保持仓库里的 2022.3.47f1，没有提交编辑器升级。`com.unity.ugui` 从仓库里的 2.0.0 锁回 2022.3 内置的 1.0.0，否则本机无法解析包。

## 修复前 / 修复后自动游玩

自动操作脚本是 `BattleAutoPlayer`：朝最近的活敌人走，进入刀程（水平距离 ≤ 0.72）后攻击，血量低于 55% 且当前不在挥砍中时向反方向冲刺。播放倍率 4，单帧最大模拟 0.08 秒。40 秒真实时间里存活数和波次都不变则判卡死。

| | 修复前 | 修复后（单独跑） | 修复后（全量 PlayMode 内） |
| --- | --- | --- | --- |
| 结果 | 卡死 | 胜利 | 胜利 |
| 卡死 | True | False | False |
| 玩家阵亡 | False | False | False |
| 到达波次 | 2（索引 1） | 10（索引 10） | 10（索引 10） |
| 存活敌人 | 2 | 0 | 0 |
| 玩家血量 | 35/120 | 295/295 | 180/295 |
| Error/Exception | 0 | 0 | 0 |

修复前两名存活 Grunt 仍在巡逻，血量 69/69，位置 `(18.49, -547.35)` 和 `(45.29, -37922.86)`。69 = 60 × 1.15，说明职业基线没生效，而且掉出平台后仍然占着波次。原始记录在 `Logs/autoplay-before.txt`（不入库）。

修复后单独跑约 63 秒清空 10 波，血被升级和回复补满。放进全量 PlayMode 再跑一次仍然胜利，结束血量 180/295，错误数仍是 0。升级选项随 `UnityEngine.Random` 变化，所以两次结束血量不同，但都没有卡死或阵亡。

回归测试：`BattleAutoPlayRegressionTests.TenWaveAutoPlayClearsTheRunWithoutStallOrErrors`。

## 根因结论

### 1. 出界卡死 — 属实

战场只有约 30×1 的平台，没有墙，也没有坠落即死。击退和冲锋把单位推出平台后，敌人永远留在 `WaveSpawner` 的存活列表里，`WaitUntil` 等不到清空。

修法：左右各一面静态墙（内侧贴着平台边缘，厚 0.5、高 24）。逻辑兜底在 `BattleArenaSafety`：`y < -1.5` 或 `|x| > 16` 视为出界。敌人 `KillFromFall`，清掉经验和墨壶再死，避免掉落物再卡波次。玩家拉回出生点 `(0, 1, 0)`，用 `PayHealth` 扣 `max(8, 10% maxHp)`，无视无敌。巡逻在 `|x| > 14.5` 时转向；Archer 后撤若会越出软边则停下。

波次组成抽到 `BattleWaveCatalog.CreateDefaultCampaign`，`WaveSpawner` 只接收这份数据，方便以后换关卡表。默认仍是 10 波、共 181 个敌人。

测试：`EnemyOutsideArena_DiesWithoutDrops`，`DefaultCampaign_KeepsTenWaveComposition`。全量里原来把精英停在 `(100, 100)` 的用例会触发出界击杀，停靠点改到 `(12, 1, 0)`。

### 2. 敌人基线被收成 60/10/2 — 属实

`InitializeCombatBaseline` 在子类 `Awake` 之前调用 `RecalculateStats`，主属性换算把 maxHp 写成 60。修复前第 2 波 Grunt 是 69 HP，与此一致。

修法：子类改写 `ApplyArchetypeStats`，基线捕获前先调用它，不再走玩家那套主属性换算。

| 职业 | maxHp | 伤害 | 移速 | 追击 |
| --- | --- | --- | --- | --- |
| Grunt | 30 | 10 | 2 | 原值 |
| Archer | 20 | 8 | 1.5 | 10 |
| Elite | 80 | 20 | 3 | 8 |
| Boss | 300 | 25 | 2.5 | 12 |

波次系数仍从第 1 波开始乘。Boss 在第 10 波不再只剩两百出头的血。

测试：`PooledBossBaseline_UsesArchetypeInsteadOfPrimaryConversion`，`PooledArchetypes_KeepDeclaredBaselinesBeforeAwake`。

这次和出界兜底在同一次提交。两边都改 `EnemyBase` 的初始化、`Update` 和 `Die`，拆开中间版本编不过。

### 3. 玩家生存 — 按确认的数值做了

开局 `Awake` 先重算二级属性，再把当前生命和耐力灌满。默认体力 5，最大生命是 120，不是字段初值 100。

| 项目 | 数值 |
| --- | --- |
| 生命回复 | `Secondary.hpRegen`，精神 × 2，默认每秒 6。`PlayerStateMachine.LateUpdate` 调用 `TickHpRegen` |
| 冲刺无敌 | 冲刺状态全程 `SetDashInvulnerable(true)` |
| 受击无敌 | 实际掉血且未死之后 0.5 秒 |
| 清波回复 | 每波清空后、波间延迟前回复 20% 最大生命；已死不回复 |
| 墨壶 | 掉落概率 0.08，拾取回复 25% 最大生命（至少 1） |
| 坠落 | `PayHealth(max(8, 10% maxHp))`，不吃无敌 |
| 吸血 | 背包 `TotalLifestealBonus` + 天赋 `TotalLifestealPercent`（点数，2 表示 2%）。没有实例时不自动创建 |

`TakeDamage` 会挡住无敌。`PayHealth` 不挡，血祭和坠落都走它。

测试：`Player_AwakeFillsRecalculatedMaxHp`，`Player_FallIgnoresInvulnerabilityAndRegenTicks`。原来要求“等待后生命精确相等”的胜利断言，改成不低于快照，因为活着的玩家会持续回复。受击无敌会挡住紧接着的脚本攻击，对应用例在出手前清掉无敌计时。

### 4. 自动武器 — 属实

`CalculateWeaponDamage` 以前直接走玩家剑系攻击。现在用武器自己的 `attackPower`（至少 1）。`UpdateFinalStats` 里已经乘过玩家攻击/10。

墨弹、墨斩、生成点的朝向优先读 `PlayerController.FacingDirection`。玩家转身只改 `flipX`，读 `localScale.x` 会永远朝右。

墨旋 `piercing = true`，并且每 0.2 秒补齐 `2 + level` 颗，不再只在升级时生成一次。远程击退从 5 改为 1.2。

测试：`AutoWeapon_UsesItsOwnAttackPower`，`WeaponForwardOffset_FollowsFacingDirection`。

### 5. 近战击退过大 — 属实

默认击退从 5 改为 1.2，场景里的玩家刀盒同样是 1.2。刀盒在身前 0.5、半宽 0.3，刀程大约到 0.8。敌人受击的垂直冲量从 2 改为 0.25，避免被打飞出平台。敌人攻击计划里的击退没有改。

测试：`PlayerMeleeKnockback_StaysInsideTheHitboxReach`。

自动游玩第一次把停步距离放在 1.05，刀挥空，第 1 波被 Grunt 磨死。停步收到 0.72 之后才能打到人。

### 6. 崩溃 / 黑屏 / 报错 — 这次没复现

修复前卡死的那次错误数是 0，没有崩溃。修复后单独跑和全量 PlayMode 里的自动游玩错误数也是 0。用户当时的日志不在本机，不能对上某一次黑屏。

## 测试结果

EditMode：303/303 通过，0 失败，0 跳过。耗时 1.12 秒，开始于 2026-12-05 09:35:19Z。结果文件 `Logs/editmode-final.xml`（不入库）。

PlayMode：111 项，通过 106，失败 2，跳过 3。耗时 145.4 秒，开始于 2026-12-05 09:29:40Z。结果文件 `Logs/playmode-full.xml`。带图形设备的 batchmode。加上 `-nographics` 时，`BattleEnemyVisualEvidenceTests` 里的 `Camera.Render` 会在原生图形线程 SIGSEGV，套件写不出结果。

失败的两项都是 `ApplicationOfflineStartupTests` 的音频清理：`AudioSource` 已销毁仍访问 `clip`，`MissingReferenceException`。套件开头就失败，和这次战斗改动无关，没有改音频或网络代码。

跳过的三项是 `RealBackendOnlineFlowTests`，原来就是 `Ignore`，这次按约定没有动 `Network/` 和 `Online/`。

`tools/validation` 的 Pester 3.4.0：18 通过，0 失败，约 5.6 秒。

编辑器测试 `PlayableCombatFixTests` 共 9 个，包含在上面的 EditMode 全量里。

## 仍未解决

- 崩溃和黑屏在本机自动游玩里没有出现，没有新的崩溃栈。
- `-nographics` 下视觉取证测试会 SIGSEGV。正式回归请带图形设备跑 PlayMode。
- 两个音频 `MissingReferenceException` 仍失败。
- 真实后端三项测试仍然跳过。
- 自动游玩的结束血量受升级随机数影响（这次 295 和 180 都通关）。它证明 10 波能打完，不是唯一的数值轨迹。
