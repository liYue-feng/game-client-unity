# 微信小游戏包体：Unity 原生 WebGL 基线

资产和玩法基于 `6be876c`，Unity 2022.3.62f2，Windows 本地 batchmode。启用 IL2CPP Optimize Size、Managed Stripping High、Strip Engine Code、Disk Size LTO、Brotli，非开发构建；现有 2D、粒子、音频功能所需模块保留，Unity 构建时剥离未使用的引擎代码。没有安装微信转换 SDK，也没有设置 `WEIXINMINIGAME`；以下不是微信开发者工具的代码包统计。

| 原生文件 | 构建产物字节数 |
| --- | ---: |
| `Baseline.wasm.br` | 3,574,702 |
| `Baseline.framework.js.br` | 69,197 |
| `Baseline.loader.js` | 20,680 |
| `Baseline.data.br` | 77,378,040 |
| 以上合计 | 81,042,619 |

`framework + loader` 为 89,877 字节（不含 wasm 的原生代码代理指标）；`data` 单独超出 5 MB 目标。旧文档是早期素材的估算，不能替代这次构建。基线四屏由 `UiOneToOneAcceptanceTests` 在 1920×1080 采集，PlayMode 4/4，外部 5% 验收通过。证据：`Logs/WeChat/baseline-build.log`、`before.xml`、`before/`、`before-accept.txt`。

```powershell
$project = (Get-Location).Path
New-Item -ItemType Directory -Force "$project/Logs/WeChat" | Out-Null
Start-Process -Wait 'E:\Unity_App\Editor\Unity.exe' -ArgumentList "-batchmode -nographics -quit -projectPath `"$project`" -buildTarget WebGL -executeMethod Game.Editor.Build.NativeWebGLBuild.Run -webglOutput `"$project/Logs/WeChat/Baseline`" -logFile `"$project/Logs/WeChat/baseline-build.log`""
```

输出目录必须为空或尚未创建。服务器以正确的 MIME 类型及 `Content-Encoding: br` 提供原生压缩文件。安装转换 SDK 后再接入微信导出，并按 [接入文档](wechat-minigame.md) 将 wasm 放代码分包、首资源包走 CDN 或资源分包；应以实际转换产物重新统计。
