# 微信小游戏包体二轮压缩实测报告

基于 `master` 最新基线（`2b51a57`，含 HUD 可读性、思源宋体移除与马善政 3,633 码点子集扩充、16 步新手引导、在线成就适配、发布前修复、`ProjectVersion.txt = 2022.3.62f2` 及 `GraphicsSettings.asset` 内置着色器修复），在分支 `liyuefeng/hermes-wechat-pack` 完成微信 WebGL 包体二轮压缩。

- **环境与构建口径**：Unity `2022.3.62f2` Windows 本地 batchmode，原生 WebGL 正式构建（IL2CPP Optimize Size、Managed Stripping High、Strip Engine Code、Disk Size LTO、Brotli 外层压缩、关闭 `data.unity3d` 内层二次压缩 `BuildOptions.UncompressedAssetBundle`）。同上轮 [基线文档](wechat-package-baseline.md) 口径，按 **1 MB = 1,000,000 字节**统计。
- **关键提交链**：
  - `8e1c58e`：提交二轮分析文档 `docs/wechat-pack-r2-analysis.md`
  - `69cdc0d`：合并 `master`（`2b51a57`）
  - `a11738e`：二轮包体压缩代码、资产迁出、按页加载与测试同步

---

## 一、优化前后体量对比表与达标结论

| 指标 | 原始基线（`6be876c`） | 一轮优化（`aa48eb1`） | 二轮优化（`a11738e`） | 较一轮变化 | 目标与达标情况 |
| --- | ---: | ---: | ---: | ---: | --- |
| 首资源 `data.br` | 77,378,040 (77.38 MB) | 9,968,013 (9.97 MB) | **4,839,983 (4.84 MB)** | -5,128,030 (-51.45%) | **≤ 5.00 MB，已达标**（余量 160 KB） |
| Wasm（Brotli） | 3,574,702 (3.57 MB) | 3,599,175 (3.60 MB) | 3,621,795 (3.62 MB) | +22,620 (+0.63%) | 发布时放代码分包 |
| Framework（Brotli） | 69,197 | 70,393 | 70,426 | +33 | — |
| Loader | 20,680 | 20,680 | 20,680 | 0 | — |
| 不含 Wasm 代码（Framework + Loader） | 89,877 (0.09 MB) | 91,073 (0.09 MB) | **91,106 (0.09 MB)** | +33 | 远低于 4 MB（原生包代理指标） |
| 本地延迟 AssetBundle 合计 | — | 19,907,913 (19.91 MB / 16包) | **17,998,814 (18.00 MB / 18包)** | -1,909,099 (-9.59%) | 最大单包 `battle-music` 2.13 MB |
| **完整输出目录（整包，含模板+全部本地分包）** | **81,063,688 (81.06 MB)** | **33,587,239 (33.59 MB)** | **26,572,763 (26.57 MB)** | **-7,014,476 (-20.88%)** | **≤ 30.00 MB，已达标**（余量 3.43 MB） |

> **结论**：**首资源 4.84 MB ≤ 5.00 MB**、**完整目录（整包）26.57 MB ≤ 30.00 MB**，两项目标均在**离线整包（全部 18 个分包随包交付）**口径下**双双达标**。若部署时将 18 个延迟分包放到版本固定的 HTTPS CDN，本地首包核心产物合计仅 **8,573,949 字节（8.57 MB，含 Wasm 与网页模板）**。

### 各延迟分包体积明细（`StreamingAssets/ink-content-v1`）

| 分包名 | 一轮优化（字节） | 二轮优化（字节） | 变化说明 |
| --- | ---: | ---: | --- |
| `battle-music` | 2,134,127 | 2,134,127 | 战斗及 Boss BGM |
| `battle-ui` | 2,590,462 | 2,036,428 | 迁入 `panel-torn`，且胜利/失败全屏底图改 WebGL ASTC 6×6，净减 554 KB |
| `battle-vfx` | 1,728,353 | 1,710,843 | 战斗特效预制体与纹理 |
| `animation-bell` | 1,526,052 | 1,526,052 | 第二章钟魂动画 |
| `animation-player` | 1,183,643 | 1,183,643 | 主角战斗动画 |
| `chapter-one-map` | —（原在首包） | **1,125,997** | **新增**：第一章选关 7 张图（`plate-levels` + `map1` + `vig1-1~5`）按页加载 |
| `animation-boss` | 1,122,907 | 1,122,907 | 第一章 Boss 动画 |
| `menu-music` | 1,028,756 | 1,028,756 | 主菜单 BGM |
| `chapter-two-map` | 1,372,028 | 971,703 | 删除未用 `bg2-mid`/`bg2-near`、迁入 `scroll-h` 并用 ASTC 6×6，净减 400 KB |
| `animation-paper` | 692,580 | 692,580 | 第二章纸人动画 |
| `animation-elite` | 679,607 | 679,607 | 精英怪动画 |
| `animation-grunt` | 637,583 | 637,583 | 杂兵动画 |
| `battle-plate-one` | 881,201 | 613,759 | 第一章战斗底图改 WebGL ASTC 6×6，减 267 KB |
| `animation-monk` | 589,705 | 589,705 | 第二章铁僧动画 |
| `battle-plate-two` | 843,233 | 585,803 | 第二章战斗底图改 WebGL ASTC 6×6，减 257 KB |
| `battle-sfx` | —（原在首包） | **561,810** | **新增**：18 个战斗/环境/结算音效，仅留 4 个主菜单 UI 音效在首包 |
| `animation-archer` | 536,816 | 536,816 | 弓手动画 |
| `ui-backdrop` | —（原在首包） | **260,695** | **新增**：共用远山 `bg1-far.png`，天赋/成就/流派/选关回退按页加载 |
| `animation-legacy` | 2,360,860 | **已移除（0）** | 旧 `CombatArt/` 已被 `BattleAnimation/` 100% 替代，归档至 `Assets/ArchiveArt/CombatArt` 并修复构建器自动清理旧分包缓存 |
| **分包合计** | **19,907,913** | **17,998,814** | 净减 1,909,099 字节 |

---

## 二、本轮实施的关键优化措施

1. **合并 `master` 字体替换**：彻底删除两套思源宋体（2.80 MB），正文与 UI 统一使用扩充后的马善政子集（覆盖 3,633 码点），大标题保留志莽行书。
2. **迁出遗留无用资源与重复立绘**：
   - 将 `RedrawEvidenceCapture` 引用的 4 张旧环境图（`BG_FarMountains`、`BG_MidForest`、`BG_NearGround`、`GroundTiles`）归档至 `Assets/ArchiveArt/Environment/`；
   - 删除其余 15 张无运行时/序列化引用的旧图及第二章未用的 `bg2-mid.png`/`bg2-near.png`；
   - 统一主菜单立绘回退至 `UIKit/hud/hero-standing.png`，删除与之一致的重复文件 `MainMenu_KeyArt.png`；
   - 将 `Sounds/CREDITS.md` 与 `Sounds/README.md` 移至 `docs/sounds/` 保留原文。
3. **第一章选关 7 张图按页加载（`chapter-one-map`）与共用远山按页加载（`ui-backdrop`）**：
   - 将 `plate-levels.png`、`map1.png`、`vig1-1~5.png` 迁入 `Assets/DeferredAssets/UIKit/` 并映射至 `chapter-one-map`；
   - `StageSelectUI.SelectChapter` 统一走异步加载协程：等待时显示宣纸底与「水墨长卷展开中...」提示，加载完自动赋图并刷新底图与节点且保留当前选关，切章/关闭通过请求版本号忽略过期回调，加载失败展示重试按钮可重新触发；
   - 将共用远山 `bg1-far.png` 迁入 `ui-backdrop`，`TalentTreeUI`、`AchievementUI`、`StyleScrollUI` 与选关回退共用按页加载；
   - 将仅第二章使用的 `scroll-h.png` 迁入 `chapter-two-map`，仅结算页使用的 `panel-torn.png` 迁入 `battle-ui`。
4. **战斗/结算/环境音效按需分包（`battle-sfx`）**：
   - 18 个纯战斗/环境/结算 WAV 迁至 `Assets/DeferredAssets/Sounds/` 归入 `battle-sfx`（首包仅保留 `ui_tap`/`ui_confirm`/`ui_cancel`/`coin_pickup` 4 个 24 KB 菜单音效）；`AudioManager` 在播放时自动从就绪分包刷新真实 `AudioClip`。
5. **归档已完全替代的旧 `CombatArt/` 并修复分包缓存清理**：
   - 经逐角色逐动作比对，`BattleAnimation/` 已 100% 覆盖 `CombatArt/` 的全部 26 个动作，运行时不再读取 `CombatArt/`；将其归档至 `Assets/ArchiveArt/CombatArt/`（同步更新 `CombatArtDeliveryTests` 与美术工具路径），并在 `DeferredBundleBuild.Build` 补齐旧分包缓存清理，整包立减 2.36 MB。
6. **取消 `data.unity3d` 内层二次压缩 + 大画幅 WebGL ASTC 6×6**：
   - `NativeWebGLBuild` 开启 `BuildOptions.UncompressedAssetBundle`，由外层 Brotli 直接压缩字库与纹理，消除 LZ4+Brotli 双重压缩劣化；
   - `WebGLAssetImport`（版本升至 `4`）对大画幅底图/地图/远山/卷轴面板在 WebGL 端采用 `ASTC_6x6`，细小按钮/印章/血条/小景/图标/头像保持 `ASTC_5x5`；Standalone/Editor 导入不受影响。

---

## 三、视觉与功能验收截图路径

全部截图由 1920×1080 图形模式 PlayMode 实测采集并经人工复核，确认中文毛笔字无缺字方框、第一章与第二章选关底图/小景正常加载、撕纸结算面板与淡远山背景完整、无洋红与糊图：

- **主菜单**：`Logs/accept-menu.png`
- **第一章选关**：`Logs/accept-levels.png`（补充：第二章选关 `Logs/accept-levels-ch2.png`）
- **战斗画面**：`Logs/accept-hud.png`（补充：第二章战斗 `Logs/accept-hud-ch2.png`）
- **胜利结算**：`Logs/accept-victory.png`（补充：失败结算 `Logs/accept-defeat.png`）
- **其他二级页**：`Logs/accept-talent.png`、`Logs/accept-styles.png`、`Logs/accept-settings.png`
- **新手引导关键截图**（16 步全流程）：`docs/onboarding-shots/01-main-menu.png`、`docs/onboarding-shots/06-first-upgrade.png`、`docs/onboarding-shots/15-chapter-cleared.png` 等（由 `OnboardingVisualAcceptanceTests` 实测重绘并通过字形/零报错校验）

---

## 四、全量回归实测结果

| 验收项 | 实测结果 | 证据文件 / 关键指标 |
| --- | --- | --- |
| **原生 WebGL 正式构建** | **通过（双达标）** | `Logs/WeChat/r2-final-build.log`、`Logs/WeChat/R2Final/`（首资源 4,839,983 B；整包 26,572,763 B） |
| **EditMode 全量** | **466/466 通过，0 失败** | `Logs/WeChat/edit-r2-final.xml`（含马善政 3,633 码点全覆盖、分包分组、WebGL 导入与音频目录校验） |
| **PlayMode 全量（1920×1080 图形模式）** | **136 通过，0 失败，5 跳过**（总计 141） | `Logs/WeChat/play-r2-final2.xml`（含新增 `StageSelectDeferredArtTests` 验证第一章异步加载/重试/过期忽略；5 项为按设计跳过的 2 项诊断与 3 项真实后端） |
| **5% 概念稿检查** | **41/41 通过** | `Logs/WeChat/r2-final-accept.txt`（布局最大偏差 1.5%，色调最大偏差 4.6%，主角高度 29.8%） |
| **完美机器人两章 10/10** | **10/10 满血，0 失败** | `Logs/campaign-perfect-autoplay.txt`（第 1–10 关全部满血首过、失败 0） |
| **Pester 协议与校验套件** | **48/48 通过，0 失败** | `tools/protobuf`、`tools/validation`、`tools/wechat`、`tools/integration`、`tools/art/tests` 全绿 |
| **Unity 资产完整性检查** | **通过** | `tools/validation/Test-UnityAssetIntegrity.ps1`（0 重复 GUID，0 断脚本/资产引用） |
| **真实后端联调** | **3/3 通过，0 失败** | `Logs/A4-real-backend-20261206-165712.xml`（`GO_TESTS=PASS`、`PROTO_SCHEMA_SHA256_MATCH=1`、`UNITY_RESULT=total=3 passed=3 failed=0 skipped=0`、`archive:1 victory:1 defeat:1`） |
