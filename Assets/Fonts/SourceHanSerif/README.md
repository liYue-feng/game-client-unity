# 思源宋体（Source Han Serif CN）来源与子集化说明

## 官方来源与授权信息

- **字体名称**：思源宋体（Source Han Serif CN，简体中文区域子集 OTF）
- **版权与上游仓库**：Adobe (`https://github.com/adobe-fonts/source-han-serif`)
- **正式版本**：`2.003R`（Release 页面：`https://github.com/adobe-fonts/source-han-serif/releases/tag/2.003R`）
- **官方下载链接**：`https://github.com/adobe-fonts/source-han-serif/releases/download/2.003R/14_SourceHanSerifCN.zip`
- **许可证**：SIL Open Font License 1.1（允许商用、游戏内嵌与子集化分发；全文见本目录 [LICENSE.txt](LICENSE.txt)）
- **获取日期**：2026-12-05

### 原始文件校验（SHA-256）

| 文件 | 大小（字节） | SHA-256 |
| --- | ---: | --- |
| `14_SourceHanSerifCN.zip` | 68,961,106 | `aa3f9134809de83bb2add0bd965e61421772ce2fd8628fe98516b77c93e1d819` |
| `LICENSE.txt` | 4,463 | `9ff5bb567e1b92c801fc1069e5fbf992ff8efccacb9db94e5959a5b3ba9bb903` |
| `SubsetOTF/CN/SourceHanSerifCN-Regular.otf` | 11,626,108 | `3754ea669c530e2473354f8f6d9f79680a44d7e26ec7d00eeabee4a7e0753c5d` |
| `SubsetOTF/CN/SourceHanSerifCN-Bold.otf` | 12,094,680 | `4ee555ae58b3d22f6a95c2c494f2c36b7cccfc1d2224635f6461a03756f0e3c1` |

## 字重选型说明

本项目采用 **双字重方案（Regular + Bold）**：

- **Regular (`SourceHanSerifCN-Regular.otf`)**：正文、说明、数值、输入框、状态提示与列表条目，保证 14px–28px 小字号笔画清晰锐利。
- **Bold (`SourceHanSerifCN-Bold.otf`)**：主菜单大标题（如“剑”）、结算/升级/设置/排行榜/暂停等面板标题、水墨按钮、战斗 HUD 醒目标签与伤害飘字。相比 SemiBold，Bold 与 Regular 的层级对比更鲜明，契合水墨武侠的墨韵标题质感，且可避免 Unity 伪粗体（Faux Bold）导致的发虚失真。

## 微信小游戏包体子集化

运行时字体位于 `Assets/Resources/Fonts/SourceHanSerif/`，本目录仅保留许可证、来源说明及字符集清单，不打入 `Resources` 运行包。

子集化工具：`tools/fonts/subset_source_han_serif.py`（基于开源 `fontTools` / `pyftsubset`）。

### 字符集范围

- **GB2312 一级常用汉字**：3,755 字（16–55 区完整一级汉字）
- **可打印 ASCII**：95 字符（`U+0020`–`U+007E`）
- **常用中文标点及 UI 符号**：87 字符
- **水墨武侠领域二级扩展字**：28 字（含 `赭`、`砚`、`篆`、`煞`、`罡`、`诀`、`箓`、`噬`、`铠`、`傀`、`儡`、`魑`、`魅`、`魍`、`魉` 等）
- **项目实际字符扫描合并**：自动扫描 `Assets/` 下全部 `.cs`（含 `\uXXXX` Unicode 转义）、`.prefab`、`.asset`、`.unity`，额外补入一级字库之外的项目用字（如 `渲`、`筝`、`罡`、`茗`、`阈`）
- **合并字符总数**：3,972（原字体实际覆盖 3,965；仅 6 个不在思源宋体内的 emoji/特殊符号跳过）

### 子集化前后体积对比

| 资产路径 | 原始大小 | 子集化后大小 | 压缩率 | 字形数 | 子集文件 SHA-256 |
| --- | ---: | ---: | ---: | ---: | --- |
| `Assets/Resources/Fonts/SourceHanSerif/SourceHanSerifCN-Regular.otf` | 11,626,108 B (11.09 MB) | 1,377,908 B (1.31 MB) | -88.15% | 31,058 -> 4,024 | `72f7c123558ecf8de9ef0f39992f1768fce29869483b90335e1bbcc35d678cac` |
| `Assets/Resources/Fonts/SourceHanSerif/SourceHanSerifCN-Bold.otf` | 12,094,680 B (11.53 MB) | 1,419,060 B (1.35 MB) | -88.27% | 31,058 -> 4,024 | `395be858633844348705ca5018c761d7ef300379f90200e190a7f012dab82671` |
| **合计** | **23,720,788 B (22.62 MB)** | **2,796,968 B (2.67 MB)** | **-88.21%** | — | — |

## 重新生成子集字体

```powershell
python tools/fonts/subset_source_han_serif.py --download --weights Regular Bold `
  --charset-out Assets/Fonts/SourceHanSerif/charset.txt `
  --report-out Assets/Fonts/SourceHanSerif/subset-report.json
```

如本地已缓存官方 `14_SourceHanSerifCN.zip`，可将 `--download` 替换为 `--zip-path <path-to-14_SourceHanSerifCN.zip>`。
