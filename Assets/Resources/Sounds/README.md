# 音效文件目录

`Assets/Resources/Sounds/` 里的 25 个 wav 由 `tools/audio/generate_ink_audio.py` 按固定种子 `20261205` 合成。授权、作者和修改记录在同目录的 `CREDITS.md`。

这些文件是项目原创合成，不是小森平录音，也不是 MiniMax 或其他 AI 音乐服务的产物。`download_sounds.sh` 只保留人工挑选页面的旧指引，不会下载，也不会覆盖这里的 wav。

重新生成（需要本机已安装 NumPy）：

```bash
python tools/audio/generate_ink_audio.py
```

`AudioManager` 按 `SoundCatalog.suggestedFile` 去掉扩展名，用 `Resources.Load<AudioClip>("Sounds/<name>")` 加载。文件名要保持不变。

BGM 的 `.meta` 使用 Vorbis、单声道、Streaming。音效使用 Vorbis、单声道、Decompress On Load。源文件仍是 44.1 kHz、单声道、16-bit PCM，方便校验。
