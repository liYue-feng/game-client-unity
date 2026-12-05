# 《剑》Unity UI v3 定稿概念图重构交付报告

> 对应分支：`liyuefeng/agy-unity-art`  
> 对齐规范：[docs/art-direction.md](art-direction.md)（v2 定稿版）  
> 概念参考：`F:\ui-concepts\sheet-A-splash.png`（甲·泼墨强对比）、`F:\ui-concepts\sheet-B-blank.png`（乙·写意留白）、`F:\ui-concepts\sheet-C-scroll.png`（丙·山水画卷）及 `F:\ui-concepts\mockups\` 四张分屏定稿图。

---

## 一、交付总览

本次重构以定稿概念图和 `docs/art-direction.md` v2 为唯一视觉标准，完成了从字体体系、UIKit 贴图导入管线、可复用组件库到全量 9 个运行期页面的系统化升级：

1. **三字体书法体系与字符子集化**（`tools/fonts/subset_calligraphy_fonts.py`）
   - `ZhiMangXing-Regular.ttf`（志莽行书，448 KB，940 字形，OFL 1.1）：用于主标题「剑」、胜负大字「胜 利 / 落 败」、章节与页面主标题。
   - `MaShanZheng-Regular.ttf`（马善政楷书，626 KB，940 字形，OFL 1.1）：用于朱砂/浓墨按钮、印章文字、血气标签、技能标识。
   - `SourceHanSerifCN-Regular / Bold.otf`（思源宋体）：用于长段说明、数值统计、标点与缺字自动回退（如中文间隔号 `·`）。
   - 全量 OFL 许可证、字符集清单与子集报告已落盘 `Assets/Fonts/Calligraphy/`。
2. **49 张 UIKit 资产管线与自动导入器**（`tools/art/prepare_ui_kit_assets.py` + `Assets/Editor/UiKitTextureImportPostprocessor.cs`）
   - 覆盖 `buttons/`、`bars/`、`frames/`、`panels/`、`seals/`、`hud/`、`nav/`、`backgrounds/`、`maps/`、`maps/vignettes/` 共 49 张 UIKit 资产 + 主菜单高清立绘 `Assets/Resources/Sprites/UI/MainMenu_KeyArt.png`。
   - 后处理严格遵守固定水墨宣纸调色板，避免朱砂变灰、卷轴色阶断层及边缘杂点；Unity 端由 `UiKitTextureImportPostprocessor` 强制统一 `Sprite (Single)`、`FilterMode.Bilinear`、关闭 `mipmap`、`Clamp`、`FullRect` 与 `alphaIsTransparency=true`。
3. **可复用 UIKit 组件库（8 个核心公共类）**
   - 升级：`CombatUiFontProvider`、`InkButton`、`InkUiArtFactory`、`InkModal`。
   - 新建：`InkUiKitAssets`、`ScrollPanel`、`SealBadge`、`BrushBar`、`InkVirtualJoystick`。
4. **全量 9 个界面重构与响应式适配**
   - 方案甲（泼墨强对比）：`MainMenuUI`（横竖屏）、`BattleHUD`（横竖屏）、`GameOverUI`（胜利 / 战败）。
   - 方案乙（写意留白）：新建 `StageSelectUI`（第一章·墨林 / 第二章·雨夜古寺），重构 `TalentTreeUI`（横竖屏）、`AchievementUI`、`RankPanelUI`、`SettingsUI`、`PauseMenuUI`。

---

## 二、可复用组件库使用与跨分支接线指南

### 1. 三字体分发与混排：`CombatUiFontProvider`

文件：`Assets/Scripts/UI/Common/CombatUiFontProvider.cs`

| 角色枚举 (`UiFontRole`) | 加载字体 | 自动回退策略 |
|---|---|---|
| `HeroTitle` | `ZhiMangXing-Regular` | 单行缺字自动回退 `SourceHanSerifCN-Bold` |
| `Calligraphy` | `MaShanZheng-Regular` | 单行缺字自动回退 `SourceHanSerifCN-Bold` |
| `BodyBold` | `SourceHanSerifCN-Bold` | 兜底内置/Regular |
| `Body` | `SourceHanSerifCN-Regular` | 兜底内置 |

```csharp
// 单段文本（自动检测缺字，缺字时无 □ 豆腐块回退至思源宋体）
CombatUiFontProvider.ApplyRole(myText, UiFontRole.Calligraphy);

// 含“·”或中英混排的书法大标题（汉字走志莽行书，“·”走思源宋体，零豆腐块）
Transform line = CombatUiFontProvider.CreateSegmentedCalligraphyLine(
    parent, "ChapterTitleLine", "第一章 · 墨林", 28, ShuiMoPalette.InkBlack, UiFontRole.HeroTitle);
CombatUiFontProvider.SetSegmentedCalligraphyContent(line, "第二章 · 雨夜古寺", 28, ShuiMoPalette.InkBlack, UiFontRole.HeroTitle);
```

### 2. UIKit 精灵缓存加载：`InkUiKitAssets`

文件：`Assets/Scripts/UI/Common/InkUiKitAssets.cs`

统一通过静态只读属性访问（内置字典缓存，缺失时平滑返回 `null` 供组件回退至程序化水墨纹理）：
- 按钮：`BtnVermilion`、`BtnInkA`、`BtnInkB`、`BtnSubA`、`BtnSubB`、`BtnPress`
- 进度条：`BarTrack`、`BarHp`、`BarQi`、`BarExp`
- 装裱与框体：`FrameTitle`、`FrameWave`、`ScrollHorizontal`、`ScrollVertical`、`PanelMounted`、`PanelTorn`
- 印章：`SealSquare`、`SealRound`、`SealOval`
- HUD 与导航：`AvatarFrame`、`PlayerAvatar`、`HeroStanding`、`HeroVictory`、`JoyBase`、`JoyKnob`、`SkillSlash`、`SkillSwirl`、`SkillDash`、`BackStroke`、`LockSeal`、`SelectGlow`
- 章节背景与选关地图：`GetBackgroundLayer(chapter, "far"|"mid"|"near")`、`GetChapterMap(chapter)`、`GetStageVignette(chapter, stageIndex)`

### 3. 水墨按钮：`InkButton`

文件：`Assets/Scripts/UI/Common/InkButton.cs`

| 样式 (`InkButtonStyle`) | 视觉表现 | 典型用途 |
|---|---|---|
| `PrimaryVermilion` | 朱砂毛笔重笔（`btn-vermilion`）+ 宣纸白字 | 开始战斗、下一关、出战、研习、继续游戏 |
| `Primary` | 浓墨毛笔笔刷（`btn-ink-a`）+ 宣纸白字 | 再来一局（胜利页次主按钮） |
| `Secondary` | 焦墨/浓墨文字 + 底部一笔淡墨飞白（`btn-sub-a/b`） | 选关、天赋、成就、排行榜、设置、返回主菜单 |
| `Seal` | 朱砂篆刻方印（`seal-square`）+ 宣纸白字 | 成就领取、重试连接 |
| `BackStroke` | 回锋墨笔（`back-stroke`）+ 偏移居中宣纸字 + 墨影 | 选关 / 天赋 / 成就左上角返回键（严禁西式箭头） |

内置 180ms `unscaledDeltaTime` 按下墨晕叠层（`btn-press`），暂停态（`Time.timeScale == 0`）下同样流畅响应。

### 4. 卷轴装裱容器：`ScrollPanel`

文件：`Assets/Scripts/UI/Common/ScrollPanel.cs`

支持 `HorizontalScroll`、`VerticalScroll`、`MountedPanel`、`TornPaper`、`WaveFrame`、`TitleCartouche` 六种样式，自动根据木轴/绫边/毛边比例计算安全内边距并将子元素挂载于 `panel.ContentRoot` 下，避免文字压边框。

### 5. 印章徽章：`SealBadge`

文件：`Assets/Scripts/UI/Common/SealBadge.cs`

支持 `Square` / `Round` / `Oval` 三种外形与实心朱砂/镂空印框两种模式，始终渲染真实 TTF/OTF 汉字（如「墨剑」「胜」「败」「歇」「悟」「铭」「榜」「通」「1级」），杜绝伪汉字印章。

### 6. 毛笔进度条与虚拟摇杆：`BrushBar` & `InkVirtualJoystick`

- `BrushBar`（`Assets/Scripts/UI/Common/BrushBar.cs`）：封装 `bar-track` + `bar-hp` / `bar-qi` / `bar-exp` 与标准 Unity `Slider`；配合 `PlayerHPBar.usePrecoloredSprite` 与 `StaminaBar.usePrecoloredSprite` 避免预着色笔刷贴图二次乘色发黑。
- `InkVirtualJoystick`（`Assets/Scripts/UI/Common/InkVirtualJoystick.cs`）：封装 `joy-base` + `joy-knob` 拖拽与回弹逻辑，对外暴露 `Direction`、`Horizontal`、`Vertical` 及 `event Action<Vector2> OnDirectionChanged`。

### 7. 跨分支玩法接线钩子（供战斗/关卡分支直接接入）

| 界面 / 组件 | 公开接口 / 事件 | 当前默认行为 | 后续分支接线说明 |
|---|---|---|---|
| `MainMenuUI` | `SetKeyArt(Sprite)` | 加载 `Sprites/UI/MainMenu_KeyArt` | 皮肤/立绘切换时直接传入新立绘 |
| `StageSelectUI` | `StageSelectUI.Show(int chapter)` / `static event Action<int, int> OnStageConfirmed` | 确认关卡后默认进入 `BattleScene` | 关卡管理分支订阅 `OnStageConfirmed(chapter, stage)` 读取对应章节配置 |
| `BattleHUD` | `VirtualJoystick` 属性、`static event Action<int> OnSkillButtonClicked`（`0=斩, 1=旋, 2=闪`） | 已完成触控拖拽与点击反馈 | 战斗输入分支监听 `VirtualJoystick.Direction` 与 `OnSkillButtonClicked` 即可驱动移动/技能/切流派 |
| `GameOverUI` | `event Action OnNextStage` | 未订阅时平滑回退 `OnRestart` | 章节推进分支订阅 `OnNextStage` 加载下一关 |

---

## 三、逐页面概念图对照与差距说明

| 页面 | 对照概念图 | 实机截图（`Logs/`） | 已还原核心特征 | 与概念图差异及原因说明 |
|---|---|---|---|---|
| **主菜单（横/竖屏）** | `A-splash_1-menu.png`（甲） | `ui-v3-main-menu-960x540.png`、`ui-v3-main-menu-540x960.png` | 4 层山水+朱砂淡日+竹林前景；左侧大侠立绘；右上 `frame-title` + 志莽行书「剑」+ 朱砂「墨剑」方印；右侧朱砂笔刷「开始战斗」与 3 行淡墨飞白次按钮（含「选关」）；竖屏自适应 | 1. 左下保留「游侠 · 离线游玩」柔边宣纸条以承载在线会话状态与回归测试契约；<br>2. 右侧平铺「选关/天赋/成就/排行榜/设置/退出游戏」6 个真实可运行入口，比概念图多出「成就/排行榜」以便所有局外系统可触达。 |
| **战斗 HUD（横/竖屏）** | `A-splash_2-hud.png`（甲） | `ui-v3-battle-hud-960x540.png`、`ui-v3-battle-hud-540x960.png` | 左上主角头像墨圈 + 非重叠「血」「气」毛笔条；顶部中央 `frame-wave` 波次卷轴；右上朱砂印章 `\|\| 暂停` + 书法连击；左下水墨虚拟摇杆；底部「N级 + 修为」赭石条；右下 3 枚圆形水墨技能键（斩/旋/闪） | 1. 战斗场景背景（多层山水卷轴与地面）属场景/玩法分支职责，当前 `BattleScene` 保持既有浅宣纸地面，待场景分层背景合入后可直接与 HUD 融为一体；<br>2. 概念图左下角仅示意移动环，实机补齐可拖拽 `InkVirtualJoystick` 与 3 技能回调事件，且竖屏自动抬升经验条防遮挡。 |
| **选关地图（第 1/2 章）** | `B-blank_3-levels.png`（乙） | `ui-v3-stage-select-ch1-960x540.png`、`ui-v3-stage-select-ch2-960x540.png` | 左上回锋「返回」；顶部 `frame-wave` 章节卷轴（「第一章 · 墨林」/「第二章 · 雨夜古寺」分段书法零豆腐块）与「上一章/下一章」；中央 `scroll-h` 横卷轴 + `map1/map2` + 5 个水墨节点小景；通关朱砂「通」印、未解锁斜贴封条「封」（无西式挂锁）；底部关卡描述与朱砂「出战」按钮 | 关卡解锁进度目前为可交互静态默认状态（第 1 章 1-2 通关、第 3 关可挑战、4-5 封印；第 2 章第 1 关可挑战、2-5 封印），待关卡存档数据结构在玩法分支就绪后注入真实进度即可。 |
| **结算页（胜利 / 战败）** | `A-splash_4-victory.png`（甲） | `ui-v3-gameover-victory-960x540.png`、`ui-v3-gameover-defeat-960x540.png` | 暖宣淡墨全屏遮罩（35%~46% 透明）；左侧主角持剑点缀（**严格仅主角，彻底剔除无关动物或旁人**）；中央 `panel-torn` 手撕毛边旧纸卡；`frame-title` + 志莽行书「胜 利 / 落 败」+ 朱砂「胜」/ 焦墨「败」印；双列战绩、天赋点/成就/存档状态、底部「下一关（胜利专属朱砂）/ 再来一局 / 返回主菜单 / 重试」 | 面板保留 `600x500` 尺寸与单 `RawImage` 结构以满足 `BattleVisualEvidenceTests` 与 `BattleSettlementUiTests` 全部状态机契约（Pending / Saved / Failed）。 |
| **天赋树（横/竖屏）** | `sheet-B-blank.png`（乙） | `ui-v3-talent-tree-960x540.png`、`ui-v3-talent-tree-540x960.png` | 远山竹林淡墨背景；左上回锋「返回」+「重置」；顶部 `frame-wave`「天赋树」+「悟」印；4 列墨圈节点 + 仅相邻前置墨笔连线 + 选中节点前置朱砂高亮环；右侧 `scroll-v` 竖轴（竖屏切 `panel-mounted`）详情与朱砂「研习」按钮 | 全文本严格收束在竖轴内芯宣纸区，确保横竖屏零越界压绫边。 |
| **成就录** | `sheet-B-blank.png`（乙） | `ui-v3-achievement-960x540.png` | 远山留白背景；左上回锋「返回」；顶部 `frame-wave`「成就录」+「铭」印；中央 `panel-mounted` 绢布装裱框 + 4 分类飞白页签 + UIKit 笔刷进度条（`bar-hp` / `bar-exp`）+ 朱砂方印「领取」+ 行间淡墨分隔 | 列表采用 `ScrollRect` + `RectMask2D` 支持全部 28 项成就平滑滚动，首屏清晰呈现 3~4 项。 |
| **排行榜** | `sheet-B-blank.png`（乙） | `ui-v3-rank-panel-960x540.png` | 暖宣淡墨 `InkModal` + `panel-mounted` 装裱框；志莽行书「江湖榜」+「榜」印；前三名朱砂/赭石/花青方印名次；固定「我的排名」栏与离线「需要联网」文案 | 离线环境下严格显示「需要联网」，联网后无缝切换榜单列表。 |
| **设置 / 暂停** | `sheet-B-blank.png`（乙） | `ui-v3-settings-960x540.png`、`ui-v3-pause-menu-960x540.png` | 设置页采用 `panel-mounted` + 志莽行书「设置」+ 飞白滑条/画质切换（当前项朱砂高亮）；暂停页采用 `scroll-v` 挂轴 +「暂 停」+「歇」印 + 朱砂「继续游戏」+ 飞白「设置 / 返回主菜单」 | 暂停页遮罩不压黑战场，保持水墨透气感与 `Time.timeScale = 0` 下按钮 180ms 墨晕反馈。 |

---

## 四、《美术与 UI 视觉规范 v2》合规自查（§3 / §9 / §11）

| 规范条款 | 要求摘要 | 实机核验结果 |
|---|---|---|
| **§3 色彩体系** | 仅使用宣纸白、浓/焦/淡墨、朱砂、赭石、花青、旧纸棕；禁用赛博霓虹、纯黑不透明压暗遮罩 | **通过**：全部面板与遮罩均基于 `ShuiMoPalette` 与暖宣色系，遮罩透明度控制在 35%~46%，预着色笔刷图无二次乘色发黑。 |
| **§3 / §6 字体与可读性** | 960x540 参考分辨率下全文字 `>= 16px`，按钮文字 `>= 20px`，三字体分层清晰、零 `□` 缺字 | **通过**：`UiReadabilityAndMobileLayoutTests` 与 `CombatUiFontAssignmentTests` 遍历全场景及全弹窗 `Text` 逐字断言 `HasCharacter(ch)` 全部绿灯。 |
| **§9 资源与渲染规范** | `Sprite (Single)`、`FilterMode.Bilinear`、关闭 `mipmap`、`Clamp`、8px 网格、960x540 `MatchWidthOrHeight(0.5)` | **通过**：`UiKitTextureImportPostprocessor` 自动锁定导入配置，EditMode `UiKitSprites_LoadAsBilinearNoMipmapSprites` 断言 34 项核心贴图全为 Bilinear 且 `mipmapCount == 1`。 |
| **§11 中式红线（硬约束）** | 严禁日式元素（鸟居/武士刀/二次元风）、西式扁平图标（挂锁/箭头/齿轮）、伪汉字印章、AI 乱码文字、结算无关动物或旁人 | **通过**：逐张人工审查全部 14 张实机截图与 49 张 UIKit 贴图——返回键为中式回锋墨笔、锁定态为中式斜贴封条「封」、所有印章与按钮均为真实开源书法字库渲染、结算页仅主角一人。 |
| **字体商用合规** | 新增字体附完整 OFL 许可证 | **通过**：`ZhiMangXing-OFL.txt`、`MaShanZheng-OFL.txt` 已随子集报告落盘 `Assets/Fonts/Calligraphy/`。 |

---

## 五、与 `codex-ui-kit` 工作树对齐说明

检查兄弟工作树 `C:\Users\admin\orca\workspaces\game-client-unity\codex-ui-kit`（最新提交 `60e7920 Add processed core UI kit assets`）：
- 双方均基于同一套 `F:\ui-concepts\uikit-raw\` 48 张原始切图规范命名（`btn-vermilion`、`scroll-h`、`panel-torn`、`bar-hp`、`map1`、`vig1-1` 等路径语义完全一致）。
- 本分支 `tools/art/prepare_ui_kit_assets.py` 直接采用连续柔和调色板映射并针对主角立绘追加了边缘杂点清理（`remove_edge_stray_fragments`），保留了朱砂饱和度与宣纸纹理过渡，避免硬量化色阶与边缘毛刺；未来若合并 `codex-ui-kit` 只需保留统一命名即可无缝替换单张资源，无需改动任何 C# 组件代码。

---

## 六、自动化验证与实机截图汇总

| 验证项 | 执行命令 / 范围 | 结果 | 说明 |
|---|---|---|---|
| **Unity EditMode 全量测试** | `Unity.exe -batchmode -runTests -testPlatform EditMode` | **324 / 324 通过（0 失败）** | 含新增 `UiKitAndFontProviderTests`（校验三字体加载、OFL 许可、缺字回退、34 张核心 UIKit 贴图 Bilinear + 无 mipmap）。 |
| **Unity PlayMode 全量测试** | `Unity.exe -batchmode -runTests -testPlatform PlayMode` | **113 通过 / 2 既有失败 / 3 跳过** | 全部 UI/字体/布局/结算/战斗视觉证据测试 **100% 通过**（`CombatUiFontAssignmentTests` 3/3、`UiReadabilityAndMobileLayoutTests` 3/3、`MetaProgressionAndUiEvidenceTests` 2/2、`BattleVisualEvidenceTests` 4/4、`BattleEnemyVisualEvidenceTests` 2/2、`BattleSettlementUiTests` 4/4）。2 项失败均为本任务之前既有的 `ApplicationOfflineStartupTests.Audio*` 测试（`Logs/ui-v3-final-playmode.xml` 基线已存在，未触碰 `AudioManager.cs`）。 |
| **Unity 资源完整性检查** | `tools/validation/Test-UnityAssetIntegrity.ps1` | **通过（退出码 0）** | 无重复 GUID、无失效脚本/资源引用；清点 `Font: 4`、`SpriteTexture: 109`、`AudioClip: 25`、`Prefab: 12`、`Scene: 3`。 |
| **Python 工具单测** | `tools/art/tests` + `tools/fonts/tests` | **24 / 24 通过** | 图像后处理与字体子集化脚本测试全部通过。 |
| **PowerShell Pester 校验** | `tools/validation/*.Tests.ps1` 及客户端本地测试 | **32 / 32 客户端测试通过** | 校验目录 `tools/validation/` 18/18 全部通过（另 2 项跨仓库 Go 服务端联调脚本因当前工作树无同级 `game-server-go` 目录而预期报缺路径）。 |

### 实机验收截图清单（均已逐张人工目视复查）

- `Logs/ui-v3-main-menu-960x540.png`、`Logs/ui-v3-main-menu-540x960.png`
- `Logs/ui-v3-battle-hud-960x540.png`、`Logs/ui-v3-battle-hud-540x960.png`
- `Logs/ui-v3-stage-select-ch1-960x540.png`、`Logs/ui-v3-stage-select-ch2-960x540.png`
- `Logs/ui-v3-gameover-victory-960x540.png`、`Logs/ui-v3-gameover-defeat-960x540.png`
- `Logs/ui-v3-talent-tree-960x540.png`、`Logs/ui-v3-talent-tree-540x960.png`
- `Logs/ui-v3-achievement-960x540.png`
- `Logs/ui-v3-rank-panel-960x540.png`
- `Logs/ui-v3-pause-menu-960x540.png`
- `Logs/ui-v3-settings-960x540.png`
