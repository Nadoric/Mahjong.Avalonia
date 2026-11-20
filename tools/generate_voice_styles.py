"""Generate additional Mandarin recordings for the offline voice selector."""
import asyncio
import sys
import wave

import edge_tts
import numpy as np

from generate_female_voices import OUTPUT, PHRASES, RATE, decode_mp3

STYLES = {
    "lively": ("zh-CN-XiaoyiNeural", "+8%", "+8Hz"),
    "bright": ("zh-CN-YunxiNeural", "+3%", "+0Hz"),
    "steady": ("zh-CN-YunjianNeural", "-12%", "-4Hz"),
}


async def record(style, name, phrase, slots):
    voice, rate, pitch = STYLES[style]
    directory = OUTPUT / "voices" / style
    directory.mkdir(parents=True, exist_ok=True)
    path = directory / f"{name}.wav"

    if path.exists() and path.stat().st_size > 44:
        return

    async with slots:
        for attempt in range(3):
            try:
                async with asyncio.timeout(16):
                    speaker = edge_tts.Communicate(phrase, voice, rate=rate, pitch=pitch)
                    audio = bytearray()
                    async for chunk in speaker.stream():
                        if chunk["type"] == "audio":
                            audio.extend(chunk["data"])

                if not audio:
                    raise ValueError("Empty speech")

                samples = decode_mp3(bytes(audio))
                pcm = (np.clip(samples, -0.95, 0.95) * 32767).astype("<i2")
                temporary = path.with_suffix(".wav.tmp")

                with wave.open(str(temporary), "wb") as output:
                    output.setnchannels(1)
                    output.setsampwidth(2)
                    output.setframerate(RATE)
                    output.writeframes(pcm.tobytes())

                temporary.replace(path)
                return
            except (OSError, RuntimeError, ValueError, TimeoutError, edge_tts.exceptions.EdgeTTSException) as error:
                if attempt == 2:
                    raise RuntimeError(f"Cannot record {style}/{name}: {error}") from error

                await asyncio.sleep(0.7 * (attempt + 1))


async def main():
    slots = asyncio.Semaphore(8)

    async with asyncio.TaskGroup() as group:
        for style in STYLES:
            for name, phrase in PHRASES.items():
                group.create_task(record(style, name, phrase, slots))

    print(f"Ready: {len(STYLES)} additional voices, {len(PHRASES)} phrases each")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    asyncio.run(main())
