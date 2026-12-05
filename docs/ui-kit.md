# UI 素材包导入说明

本包图片以协调方提供的 48 张 Max JOJO relay / gpt-image-2 原图为来源。处理脚本 `tools/art/process_uikit.py` 对白底执行反乘式去背和规范色板映射。背景与面板叠加统一宣纸底色，背景层保留透明区域以支持视差。原始图和提示词清单位于 `F:\ui-concepts\uikit-raw\` 与 `F:\ui-concepts\uikit-jobs.json`。

## Unity 通用导入

Texture Type 设为 Sprite (2D and UI)，Filter Mode 设为 Bilinear，Wrap Mode 设为 Clamp，关闭 Generate Mip Maps。UI 笔触建议使用透明混合，保持原图纵横比。九宫格边界按下表的像素值填写 Left、Right、Top、Bottom，数值以最终 PNG 左下为原点的 Unity border 顺序表达。所有图已裁除白色外边距，边界是按笔触端头或轴端保留区估定，集成时可按实际布局微调。

## UI 素材

按钮对应 sheet-A 的主菜单和 HUD。浓墨主按钮两变体、朱砂主按钮、淡墨下划线两变体、按下墨晕分别为 `btn-ink-a/b`、`btn-vermilion`、`btn-sub-a/b`、`btn-press`，位于 `SourceArt/UIKit/buttons/`。按钮建议尺寸 768×192，九宫格边界 L/R/T/B 为 192/192/48/48。

血条和气条位于 bars，分别用于战斗 HUD 的槽、生命、气与经验显示。四张建议显示高度 32 px，边界 64/64/8/8。

卷轴与面板位于 panels。横卷轴用于选关标题和章节标题，木轴端保留区按 96 px 设置，边界 96/96/0/0。竖挂轴建议边界 0/0/96/96。装裱面板与撕边纸面板用于 sheet-B 翻阅型界面，边界分别为 96/96/96/96 与 48/48/48/48。

标题框与波次框位于 frames，边界 96/96/32/32。空白方、圆、椭圆印底位于 seals，用作等级、通关与结算印记，保持比例显示，禁止将文字烘焙进图。

虚拟摇杆底与摇杆头、角色头像墨圈和三种技能墨圈位于 hud。对应技能依次为刀光、旋涡、身法。暂停与状态图样根据 sheet-A 的印章式 HUD 组合排布。

未解锁封条、回锋返回笔触、选中墨晕位于 nav。它们分别替代挂锁、箭头并标记当前选项。

## 背景、地图与角色补图

六张背景分别位于 `SourceArt/Backgrounds/ch1/` 和 `ch2/`，far、mid、near 三层独立透明 PNG，按照远中近顺序叠放并以不同速度横向滚动。第 1 章为竹林瀑布，第 2 章为雨夜古寺。地图长卷位于 `SourceArt/Maps/`，十张节点小景位于 `vignettes/`。敌人重画素材位于 `SourceArt/Generated/Characters/`。

背景层处理后尺寸沿用各自内容包围框，透明区域保留。小景和场景中的赭石、朱砂少量点缀按色板保留。地图节点留白区域叠加 Unity 节点组件。

## 字体

大标题、章节名、胜利与落败使用志莽行书 ZhiMangXing。按钮、关卡名和卷轴标题使用马善政楷书 MaShanZheng。正文、数值和说明使用思源宋体。两款书法字体缺少“·”等标点，遇到缺字时单独回退到思源宋体。字体文件及 SIL OFL 1.1 许可证位于 `F:\ui-concepts\fonts\`，发行包按实际用字制作字体子集。

## 目检记录

对照板位于 `SourceArt/Review/uikit-*.png`。逐张核查规范第 3、9、11 节，重点检查中式建筑与器物、鸟居及和风纹样、伪字、挂锁、箭头、多余人物、白边和透明脏边。自动脚本可检查文件、尺寸和透明通道，图像内容禁用项仍需人工复核。
