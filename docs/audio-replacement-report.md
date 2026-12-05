# 音频替换与接线报告

分支：`liyuefeng/hermes-audio`（基于 `liyuefeng/agy-unity-art`，未 push，未合并 master）。

Unity：本机 `E:\Unity_App\Editor\Unity.exe` 2022.3.62f2。`ProjectSettings/ProjectVersion.txt` 仍是仓库里的 2022.3.47f1，没有提交编辑器升级。

## 素材来源与授权

25 个 `SoundCatalog` 键全部换成非占位音频。没有合适的 CC0 成曲，也没有使用付费素材、非商用素材或任何 AI 音乐服务。`download_sounds.sh` 只保留小森平页面的人工查阅说明，不下载、不覆盖 wav。

全部文件由 `tools/audio/generate_ink_audio.py` 原创合成。作者是本项目。固定种子 `MASTER_SEED = 20261205`。没有第三方许可证名称，也没有第三方许可证链接。逐文件时长和合成方式见 `Assets/Resources/Sounds/CREDITS.md`。

共同格式：44100 Hz、单声道、16-bit PCM、44 字节 canonical WAV 头。峰值缩放到 28000。BGM 与环境音把末尾 256 个样本弯到与首样本相同，持续音频率取整周期。Unity 导入：BGM 为 Vorbis quality 0.35、单声道、Streaming、不预加载、后台加载；其余 Vorbis quality 0.6、单声道、Decompress On Load、预加载。原占位 wav 的 guid 保持不变。

乐器模型：古筝/琵琶用 Karplus-Strong；笛/尺八用带呼吸噪声的正弦叠加；太鼓用音高下坠的低频正弦加衰减噪声。菜单与战斗是 D 宫，Boss 是 D 羽加大鼓。三首 BGM 都超过 60 秒：菜单 64.000 秒、战斗 64.000 秒、Boss 68.571 秒，并按无缝循环写。

`缺失资源清单.csv` 里 25 行音效已改为「已替换」，并写上来源脚本。Spine 与美术行没有改。

## 体积

`Assets/Resources/Sounds` 下全部 git blob：

| | 文件数 | 字节 |
| --- | --- | --- |
| 替换前 `87cd8c3` | 52 | 1,531,233 |
| 替换后 | 54 | 19,882,214 |

多出的两个文件是 `CREDITS.md` 和它的 `.meta`。源文件是未压缩 PCM，所以目录变大。玩家包里的 BGM 按 Streaming Vorbis 导入，不按这份 PCM 体积进包。

## 接线

已接通与明确不重复的调用见 `docs/audio-integration.md`。

这次新接上的：

- 菜单 BGM：`MenuSceneSetup.Start` 在成为 `[MenuScene]` 根对象后 `PlayIfReady(BgmCueState.Menu)`。
- Boss BGM：`AudioManager` 自己订阅 `WaveSpawner.OnBossSpawned` / `OnBossRemoved`，不改 `WaveSpawner` 或 `BattleSceneSetup`。第一只 Boss 切到 `bgm_boss`，最后一只离开且仍在 `BattleScene` 时淡回 `bgm_battle`。默认淡入淡出 1.25 秒。
- 胜利：`GameOverUI.DisplayGameOver` 在 `victory == true` 时 `PlaySfxIfReady("victory")`。失败的 `game_over` 仍只由 `BattleSceneSetup.HandlePlayerDeath` 播放。
- 结算金币：`GameOverUI.SetSettlementState` 第一次变成 `Saved` 且 `RewardGold > 0` 时播一次 `ui_coin`。
- 音量：`AudioManager.Initialize` 读取 `audio_master`（默认 0.8）、`audio_bgm`（默认 0.6）、`audio_sfx`（默认 0.8）。

设置界面三行音量按 `docs/art-direction.md` 第 6 节排。该文件是从指定草稿原样复制的，SHA256 `332EBA30F406365801D812B76F74A15707A657986127EEF0E82CA25A8779B7DD`。音量标题 y=192、字号 32、思源宋体 Bold、浓墨 `#2E2B28`。主音量 / 音乐 / 音效在 y=144 / 96 / 48，标签和百分比字号 24、思源宋体 Regular。加减按钮 64×32，文字是「+」「−」，焦墨 `#1A1917`。操作说明原文和 y=-200 没有改。字体文件从 `liyuefeng/agy-unity-art` 原样复制，含 SIL OFL 1.1 的 `LICENSE.txt`，guid 与那条分支一致。没有复制 `CombatUiFontProvider.cs`，也没有改 `InkButton.cs`。

音量回调使用 `SetMasterVolumeIfReady`、`SetBgmVolumeIfReady`、`SetSfxVolumeIfReady`。`SubsystemRegistration` 会清掉静态实例而组件还在；这三个方法会重新绑回场景里仍在的 `AudioManager`。服务缺失时不走会打错误日志的 `Instance` 属性。

## 仍缺的调用点

目录里没有剩余占位键。下面这些素材已经换上，调用点在本次不能改的玩法文件里，接法写在 `docs/audio-integration.md`：

- `slash`、`heavy_hit`：`PlayerStateMachine.BeginAttackTimeline`
- `damage_taken`：`PlayerStateMachine.ForceHurt`
- `footstep`：`PlayerController.FixedUpdate`，跑步且限速，不要循环
- `punch`：没有生产调用点
- `ambient_wind`、`ambient_rain`：需要单独的循环 AudioSource，现有音效池不循环
- 局内金币袋：`RewardItem.GenerateRewards` 没有调用方；结算金币已经接上

## 销毁后的音源

`liyuefeng/grok-unity-playable` 的全量 PlayMode 里，`ApplicationOfflineStartupTests` 有两项失败：`AudioShutdown_CleansPartiallyInitializedRuntimeState` 和 `AudioInitializeFailure_CleansThroughSharedPartialStatePath`。清理已经 `Destroy` 了注入的 `AudioSource`，下一帧测试仍读 `clip`，抛出 `MissingReferenceException`。

本分支的断言先用 Unity 的 `==` 判断源是否已销毁，再读 `clip`。注入字段改为当前的 `_bgmA` / `_bgmActive`。`OnDestroy` 先按引用清静态实例，再 `Shutdown`，避免旧对象的销毁回调清掉后创建的实例。EditMode 增加了 `PartialShutdown_ReleasesSharedSourceWithoutTouchingDestroyedClip`：同一个源既是 BGM 源又在音效池里时，`Shutdown` 不碰已销毁对象的 `clip`。

## 测试

EditMode：308 项，通过 308，失败 0，跳过 0。结果文件 `Logs/hermes-audio-editmode-2.xml`，开始于 2026-12-05 10:32:09Z，套件耗时 0.923 秒。进程退出码 0。覆盖全部目录键的非占位加载、BGM 时长不少于 60 秒、导入设置、淡入淡出与 Boss 计数、音量存档再次 `Initialize`、设置界面音乐行单独写入 `audio_bgm`。

PlayMode：110 项，通过 107，失败 0，跳过 3。结果文件 `Logs/hermes-audio-playmode.xml`，开始于 2026-12-05 10:32:40Z，套件耗时 64.177 秒。进程退出码 0。带图形设备的 batchmode，没有加 `-nographics`。上面两项音频清理测试通过。跳过的三项仍是 `RealBackendOnlineFlowTests` 里原来的 `Ignore`。

Pester 3.4.0：`CombatGeneratedAssets.Tests.ps1`、`CombatResourceGapReport.Tests.ps1`、`UnityAssetIntegrity.Tests.ps1` 共 18 项通过，0 失败，8.39 秒。`tools/validation/Test-UnityAssetIntegrity.ps1` 通过，库存 AudioClip 25、Font 2。

日志、`Library/`、`Temp/`、`UserSettings/` 和 `ProjectVersion.txt` 不入库。
