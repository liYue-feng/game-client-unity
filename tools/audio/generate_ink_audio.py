#!/usr/bin/env python3
"""生成《剑》的国风 BGM 与音效，替换 Assets/Resources/Sounds 下的占位 WAV。

素材是本脚本的原创合成，不使用第三方录音，也不调用任何 AI 音乐服务。
随机序列只来自固定种子 MASTER_SEED，同一 NumPy 版本下可重复。

乐器模型：
- 古筝 / 琵琶：Karplus-Strong 拨弦
- 尺八 / 笛：带呼吸噪声的正弦叠加，音高做缓慢颤音
- 太鼓：音高下坠的正弦加衰减噪声

BGM 与环境循环在浮点域把末样本弯到与首样本相同，循环点没有阶跃。
输出为 44.1 kHz、单声道、16-bit PCM，峰值低于 Pester 上限 31128。
"""

from __future__ import annotations

import hashlib
import struct
import wave
from pathlib import Path

import numpy as np

SR = 44100
MASTER_SEED = 20261205
PEAK = 28000  # 小于 tools/validation/CombatGeneratedAssets.Tests.ps1 的 31128
ROOT = Path(__file__).resolve().parents[2]
SOUND_DIR = ROOT / "Assets" / "Resources" / "Sounds"

# 宫调五声（D 宫）与羽调五声（D 羽），给旋律用。
GONG = {
    "D2": 73.416, "A2": 110.000, "D3": 146.832, "E3": 164.814, "F#3": 184.997,
    "A3": 220.000, "B3": 246.942, "D4": 293.665, "E4": 329.628, "F#4": 369.994,
    "A4": 440.000, "B4": 493.883, "D5": 587.330, "E5": 659.255, "F#5": 739.989,
    "A5": 880.000, "D6": 1174.659, "E6": 1318.510,
}
YU = {
    "D2": 73.416, "F2": 87.307, "G2": 97.999, "A2": 110.000, "C3": 130.813,
    "D3": 146.832, "F3": 174.614, "G3": 195.998, "A3": 220.000, "C4": 261.626,
    "D4": 293.665, "F4": 349.228, "G4": 391.995, "A4": 440.000, "C5": 523.251,
    "D5": 587.330,
}


def rng_for(name: str) -> np.random.Generator:
    digest = MASTER_SEED & 0xFFFFFFFF
    for char in name:
        digest = ((digest * 16777619) ^ ord(char)) & 0xFFFFFFFF
    return np.random.default_rng(digest)


def silence(seconds: float) -> np.ndarray:
    return np.zeros(int(round(seconds * SR)), dtype=np.float32)


def place(dst: np.ndarray, src: np.ndarray, start: int, gain: float = 1.0) -> None:
    if src.size == 0 or gain == 0.0:
        return
    start = max(0, start)
    end = min(dst.size, start + src.size)
    count = end - start
    if count > 0:
        dst[start:end] += src[:count] * np.float32(gain)


def loop_tone(n: int, freq: float, partials: list[tuple[int, float]]) -> np.ndarray:
    cycles = max(1, int(round(freq * n / SR)))
    aligned = cycles * SR / n
    phase = 2.0 * np.pi * aligned * np.arange(n, dtype=np.float64) / SR
    signal = np.zeros(n, dtype=np.float64)
    for harmonic, amplitude in partials:
        signal += amplitude * np.sin(harmonic * phase)
    return signal.astype(np.float32)


def loop_air(n: int, rng: np.random.Generator, cutoff_hz: float) -> np.ndarray:
    fade = 4096
    raw = rng.standard_normal(n + fade).astype(np.float32)
    body = raw[:n].copy()
    ramp = np.linspace(0.0, np.pi / 2.0, fade, endpoint=False, dtype=np.float32)
    body[:fade] = body[:fade] * np.sin(ramp) + raw[n:] * np.cos(ramp)
    kernel_n = 255
    kernel = np.hanning(kernel_n).astype(np.float32)
    kernel /= np.sum(kernel)
    spectrum = np.fft.rfft(body)
    shaped = np.fft.rfft(kernel, n=n)
    # 低通：再乘一个粗略的单极点频率响应，避免风声发白。
    freqs = np.fft.rfftfreq(n, d=1.0 / SR)
    spectrum *= shaped * (cutoff_hz / (cutoff_hz + freqs))
    return np.fft.irfft(spectrum, n=n).astype(np.float32)


def karplus(rng: np.random.Generator, freq: float, seconds: float,
            decay: float = 0.996, brightness: float = 0.42) -> np.ndarray:
    count = max(2, int(round(seconds * SR)))
    period = max(2, int(round(SR / max(freq, 40.0))))
    buf = rng.uniform(-1.0, 1.0, period).astype(np.float32)
    out = np.empty(count, dtype=np.float32)
    index = 0
    for i in range(count):
        current = float(buf[index])
        nxt = float(buf[(index + 1) % period])
        out[i] = current
        buf[index] = decay * ((1.0 - brightness) * current + brightness * 0.5 * (current + nxt))
        index += 1
        if index >= period:
            index = 0
    attack = min(count, int(0.004 * SR))
    out[:attack] *= np.linspace(0.0, 1.0, attack, dtype=np.float32)
    release = min(count // 3, int(0.04 * SR))
    if release > 1:
        out[-release:] *= np.linspace(1.0, 0.0, release, dtype=np.float32)
    return out


def shaku(rng: np.random.Generator, freq: float, seconds: float,
          breath: float = 0.18, vibrato_hz: float = 4.2) -> np.ndarray:
    count = max(2, int(round(seconds * SR)))
    t = np.arange(count, dtype=np.float64) / SR
    vibrato = 0.018 * freq * np.sin(2.0 * np.pi * vibrato_hz * t)
    phase = 2.0 * np.pi * np.cumsum(freq + vibrato) / SR
    tone = (np.sin(phase) * 0.70 + np.sin(2.0 * phase) * 0.18
            + np.sin(3.0 * phase) * 0.08 + np.sin(4.0 * phase) * 0.04)
    noise = rng.standard_normal(count)
    air = np.empty(count, dtype=np.float64)
    acc = 0.0
    coeff = float(np.exp(-2.0 * np.pi * 1300.0 / SR))
    for i in range(count):
        acc = coeff * acc + (1.0 - coeff) * noise[i]
        air[i] = acc
    envelope = np.ones(count, dtype=np.float64)
    attack = min(count // 3, int(0.08 * SR))
    release = min(count // 2, int(0.16 * SR))
    envelope[:attack] = np.linspace(0.0, 1.0, attack)
    envelope[-release:] *= np.linspace(1.0, 0.0, release)
    envelope *= 0.82 + 0.18 * np.sin(np.pi * np.clip(t / max(seconds, 0.01), 0.0, 1.0))
    return ((tone * (1.0 - breath) + air * breath * 2.4) * envelope).astype(np.float32)


def taiko(rng: np.random.Generator, seconds: float = 0.40, pitch: float = 74.0,
          punch: float = 1.0) -> np.ndarray:
    count = max(2, int(round(seconds * SR)))
    t = np.arange(count, dtype=np.float64) / SR
    f0 = pitch * (1.0 + 1.7 * np.exp(-t * 30.0))
    phase = 2.0 * np.pi * np.cumsum(f0) / SR
    body = np.sin(phase) * np.exp(-t * (5.2 / max(punch, 0.2)))
    body += 0.28 * np.sin(2.0 * phase) * np.exp(-t * 8.5)
    noise = rng.standard_normal(count)
    filtered = np.empty(count, dtype=np.float64)
    acc = 0.0
    for i in range(count):
        cutoff = 1600.0 * np.exp(-t[i] * 26.0) + 160.0
        coeff = float(np.exp(-2.0 * np.pi * cutoff / SR))
        acc = coeff * acc + (1.0 - coeff) * noise[i]
        filtered[i] = acc
    signal = body * 0.78 + filtered * np.exp(-t * 36.0) * 0.62 * punch
    out = signal.astype(np.float32)
    attack = min(count, int(0.003 * SR))
    out[:attack] *= np.linspace(0.0, 1.0, attack, dtype=np.float32)
    return out


def noise_hit(rng: np.random.Generator, seconds: float, cutoff: float,
              decay: float, pitch: float = 0.0) -> np.ndarray:
    count = max(2, int(round(seconds * SR)))
    t = np.arange(count, dtype=np.float64) / SR
    noise = rng.standard_normal(count)
    filtered = np.empty(count, dtype=np.float64)
    acc = 0.0
    coeff = float(np.exp(-2.0 * np.pi * cutoff / SR))
    for i in range(count):
        acc = coeff * acc + (1.0 - coeff) * noise[i]
        filtered[i] = acc
    envelope = np.exp(-t * decay)
    signal = filtered * envelope
    if pitch > 0.0:
        f0 = pitch * (1.0 + 0.8 * np.exp(-t * 40.0))
        phase = 2.0 * np.pi * np.cumsum(f0) / SR
        signal += np.sin(phase) * np.exp(-t * (decay * 0.45)) * 0.85
    out = signal.astype(np.float32)
    attack = min(count, max(2, int(0.002 * SR)))
    out[:attack] *= np.linspace(0.0, 1.0, attack, dtype=np.float32)
    return out


def whoosh(rng: np.random.Generator, seconds: float, start_hz: float, end_hz: float) -> np.ndarray:
    count = max(2, int(round(seconds * SR)))
    t = np.arange(count, dtype=np.float64) / SR
    noise = rng.standard_normal(count)
    filtered = np.empty(count, dtype=np.float64)
    acc = 0.0
    for i in range(count):
        cutoff = start_hz + (end_hz - start_hz) * (t[i] / max(seconds, 1e-4))
        coeff = float(np.exp(-2.0 * np.pi * cutoff / SR))
        acc = coeff * acc + (1.0 - coeff) * noise[i]
        filtered[i] = acc
    # 破风：中间鼓起，两头落下。
    position = t / max(seconds, 1e-4)
    envelope = np.sin(np.pi * np.clip(position, 0.0, 1.0)) ** 1.3
    return (filtered * envelope).astype(np.float32)


def metal(rng: np.random.Generator, seconds: float, base: float) -> np.ndarray:
    count = max(2, int(round(seconds * SR)))
    t = np.arange(count, dtype=np.float64) / SR
    ratios = (1.0, 1.53, 2.21, 2.97, 4.08)
    gains = (0.55, 0.32, 0.22, 0.12, 0.07)
    signal = np.zeros(count, dtype=np.float64)
    for ratio, gain in zip(ratios, gains):
        signal += gain * np.sin(2.0 * np.pi * base * ratio * t)
    signal *= np.exp(-t * 14.0)
    click = rng.standard_normal(count) * np.exp(-t * 80.0) * 0.25
    out = (signal + click).astype(np.float32)
    attack = min(count, int(0.0015 * SR))
    out[:attack] *= np.linspace(0.0, 1.0, attack, dtype=np.float32)
    return out


def pentatonic_phrase(rng: np.random.Generator, notes: list[tuple[float, float, float]],
                      kind: str) -> np.ndarray:
    """notes: (start_seconds, freq, duration)。"""
    end = max(start + dur for start, _, dur in notes) + 0.05
    mix = silence(end)
    for start, freq, dur in notes:
        if kind == "pluck":
            voice = karplus(rng, freq, dur, decay=0.997, brightness=0.38)
        else:
            voice = shaku(rng, freq, dur, breath=0.16)
        place(mix, voice, int(round(start * SR)), 1.0)
    return mix


def fade_oneshot(audio: np.ndarray, fade_in: float = 0.004, fade_out: float = 0.03) -> np.ndarray:
    count = audio.size
    attack = min(count // 4, int(fade_in * SR))
    release = min(count // 3, int(fade_out * SR))
    if attack > 1:
        audio[:attack] *= np.linspace(0.0, 1.0, attack, dtype=np.float32)
    if release > 1:
        audio[-release:] *= np.linspace(1.0, 0.0, release, dtype=np.float32)
    return audio


def bend_seam(audio: np.ndarray, width: int = 256) -> np.ndarray:
    width = min(width, audio.size // 8)
    delta = np.float32(audio[0] - audio[-1])
    audio[-width:] += delta * np.linspace(0.0, 1.0, width, dtype=np.float32)
    return audio


def finalize(audio: np.ndarray, loop: bool) -> np.ndarray:
    audio = np.asarray(audio, dtype=np.float32)
    audio -= np.mean(audio)
    peak = float(np.max(np.abs(audio)))
    if peak < 1e-6:
        raise RuntimeError("合成结果接近静音")
    audio *= np.float32(0.89 / peak)
    if loop:
        audio = bend_seam(audio)
        seam = abs(float(audio[0] - audio[-1]))
        if seam > 1e-4:
            raise RuntimeError(f"循环接缝仍有阶跃 {seam}")
    else:
        audio = fade_oneshot(audio)
    return audio


def mix_bed(seconds: float, tones: list[tuple[float, list[tuple[int, float]], float]],
            air: np.ndarray, air_gain: float, air_cycles: int) -> np.ndarray:
    count = int(round(seconds * SR))
    bed = np.zeros(count, dtype=np.float32)
    for freq, partials, gain in tones:
        bed += loop_tone(count, freq, partials) * np.float32(gain)
    if air.size != count:
        raise RuntimeError("空气声长度与曲子不一致")
    lfo = 0.72 + 0.28 * np.sin(2.0 * np.pi * air_cycles * np.arange(count) / count)
    bed += air * lfo.astype(np.float32) * np.float32(air_gain)
    return bed


def build_menu(rng: np.random.Generator) -> np.ndarray:
    seconds = 64.0
    count = int(round(seconds * SR))
    air = loop_air(count, rng, 700.0)
    bed = mix_bed(
        seconds,
        [
            (GONG["D3"], [(1, 0.55), (2, 0.16), (3, 0.05)], 0.22),
            (GONG["A3"], [(1, 0.28), (2, 0.08)], 0.16),
            (GONG["D2"], [(1, 0.40)], 0.10),
        ],
        air, 0.05, 4)
    melody = [
        (0.40, GONG["D4"], 3.2), (4.40, GONG["E4"], 3.2), (8.40, GONG["A4"], 3.4),
        (12.40, GONG["F#4"], 3.2), (16.40, GONG["B4"], 3.0), (20.40, GONG["A4"], 3.2),
        (24.40, GONG["F#4"], 3.2), (28.40, GONG["E4"], 3.4), (32.40, GONG["D4"], 3.2),
        (36.40, GONG["A3"], 3.4), (40.40, GONG["D4"], 3.2), (44.40, GONG["E4"], 3.0),
        (48.40, GONG["F#4"], 3.2), (52.40, GONG["A4"], 3.2), (56.40, GONG["F#4"], 3.0),
        (60.20, GONG["D4"], 3.2),
    ]
    for start, freq, dur in melody:
        place(bed, karplus(rng, freq, dur, decay=0.9972, brightness=0.34),
              int(round(start * SR)), 0.34)
    # 尺八只在乐句中段进入，避开循环边界。
    for start, freq, dur in (
        (8.0, GONG["D5"], 5.5), (24.0, GONG["B4"], 6.0), (40.0, GONG["A4"], 6.5),
    ):
        place(bed, shaku(rng, freq, dur, breath=0.22, vibrato_hz=3.6),
              int(round(start * SR)), 0.16)
    return finalize(bed, loop=True)


def build_battle(rng: np.random.Generator) -> np.ndarray:
    seconds = 64.0
    beat = SR // 2  # 120 BPM
    count = 128 * beat
    air = loop_air(count, rng, 500.0)
    bed = mix_bed(
        seconds,
        [
            (GONG["D2"], [(1, 0.62), (2, 0.12)], 0.16),
            (GONG["A2"], [(1, 0.30)], 0.08),
        ],
        air, 0.03, 8)
    ostinato = [GONG["D4"], GONG["E4"], GONG["F#4"], GONG["A4"],
                GONG["E4"], GONG["D4"], GONG["A4"], GONG["F#4"]]
    for index in range(128):
        start = index * beat
        if index % 2 == 0:
            drum = taiko(rng, 0.28 if index % 4 else 0.36, 82.0 if index % 8 else 68.0,
                         1.15 if index % 8 == 0 else 0.85)
            place(bed, drum, start, 0.72)
        else:
            tick = noise_hit(rng, 0.045, 2200.0, 70.0)
            place(bed, tick, start, 0.18)
        note = ostinato[index % len(ostinato)]
        # 最后一拍不再拨弦，避免余音跨过循环点。
        if index < 126:
            place(bed, karplus(rng, note, 0.22, decay=0.994, brightness=0.55),
                  start, 0.28)
    phrase = [GONG["D5"], GONG["E5"], GONG["A4"], GONG["B4"],
              GONG["A4"], GONG["F#4"], GONG["E4"], GONG["D4"]]
    for bar in range(0, 32, 2):
        for step, freq in enumerate(phrase):
            start = (bar * 4 + step) * beat
            if start > count - int(1.2 * SR):
                continue
            place(bed, shaku(rng, freq, 0.42, breath=0.12, vibrato_hz=5.0), start, 0.20)
    return finalize(bed[:count], loop=True)


def build_boss(rng: np.random.Generator) -> np.ndarray:
    beat = 37800  # 70 BPM，44100 * 60 / 70
    bars = 20
    count = bars * 4 * beat
    seconds = count / SR
    air = loop_air(count, rng, 280.0)
    bed = mix_bed(
        seconds,
        [
            (YU["D2"], [(1, 0.70), (2, 0.18), (3, 0.06)], 0.28),
            (YU["A2"], [(1, 0.22)], 0.10),
            (YU["F2"], [(1, 0.12)], 0.06),
        ],
        air, 0.04, 3)
    melody = [YU["D3"], YU["F3"], YU["A3"], YU["C4"], YU["A3"], YU["G3"], YU["F3"], YU["D3"]]
    for index in range(bars * 4):
        start = index * beat
        if index % 4 == 0 and index < bars * 4 - 4:
            punch = 1.45 if index % 16 == 0 else 1.1
            pitch = 52.0 if index % 16 == 0 else 64.0
            place(bed, taiko(rng, 0.62, pitch, punch), start, 0.9)
        elif index % 4 == 3 and index < bars * 4 - 2:
            place(bed, taiko(rng, 0.22, 118.0, 0.55), start + beat // 2, 0.35)
        if index % 2 == 0 and 4 <= index <= bars * 4 - 6:
            freq = melody[(index // 2) % len(melody)]
            place(bed, shaku(rng, freq, 1.35, breath=0.08, vibrato_hz=6.2), start, 0.18)
            place(bed, karplus(rng, freq * 2.0, 0.9, decay=0.995, brightness=0.3),
                  start, 0.16)
    return finalize(bed, loop=True)


def build_wind(rng: np.random.Generator) -> np.ndarray:
    count = 8 * SR
    air = loop_air(count, rng, 900.0)
    bed = air * np.float32(0.35)
    bed += loop_tone(count, 196.0, [(1, 0.04), (2, 0.02)]) * 0.2
    gust = 0.55 + 0.45 * np.sin(2.0 * np.pi * 3 * np.arange(count) / count)
    gust += 0.15 * np.sin(2.0 * np.pi * 7 * np.arange(count) / count)
    return finalize(bed * gust.astype(np.float32), loop=True)


def build_rain(rng: np.random.Generator) -> np.ndarray:
    count = 8 * SR
    air = loop_air(count, rng, 1800.0) * np.float32(0.18)
    bed = air.copy()
    # 雨点落在循环内部，首尾各留 40ms 不放瞬态。
    margin = int(0.04 * SR)
    drops = 90
    slots = np.linspace(margin, count - margin, drops, dtype=np.int64)
    for slot in slots:
        grain = noise_hit(rng, 0.03, 2400.0 + float(rng.uniform(0, 1800)), 90.0)
        place(bed, grain, int(slot), float(rng.uniform(0.15, 0.45)))
    return finalize(bed, loop=True)


def build_sfx(name: str, rng: np.random.Generator) -> np.ndarray:
    if name == "hit":
        audio = noise_hit(rng, 0.18, 900.0, 28.0, pitch=140.0)
    elif name == "slash":
        audio = whoosh(rng, 0.36, 500.0, 2800.0)
    elif name == "parry":
        audio = metal(rng, 0.22, 920.0)
    elif name == "heavy_hit":
        audio = noise_hit(rng, 0.32, 500.0, 12.0, pitch=78.0)
        place(audio, taiko(rng, 0.30, 60.0, 1.2), 0, 0.8)
    elif name == "punch":
        audio = noise_hit(rng, 0.12, 700.0, 36.0, pitch=95.0)
    elif name == "damage_taken":
        audio = shaku(rng, 196.0, 0.34, breath=0.45, vibrato_hz=8.0) * np.float32(0.7)
        audio += noise_hit(rng, 0.34, 400.0, 10.0, pitch=150.0) * np.float32(0.35)
    elif name == "death":
        audio = noise_hit(rng, 0.70, 350.0, 6.0, pitch=90.0)
        place(audio, whoosh(rng, 0.45, 300.0, 80.0), int(0.08 * SR), 0.5)
    elif name == "boss_death":
        audio = silence(1.40)
        place(audio, taiko(rng, 0.8, 48.0, 1.6), 0, 1.0)
        place(audio, taiko(rng, 0.7, 72.0, 1.2), int(0.08 * SR), 0.7)
        place(audio, noise_hit(rng, 1.2, 600.0, 3.5), int(0.02 * SR), 0.55)
        place(audio, metal(rng, 0.5, 180.0), int(0.05 * SR), 0.25)
    elif name == "dash":
        audio = whoosh(rng, 0.28, 250.0, 1900.0)
    elif name == "footstep":
        audio = noise_hit(rng, 0.10, 1400.0, 55.0, pitch=180.0)
    elif name == "ui_click":
        audio = noise_hit(rng, 0.07, 1800.0, 60.0)
    elif name == "ui_confirm":
        audio = silence(0.36)
        place(audio, karplus(rng, GONG["D5"], 0.30, decay=0.994, brightness=0.3), 0, 0.8)
        place(audio, karplus(rng, GONG["A5"], 0.24, decay=0.994, brightness=0.3), int(0.08 * SR), 0.7)
    elif name == "ui_cancel":
        audio = silence(0.18)
        place(audio, karplus(rng, GONG["F#3"], 0.16, decay=0.992, brightness=0.2), 0, 0.8)
        place(audio, karplus(rng, GONG["D3"], 0.14, decay=0.992, brightness=0.2), int(0.05 * SR), 0.7)
    elif name == "ui_coin":
        audio = silence(0.40)
        place(audio, karplus(rng, GONG["A5"], 0.28, decay=0.996, brightness=0.25), 0, 0.75)
        place(audio, karplus(rng, GONG["E6"], 0.26, decay=0.996, brightness=0.22), int(0.07 * SR), 0.7)
    elif name == "levelup":
        audio = silence(1.20)
        for index, note in enumerate(("D4", "E4", "A4", "D5")):
            place(audio, karplus(rng, GONG[note], 0.55, decay=0.997, brightness=0.32),
                  int(index * 0.16 * SR), 0.7)
        place(audio, shaku(rng, GONG["D5"], 0.7, breath=0.1), int(0.48 * SR), 0.25)
    elif name == "exp_pickup":
        audio = silence(0.22)
        place(audio, karplus(rng, GONG["A5"], 0.18, decay=0.993, brightness=0.2), 0, 0.6)
        place(audio, metal(rng, 0.12, 1760.0), int(0.02 * SR), 0.2)
    elif name == "special_skill":
        audio = silence(0.90)
        place(audio, shaku(rng, 220.0, 0.55, breath=0.28, vibrato_hz=6.0), 0, 0.45)
        place(audio, whoosh(rng, 0.40, 200.0, 2400.0), int(0.48 * SR), 0.7)
        place(audio, noise_hit(rng, 0.35, 500.0, 8.0, pitch=90.0), int(0.50 * SR), 0.45)
    elif name == "buff_activate":
        audio = silence(0.70)
        place(audio, shaku(rng, GONG["A4"], 0.65, breath=0.2, vibrato_hz=4.0), 0, 0.45)
        place(audio, shaku(rng, GONG["E5"], 0.55, breath=0.16, vibrato_hz=4.5), int(0.08 * SR), 0.35)
    elif name == "game_over":
        audio = silence(2.20)
        for index, note in enumerate(("D4", "A3", "F#3", "D3")):
            place(audio, karplus(rng, GONG[note], 0.8, decay=0.998, brightness=0.28),
                  int(index * 0.36 * SR), 0.65)
        place(audio, shaku(rng, GONG["D3"], 1.4, breath=0.25, vibrato_hz=3.2), int(0.7 * SR), 0.22)
    elif name == "victory":
        audio = silence(2.40)
        for index, note in enumerate(("D4", "F#4", "A4", "D5", "A4", "D5")):
            place(audio, karplus(rng, GONG[note], 0.7, decay=0.9975, brightness=0.34),
                  int(index * 0.22 * SR), 0.62)
        place(audio, shaku(rng, GONG["D5"], 1.0, breath=0.12), int(1.2 * SR), 0.2)
    else:
        raise KeyError(name)
    return finalize(audio, loop=False)


CATALOG = {
    "sword_hit.wav": "hit",
    "katana_whoosh.wav": "slash",
    "sword_clash.wav": "parry",
    "heavy_slash.wav": "heavy_hit",
    "punch_heavy.wav": "punch",
    "hurt_grunt.wav": "damage_taken",
    "body_fall.wav": "death",
    "big_crash.wav": "boss_death",
    "dash_whoosh.wav": "dash",
    "footstep_sand.wav": "footstep",
    "ui_tap.wav": "ui_click",
    "ui_confirm.wav": "ui_confirm",
    "ui_cancel.wav": "ui_cancel",
    "coin_pickup.wav": "ui_coin",
    "power_up.wav": "levelup",
    "sparkle_collect.wav": "exp_pickup",
    "magic_charge.wav": "special_skill",
    "buff_aura.wav": "buff_activate",
    "gentle_wind.wav": "ambient_wind",
    "light_rain.wav": "ambient_rain",
    "bgm_menu.wav": "bgm_menu",
    "bgm_battle.wav": "bgm_battle",
    "bgm_boss.wav": "bgm_boss",
    "game_over.wav": "game_over",
    "victory_fanfare.wav": "victory",
}

MIN_SECONDS = {
    "bgm_menu": 60.0, "bgm_battle": 60.0, "bgm_boss": 60.0,
    "ambient_wind": 4.0, "ambient_rain": 4.0,
}


def render(key: str) -> np.ndarray:
    rng = rng_for(key)
    if key == "bgm_menu":
        return build_menu(rng)
    if key == "bgm_battle":
        return build_battle(rng)
    if key == "bgm_boss":
        return build_boss(rng)
    if key == "ambient_wind":
        return build_wind(rng)
    if key == "ambient_rain":
        return build_rain(rng)
    return build_sfx(key, rng)


def write_wav(path: Path, audio: np.ndarray) -> None:
    pcm = np.clip(np.round(audio * PEAK), -PEAK, PEAK).astype("<i2")
    payload = pcm.tobytes()
    header = struct.pack(
        "<4sI4s4sIHHIIHH4sI",
        b"RIFF", 36 + len(payload), b"WAVE", b"fmt ", 16, 1, 1, SR,
        SR * 2, 2, 16, b"data", len(payload))
    path.write_bytes(header + payload)


def patch_meta(path: Path, streaming: bool) -> None:
    if not path.exists():
        return
    text = path.read_text(encoding="utf-8")
    if streaming:
        replacements = {
            "loadType: 0": "loadType: 2",
            "loadType: 1": "loadType: 2",
            "quality: 1": "quality: 0.35",
            "preloadAudioData: 1": "preloadAudioData: 0",
            "preloadAudioData: 0": "preloadAudioData: 0",
            "forceToMono: 0": "forceToMono: 1",
            "loadInBackground: 0": "loadInBackground: 1",
            "3D: 1": "3D: 0",
        }
    else:
        replacements = {
            "loadType: 2": "loadType: 0",
            "loadType: 1": "loadType: 0",
            "quality: 1": "quality: 0.6",
            "preloadAudioData: 0": "preloadAudioData: 1",
            "forceToMono: 0": "forceToMono: 1",
            "loadInBackground: 1": "loadInBackground: 0",
            "3D: 1": "3D: 0",
        }
    for old, new in replacements.items():
        text = text.replace(old, new, 1)
    path.write_text(text, encoding="utf-8", newline="\n")


def main() -> None:
    SOUND_DIR.mkdir(parents=True, exist_ok=True)
    for filename, key in CATALOG.items():
        print(f"render {key} -> {filename}", flush=True)
        audio = render(key)
        duration = audio.size / SR
        floor = MIN_SECONDS.get(key, 0.05)
        if duration + 1e-4 < floor:
            raise RuntimeError(f"{key} 时长 {duration:.3f}s 低于 {floor}")
        if key.startswith("bgm_") or key.startswith("ambient_"):
            middle = audio[audio.size // 2: audio.size // 2 + SR]
            rms = float(np.sqrt(np.mean(np.square(middle))))
            if rms < 0.02:
                raise RuntimeError(f"{key} 中段能量过低 {rms}")
        first_pack_keys = {"ui_click", "ui_confirm", "ui_cancel", "ui_coin"}
        path = (SOUND_DIR if key in first_pack_keys else ROOT / "Assets/DeferredAssets/Sounds") / filename
        path.parent.mkdir(parents=True, exist_ok=True)
        write_wav(path, audio)
        streaming = key.startswith("bgm_")
        patch_meta(path.with_suffix(path.suffix + ".meta"), streaming)
        digest = hashlib.sha256(path.read_bytes()).hexdigest()[:12]
        print(f"  {duration:.3f}s sha256={digest}", flush=True)


if __name__ == "__main__":
    main()
