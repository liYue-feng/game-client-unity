# 新手引导设计

统一由师父口述，提示靠近目标控件；战斗不暂停，升级选项自身暂停。每条提示至多出现一次，可由总开关跳过，设置中的重看操作清空存档。

| 流程 | 触发条件 | 完成条件 | 暂停 | 可跳过 | 键盘文案 | 触屏文案 | 位置/目标 | 一次性键 |
|---|---|---|---|---|---|---|---|---|
| 行走 | 一关开战 | 行走 | 否 | 是 | 师父：按住方向键，且行且看 | 师父：按住左屏，且行且看 | 移动控件 MoveControl | tutorial.move |
| 出剑 | 行走完成 | 出剑 | 否 | 是 | 师父：按 J 出剑 | 师父：轻点右屏出剑 | 攻击控件 AttackControl | tutorial.attack |
| 疾行 | 出剑完成 | 疾行 | 否 | 是 | 师父：按 L 闪身 | 师父：横划闪身 | 冲刺控件 DashControl | tutorial.dash |
| 弹反 | 闪身完成 | 弹反 | 否 | 是 | 师父：按 K 格挡弹反 | 师父：长按格挡弹反 | 弹反控件 ParryControl | tutorial.parry |
| 首次升级 | 升级三选一出现 | 选择一项 | 是 | 是 | 师父：择一式精进本领 | 师父：点选一式精进本领 | UpgradeChoice | battle.upgrade |
| 切换流派 | 首次切换流派 | 切换完成 | 否 | 是 | 师父：换流转势，善用真气 | 同左 | StyleSwitch | battle.style |
| 精英 | 首次精英现身 | 击败精英 | 否 | 是 | 师父：精英来袭，寻隙破招 | 同左 | EliteHealth | battle.elite |
| 首领 | 首次首领现身 | 避开重击 | 否 | 是 | 师父：首领蓄力时，及时闪避 | 同左 | BossHealth | battle.boss |
| 低血量 | 生命首次低于四分之一 | 脱离险境 | 否 | 是 | 师父：血气将尽，闪避或弹反 | 同左 | PlayerHealth | battle.lowhp |
| 主菜单 | 首次进入 | 点击开始战斗 | 否 | 是 | 师父：由此启程，点击开始战斗 | 师父：由此启程，轻点开始战斗 | StartBattle | menu.first |
| 天赋点 | 首次获得天赋点 | 打开天赋树 | 否 | 是 | 师父：得一点天赋，前往天赋树 | 同左 | TalentButton | meta.talentpoint |
| 天赋树 | 首次打开天赋树 | 点亮一项 | 否 | 是 | 师父：择一枝天赋，点亮修习 | 同左 | TalentNode | meta.talenttree |
| 新流派 | 首次解锁流派 | 打开流派界面 | 否 | 是 | 师父：新流派已得，前往流派一观 | 同左 | StyleButton | meta.style |
| 成就 | 首次达成成就 | 查看成就 | 否 | 是 | 师父：功成一事，前往成就查看 | 同左 | AchievementButton | meta.achievement |
| 首章通关 | 第一章通关 | 查看解锁内容 | 否 | 是 | 师父：二章与无尽之境已开启 | 同左 | ChapterUnlocks | meta.chapter1 |

文案均短于二十个汉字；“同左”沿用前一栏全文。

## 接线清单

- `NotifyLevelStarted(level)`：`BattleSceneSetup` 场景初始化时传入当前关卡；首关启动四步操作引导。
- `NotifyTutorialStepCompleted(step)`：`TutorialPresenter.Update` 在 `TutorialSequence.StepCompleted` 后传入完成步数，并把整数进度写入 `IOnboardingStore`。
- `NotifyLevelUpChoiceShown()`：`UpgradeManager.OnPlayerLevelUp` 展示选项后调用，提示指向 `LevelUpUI`。
- `NotifyStyleSwitched()`：切换流派成功处调用，指向流派切换按钮。
- `NotifyEliteSpawned()`、`NotifyBossSpawned()`：`WaveSpawner` 对应生成事件调用。
- `NotifyLowHp()`：玩家生命值变化处首次低于四分之一调用。
- `NotifyMenuOpened("MainMenu")`：`MainMenuUI` 首次展示调用；`NotifyMenuOpened("TalentTree")` 在天赋界面打开时调用。
- `NotifyTalentPointGained()`、`NotifyStyleUnlocked()`、`NotifyAchievementCompleted()`：`BattleRunController` 奖励结算、流派解锁和成就完成处调用。
- `NotifyChapterCleared()`：第一章结算完成处调用；无尽模式接入点仅保留通知。
- `CurrentHint.TargetControl` 对应建议 GameObject 名：`MoveControl`、`AttackControl`、`DashControl`、`ParryControl`、`UpgradeChoice`、`StyleSwitch`、`EliteHealth`、`BossHealth`、`PlayerHealth`、`StartBattle`、`TalentButton`、`TalentNode`、`StyleButton`、`AchievementButton`、`ChapterUnlocks`。
- Presenter 需要单一纸条提示、目标控件指向圈、纸条左侧师父头像占位；升级提示跟随升级选项，其余提示不遮挡战斗中心。
