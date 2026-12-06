# 微信小游戏包体二轮压缩分析

基线为 `liyuefeng/hermes-wechat-pack` 的 `aa48eb1`，字体按 `liyuefeng/hermes-hud-readability` 的 `4bcc2cd` 核对。上一轮原生 WebGL 实测首资源 `Release.data.br` 为 **9,968,013 字节**，含本地分包的完整目录为 **33,587,239 字节**。只合并字体替换时，首资源暂估 **约 9.0 MB**。再移走第一章选关美术和下表遗留项时，本文模型约 **4.77–6.50 MB**，区间上沿仍超 5 MB。本文 MB 按 1,000,000 字节计算。 [上轮实测](wechat-package-baseline.md#优化版实测)

## Resources 遗留清单

用 `py -3 -I` 遍历 `Assets/Resources` 的 113 个文件，从同名 `.meta` 提取 GUID，在 941 个受 Git 跟踪的序列化文件中反查，覆盖启用和未启用的场景、预制体、资产、图集及导入配置。扫描 382 个代码和工具文件中的加载路径和资源名，再复核 `Resources.Load/LoadAll`、`DeferredGameAssets.Load/LoadFrames`、UIKit 动态键和 `SoundCatalog`。表中导入大小来自本地 `Logs/WeChat/release-build-2.log:1980` 起的逐项统计，日志按 KiB 舍入。这些是导入资产大小。 [构建场景](../ProjectSettings/EditorBuildSettings.asset#L7-L13) · [资源分派](../Assets/Scripts/Game/Visual/DeferredGameAssets.cs#L74-L103) · [音效加载](../Assets/Scripts/Managers/AudioManager.cs#L347-L359)

### 无运行时路径或序列化 GUID 引用

19 张图片无播放器路径及序列化 GUID 命中。迁出时同步改使用它们的美术工具和 Editor 测试路径，避免再次生成到 `Resources`。另外两份音效文档也可迁出，保留授权文本。现用的 `UIKit/backgrounds/bg1-far.png` 仍被多个页面加载。 [旧环境取证](../Assets/Editor/RedrawEvidenceCapture.cs#L40-L44) · [旧环境及 UI 生成](../tools/art/generate_ink_art_suite.py#L942-L963) · [UIKit 生成](../tools/art/prepare_ui_kit_assets.py#L445-L454) · [UIKit 测试](../Assets/Tests/EditMode/UiKitAndFontProviderTests.cs#L93-L105) · [运行时箭矢](../Assets/Scripts/Game/Enemy/Archer.cs#L110-L144)

| 路径（相对 `Assets/Resources/`） | 源字节 | 上轮导入字节约值 | 判断依据 |
| --- | ---: | ---: | --- |
| `UIKit/backgrounds/bg1-mid.png` | 826,103 | 481,587 | 仅美术生成及 Editor 测试。运行时只请求第一章 `far`。 |
| `UIKit/backgrounds/bg1-near.png` | 276,287 | 454,963 | 仅美术生成及 Editor 测试。运行时只请求第一章 `far`。 |
| `Sprites/Environment/BG_SkyGradient.png` | 510,124 | 338,432 | 仅美术工具。播放器无加载键或 GUID 命中。 |
| `Sprites/UI/Lobby_BG.png` | 159,591 | 332,390 | 仅美术工具。主菜单用 `plate-menu-v2`，场景无 GUID 命中。 |
| `Sprites/UI/MainMenu_BG.png` | 200,408 | 332,390 | 仅美术工具。主菜单用 `plate-menu-v2`，场景无 GUID 命中。 |
| `Sprites/Environment/BG_FarMountains.png` | 417,876 | 171,110 | 仅美术生成及旧编辑器取证。正式战斗改走 `BattleCameraRig`。 |
| `Sprites/Environment/BG_MidForest.png` | 479,599 | 171,110 | 仅美术生成及旧编辑器取证。正式战斗改走 `BattleCameraRig`。 |
| `Sprites/Environment/BG_NearGround.png` | 128,523 | 85,914 | 仅美术生成及旧编辑器取证。正式战斗改走 `BattleCameraRig`。 |
| `Sprites/UI/UI_Panel_Scroll.png` | 14,217 | 43,930 | 旧 UI 素材生成或导入设置。现用组件加载 UIKit，序列化资产无 GUID 命中。 |
| `Sprites/UI/UI_Button_Hover.png` | 4,616 | 14,029 | 旧 UI 素材生成或导入设置。现用组件加载 UIKit，序列化资产无 GUID 命中。 |
| `Sprites/UI/UI_Button_Normal.png` | 4,635 | 14,029 | 旧 UI 素材生成或导入设置。现用组件加载 UIKit，序列化资产无 GUID 命中。 |
| `Sprites/Environment/GroundTiles.png` | 18,652 | 12,800 | 仅美术工具或导入设置。场景及预制体无 GUID 命中。 |
| `Sprites/Environment/WallTiles.png` | 26,602 | 12,800 | 仅美术工具或导入设置。场景及预制体无 GUID 命中。 |
| `Sprites/UI/UI_Bar_ExpFill.png` | 2,144 | 6,554 | 旧 UI 素材生成或导入设置。现用组件加载 UIKit，序列化资产无 GUID 命中。 |
| `Sprites/UI/UI_Bar_Frame.png` | 4,210 | 6,554 | 旧 UI 素材生成或导入设置。现用组件加载 UIKit，序列化资产无 GUID 命中。 |
| `Sprites/UI/UI_Bar_HPFill.png` | 2,129 | 6,554 | 旧 UI 素材生成或导入设置。现用组件加载 UIKit，序列化资产无 GUID 命中。 |
| `Sprites/UI/UI_Bar_StaminaFill.png` | 2,138 | 6,554 | 旧 UI 素材生成或导入设置。现用组件加载 UIKit，序列化资产无 GUID 命中。 |
| `Sprites/Items/Arrow.png` | 1,462 | 3,686 | 仅美术工具。弓手正式路径使用运行时箭矢。 |
| `Sprites/Items/ArrowDeflected.png` | 2,607 | 3,482 | 仅美术工具。弓手正式路径使用运行时箭矢。 |
| `Sounds/CREDITS.md` | 3,345 | 3,379 | 声音说明或授权文本。保留原文，移到包外文档目录。 |
| `Sounds/README.md` | 1,035 | 1,024 | 声音说明或授权文本。保留原文，移到包外文档目录。 |

### 待确认的模板和间接依赖

这 25 项由编辑器交付路径持有，正式场景无引用。归档前确认编辑器生成器、交付测试和模板内部 GUID 的用途，成组迁出并同步更改其加载方式。角色及敌人基础精灵同时由正式 `AiSpriteLoader` 加载，继续作为战斗资产。两套思源宋体在当前分支仍有正文加载入口，其许可文件随字体替换迁出。 `MainMenu_KeyArt.png` 与 `hero-standing.png` 源 SHA-256 相同，但两条路径都在回退链上，需先统一地址。 [模板生成](../Assets/Editor/CombatArtAndPrefabBuilder.cs#L246-L259) · [交付测试](../Assets/Editor/CombatArtDeliveryTests.cs#L66-L96) · [升级库加载](../Assets/Scripts/Game/Upgrades/UpgradeManager.cs#L58-L78) · [战斗精灵](../Assets/Scripts/Game/Visual/AiSpriteLoader.cs#L34-L43) · [字体加载](../Assets/Scripts/UI/Common/CombatUiFontProvider.cs#L37-L43) · [主菜单回退](../Assets/Scripts/UI/Menu/MainMenuUI.cs#L112-L119)

| 路径（相对 `Assets/Resources/`） | 源字节 | 上轮导入字节约值 | 判断依据 |
| --- | ---: | ---: | --- |
| `Data/ItemDatabase.asset` | 12,850 | 3,994 | 编辑器用 `Data/ItemDatabase`。运行时查 `ItemDatabase`，命不中后走默认库。需确认预期数据来源。 |
| `Sprites/Items/ExpCrystal.png` | 8,234 | 3,686 | GUID 挂在 `Prefabs/Items/ExpCrystal.prefab`，须与上游一起复核。 |
| `Sprites/Items/InkSwirl.png` | 5,055 | 3,686 | GUID 挂在 `Prefabs/Weapons/InkSwirl.prefab`，须与上游一起复核。 |
| `Sprites/Items/InkBolt.png` | 2,840 | 3,482 | GUID 挂在 `Prefabs/Weapons/InkBolt.prefab`，须与上游一起复核。 |
| `Sprites/Items/InkSlash.png` | 2,661 | 3,482 | GUID 挂在 `Prefabs/Weapons/InkSlash.prefab`，须与上游一起复核。 |
| `Sprites/UI/Icon_Style_Blade.png` | 5,078 | 3,482 | GUID 挂在 `Data/StyleDatabase.asset`，须与上游一起复核。 |
| `Sprites/UI/Icon_Style_Blood.png` | 4,777 | 3,482 | GUID 挂在 `Data/StyleDatabase.asset`，须与上游一起复核。 |
| `Sprites/UI/Icon_Style_Poison.png` | 4,784 | 3,482 | GUID 挂在 `Data/StyleDatabase.asset`，须与上游一起复核。 |
| `Sprites/UI/Icon_Style_Seal.png` | 4,370 | 3,482 | GUID 挂在 `Data/StyleDatabase.asset`，须与上游一起复核。 |
| `Sprites/UI/Icon_Style_Sword.png` | 4,702 | 3,482 | GUID 挂在 `Data/StyleDatabase.asset`，须与上游一起复核。 |
| `Sprites/Items/InkStrike.png` | 2,007 | 3,379 | GUID 挂在 `Prefabs/Weapons/InkStrike.prefab`，须与上游一起复核。 |
| `Prefabs/Player.prefab` | 17,567 | 2,253 | 编辑器生成和交付测试显式引用，正式场景没有传入该预制体。 |
| `Prefabs/Enemies/Enemy_Archer.prefab` | 6,216 | 819 | 编辑器生成和交付测试显式引用，正式场景没有传入该预制体。 |
| `Prefabs/Enemies/Enemy_Boss.prefab` | 6,293 | 819 | 编辑器生成和交付测试显式引用，正式场景没有传入该预制体。 |
| `Prefabs/Enemies/Enemy_Elite.prefab` | 6,275 | 819 | 编辑器生成和交付测试显式引用，正式场景没有传入该预制体。 |
| `Prefabs/Enemies/Enemy_Grunt.prefab` | 6,139 | 819 | 编辑器生成和交付测试显式引用，正式场景没有传入该预制体。 |
| `Data/StyleDatabase.asset` | 2,643 | 614 | 编辑器生成和交付测试显式加载，需确认是否继续要求原路径。 |
| `Prefabs/Weapons/InkSlash.prefab` | 5,179 | 614 | 编辑器生成和交付测试显式引用，正式场景没有传入该预制体。 |
| `Prefabs/Items/ExpCrystal.prefab` | 3,881 | 512 | 编辑器生成和交付测试显式引用，正式场景没有传入该预制体。 |
| `Prefabs/Weapons/InkBolt.prefab` | 4,529 | 512 | 编辑器生成和交付测试显式引用，正式场景没有传入该预制体。 |
| `Prefabs/Weapons/InkStrike.prefab` | 4,533 | 512 | 编辑器生成和交付测试显式引用，正式场景没有传入该预制体。 |
| `Prefabs/Weapons/InkSwirl.prefab` | 4,530 | 512 | 编辑器生成和交付测试显式引用，正式场景没有传入该预制体。 |
| `Data/EnemyDatabase.asset` | 1,727 | 307 | 编辑器生成和交付测试显式加载，需确认是否继续要求原路径。 |
| `Prefabs/UI/BattleHUD.prefab` | 1,372 | 102 | 编辑器生成和交付测试显式引用，正式场景没有传入该预制体。 |
| `Prefabs/UI/DamageNumber.prefab` | 1,377 | 102 | 编辑器生成和交付测试显式引用，正式场景没有传入该预制体。 |

## 第一章选关美术按页加载

复用已有 **AssetBundle + StreamingAssets/CDN**，增加 `chapter-one-map` 组。7 张资源共 4,562,204 源字节，上轮导入约 1,613,619 字节。 `map1` 及 5 张小景用于全屏底图缺失时的回退。

| 路径（相对 `Assets/Resources/`） | 源字节 | 上轮导入字节约值 | 判断依据 |
| --- | ---: | ---: | --- |
| `UIKit/plates/plate-levels.png` | 2,594,482 | 853,094 | 第一章全屏底图，分包加载结束后给 Image 重新赋图。 |
| `UIKit/maps/map1.png` | 1,068,713 | 442,982 | 第一章地图或节点小景回退，由章节和关卡动态取址。 |
| `UIKit/maps/vignettes/vig1-1.png` | 200,452 | 64,922 | 第一章地图或节点小景回退，由章节和关卡动态取址。 |
| `UIKit/maps/vignettes/vig1-3.png` | 166,482 | 64,102 | 第一章地图或节点小景回退，由章节和关卡动态取址。 |
| `UIKit/maps/vignettes/vig1-2.png` | 216,392 | 64,000 | 第一章地图或节点小景回退，由章节和关卡动态取址。 |
| `UIKit/maps/vignettes/vig1-4.png` | 152,142 | 63,693 | 第一章地图或节点小景回退，由章节和关卡动态取址。 |
| `UIKit/maps/vignettes/vig1-5.png` | 163,541 | 60,826 | 第一章地图或节点小景回退，由章节和关卡动态取址。 |

1. 将 7 张 PNG 连同各自的 `.meta` 移到 `Assets/DeferredAssets/UIKit/` 的对应目录，在 `GroupFor` 将 `UIKit/plates/plate-levels`、`UIKit/maps/map1` 及 `UIKit/maps/vignettes/vig1-` 前缀映射到新组。保留逻辑地址和 Sprite 导入设定，同步改素材工具与完整性测试。现有构建器按映射分组并写入 StreamingAssets，发布时可沿用版本固定的 CDN 与本地回退。 [分组入口](../Assets/Scripts/Game/Visual/DeferredGameAssets.cs#L12-L35) · [构建器](../Assets/Editor/Build/DeferredBundleBuild.cs#L19-L40) · [资源下载](../Assets/Scripts/Game/Visual/DeferredGameAssets.cs#L116-L143)
2. 主菜单按钮照常打开 `StageSelectUI`。在 `SelectChapter(1)` 沿用第二章的协程模式执行 `Ensure(ChapterOneMap)`。等待时显示纸底和加载提示，页面关闭或切章后忽略过期结果。成功时重新给 `_ch1PlateImage.sprite` 赋值、刷新底图显隐和节点，并保留当前关卡选择。失败后清除请求状态以便重试。`BuildUI` 首次读取可能返回空，现有 `InkUiKitAssets.GetSprite` 已允许分包在加载后重新读取。 [主菜单入口](../Assets/Scripts/UI/Menu/MainMenuUI.cs#L487-L491) · [底图创建](../Assets/Scripts/UI/Menu/StageSelectUI.cs#L177-L185) · [选章与回填](../Assets/Scripts/UI/Menu/StageSelectUI.cs#L474-L543) · [节点回退](../Assets/Scripts/UI/Menu/StageSelectUI.cs#L553-L583) · [缓存重试](../Assets/Scripts/UI/Common/InkUiKitAssets.cs#L16-L45)
3. 若还需迁出 `bg1-far.png`，让天赋、成就、流派三个入口及第一章选关回退都先等待同一组。主菜单首屏用到的 `plate-menu-v2` 单独评估尺寸。 [天赋页](../Assets/Scripts/UI/Menu/TalentTreeUI.cs#L192-L199) · [成就页](../Assets/Scripts/UI/Menu/AchievementUI.cs#L108-L116) · [流派页](../Assets/Scripts/UI/Menu/StyleScrollUI.cs#L140-L149) · [主菜单首屏](../Assets/Scripts/UI/Menu/MainMenuUI.cs#L110-L119)

## 按预期节省字节排序

构建日志没有逐资源压缩字节数。对纹理等导入大小取 **65%–100%** 做敏感性估算，按区间中点排序。65% 接近上轮首资源与用户资产统计的整体比值，100% 表示无额外压缩，两者均为预算情景参数。本地随包交付的迁移资源仍计入完整目录。

| 顺序 | 动作 | 首资源估算减少（字节） | 完整目录影响 |
| --- | --- | ---: | --- |
| 1 | 迁出 19 张遗留图和两份音效说明 | 1,627,126–2,503,271 | 同量级减少 |
| 2 | 第一章 7 张选关图延迟到进页加载 | 1,048,852–1,613,619 | 需计入新分包实际大小 |
| 3 | 删除思源宋体并换入扩充的马善政 | 787,164–1,077,379 | 同量级减少 |
| 4 | 可选，共用的 `bg1-far.png` 按页加载 | 约 287,939–442,982 | 需计入新分包实际大小 |
| 5 | 可选，统一主菜单立绘回退地址 | 最多约 136,704 | 需确认容器现有去重情况，暂不计入预算 |
| 6 | 待确认，成组迁出旧模板和依赖 | 约 31,483–48,435 | 同量级减少，暂不计入预算 |

两份思源宋体 OTF 共 **2,796,968 字节**，马善政 TTF 从 641,460 增至 2,839,220 字节，净减 **599,208 源字节**，许可文件另计。对四个 Git 字体文件分别用 .NET `BrotliStream` 压缩，以 `Optimal` 和 `SmallestSize` 得到的字体净差分别为 1,077,379 和 787,164 字节。用作边际估算时，换字体后的首资源约 **8,890,634–9,180,849 字节**。只删思源、保留旧马善政的对照估算为 7,522,230–7,896,873 字节。Unity 的序列化和内层压缩仍会影响实际差值。 [字体替换记录](wechat-package-baseline.md#分包与继续压缩)

前三项执行后，首资源约 **4.77–6.50 MB**。若第一章新包本地随包发放，按迁移前后字节近似相等计算，完整目录约 **30.01–31.17 MB**，尚需复测。已有 `battle-ui` 和 `animation-legacy` 实测分别为 2,590,462 和 2,360,860 字节。按现有方案仅从 CDN 发放会减本地配送体积，若整包目标覆盖所有按需下载，则仍需减少实际内容字节。现有估算以原生 WebGL 为基准，微信转换后应按同口径实测。 [上轮实测及 CDN 口径](wechat-package-baseline.md#优化版实测)
