# VFX 阶段交付报告

## 已完成

- 分支 `liyuefeng/codex-ink-vfx`。首批洋红底刀光与圆环在前次提交 `f27174f`，本轮新增白底处理与服务实现。
- 按日志可确认的累计 HTTP 尝试为 10 次：此前记录 7 次，本轮新增 3 次均因 curl TLS exit 35 失败；此前成功响应为 5 次，其余此前请求中包括 2 次失败。账本实际共有 11 笔预留，每笔 $1.00，逐笔 operation-id 与金额可在 `SourceArt/Generated/budget.json` 查看，预留总额 $11.00、剩余 $9.00。历史中有 1 笔 reserve 被重复 operation-id 拒绝，因此该次没有产生 HTTP 请求；预算仅记录被接受的预留，不代表实际扣费。已知成功调用质量均为 low，每次返回 8192 output image tokens。
- 当前白底贴图经近白透明阈值（min RGB≥248 且通道差≤8）、白底反乘 `alpha=255-min(R,G,B)`、白底色反推、最近色板映射处理。映射目标为焦墨 #1A1917、浓墨 #2E2B28、重墨 #4A4642、淡墨 #8A857E、清墨 #C9C3B8、朱砂 #B8322A。宣纸预览底色 RGB(245,240,228)。
- 进入本轮处理的圆环、命中泼墨、墨滴预览均检查到紫偏像素 0。Unity 水墨贴图导入建议为 Sprite、Bilinear、Clamp、关闭 mipmap。
- 已原样复制 `docs/art-direction.md`，SHA-256 为 `332EBA30F406365801D812B76F74A15707A657986127EEF0E82CA25A8779B7DD`。本批对照板为 `SourceArt/Review/vfx-batch-01-contact-sheet.png`。
- 已实现 `VfxLibrary` 对象池查找服务、Prefab 构建器和接线清单 `docs/vfx-integration.md`，未接入 grok 玩法文件。

## 素材与路径

| 特效 | 原图与处理图 | Prefab | 宣纸检查 |
| --- | --- | --- | --- |
| 轻击刀光 | `SourceArt/Generated/VFX/ink-slash-light.png`，`ink-slash-light-alpha.png` | 未生成 | 旧洋红去背版本，未满足新规范，需白底重做 |
| 技能墨晕圆环 | `ink-ripple-white.png`，`ink-ripple-alpha.png` | 未生成 | 紫偏像素 0 |
| 命中泼墨 A | `ink-splash-a-white.png`，`ink-splash-a.png` | 未生成 | 紫偏像素 0 |
| 墨滴碎点 | `ink-drops-white.png`，`ink-drops-alpha.png` | 未生成 | 紫偏像素 0 |

其余 P0/P1 贴图尚未生成。

## 验证

- Pester `CombatResourceGapReport.Tests.ps1`：4/4 通过。
- Pester `CombatGeneratedAssets.Tests.ps1`：6/6 通过。
- Python `unittest discover -s tools/art/tests`：20/20 通过。
- Unity Prefab 构建和 EditMode/PlayMode 未能运行。按用户指定显式设置 APPDATA、LOCALAPPDATA、USERPROFILE、HOMEDRIVE、HOMEPATH、ProgramData、TEMP、TMP 后再次运行，仍报告 `The "path" argument must be of type string. Received undefined` 并退出码 1。Unity 同一日志另有 Licensing Client Code 10、Access token unavailable、Bad ULF signature / Token not found in cache。当前截图是素材对照板，不是 Unity 运行截图。
- Pester 全目录未运行成功，旧版参数 `-Output` 有歧义；pytest 未安装。

## 未完成

剩余 11 张攻击/技能/P1 图片无法生成，Max JOJO 中转站连续 curl TLS exit 35。已实现白底反乘和 Unity 外校验，修复近白识别为通道最小值≥252、通道差≤2，以保留 Clear Ink。白底反推后按亮度映射焦/浓/重/淡/清墨色板，红色像素单独映射朱砂；宣纸预览引用统一 256x256 纹理，缩放 1.0、强度 8%。校验脚本 `tools/art/validate_vfx_art.py` 检查已制成三张 1024x1024 贴图，透明率 0.73–0.96，色板均值偏差 0。仍缺其余 11 张贴图、Unity Prefab 实体、EditMode/PlayMode 与 960x540 运行截图。


## Unity 执行者操作步骤

1. 生图通道恢复后，按 `SourceArt/Generated/prompt-catalog.json` 中 `status=pending` 的 11 项使用 Max JOJO gpt-image-2 生成纯白底 PNG，每张预留 $1。
2. 对每张运行 `python tools/art/maxjojo_image.py --white-source <白底图> --alpha-output <透明图> --output unused --operation-id unused --prompt unused`，固定使用仓库白底阈值、五色墨映射、朱砂映射和纸纹参数。
3. 更新 manifest SHA-256、素材实际输出路径和提示词状态，运行 `py -3 tools/art/validate_vfx_art.py`。
4. 在 Unity 中导入素材，统一 Sprite、Bilinear、Clamp、关闭 mipmap。修复当前 Package Manager/License 初始化后，选择 `Tools > Game > Build Ink VFX Prefabs`，生成配置表中全部有贴图的 Prefab。
5. 运行 EditMode、PlayMode 全套测试并保存 960x540 特效展示截图，将每批完整素材与已有图做对照板，放入 `SourceArt/Review/`。
