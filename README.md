# 剑（Unity 客户端）

水墨武侠横版动作 Roguelike 游戏《剑》的 Unity 客户端。支持默认离线畅玩（含全流程新手引导、两章 10 关、五流派切换、局内三选一强化、局外天赋树与成就），也支持连接同机 Go 后端（`game-server-go`）进行在线存档、战斗结算与服务端成就同步。

## 不想装 Unity？直接用 Windows 独立包

如果你只想在 Windows 上直接体验游戏，不需要安装 Unity：

1. 获取并解压打包好的 `jian-win64-<提交号>.zip`。
2. 双击目录内的 `JianGame.exe` 即可直接离线游玩（启动进入主菜单，点击「开始战斗」即可开打）。
3. 如需指定窗口模式与分辨率，可在命令行运行：

```powershell
.\JianGame.exe -screen-width 1920 -screen-height 1080 -screen-fullscreen 0
```

> 独立包默认离线运行，不依赖后端；离线进度与引导状态保存在本机注册表（Unity `PlayerPrefs`）。

## 源码运行环境要求

- **操作系统**：Windows 10 / 11（64 位）
- **Unity 版本**：**Unity 2022.3.62f2**（Revision `7670c08855a9`，见 `ProjectSettings/ProjectVersion.txt`）
  - 通过 Unity Hub 安装 `2022.3.62f2`；如需自行打 Windows 独立包，请一并勾选 **Windows Build Support**。
- **后端联网（可选）**：如需在线联调，另需安装 Go 1.25.0+ 并拉取配套后端仓库 `game-server-go`。

## 克隆仓库

在准备存放项目的父目录执行。若后续需要联网或校验跨仓协议，建议将客户端与后端克隆为同级目录：

```powershell
git clone --branch master https://github.com/liYue-feng/game-client-unity.git
# 可选：如需联网联调，在同级目录克隆 Go 后端
git clone --branch master https://github.com/liYue-feng/game-server-go.git
```

## 离线快速开玩（Unity 编辑器）

1. 打开 **Unity Hub**，添加并打开 `game-client-unity` 根目录，选择版本 **2022.3.62f2**，等待包解析和首次资源导入完成。
2. 在 Project 窗口打开 `Assets/Scenes/BattleScene.unity`，点击顶部的 **Play** 按钮即可离线进入第 1 关。
   - 默认 `Assets/Resources/GameRuntimeSettings.asset` 配置为 `Runtime Mode = Offline`、`Offline Startup Scene Name = BattleScene`。统一启动器（`RuntimeBootstrap` / `GameApplication`）会按该配置自动加载目标场景。
3. 点击 Game 视图获取焦点后即可按新手引导游玩；结算页支持进入下一关、重试本关或返回主菜单。
4. **如果希望启动时先看主菜单**（查看选关、天赋树、流派卷轴、成就与设置）：
   - 退出 Play，选中 `Assets/Resources/GameRuntimeSettings.asset`；
   - 保持 `Runtime Mode = Offline`，将 `Offline Startup Scene Name` 改为 `MenuScene`；
   - 打开 `Assets/Scenes/MenuScene.unity` 点击 **Play**，在主菜单点击「开始战斗」选关出战。

## 操作说明

### 键盘模式（默认桌面端）

| 按键 | 功能 |
| --- | --- |
| `A` / `D` 或 `←` / `→` | 左右移动 |
| `J` | 轻攻击（长按约 0.4 秒可蓄出重击） |
| `I` | 重击 |
| `K` | 弹反 |
| `L` | 闪身 / 冲刺 |
| `U` | 释放流派绝招（专精资源蓄满后可用） |
| `1` – `5` | 切换已解锁流派（1 刃 / 2 印 / 3 毒 / 4 血 / 5 剑） |
| `Esc` | 暂停（设置页内可重看或跳过新手引导） |

### 触屏模式（移动端或启动参数带 `--mobile`）

- **移动**：在左半屏拖动，或拖动左下角固定水墨摇杆。
- **战斗手势**：右半屏轻点出剑、上划重击、横划闪身、长按弹反。
- **快捷按键**：右下角同时提供「斩 / 闪 / 绝」触控按钮。

## 连接本机 Go 后端（在线联调）

最简单的方式是启动后端的内存开发服，**无需安装 MySQL 或 Redis**：

1. 在 `game-server-go` 根目录启动开发服并检查健康接口（详细说明见后端 `README.md`）：

```powershell
cd ..\game-server-go
go run ./cmd/server -config configs/config.dev.yaml
```

另开一个 PowerShell 窗口确认返回 `ok`：

```powershell
(Invoke-WebRequest -UseBasicParsing http://127.0.0.1:8080/health).Content
```

2. 在 Unity 编辑器（退出 Play 状态）选中 `Assets/Resources/GameRuntimeSettings.asset`，调整以下字段：
   - **Runtime Mode**：`Online`
   - **Online Startup Scene Name**：`MenuScene`
   - **Server Endpoint Profile**：`Development`
   - **Server Url**：`ws://127.0.0.1:8080/ws`
   - **Editor Login Identity**：填任意非空开发身份（如 `editor-001`，编辑器自动发送 `dev:editor-001` 登录码）
3. 打开 `Assets/Scenes/MenuScene.unity` 点击 **Play**，等待主菜单左下角显示在线就绪后点击「开始战斗」。
   - 在线模式下，战斗结算奖励与 10 项服务端成就由后端记账；开发服使用进程内存存储，停止后在线进度不会保留。

## 命令行构建 Windows 64 位独立包

仓库提供 Editor 批处理构建入口 `WindowsReleaseBuilder.BuildWin64`（正式包，关闭 Development Build，独立包默认从 `MenuScene` 离线启动）：

```powershell
& 'E:\Unity_App\Editor\Unity.exe' -batchmode -quit `
  -projectPath '<game-client-unity 绝对路径>' `
  -executeMethod WindowsReleaseBuilder.BuildWin64 `
  -buildOutput 'F:\builds\jian-win64' `
  -logFile 'Logs\build-win64.log'
```

## 常见问题

| 现象 | 排查与处理 |
| --- | --- |
| 打开 `MenuScene` 点 Play 却直接进了战斗 | 默认 `GameRuntimeSettings.asset` 的 `Runtime Mode = Offline` 且 `Offline Startup Scene Name = BattleScene`，统一入口会自动切场景。按上文将 `Offline Startup Scene Name` 改为 `MenuScene` 即可。 |
| 在线模式主菜单一直等待、「开始战斗」不可用 | 先确认开发服 `http://127.0.0.1:8080/health` 返回 `ok`，再核对客户端 `Server Url` 为 `ws://127.0.0.1:8080/ws`、`Server Endpoint Profile` 为 `Development` 且 `Editor Login Identity` 非空。连接失败时主菜单会显示「重试连接」。 |
| 同机再开一个客户端后原客户端断开 | 相同的 `Editor Login Identity` 会映射到同一玩家账号，后端会断开旧连接（关闭码 `4002`）。多开测试请填写不同的 `Editor Login Identity`。 |
| 修改 `proto/game.proto` 后想确认协议一致性 | 当前客户端与后端的 `proto/game.proto` 已同步一致（git blob `9eb35ce`）。客户端可执行 `powershell.exe -NoProfile -File tools/protobuf/Verify-GeneratedProtocol.ps1` 校验生成产物。 |
| 首次打开工程报错或缺少包 | 检查 Unity Console 与 Package Manager 的首次导入结果，确认使用的 Unity 版本为 **2022.3.62f2** 且网络可访问 `Packages/manifest.json` 中的官方包源。 |
| 微信小游戏 AppID、正式服生产域名在哪里填 | 暂未配置，本地开发、离线游玩及同机开发服联调均不需要。 |
