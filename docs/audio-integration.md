# 音频接线清单

BGM 切换和结算界面音效已经接上。挥砍、受击、脚步等仍在 grok 正在改的玩法文件里，合并前不要在那些文件里加调用。Boss BGM 不改 `WaveSpawner`：`AudioManager` 在 `BattleScene` 加载后自己订阅 `OnBossSpawned` / `OnBossRemoved`。

## 这次已接通

| key | 位置 | 行为 |
| --- | --- | --- |
| bgm_menu | `MenuSceneSetup.Start` | 成为 `[MenuScene]` 根对象后调用 `AudioManager.PlayIfReady(BgmCueState.Menu)`。从静音开始是立即播放，已有曲子则等功率淡入淡出 1.25 秒。 |
| bgm_battle | `BattleSceneSetup.Start` 已有的 `PlayBGM("bgm_battle")` | 不改这个文件。`PlayBGM` 现在会把 Boss 计数清零，并在已有曲子时淡入淡出。 |
| bgm_boss | `AudioManager.HandleBossSpawned` | 第一只 Boss 出现时切到 `bgm_boss`。场上还有别的 Boss 时保持 `bgm_boss`。 |
| bgm_battle | `AudioManager.HandleBossRemoved` | 最后一只 Boss 离开且当前场景仍是 `BattleScene` 时切回 `bgm_battle`。场景已经不是战斗场景时只减计数，不切歌。 |
| victory | `GameOverUI.DisplayGameOver` | `victory == true` 时 `PlaySfxIfReady("victory")`。失败不在这里再播 `game_over`。 |
| ui_coin | `GameOverUI.SetSettlementState` | 状态第一次变成 `Saved` 且 `RewardGold > 0` 时播一次。 |

`AudioManager.Initialize` 会读取 `audio_master`、`audio_bgm`、`audio_sfx`。设置界面有主音量、音乐、音效三行，位置和字号按 `docs/art-direction.md` 第 6 节。音量回调走 `SetMasterVolumeIfReady` / `SetBgmVolumeIfReady` / `SetSfxVolumeIfReady`：静态实例被清掉时重新绑回场景里仍在的 `AudioManager`，服务缺失时不打错误日志。

## 已经有调用，不要再加一次

| key | 位置 |
| --- | --- |
| hit | `CombatFeedbackController`，伤害结果为 Damaged |
| parry | `CombatFeedbackController`，结果为 Parried |
| dash | `PlayerStateMachine.RequestDash` |
| death / boss_death | `BattleSceneSetup.HandleEnemyDeath` |
| game_over | `BattleSceneSetup.HandlePlayerDeath`。失败结算由 `BattleRunController.Complete(Defeat)` 触发 `CombatEvents.InvokePlayerDeath()` |
| levelup | `CharacterStats.AddExp`，以及 `WeaponSystem` 的武器升级 |
| exp_pickup | `ExpCrystal` |
| special_skill | `ElementalEffect` |
| ui_click | `InventoryUI`、`PauseMenuUI` |
| ui_confirm | `TalentTreeUI`、`WeaponSystem` |
| ui_cancel | `InventoryUI`、`AchievementUI`、`TalentTreeUI` |

## 合并后再接

这些文件这次不能改。

| key | 文件和方法 | 接法 |
| --- | --- | --- |
| slash | `Game/State/PlayerStateMachine.cs` 的 `BeginAttackTimeline` | `Attack1`、`Attack2`、`Attack3` 进入时间轴时 `PlaySFX("slash")`。 |
| heavy_hit | 同上 | `HeavyAttack` 进入时间轴时 `PlaySFX("heavy_hit")`。 |
| damage_taken | `PlayerStateMachine.ForceHurt` | 没有处于 `Die` 时 `PlaySFX("damage_taken")`。 |
| footstep | `Game/Character/PlayerController.cs` 的 `FixedUpdate` | `CurrentState` 为 `Run` 且 `Abs(moveInput) > 0.1` 时限速播放 `footstep`。音效池的 `loop` 是 false，不要把脚步设成循环。 |
| punch | 目前没有生产调用点 | 以后若加钝器命中帧，在命中帧 `PlaySFX("punch")`。 |
| ambient_wind / ambient_rain | 没有调用点 | 需要单独的循环 `AudioSource`。现有音效池不会循环。 |
| 局内金币袋 | `Game/Dungeon/RewardItem.cs` 的 `GenerateRewards` 没有调用方 | 结算金币已经在 `GameOverUI` 播放。局内拾取要等奖励物真正生成并被捡起后再接 `ui_coin`。 |

`WaveSpawner.Dispose` 会把仍活着的 Boss 再派发一次 `OnBossRemoved`，然后把事件置空。`AudioManager` 在场景仍是 `BattleScene` 时会因此切回战斗 BGM。测试如果在 `Dispose` 之后断言事件列表为空，额外订阅者只要不写入那份列表即可。
