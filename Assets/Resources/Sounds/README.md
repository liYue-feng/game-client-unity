# 音效文件目录

25 个 WAV 由 `tools/audio/generate_ink_audio.py` 按固定种子 `20261205` 合成。音效留在 `Assets/Resources/Sounds/`，BGM 位于 `Assets/DeferredAssets/Sounds/`。授权、作者和修改记录在 `CREDITS.md`。

这些文件是项目原创合成，不是小森平录音，也不是 MiniMax 或其他 AI 音乐服务的产物。`download_sounds.sh` 只保留人工挑选页面的旧指引，不会下载，也不会覆盖这里的 wav。

重新生成（需要本机已安装 NumPy）：

```bash
python tools/audio/generate_ink_audio.py
```

`AudioManager` 按 `SoundCatalog.suggestedFile` 去掉扩展名，从同一逻辑地址 `Sounds/<name>` 读取。BGM 由本地或 CDN 的 AssetBundle 按需提供，文件名要保持不变。

默认导入仍为单声道 Vorbis；BGM Streaming，短音效 Decompress On Load。Unity 2022 WebGL 导入仅支持 AAC，故 WebGL 覆盖使用 AAC（BGM 质量参数 0.30、短音效 0.45）。源文件仍是 44.1 kHz、单声道、16-bit PCM。
