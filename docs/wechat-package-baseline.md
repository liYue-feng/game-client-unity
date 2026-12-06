# 微信小游戏包体：Unity 原生 WebGL 实测

资产和玩法基于 `6be876c`，Unity 2022.3.62f2，Windows 本地 batchmode。启用 IL2CPP Optimize Size、Managed Stripping High、Strip Engine Code、Disk Size LTO、Brotli，非开发构建；现有 2D、粒子、音频功能所需模块保留，Unity 构建时剥离未使用的引擎代码。没有安装微信转换 SDK，也没有设置 `WEIXINMINIGAME`；以下不是微信开发者工具的代码包统计。

| 原生文件 | 构建产物字节数 |
| --- | ---: |
| `Baseline.wasm.br` | 3,574,702 |
| `Baseline.framework.js.br` | 69,197 |
| `Baseline.loader.js` | 20,680 |
| `Baseline.data.br` | 77,378,040 |
| 以上合计 | 81,042,619 |
| 含网页模板在内的完整输出目录 | 81,063,688 |

`framework + loader` 为 89,877 字节（不含 wasm 的原生代码代理指标）；`data` 单独超出 5 MB 目标。旧文档是早期素材的估算，不能替代这次构建。基线四屏由 `UiOneToOneAcceptanceTests` 在 1920×1080 采集，PlayMode 4/4，外部 5% 验收通过。证据：`Logs/WeChat/baseline-build.log`、`before.xml`、`before/`、`before-accept.txt`。

```powershell
$project = (Get-Location).Path
New-Item -ItemType Directory -Force "$project/Logs/WeChat" | Out-Null
Start-Process -Wait 'E:\Unity_App\Editor\Unity.exe' -ArgumentList "-batchmode -nographics -quit -projectPath `"$project`" -buildTarget WebGL -executeMethod Game.Editor.Build.NativeWebGLBuild.Run -webglOutput `"$project/Logs/WeChat/Baseline`" -logFile `"$project/Logs/WeChat/baseline-build.log`""
```

重跑未拆分基线用本分支的 `d36ab7f`，优化版用当前分支并把 `Baseline` 换为新目录名。输出目录必须为空或尚未创建。服务器以正确的 MIME 类型及 `Content-Encoding: br` 提供原生压缩文件。

## 优化版实测

| 指标 | 基线字节数 | 优化后字节数 | 与目标的差距 |
| --- | ---: | ---: | --- |
| Wasm（Brotli） | 3,574,702 | 3,599,175 | 发布时放代码分包 |
| Framework（Brotli） | 69,197 | 70,393 | — |
| Loader | 20,680 | 20,680 | — |
| 不含 Wasm 的代码（Framework + Loader） | 89,877 | 91,073 | 低于 4 MB；仅为原生包代理指标，未计微信转换代码 |
| 首资源 `data.br` | 77,378,040 | 9,968,013 | 减少 87.12%，仍超 5 MB 目标 4,968,013 字节 |
| 本地 AssetBundle（16 个） | — | 19,907,913 | 最大文件 `battle-ui` 为 2,590,462 字节 |
| 完整输出目录（含模板、全部本地包） | 81,063,688 | 33,587,239 | 超 30 MB 目标 3,587,239 字节 |

统计按 1 MB = 1,000,000 字节。代码、首资源、分包分别计数，不把 CDN 文件当代码主包。若把全部可延迟包仅部署到 CDN，不随主包或代码分包发放，余下的原生文件合计 13,679,326 字节；这不是离线整包达标或微信转换后的实测结果。

### 分包与继续压缩

- `Assets/DeferredAssets` 中的战斗动画、战斗底图、战斗 UI、特效、第二章地图及 BGM 生成 LZ4 AssetBundle，不再进入 `Resources`。按章节选择战斗包；切换到第二章才请求对应选关美术。主菜单离线启动，不等待战斗包；首次进入战斗先显示水墨提示，包请求失败后可返回菜单重试。Editor 按逻辑地址加载本地原资源。
- 原生构建默认输出 `StreamingAssets/ink-content-v1`，空 `cdn.txt` 表示只走本地。部署时可将同一构建的 AssetBundle 放到版本固定的 HTTPS 目录并在 `cdn.txt` 填该目录 URL，配置 CORS；CDN 失败时尝试本地。不要混用不同构建或平台的包。未验证远端 CDN、微信合法域名或真机。接入微信转换 SDK 后按 [接入文档](wechat-minigame.md) 配置 Wasm 代码分包及首资源 CDN，再用转换产物重新计数。没有下载或安装该 SDK。
- 主菜单原图尺寸保留；角色动画使用 ASTC 6×6，UI 使用 ASTC 5×5，缩减规则保留已有原图尺寸（不放大原图）；高于 1920×1080 的 16:9 失败底图限制为 2048 长边。原生包实测依赖浏览器 ASTC 支持，微信设备兼容性待测。WebGL 的音频导入会转为 AAC；Unity 2022.3.62f2 实测拒绝用覆盖 API 写入 AAC/Vorbis 参数，未得到自定义中低码率；非 WebGL 保留原 Vorbis，短音效为单声道。
- 毛笔字体工具已验证可从项目 C#、配置、场景和 UI 文档生成 MaShanZheng 与 ZhiMangXing 子集。这份构建未并入 `hermes-hud-readability` 字体替换；按该分支 `4bcc2cd` 的实际字体文件，移除思源宋体 2,796,968 字节，换入扩充的马善政子集净增 2,197,760 字节，两项相抵可减少 **599,208 字节字体源数据**，不是压缩后预计值，合流后应重新构建测量。只删思源宋体、保留原马善政的 2.80 MB 减量不能作为上线估算。
- 下一轮先把第一章选关底图和回退地图也移出首包，清点 `Resources` 中未被主菜单引用的旧环境图、旧面板和旧预制体，按入口迁出或归档；再以实测比较取消 Unity 内层资源容器压缩、仅外层 Brotli 的效果。当前压缩包内 `data.unity3d` 约 9.44 MB（外层 Brotli 前），IL2CPP 元数据约 4.20 MB（外层前）；不应指望单靠字体达到 5 MB。总下载还需减少约 3.59 MB，或让战斗包按 CDN 口径发放。自定义 BGM 码率需另接经过验证的 Web/微信音频路径。

## 验证

- 1920×1080 Editor PlayMode 主菜单、战斗、选关、胜利四屏前后对比见 [wechat-pack-compare.png](wechat-pack-compare.png)，未见明显图像缺失或画质下降。按 `py -3 -I F:\ui-concepts\accept_5pct.py <worktree>\Logs --player-height 29.84` 验收通过 41/41，最大布局偏差 1.5 个百分点，最大色调偏差 4.1 个百分点。原图和布局保存在 `Logs/`，脚本报告为 `Logs/WeChat/final-accept.txt`。
- 本机 Chromium 打开原生 WebGL 包并点击真实入口：主菜单只请求 BGM，切换第二章后地图包返回 200，返回第一章并点出战后才请求 10 个战斗相关包。测试服务将分包响应延迟约 2 秒，期间显示加载提示，随后进入战斗。记录和截图见 `Logs/WeChat/browser-chapter2/`；浏览器未跑完整两章或胜利画面。四屏 5% 的结果属于 Editor，不是微信真机画质结论。
- EditMode 439/439；PlayMode 131 通过、0 失败、5 项按设计跳过（2 项诊断、3 项真实后端）。完美机器人在同一次 PlayMode 两章 10/10 关均首过、满血。Pester 20/20（含 `tools/wechat` 的 2 项），独立资源完整性检查通过；Python 美术和字体测试 68/68。原始 XML 为 `Logs/WeChat/edit-handoff.xml` 和 `play-final.xml`，机器人报告为 `Logs/campaign-perfect-autoplay.txt`，优化版构建日志为 `Logs/WeChat/release-build-2.log`，实际构建产物在 `Logs/WeChat/Release/`。
