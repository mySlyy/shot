#!/usr/bin/env python3
"""Generates the Windows app's assets (committed; rerun only to change them).

- src/SlyyShot/Assets/{capture,copy,trash}.wav: short synthesized sounds (no third-party audio,
  no licence questions). capture = bright "tink", copy = soft "pop", trash = short noise swoosh.
- src/SlyyShot/Assets/slyyshot.ico: from mac/Resources/AppIcon.png (needs Pillow).

Usage: python3 win/scripts/make_assets.py
"""
import math
import random
import struct
import wave
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "win" / "src" / "SlyyShot" / "Assets"
RATE = 44100


def write_wav(name, samples):
    """16-bit mono PCM."""
    path = ASSETS / name
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, s)) * 32767)) for s in samples))
    print("wrote", path.relative_to(ROOT))


def tink():
    """Bright, short bell: 2.6 kHz + 5.2 kHz partial, fast decay (capture)."""
    n = int(RATE * 0.18)
    return [0.35 * math.exp(-t / (RATE * 0.035)) * (math.sin(2 * math.pi * 2600 * t / RATE)
            + 0.3 * math.sin(2 * math.pi * 5200 * t / RATE)) for t in range(n)]


def pop():
    """Soft pop: sine sweeping 900 -> 300 Hz, very short (copy)."""
    n = int(RATE * 0.09)
    out, phase = [], 0.0
    for t in range(n):
        f = 300 + 600 * math.exp(-t / (RATE * 0.015))
        phase += 2 * math.pi * f / RATE
        attack = min(1.0, t / (RATE * 0.003))
        out.append(0.45 * attack * math.exp(-t / (RATE * 0.025)) * math.sin(phase))
    return out


def swoosh():
    """Short filtered noise swoosh (trash)."""
    random.seed(7)
    n = int(RATE * 0.28)
    out, lp = [], 0.0
    for t in range(n):
        x = t / n
        env = math.sin(math.pi * x) ** 2
        cutoff = 0.05 + 0.25 * x  # brighter towards the end
        lp += cutoff * (random.uniform(-1, 1) - lp)
        out.append(0.6 * env * lp)
    return out


def icon():
    from PIL import Image
    src = Image.open(ROOT / "mac" / "Resources" / "AppIcon.png").convert("RGBA")
    path = ASSETS / "slyyshot.ico"
    src.save(path, sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
    print("wrote", path.relative_to(ROOT))


if __name__ == "__main__":
    ASSETS.mkdir(parents=True, exist_ok=True)
    write_wav("capture.wav", tink())
    write_wav("copy.wav", pop())
    write_wav("trash.wav", swoosh())
    icon()
