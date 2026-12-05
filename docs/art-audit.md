# 《剑》现有美术资源审计

日期：2026-12-05。分支：`liyuefeng/grok-art-pipeline`。规范：`docs/art-direction.md`（从任务给定的原文原样复制，未改字）。

本轮只改了美术资源、对应 `.meta` 的过滤模式、`tools/art/`、`SourceArt/` 和 `docs/`。没有改 `Assets/Scripts/`，没有改 UI Prefab 和字体，没有碰 `Assets/Resources/VFX/`、`SourceArt/Generated/VFX/`、`tools/art/maxjojo_image.py`。没有调用生图接口。运行时贴图只后处理了一次。纸纹叠加不是幂等的，不能再对同一批图跑第二遍。

## 1. 工具与参数

| 脚本 | 作用 |
|---|---|
| `tools/art/ink_postprocess.py` | 白底反乘、色板映射、宣纸、墨边、预设、把 Point 改成 Bilinear |
| `tools/art/ink_lint.py` | 色板外、高饱和、朱砂、洋红或白边、脏边、疑似高光、同角色帧偏差 |
| `tools/art/contact_sheet.py` | 把一批 PNG 拼到宣纸底上并标注相对路径 |
| `tools/art/tests/test_ink_postprocess.py` | 11 个测试 |
| `tools/art/tests/test_ink_lint.py` | 5 个测试 |
| `tools/art/tests/test_contact_sheet.py` | 2 个测试 |
| `tools/art/tests/InkPipeline.Tests.ps1` | 用 Pester 跑上面三组 unittest |

宣纸：`SourceArt/Shared/paper.png`，`generate_paper(size=256, seed=20261205)`，可平铺。所有资源 `PAPER_SCALE = 1`（1 个资源像素对 1 个纸纹像素）。叠加量是相对这张纸自身平均色的零均值偏差，透明像素不铺纸。

预设（色板强度 / 纸纹强度 / 墨边强度 / 白底截止）：

| 预设 | palette | paper | edge | cutoff | 本次用于 |
|---|---:|---:|---:|---:|---|
| character | 1.0 | 0.18 | 0.16 | 16 | 战斗条、角色、敌人 |
| effect | 1.0 | 0.10 | 0.10 | 12 | `Sprites/Items/` |
| background | 1.0 | 0.24 | 0.08 | 10 | `Sprites/Environment/`、`TitleCharacter.png` |
| ui | 1.0 | 0.14 | 0.12 | 14 | `Sprites/UI/` |

色板十个色值和 agy 字体分支的 `ShuiMoPalette` 相同：焦墨 `InkBlack #1A1917`、浓墨 `InkDeep #2E2B28`、重墨 `InkMedium #4A4642`、淡墨 `InkLight #8A857E`、清墨 `InkPale #C9C3B8`、宣纸 `RicePaper #F2ECE0`、旧纸 `AgedPaper #E6DDCB`、朱砂 `Vermillion #B8322A`、赭石 `BurntSienna #9C6B3C`、花青 `FlowerBlue #3D5A6C`。该文件里的 `Indigo` 与花青同值。`Gamboge` 与赭石同值。`InkPurple`、`JadeGreen` 是调和色，不进后处理色板。agy 已把水墨贴图改成 Bilinear，本分支的 40 个 Point 也已改成 Bilinear，两边一致。

色板映射按明度在焦墨、浓墨、重墨、淡墨、清墨、宣纸之间连续插值，不量化成色块。朱砂、赭石、花青沿各自明度走向保留。绿和毒色收到花青。白底反乘只留给以后的白底新图。朱砂必须用白底原图的绝对色差判断（红通道比绿、蓝高出 50 以上），不能用反推还原后的颜色比例。浓墨里轻微偏暖的噪声（例如原图 12,8,8，或近白的 220,200,196）反推后会变成纯红，再按比例就会被涂成朱砂噪点。这次运行时图已经是透明精灵或满幅插画，使用 `--matte none`，没有走白底反乘，所以没有按这个坑重跑。纸纹不是幂等的，不能再叠一次。

`ink_lint.py` 阈值（小于等于通过值算通过，小于等于警告值算警告，其余不通过）。占比相对 alpha≥128 的像素，脏边相对 alpha>0 的像素。

| 指标 | 通过 | 警告 |
|---|---:|---:|
| 色板外（到墨坡或颜料曲线的距离 > 32） | 0.08 | 0.20 |
| 高饱和且不在色板上（饱和度 > 0.62） | 0.02 | 0.08 |
| 朱砂 | 0.05 | 0.08 |
| 洋红或白边 | 0.00 | 0.005 |
| 半透明脏边 | 0.012 | 0.04 |
| 疑似高光（亮度 > 0.90、饱和度 < 0.12，且旁边有深色） | 0.008 | 0.03 |
| 线宽变异系数 | 0.25 | 0.55 |
| 内容高度变异系数（Die 不参与） | 0.15 | 0.30 |

退出码：有不通过为 1；`--strict` 时警告也是 1。朱砂 5% 是单张贴图指标。纯色血条会不通过，合成到画面里是否超过 5% 要看占屏，不能只看这张条。

高光指标有一个已知偏差：宣纸 `#F2ECE0` 自身亮度约 0.93、饱和度约 0.07，贴着焦墨就会被算进高光。它不区分「小块反光」和「大块留白」。后处理后玩家浅色剑刃和近纸色的面积会把这个数抬高。眼看对照板才是结论。

线宽用的是不透明面积除以周长。挥砍、死亡把身形拉宽时，变异系数会警告，这不等于线条有提按。

满幅底图（透明采样不足 5%，含没有 alpha 的 RGB）不进角色帧组。三张洋红键原图因此不再和透明剪影比线宽。

导入：40 个 `.meta` 只把 `filterMode: 0` 改成 `1`（Bilinear）。`git diff` 里没有别的 meta 行。mipmap 本来就是关的，wrap 本来就是 Clamp。PPU 没改：40 张是 64（战斗、角色、敌人、物品、地块和墙），18 张是 100（UI 和环境背景）。`Assets/Editor/CombatAssetGenerator.cs` 和 `CombatArtAndPrefabBuilder.cs` 仍会把一部分导入写成 Point。以后若重跑生成器，会把这次的 Bilinear 盖回去。按任务边界没有改这些 C#。

## 2. 对照板

替换前（网格 4 列，缩略图不超过原图，标签用微软雅黑和相对路径）：

- `SourceArt/Review/before-combat-player.png`
- `SourceArt/Review/before-combat-enemies.png`
- `SourceArt/Review/before-sprites-actors.png`
- `SourceArt/Review/before-items.png`
- `SourceArt/Review/before-environment.png`
- `SourceArt/Review/before-ui.png`
- `SourceArt/Review/before-ai-anchors.png`
- `SourceArt/Review/before-aires.png`

替换后：

- `SourceArt/Review/after-combat-player.png`
- `SourceArt/Review/after-combat-enemies.png`
- `SourceArt/Review/after-sprites-actors.png`
- `SourceArt/Review/after-items.png`
- `SourceArt/Review/after-environment.png`
- `SourceArt/Review/after-ui.png`

检查 JSON：

- `SourceArt/Review/lint-before-resources.json`：通过 19，警告 11，不通过 29
- `SourceArt/Review/lint-after-resources.json`：通过 19，警告 13，不通过 27
- `SourceArt/Review/lint-before-generated.json`：通过 1，警告 1，不通过 6；角色组为空
- `SourceArt/Review/lint-before-aires.json`：通过 2，警告 1，不通过 1

以上八张替换前、六张替换后都打开看过，不是只看统计。

## 3. 规范第 3 节逐条

1. 塑料或金属高光。玩家剑刃仍有一条浅色反光。标题图的水面和雨丝仍发亮。AI 锚点的剑和眼睛仍有高光。经验晶体的金色高光被收成赭石浅面，菱形晶体还在。后处理没有去掉高光的形状。
2. 霓虹、发光、闪光点。毒绿、经验金、体力蓝、弓手绿袍、Boss 橙裂纹的色值已经收到花青、赭石或墨。弹反成功仍是放射几何星，只是从金色变成赭石和朱砂。受击帧仍是全身红点。
3. 3D 体积和写实光影。标题图和三张 AI 形象仍有体积光和光滑的脸。代码绘制的角色是扁的硬边像素，没有写实光影，也没有用墨色浓淡表现体积。
4. 无意义噪点。纸纹是同一张、同一缩放的宣纸，不是随机脏点。浅色天空上纸纹能看出来。代码图本身没有笔触纹理。
5. 过于对称、居中呆板。UI 图标是正圆徽章，按钮和面板是圆角矩形，条是规整圆角胶囊。环境地面是重复窗格，墙是重复竖条。
6. 乱码、伪汉字、伪印章。对照板上没有乱码文字。印章图标只是一个方框符号，不是可读篆刻，也没有伪字。
7. 手指、兵器、肢体。代码精灵的手是色块，看不出多指；剑形没有扭曲。这是像素简化。AI 锚点在对照板上没有明显的多指或粘连，但不能当作已经合格的水墨原画。
8. 同一角色线宽和比例。五名角色的帧组尺寸变异系数都在通过线以内（约 0.12 到 0.14）。线宽变异系数：玩家 0.245 通过，弓手 0.260、Boss 0.289、精英 0.325、杂兵 0.250，后四者为警告。眼看线条仍然是均匀细线，没有提按和飞白。警告主要来自身形变化。
9. 不同来源风格不统一。现在至少三套画法叠在一起：代码像素剪影、标题水墨插画、AI 锚点（体积光、描边、洋红键）。纸纹只能让运行时图的底色靠近，盖不住笔法差别。agy 分支 `22c34c6` 的战斗截图 `Logs/font-battle-hud-evidence.png` 里，玩家是黑衣水墨 Q 版，右边的杂兵是蓝灰制服加黄肤色，写实配色，和玩家不是同一支笔。弓手、精英、Boss 也要按玩家锚点收成同一画风，不能各画各的。
10. 洋红边、白边、脏边。三张 `anchor-high.png` 仍是洋红底，色边占比 0.58 到 0.83。运行时图没有新的洋红边。`InkSlash` 的白边和脏边已被映射收掉。经验条和体力条原来约 0.16 的圆角脏边已降到通过。

笔意单独说：代码绘制的角色、敌人、物品、环境和 UI 都像矢量图或硬边像素图。线条没有提按，边缘没有枯笔。Bilinear 会让这些硬边在缩放时稍微发糊，这是规范要求的过滤，也说明这批图需要重画成软边水墨，而不是继续当像素图用。

### 战斗实机画面

打开过 agy 字体分支的战斗截图 `C:\Users\admin\orca\workspaces\game-client-unity\agy-unity-art\Logs\font-battle-hud-evidence.png`。画面是第 1 波，玩家在中，杂兵在右。

背景几乎是空白宣纸。相机清屏色是 `ShuiMoPalette.RicePaper`，场景里没有远山、竹林或近景。`Sprites/Environment/` 里虽有 `BG_FarMountains`、`BG_MidForest`、`BG_NearGround`、`BG_SkyGradient`，这张实机画面里看不见。第 1 章是竹林，现在不像竹林。

地面是一条横贯画面的模糊浅色带。它不是贴图文件，而是 `BattleSceneSetup.CreateGround` 在运行时调用 `PlaceholderSpriteFactory.InkGroundSprite`：宽 30×高 1 世界单位，按 100 PPU 生成 3000×100 的纹理，底色旧纸，再用 Perlin 噪声做一点明暗，顶部 20% 加一条渐变。Bilinear 一放，看起来就是程序渐变，没有毛笔皴擦。

处理方案：重画远、中、近三层，并换成可平铺的地面笔触。见第 6 节第 2 项。本轮不改 `Assets/Scripts/`，所以场景还不会自动用上新层。贴图到位后，要把三层接到战斗相机的视差上，并用地面笔触替换 `InkGroundSprite`。

## 4. 分类结论

### 玩家

战斗条和 `Sprites/Characters/Player.png` 仍是 Q 版黑衣细剑像素人。Idle、Run、Attack、Parry、Dash 的色板外比例已降到 0，但高光指标升到 0.034 到 0.079，判定不通过。眼看是浅色剑刃贴着黑衣，加上近纸色被高光规则算进去。HeavyAttack 末端仍有红月牙，朱砂 0.083。Hurt 全身红，朱砂 0.404。ParrySuccess 仍是放射星。Die 的帧间线宽为警告。

后处理能做的颜色收敛已经做了。形状、剑反光、全身受击红、星芒都要重画。

### 敌人

弓手：斗笠和袍子还是像素剪影。绿袍已收成暗墨和花青。Attack、Idle 因为浅色点变成高光警告。Hurt 朱砂 0.330，不通过。

Boss：橙裂纹的色板外比例从约 0.25 到 0.32 降到 0。静态 `Boss.png` 和战斗 Idle 变为通过。Attack、Die 仍因朱砂约 0.05 以上为警告。Hurt 朱砂 0.189。眼看身体仍是暗色像素兽，裂纹和眼睛像在发光，不是枯笔。

精英：红披风和甲仍是平板矢量。Attack 朱砂 0.122，Idle 0.090，Hurt 0.264，静态图 0.089，都不通过。披风是整片朱砂，和受击全身红分不清。建议披风改墨，只在纹样上留一点朱砂。

杂兵：蓝灰像素兵，脸上偏黄。实机截图里这套蓝灰加黄和玩家的黑衣水墨 Q 版放在一起，风格是裂开的。Attack、Idle、Walk 颜色已通过。Hurt 朱砂 0.242。Die 帧间线宽警告。

四名敌人彼此也不是同一套笔法，和玩家锚点都不是同一套。重画时以 `SourceArt/Generated/Player/anchor-high-alpha.png` 的笔意为准，敌人只改造型和体量，不另起一种上色。

### 物品

Arrow 仍是红箭头，朱砂 0.199，不通过。ArrowDeflected 从青白高饱和收成灰和花青，高光 0.072，仍不通过。ExpCrystal 从金黄收成赭石菱形，色板外从 0.648 降到 0，还留着黑描边和浅面，警告。InkSlash 的白边和脏边已清，高光警告。InkBolt、InkStrike、InkSwirl 仍是锥形、竖条和圆环，其中 InkBolt 为高光警告，后两张颜色通过。形状都要重画成笔触，颜色方向可以留。

### 环境

六张颜色全部通过。眼看远山是分层平涂，竹是几何杆，近地是一条，天空是浅渐变加现在能看见的纸纹，地面是窗格，墙是竖条。没有笔墨。地块和墙是 256×64、`spriteMode` 多切片。重画必须保持现在的格子像素位置，只换笔触，否则关卡切片会错。这些文件目前没有出现在战斗实机画面里。战斗里看见的模糊地面是运行时 Perlin 条，不是 `BG_NearGround.png`。两处都要改成笔触，不能只改其中一张。

### UI

Prefab 和字体没动。图标仍是圆环里放符号：刀、血、毒、印、剑。毒绿已变花青水滴，金印已变赭石，圆环还在。圆环里的浅底被高光指标打到约 0.18，那是留白形状，不是金属高光，但画法违反第 6 节（要毛笔笔触，不要扁平圆徽章）。

经验条从全金变成赭石并通过。体力条的脏边已通过，填充方向是花青。血条整张都是朱砂，单图指标 1.0，不通过；作为血量填充可以保留朱砂，5% 约束的是整个画面，不是这一张填充图。按钮仍是圆角矩形，Hover 有红边（朱砂 0.192），Normal 浅底被算成高光。面板仍是圆角方块。Lobby 和 MainMenu 两张 960×540 颜色通过，仍是灰墨山竹的平涂，不是笔触。

### 标题与 AI 原件

`TitleCharacter.png` 处理后仍是那张武者对决插画，只是更暖、带了一点纸纹。高光 0.015，警告。水面、雨、光滑的脸还在。它和 `AiRes/Q版水墨武者对决.png` 在替换前是同一份文件。AiRes 原件没有覆盖。

`SourceArt/Generated/{Player,Archer,Boss}/anchor-high.png` 仍是洋红键，不通过。对应的 `anchor-high-alpha.png` 没有洋红：玩家色板外 0.195 为警告，弓手 0.204、Boss 0.451 为不通过，都还有均匀描边和高光。Elite、Grunt 的 `anchor-procedural.png` 是程序图，不是这三张 AI 形象。精英朱砂 0.085 不通过，杂兵颜色通过。这些锚点留着当重画参考，不覆盖。

AiRes 四张都不是运行时贴图，除了对决图被拷进标题。颜色上幽灵和黑衣小剑客通过，对决图警告，迷你僵尸色板外 0.346 不通过。眼看仍有白底、烟、剑高光和插画体积。若以后要进游戏，先白底反乘再映射，不要直接当运行时贴图。

## 5. 已经用后处理替换的部分

`Assets/Resources/` 下 59 张 PNG 同路径写回，尺寸都没变。40 个原来是 Point 的 `.meta` 改为 Bilinear。UI 和环境背景里本来就是 Bilinear 的 meta 没有 diff。

已经修好、而且眼看能确认的：

- 色相违规：毒绿、金条、金晶体、青白偏转箭、金印、弓手绿袍、Boss 橙的色值。
- 经验条、体力条的圆角脏边；InkSlash 的白边。
- 同一张宣纸、同一缩放。天空上能看见。
- Point 改成 Bilinear。

没有修好、不要再跑后处理去赌的：受击全身红、精英披风面积、图标圆环、圆角按钮和面板、均匀矢量线、剑和水面和晶体的高光形状、弹反星芒、洋红键原件、三套画法并存。

## 6. 需要 AI 重画的清单

预算 60 美元。这里不估单价。按下面的顺序画，每张先出白底，再跑后处理，再跑 `ink_lint.py` 和对照板。钱不够就停在下一项，不要先画后面的。

生图要求（每一项都加上）：白底，不要洋红键。Q 版水墨。毛笔提按、飞白、枯笔、晕染，不要均匀矢量线，不要像素描边。只用规范第 2 节的色：焦墨 `#1A1917`、浓墨 `#2E2B28`、重墨 `#4A4642`、淡墨 `#8A857E`、清墨 `#C9C3B8`、宣纸 `#F2ECE0`、旧纸 `#E6DDCB`、朱砂 `#B8322A`、赭石 `#9C6B3C`、花青 `#3D5A6C`。不要塑料高光、金属反光、bloom、霓虹、体积光、3D 渲染。同一角色的服饰、五官、线宽在所有帧里一致。画完用 `python -m tools.art.ink_postprocess <文件> --preset <预设> --matte white`，再按规范第 5 节导入。横条精灵每帧留出透明边，不贴格。

1. 玩家全套。参考 `SourceArt/Generated/Player/anchor-high-alpha.png` 的黑衣细剑造型，去掉剑高光和矢量描边。受击只在伤口点朱砂，不要整个人变红。弹反成功改成墨点迸开，不要放射几何星。保持像素和帧数：Attack 384×64 共 6 帧，Dash 256×64 共 4 帧，Die 384×64 共 6 帧，HeavyAttack 384×64 共 6 帧，Hurt 128×64 共 2 帧，Idle 256×64 共 4 帧，Parry 256×64 共 4 帧，ParrySuccess 256×64 共 4 帧，Run 384×64 共 6 帧，静态 `Sprites/Characters/Player.png` 64×64。预设 `character`。这套笔意是后面敌人的唯一标准。
2. 第 1 章竹林的远中近三层，加一条可横铺的地面笔触。实机画面现在只有空白宣纸和一条模糊地面。远景 `BG_FarMountains.png` 1024×256：淡墨远山，留出大块宣纸，不要体积云。中景 `BG_MidForest.png` 1024×256：竹林，杆和叶用焦墨到淡墨，要有飞白，左右能接。近景 `BG_NearGround.png` 1024×128：草、石、土坡，赭石只作土，不要一条直线。天空 `BG_SkyGradient.png` 1024×512：保持几乎空白，只留极淡的晕，纸纹交给后处理。地面另出一张可平铺的笔触条，建议 512×64，横向无缝，用来替换运行时的 Perlin 地面（现为 3000×100 的程序渐变）。三层按远慢、近快做视差。预设 `background`，地面用 `--matte white`。贴图画完后还要接到战斗场景，本轮不改脚本。
3. 四名敌人的战斗条和静态图，全部按玩家锚点的同一画风重画。不要再出现蓝灰制服、黄肤色，也不要弓手绿、精英整片金红、Boss 发光裂纹。杂兵、弓手、精英、Boss 只改身份特征：杂兵小而简，弓手斗笠、袍子用花青加墨，精英披风改墨、甲用一点赭石，Boss 体量更大、暗墨，朱砂只作很小的纹样。条的尺寸不变。弓手和杂兵条高 64：Attack、Die、Idle 各 256×64 共 4 帧，杂兵另有 Walk 256×64 共 4 帧，Hurt 128×64 共 2 帧，静态 64×64。Boss 和精英条高 96：Boss 的 Attack、Die 各 576×96 共 6 帧，Idle 384×96 共 4 帧，Hurt 192×96 共 2 帧，静态 96×96。精英 Attack、Die、Idle 各 384×96 共 4 帧，Hurt 192×96 共 2 帧，静态 96×96。受击只点朱砂。预设 `character`。造型可参考各自锚点，上色和笔意跟玩家，不要把洋红底画进去。
4. 标题 `Sprites/Characters/TitleCharacter.png`，2048×2048。去掉水面高光、雨丝闪光、光滑的脸和体积云。留白要大，人物用墨的浓淡。预设 `background`。`AiRes/Q版水墨武者对决.png` 是同一张画的原件，不要单独再画一版，除非标题构图要改。
5. UI 形状，像素不变，不改 Prefab 布局。图标 64×64 五张：圆环改成毛笔符号，同一线宽，毒用花青，血和危险用少量朱砂，印用赭石，不要 emoji 和扁平徽章。按钮 256×80 两张：旧纸底加不规则墨框，按下是墨晕，不要圆角和阴影。面板 `UI_Panel_Scroll.png` 256×256：旧纸加不规则墨边。三条填充和框保持 256×32，血可以是朱砂，经验和体力分别用赭石和花青，边缘改枯笔，不要圆角胶囊。大厅和主菜单背景 960×540：在现有山竹构图上改成笔墨，不要平涂剪影。预设 `ui`。
6. 物品七张，都是 64×64。箭用少量朱砂做箭羽，箭杆用墨。偏转箭不要青白发光。经验晶体改成墨点或赭石小印，不要宝石高光。四张墨技改成飞白、枯笔和晕开的墨，不要规则圆环和锥形光。预设 `effect`。
7. 地块和墙。`GroundTiles.png`、`WallTiles.png` 保持 256×64 的现有切片格子，并且能够平铺，只把窗格和竖条改成笔墨。预设 `background`。关卡切片位置不能变。
8. 若还要把其余 AiRes 用进游戏：墨色幽灵、迷你僵尸、黑衣小剑客，各 2048×2048 白底。僵尸先把色板外的颜色收掉。剑客去掉剑高光和烟。幽灵可以当墨团参考，但仍要去掉插画光。这三项优先级最低。

## 7. 测试

Python：`python -m unittest` 覆盖 `test_ink_postprocess`、`test_ink_lint`、`test_contact_sheet`、`test_process_combat_art`、`test_validate_combat_art`、`test_build_combat_sheet`、`test_imagegen_budget`、`test_render_combat_prompt`，38 项通过。其中新增白底暖墨噪声不得变成朱砂、真朱砂 184,50,42 必须保留，以及后处理色值和 `ShuiMoPalette` 对齐。

Pester，本轮实跑，合计 33 通过、2 失败：

| 文件 | 结果 |
|---|---|
| `tools/art/tests/InkPipeline.Tests.ps1` | 1 通过（内部现为 18 个 unittest） |
| `tools/validation/UnityAssetIntegrity.Tests.ps1` | 8 通过 |
| `tools/validation/CombatGeneratedAssets.Tests.ps1` | 6 通过 |
| `tools/validation/CombatResourceGapReport.Tests.ps1` | 4 通过 |
| `tools/protobuf/PeerRootResolver.Tests.ps1` | 4 通过 |
| `tools/integration/BackendIntegrationSupport.Tests.ps1` | 4 通过 |
| `tools/protobuf/GeneratedProtocol.Tests.ps1` | 脚本级失败：没有 `C:\Users\admin\orca\workspaces\game-client-unity\game-server-go` |
| `tools/integration/Invoke-A4BackendIntegration.Tests.ps1` | 6 通过，1 失败：同样找不到对端的 `Verify-Protocol.ps1` |

资源完整性脚本通过：SpriteTexture 59，Prefab 12，Scene 3，AudioClip 25，动画、控制器、字体、材质为 0。没有改协议脚本。

Unity 用的是本机 `E:\Unity_App\Editor\Unity.exe`（2022.3.62f2）。文档里的 `D:\Unity_Soft\2022\Editor\Unity.exe` 不存在。工程版本保持 `2022.3.47f1`。62f2 自带的 `com.unity.ugui` 是 1.0.0，工程锁的是 2.0.0。直接打开时解析器去连 `packages.unity.com`，得到 ECONNRESET，测试没开始，并曾把 collab-proxy 改成 2.7.1、textmeshpro 改成 3.0.7。为了能跑测试，只在本地把 ugui 临时写成 1.0.0。跑完后 `Packages/` 和 `ProjectSettings/ProjectVersion.txt`、`ProjectSettings/ProjectSettings.asset` 都已还原，不进提交。

EditMode：`Logs/editmode-art.xml`，301 通过，0 失败。

PlayMode 第一次加了 `-nographics`，在 `BattleEnemyVisualEvidenceTests.CaptureWorldAndBattleHudSynchronous` 里 `Camera.Render` 触发 SIGSEGV，没有写出结果。第二次去掉 `-nographics`：`Logs/playmode-art.xml`，110 项里 105 通过、2 失败、3 跳过。失败是 `ApplicationOfflineStartupTests` 的两个音频用例，`AudioSource` 已被销毁仍去读 clip，和贴图过滤无关。3 个跳过是 `RealBackendOnlineFlowTests`，需要 `GAME_BACKEND_INTEGRATION=1`。没有改测试来掩盖这两项失败。

## 8. 还没做、留给下一轮的事

- 上面第 6 节的重画。竹林三层和地面笔触优先于其余环境。本轮不调用生图，也不改战斗场景脚本。
- 生成器脚本仍写 Point。要让 Bilinear 在重新生成后还在，需要改 `Assets/Editor/`，这超出本轮允许的路径。
- 锚点洋红原件和 AiRes 原件保持不动，作为参考。
- 没有 push，没有合并到 master。
