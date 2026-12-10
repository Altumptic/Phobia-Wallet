"""Draws the app icons from the logo's own geometry (Controls/CrystalArt, a 96 x 96 grid).

    python scripts/make-icons.py        (needs pycairo and Pillow)

Writes the desktop icon (png + multi-size ico), the Android launcher icon with its adaptive foreground,
and a 1024 px master in brand/. The tile is the house ink so the blue crystal reads on a light taskbar
and on a dark one.
"""
import io
import math
import os

import cairo
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
INK = (0x14 / 255, 0x14 / 255, 0x13 / 255)

T, L, R, S, RB, B, I, J, K = (29.5, 5), (6, 38), (40, 28), (52.5, 31), (53, 88), (45.5, 95.5), (44.5, 91), (47.5, 86), (44.5, 30.2)
T2, L2, R2, B2, K1, K2 = (61, 0.5), (60, 43), (89, 40), (74, 59.5), (64.5, 36), (71, 36.5)
COLOURS = {'Highlight': 'B8E8FF', 'Light': 'A6DCFF', 'Side': '7CC9FF', 'Bright': '62B6FF', 'Mid': '559FF4',
           'Shade': '4A88DD', 'Front': '316EE5', 'Low': '2E62D0', 'Deep': '2B50B1'}
FACETS = [
    ([T, R, L], 'Mid', 'Shade', (28, 8), (10, 36)),
    ([T, S, R], 'Light', 'Highlight', (30, 6), (50, 30)),
    ([L, R, I, B], 'Front', 'Deep', (36, 30), (14, 60)),
    ([R, K, J, I], 'Bright', '66BCFF', (41, 30), (46, 88)),
    ([K, S, RB, J], 'Light', '86CCFF', (48, 32), (50, 86)),
    ([J, RB, B, I], 'Mid', 'Shade', (50, 86), (45, 95)),
    ([T2, K1, L2], 'Bright', 'Shade', (61, 4), (61, 42)),
    ([T2, R2, K2, K1], 'Light', 'Highlight', (62, 4), (86, 38)),
    ([L2, K1, K2, B2], 'Low', 'Deep', (64, 37), (72, 58)),
    ([K2, R2, B2], 'Side', 'Shade', (84, 40), (74, 58)),
]


def rgb(name):
    h = COLOURS.get(name, name)
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def rounded(ctx, pts, radius):
    def toward(a, b):
        f = min(radius / math.dist(a, b), 0.45)
        return (a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f)

    n = len(pts)
    ctx.move_to(*toward(pts[0], pts[1]))
    for i in range(1, n + 1):
        v = pts[i % n]
        p0, p2 = toward(v, pts[(i - 1) % n]), toward(v, pts[(i + 1) % n])
        ctx.line_to(*p0)
        ctx.curve_to(p0[0] + 2 / 3 * (v[0] - p0[0]), p0[1] + 2 / 3 * (v[1] - p0[1]),
                     p2[0] + 2 / 3 * (v[0] - p2[0]), p2[1] + 2 / 3 * (v[1] - p2[1]), *p2)
    ctx.close_path()


def logo(ctx, cx, cy, height):
    """The crystal, `height` pixels tall, centred on (cx, cy). Its own box is x 6..89, y 0.5..95.5."""
    s = height / 95
    ctx.save()
    ctx.translate(cx - 47.5 * s, cy - 48 * s)
    ctx.scale(s, s)
    rounded(ctx, [T, S, RB, B, L], 1.8)
    rounded(ctx, [T2, R2, B2, L2], 1.6)
    ctx.set_source_rgb(*rgb('Shade'))
    ctx.fill_preserve()
    ctx.clip()
    for pts, a, b, p0, p1 in FACETS:
        g = cairo.LinearGradient(*p0, *p1)
        g.add_color_stop_rgb(0, *rgb(a))
        g.add_color_stop_rgb(1, *rgb(b))
        ctx.move_to(*pts[0])
        for q in pts[1:]:
            ctx.line_to(*q)
        ctx.close_path()
        ctx.set_source(g)
        ctx.fill()
    ctx.restore()


def draw(size, tile=True, logo_part=0.64):
    surface = cairo.ImageSurface(cairo.FORMAT_ARGB32, size, size)
    ctx = cairo.Context(surface)
    if tile:
        m, r = size * 0.03, size * 0.22
        a, z = m, size - m
        ctx.new_sub_path()
        ctx.arc(z - r, a + r, r, -math.pi / 2, 0)
        ctx.arc(z - r, z - r, r, 0, math.pi / 2)
        ctx.arc(a + r, z - r, r, math.pi / 2, math.pi)
        ctx.arc(a + r, a + r, r, math.pi, 3 * math.pi / 2)
        ctx.close_path()
        ctx.set_source_rgb(*INK)
        ctx.fill()
    logo(ctx, size / 2, size / 2, size * logo_part)
    out = io.BytesIO()
    surface.write_to_png(out)
    out.seek(0)
    return Image.open(out).convert('RGBA')


def save(image, *path):
    target = os.path.join(ROOT, *path)
    os.makedirs(os.path.dirname(target), exist_ok=True)
    image.save(target)
    print(os.path.relpath(target, ROOT))


app = ('desktop', 'src', 'Umbrella.Wallet.App', 'Assets')
android = ('desktop', 'src', 'Umbrella.Wallet.Android', 'Resources')

save(draw(1024), 'brand', 'phobia-icon-1024.png')
save(draw(256), *app, 'phobia-appicon.png')

sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
# Each size drawn on its own (not scaled down), with the crystal a little larger where pixels are few.
frames = [draw(n, logo_part=0.76 if n <= 32 else 0.64) for n in sizes]
ico = os.path.join(ROOT, *app, 'phobia.ico')
frames[-1].save(ico, format='ICO', sizes=[(n, n) for n in sizes], append_images=frames[:-1])
print(os.path.relpath(ico, ROOT))

save(draw(432), *android, 'drawable', 'icon.png')
# The adaptive icon's foreground: the launcher crops to a circle or a squircle, so the crystal stays
# inside the middle 66 of 108.
save(draw(432, tile=False, logo_part=0.46), *android, 'drawable', 'icon_foreground.png')
