# 《剑》UI 第二轮打磨验收报告（去 AI 感与手机可读性）

- **分支**：`liyuefeng/agy-unity-art`（基于 `2bcf9bb`）
- **遵守规范**：`docs/art-direction.md`（第 1~7 节）
- **边界核实**：未修改 `Game/Character/`、`Game/State/`、`Game/Enemy/`、`Game/Weapons/`、`Game/Combat/`、`Game/Dungeon/WaveSpawner.cs`、`Game/BattleSceneSetup.cs`、`Game/Upgrade*` 以及音频、特效目录。

---

## 一、协调方 7 项审查问题整改对照

| 序号 | 审查要求 | 本轮整改落地 |
|---|---|---|
| 1 | **手机可读性（最优先）**：以 960x540 为参考，任何文字 >= 16px，正文 >= 16，条目标题 >= 20，按钮 >= 20；检查 CanvasScaler 在微信横竖屏比例下均成立 | 新增 `InkUiLayout.ConfigureCanvasScaler`，全仓 UI Canvas 统一为 `ScaleWithScreenSize`、`referenceResolution = (960, 540)`、`MatchWidthOrHeight(0.5)`（在 960x540 横屏和 540x960 竖屏下缩放因子均为 `1.0`，字号绝不缩水）。`CombatUiFontProvider` 收敛为 5 档固定字号（`16/20/24/32/64`），全量 UI（含 `InventoryUI`、`LevelUpUI`、`SettingsUI`、`BattleHUD` 等）全部满足下限；主菜单与天赋树支持横竖屏动态重排，列表界面采用 `ScrollRect` 滚动不缩字。 |
| 2 | **天赋树去仪表盘感**：竖向墨线串起四脉、墨圈/印章节点（已研习浓墨、未解锁淡墨、可研习朱砂提示）、毛笔前置连线、侧边旧纸卷轴详情与“研习”主按钮 | 重写 `TalentTreeUI.cs`：四条脉络各由一笔竖向淡墨贯通，顶部简练水墨脉徽仅用规范色板（焦墨为主，少量朱砂/花青/赭石点睛）；节点全部改为手绘水墨墨圈（`CreateTalentNodeCircleSprite`），前置关系以毛笔连线连接（同列跨行采用绕右侧折线不压字）；点选任意节点后在右侧（竖屏为下方）带木轴杆的旧纸卷轴中展示详情与 `InkButtonStyle.Primary` “研习”主按钮。 |
| 3 | **成就录**：保留列表结构、去掉整齐方框改一笔墨迹分隔、笔刷进度条、“领取”做朱砂小印 | 重构 `AchievementUI.cs`：移除所有行外方框，每行底部改用 `CreateInkDividerTexture` 手绘一笔墨迹分隔；进度条沿用毛笔笔刷质感并放大至清晰高度；“领取”改为 `InkButtonStyle.Seal` 朱砂篆刻小印 + 宣纸白字；视口精准容纳完整 4 行且可平滑滚动。 |
| 4 | **弹窗遮罩**：平涂深灰改半透明淡墨晕染（四周深、中间浅 + 纸纹），弹窗出现时 150~250ms 墨晕淡入 | 新增可复用组件 `InkModal.cs` 与 `InkUiArtFactory.CreateInkWashBackdropTexture`（四周焦墨浓晕、中间通透淡墨并带细腻纸纹），默认 200ms 缓出墨晕淡入（`Time.unscaledDeltaTime`，无弹跳/过冲），已接入 `RankPanelUI`、`GameOverUI`、`PauseMenuUI`、`SettingsUI`。 |
| 5 | **排行榜**：消除下半屏空白、前 3 名层次、固定“我的排名”行、确认无正式运行假数据 | 重构 `RankPanelUI.cs`：紧凑面板 `624x464`，中部 `ScrollRect` 铺满列表区域；前 3 名分别使用朱砂/赭石/花青篆刻小方印 + 第 1 名 24px 大号墨字与微淡底晕拉开层次；列表下方常驻固定 `MyRankFixedRow`（以一笔浓墨分隔）；已全仓确认“青衫剑客/墨池行者”等测试名仅存在于单元测试/PlayMode 证据测试中，正式运行只显示服务器数据，离线严格显示“需要联网”。 |
| 6 | **主菜单**：加入后处理主视觉插画、去掉标题“剑”后模糊竖晕、布局支持直接换图 | 新增可重复执行脚本 `tools/art/postprocess_menu_keyart.py`，将 `AiRes/Q版水墨武者对决.png` 按固定色板映射、叠加宣纸纹理与有机羽化边缘，输出至 `Assets/Resources/Sprites/UI/MainMenu_KeyArt.png`（Bilinear、关闭 mipmap、Clamp）。`MainMenuUI.cs` 移除 `TitleBrushStroke` 模糊竖晕，在左侧稳妥落位 `MainMenuKeyArt`（`preserveAspect = true`，未来美术管线直接替换该 PNG 或设 `keyArtOverride` 即可生效），并支持 540x960 竖屏自适应。 |
| 7 | **按钮统一**：主按钮统一浓墨笔刷底+宣纸字，次按钮统一墨字+下方一笔淡墨 | 统一 `InkButton` 三档样式：`Primary`（浓墨毛笔笔刷底 + 宣纸字 `#F2ECE0`，文字核心区饱满、左右笔锋飞白）、`Secondary`（墨字 + 下方一笔淡墨飞白，无矩形框）、`Seal`（朱砂篆刻小印 + 宣纸字）。主菜单「开始战斗」、结算页「再来一局」「重试」、暂停「继续游戏」、天赋树「研习」全部使用 `Primary`；「返回」「返回主菜单」「设置」「排行榜」「重置」「退出游戏」全部使用 `Secondary`；成就「领取」使用 `Seal`。 |

---

## 二、可复用组件用法说明（供选关界面与手机摇杆套用）

全部可复用组件位于 `Assets/Scripts/UI/Common/`，无外部业务依赖，直接调用即可保持全项目水墨风格一致：

### 1. `InkUiLayout`（统一 960x540 CanvasScaler 与横竖屏自适应）
```csharp
var canvasGo = new GameObject("StageSelectCanvas");
var canvas = canvasGo.AddComponent<Canvas>();
canvas.renderMode = RenderMode.ScreenSpaceOverlay;
InkUiLayout.EnsureCanvasScaler(canvasGo); // 固定 960x540 + ScaleWithScreenSize + MatchWidthOrHeight(0.5f)
canvasGo.AddComponent<GraphicRaycaster>();

// 竖屏安全钳制面板宽度（8px 网格对齐）
bool isPortrait = InkUiLayout.IsPortrait(canvasGo.GetComponent<RectTransform>());
int panelW = InkUiLayout.ClampPanelWidth(640, canvasGo.GetComponent<RectTransform>());
```

### 2. `InkButton`（主/次/朱砂印三种统一按钮）
```csharp
// 主按钮：浓墨笔刷底 + 宣纸白字（按钮字号默认 20px，不得小于 16px）
var startBtn = InkButton.Create(
    parent,
    "BtnEnterStage",
    "进入关卡",
    InkButtonStyle.Primary,
    new Vector2(224f, 48f),
    OnEnterStage,
    CombatUiFontProvider.FontSizeLabel);

// 次按钮：墨字 + 下方一笔淡墨飞白（无矩形框）
var backBtn = InkButton.Create(
    parent,
    "BtnBack",
    "返回",
    InkButtonStyle.Secondary,
    new Vector2(112f, 40f),
    OnBack,
    CombatUiFontProvider.FontSizeLabel);

// 朱砂小印按钮（克制点睛，如领奖/关键盖章操作）
var claimBtn = InkButton.Create(
    parent,
    "BtnClaim",
    "领取",
    InkButtonStyle.Seal,
    new Vector2(60f, 52f),
    OnClaim,
    CombatUiFontProvider.FontSizeLabel);
```
> 交互细节：内置 180ms 按下墨晕加深过渡与禁用态自动降为淡墨 `#8A857E`，自动应用思源宋体 Bold。

### 3. `InkModal`（半透明淡墨晕染遮罩 + 200ms 墨晕淡入）
```csharp
// 先创建旧纸墨边主面板
var panelGo = new GameObject("StageModalPanel");
panelGo.transform.SetParent(canvasGo.transform, false);
panelGo.AddComponent<RectTransform>();
panelGo.AddComponent<InkPanel>().Configure(panelW, 440);

// 一行挂载淡墨晕染遮罩（自动置于 panelGo 底层）+ 200ms 缓出墨晕淡入（支持 Time.timeScale = 0）
var modal = InkModal.Attach(
    canvasGo.transform,
    panelGo,
    duration: InkModal.DefaultFadeDuration, // 0.20s（150~250ms 规范区间）
    clickBackdropToClose: true,
    onBackdropClick: Close);

// 若弹窗被隐藏后再次显示，调用：
modal.PlayFadeIn();
```

### 4. `InkPanel` 与 `InkUiArtFactory`（旧纸面板、墨迹分隔线、水墨圆环）
- `panelGo.AddComponent<InkPanel>().Configure(width, height)`：旧纸底色 `#E6DDCB` + 手工提按不规则墨边（四角顿按 + 微飞白）。
- `InkUiArtFactory.CreateInkDividerTexture(width, height, color)`：一笔横扫墨迹分隔线。
- `InkUiArtFactory.CreateTalentNodeCircleSprite(...)`：手绘毛笔墨圈（适合关卡节点、摇杆底盘墨圈参考）。
- `InkUiArtFactory.CreateSealSprite(size, color)`：真实篆刻刀味方印底纹。

### 5. 主菜单主视觉替换说明
- 资源路径：`Assets/Resources/Sprites/UI/MainMenu_KeyArt.png`（由 `MainMenuUI.DefaultKeyArtResourcePath` 加载）。
- 后处理脚本：`python tools/art/postprocess_menu_keyart.py --source <新图路径> --output Assets/Resources/Sprites/UI/MainMenu_KeyArt.png`。
- 布局组件已设置 `Image.preserveAspect = true`，美术管线输出新主视觉后直接覆盖目标 PNG 即可生效，无需改代码。

---

## 三、截图清单与美术规范（第 3 节 & 第 6 节）逐条自查

### 1. 本轮产出的 9 张验收截图（全部位于 `Logs/`）
- 横屏 `960x540`（7 张）：
  1. 主菜单：`Logs/ui-v2-main-menu-960x540.png`
  2. 天赋树（含选中“剑势”卷轴详情）：`Logs/ui-v2-talent-tree-960x540.png`
  3. 成就录：`Logs/ui-v2-achievement-960x540.png`
  4. 排行榜：`Logs/ui-v2-rank-panel-960x540.png`
  5. 结算页（胜利）：`Logs/ui-v2-gameover-victory-960x540.png`
  6. 结算页（失败）：`Logs/ui-v2-gameover-defeat-960x540.png`
  7. 暂停菜单：`Logs/ui-v2-pause-menu-960x540.png`
- 手机竖屏 `540x960`（2 张）：
  8. 主菜单（竖屏）：`Logs/ui-v2-main-menu-540x960.png`
  9. 天赋树（竖屏）：`Logs/ui-v2-talent-tree-540x960.png`
- 同步复验战斗 HUD：`Logs/font-battle-hud-evidence.png`

### 2. 对照 `docs/art-direction.md` 第 3 节（禁止出现的“AI 感”特征）逐条自查
1. **塑料/金属高光、镜面反光**：全 9 张截图均无高光、镜面或塑料光泽 —— **通过**。
2. **霓虹渐变、彩虹色、bloom、闪光点**：全部严格使用五墨 + 宣纸/旧纸 + 克制朱砂/赭石/花青色板，无霓虹渐变与发光 —— **通过**。
3. **3D 体积感、写实光影、景深模糊**：全平面水墨笔意构成，无 3D 光影与高斯模糊晕带 —— **通过**。
4. **满屏细碎无意义噪点、过度细节**：宣纸底纹柔和克制，主视觉边缘自然羽化融入大面积留白 —— **通过**。
5. **过于对称工整、居中呆板构图**：横屏主菜单左图右钮非对称构图，天赋树四脉微错落+折线分叉+右侧古卷详情，摆脱呆板方格网 —— **通过**。
6. **乱码文字、伪汉字、伪印章**：全部印章文字（“墨剑”“悟”“铭”“榜”“胜”“败”“1/2/3”“领取”“2级”）均为思源宋体清晰可读真实汉字/阿拉伯数字，并通过 `font.HasCharacter` 自动化断言 —— **通过**。
7. **手指数量错误、兵器扭曲、肢体粘连**：主视觉插画复用审核过的 `AiRes/Q版水墨武者对决.png` 经色板与纸纹统一后处理，无畸变 —— **通过**。
8. **同角色风格不一致**：本轮仅涉及 UI 与标题主视觉，角色动作图集保持既有一致性 —— **通过**。
9. **不同资源纸纹/墨色不统一**：主视觉插画经 `postprocess_menu_keyart.py` 映射至同一固定色板并叠加与 `InkUiArtFactory` 同基调纸纹，所有面板/按钮/遮罩由统一工厂产出 —— **通过**。
10. **色键残留、锯齿、半透明脏边**：`MainMenu_KeyArt.png` 采用有机水墨羽化 Alpha 并设 `Bilinear` 过滤与 `Clamp`，无洋红/白边残留及锯齿 —— **通过**。

### 3. 对照 `docs/art-direction.md` 第 6 节（UI 规范）逐条自查
- **8px 网格排布**：各界面面板、按钮、间距、内边距均按 8px 网格对齐 —— **通过**。
- **旧纸底色 + 不规则墨边**：所有面板（卷轴详情、排行榜、结算、暂停、设置、战斗 HUD）均采用 `InkPanel` 旧纸 + 手绘提按墨边，无圆角矩形投影模板 —— **通过**。
- **按钮规范**：主按钮统一浓墨笔刷底+宣纸字、次按钮统一墨字+下方一笔淡墨、朱砂小印克制使用；按下 180ms 墨晕加深、禁用态降为淡墨 —— **通过**。
- **字体与字号**：全量采用思源宋体 CN（Regular/Bold）与 5 档固定字号（16/20/24/32/64），960x540 参考下任意文本 >= 16px、按钮 >= 20px，并由自动化测试守护 —— **通过**。
- **图标规范**：暂停双竖、印章、墨圈、卷轴木杆、笔刷进度条均为手绘毛笔笔触，无 emoji 或扁平矢量图标 —— **通过**。
- **动效规范**：`InkModal` 弹窗墨晕淡入 200ms（150~250ms 区间）、`InkButton` 过渡 180ms，均为缓出无弹跳/过冲 —— **通过**。
- **文案规范**：全中文古朴简洁，数字统一阿拉伯数字 —— **通过**。

---

## 四、全量验证结果

1. **Unity EditMode 全量**：`321 / 321` 通过（0 失败，日志：`Logs/ui-v2-final-editmode.xml`）。
2. **Unity PlayMode 全量**：`113` 通过 / `2` 失败 / `3` 跳过（日志：`Logs/ui-v2-final-playmode.xml`）：
   - 新增 `UiReadabilityAndMobileLayoutTests`（预制体 + 运行时全量字号 >= 16px、按钮 >= 20px、960x540 CanvasScaler、InkModal 淡入时长、主菜单/天赋树/成就录/排行榜结构断言）：**3 / 3 全通过**；
   - `MetaProgressionAndUiEvidenceTests`（全流程交互 + 9 张横竖屏证据截图）：**2 / 2 全通过**；
   - `BattleCombatLoopTests`、`BattleSettlementUiTests`、`BattleVisualEvidenceTests`、`CombatUiFontAssignmentTests`、`OnlineStartupAndMenuTests` 等全部 UI 与战斗测试：**100% 通过**；
   - 仅余 2 个失败用例为 `ApplicationOfflineStartupTests.AudioShutdown_CleansPartiallyInitializedRuntimeState` 与 `AudioInitializeFailure_CleansThroughSharedPartialStatePath`，在基线 `2bcf9bb`（`Logs/meta-ui-playmode-final.xml`）中即已存在，属音频目录（本任务边界明确禁止修改音频目录）。
3. **Python 美术管线测试**：`python -m unittest discover -s tools/art/tests` — **20 / 20 通过**。
4. **Pester 校验**：`tools/validation` — **18 / 18 通过**（注：`tools/protobuf` 与 `tools/integration` 中 2 项跨仓后端集成 Pester 因当前 worktree 同级无 `game-server-go` 目录而报路径不存在，属环境依赖）。
5. **Unity 资源完整性检查**：`tools/validation/Test-UnityAssetIntegrity.ps1` — **通过（EXIT=0，SpriteTexture: 60, Font: 2, Prefab: 12, Scene: 3, AudioClip: 25）**。
