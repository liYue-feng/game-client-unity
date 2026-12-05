# 天赋适配、测试隔离与流派接入

本轮在 `1aadb56` 之上完成三件事：天赋修正改走适配层、每条测试隔离本机 PlayerPrefs、五个流派在战斗里真正挂上并结算。没有改生存数值、停火距离 `0.72`、`WaveSpawner`、手势输入、`Assets/Scripts/UI/Menu/`、音频和 `Assets/Resources/VFX/`。

## 验证

- EditMode：`Logs/editmode-full.xml`，2026-12-05 11:24:48Z，323/323 通过，1.27 秒。其中 `Game.Editor.StyleSystemTests` 6/6。
- PlayMode（带图形，没有 `-nographics`）：`Logs/playmode-full.xml`，11:30:13Z–11:32:35Z，共 112。通过 107，失败 2，跳过 3。失败仍是交给另一位的 `AudioInitializeFailure_CleansThroughSharedPartialStatePath` 和 `AudioShutdown_CleansPartiallyInitializedRuntimeState`。跳过的是 3 条 `RealBackendOnlineFlowTests`。原先弹反期望 120、实际 124 的用例这次通过。
- Pester：`tools/validation/*.Tests.ps1`，18/18，约 5.93 秒。
- 十波自动游玩 `TenWaveAutoPlayClearsTheRunWithoutStallOrErrors`：胜利，波次 10，等级 8，升级 7 次，错误数 0，血量 420/420。报告行 `流派回合: 已切到毒并放出毒雾`。
- 截图 960×540：`docs/style-screenshots/style-indicator.png`、`docs/style-screenshots/style-special.png`。用例 `Game.Tests.PlayMode.StyleHudEvidenceTests.StyleSealAndPoisonCloud_Write960x540Frames`。

## 天赋适配

`CharacterStats` 不再直接调用 `TalentManager`。三处重算（攻击/生命/暴击/吸血/经验、冷却、移速）都走 `TalentModifierAccess`。

- `ITalentModifierSource` 只有 `GetActiveModifiers()` 和 `GetActiveModifier(TalentStatType)`。
- 默认 `ReflectiveTalentModifierSource` 反射 `TalentManager` 的同名静态方法。没有实例时这些方法返回零，不创建 GameObject。反射失败同样返回零。
- 测试可把 `TalentModifierAccess.Source` 设成 `ZeroTalentModifierSource.Instance`。
- 用例：`TalentModifierAccess_CanForceZeroThenReadTalentManager`。

单位和 `1aadb56` 相同：攻击、生命、移速是点数；经验、暴击、吸血、冷却节点字段是百分点数。暴击额外值经 `DamageCalculator.CritLevelCoefficient`。`ApplyToPlayer` 只加开局等级，再交给 `ApplyInventoryBonuses`，不把攻击/生命/移速再加一遍。

和 `liyuefeng/agy-unity-art` 合并时：

1. 保留 `TalentModifierAccess`，让它反射 agy 的静态方法，或在运行时给 `Source` 赋值。
2. agy 把 `TalentStatModifiers`、`StatModifierValue`、`TalentStatType` 写在 `TalentManager.cs` 里。合入后删除本分支的 `Assets/Scripts/Game/Upgrades/TalentStatModifiers.cs`（guid `d4e5f64789a0b1c2d3e4f5061728394a`）。
3. 删除和 agy 重复的 `GetModifiers`、`GetModifier`、`GetActiveModifiers`、`GetActiveModifier`。agy 的 `GetActiveModifiers` 看的是 `_instance`，不是会创建对象的 `Instance`。
4. 不要整文件覆盖 `TalentManager`。agy 的 `ApplyToPlayer` 会在重算之后再写攻击、生命、移速，和这里的重算叠成两次。保留本分支只加开局等级的 `ApplyToPlayer`。

## PlayerPrefs 隔离

这台机器的 `talent_shield_body` 曾让弹反用例的生命从 120 变成 124。编辑器把键存在 `HKCU\Software\Unity\UnityEditor\DefaultCompany\JianGame`，名字是 `逻辑键_h` 加无符号哈希（`hash = 5381; hash = hash * 33 ^ char`）。

`Assets/Editor`、`Assets/Tests/EditMode`、`Assets/Tests/PlayMode` 各有一份 `PlayerPrefsIsolation`。程序集特性在每条测试前备份注册表、`PlayerPrefs.DeleteAll`，并清掉 `[TalentManager]` 和 `[AchievementManager]`，测试后按逻辑键写回。PlayMode 程序集在 .NET Standard 下不能直接写 `RegistryKey`，所以那一份用反射。

用例：`SavedTalentPrefs_DoNotChangeBattleBaselineInsideIsolation`。先写入 `talent_shield_body = 1`，确认最大生命 +15；再套一层隔离，基线攻击和生命回到 `PrimaryAttributeConverter`；弹出后 +15 还在。

## 五个流派

开局用 `StyleManager.PrepareForBattle`。它会装上行为数据，不发 `OnStyleChanged`，也不进 0.3 秒冷却。因此默认刃不会再因为“已经是刃”而让 `CurrentStyleData` 保持空。`BattleSceneSetup.BindBattleStyle` 在天赋之后调用它。在线且已登录时，起始流派优先用存档 `LastStyleId`，否则用本机 `style_last_id`，锁定或非法则回刃。

| 流派 | 命中 | 弹反 | 特殊技能 |
| --- | --- | --- | --- |
| 刃 | +10 怒气 | +15 怒气 | 刃风：2 秒，半径 1.5，每 0.2 秒 15 伤 |
| 印 | 不加资源 | 上一枚印（最多 5），+1 印记 | 引爆印记，每枚 25 伤，半径 1.5 + 枚数×0.5 |
| 毒 | +5 毒液，叠毒素（满 5 层，2 秒；3 层起每 0.5 秒按层数×2 跳伤） | +8 毒液 | 毒雾 5 秒，半径 2，每 0.5 秒 5 伤，对象名 `PoisonCloud` |
| 血 | 命中不加。玩家受击且扣血 +10 鲜血。生命低于 50% 伤害 ×1.2，低于 30% ×1.5 | +8 鲜血 | 血祭：扣当前生命 20%，3 秒伤害 ×3，再按扣血量回鲜血 |
| 剑 | 命中不加 | +15 专注 | 剑气，速度 12，伤害 20，存活 2 秒 |

毒雾和刃风、印爆、毒素跳伤标记为 `CombatFeedbackSourceKind.Style`，不会再触发命中钩子。血的低血量倍率只在当前流派是血时生效；血祭 buff 挂在玩家身上时，`Hitbox` 和 `AutoWeapon` 都会乘上。坠落扣血不走 `Hurtbox`，不会加鲜血。剑气颜色仍是 `Color(0.2, 0.3, 0.55)`，这次没改。

资源上限：怒气/毒液/鲜血/专注 100，印记 5。

### 接入点

- 命中：`CombatHitResolver` 在造成伤害、来源不是流派、来源是玩家、目标是敌人时调用 `NotifyAttackHit`。
- 弹反：`PlayerStateMachine.OnParrySuccess` 调用 `NotifyParrySuccess`。
- 键盘：`InputMediator` 在非脚本分支、Esc/Tab 之后读 `U`（特殊技能）和 `1`–`5`（切流派）。手势那段注释没动。脚本输入增加 `StyleSpecial` 和 `StyleSwitch`，自动游玩不会读到键盘。
- `StyleSwitchController` 改到 `LateUpdate`，只消费 `InputMediator`。受击、死亡、冲刺时不切、不放技能。冷却 0.3 秒。
- HUD：`StyleIndicator.CreateSealBar` 画宣纸底和五枚印章，当前朱砂，未解锁淡墨。工程里没有思源宋体，字用 `LegacyRuntime.ttf`。
- 解锁：刃默认解锁。离线花 100 金币，键是 `style_offline_gold` 和 `style_unlocked_ids`。在线且已登录只发 `UnlockStyle`，等服务器存档，本地不先算解锁。结算界面打开 `StyleUnlockBoard`，不进主菜单。
- 结算：`CombatResultData.styleId`，0 当刃。`BattleSettlementService` 用这个值。成功切换时 `StyleUnlockStore.Remember` 写本机，并在在线存档上写 `LastStyleId`。
- 切换次数：本局用过的不同流派数，含开局那一个。`BattleSceneSetup` 听 `OnStyleChanged`。这是成就 `style_3`（兼收并蓄，3）和 `style_5`（万法归一，5）要的数，不是连点次数。

用例：`SwitchStyle_InitializesDataAndRejectsLockedOrCoolingStyles`、`PoisonHitAndSpecial_CreateDotAndCloud`、`BloodHurtAndLowHp_GrantResourceAndScaleDamage`、`SettlementRequest_UsesRealStyleId`。

## 还没接上的线

- 手机切流派：没有。PC 是 `InputMediator.StyleSwitchDigit`（`Alpha1` 到 `Alpha5`），由 `StyleSwitchController.LateUpdate` 调用 `SwitchStyle`。
- 手机特殊技能按钮：没有。PC 是 `KeyCode.U` → `StyleSpecialPressed` → `TryUseSpecial`。
- 成就事件：不要再加一个。订阅已有的 `StyleManager.OnStyleChanged`。本局计数在 `CombatResultData.styleSwitchCount`。agy 的 `OnlineProgressSyncBridge` 已经订这个事件。
- 字体：正式水墨页仍用未来的 `CombatUiFontProvider` 和 `Fonts/ZhetianUIFont`。本轮印章和结算解锁条新增 2 个 `LegacyRuntime.ttf` 调用，`docs/combat-resource-gap-report.md` 的计数从 29/17 改为 31/19。

## 美术

`docs/art-direction.md` 已从指定草稿原样拷入。印章用现有水墨色板。毒雾改为 `ShuiMoPalette.JadeGreen`，透明度 0.45。
