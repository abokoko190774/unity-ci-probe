#!/usr/bin/env python3
"""Builds the HUD's art assets. Every plate, panel and glyph the player sees is
a designed PNG here; the game only places and tints them.

Run: python3 ci/make_ui_assets.py
Out: Assets/StreamingAssets/ui/*.png
"""
import os
from PIL import Image, ImageDraw, ImageFilter

SS = 4  # supersample factor, everything is drawn big and reduced at the end
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                   "Assets", "StreamingAssets", "ui")

INK = (10, 15, 23)
WHITE = (255, 255, 255)


def canvas(w, h):
    return Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))


def down(img, w, h):
    return img.resize((w, h), Image.LANCZOS)


def vgrad(w, h, top, bottom):
    """Vertical gradient, RGBA tuples."""
    img = Image.new("RGBA", (w, h))
    d = ImageDraw.Draw(img)
    for y in range(h):
        t = y / max(1, h - 1)
        c = tuple(int(round(top[i] + (bottom[i] - top[i]) * t)) for i in range(4))
        d.line([(0, y), (w, y)], fill=c)
    return img


def rounded_mask(w, h, r):
    m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(m).rounded_rectangle([0, 0, w - 1, h - 1], radius=r, fill=255)
    return m


def soft_shadow(w, h, r, pad, spread, alpha):
    """Black rounded rect blurred: the drop shadow under a plate."""
    s = Image.new("L", (w, h), 0)
    ImageDraw.Draw(s).rounded_rectangle([pad, pad + spread, w - 1 - pad, h - 1 - pad + spread],
                                        radius=r, fill=alpha)
    s = s.filter(ImageFilter.GaussianBlur(pad * 0.55))
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    img.putalpha(s)
    return img


# ---------------------------------------------------------------- panels ----

def panel(path, w, h, r, pad, top, bottom, border_a=0.13, shine=0.06, shadow=0.55):
    """A 9-slice panel: gradient body, hairline border, top shine, drop shadow."""
    W, H = (w + 2 * pad) * SS, (h + 2 * pad) * SS
    P, R = pad * SS, r * SS
    img = soft_shadow(W, H, R, P, int(P * 0.22), int(255 * shadow))

    body = vgrad(w * SS, h * SS, top, bottom)
    body.putalpha(rounded_mask(w * SS, h * SS, R))
    img.alpha_composite(body, (P, P))

    d = ImageDraw.Draw(img)
    # hairline border
    d.rounded_rectangle([P, P, P + w * SS - 1, P + h * SS - 1], radius=R,
                        outline=(255, 255, 255, int(255 * border_a)), width=max(1, SS))
    # a soft fall of light from the top edge, the way glass catches a lamp.
    # A ramp rather than a blurred block: a block leaves a visible seam where
    # it stops, which on a card reads as a bad gradient.
    if shine > 0:
        ramp = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
        rd = ImageDraw.Draw(ramp)
        for y in range(int(h * SS * 0.45)):
            t = 1.0 - (y / (h * SS * 0.45))
            rd.line([(0, y), (w * SS, y)], fill=(255, 255, 255, int(255 * shine * t * t)))
        ramp.putalpha(Image.composite(ramp.getchannel("A"), Image.new("L", ramp.size, 0),
                                      rounded_mask(w * SS, h * SS, R)))
        img.alpha_composite(ramp, (P, P))
    d.rounded_rectangle([P, P, P + w * SS - 1, P + h * SS - 1], radius=R,
                        outline=(255, 255, 255, int(255 * border_a)), width=max(1, SS))
    down(img, w + 2 * pad, h + 2 * pad).save(path)


def disc(path, d, pad, top, bottom, rim=(255, 255, 255, 40), shadow=0.55, rim_w=3):
    """A round action plate: gradient body, lit rim, drop shadow."""
    W = (d + 2 * pad) * SS
    D, P = d * SS, pad * SS
    img = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    sh = Image.new("L", (W, W), 0)
    ImageDraw.Draw(sh).ellipse([P, P + int(P * 0.30), P + D, P + D + int(P * 0.30)],
                               fill=int(255 * shadow))
    sh = sh.filter(ImageFilter.GaussianBlur(P * 0.55))
    black = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    black.putalpha(sh)
    img.alpha_composite(black)

    body = vgrad(D, D, top, bottom)
    m = Image.new("L", (D, D), 0)
    ImageDraw.Draw(m).ellipse([0, 0, D - 1, D - 1], fill=255)
    body.putalpha(m)
    img.alpha_composite(body, (P, P))

    d0 = ImageDraw.Draw(img)
    # rim light, stronger at the top where the key light is
    d0.ellipse([P, P, P + D - 1, P + D - 1], outline=rim, width=rim_w * SS)
    hi = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    ImageDraw.Draw(hi).arc([P + SS, P + SS, P + D - SS, P + D - SS], 200, 340,
                           fill=(255, 255, 255, 70), width=3 * SS)
    hi = hi.filter(ImageFilter.GaussianBlur(SS))
    img.alpha_composite(hi)
    down(img, d + 2 * pad, d + 2 * pad).save(path)


def pill(path, w, h, pad, top, bottom, border_a=0.18, shine=0.10, shadow=0.5):
    panel(path, w, h, h // 2, pad, top, bottom, border_a=border_a, shine=shine, shadow=shadow)


# ---------------------------------------------------------------- glyphs ----

def glyph_canvas(size):
    return Image.new("RGBA", (size * SS, size * SS), (0, 0, 0, 0))


def save_glyph(img, size, path):
    img.resize((size, size), Image.LANCZOS).save(path)


def icon_ball(size, path):
    img = glyph_canvas(size)
    d = ImageDraw.Draw(img)
    S = size * SS
    st = max(2, int(S * 0.075))
    c = S / 2
    r = S * 0.40
    d.ellipse([c - r, c - r, c + r, c + r], outline=WHITE + (255,), width=st)
    # centre pentagon
    import math
    pr = S * 0.145
    pts = [(c + pr * math.cos(math.radians(-90 + 72 * i)),
            c + pr * math.sin(math.radians(-90 + 72 * i))) for i in range(5)]
    d.polygon(pts, fill=WHITE + (255,))
    # seams out to the rim
    for i in range(5):
        a = math.radians(-90 + 72 * i)
        x0 = c + pr * math.cos(a)
        y0 = c + pr * math.sin(a)
        x1 = c + r * math.cos(a)
        y1 = c + r * math.sin(a)
        d.line([(x0, y0), (x1, y1)], fill=WHITE + (255,), width=st)
    save_glyph(img, size, path)


def icon_chevrons(size, path):
    img = glyph_canvas(size)
    d = ImageDraw.Draw(img)
    S = size * SS
    st = max(2, int(S * 0.105))
    for off in (0.00, 0.26):
        x = S * (0.30 + off)
        d.line([(x + S * 0.20, S * 0.24), (x, S * 0.50), (x + S * 0.20, S * 0.76)],
               fill=WHITE + (255,), width=st, joint="curve")
    save_glyph(img, size, path)


def icon_bolt(size, path):
    img = glyph_canvas(size)
    d = ImageDraw.Draw(img)
    S = size * SS
    pts = [(0.58, 0.08), (0.26, 0.55), (0.46, 0.55), (0.38, 0.92), (0.74, 0.44), (0.52, 0.44)]
    d.polygon([(x * S, y * S) for x, y in pts], fill=WHITE + (255,))
    save_glyph(img, size, path)


def icon_target(size, path):
    img = glyph_canvas(size)
    d = ImageDraw.Draw(img)
    S = size * SS
    st = max(2, int(S * 0.075))
    c = S / 2
    for r in (0.38, 0.20):
        rr = S * r
        d.ellipse([c - rr, c - rr, c + rr, c + rr], outline=WHITE + (255,), width=st)
    rr = S * 0.075
    d.ellipse([c - rr, c - rr, c + rr, c + rr], fill=WHITE + (255,))
    save_glyph(img, size, path)


def dot(size, path):
    """A soft white dot for the minimap: a filled circle with a feathered edge."""
    img = Image.new("RGBA", (size * SS, size * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    S = size * SS
    d.ellipse([S * 0.06, S * 0.06, S * 0.94, S * 0.94], fill=WHITE + (255,))
    img = img.filter(ImageFilter.GaussianBlur(SS * 0.6))
    save_glyph(img, size, path)


def icon_pause(size, path):
    img = glyph_canvas(size)
    d = ImageDraw.Draw(img)
    S = size * SS
    w = S * 0.16
    for x in (0.34, 0.58):
        d.rounded_rectangle([S * x, S * 0.28, S * x + w, S * 0.72],
                            radius=w * 0.35, fill=WHITE + (255,))
    save_glyph(img, size, path)


def icon_play(size, path):
    img = glyph_canvas(size)
    d = ImageDraw.Draw(img)
    S = size * SS
    d.polygon([(S * 0.36, S * 0.24), (S * 0.36, S * 0.76), (S * 0.78, S * 0.50)],
              fill=WHITE + (255,))
    save_glyph(img, size, path)


def main():
    os.makedirs(OUT, exist_ok=True)
    p = lambda n: os.path.join(OUT, n)

    # the scoreboard: 596x104 at 720p, 24 px of shadow around it
    panel(p("panel_score.png"), 596, 104, 20, 24,
          (26, 34, 48, 240), (12, 17, 25, 240), border_a=0.13, shine=0.10, shadow=0.60)
    # a plain card for the minimap, the pause sheet and menu rows
    panel(p("card.png"), 240, 240, 28, 20,
          (30, 39, 54, 232), (15, 20, 29, 240), border_a=0.14, shine=0.05, shadow=0.45)
    # pills: the contextual PRESS plate and the menu buttons
    pill(p("pill_dark.png"), 240, 66, 18, (34, 45, 60, 244), (18, 24, 34, 246))
    pill(p("pill_green.png"), 240, 66, 18, (34, 148, 92, 250), (18, 104, 62, 250))
    pill(p("pill_red.png"), 240, 66, 18, (200, 48, 40, 250), (150, 28, 24, 250))

    # action plates, 144 px at 720p with 23 px of shadow room
    disc(p("plate_shoot.png"), 144, 23, (238, 82, 63, 255), (170, 30, 22, 255),
         rim=(255, 255, 255, 58), shadow=0.60)
    disc(p("plate_dark.png"), 144, 23, (46, 62, 80, 246), (20, 27, 37, 250),
         rim=(255, 255, 255, 34), shadow=0.55)
    # the stick: a dark well with a lit ring, and a solid cap
    disc(p("stick_base.png"), 168, 22, (48, 64, 82, 175), (16, 23, 32, 195),
         rim=(255, 255, 255, 60), shadow=0.35, rim_w=3)
    disc(p("stick_cap.png"), 64, 14, (246, 249, 253, 250), (198, 208, 222, 250),
         rim=(255, 255, 255, 90), shadow=0.50, rim_w=2)

    dot(64, p("dot.png"))
    icon_ball(96, p("icon_ball.png"))
    icon_chevrons(96, p("icon_chev.png"))
    icon_bolt(96, p("icon_bolt.png"))
    icon_target(96, p("icon_target.png"))
    icon_pause(64, p("icon_pause.png"))
    icon_play(64, p("icon_play.png"))

    for f in sorted(os.listdir(OUT)):
        fp = os.path.join(OUT, f)
        print("%-22s %6d bytes" % (f, os.path.getsize(fp)))


if __name__ == "__main__":
    main()
