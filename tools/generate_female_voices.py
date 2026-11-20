"""Generate offline-packaged Chinese female callout WAVs via public Edge TTS.

Source: Microsoft Edge online neural TTS, voice zh-CN-XiaoxiaoNeural (public, no API key).
These are synthesized voices, not human recordings. Resulting WAVs are shipped in the app
for fully offline playback. Light SFX (click/draw/discard/shuffle) are not generated here.
"""
from __future__ import annotations

import asyncio
import json
import wave
from pathlib import Path

import edge_tts
import miniaudio
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "artifacts" / "audio-source"
RATE = 44100
VOICE = "zh-CN-XiaoxiaoNeural"
RATE_ADJ = "-6%"
PITCH_ADJ = "+4Hz"

NUMBERS = ["一", "二", "三", "四", "五", "六", "七", "八", "九"]
SUITS = {"m": "万", "p": "筒", "s": "条"}
HONORS = ["东风", "南风", "西风", "北风", "白板", "发财", "红中"]

PHRASES = {
    "peng": "碰",
    "kong": "杠",
    "hu": "胡了",
    "selfdraw": "自摸",
    "drawround": "流局",
}

for suit, name in SUITS.items():
    for index, number in enumerate(NUMBERS, start=1):
        PHRASES[f"tile-{suit}{index}"] = number + name

for index, honor in enumerate(HONORS, start=1):
    PHRASES[f"tile-z{index}"] = honor


def decode_mp3(data: bytes) -> np.ndarray:
    decoded = miniaudio.decode(data, output_format=miniaudio.SampleFormat.SIGNED16)
    samples = np.frombuffer(decoded.samples, dtype="<i2").astype(np.float64) / 32768.0
    if decoded.nchannels > 1:
        samples = samples.reshape(-1, decoded.nchannels).mean(axis=1)
    if decoded.sample_rate != RATE:
        duration = len(samples) / decoded.sample_rate
        samples = np.interp(
            np.linspace(0, len(samples) - 1, int(duration * RATE)),
            np.arange(len(samples)),
            samples,
        )
    # Trim silence and leave a short tail so words are not cut off.
    mask = np.flatnonzero(np.abs(samples) > 0.008)
    if len(mask):
        begin = max(0, int(mask[0]) - int(RATE * 0.02))
        end = min(len(samples), int(mask[-1]) + int(RATE * 0.12))
        samples = samples[begin:end]
    peak = max(float(np.max(np.abs(samples))), 0.01)
    return samples * (0.58 / peak)


async def synthesize(text: str) -> bytes:
    communicate = edge_tts.Communicate(
        text,
        VOICE,
        rate=RATE_ADJ,
        pitch=PITCH_ADJ,
    )
    chunks = []
    async for chunk in communicate.stream():
        if chunk["type"] == "audio":
            chunks.append(chunk["data"])
    if not chunks:
        raise RuntimeError(f"No audio returned for: {text}")
    return b"".join(chunks)


async def main() -> None:
    OUTPUT.mkdir(parents=True, exist_ok=True)
    manifest = {
        "engine": "Microsoft Edge TTS (public neural, no API key)",
        "voice": VOICE,
        "rate": RATE_ADJ,
        "pitch": PITCH_ADJ,
        "note": "Synthesized female Chinese speech packaged for offline play. Not a human performance.",
        "clips": {},
    }
    for name, text in PHRASES.items():
        last_error = None
        for attempt in range(3):
            try:
                mp3 = await synthesize(text)
                samples = decode_mp3(mp3)
                pcm = np.clip(samples, -0.95, 0.95)
                data = (pcm * 32767).astype("<i2")
                path = OUTPUT / f"{name}.wav"
                with wave.open(str(path), "wb") as out:
                    out.setnchannels(1)
                    out.setsampwidth(2)
                    out.setframerate(RATE)
                    out.writeframes(data.tobytes())
                manifest["clips"][name] = {
                    "text": text,
                    "durationSeconds": round(len(data) / RATE, 3),
                    "peak": round(float(np.max(np.abs(pcm))), 3),
                }
                print(f"OK {name} {text} {manifest['clips'][name]['durationSeconds']}s")
                last_error = None
                break
            except Exception as error:  # noqa: BLE001
                last_error = error
                print(f"RETRY {name} attempt {attempt + 1}: {error}")
                await asyncio.sleep(1.2)
        if last_error is not None:
            raise last_error

    (OUTPUT / "SOURCE.json").write_text(
        json.dumps(manifest, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )
    print("DONE", len(manifest["clips"]))


if __name__ == "__main__":
    asyncio.run(main())