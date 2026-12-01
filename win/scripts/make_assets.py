#!/usr/bin/env python3
"""Generates the Windows app's assets (committed; rerun only to change them).

- src/SlyyShot/Assets/{capture,copy,trash}.wav: short synthesized sounds (no third-party audio,
  no licence questions). capture = bright "tink", copy = soft "pop", trash = short noise swoosh.
- src/SlyyShot/Assets/slyyshot.ico: from mac/Resources/AppIcon.png (mac/scripts/make_icon.py), margin cropped (needs Pillow).
- installer/wizard*.bmp: Inno Setup side image (light, mark, name; spec REL-06) at 100 % and 200 %, and the small
  top-right image (the icon). No version in the image: it would go stale.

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


INSTALLER = ROOT / "win" / "installer"
INK = (0x0A, 0x0A, 0x0A)
ACCENT = (0x2B, 0x3B, 0xFF)
PAPER = (0xF4, 0xF4, 0xF2)
MUTED = (0x5C, 0x5C, 0x5C)  # secondary text on paper, 6.4:1


def app_icon():
    """The Mac icon without its 100/1024 macOS grid margin: Windows icons fill their square."""
    from PIL import Image
    src = Image.open(ROOT / "mac" / "Resources" / "AppIcon.png").convert("RGBA")
    m = round(src.width * 100 / 1024)
    return src.crop((m, m, src.width - m, src.height - m))


def font(size, bold=False):
    """A system sans for the installer image (rendered once here, nothing bundled)."""
    from PIL import ImageFont
    for name in (["Helvetica.ttc", "Arial Bold.ttf", "arialbd.ttf", "DejaVuSans-Bold.ttf"] if bold else
                 ["Helvetica.ttc", "Arial.ttf", "arial.ttf", "DejaVuSans.ttf"]):
        for folder in ("/System/Library/Fonts", "/System/Library/Fonts/Supplemental", "C:/Windows/Fonts", "/usr/share/fonts/truetype/dejavu"):
            try:
                return ImageFont.truetype(f"{folder}/{name}", size, index=1 if bold and name.endswith(".ttc") else 0)
            except OSError:
                continue
    return ImageFont.load_default(size)


def wizard(scale):
    """164 x 314 (x scale): light (paper) panel, blue dot + "slyy", product name, site at the bottom."""
    from PIL import Image, ImageDraw
    w, h = 164 * scale, 314 * scale
    img = Image.new("RGB", (w, h), PAPER)
    d = ImageDraw.Draw(img)
    x, y = 18 * scale, 24 * scale
    r = 5 * scale
    d.ellipse([x, y + 4 * scale, x + 2 * r, y + 4 * scale + 2 * r], fill=ACCENT)
    d.text((x + 2 * r + 8 * scale, y - 2 * scale), "slyy", font=font(18 * scale, bold=True), fill=INK)
    d.text((x, y + 44 * scale), "Slyy Shot", font=font(15 * scale, bold=True), fill=INK)
    d.text((x, y + 66 * scale), "Screenshots, marked up", font=font(10 * scale), fill=MUTED)
    d.text((x, h - 36 * scale), "slyy.ai/tools/shot", font=font(10 * scale), fill=MUTED)
    path = INSTALLER / f"wizard-{100 * scale}.bmp"
    img.save(path)
    print("wrote", path.relative_to(ROOT))


def wizard_small(scale):
    """55 x 55 (x scale) top-right image on the inner pages: the icon on white."""
    from PIL import Image
    side = 55 * scale
    img = Image.new("RGB", (side, side), (255, 255, 255))
    ico = app_icon().resize((side - 6 * scale, side - 6 * scale), Image.LANCZOS)
    img.paste(ico, (3 * scale, 3 * scale), ico)
    path = INSTALLER / f"wizard-small-{100 * scale}.bmp"
    img.save(path)
    print("wrote", path.relative_to(ROOT))


def icon():
    src = app_icon()
    path = ASSETS / "slyyshot.ico"
    src.save(path, sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
    print("wrote", path.relative_to(ROOT))


if __name__ == "__main__":
    ASSETS.mkdir(parents=True, exist_ok=True)
    write_wav("capture.wav", tink())
    write_wav("copy.wav", pop())
    write_wav("trash.wav", swoosh())
    icon()
    for k in (1, 2):
        wizard(k)
        wizard_small(k)
