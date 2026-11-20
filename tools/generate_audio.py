"""Generate original light mahjong effects; optional locally synthesized Chinese callouts.

Run generate_female_voices.py and generate_voice_styles.py first.
The shipped WAV files are ready to use; generation is not part of normal builds.
"""
from pathlib import Path
import json
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "src/Mahjong.App/Assets/Audio"
VOICES = ROOT / "artifacts/audio-source"
RATE = 44100
rng = np.random.default_rng(20261118)


def tone(frequency, duration, amplitude=0.15):
    t = np.arange(int(duration * RATE)) / RATE
    attack = np.minimum(t / 0.008, 1)
    envelope = attack * np.exp(-t * 7 / duration)
    return amplitude * envelope * (
        np.sin(2 * np.pi * frequency * t)
        + 0.23 * np.sin(2 * np.pi * frequency * 2 * t)
        + 0.08 * np.sin(2 * np.pi * frequency * 3 * t))


def tap(duration=0.14, pitch=1380, amplitude=0.4):
    t = np.arange(int(duration * RATE)) / RATE
    noise = rng.normal(0, 1, t.size)
    noise = np.convolve(noise, [0.2, 0.6, 0.2], mode="same")
    attack = np.minimum(t / 0.0015, 1)
    signal = (
        0.55 * np.sin(2 * np.pi * pitch * t) * np.exp(-t * 85)
        + 0.25 * np.sin(2 * np.pi * pitch * 2.7 * t) * np.exp(-t * 120)
        + 0.35 * noise * np.exp(-t * 110))
    return signal * attack * amplitude


def mix(parts, duration=None):
    count = max(int(start * RATE) + len(data) for start, data in parts)
    result = np.zeros(max(count, int((duration or 0) * RATE)))

    for start, data in parts:
        position = int(start * RATE)
        result[position:position + len(data)] += data

    fade = min(256, len(result))
    result[:fade] *= np.linspace(0, 1, fade)
    result[-fade:] *= np.linspace(1, 0, fade)
    return result


def voice(name, style=None):
    directory = VOICES if style is None else VOICES / "voices" / style
    path = directory / (name + ".wav")

    with wave.open(str(path), "rb") as source:
        if source.getsampwidth() != 2:
            raise ValueError("Expected 16-bit local voice")
        data = np.frombuffer(source.readframes(source.getnframes()), dtype="<i2")
        channels = source.getnchannels()
        data = data.reshape(-1, channels).mean(axis=1) / 32768.0
        source_rate = source.getframerate()

    nonzero = np.flatnonzero(np.abs(data) > 0.004)

    if len(nonzero):
        begin = max(0, nonzero[0] - int(source_rate * 0.015))
        end = min(len(data), nonzero[-1] + int(source_rate * 0.08))
        data = data[begin:end]

    # Slightly brisk delivery gives the short calls a lighter, playful feel.
    duration = len(data) / source_rate / 1.055
    sample_times = np.arange(int(duration * RATE)) * source_rate * 1.055 / RATE
    data = np.interp(sample_times, np.arange(len(data)), data)
    maximum = max(np.max(np.abs(data)), 0.01)
    return data * (0.60 / maximum)


OUTPUT.mkdir(parents=True, exist_ok=True)
clips = {}
clips["click"] = mix([(0, tone(1175, 0.075, 0.10))])
clips["draw"] = mix([(0, tap(0.10, 1850, 0.22))])
clips["discard"] = mix([(0, tap(0.15, 1250, 0.43)), (0.027, tap(0.08, 2300, 0.10))])
# 从短促的洗牌碰撞过渡到落牌和清亮的两音开局提示。
shuffle_steps = [
    (0.000, 980, 0.22),
    (0.020, 1390, 0.19),
    (0.046, 1120, 0.27),
    (0.074, 1530, 0.19),
    (0.107, 1030, 0.23),
    (0.146, 1490, 0.21),
    (0.186, 1175, 0.24),
    (0.232, 790, 0.40),
]
clips["shuffle"] = mix(
    [(start, tap(0.085, pitch, strength)) for start, pitch, strength in shuffle_steps]
    + [(0.247, tone(784, 0.235, 0.23)),
       (0.324, tone(1174.66, 0.216, 0.27)),
       (0.324, tone(587.33, 0.216, 0.075))])

tile_names = [f"tile-{suit}{rank}" for suit in "mps" for rank in range(1, 10)]
tile_names += [f"tile-z{rank}" for rank in range(1, 8)]

for style in (None, "lively", "bright", "steady"):
    prefix = "" if style is None else f"voices/{style}/"

    for name in ("peng", "kong", "hu", "selfdraw", "drawround"):
        parts = [(0.0, tap(0.08, 1180, 0.10)), (0.05, voice(name, style))]

        if name in ("hu", "selfdraw"):
            parts.append((0.04, tone(784, 0.28, 0.035)))

        clips[prefix + name] = mix(parts)

    # 每张牌由轻微的落牌声和完整的中文牌名组成。
    for name in tile_names:
        clips[prefix + name] = mix([(0, clips["discard"] * 0.55), (0.05, voice(name, style))])

manifest = {}

for name, signal in clips.items():
    signal = np.clip(signal, -0.92, 0.92)
    data = (signal * 32767).astype("<i2")

    file_path = OUTPUT / (name + ".wav")
    file_path.parent.mkdir(parents=True, exist_ok=True)

    with wave.open(str(file_path), "wb") as output:
        output.setnchannels(1)
        output.setsampwidth(2)
        output.setframerate(RATE)
        output.writeframes(data.tobytes())

    manifest[name] = {"durationSeconds": round(len(data) / RATE, 3), "peak": round(float(np.max(np.abs(signal))), 3)}

(OUTPUT / "MANIFEST.json").write_text(
    json.dumps(manifest, indent=4) + "\n", encoding="utf-8")
print(f"Generated {len(manifest)} clips, opening cue {manifest['shuffle']['durationSeconds']}s")
