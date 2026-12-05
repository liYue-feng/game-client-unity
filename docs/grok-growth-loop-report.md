# 局内成长循环修复报告

分支：`liyuefeng/grok-unity-playable`（接在 `70df1ec` 之后，未 push，未合并 master）。生存与出界结论仍在 `docs/grok-playable-fix-report.md`，这里不覆盖。

Unity：本机 `E:\Unity_App\Editor\Unity.exe` 2022.3.62f2。`ProjectSettings/ProjectVersion.txt` 仍是仓库里的 2022.3.47f1，没有提交编辑器升级。`BattleSceneSetup` 只在 `CreateUpgradeManager` 里调用 `PrepareNewBattle`。没有改 `Assets/Scripts/UI/Menu/`、音频、`Assets/Resources/VFX/`、`Game/Visual/Vfx/`、波次和输入。

## 提交

| 提交 | 内容 |
| --- | --- |
| `94218e4` | 背包记下拾取范围和暴击伤害；`RunGrowthRules` 集中稀有度、减速、冷却、吸附 |
| `35074e8` | 升级加成只经背包结算一次；升级后扁平加成还在 |
| `d508f35` | 新开一局清空；满级不再出现；按稀有度加权；数据表优先、硬编码回退 |
| `850ae87` | 一次经验跨多级时，升级选择依次排队 |
| `727ae91` | 冷却缩减改攻击间隔和冲刺冷却；拾取范围改吸附半径 |
| `82d0a87` | 局中选中墨魂或剑灵时立刻生成召唤物 |
| `d2cb3cf` | 元素效果可叠加；冰霜减速有上限；Boss 有控制抗性 |
| `7e325c5` | 十二个 EditMode 测试；自动游玩报告写下等级和构筑 |

## 自动游玩

回归测试仍是 `Game.Tests.PlayMode.BattleAutoPlayRegressionTests.TenWaveAutoPlayClearsTheRunWithoutStallOrErrors`。操作脚本、4 倍速、停步距离 0.72、卡死判定 40 秒都没改。自动游玩每帧选当前面板的第一项。

| | 上一任务单独跑 | 打乱展示前（过程） | 打乱后单独跑 | 本次全量 PlayMode 内 |
| --- | --- | --- | --- | --- |
| 结果 | 胜利 | 胜利 | 胜利 | 胜利 |
| 卡死 / 阵亡 | 否 / 否 | 否 / 否 | 否 / 否 | 否 / 否 |
| 到达波次 | 10 | 10 | 10 | 10 |
| 玩家血量 | 295/295 | 295/295 | 295/295 | 350/350 |
| 位置 | — | — | (-6.64, 0.52, 0.00) | (10.25, 0.52, 0.00) |
| 升级次数 | 当时没有字段 | 6 | 7 | 6 |
| 最终等级 | 当时没有字段 | 8 | 8 | 8 |
| 错误数 | 0 | 0 | 0 | 0 |
| 耗时 | 约 63 秒 | — | 63.149 秒 | 套件共 144.4 秒 |

打乱后单独跑的构筑：`破甲 Lv.1，洞悉 Lv.1，灼烧 Lv.1，ink_swirl Lv.2，ink_bolt Lv.1，ink_slash Lv.1`。记录在 `Logs/autoplay-growth.xml`（2026-12-05 10:13:32Z–10:14:35Z，不入库）。

打乱展示前，第一张卡固定是武器，那次只拿到 `ink_swirl Lv.3，ink_bolt Lv.3`。`CreateUpgradeOptions` 在按权重抽完后做 Fisher-Yates，避免展示顺序把武器钉在第一张。打乱后的单独跑已经抽到被动。

全量套件里同一次测试又通关，血量 350/350，构筑是 `策令 Lv.1，墨焰 Lv.1，金钟罩 Lv.1，剑气 Lv.1，轻功 Lv.1，ink_swirl Lv.1`。抽卡随 `UnityEngine.Random` 变化，结束血量和构筑不同，十波都在约一分钟量级清空，没有卡死或阵亡。

等级和升级次数可以差 1。驱动在场景 Ready 之后才挂上 `BattleAutoPlayer`，更早的 `OnLevelUp` 不计；天赋的起始等级只加等级、不发事件。开局 1 级、结束 8 级，和单独跑记下的 7 次升级一致。

## 九项修法

测试都在 `Assets/Editor/GrowthLoopFixTests.cs`，命名空间 `Game.Editor`。先写失败用例，再改实现。

### 1. 跨局不清空

`Inventory` 仍挂在 `DontDestroyOnLoad` 上。`BattleSceneSetup.CreateUpgradeManager` 在挂上 `UpgradeManager` 后调用 `PrepareNewBattle`：补齐默认库、`Inventory.Reset()`、再尝试读数据表。`Reset` 清掉被动和武器，不发事件，12 个槽可以重新填。

测试：`PrepareNewBattle_ClearsPassivesAndWeaponsSoTheNextRunCanFillSlots`。

### 2. 一级属性只结算一次

`ApplyUpgrade` 不再先 `AddPrimaryBonus` 再写入背包。被动进背包后只走 `CharacterStats.ApplyInventoryBonuses`：先 `RecalculateSecondaryStats`，再把背包里的攻击、生命、暴击、暴击伤害、冲刺冷却加成加上去。升级时 `AddExp` 也改调 `ApplyInventoryBonuses`，扁平加成不会被二级属性重算清掉。

力量 +2 选两次：基础力量不变，背包力量加成为 4，攻击等于「基础主属性 + 背包加成」换算一次。

测试：`ApplyUpgrade_AddsPrimaryBonusOnceThroughInventory`，`AddExp_KeepsFlatInventoryBonusesAfterLevelUp`。

### 3. 满级不再出现

选项池先丢掉已满级条目。武器看 `GetWeaponLevel`，被动看 `UniqueId` 的 `currentLevel`。满级后再选，`ApplyUpgrade` 直接返回，不再加属性。天书、墨宝 `maxLevel = 1`，稀有度标成 Epic。天书选两次后暴击仍是 +5，选项为空。

测试：`CreateUpgradeOptions_SkipsMaxedEntriesAndUsesTheAssignedDatabase`，`DefaultEpicItems_CannotBeSelectedAgainAfterOneLevel`。

### 4. 连续升级排队

`LevelUpUI.Show` 在面板已开时把选项放进队列，不再直接 return。当前面板关掉后，若队列还有选项且组件仍启用，立刻弹出下一份。`OnDisable` / `OnDestroy` 先清空队列再关面板。EditMode 里销毁选项用 `DestroyImmediate`。

测试：`LevelUpUI_QueuesChoicesUntilTheOpenPanelIsResolved`，`LevelUpUI_DisableDropsQueuedChoices`。

### 5. 暴击、冷却、拾取、吸血

吸血本来就读背包 `TotalLifestealBonus` 加天赋，这次没有改那条路径，测试确认 100 点伤害、10% 吸血能从 50 回到 60。

暴击写入 `extraCritValue`。暴击伤害写入 `critDamageBonus`（百分数除以 100）。冷却同时缩短冲刺冷却和自动武器间隔。拾取范围进入 `PassiveItem`，经验水晶吸附半径改为 `3 * (1 + 拾取加成% / 100)`。水晶寿命仍是 15 秒，到时仍 `ForceCollect` 给经验。

数值上限在 `RunGrowthRules`：冷却缩减最多 60%，攻击间隔不低于 0.1 秒。墨弹基础间隔 1.2 秒时，一级冷却加成后是 0.96 秒，二级是 0.72 秒。拾遗每级 +20% 拾取，一级吸附半径 3.6 米。

测试：`InventoryBonuses_DriveCritCooldownPickupAndLifesteal`。

### 6. 稀有度加权

权重：Common 12、Rare 4、Epic 1。三种都在池里时大约是 70.6% / 23.5% / 5.9%。仍先按 `weaponRatio = 0.4` 把名额分到武器池和道具池，池内按权重无放回抽取，最后打乱展示顺序。

测试：`RunGrowthRules_WeightsCommonAboveEpic`。

### 7. 局中召唤

`InitializeForBattle` 仍只在开局调一次，它会清空再按当时背包生成。局中不再调它。背包变化时按类型增量生成或刷新：已有则改伤害，没有则生成。策令只加成墨雨伤害，不生成实体。墨雨仍由 `SummonManager.Update` 扫背包。

测试：`SummonManager_SpawnsInkSpiritWhenChosenDuringBattle`。开局 0 个；选墨魂后恰好 1 个、伤害 8；再升一级仍是 1 个、伤害 11。

### 8. 元素可叠加，冰霜不再定身

去掉「先销毁目标上已有效果」的路径。每种元素自己计时，同种刷新，异种并存。冰霜每级 20% 减速，经 `ClampSlow` 封在 60%。移动速度乘上 `MovementScale`：普通敌人满减速时是 0.4 倍，Boss 先把减速乘上 50% 控制抗性，满减速时是 0.7 倍。Grunt、Archer、Boss 的追击和 Boss 冲锋都走这个倍率。

测试：`ElementalEffects_StackAndCapFrostSlowWithBossResistance`。

### 9. 数据表优先，硬编码回退

新增 `ItemDatabaseAsset`（菜单 `Game/Item Database`）。`LoadItemDatabaseFromResources` 读 `Resources/ItemDatabase`。资产存在且条目非空时用 `SetItemDatabase`；否则清空外部表，选项回到 `InitializeDefaultItems` 的 39 项。本 worktree 没有这份资源，运行日志是「默认升级库: 39 种」。没有假装仓库里已经有表。

测试：`UpgradeManager_PrefersResourceDatabaseThenFallsBackToDefaults`。

## 全量结果

| 套件 | 结果 | 记录 |
| --- | --- | --- |
| EditMode | 315 通过 / 0 失败 | `Logs/editmode-growth.xml`，2026-12-05 10:19:49Z，1.681 秒，带 `-nographics` |
| PlayMode | 111 项：通过 105，失败 3，跳过 3 | `Logs/playmode-growth.xml`，10:20:18Z–10:22:43Z，144.425 秒，不带 `-nographics` |
| Pester | `tools/validation/*.Tests.ps1` 18 通过 / 0 失败 | 约 5.79 秒 |

十二个成长测试都在这 315 里。PlayMode 跳过的 3 项是既有的 RealBackend Ignored。

## 天赋修正器接入

agy 分支 `liyuefeng/agy-unity-art`（`10cc9b9`）上的 `GetModifiers` / `GetActiveModifiers` 还没合并过来。本分支加了同名签名，避免 `CharacterStats` 再改一次调用点。

| 符号 | 位置 |
| --- | --- |
| `TalentStatType`、`StatModifierValue`、`TalentStatModifiers` | 新文件 `Assets/Scripts/Game/Upgrades/TalentStatModifiers.cs` |
| `GetModifiers`、`GetModifier`、`GetActiveModifiers`、`GetActiveModifier` | `TalentManager`。没有实例时返回零修正，不创建对象 |

节点上的暴击、吸血、冷却、经验仍是百分点数。快照里暴击和吸血换成 0–1 比例，冷却 Flat 封在 0.5，经验倍率是 `1 + 百分点数/100`。攻击和最大生命仍是固定值。

`RecalculateSecondaryStats` 在二级属性之后调用 `ApplyLayeredBonuses`，把背包和这份快照叠上去。升级重算会再走一遍，天赋不会被清掉，也不会加两次。`ApplyToPlayer` 只再加开局等级，然后调用 `ApplyInventoryBonuses`。满血时当前生命会补到新上限。

暴击比例换成暴击值：`Round(CritChanceBonus * CritLevelCoefficient(level))`，再加进 `extraCritValue`。1 级、天赋暴击 +1% 时系数是 500，暴击值 +5，实际暴击率约 +1%。吸血写入 `lifestealPercent`（2 表示 2%）。冷却百分点数与背包相加，仍由 `RunGrowthRules` 封在 60%，同时缩短冲刺冷却和自动武器间隔。经验写入 `expGainMultiplier`，经验水晶按这个倍率结算，不再单独乘一遍背包。移速在 `UpdateMoveSpeed` 里加上 `MoveSpeedBonus`。

测试：`GetActiveModifiers_ReturnsZeroWithoutCreatingTalentManager`，`RecalculateSecondaryStats_KeepsTalentBonusesThroughAnotherRecalc`。EditMode 过滤 `Game.Editor.GrowthLoopFixTests` 为 14/14 通过（2026-12-05 10:38:40Z，`Logs/editmode-talent.xml`）。这次没有重跑全量 PlayMode。

合并 `liyuefeng/agy-unity-art` 时：

- 删掉 `TalentStatModifiers.cs` 和它的 `.meta`。agy 把这三个类型写在 `TalentManager.cs` 里，留着会重复定义。
- `TalentManager.cs` 的四个查询方法以 agy 为准。
- `ApplyToPlayer` 以本分支为准：只加 `StartingLevelBonus`，再 `ApplyInventoryBonuses`。agy 那版在重算之后又写了一次攻击、生命和移速，合进来会再加一遍。
- `CharacterStats`、`ExpCrystal`、`AutoWeaponSpawner` 的调用已经对着这四个方法，不用改。

## 未解决

- PlayMode `ApplicationOfflineStartupTests.AudioInitializeFailure_CleansThroughSharedPartialStatePath` 和 `AudioShutdown_CleansPartiallyInitializedRuntimeState` 仍失败。音频由另一位在做，这次没有改。
- 全量 PlayMode 里 `BattleCombatLoopTests.ParryCancelsActiveEliteComboAndLaterAttacksStillWork` 曾期望血量 120、实际 124。原因是本机 `talent_shield_body` 1 级（最大生命 +15），旧的 `ApplyToPlayer` 只抬上限、不补当前生命，0.8 秒精神回复约 +4。这次开局若当时是满血，会补到带天赋的上限。还没有为这一项重跑全量 PlayMode。
- 冲刺速度加成仍是升级成功时直接加到 `baseDashSpeed`，背包没有对应字段。天赋没有冲刺速度项。
- EditMode 里 `Awake` / `OnEnable` 经常不跑。测试自己补默认库、武器间隔和受击盒。`-nographics` 下视觉测试 `Camera.Render` 会 SIGSEGV，全量 PlayMode 因此带图形。
- 仓库里还没有 `Resources/ItemDatabase`。策划要调表时放上这份资产即可，缺省仍走 39 项硬编码。
