# 音频授权登记

获取日期：2026-12-05。

全部 25 个文件都是本仓库脚本 `tools/audio/generate_ink_audio.py` 的原创合成。作者是本项目。没有使用第三方录音，没有调用任何 AI 音乐生成服务，因此没有第三方许可证名称，也没有第三方许可证原文链接。随机序列只来自固定种子 `MASTER_SEED = 20261205`，在同一 NumPy 版本下可以重复生成。

共同处理：

- 采样率 44100 Hz，单声道，16-bit PCM，canonical 44 字节 WAV 头。
- 去直流后把峰值缩放到 28000（低于校验上限 31128），再写入文件。
- 一次性音效做短淡入淡出。BGM 和环境循环把末尾 256 个样本弯到与首样本相同，循环点没有阶跃。持续音的频率取整周期，避免接缝处相位跳变。
- Unity 导入：BGM 为 Vorbis、quality 0.35、单声道、Streaming、不预加载、后台加载。其余为 Vorbis、quality 0.6、单声道、Decompress On Load、预加载。`.meta` 的 guid 保持原占位文件的 guid。

乐器模型：

- 古筝 / 琵琶：Karplus-Strong 拨弦。
- 尺八 / 笛：带呼吸噪声的正弦叠加，音高带缓慢颤音。
- 太鼓：音高下坠的低频正弦加衰减噪声。

| 文件 | key | 时长 | 合成 |
| --- | --- | --- | --- |
| bgm_menu.wav | bgm_menu | 64.000 s | D 宫持续音，古筝每小节拨弦，尺八乐句。无缝循环。 |
| bgm_battle.wav | bgm_battle | 64.000 s | 120 BPM 太鼓在偶数拍，奇数拍噪声点，琵琶固定音型。无缝循环。 |
| bgm_boss.wav | bgm_boss | 68.571 s | D 羽持续音，70 BPM 大鼓，最后四拍留白。无缝循环。 |
| gentle_wind.wav | ambient_wind | 8.000 s | 低通噪声风声。无缝循环。 |
| light_rain.wav | ambient_rain | 8.000 s | 稀疏雨点噪声。无缝循环。 |
| sword_hit.wav | hit | 0.180 s | 短噪声打击加低频音高。 |
| katana_whoosh.wav | slash | 0.360 s | 上扫破风噪声。 |
| sword_clash.wav | parry | 0.220 s | 金属泛音。 |
| heavy_slash.wav | heavy_hit | 0.320 s | 低噪声打击加大鼓。 |
| punch_heavy.wav | punch | 0.120 s | 短促闷击。 |
| hurt_grunt.wav | damage_taken | 0.340 s | 低音尺八加闷击。 |
| body_fall.wav | death | 0.700 s | 下坠噪声加短破风。 |
| big_crash.wav | boss_death | 1.400 s | 两下大鼓、碎裂噪声、低金属。 |
| dash_whoosh.wav | dash | 0.280 s | 上扫破风。 |
| footstep_sand.wav | footstep | 0.100 s | 沙石短噪声。 |
| ui_tap.wav | ui_click | 0.070 s | 短促纸面点击。 |
| ui_confirm.wav | ui_confirm | 0.360 s | 古筝 D5、A5。 |
| ui_cancel.wav | ui_cancel | 0.180 s | 古筝下行 F#3、D3。 |
| coin_pickup.wav | ui_coin | 0.400 s | 古筝 A5、E6。 |
| power_up.wav | levelup | 1.200 s | 古筝 D4 E4 A4 D5，尾音尺八。 |
| sparkle_collect.wav | exp_pickup | 0.220 s | 短古筝加高金属。 |
| magic_charge.wav | special_skill | 0.900 s | 尺八蓄力后破风和打击。 |
| buff_aura.wav | buff_activate | 0.700 s | 双尺八泛音。 |
| game_over.wav | game_over | 2.200 s | 古筝下行 D4 A3 F#3 D3，低音尺八。 |
| victory_fanfare.wav | victory | 2.400 s | 古筝五声扫弦，尾音尺八。 |

来源链接：仓库内脚本 `tools/audio/generate_ink_audio.py`。没有外部下载地址。
