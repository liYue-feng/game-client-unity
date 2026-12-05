# 《剑》Unity 集成报告

集成分支为 `liyuefeng/integration`。最后一次运行验证的代码提交为 `2bd5f49`。`master` 仍为 `29e6bcb`，九个源分支和 agy 的 stash 保持原状。本地提交未推送。收尾复查时 DevIn 分支仍为 `6c1d145`，已包含在 `d405ccb` 中。

## 分阶段合并

下列日志均位于当前 worktree 的 `Logs/Integration/`。Unity 版本 2022.3.62f2；每个分支合入后单独编译并运行 EditMode。

| 顺序 | 源分支版本 | 合并提交 | EditMode 通过 | 冲突与处理 |
| --- | --- | --- | --- | --- |
| 1 | `grok-unity-playable` `17331b5` | `90c5651` | 323，`01-edit.xml` | 无冲突。 |
| 2 | `devin-levels-input` `6c1d145` | `d405ccb` | 372，`02-edit.xml` | 保留五关机器人及 Grok 流派验证；合并字体资源报告。包含 `ba8b179` 和 `6c1d145`。 |
| 3 | `grok-chapter2` `2d4b6d5` | `91fc7ee` | 378，`03-edit.xml` | 无冲突；正式关卡接入另见 `0ae58de`。 |
| 4 | `agy-unity-art` `20aee7b` | `3e05896` | 408，`04-edit.xml` | 合并流派 API、天赋和在线结算上下文，采用 UI v3 并接住 DevIn 下一关和指引；区分两个不同资源路径的 `ItemDatabaseAsset`。艺术规范采用含第 11 节的完整版本。 |
| 5 | `hermes-audio` `bb873b4` | `f14a6d8` | 415，`05-edit-fixed.xml` | 保留新设置和结算版式，合并三档音量及结算声音；更新测试以验证实际快捷键和独立音量而非旧界面坐标。 |
| 6 | `codex-ink-vfx` `3b948a1` | `8f95c3d` | 415，`06-edit-fixed.xml` | 保留完整规范；补 Unity 粒子模块并将成品导入 `Assets`，避免生成器静默跳过 `SourceArt`，修复见 `9e213a4`。 |
| 7 | `codex-ui-kit` `6343ec4` | `483a890` | 415，`07-edit.xml` | 仅规范文档冲突；沿用完整版本，接收修正后的 UI 合成、透明度、地图和背景。 |
| 8 | `grok-art-pipeline` `043bb81` | `b99ecd5` | 416，`08-edit-fixed.xml` | 合并预算台账和资源清单，保留重绘客户端及 VFX 白底处理功能。生成器采用四倍分辨率随比例换算 PPU，并保持 Bilinear。跨程序集验证修复见 `03be385`。 |
| 9 | `grok-wechat-prep` `19a2d69` | `f170cec` | 431，`09-edit.xml` | 无冲突；保留登录码工厂、分环境地址、条件编译传输。未接真机微信 SDK。 |

## 接线与取舍

- **天赋和存档**：删除 Grok 的重复 `TalentStatModifiers.cs`，从 agy `TalentManager` 直接取修正，保留测试替换入口但移除反射。开局只加起始等级，其余由 `CharacterStats` 统一重算；首次在线存档规范为版本 1，服务端权威经济字段不由客户端覆盖。
- **选关和结算**：两个主菜单入口走 v3 卷轴图，关卡、章节与解锁取生产 `campaign.json` 和在线/离线进度。战斗按全局关卡号上报。胜利时有后续关卡则显示朱砂「下一关」，结算已保存方可点击，同时提供「重试本关」「返回」。战败及最后一关不显示下一关。
- **第 2 章**：「雨夜古寺」5 关（全局编号 6–10），逐步增加纸人、墨僧和混编波，终波只配钟魂。纸人及墨僧进入正式波次池，钟魂召出的纸人归波次生命周期管理；血量、阶段、首领配乐和击杀分类接通。两章使用对应远/中/近景。章节二设计的倍率略高于第一章，但尚无逐关通关率校准；第 2 章独立敌人场景验证不能代替五关完整通关。
- **操作与 HUD**：WASD、J 攻击、K 弹反、L 冲刺、I 重击；设置可重看初阵指引。DevIn 手势与 v3 摇杆并用，流派印章走与数字键同一输入入口，「绝」墨圈和 U 走同一特殊技能入口。剑气用花青 `#3D5A6C`。修复高帧率下逐帧取整导致耐力不回复。
- **音效**：接入挥砍、重击、受击、着地跑步脚步、墨林风声及古寺雨声循环、离线金币袋拾取和结算金币声音。已有命中/弹反/冲刺、死亡、升级和拾取音效未重复播放。没有钝器命中路径，`punch` 不作为其他音效的替代。
- **特效**：实际执行 `Game.Editor.VfxPrefabBuilder.Build`（对应 Tools > Game > Build Ink VFX Prefabs），生成 15 个 Prefab，见 `06-vfx-build.log`、`Assets/Resources/VFX/`。攻击、命中和墨滴、冲刺、弹反、Boss 预警和砸地、死亡、升级、经验与金币拾取、流派技能、自动武器均已接入；玩法几何和伤害判定不取决于粒子。
- **美术**：UIKit 运行时采用 Codex 修正图及对应导入设置，原有战斗和场景贴图采用 Grok 白底反乘和重绘版，UI 接线以 agy 为基础。合并未出现需人工选择的同路径二进制冲突。核对 `Assets` 中 124 张已导入精灵的 PNG 元数据，全部为 Bilinear、Clamp、关闭 mipmap。战斗生成器和预制体重建均使用 `CombatArtMetrics.SpriteFilter`，避免重写为 Point。部分第二章敌人仍沿用源分支程序化占位。
- **排行榜**：正式路径无「青衫剑客」等样本，样本仅由自动化注入。离线提示「需要联网」；列表视口 232px 容纳前五行合计 224px，保留后续滚动，排名栏和关闭键分列。

## 验证

| 验证 | 结果 | 证据 |
| --- | --- | --- |
| 全量 EditMode | 433 通过，0 失败 | `Logs/Integration/23-edit.xml` |
| 全量 PlayMode（带图形） | 125 通过，0 失败，4 跳过（普通机器人校准和 3 个真实后端用例另跑） | `Logs/Integration/23-play.xml` |
| 耐力、战斗截图、UI 和第二章针对性验证 | 11 通过，0 失败 | `Logs/Integration/22-focused.xml`；耐力红灯 `21-stamina-red.xml` |
| Pester | 52 通过，0 失败 | `Logs/Integration/pester-closeout.log`，Windows PowerShell 5.1 显式导入 Utility 模块并设置 `GAME_BACKEND_ROOT` |
| 资源完整性 | 通过，含 124 张精灵纹理、25 个音频、4 套字体、15 个特效材质、27 个 Prefab | `Logs/Integration/integrity-closeout.log` |
| `tools/art` Python | 59 通过，0 失败，Pillow 弃用警告 1 项 | `Logs/Integration/python-art-closeout.log` |
| 真实后端 | 3 通过，0 失败，0 跳过，覆盖存档回读、真实波次胜利及回读、受击落败结算 | `Logs/Integration/24-real.xml`；Go `a2eed71` 用 `go run ./cmd/server -config configs/config.dev.yaml` 启动，直接执行 `RealBackendOnlineFlowTests`，结束后开发服已关闭 |

封装脚本初次运行在 Unity 前置步骤即被旧版 Go `devprobe` 拦下：它要求客户端写入金币、经验等字段，但当前服务端明确拒绝这种修改。上述三项使用现行服务端权威语义和 Unity 测试直接验证；未修改 Go 项目，也未把旧封装脚本报告为通过。

### 第一章机器人

完美机器人在 `23-play.xml` 的全量测试中连续五关首过，游戏内耗时 164.6 / 170.1 / 170.0 / 168.6 / 168.8 秒，五关均满血离场。逐关记录见 [完美机器人报告](integration-evidence/chapter-one-autoplay.txt)。

普通机器人以 DevIn 相同策略和种子范围执行 40 局，未启用完美机器人的免费切流派和充资源探针。第 4、5 关超过验收容差，第 2–4 关平均剩余血量均为 100%，没有复现 DevIn 的下降趋势。专项用例在第 4 关断言失败，完整样本见 [普通机器人报告](integration-evidence/normal-player-calibration.txt) 和 `Logs/Integration/23-normal.xml`。

| 关卡 | DevIn 报告复调后 | 集成复跑 | 结果 |
| --- | ---: | ---: | --- |
| 1 | 100% | 5/5（100%） | 达标 |
| 2 | 100% | 5/5（100%） | 达标 |
| 3 | 100% | 10/10（100%） | 达标 |
| 4 | 70% | 10/10（100%） | 高出 30 个百分点 |
| 5 | 50% | 9/10（90%） | 高出 40 个百分点 |

### 第二章自动战斗

在同一全量 PlayMode 中，纸人群和墨僧场景 3/3 胜利，钟魂场景 2/2 胜利。纸人探针用夹具模拟一次死亡墨区扣血，钟魂探针记录了实际震波伤害。已将本轮通过的 [自动战斗结果](chapter2-evidence/autobattle-summary.txt) 和 [第二章截图](chapter2-evidence/) 更新入库。生产战斗截图另验证第 6 关确实加载纸人波次和古寺背景。

## 截图

以下均为 960×540，源自 `23-play.xml` 对应的图形运行，已收录于 [截图目录](integration-evidence/) 和 [截图总览](integration-evidence/contact-sheet.jpg)。胜利页三按钮及排行榜第 5 行均完整可见。两章战斗图能看到地面和背景的水平接缝。总览无可明确辨认的非中式元素，远景建筑和衣襟细节仍需按美术规范逐资源验收。胜败页和排行榜图片使用测试提供的展示数据，真实存档与结算以 `24-real.xml` 为准。

| 页面 | 文件 |
| --- | --- |
| 主菜单 | `ui-v3-main-menu-960x540.png` |
| 第 1 章选关 | `ui-v3-stage-select-ch1-960x540.png` |
| 第 2 章选关 | `ui-v3-stage-select-ch2-960x540.png` |
| 第 1 章战斗 | `ui-v3-battle-hud-960x540.png` |
| 第 2 章战斗 | `integration-battle-ch2-960x540.png` |
| 胜利 | `ui-v3-gameover-victory-960x540.png` |
| 落败 | `ui-v3-gameover-defeat-960x540.png` |
| 天赋 | `ui-v3-talent-tree-960x540.png` |
| 暂停 | `ui-v3-pause-menu-960x540.png` |
| 设置 | `ui-v3-settings-960x540.png` |
| 排行榜附图（测试样本，非离线正式路径） | `ui-v3-rank-panel-960x540.png` |

## 未完成项

- 第一章第 4、5 关普通机器人通过率尚未达到目标。合并后升级候选、属性重算和耐力回复均有变化，现有样本无法单独归因，保留原校准断言和生产关卡参数。
- 第二章已验证正式关卡装载、关卡数据、三种敌人机制及独立战斗，尚未做五关连续自动通关和逐关胜率校准。
- 在线异常路径的选关入口仍需收紧。代码复核发现，主按钮会随会话状态禁用，「选关」入口及「出战」回调仍只检查解锁进度。当前正常在线路径已联测，尚未复测重连过程中能否误入战斗。
- `tools/integration` 的旧 `devprobe` 前置仍需后端同步更新。三个真实后端用例已在当前代码上直接复跑通过。微信真机验证仍需实际 SDK 环境。
