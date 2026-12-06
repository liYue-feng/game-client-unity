# 《剑》新手引导

## 玩家流程

主菜单引向“开始战斗”，进入选关后由玩家选择关卡。初阵四步只在全局关卡一（第一章第一关）出现，按移动、出剑、闪身、弹反的顺序推进。升级、换流派、精英、墨兽和低血提醒由实战事件触发，玩家提前遇到时也能看到。首次胜利结算后返回主菜单，引导玩家打开天赋树并成功点亮一个节点。流派解锁、成就、第二章和无尽入口分别按实际进度提示。

| 步骤 | 触发条件 | 完成条件 | 暂停 | 跳过 | 键盘文案 | 触屏文案 | 显示位置与目标 | 一次性键 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 启程 `MainMenu` | 首次打开主菜单且开始按钮可用 | 点击开始战斗打开选关，或从选关确认出战 | 否 | 可，全局 | 且从开始战斗处启程。 | 点开始战斗，且随我来。 | 主菜单主按钮旁，`BtnStart` | `menu.first` |
| 移动 `Move` | 第一关开战，旧档及新档均未完成移动 | 水平移动输入幅度大于零点一，累计零点六秒 | 否 | 可，全局 | 按左右方向键，且向前行。 | 拖动左侧墨点，且向前行。 | 左上纸条，键盘 `OnboardingKeycaps`，触屏 `JoystickOrigin` | `tutorial.move` |
| 出剑 `Attack` | 第一关中移动结束或从该步恢复 | 收到轻攻击输入 | 否 | 可，全局 | 按出剑键，斩落小墨团。 | 轻点右半屏，斩落小墨团。 | 左上纸条，键盘 `OnboardingKeycaps`，触屏 `轻点出剑` | `tutorial.attack` |
| 闪身 `Dash` | 第一关中出剑结束或从该步恢复 | 收到冲刺输入 | 否 | 可，全局 | 按闪身键，避其锋芒。 | 右半屏横划，避其锋芒。 | 左上纸条，键盘 `OnboardingKeycaps`，触屏 `横划闪身` | `tutorial.dash` |
| 弹反 `Parry` | 第一关中闪身结束或从该步恢复 | 收到弹反输入 | 否 | 可，全局 | 按弹反键，借力回锋。 | 右半屏长按，借力回锋。 | 左上纸条，键盘 `OnboardingKeycaps`，触屏 `长按弹反` | `tutorial.parry` |
| 升级三选一 `FirstUpgrade` | 第一份有效三选一已打开，可见且可选 | 成功应用其中一项 | 弹窗自身暂停 | 可，全局 | 三式择一，精进剑术。 | 点选一式，精进剑术。 | 弹窗标题与卡片之间，`OptionContainer` | `battle.upgrade` |
| 换流派与蓄力 `FirstStyleSwitch` | 战斗中玩家首次成功切换到另一个已解锁流派 | 纸条累计可见三秒 | 否 | 可，全局 | 流派已换，蓄足再按绝招键。 | 流派已换，蓄足再点绝招。 | 流派印章旁，`StyleSealBar`，辅指专属资源及 `BtnSkillSwirl` | `battle.style` |
| 精英现身 `FirstElite` | 首只精英生成并进入活跃列表 | 精英提示累计可见三秒 | 否 | 可，全局 | 强敌蓄势，按闪身键避锋。 | 强敌蓄势，横划避其锋芒。 | 左上纸条，`OnboardingEliteMarker` 跟随精英 | `battle.elite` |
| 墨兽登场 `FirstBoss` | 首只墨兽生成，血条已绑定 | 墨兽提示累计可见三秒 | 否 | 可，全局 | 墨兽半血招更急，见红按闪身键。 | 墨兽半血招更急，见红横划。 | 墨兽血条旁，`BossHPBar` | `battle.boss` |
| 濒危 `LowHealth` | 活着且生命值跌至上限四分之一以下 | 提醒累计可见三秒 | 否 | 可，全局 | 血气将尽，按闪身或弹反键。 | 血气将尽，横划闪身或长按弹反。 | 玩家血条旁，`HPBar` | `battle.lowhp` |
| 首获天赋点 `FirstTalentPoint` | 已有确认的战斗胜利，且当前有可用天赋点；在主菜单显示 | 天赋树打开并完成构建 | 否 | 可，全局 | 善用天赋点，且入天赋树。 | 手有天赋点，点开天赋树。 | 主菜单天赋按钮旁，`BtnTalent` | `meta.talentpoint` |
| 点亮天赋 `TalentTree` | 已满足到访条件，天赋树打开且有可升级节点 | 实际点亮或提升一个节点 | 否 | 可，全局 | 择一门天赋，点亮修习。 | 点一门天赋，再点修习。 | 节点详情边缘，可修节点 `TalentNode_{id}`，选中后指向 `BtnLearnTalent` | `meta.talenttree` |
| 解封流派 `StyleUnlocked` | 确认新增一个非初始流派；主菜单可引路，流派卷轴可直接展示 | 流派页内提示累计可见三秒 | 否 | 可，全局 | 新流派已解封，且观其式。 | 点看新解封的流派。 | 菜单 `BtnStyles`，页内新解封的 `StyleCard_{styleID}` | `meta.style` |
| 初成一功 `Achievement` | 成就从未达成变为达成；在主菜单显示 | 成就页构建并打开 | 否 | 可，全局 | 初成一功，且入成就册。 | 初成一功，点开成就册。 | 主菜单成就按钮旁，`BtnAchievement` | `meta.achievement` |
| 首章通关 `ChapterCleared` | 第一章胜利已确认，第二章第一关实际可进 | 第二章地图内提示累计可见三秒 | 否 | 可，全局 | 第二章已开，且赴新途。 | 第二章已开，点看新图。 | 菜单 `BtnStageSelect`，第一章 `BtnNextChapter`，第二章 `ChapterTitleScroll` | `meta.chapter1` |
| 无尽入口 `EndlessUnlocked` | 第一章已破且无尽入口实际开放，待无尽分支通知 | 无尽入口页面打开 | 否 | 可，全局 | 无尽之境已开，且去一试。 | 无尽之境已开，点此一试。 | 无尽入口旁，预留 `BtnEndless` | `meta.endless` |

正文统一来自 `OnboardingCatalog`，每条含标点也在二十字以内。“师父”是纸条上的独立署名。键盘用纸条旁的键帽展示实际按键，移动默认左右方向键或 A、D，出剑 J，闪身 L，弹反 K，流派按数字一至五，绝招 U。触屏使用现有左侧墨点、右侧手势与印章按钮。“胜利”奖励引导在有效结果确认后启用。默认赠送五点，失败结算也可能给点，因此文案只说当前有点可用。

首次切换后展示当前流派的专属资源名称与数值，名称取 `StyleDatabase`。五派分别使用怒气、印记、毒液、鲜血、专注，获取与消耗由各派行为决定。始终以实际的绝招可用状态呈现按键和按钮亮暗。墨兽到半血会缩短出招前摇并新增范围招式，远离红色预警范围能应对两阶段。墨兽提示使用其自身机制，后续章节的钟魂用自己的教学入口。

## 排队、退出和存档

- 一次只显示一条纸条。优先级依次为三选一、濒危、墨兽、精英、换流派、初阵四步。同级按触发先后；新的高优先级提示可抢占，原提示保留原排位及已读时间。菜单按启程、天赋、二章、无尽、解封、成就排序，主菜单、选关、流派、天赋各自按实际前台页面显示。
- 三选一打开期间仅允许三选一提示覆盖弹窗，包括后续升级仍要压住战斗纸条。暂停、设置、背包和结算分别按遮挡状态隐藏纸条。初阵沿用 `TutorialSequence`：完成时立即存档，停留零点八秒显示“已成”，只有该步可见且允许玩家输入时才累计训练时间。抢占期间不把输入套用到被遮挡的步骤。
- 三秒是当前纸条实际处于可见状态的累计时间。精英、墨兽离场或血量恢复到四分之一及以上时撤下未完成提醒，玩家阵亡或离开战斗时清空本局战斗队列；这些中断不写完成键，后续再遇到仍可触发。跨场景保留待展示的局外提示，可从真实进度恢复未完成的局外提示。
- 每步完成后写一次性键。全局“跳过引导”写 `onboarding.skipped`，清空当前和排队提示，跨场景与重启持续有效。设置“重看引导”清除引导键与旧 `jian.tutorial.step`。关闭设置返回当前页面后重建可用的局外提示，下次进入第一关重新从移动开始。玩家仍可照常使用所有界面和战斗动作。
- 旧档步数表示已完成的初阵前缀，零至四分别表示未完成、已移动、已出剑、已闪身、全成。真人进入第一关时迁移到一次性键。存档放在本机 `PlayerPrefs` 的 `jian.onboarding.` 命名空间内。
- 自动游玩和注入输入期间隐藏引导、停止计时、禁止写引导键与旧档。接线方须在处理同步回调及结算时检查脚本输入来源，离场前保留本局脚本执行标记供异步回调检查。真人恢复时重新取当前场景和血量，按已有进度续教。

## 接线清单

### 生命周期与存档

- 由一个跨主菜单和战斗场景的宿主持有 `OnboardingDirector`。创建时传 `new PlayerPrefsOnboardingStore()` 和 `legacyTutorialStep: LevelProgressStore.SavedTutorialStep`。每个 Presenter 订阅 `HintChanged` 并在挂载时主动读取 `CurrentHint`，销毁时解除订阅。前台页、选中章节和目标控件变化时也需主动重绑指向圈，同一条纸条跨页时可能没有 `HintChanged`。
- `BattleSceneSetup.Start` 完成 `CreateHUD`、`CreateBattlePresentation` 和战斗监听后，`StartBattleWaves` 前调用 `NotifyLevelStarted(_waveSpawner.ActiveDungeonLevel)`。在 `BattleRunController.Complete` 接受结果后、分发奖励前及 `BattleRunController.Dispose` 离场兜底调用 `NotifyLevelEnded()`。
- `InputMediator.ScriptedInputSupplier` 非空时调用 `SetAutomated(true)`，在事件转接、逐帧观察及结算入口先同步。已知是自动游玩的启动，由调用方在首个 `NotifyLevelStarted` 前设置自动模式，因为 `BattleAutoPlayer.Start` 和 `Chapter2AutoBattleDriver.Begin` 可能在场景初始化后才安装输入供应器。脚本切回真人时也要重查当前升级弹窗和活跃敌人。留存本局脚本标记供 `HandleSettlementCompleted` 使用。自动状态解除后再转发真人事件。播放器传真人帧数据，由 Director 持有 `TutorialSequence`。
- 扩展 `TutorialPresenter.Update` 或复用其纸条容器，使用 `ObserveTutorialInput(_input.MoveInput, _input.AttackPressed, _input.DashPressed, _input.ParryPressed, Time.deltaTime)`。仅在可操作帧送输入。用 `IsTutorialLingering` 更新同一纸条的“已成”状态，纸条切换交给 `HintChanged`。升级及局外页面的淡入淡出使用非缩放时间；仅纸条实际呈现后调用 `TickVisibleHint(Time.unscaledDeltaTime)`。原 Presenter 中创建第二份 `TutorialSequence`、调用旧文案和写 `SavedTutorialStep` 的路径在替换 Presenter 时一并移除。
- `BattleSceneSetup.TogglePause`、`ToggleInventory`、`HandleResume` 和设置页开合，根据遮挡调用 `SetPresentationSuspended(bool)`。合并多个遮挡源，最后一层关闭才恢复。设置的 `BtnResetTutorial` 改为“重看引导”，调用 `ResetAll()`，并在设置和纸条边缘接“跳过引导”调用 `SkipAll()`。旧进度由适配器清零。
- 恢复局外提示时从真实进度重发满足条件的通知。真人首次安装或设置重看均可触发，同一进程内重复通知会去重。天赋读已确认胜利与当前可用点，流派读已解锁集合中是否有非默认流派，成就读已完成记录，第二章读 `LevelAccess.HighestCleared() >= 5`。在 `MainMenuUI.Start` 初次构建后、在线进度同步完成后及关闭设置返回时刷新。若同步时天赋树已在前台，用最新的可修状态再发天赋树打开事件。在线以服务端生效状态为准。无尽恢复由该分支提供入口就绪状态。

### 事件来源与完成回调

| Director 入口 | 接线点 |
| --- | --- |
| `NotifyLevelUpChoiceShown()` | `LevelUpUI.Present` 在 `RequestLevelUpPause` 和 `RefreshOptions` 之后，存在可选项时调用。排队等待的 `Show` 调用尚无可见卡片。 |
| `NotifyLevelUpChoiceSelected()`、`NotifyLevelUpChoiceClosed()` | `LevelUpUI.OnOptionSelected` 应用升级后通知选中，`LevelUpUI.Close` 关闭本轮时通知关闭，下一批 `Present` 可紧接着再发。失去面板但未应用升级时只发关闭。 |
| `NotifyStyleSwitched()` | `StyleSwitchController.LateUpdate` 中，`StyleManager.SwitchStyle` 返回成功后通知。HUD 和键盘都走此处，初始化 `PrepareForBattle` 与菜单准备流派不会触发。 |
| `NotifyEliteSpawned()`、`NotifyEliteRemoved()` | `WaveSpawner.SpawnEnemyAt` 在加入 `_aliveEnemies` 后记录活跃 `Elite`。`HandleEnemyDeath` 移除后更新集合，最后一只离场时通知撤下。局内有多只时保留仍活跃的目标。 |
| `NotifyBossSpawned()`、`NotifyBossRemoved()` | 在 `BattleHUD.HandleBossSpawned` 绑定墨兽血条后、`HandleBossRemoved` 解除绑定后通知。钟魂使用独立分支。 |
| `NotifyLowHp()`、`NotifyHealthRecovered()` | `BattleSceneSetup.SetupEffectListeners` 绑定玩家 `CharacterStats.OnHpChanged`，跟踪 `current > 0 && current * 4L < max` 的进出。初始化和脚本切回真人时检查当前值，`UnsubscribeSceneListeners` 解绑。 |
| `NotifyMenuOpened(OnboardingCatalog.MainMenuScreen)`、`NotifyStartBattleSelected()` | `MainMenuUI.Start` 构建按钮后发打开。在 `MainMenuUI.StartGame` 调用 `OpenStageSelect` 前发启程确认，`StageSelectUI.HandleEnterStage` 验证关卡可进入后也发确认。子页关闭后恢复真实的前台页。 |
| `NotifyTalentPointGained()` | `BattleRunController.HandleSettlementCompleted` 确认 `Saved` 且本局胜利后调用，要求当前 `TalentManager.AvailablePoints > 0`。奖励本身仍由 `BattleRunController.Complete` 调用 `AddBattleTalentPoints` 和成就系统结算。 |
| `NotifyMenuOpened(OnboardingCatalog.TalentTreeScreen)`、`NotifyTalentSpent()` | `TalentTreeUI.Show` 完成构建后发打开，传 `canSpendTalent` 为是否有可修且买得起的节点；`TalentTreeUI.HandleLearnSelectedTalent` 在 `TryUpgradeTalent` 成功的分支通知点亮。 |
| `NotifyStyleUnlocked()`、`NotifyMenuOpened(OnboardingCatalog.StylesScreen)` | 离线在 `StyleUnlockStore.TryUnlock` 保存成功后；在线监听 `CombatManager.OnStyleUnlocked` 的成功响应并调用 `OnlineSessionHost.ReloadArchive()`，在 `OnlineProgressSyncBridge.HandleArchiveReloaded` 应用进度后比较新增的已解封流派。跟踪新增流派编号，`StyleScrollUI.Show` 构建并刷新后发打开，已在该页时直接更新目标卡片。 |
| `NotifyAchievementCompleted()`、`NotifyMenuOpened(OnboardingCatalog.AchievementsScreen)` | 监听 `AchievementManager.OnCompleted` 的首次实际达成，`AchievementUI.Show` 在构建并刷新后发打开。 |
| `NotifyChapterCleared(1)` | `BattleRunController.HandleSettlementCompleted` 确认首章末关胜利已保存后调用，前置条件为真实二章入口已解锁。全局关卡五是首章末关，全局关卡六为第二章首关。 |
| `NotifyMenuOpened(OnboardingCatalog.StageSelectScreen)`、`NotifyChapterViewed(chapter)` | `StageSelectUI.Show` 在初始化地图之前更新页面上下文，地图渲染完成后再允许计时。`StageSelectUI.SelectChapter` 刷新节点和关卡详情后，传实际选中的章号。 |
| `NotifyEndlessUnlocked()`、`NotifyMenuOpened(OnboardingCatalog.EndlessScreen)` | 无尽分支保留接点，实际解锁并显示入口时通知，进入无尽入口页后发打开。未接线时继续只提示第二章。 |
| `NotifyMenuOpened(OnboardingCatalog.OtherScreen)` | 新开与引导无关的顶层局外页面时发出，关闭后恢复其下真实页面。若从天赋页进入流派页，关闭后恢复天赋页。 |

### 控件查找与纸条

| `CurrentHint.TargetControl` | GameObject 与定位规则 |
| --- | --- |
| `MoveControl` | 触屏 `InkTouchControls` 的 `JoystickOrigin`；键盘在纸条旁创建 `OnboardingKeycaps`，切换到方向键行。 |
| `AttackControl`、`DashControl`、`ParryControl` | 键盘共用 `OnboardingKeycaps`；触屏分别指 `GestureHints` 的 `轻点出剑`、`横划闪身`、`长按弹反` 子物体。 |
| `UpgradeChoice` | `LevelUpPanel/OptionContainer`，提示指整个卡组，实际卡片是 `Option_0` 等。 |
| `StyleSwitch` | `StyleSealBar`，高亮当前印章；专属资源可沿用 `StyleIndicator.Caption` 的位置信息；现有 `Caption` 在资源为零时隐藏，引导期间在纸条旁补显资源名称与数值。绝招按键指 `BtnSkillSwirl`。 |
| `EliteHealth` | 无固定精英血条。新增 `OnboardingEliteMarker`，每帧把活跃精英的世界坐标投影到画布，离屏时回落到纸条。 |
| `BossHealth`、`PlayerHealth` | `BossHPBar`、`HPBar`，圈在血条边缘并避开数值。 |
| `StartBattle`、`TalentButton`、`AchievementButton` | 主菜单 `BtnStart`、`BtnTalent`、`BtnAchievement`。 |
| `TalentNode` | 可学的 `TalentNode_{id}`；选了可学节点后指向 `BtnLearnTalent`。用 `CanUnlock` 与 `AvailablePoints >= node.costPerLevel` 筛实际可学节点。 |
| `StyleButton` | 主菜单 `BtnStyles`；流派页按实际流派编号找 `StyleCard_{styleID}`。 |
| `ChapterUnlocks` | 主菜单 `BtnStageSelect`；选关按当前章选择 `BtnNextChapter` 或 `ChapterTitleScroll`。 |
| `EndlessEntry` | 无尽接力约定 `BtnEndless`，由入口分支提供。 |

战斗沿用左上宣纸细条，位置让开头像、血条和波次卷轴。升级提示附在暂停弹窗，局外提示贴目标外缘。师父头像占纸条左侧，右侧放思源宋体对白和独立键帽；头像缺图时预留同尺寸留白。指向圈采用淡墨断笔，上层装饰关闭射线接收，仅“跳过引导”可点击。目标消失或位于屏幕外时回到同一纸条，避免盖住操作区。布局跟随安全区和横竖屏变动，间距按八像素网格，淡入淡出一百五十至二百五十毫秒。用九百六十乘五百四十截图核对初阵键盘与触屏、升级、天赋和二章入口。

交接前以 C# 9 编译了纯逻辑，并在 Unity 之外使用项目相同版本的 NUnit 运行二十个用例。Unity 编辑器编译、场景行为、真实 `PlayerPrefs` 读写、控件绑定、无尽入口与截图留给 Unity 接线验收。
