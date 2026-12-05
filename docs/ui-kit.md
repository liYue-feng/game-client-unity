# UI 素材包导入说明

本包图片以协调方提供的 48 张 Max JOJO relay / gpt-image-2 原图为来源。处理脚本以 `F:\ui-concepts\uikit-raw\` 为唯一输入，避免把已处理图误当原图。处理脚本 `tools/art/process_uikit.py` 按用途处理三类图。白底公式按 `alpha = 1 - min(R,G,B)/255` 计算，前景颜色按 alpha 反推。背景和小景不做色板硬映射或阈值裁切，保留连续 alpha 与原图颜色。地图墨层与宣纸底色按正片叠底公式合成，输出不透明图。UI 先反乘去白底，再仅对非透明像素映射规范色板，白色区域保持透明。宣纸平铺素材为 `SourceArt/Backgrounds/paper-tile.png`。UI 素材仅对非透明像素映射固定色板。原始图和提示词清单位于 `F:\ui-concepts\uikit-raw\` 与 `F:\ui-concepts\uikit-jobs.json`。

## Unity 通用导入

Texture Type 设为 Sprite (2D and UI)，Filter Mode 设为 Bilinear，Wrap Mode 设为 Clamp，关闭 Generate Mip Maps。UI 笔触建议使用透明混合，保持原图纵横比。九宫格边界按下表的像素值填写 Left、Right、Top、Bottom，数值以最终 PNG 左下为原点的 Unity border 顺序表达。所有图已裁除白色外边距，边界是按笔触端头或轴端保留区估定，集成时可按实际布局微调。

## UI 素材

按钮对应 sheet-A 的主菜单和 HUD。浓墨主按钮两变体、朱砂主按钮、淡墨下划线两变体、按下墨晕分别为 `btn-ink-a/b`、`btn-vermilion`、`btn-sub-a/b`、`btn-press`，位于 `SourceArt/UIKit/buttons/`。按钮最终尺寸见 manifest。按钮的九宫格边界 L/R/T/B 逐项登记在 manifest 与 prompt-catalog 的 `border_lrtb` 字段。UI 白底透明度按白底反乘公式生成，未达到纯黑阈值的颜色仅用于色板映射，Alpha 保持不变。

血条和气条位于 bars，分别用于战斗 HUD 的槽、生命、气与经验显示。四张最终尺寸见 manifest，九宫格边界逐项登记在 `border_lrtb`。

卷轴与面板位于 panels。横卷轴用于选关标题和章节标题，木轴端保留区、竖挂轴、装裱面板与撕边纸面板的边界逐项登记在 `border_lrtb`，横轴端头按 96 px 保留。

标题框与波次框位于 frames，边界逐项登记在 `border_lrtb`。空白方、圆、椭圆印底位于 seals，用作等级、通关与结算印记，保持比例显示，禁止将文字烘焙进图。

虚拟摇杆底与摇杆头、角色头像墨圈和三种技能墨圈位于 hud。对应技能依次为刀光、旋涡、身法。暂停与状态图样根据 sheet-A 的印章式 HUD 组合排布。

未解锁封条、回锋返回笔触、选中墨晕位于 nav。它们分别替代挂锁、箭头并标记当前选项。

## 背景、地图与角色补图

六张背景分别位于 `SourceArt/Backgrounds/ch1/` 和 `ch2/`，far、mid、near 三层独立透明 PNG，按照远中近顺序叠放并以不同速度横向滚动。第 1 章为竹林瀑布，第 2 章为雨夜古寺。地图长卷位于 `SourceArt/Maps/`，十张节点小景位于 `vignettes/`。敌人重画素材位于 `SourceArt/Generated/Characters/`。

背景层、小景和敌人重画图通过连续 alpha 保留柔和透明边缘，地图长卷将同一透明墨层合成在纸色底上。背景远景、近景的 alpha 作为视差叠加通道。地图节点留白区域叠加 Unity 节点组件。地图、小景与敌人重画图的色板 lint 比例写入 manifest，并以 `warning_only` 标记为非阻断警告，不自动改色。宣纸平铺底图为 512×512 的 `SourceArt/Backgrounds/paper-tile.png`，四边像素可无缝衔接。

## 字体

大标题、章节名、胜利与落败使用志莽行书 ZhiMangXing。按钮、关卡名和卷轴标题使用马善政楷书 MaShanZheng。正文、数值和说明使用思源宋体。两款书法字体缺少“·”等标点，遇到缺字时单独回退到思源宋体。字体文件及 SIL OFL 1.1 许可证位于 `F:\ui-concepts\fonts\`，发行包按实际用字制作字体子集。

## 目检记录

每次运行处理脚本会更新 UI、背景、地图、小景与敌人图五张宣纸底对照板，位于 `SourceArt/Review/uikit-*.png`。逐张核查规范第 3、9、11 节，重点检查中式建筑与器物、鸟居及和风纹样、伪字、挂锁、箭头、多余人物、白边和透明脏边。自动脚本可检查文件、尺寸和透明通道，图像内容禁用项仍需人工复核。
