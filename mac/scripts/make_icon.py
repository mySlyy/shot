#!/usr/bin/env python3
"""Draws the app icon (spec APP-05): light (white) rounded square with a hairline edge, ink viewfinder corners, Slyy-blue dot.

Writes mac/Resources/AppIcon.png (1024 px, macOS icon grid: 824 px body, 100 px margin).
win/scripts/make_assets.py builds the Windows .ico from it. Both are committed; rerun only to change the icon.
Needs Pillow. Usage: python3 mac/scripts/make_icon.py
"""
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "mac" / "Resources" / "AppIcon.png"

INK = (0x0A, 0x0A, 0x0A, 255)
WHITE = (255, 255, 255, 255)
RULE = (0xD4, 0xD4, 0xD4, 255)  # hairline edge: keeps the white body visible on white / light backgrounds
ACCENT = (0x2B, 0x3B, 0xFF, 255)

SIZE = 1024
SS = 4  # supersampling for smooth edges


def draw(size: int) -> Image.Image:
    big = size * SS
    img = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Body: 824/1024 of the canvas, corner radius ~22.5% of the body (Apple's grid).
    margin = round(big * 100 / 1024)
    body = big - 2 * margin
    # Light body: white with a hairline edge (spec APP-05, light icon), 4/1024 px.
    d.rounded_rectangle([margin, margin, margin + body, margin + body], radius=round(body * 0.225), fill=WHITE,
                        outline=RULE, width=round(big * 4 / 1024))
    # Viewfinder on an 80-unit grid placed in the inner 62.5% of the body (design board 6).
    unit = body * 0.625 / 80
    ox = oy = margin + body * 0.1875
    stroke = 7 * unit

    def p(x, y):
        return (ox + x * unit, oy + y * unit)

    # Corner arms as filled rectangles (square caps), each 18 units long.
    arms = [((4, 4), (22, 4)), ((4, 4), (4, 22)), ((58, 4), (76, 4)), ((76, 4), (76, 22)),
            ((76, 58), (76, 76)), ((58, 76), (76, 76)), ((4, 76), (22, 76)), ((4, 58), (4, 76))]
    h = stroke / 2
    for (x1, y1), (x2, y2) in arms:
        a, b = p(x1, y1), p(x2, y2)
        d.rectangle([min(a[0], b[0]) - h, min(a[1], b[1]) - h, max(a[0], b[0]) + h, max(a[1], b[1]) + h], fill=INK)
    c = p(40, 40)
    r = 11 * unit
    d.ellipse([c[0] - r, c[1] - r, c[0] + r, c[1] + r], fill=ACCENT)
    return img.resize((size, size), Image.LANCZOS)


if __name__ == "__main__":
    draw(SIZE).save(OUT, optimize=True)
    print("wrote", OUT.relative_to(ROOT))
