# 短关卡、选关、手机操作与第 1 关指引

分支：`liyuefeng/devin-levels-input`。只在这个 worktree 里提交，没有 push，没有合并到 master。

## 关卡数据

选 JSON，不选 ScriptableObject。表是文本，diff 可读；EditMode 能直接解析；以后换 CDN 不必做 Unity 资源。文件是 `Assets/Resources/Levels/campaign.json`，由 `LevelCatalog` 读入。缺省或非正的倍率按 1。`WaveSpawner.ApplyLevel` 按关卡替换波次、数量、侧别、节奏和缩放。场景主题只进数据，不改战斗相机颜色。

全局关卡号就是上报的 `dungeon_level`。这一版只有第 1 章 5 关。

| 关 | 名称 | 主题 | 生命 / 伤害 / 速度 | 内容 | 敌人数 |
| --- | --- | --- | --- | --- | --- |
| 1 | 林间初阵 | ink_forest | 1.0 / 0.75 / 0.9 | 3 波小怪 + 1 精英 | 25 |
| 2 | 竹径伏弓 | ink_forest | 1.1 / 0.85 / 0.95 | 3 波小怪 + 精英（生命 1.15） | 30 |
| 3 | 寒潭夜雨 | ink_forest | 1.25 / 0.95 / 1.0 | 3 波小怪 + 精英（生命 1.3） | 35 |
| 4 | 断崖风急 | ink_forest | 1.4 / 1.05 / 1.05 | 3 波小怪 + 精英（生命 1.5） | 41 |
| 5 | 墨渊对决 | ink_forest_dusk | 1.45 / 1.1 / 1.05 | 2 波小怪（第 2 波含精英）+ Boss（生命 1.6） | 31 |

波间 4 秒。第 1 组 `delayBefore` 为 0，开场就出怪。成长写在每关的 `hpGrowth` / `damageGrowth`（第 1 到 4 关生命 1.06、伤害 1.04；第 5 关 1.05 / 1.03）。属性先乘关卡倍率，再按波次成长。

服务器击杀上限按 `internal/combat/config.go` 和 `validator.go`：房间数 `min(20, 8+level*2)`，密度先收成 float32 再乘 3，向零截断。第 1 到 5 关是 30、41、54、69、86。第 10 关是 140，不是十进制的 141。五关敌人数都在上限内。分数上限是每关 10000 乘关卡号，客户端按击杀数 × 100 上报。

## 自动通关

`BattleAutoPlayRegressionTests.ChapterOneAutoPlayClearsLevelsOneThroughFive` 在 2026-12-05 的全量 PlayMode 里依次打完第 1 章。每关都是第一次通过：

| 关 | 用时 | 结束血量 | 失败次数 |
| --- | --- | --- | --- |
| 1 | 33.2 秒 | 170/170 | 0 |
| 2 | 36.5 秒 | 170/170 | 0 |
| 3 | 38.1 秒 | 195/195 | 0 |
| 4 | 39.4 秒 | 195/195 | 0 |
| 5 | 39.4 秒 | 195/195 | 0 |

脚本玩家比普通玩家强，所以第 5 关也是一次过。给普通玩家“大约打两三次”的手感没有另测。升级随机，换一次跑结束血量会变，这一次五关都没有阵亡。

## 进度和后端

在线时选关只读 `OnlineSessionHost.Progress.HighestClearedDungeon`，胜利不写本地进度，由服务器在胜利且关卡号更高时推进。离线进度在 `PlayerPrefs` 键 `jian.offline.highest_cleared`，只有胜利才增加。第 n 关在第 n-1 关通关后解锁。

结算请求的 `DungeonLevel` 来自本场 `WaveSpawner.ActiveDungeonLevel`，经 `LevelProgressRules.ReportedDungeonLevel` 限制在 1 到 100。不再写死为 1。`BattleSceneSetup` 把这个关卡号放进 `CombatResultData`。

## 操作

左半屏墨点摇杆移动，右半屏轻点攻击、上划重击、横划冲刺、长按弹反。键盘 J/K/L/I 和 WASD 仍可用。键盘有输入时盖过摇杆。编辑器鼠标点击不当成攻击。旧的 `GestureInput` 没有挂上，语义也不接入。

第 1 关且教学步数未完成、又没有脚本输入时，左上角依次提示移动、攻击、冲刺、弹反。手机和键盘文案不同。完成后不再出现。设置里的“重看初阵指引”把步数清零。自动游玩注入脚本输入时不显示、不写教学进度。

## 测试

- EditMode：343 通过，0 失败，0 跳过。开始于 2026-12-05 11:10:31Z，耗时 1.98 秒。结果在 `Logs/editmode-final2.xml`（不入库）。
- PlayMode（带图形，无 `-nographics`）：112 项，通过 107，失败 2，跳过 3。开始于 2026-12-05 11:04:24Z，结束于 11:08:54Z，耗时 270.2 秒。结果在 `Logs/playmode-final.xml`。
- 两处失败都是原有的 `ApplicationOfflineStartupTests` 音频 `MissingReferenceException`，这次没有改音频。
- 跳过的 3 项是 `RealBackendOnlineFlowTests`，仍要显式打开才连真后端。
- Pester 3.4.0，`tools/validation/*.Tests.ps1`：18 通过，0 失败，约 6.7 秒。新的思源宋体回退使 `LegacyRuntime.ttf` 调用从 29 处 / 17 个文件变成 30 处 / 18 个文件，`docs/combat-resource-gap-report.md` 已改成这个数。
- 资源完整性：通过。重复 GUID、失效脚本引用、缺失构建场景都没有。清单里 Font 为 2（思源宋体 Regular 与 Bold）。

## 截图

960×540，在 `docs/evidence/levels-input/`。

- `level-select.png`：择关。第 1 章墨林，1-1 与 1-2 已破（朱砂“破”），1-3 可入，1-4 与 1-5 未启。
- `level1-tutorial.png`：左上纸条“A D 或 ← →，行走”。
- `mobile-controls.png`：左下墨点摇杆，右上“轻点出剑 / 上划重击 / 横划闪身 / 长按弹反”。
- `victory-next-level.png`：胜利，按钮为“下一关”“重试本关”“返回”。

对照美术规范第 3 节：新界面是宣纸和墨色，没有塑料高光、霓虹、泛光、伪汉字或伪印章。“破”和“胜利”用朱砂，面积很小。选关卡片有撕边，左侧有一块淡墨。摇杆是墨点，不是半透明圆。指引纸条边缘只做了浅缺角，墨边不够重。结算面板沿用原来的纸底，新按钮是平底矩形，没有圆角和阴影。战斗里的蓝块和红块是原有占位精灵，不是这次画的。手机截图只叠了摇杆画布，没有同时画上指引纸条。

## 未做

- 第 2 章的场景、敌人、Boss，以及无尽模式。
- 选关没有滚动。第二章若排在下面，会超出 540 高的画布。
- 主题字段不改变战斗背景颜色。
- `GestureInput` 仍未挂到场景上。
- 没有改升级、天赋、成就、排行、音频、特效和 protobuf。
- `ProjectSettings/ProjectVersion.txt` 和 `ProjectSettings.asset` 的编辑器改动没有提交。
