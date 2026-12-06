# 战斗 HUD 可读性与毛笔字体

四类进度条保留原来的布局和数值绑定。宣纸笔腹把朱砂血条、浓墨气条、赭石修为条和首领血条从战场底图中分离；即使修为为零，也能看到完整纸槽。摇杆待机为 0.53 的宣纸晕染，按下提到 0.60，松手恢复；固定摇杆与左半屏浮动摇杆共用笔触样式，不增加触点命中范围。右下「斩／绝／闪」仍用原图标与同一输入路由，加深墨圈并提高宣纸底的遮挡度。

## 字体来源与重建

- `Body`、`BodyBold` 和 `Calligraphy` 共用马善政楷书；正文基准 18px，不叠加伪粗体。`HeroTitle` 保留志莽行书，缺字时回退楷书。
- 以 `F:\ui-concepts\fonts\MaShanZheng-Regular.ttf` 为主，沿用 [马善政 OFL](../Assets/Fonts/Calligraphy/MaShanZheng-OFL.txt)。主字体缺的「啰」「瞭」及少数标点／符号，共九个字形，取自 [霞鹜文楷 v1.530](https://github.com/lxgw/LxgwWenKai/releases/tag/v1.530) 的 Regular 版，仅移入指定轮廓，不引入整套回退字体。参见 [霞鹜文楷 OFL](../Assets/Fonts/Calligraphy/LXGWWenKai-OFL.txt) 与 [子集清单](../Assets/Fonts/Calligraphy/subset-report.json) 中的完整码点、来源哈希。
- 3500 字取自《通用规范汉字表》一级，[字表转录来源](https://github.com/shengdoushi/common-standard-chinese-characters-table/blob/master/level-1.txt)。合并工程 C# 字面量、序列化资源、配置和表格文字，再加入可打印 ASCII。EditMode 直接读随包 TTF 的 Unicode `cmap`，不让系统回退字体掩盖缺字。
- 马善政子集包含 **3,632 个码点**，文件 **2,839,220 字节**。删除两份思源宋体后，三份受影响字体合计净减 599,208 字节（资源原始字节数，不是微信最终压缩包大小）；志莽行书文件未改动。

用 fonttools 4.69.1 重建（示例在 PowerShell 中执行）：

```powershell
py -3 -I tools/fonts/subset_calligraphy_fonts.py --source-dir 'F:\ui-concepts\fonts' --supplement '<下载目录>\LXGWWenKai-Regular.ttf' --supplement-ofl '<下载目录>\OFL.txt'
```

## 验收方法

- `UiOneToOneAcceptanceTests` 在两章分别渲染 1920×1080，四条置于相同的 62% 进度；在填充笔腹内取三处样本，与填充盒上、下各 8 像素的相邻背景分别比较，取最小亮度差（0–100 刻度）。宣纸是条填充与场景之间的实际相邻背景；没有读取纹理源文件来代替渲染。日志 `Logs/hud-bar-contrast.csv`。
- 外部规格验收：`py -3 -I F:\ui-concepts\accept_5pct.py <worktree>\Logs --player-height 29.84`。
- `py -3 -I tools/art/build_hud_readability_compare.py` 从 `Logs/Before` 和 `Logs` 的 1920×1080 原图排成 [前后对比拼图](hud-readability-compare.png)。两章战斗行来自同一像素验收夹具，未对画面调色或修图。

## 截图和像素结果

| 生产底图 | 血条 | 气条 | 修为条 | 首领血条 |
| --- | ---: | ---: | ---: | ---: |
| 第一章（关卡 1） | 59.82 | 76.18 | 50.35 | 55.26 |
| 第二章（关卡 6） | 59.82 | 76.18 | 50.35 | 55.26 |

上表为填充与相邻宣纸底的亮度差，八组均 ≥35 个百分点。外部 5% 验收通过：布局最大偏差 1.5%，色调最大偏差 4.6 个百分点；主角画面高度为 29.8%（基准 29.6%）。对应报告为 `Logs/accept-5pct-report.md`。

已目检七组对比图：两章战斗的四条进度、左下摇杆和右下斩绝闪均可辨认；主菜单、选关、胜利、天赋和设置画面无明显文字裁切或重叠。另检查了第二章选关、落败、流派画面。这里的截图是 Unity 桌面图形批处理产物，不代替微信真机触摸验证。

## 回归结果

- 定向 PlayMode 7/7：`UiOneToOneAcceptanceTests` 六项及移动端证据用例一项；覆盖纸底按下／松手、固定摇杆接线和待机不叠加浮动圈（`Logs/hud-final-focused.xml`）。
- 全量 EditMode 435/435（`Logs/hud-final-editmode.xml`）；常规全量 PlayMode 133 通过、0 失败、5 个 opt-in 跳过（两项战斗校准／诊断、三项真实后端联调；`Logs/hud-final-playmode.xml`）。
- `Test-UnityAssetIntegrity.ps1` 检查实际项目通过，验证器 Pester 测试 8/8。
