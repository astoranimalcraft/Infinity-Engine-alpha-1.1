#!/usr/bin/env python3
"""Draw the Infinity Engine mark and write every icon the editor and player read.

Run from the repository root:
    python Tools/Branding/generate_logo.py

The default mark is the classic Infinity Engine tile: two white lobes with violet discs and a
small centre ring on a dark navy rounded tile. The transparent project icon uses the same mark.
Both are written as multi-size .ico and .png, plus the RGBA blob the runtime window uses for its
title bar and taskbar button.

Pass --neon to generate the alternate neon-ribbon variant instead.
"""

from __future__ import annotations

import math
import struct
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
BRANDING = ROOT / "Prowl.Editor" / "Resources" / "Branding"
SIZES = (16, 24, 32, 48, 64, 128, 256)
MASTER = 1024
SS = 2

CYAN = (35, 217, 255)
BLUE = (59, 130, 246)
VIOLET = (168, 85, 247)
BLACK = (0, 0, 0)


def lerp(a: tuple[int, int, int], b: tuple[int, int, int], t: float) -> tuple[int, int, int]:
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3))


def downsample(master: Image.Image, edge: int) -> Image.Image:
    return master.resize((edge, edge), Image.LANCZOS)


def write_rgba(master: Image.Image, file_name: str) -> None:
    chunks = []
    for edge in SIZES:
        frame = downsample(master, edge)
        chunks.append(struct.pack("<ii", edge, edge) + frame.tobytes())
    data = struct.pack("<i", len(chunks)) + b"".join(chunks)
    (ROOT / "Prowl.Editor" / "Resources" / file_name).write_bytes(data)


def save_set(engine: Image.Image, project: Image.Image) -> None:
    BRANDING.mkdir(parents=True, exist_ok=True)
    engine.save(BRANDING / "InfinityEngine.png", optimize=True)
    engine.save(BRANDING / "InfinityEngine.ico", sizes=[(s, s) for s in SIZES], format="ICO")
    engine.save(BRANDING / "InfinityLogoColor.png", optimize=True)

    project.save(BRANDING / "InfinityProject.png", optimize=True)
    project.save(BRANDING / "InfinityProject.ico", sizes=[(s, s) for s in SIZES], format="ICO")
    project.save(BRANDING / "InfinityLogoTransparent.png", optimize=True)
    downsample(project, 512).save(BRANDING / "InfinityProject-512.png", optimize=True)

    mask = Image.new("RGBA", engine.size, (255, 255, 255, 0))
    mask.putalpha(project.getchannel("A"))
    mask.save(BRANDING / "InfinityLogo.png", optimize=True)

    write_rgba(engine, "prowl-icon.rgba")
    write_rgba(project, "prowl-project-icon.rgba")


# ---------------------------------------------------------------- classic mark

def classic_background(size: int) -> Image.Image:
    image = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    for y in range(size):
        t = y / max(1, size - 1)
        draw.line((0, y, size, y), fill=(*lerp((14, 12, 27), (30, 21, 52), t), 255))

    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size - 1, size - 1), radius=round(size * 0.20), fill=255)
    image.putalpha(mask)

    halo = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    hd = ImageDraw.Draw(halo)
    cx = cy = size / 2
    for r in range(round(size * 0.42), 0, -max(1, size // 256)):
        alpha = max(0, round(34 * (1 - r / (size * 0.42))))
        hd.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(116, 78, 230, alpha))
    image.alpha_composite(halo.filter(ImageFilter.GaussianBlur(size * 0.035)))
    return image


def radial_disc(radius: int, center: tuple[int, int, int], edge: tuple[int, int, int]) -> Image.Image:
    diameter = radius * 2
    disc = Image.new("RGBA", (diameter, diameter), (0, 0, 0, 0))
    draw = ImageDraw.Draw(disc)
    for r in range(radius, 0, -1):
        t = r / radius
        color = lerp(center, edge, t ** 0.85)
        draw.ellipse((radius - r, radius - r, radius + r, radius + r), fill=(*color, 255))
    return disc


def classic_mark(size: int, with_background: bool) -> Image.Image:
    canvas = classic_background(size) if with_background else Image.new("RGBA", (size, size), (0, 0, 0, 0))
    scale = size / MASTER

    white_centers = ((384 * scale, 512 * scale), (640 * scale, 512 * scale))
    white_radius = 160 * scale
    purple_centers = ((388 * scale, 512 * scale), (636 * scale, 512 * scale))
    purple_radius = round(100 * scale)

    white_mask = Image.new("L", (size, size), 0)
    wd = ImageDraw.Draw(white_mask)
    for cx, cy in white_centers:
        wd.ellipse((cx - white_radius, cy - white_radius, cx + white_radius, cy + white_radius), fill=255)

    glow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    glow.putalpha(white_mask.filter(ImageFilter.GaussianBlur(size * 0.012)).point(lambda v: int(v * 0.55)))
    glow_color = Image.new("RGBA", (size, size), (255, 255, 255, 255))
    glow_color.putalpha(glow.getchannel("A"))
    canvas = Image.alpha_composite(canvas, glow_color)

    white = Image.new("RGBA", (size, size), (255, 255, 255, 255))
    white.putalpha(white_mask)
    canvas = Image.alpha_composite(canvas, white)

    for (px, py) in purple_centers:
        disc = radial_disc(purple_radius, (62, 46, 113), (142, 102, 255))
        canvas.alpha_composite(disc, (round(px - purple_radius), round(py - purple_radius)))

    ring_outer = round(36 * scale)
    ring_inner = round(20 * scale)
    cx = cy = size / 2
    ring = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    rd = ImageDraw.Draw(ring)
    rd.ellipse((cx - ring_outer, cy - ring_outer, cx + ring_outer, cy + ring_outer), fill=(142, 102, 255, 255))
    rd.ellipse((cx - ring_inner, cy - ring_inner, cx + ring_inner, cy + ring_inner), fill=(255, 255, 255, 255))
    canvas = Image.alpha_composite(canvas, ring)
    return canvas


# ---------------------------------------------------------------- neon variant

def infinity_points(scale: float, width: float) -> list[tuple[float, float]]:
    cx = MASTER * 0.5 * scale
    cy = MASTER * 0.5 * scale
    out: list[tuple[float, float]] = []
    steps = 720
    for i in range(steps + 1):
        t = i / steps * math.tau
        x = math.sin(t)
        y = math.sin(t) * math.cos(t) * 0.78
        out.append((cx + x * width * scale, cy + y * width * scale))
    return out


def neon_gradient(size: int) -> Image.Image:
    image = Image.new("RGBA", (size, size))
    draw = ImageDraw.Draw(image)
    for x in range(size):
        t = x / max(1, size - 1)
        color = lerp(CYAN, BLUE, t * 2) if t < 0.5 else lerp(BLUE, VIOLET, (t - 0.5) * 2)
        draw.line([(x, 0), (x, size)], fill=color + (255,))
    return image


def neon_background(size: int) -> Image.Image:
    image = Image.new("RGBA", (size, size), BLACK + (255,))
    draw = ImageDraw.Draw(image)
    radius = int(size * 0.20)
    draw.rounded_rectangle((1, 1, size - 2, size - 2), radius=max(1, radius - 1),
                           outline=(42, 47, 62, 255), width=max(1, size // 220))
    return image


def stroke_mask(size: int, pts: list[tuple[float, float]], width: float) -> Image.Image:
    mask = Image.new("L", (size, size), 0)
    draw = ImageDraw.Draw(mask)
    draw.line(pts, fill=255, width=int(width))
    radius = width * 0.5
    for x, y in pts:
        draw.ellipse((x - radius, y - radius, x + radius, y + radius), fill=255)
    return mask


def neon_mark(size: int, width: float, with_background: bool) -> Image.Image:
    pts = infinity_points(size / MASTER, width)
    tint = neon_gradient(size)
    canvas = neon_background(size) if with_background else Image.new("RGBA", (size, size), (0, 0, 0, 0))

    glow_mask = stroke_mask(size, pts, width * 0.46).filter(ImageFilter.GaussianBlur(size * 0.020))
    glow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    glow.paste(tint, (0, 0), glow_mask.point(lambda v: int(v * 0.55)))
    canvas = Image.alpha_composite(canvas, glow)

    if not with_background:
        rim_mask = stroke_mask(size, pts, width * 0.13).filter(ImageFilter.GaussianBlur(size * 0.003))
        layer = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        layer.paste((8, 10, 20, 90), (0, 0), rim_mask)
        canvas = Image.alpha_composite(canvas, layer)

    body = stroke_mask(size, pts, width * 0.260)
    tube = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    tube.paste(tint, (0, 0), body)
    canvas = Image.alpha_composite(canvas, tube)

    core = stroke_mask(size, pts, width * 0.060).point(lambda v: int(v * 0.50))
    highlight = Image.new("RGBA", (size, size), (255, 255, 255, 255))
    layer = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    layer.paste(highlight, (0, 0), core)
    canvas = Image.alpha_composite(canvas, layer)
    return canvas


def main() -> None:
    if "--neon" in sys.argv[1:]:
        engine = neon_mark(MASTER * 4, 340, with_background=True).resize((MASTER, MASTER), Image.LANCZOS)
        project = neon_mark(MASTER * 4, 340, with_background=False).resize((MASTER, MASTER), Image.LANCZOS)
        save_set(engine, project)
        print("Wrote neon infinity .png/.ico, tintable logo and both window icon blobs")
        return

    engine = classic_mark(MASTER * SS, with_background=True).resize((MASTER, MASTER), Image.LANCZOS)
    project = classic_mark(MASTER * SS, with_background=False).resize((MASTER, MASTER), Image.LANCZOS)
    save_set(engine, project)
    print("Wrote classic infinity .png/.ico, tintable logo and both window icon blobs")


if __name__ == "__main__":
    main()
