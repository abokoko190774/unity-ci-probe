#!/usr/bin/env python3
"""Pitch and goal-net art. Both are tileable PNGs the game applies as textures,
so the surface and the net are designed images rather than geometry invented at
run time.

Run: python3 ci/make_pitch_assets.py
Out: Assets/StreamingAssets/tex/pitch.png, net.png
"""
import math
import os
import random
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                   "Assets", "StreamingAssets", "tex")

SS = 2  # draw at twice the size, then reduce: keeps the fibre crisp


def wrap_draw(size, draw_fn):
    """Runs draw_fn nine times, offset by the tile, so whatever it paints wraps."""
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    for dx in (-size, 0, size):
        for dy in (-size, 0, size):
            draw_fn(img, dx, dy)
    return img


def pitch(size=1024):
    rnd = random.Random(20241224)
    S = size * SS
    base = Image.new("RGBA", (S, S), (0, 0, 0, 255))
    d = ImageDraw.Draw(base)

    # Two bands per tile: the court is drawn as 3 m panels, one tile wide each,
    # so two bands land as 1.5 m mowing stripes that line up across every panel.
    bands = 2
    for i in range(bands):
        x0 = S * i / bands
        x1 = S * (i + 1) / bands
        shade = 1.045 if i % 2 == 0 else 0.945
        col = (int(42 * shade), int(78 * shade), int(52 * shade), 255)
        d.rectangle([x0, 0, x1, S], fill=col)

    # fibre: short strokes in both directions, plus speckle, so the turf reads as
    # a surface rather than a colour at any distance
    for _ in range(26000):
        x = rnd.uniform(0, S)
        y = rnd.uniform(0, S)
        l = rnd.uniform(1.2, 4.5) * SS
        a = rnd.uniform(-0.6, 0.6)
        v = rnd.uniform(-1, 1)
        c = 255 if v > 0 else 0
        alpha = int(abs(v) * 46)
        d.line([(x, y), (x + math.cos(a) * l, y + math.sin(a) * l)],
               fill=(c, c, c, alpha), width=max(1, int(SS * 0.7)))

    # wear: soft scuffs, wrapping so the tile has no seam
    def scuff(img, dx, dy):
        dd = ImageDraw.Draw(img)
        for _ in range(9):
            cx = rnd.uniform(0, S) + dx
            cy = rnd.uniform(0, S) + dy
            r = rnd.uniform(0.02, 0.055) * S
            # kept faint: a strong blotch repeats visibly once the tile is used
            # four times across the pitch
            v = rnd.choice([(126, 122, 104, 12), (20, 36, 26, 18)])
            dd.ellipse([cx - r, cy - r * 0.7, cx + r, cy + r * 0.7], fill=v)
    scuffs = wrap_draw(S, scuff).filter(ImageFilter.GaussianBlur(S * 0.004))
    base.alpha_composite(scuffs)

    base = base.resize((size, size), Image.LANCZOS)
    return base.convert("RGB")


def net(size=512):
    S = size * SS
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cells = 4                      # one tile is four net squares each way
    step = S / cells
    cord = max(2, int(S * 0.011))  # about 2 mm at the scale the game uses

    def cord_line(x0, y0, x1, y1, alpha, w):
        # a soft dark edge under a light cord gives the net depth
        d.line([(x0, y0), (x1, y1)], fill=(10, 14, 12, int(alpha * 0.45)), width=w + 2)
        d.line([(x0, y0), (x1, y1)], fill=(232, 236, 228, alpha), width=w)

    for i in range(cells):
        x = i * step + step * 0.5
        cord_line(x, 0, x, S, 235, cord)
        y = i * step + step * 0.5
        cord_line(0, y, S, y, 235, cord)
    # knots where the cords cross
    for i in range(cells):
        for j in range(cells):
            x = i * step + step * 0.5
            y = j * step + step * 0.5
            r = cord * 1.15
            d.ellipse([x - r, y - r, x + r, y + r], fill=(238, 242, 234, 245))

    img = img.filter(ImageFilter.GaussianBlur(SS * 0.35))
    return img.resize((size, size), Image.LANCZOS)


def main():
    os.makedirs(OUT, exist_ok=True)
    p = pitch()
    p.save(os.path.join(OUT, "pitch.png"), optimize=True)
    n = net()
    n.save(os.path.join(OUT, "net.png"), optimize=True)
    for f in ("pitch.png", "net.png"):
        fp = os.path.join(OUT, f)
        print("%-10s %6d bytes" % (f, os.path.getsize(fp)))


if __name__ == "__main__":
    main()
