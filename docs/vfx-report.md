# VFX 阶段交付报告

## 已完成

- 分支 `liyuefeng/codex-ink-vfx`。首批洋红底刀光与圆环在前次提交 `f27174f`，本轮新增白底处理与服务实现。
- 生图调用总数：此前成功 2 次；本轮白底圆环成功 1 次、命中泼墨成功 1 次、墨滴成功 1 次，另有 2 次失败请求，总计 7 次 HTTP 生成尝试，成功 5 次（轻击刀光、洋红试验圆环、白底圆环、泼墨 A、墨滴），失败 2 次（TLS 握手失败、curl 退出码 35）。成功画质均为 low，成功响应均返回 8192 output image tokens。实际调用金额按账本逐条预留估算记录，每个 operation-id 均为 $1.00，共 $8.00（含 1 次只预留未发出 HTTP 的失败前置流程及失败请求预留）。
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

余下攻击/技能/P1 贴图、Prefab 资产与 Unity 测试、960x540 Unity 展示截图、三阶段提交和最终完整验收仍待完成。白底反乘会把模型生成的近白高亮阈值清除，当前参数仅完成首批视觉检查，尚需美术验收。
