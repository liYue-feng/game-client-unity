# 微信小游戏接入准备

本文记录 2026-12-05 的代码层准备。本机 Unity 2022.3.62f2（`E:\Unity_App\Editor\Unity.exe`）还没有安装 WebGL Build Support，所以这里不能导出小游戏，也不把转换 SDK 写进 `Packages/manifest.json`。

不要在 Player Settings 里定义 `WEIXINMINIGAME`。编辑器切到 WebGL 时 `UNITY_WEBGL` 已经成立，再打开这个宏就会编译依赖 SDK 的代码。微信导出器会在播放器构建里加上该宏。

官方说明以 [Unity WebGL 转换文档](https://developers.weixin.qq.com/minigame/dev/guide/game-engine/unity-webgl-transform.html) 为准。旧的 github.io 文档已经 404。GitHub 仓库访问不稳定时，用下面的 Gitee 镜像和同一个 commit。

## 要安装的模块和包

WebGL 模块装好、并且确认要导出之后，再添加包：

| 项 | 值 |
| --- | --- |
| Unity 模块 | Unity 2022.3.62f2 的 WebGL Build Support。团结引擎才使用「微信小游戏」模块，本仓库不是团结工程。 |
| 微信开发者工具 | Stable。不要用 Minigame Build 渠道。 |
| 小游戏后台 | 开通「快适配」。正式发布前配置 socket 合法域名和下载域名。 |
| 包名 | `com.qq.weixin.minigame` |
| 钉住的提交 | `915d4bf4f60ef0cd1c29316a8d67257185d609a7`（2026-10-20，`Auto-publish release WXSDK.`） |
| Git URL | `https://github.com/wechat-miniprogram/minigame-tuanjie-transform-sdk.git#915d4bf4f60ef0cd1c29316a8d67257185d609a7` |
| Gitee 镜像 | `https://gitee.com/wechat-minigame/minigame-tuanjie-transform-sdk.git#915d4bf4f60ef0cd1c29316a8d67257185d609a7` |

这个提交里的 `Editor/WXPluginVersion.cs` 是 `pluginVersion = "202610200817"`。仓库 `package.json` 的 `version` 仍是过时的 `0.1.1`，不能拿它当版本号。CHANGELOG 最近的编号是 v0.1.34（2026-09-16），随后 main 又有上面这次 2026-10-20 发布，所以以 commit 为准。

Unity 2018 用 unitypackage。本工程是 Unity 2022.3，用 Package Manager 的 Git URL。安装后转换器会裁剪没有被引用的 SDK。运行时代码已经在条件编译里调用 `WX.InitSDK` 和 `WX.Login`，导出时还会需要这些引用把 SDK 留在包里。

建议以后写入 `Packages/manifest.json` 的依赖，现在不要加：

```json
"com.qq.weixin.minigame": "https://github.com/wechat-miniprogram/minigame-tuanjie-transform-sdk.git#915d4bf4f60ef0cd1c29316a8d67257185d609a7"
```

## 导出步骤

1. 安装 WebGL Build Support，再按上一节添加 SDK。
2. 打开菜单「微信小游戏 → 转换小游戏」。
3. 填写正式小游戏 AppID、CDN 地址和导出路径。不要使用测试号，也不要把真实 AppID 写进仓库。
4. 首包资源加载选 CDN。wasm 放进代码分包。
5. 执行「生成并转换」。产物是 `minigame/`，旁边的 `webgl/` 是中间文件。
6. 用微信开发者工具打开 `minigame/`。预览二维码做真机验证，真机日志看 vConsole。先确认 JS 层，再改 C#。
7. 需要脚本导出时，包安装后会在 `Assets` 下生成 `WX-WASM-SDK-V2`（文档旧路径写的是 `Assets/WX-WASM-SDK/Editor/MiniGameConfig.asset`）。改导出配置后调用 `WXEditorWindow.DoExport`，以安装后的实际菜单为准。

高性能+模式按官方文档单独开启，不在这次代码准备里改 Player Settings。

## 体积限制

小游戏代码包限制（代码包文档，2026-04-09）：

- 主包不超过 4MB。这是代码主包，不是 Unity 的资源 data。
- 主包加分包合计不超过 30MB。
- 普通分包单个大小不限。独立分包不超过 4MB。

2024-12-18 的转换 SDK changelog 写明：首资源包放进分包时，总大小调整为 30MB。Unity 转换文档有的段落仍写总包 20MB。两边不一致时，以现行代码包文档的 30MB 为准，导出工具里的提示再核对一次。

首资源包文件名是 `*.webgl.data.unityweb.bin.txt`，里面有内置资源、Build Settings 勾选的场景，以及整个 `Assets/Resources`。CDN 上的 txt 开 brotli 或 gzip，并发大约 10。单文件建议 2–5MB，上限大约 100MB / 60 秒。

本机没有 WebGL 模块，wasm 体积没有测量。wasm 通常超过 4MB，必须放代码分包，不能假设它能留在主包里。

## 包体分析

扫描命令：

```powershell
pwsh -File tools/wechat/Measure-WebGLPackage.ps1
```

统计范围是 `Assets/Resources` 的全部资源，加上 Build Settings 里启用的 `MenuScene`、`BattleScene`，以及这些 YAML 资源引用到的贴图、音频和字体。没有被引用的 `SourceArt` / `AiRes` 不计入。`LobbyScene` 不在构建列表里。

2026-12-05 的结果，105 个文件：

| 类别 | 文件数 | 源体积（字节） | WebGL 估算（字节） |
| --- | ---: | ---: | ---: |
| Audio | 25 | 1,517,258 | 173,520 |
| Font | 2 | 2,796,968 | 2,796,968 |
| Other | 19 | 100,238 | 100,238 |
| Texture | 59 | 8,681,637 | 3,251,728 |
| 合计 | 105 | 13,096,101（12.49 MB） | 6,322,454（6.03 MB） |

估算规则：PNG 按 ASTC 6x6，mipmap 打开时再乘 4/3；WAV 按 Vorbis，文件名含 bgm、ambient、music 或时长达到 5 秒时用 96 kbps，其余短音效用 64 kbps。非 PNG 贴图、已经压缩的音频、字体和其他资源保持源体积。这个数字只覆盖扫到的资源，不含 wasm、引擎内置资源和额外序列化开销，所以正式 data 包只会更大。

有些大尺寸但 PNG 压得很小的图，ASTC 估算会比源文件大。例如 `BG_SkyGradient.png` 源文件 21,916 字节，1024×512 的 ASTC 6x6 估算是 235,296 字节。这种渐变不该用大贴图，后续把 `maxTextureSize` 降下来，或者改成纯色。

最大的估算项：

| 估算字节 | 资源 | 说明 |
| ---: | --- | --- |
| 1,871,424 | `Assets/Resources/Sprites/Characters/TitleCharacter.png` | ASTC 6x6，2048×2048 |
| 1,419,060 | `Assets/Resources/Fonts/SourceHanSerif/SourceHanSerifCN-Bold.otf` | 字体原样进入 Resources |
| 1,377,908 | `Assets/Resources/Fonts/SourceHanSerif/SourceHanSerifCN-Regular.otf` | 字体原样进入 Resources |
| 235,296 | `Assets/Resources/Sprites/Environment/BG_SkyGradient.png` | 1024×512 |
| 230,400 | `Assets/Resources/Sprites/UI/MainMenu_BG.png` | 960×540 |
| 230,400 | `Assets/Resources/Sprites/UI/Lobby_BG.png` | 960×540 |
| 117,648 | `Assets/Resources/Sprites/Environment/BG_MidForest.png` | 1024×256 |
| 117,648 | `Assets/Resources/Sprites/Environment/BG_FarMountains.png` | 1024×256 |
| 60,192 | `Assets/Resources/Sprites/Environment/BG_NearGround.png` | 1024×128 |

6.03 MB 已经超过 4MB 主包。两套字体（2.67 MB）加上标题角色图（1.78 MB）自己就是 4.54 MB。这些资源不能放进代码主包。

拆分建议：

- 代码主包只留启动代码。wasm 放代码分包。资源 data 不要打进 4MB 主包。
- CDN：两套思源宋体、`TitleCharacter.png`、全屏背景（天空、主菜单、大厅、远山、中景、近地）。
- 战斗分包：`Assets/Resources/CombatArt`、`bgm_battle.wav`、`bgm_boss.wav`。进入战斗再下载。
- 启动资源可以留下的小体积内容：短音效，以及场景和 prefab。音频合计估算只有 173,520 字节，其他序列化资源 100,238 字节。
- 现在整个 `Resources` 都会进首资源包。要把首包降下来，就必须把大图和字体移出 `Resources`，再改成 Addressables 或 CDN。这次只给结论，不改这些目录。

6.03 MB 的资源估算低于 30MB 总包上限，但那不是 4MB 主包的余量。没有 wasm 测量值之前，不能判断总包是否低于 30MB。

## 音频和字体

转换方案已经适配 Unity 音频：长音频走 InnerAudio，短音频走 WebAudio，按文件大小自动选。小游戏推荐 mp3 或 aac。本仓库的 wav 导入设置已经是 Vorbis。FMOD 可以工作，但全部走 WebAudio，不适合 BGM。不支持 Wwise。iOS 17.5 退到后台后可能没有声音，需要转换插件里对应的修复。

中文字体两到三兆会拖慢启动。优先用 `WX.GetWXFont(fallbackCdnUrl, callback)` 读取系统字体，CDN 上放现有子集 otf 做失败回退。插件版本至少 202306292010。安卓微信 8.0.34、iOS 微信 8.0.39 起可以本地加载。iOS 18 暂时不能用系统字体，所以后备字体必须存在。

## 触摸和屏幕适配

游戏是横版。安全区用 `WX.GetWindowInfo().safeArea`，读到的数值要乘 `pixelRatio`，原点在左上角。Unity 2019.3 之后避免把高分屏直接拉糊。Unity 2022 需要关闭 `WebGLInput.mobileKeyboardSupport`（SDK 在 2024-12-18 起默认关闭），文本输入用微信键盘或 `WXTouchInputOverride`。

`GestureInput` 使用 `Input.touchCount` 和 `Input.GetTouch`，转换 SDK 做完触摸适配后可以工作。`InputHandler`、`InputMediator` 和 `StyleSwitchController` 仍读取键盘，手机上没有这些按键。本次不改玩法和 UI。

## 真机调试

- 开发者工具打开导出的 `minigame` 目录，用预览二维码装到手机。
- 真机问题先看 vConsole 里的 JS 报错，再回到 C#。
- 开发者工具里可以用 `ws://`。正式包只能用 `wss://`。
- 真机不能连接本机局域网 IP。手机和开发机不在微信的 socket 白名单里。
- `wx.connectSocket` 同时最多 5 个连接。
- 小游戏退到后台后，5 秒内没有完成的请求会以 `interrupted` 失败。
- 域名必须先配进小游戏后台的 socket 合法域名。

## 登录码和服务器地址

`ILoginCodeProvider` 原来就有。`OnlineSessionHost.Install` 在调用方没有注入 provider 时，改为 `LoginCodeProviderFactory.Create(settings)`。编辑器和测试仍可以注入 `FakeLoginCodeProvider`，开发模式行为不变。

- 编辑器、Windows 和当前测试：`EditorLoginCodeProvider`。身份会去掉重复的 `dev:` 前缀，再返回 `dev:{identity}`。空身份失败，错误是 `Editor login identity is required.`
- 微信：`WeChatMiniGameLoginCodeProvider` 整份文件在 `#if UNITY_WEBGL && WEIXINMINIGAME` 里。它调用 `WX.InitSDK`，再调用 `WX.Login`，把 `LoginSuccessCallbackResult.code` 原样交出去，不加 `dev:`。空 code 由 `LoginCodePublisher` 失败，错误是 `Platform login code is empty.`
- 后端开发模式接受 `dev:` 前缀。生产模式走微信 `code2session`，并且要求 HTTPS / WSS。

服务器地址在 `GameRuntimeSettings`：

| 档位 | 字段 | 默认 | `ServerUrl` |
| --- | --- | --- | --- |
| `Development`（0） | `_serverUrl` | `ws://127.0.0.1:8080/ws` | 返回开发地址 |
| `Production`（1） | `_productionServerUrl` | `wss://YOUR_DOMAIN/ws` | 返回生产地址 |

生产地址在任何档位都必须是绝对 `wss://`。占位主机 `YOUR_DOMAIN` 只在 Production 档校验失败，所以当前开发档资源仍然有效。仓库里没有真实域名，也没有 AppID。`GameBootstrap.serverUrl` 和 `NetworkClient.serverUrl` 的默认值同样改成 `ws://127.0.0.1:8080/ws`；在线启动实际读取的是 `GameRuntimeSettings.ServerUrl`。

## 传输层

`IWebSocketTransport` 和 `IWebSocketTransportFactory` 原来就有。`NetworkConnectionController` 通过工厂创建连接，`NetworkClient.SetTransport` 接收这个接口。

同一个类名 `WebSocketTransportFactory` 按平台编译：

- 编辑器和 Windows：创建 `WebSocketTransport`，继续用 WebSocketSharp。
- `UNITY_WEBGL && WEIXINMINIGAME`：创建 `WeChatMiniGameWebSocketTransport`。

`Assets/Plugins/websocket-sharp.dll.meta` 增加了 WebGL `enabled: 0`。Editor 和 Any 的原设置不动，编辑器测试仍然加载这个 DLL。

钉住的 SDK 提交里，`WX.cs`、`wx-runtime.xml` 和 `SDK-Call-JS.jslib` 都没有类型化的 `wx.connectSocket`。官方 C# 网络例子是 `WX.CreateTCPSocket`（基础库不低于 3.1.1）。本项目的协议是 WebSocket 上的二进制 protobuf，所以不能改成那条 TCP 接口。`WX.CallJSFunction` 也拿不到 `SocketTask` 的二进制回调。

小游戏传输因此放在 `Assets/Plugins/WebGL/WeChatMiniGameSocket.jslib`，由条件编译里的 `DllImport("__Internal")` 调用。`send` 会把 wasm 堆里的字节拷到独立的 `ArrayBuffer` 再交给 `task.send`，避免把 wasm 堆视图直接传出去。`onMessage` 同时处理字符串和 `ArrayBuffer`。JS 回调进入 `WeChatSocketEventHub`，再分发给对应连接。这个中枢和 `SocketSessionGate` 在编辑器里有测试。jslib 本身要等 WebGL 构建才会编进播放器。

## 平台差异清单

扫描命令：

```powershell
pwsh -File tools/wechat/Find-WebGLPlatformRisks.ps1
```

范围是 `Assets/Scripts` 下的运行时 C#。`Editor` 和 `Tests` 目录排除。2026-12-05 一共 46 处，类型只有下面三类。运行时代码里没有 `Thread.Sleep`、`new Thread`、`Task.Run`、`System.IO` 文件读写、`HttpClient`、同步 `Socket`、`Dns` 或 `Process.Start`。编辑器和 PlayMode 测试里写截图的 `System.IO` 不在这次运行时清单里。

| 严重性 | 类型 | 位置 | 替代方案 |
| --- | --- | --- | --- |
| Blocker | WebSocketSharp | `Assets/Scripts/Network/WebSocketTransport.cs:14` | 这一行 `using WebSocketSharp` 在 `#else` 分支，只有非微信播放器会编译。DLL 的 WebGL 平台已禁用。微信播放器走 `WeChatMiniGameWebSocketTransport`。 |
| Risk | lock | `MainThreadDispatcher`、`NetworkClient`、`NetworkFrameDiagnostics`、`WeChatSocketEventHub` | WebGL 没有工作线程。WebSocketSharp 的回调线程在小游戏里不存在，JS 回调在主线程。锁可以留下，但不能再依赖它保护后台线程。 |
| Risk | PlayerPrefs | 见下表 | 微信存储单个 key 约 1MB，总量约 10MB，Unity 的 PlayerPrefs 会映射到 `wx.setStorage`。 |

PlayerPrefs 的具体写入：

| 文件 | 内容 | 风险 |
| --- | --- | --- |
| `Assets/Scripts/Managers/AchievementManager.cs` | `ach_data` 整段 JSON | 最高。成就变多后会顶到单 key 1MB。在线模式应只留服务端存档。 |
| `Assets/Scripts/Game/Upgrades/TalentManager.cs` | 点数和 `talent_{id}` | 键数量随天赋节点增长。 |
| `Assets/Scripts/Game/Style/StyleManager.cs` | 已解锁流派和上次流派 | 短字符串，暂时安全。 |
| `Assets/Scripts/UI/Menu/SettingsUI.cs` | 音量和画质 | 三个小值，暂时安全。 |
| `Assets/Scripts/Managers/OnlineProgressSyncBridge.cs` | 迁移标记 | 一个整数，暂时安全。 |

这些文件属于玩法、菜单或存档实现。本次按边界没有改它们。

## 复现

```powershell
pwsh -File tools/wechat/Measure-WebGLPackage.ps1
pwsh -File tools/wechat/Find-WebGLPlatformRisks.ps1
powershell.exe -NoProfile -Command "Invoke-Pester -Script tools/wechat/WeChatPrep.Tests.ps1 -EnableExit"
```

## 还没有做

- 安装 WebGL Build Support。
- 把 `com.qq.weixin.minigame` 加进 `Packages/manifest.json`。
- 导出小游戏，并用开发者工具和真机跑通。
- 把 `wss://YOUR_DOMAIN/ws` 和 AppID 换成正式值。
- 把字体、标题角色图和全屏背景移出 `Resources`。
