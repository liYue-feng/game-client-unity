# 第 1 章难度与节奏校准

难度只按这份参数校准。完美机器人仍是另一套：贴脸连击，血量低于 55% 就冲刺，用来证明关卡能够通关。普通玩家不会这么打。

参数集中在 `Game.Gameplay.NormalPlayerProfile.Default`，决策在 `NormalPlayerBrain`。`BattleAutoPlayer.style = Normal` 时使用它，种子来自 `randomSeed`。

| 参数 | 值 | 行为 |
| --- | --- | --- |
| ReactionDelayMinSeconds | 0.25 | 新敌人或攻击前摇出现后，最快反应 |
| ReactionDelayMaxSeconds | 0.40 | 同一事件的最慢反应，在区间内均匀抽样 |
| AttackWhiffChance | 0.35 | 每一剑在接近目标后抽样；判定挥空时拉开距离出剑 |
| ParrySuccessChance | 0.30 | 窄近战预警有 30% 尝试弹反；失败不改用冲刺补救 |
| TelegraphDashSuccessChance | 0.60 | 范围前摇、精英重击、Boss 前摇，60% 向外冲刺，否则站着吃招 |
| AvoidsRangedAttacks | false | 不主动躲开弓箭，继续靠近 |
| HitRangeX / WhiffStandoffX | 0.72 / 1.05 | 正常攻击和挥空所用的距离（世界单位） |

弹反和冲刺不叠在同一次决策上。这些概率是机器人策略抽样，不是强制命中或免伤：输入经过正式状态机，仍受耐力、前摇、碰撞与无敌窗口约束，挥空也可能扫到另一个目标。

## 关卡数据

前四关保持三波小怪加一波精英，第五关是两波小怪加首领波，移除第二波精英、延后首领波增援。波间由 4 秒调至 5 秒，组内间隔和组间停顿按波调整。敌人数仍在服务器结算上限内。

| 关 | 波次人数 | 总敌人数（旧 → 新） | 终波主敌 `hpScale` | `attackTempo` | `expScale` |
| --- | --- | --- | ---: | ---: | ---: |
| 1 | 11 / 8 / 8 / 1 | 25 → 28 | 6.0 | 0.85 | 1.50 |
| 2 | 10 / 10 / 11 / 1 | 30 → 32 | 9.3 | 0.95 | 1.35 |
| 3 | 12 / 12 / 13 / 1 | 35 → 38 | 7.0 | 1.05 | 1.25 |
| 4 | 13 / 14 / 14 / 1 | 41 → 42 | 6.6 | 1.15 | 1.15 |
| 5 | 11 / 13 / 7 | 31 → 31 | 1.5 | 1.15 | 1.20 |

`hpScale` 是单组额外倍率，最终生命还乘关卡和波次倍率。前摇时长除以 `attackTempo`，弓手射击冷却也受此倍率影响；`expScale` 乘各类型基础经验再取整；`finisherDamage` 只乘精英和 Boss 的招式伤害。未加入濒死扣血、无敌绕过或结算血量修正。

## 调参前后

原完美机器人五关均首过且满血，墙钟用时为 33.2 / 36.5 / 38.1 / 39.4 / 39.4 秒，见 `Logs/playmode-final.xml`。这是 4 倍速运行的墙钟耗时，旧日志未记录游戏时钟，不和下表直接相减。原配置没有普通机器人基线；接手时的中间版本另有 25 局旧数据（每关通过 5 / 5 / 1 / 0 / 0 局），与最终配置相比还含后来移除的濒死精英补刀，不能视为同策略 A/B。

首轮交付（`932c1cf`）第 1–4 关各跑种子 1–5，第 5 关跑种子 1–10，共 30 局。按 `Time.time` 记录游戏时间。平均剩余 HP 包含阵亡（算 0），比例是每局 HP 比例的均值。

| 关 | 通过 | 平均用时（全部） | 平均通关用时 | 平均剩余 HP |
| --- | ---: | ---: | ---: | ---: |
| 1 | 5/5（100%） | 177.6 秒 | 177.6 秒 | 195.0（100.0%） |
| 2 | 5/5（100%） | 192.4 秒 | 192.4 秒 | 195.0（100.0%） |
| 3 | 4/5（80%） | 192.3 秒 | 193.5 秒 | 135.4（69.4%） |
| 4 | 2/5（40%） | 194.3 秒 | 201.3 秒 | 53.2（27.3%） |
| 5 | 4/10（40%） | 168.8 秒 | 177.2 秒 | 65.5（33.6%） |

第 2–4 关即使只统计胜局，平均剩余血量也依次是 195.0、169.3、133.0 HP。第 4 关本轮通过率与 Boss 关持平。各关样本有限，Unity 物理及协程交错仍可影响同种子的结果，真人通过率需要另行采样。

## 复跑和交接

- 普通校准需设置 `GAME_CHAPTER_ONE_CALIBRATION=1`，用 Unity 2022.3.62f2 执行 `-batchmode -nographics -runTests -testPlatform PlayMode -testFilter '^Game.Tests.PlayMode.BattleAutoPlayRegressionTests.NormalPlayerCalibration'`。固定 `Time.captureDeltaTime = 0.025`、播放倍率 1，每局设置机器人与 Unity 随机种子。夹具将卡帧和弹反慢动作的墙钟等待置零，保留实际碰撞、伤害、耐力和状态转换。首轮结果见 `Logs/hermes-calibration-v7.xml` 和同名 `.log`，`Logs/normal-player-calibration.txt` 保存最近一轮。
- 选关只移除背景墨渍色块和 `InkWash`，不新增装饰或移动卡片。专项红灯、绿灯分别为 `Logs/hermes-paper-red.xml`、`Logs/hermes-paper-green.xml`；截图在 `Logs/evidence/level-select.png`。
- 接手时已有 14 个修改文件、9 个未跟踪文件。沿用普通机器人、波次和倍率接口、PlayMode 校准框架；补了逐剑挥空的红灯和绿灯（`Logs/hermes-red.xml`、`Logs/hermes-green.xml`）；移除了绕过无敌的精英补刀和程序化远山。Unity 自动改动不入提交。
- 首轮 EditMode 完整回归 352/352，见 `Logs/hermes-final-edit-v7.xml`。带图形的早期 PlayMode 专项 42/42，见 `Logs/hermes-final-play.xml`。
- 首轮完美机器人专项 2/2，见 `Logs/hermes-perfect-v7.xml`。五关首过，结束均为 195/195 HP。墙钟 43.1 / 45.1 / 45.1 / 47.0 / 45.1 秒，游戏用时 164.3 / 169.7 / 169.4 / 173.2 / 169.7 秒。
- 早期完整 PlayMode 为 106 过、3 失败、4 跳过，见 `Logs/hermes-full-play.xml`。2 项是原有 `AudioSource` 销毁后访问问题。另 1 项 Boss 出生断言漏乘关卡倍率，已更新断言并在 `Logs/hermes-calibration-v7.xml` 中复测通过。

## 第 4 关复调

第 1–2 关各跑种子 1–5，第 3–5 关各跑种子 1–10。调参前，第 4 关新版校准断言因 5/10 通过而失败，5 场阵亡均出现在终波精英战。终波精英的 `hpScale` 从 7.2 降至 6.6，缩短这一段交战。新版校准用例允许第 4 关通过率在 60%–80% 之间，并继续校验 3–4 分钟、第 4 关平均剩余血量低于第 3 关以及 Boss 关通过率在 35%–50% 之间。

| 关 | 调参前通过 | 调参后通过 | 调参后平均用时（全部） | 调参后平均通关用时 | 调参后平均剩余 HP |
| --- | ---: | ---: | ---: | ---: | ---: |
| 1 | 5/5 | 5/5 | 180.7 秒 | 180.7 秒 | 195.0（100.0%） |
| 2 | 4/5 | 5/5 | 189.9 秒 | 189.9 秒 | 195.0（100.0%） |
| 3 | 10/10 | 10/10 | 190.0 秒 | 190.0 秒 | 192.4（98.7%） |
| 4 | 5/10 | 7/10 | 191.9 秒 | 192.9 秒 | 131.6（67.5%） |
| 5 | 7/10 | 5/10 | 169.4 秒 | 176.1 秒 | 94.1（48.3%） |

第 4 关调参前平均用时 189.2 秒、平均通关用时 193.7 秒、平均剩余 93.0 HP。复调后只统计胜局，第 4 关平均剩余 188.0 HP，低于第 3 关的 192.4 HP。第 5 关配置相同的三批观测分别为 4/10、7/10、5/10，批间波动仍然可见。

基线见 `Logs/hermes-level4-baseline.xml` 和 `Logs/hermes-level4-baseline-run.log`，复调结果见 `Logs/hermes-level4-hp66.xml` 和同名 `.log`。

- 全量 EditMode 352 通过，0 失败，见 `Logs/hermes-level4-full-edit.xml`。
- 全量 PlayMode 107 通过、2 失败、4 跳过，见 `Logs/hermes-level4-full-play.xml`。Boss 出生倍率断言通过。失败仍为 `AudioInitializeFailure_CleansThroughSharedPartialStatePath` 和 `AudioShutdown_CleansPartiallyInitializedRuntimeState`，均访问了已销毁的 `AudioSource`。4 项跳过包括另行通过的普通校准和 3 项真实后端用例。
- 完美机器人在全量 PlayMode 中五关首过，均以 195/195 HP 结束。各关游戏用时为 164.6 / 169.8 / 171.7 / 173.1 / 169.9 秒，见 `Logs/chapter-one-autoplay.txt`。
