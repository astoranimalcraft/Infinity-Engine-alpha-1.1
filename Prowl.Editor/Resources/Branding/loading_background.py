#!/usr/bin/env python3
"""Generate the Infinity Engine loading backdrop.

Pure Python on purpose: the repository ships the generated PNG, and this script is the editable
source for the artwork. Run it from this folder with:

    python3 loading_background.py

It writes loading_background.png next to this file. No third-party packages are required.
"""

from __future__ import annotations

import argparse
import math
import random
import struct
import zlib
from pathlib import Path


def _chunk(tag: bytes, data: bytes) -> bytes:
    return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)


def _glow(x: float, y: float, cx: float, cy: float, radius: float, strength: float) -> float:
    dx = x - cx
    dy = y - cy
    return strength * math.exp(-(dx * dx + dy * dy) / (2.0 * radius * radius))


def render(width: int, height: int) -> bytes:
    rng = random.Random(1107)
    stars = []
    for _ in range(max(180, (width * height) // 3500)):
        stars.append((rng.random(), rng.random() ** 1.35, rng.random(), rng.choice((1, 1, 1, 2))))

    pixels = bytearray(width * height * 3)
    for py in range(height):
        y = py / max(1, height - 1)
        for px in range(width):
            x = px / max(1, width - 1)

            # Deep space gradient, slightly lighter toward the lower horizon.
            r = 5.0 + 20.0 * y
            g = 6.0 + 13.0 * y
            b = 15.0 + 33.0 * y

            # Three soft nebulae: cold blue left, violet right, magenta horizon.
            blue = _glow(x, y, 0.18, 0.28, 0.20, 1.0)
            violet = _glow(x, y, 0.82, 0.20, 0.24, 0.85)
            horizon = _glow(x, y, 0.50, 1.10, 0.42, 0.75)
            r += 16.0 * blue + 54.0 * violet + 38.0 * horizon
            g += 44.0 * blue + 18.0 * violet + 12.0 * horizon
            b += 68.0 * blue + 82.0 * violet + 58.0 * horizon

            # A faint diagonal aurora keeps the center from looking empty.
            band = abs((x * 0.72 + y * 0.48) - 0.56)
            aurora = max(0.0, 1.0 - band / 0.12) ** 2 * (1.0 - y * 0.45)
            r += 8.0 * aurora
            g += 20.0 * aurora
            b += 34.0 * aurora

            # Soft horizon light and a vignette so the loading card always reads.
            glow = max(0.0, 1.0 - abs(y - 0.92) / 0.18)
            r += 15.0 * glow
            g += 10.0 * glow
            b += 26.0 * glow
            vignette = max(0.0, (abs(x - 0.5) * 1.6) ** 2 + (abs(y - 0.5) * 1.2) ** 2 - 0.55)
            darken = max(0.45, 0.82 - vignette * 0.35)
            r *= darken
            g *= darken
            b *= darken

            i = (py * width + px) * 3
            pixels[i] = int(max(0, min(255, r)))
            pixels[i + 1] = int(max(0, min(255, g)))
            pixels[i + 2] = int(max(0, min(255, b)))

    # Draw the star field after the gradient so the per-pixel loop stays cheap.
    for sx, sy, brightness, size in stars:
        cx = int(sx * (width - 1))
        cy = int(sy * (height - 1))
        value = int(100.0 + 155.0 * brightness)
        radius = 1 if size == 2 else 0
        for oy in range(-radius, radius + 1):
            for ox in range(-radius, radius + 1):
                x = cx + ox
                y = cy + oy
                if not (0 <= x < width and 0 <= y < height):
                    continue
                falloff = 1.0 if ox == 0 and oy == 0 else 0.32
                i = (y * width + x) * 3
                pixels[i] = min(255, int(pixels[i] + value * falloff))
                pixels[i + 1] = min(255, int(pixels[i + 1] + value * falloff))
                pixels[i + 2] = min(255, int(pixels[i + 2] + value * 1.04 * falloff))

    stride = width * 3
    return b"".join(b"\x00" + bytes(pixels[y * stride:(y + 1) * stride]) for y in range(height))


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--width", type=int, default=1920)
    parser.add_argument("--height", type=int, default=1080)
    parser.add_argument("--out", type=Path, default=Path(__file__).with_name("loading_background.png"))
    args = parser.parse_args()

    width = max(320, args.width)
    height = max(180, args.height)
    pixels = render(width, height)
    png = b"\x89PNG\r\n\x1a\n"
    png += _chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
    png += _chunk(b"IDAT", zlib.compress(pixels, 9))
    png += _chunk(b"IEND", b"")
    args.out.write_bytes(png)
    print(f"wrote {args.out} ({width}x{height}, {len(png) / 1024:.0f} KiB)")


if __name__ == "__main__":
    main()
