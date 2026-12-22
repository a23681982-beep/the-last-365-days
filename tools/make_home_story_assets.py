#!/usr/bin/env python3
"""Draw the Home Story props: the family photos, the fridge drawing, the frozen calendar.

The GDD asks for a Home Story with photos (11.2) and a child's drawing on the fridge
showing the hall lamp (12, visual target #3). Nothing in the asset store or the character
library supplies those, so they are painted here, deterministically, at a size that holds
up when the discovery camera pushes in on them.

Run from the repo root:  python3 tools/make_home_story_assets.py
Writes PNGs into Assets/Resources/Textures/home_story/.
"""
import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "Textures", "home_story")


def save(img, name):
    if not os.path.isdir(OUT):
        os.makedirs(OUT)
    path = os.path.join(OUT, name)
    img.convert("RGB").save(path, optimize=True)
    print("wrote", path, img.size)


# ---------------------------------------------------------------- paper + crayon


def paper(w, h, seed=7):
    rng = np.random.default_rng(seed)
    base = np.zeros((h, w, 3), dtype=np.float32)
    base[:, :] = (0.965, 0.949, 0.902)
    base += rng.normal(0.0, 0.012, (h, w, 1)).astype(np.float32)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    vign = 1.0 - 0.18 * (((xx - w / 2) / w) ** 2 + ((yy - h / 2) / h) ** 2)
    base *= vign[:, :, None]
    crease = np.exp(-((yy - h * 0.62) ** 2) / (2 * (h * 0.006) ** 2)).astype(np.float32)
    base += crease[:, :, None] * 0.05
    return Image.fromarray(np.clip(base * 255, 0, 255).astype(np.uint8))


def crayon(draw, pts, colour, width=7, seed=1, alpha_layers=3, jitter=1.6):
    """A waxy stroke: several jittered passes so paper grain shows through."""
    rnd = random.Random(seed)
    for layer in range(alpha_layers):
        w = max(1, int(width * (1.0 - 0.18 * layer)))
        col = tuple(int(c) for c in colour)
        for i in range(len(pts) - 1):
            x0, y0 = pts[i]
            x1, y1 = pts[i + 1]
            steps = max(2, int(math.hypot(x1 - x0, y1 - y0) / 6))
            prev = (x0 + rnd.uniform(-jitter, jitter), y0 + rnd.uniform(-jitter, jitter))
            for s in range(1, steps + 1):
                t = s / steps
                nx = x0 + (x1 - x0) * t + rnd.uniform(-jitter, jitter)
                ny = y0 + (y1 - y0) * t + rnd.uniform(-jitter, jitter)
                draw.line([prev, (nx, ny)], fill=col, width=w)
                prev = (nx, ny)


def crayon_fill(img, box, colour, seed=3, coverage=0.55):
    """Scribbled fill: diagonal strokes inside a box, like a child colouring in."""
    draw = ImageDraw.Draw(img, "RGBA")
    x0, y0, x1, y1 = box
    col = (colour[0], colour[1], colour[2], int(255 * coverage))
    step = 9
    for d in range(int((x1 - x0 + y1 - y0) // step)):
        sx = x0 + d * step
        pts = []
        for k in range(4):
            px = sx - k * (y1 - y0) / 3.0
            pts.append((max(x0, min(x1, px)), y0 + (y1 - y0) * k / 3.0))
        for i in range(len(pts) - 1):
            draw.line([pts[i], pts[i + 1]], fill=col, width=5)
    draw.rectangle(box, outline=(colour[0], colour[1], colour[2], 235), width=3)


# ---------------------------------------------------------------- the drawing


def make_drawing():
    w, h = 512, 640
    img = paper(w, h, seed=11)
    d = ImageDraw.Draw(img, "RGBA")

    # sun, top left
    crayon(d, [(70, 70), (74, 74)], (232, 150, 40), width=10, seed=21)
    for a in range(0, 360, 45):
        r0, r1 = 30, 52
        crayon(d, [(70 + r0 * math.cos(math.radians(a)), 70 + r0 * math.sin(math.radians(a))),
                   (70 + r1 * math.cos(math.radians(a)), 70 + r1 * math.sin(math.radians(a)))],
               (232, 150, 40), width=5, seed=22 + a)

    # grass
    rnd = random.Random(5)
    for i in range(120):
        gx = rnd.uniform(10, w - 10)
        gy = rnd.uniform(h - 130, h - 10)
        crayon(d, [(gx, gy), (gx + rnd.uniform(-6, 6), gy - rnd.uniform(12, 30))],
               (86, 140, 62), width=4, seed=100 + i, alpha_layers=2)

    # house: body, roof, windows, door, and the hall lamp lit in the middle window
    body = (110, 250, 400, 500)
    crayon_fill(img, body, (222, 208, 176), seed=31, coverage=0.45)
    crayon(d, [(110, 250), (400, 250), (400, 500), (110, 500), (110, 250)],
           (96, 104, 128), width=6, seed=32)
    crayon_fill(img, (110, 168, 400, 252), (186, 76, 62), seed=33, coverage=0.5)
    crayon(d, [(90, 252), (255, 150), (420, 252)], (150, 58, 46), width=7, seed=34)

    for bx in (140, 320):
        crayon_fill(img, (bx, 290, bx + 58, 348), (120, 138, 158), seed=35, coverage=0.5)
        crayon(d, [(bx + 29, 290), (bx + 29, 348)], (70, 80, 96), width=4, seed=36)
        crayon(d, [(bx, 319), (bx + 58, 319)], (70, 80, 96), width=4, seed=37)

    lamp_box = (232, 286, 296, 352)
    crayon_fill(img, lamp_box, (252, 214, 96), seed=38, coverage=0.72)
    crayon(d, [(232, 286), (296, 286), (296, 352), (232, 352), (232, 286)],
           (206, 158, 44), width=5, seed=39)
    crayon(d, [(252, 306), (264, 296), (276, 306)], (250, 240, 196), width=5, seed=41)
    crayon(d, [(264, 306), (264, 330)], (196, 150, 60), width=4, seed=42)
    crayon(d, [(258, 332), (270, 332)], (196, 150, 60), width=5, seed=43)
    for a in (-60, -30, 0, 30, 60):
        crayon(d, [(296, 320), (296 + 26 * math.cos(math.radians(a)), 320 + 26 * math.sin(math.radians(a)))],
               (246, 206, 90), width=4, seed=44 + a, alpha_layers=2)

    # door
    crayon_fill(img, (186, 396, 240, 500), (150, 108, 74), seed=45, coverage=0.6)
    crayon(d, [(186, 396), (240, 396), (240, 500)], (110, 78, 54), width=5, seed=46)
    crayon(d, [(234, 450), (234, 450)], (240, 220, 150), width=8, seed=47)

    # the family, holding hands, in front of the house
    people = [(150, 1.0, (70, 96, 150)), (196, 0.86, (188, 92, 96)),
              (250, 0.62, (222, 170, 60)), (300, 1.0, (96, 130, 96))]
    hand = None
    for i, (px, scale, col) in enumerate(people):
        top = int(520 - 96 * scale)
        head_r = int(17 * scale)
        crayon(d, [(px, top), (px, top)], (86, 70, 62), width=head_r * 2, seed=200 + i)
        crayon(d, [(px, top + head_r), (px, 600 - 26 * scale)], col, width=int(16 * scale), seed=210 + i)
        crayon(d, [(px - 14 * scale, top + head_r + 26), (px + 14 * scale, top + head_r + 26)], col,
               width=int(9 * scale), seed=220 + i)
        crayon(d, [(px - 7 * scale, 600 - 22 * scale), (px + 7 * scale, 600 - 22 * scale)], (74, 74, 86),
               width=int(9 * scale), seed=230 + i)
        if hand is not None:
            crayon(d, [(hand, top + head_r + 24), (px - 16 * scale, top + head_r + 26)], (200, 160, 140),
                   width=5, seed=240 + i)
        hand = px + 16 * scale

    # a small red scarf on the smallest figure, tying the drawing to the reward
    crayon(d, [(240, 460), (260, 460)], (198, 58, 52), width=7, seed=250)
    # Dalia's name attempt along the bottom
    crayon(d, [(300, 612), (306, 618), (300, 624)], (110, 96, 120), width=3, seed=260, alpha_layers=2)

    save(img.filter(ImageFilter.GaussianBlur(0.4)), "drawing_hall_lamp.png")


# ---------------------------------------------------------------- the photographs


def bokeh(w, h, top, bottom, dots, seed=3):
    rng = np.random.default_rng(seed)
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    grad = np.zeros((h, w, 3), dtype=np.float32)
    for c in range(3):
        grad[:, :, c] = top[c] + (bottom[c] - top[c]) * yy
    img = Image.fromarray(np.clip(grad * 255, 0, 255).astype(np.uint8))
    layer = Image.new("RGB", (w, h), (0, 0, 0))
    d = ImageDraw.Draw(layer)
    for (x, y, r, col) in dots:
        d.ellipse([x - r, y - r, x + r, y + r], fill=col)
    layer = layer.filter(ImageFilter.GaussianBlur(max(2.0, w / 70.0)))
    arr = np.asarray(img).astype(np.float32) + np.asarray(layer).astype(np.float32) * 0.9
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))


def silhouette(w, h, shapes):
    """Rasterise a list of ('e', box) / ('p', points) shapes into a 0..1 mask."""
    ss = 3
    layer = Image.new("L", (w * ss, h * ss), 0)
    d = ImageDraw.Draw(layer)
    for kind, box in shapes:
        if kind == "e":
            d.ellipse([int(v * ss) for v in box], fill=255)
        else:
            d.polygon([(int(x * ss), int(y * ss)) for (x, y) in box], fill=255)
    layer = layer.resize((w, h), Image.LANCZOS)
    return np.asarray(layer).astype(np.float32) / 255.0


def paint(img, groups, shade=0.5, rim=0.3, rim_from_left=True):
    """groups: list of (colour_rgb, shapes, extra_light). Shaded top-lit, with a soft rim."""
    w, h = img.size
    arr = np.asarray(img).astype(np.float32) / 255.0
    ys = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    xs = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :]
    for colour, shapes, extra in groups:
        mask = silhouette(w, h, shapes)
        if mask.max() <= 0.0:
            continue
        base = np.array(colour, dtype=np.float32) / 255.0
        light = 1.0 + shade * (0.62 - ys) + extra
        lit = np.broadcast_to(np.clip(base[None, None, :] * light[:, :, None], 0, 1), (h, w, 3)).astype(np.float32)
        t = xs if rim_from_left else 1.0 - xs
        rim_amt = np.clip(1.0 - np.abs(t - 0.5) * 2.2, 0, 1) * mask
        lit += (rim * rim_amt)[:, :, None] * np.array([1.0, 0.93, 0.82], dtype=np.float32)[None, None, :]
        m = mask[:, :, None]
        arr = arr * (1.0 - m) + np.clip(lit, 0, 1) * m
    return Image.fromarray(np.clip(arr * 255, 0, 255).astype(np.uint8))


def head(cx, top, r):
    """Head shapes: hair mass, face, neck. Returned as one group list per colour."""
    face = [("e", (cx - r * 0.60, top + r * 0.52, cx + r * 0.60, top + r * 2.02)),
            ("e", (cx - r * 0.28, top + r * 1.60, cx + r * 0.28, top + r * 2.40))]
    hair = [("e", (cx - r * 0.78, top - r * 0.08, cx + r * 0.78, top + r * 1.50))]
    return face, hair


def adult(cx, ground, height, lean=0.0, skirt=False):
    """Torso, arms and legs as soft masses; the arms stay close so the silhouette reads."""
    r = height * 0.072
    top = ground - height
    shoulder = top + r * 2.15
    waist = ground - height * 0.44
    x = cx + lean
    body = [("p", [(x - r * 2.6, shoulder), (x + r * 2.6, shoulder),
                   (x + r * 2.2, waist), (x - r * 2.2, waist)]),
            ("e", (x - r * 3.5, shoulder - r * 0.3, x - r * 1.6, shoulder + r * 3.6)),
            ("e", (x + r * 1.6, shoulder - r * 0.3, x + r * 3.5, shoulder + r * 3.6))]
    if skirt:
        body.append(("p", [(x - r * 2.2, waist - r * 0.3), (x + r * 2.2, waist - r * 0.3),
                           (x + r * 3.4, ground), (x - r * 3.4, ground)]))
    else:
        body.append(("p", [(x - r * 2.1, waist - r * 0.3), (x - r * 0.2, waist - r * 0.3),
                           (x - r * 0.4, ground), (x - r * 2.3, ground)]))
        body.append(("p", [(x + r * 0.2, waist - r * 0.3), (x + r * 2.1, waist - r * 0.3),
                           (x + r * 2.3, ground), (x + r * 0.4, ground)]))
    hands = [("e", (x - r * 3.4, shoulder + r * 2.9, x - r * 2.0, shoulder + r * 5.4)),
             ("e", (x + r * 2.0, shoulder + r * 2.9, x + r * 3.4, shoulder + r * 5.4))]
    face, hair = head(x, top, r)
    return face, hair, body, hands


def child(cx, ground, height):
    r = height * 0.112
    top = ground - height
    shoulder = top + r * 2.2
    body = [("p", [(cx - r * 2.3, shoulder), (cx + r * 2.3, shoulder),
                   (cx + r * 3.0, ground), (cx - r * 3.0, ground)]),
            ("e", (cx - r * 3.1, shoulder - r * 0.2, cx - r * 1.5, shoulder + r * 2.8)),
            ("e", (cx + r * 1.5, shoulder - r * 0.2, cx + r * 3.1, shoulder + r * 2.8))]
    hands = [("e", (cx - r * 3.1, shoulder + r * 2.3, cx - r * 1.8, shoulder + r * 4.4)),
             ("e", (cx + r * 1.8, shoulder + r * 2.3, cx + r * 3.1, shoulder + r * 4.4))]
    face, hair = head(cx, top, r)
    return face, hair, body, hands


def finish_photo(img, seed=5, warm=1.0, blur=1.9, border=True):
    """Colour grade, vignette, grain, and the softness of a print on a wall."""
    arr = np.asarray(img).astype(np.float32) / 255.0
    arr[:, :, 0] = arr[:, :, 0] * (1.0 + 0.05 * warm) + 0.05 * warm
    arr[:, :, 1] = arr[:, :, 1] + 0.025 * warm
    arr[:, :, 2] = arr[:, :, 2] * (1.0 - 0.08 * warm) + 0.03
    arr = np.clip(arr, 0, 1)
    # halation: bright areas bleed, which is what makes a print look photographic
    bright = Image.fromarray((np.clip(arr - 0.72, 0, 1) * 255).astype(np.uint8))
    bright = bright.filter(ImageFilter.GaussianBlur(9))
    arr = np.clip(arr + np.asarray(bright).astype(np.float32) / 255.0 * 0.55, 0, 1)
    h, w = arr.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    r = ((xx - w / 2) / (w / 2)) ** 2 + ((yy - h / 2) / (h / 2)) ** 2
    arr *= np.clip(1.0 - 0.34 * r, 0.40, 1.0)[:, :, None]
    rng = np.random.default_rng(seed)
    arr += rng.normal(0.0, 0.022, (h, w, 1)).astype(np.float32)
    img = Image.fromarray(np.clip(arr * 255, 0, 255).astype(np.uint8))
    img = img.filter(ImageFilter.GaussianBlur(blur))
    if not border:
        return img
    w2, h2 = img.size
    framed = Image.new("RGB", (w2 + 26, h2 + 26), (246, 243, 234))
    framed.paste(img, (13, 13))
    return framed.filter(ImageFilter.GaussianBlur(0.4))


def backlit(w, h, seed, warm=1.0):
    """A bright, hazy, blown-out background: the light is behind the subject."""
    rnd = random.Random(seed)
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    sky = np.array([1.02, 0.98, 0.88], dtype=np.float32)
    ground = np.array([0.36, 0.40, 0.26], dtype=np.float32)
    t = np.clip((yy - 0.34) / 0.66, 0, 1) ** 0.7
    arr = sky[None, None, :] * (1 - t[:, :, None]) + ground[None, None, :] * t[:, :, None]
    img = Image.fromarray(np.clip(arr * 255, 0, 255).astype(np.uint8))
    layer = Image.new("RGB", (w, h), (0, 0, 0))
    d = ImageDraw.Draw(layer)
    for _ in range(30):
        x = rnd.uniform(-30, w + 30)
        y = rnd.uniform(-10, h * 0.9)
        r = rnd.uniform(20, 90)
        g = rnd.uniform(0.4, 1.0)
        d.ellipse([x - r, y - r, x + r, y + r], fill=(int(210 * g), int(200 * g), int(160 * g)))
    layer = layer.filter(ImageFilter.GaussianBlur(max(3.0, w / 45.0)))
    arr = np.asarray(img).astype(np.float32) + np.asarray(layer).astype(np.float32) * 0.8
    # the sky burns out to near white, which is what a photo into the light does
    arr = np.clip(arr, 0, 255)
    return Image.fromarray(arr.astype(np.uint8))


def finish_photo(img, seed=5, warm=1.0, blur=1.3, border=True):
    """Halation, warm cast, vignette, grain, and the softness of a print on a wall."""
    arr = np.asarray(img).astype(np.float32) / 255.0
    arr[:, :, 0] = arr[:, :, 0] * (1.0 + 0.06 * warm) + 0.03 * warm
    arr[:, :, 1] = arr[:, :, 1] + 0.02 * warm
    arr[:, :, 2] = arr[:, :, 2] * (1.0 - 0.10 * warm) + 0.04
    arr = np.clip(arr, 0, 1)
    bright = Image.fromarray((np.clip(arr - 0.60, 0, 1) * 255).astype(np.uint8))
    bright = bright.filter(ImageFilter.GaussianBlur(14))
    arr = np.clip(arr + np.asarray(bright).astype(np.float32) / 255.0 * 0.75, 0, 1)
    h, w = arr.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    r = ((xx - w / 2) / (w / 2)) ** 2 + ((yy - h / 2) / (h / 2)) ** 2
    arr *= np.clip(1.0 - 0.40 * r, 0.34, 1.0)[:, :, None]
    rng = np.random.default_rng(seed)
    arr += rng.normal(0.0, 0.020, (h, w, 1)).astype(np.float32)
    img = Image.fromarray(np.clip(arr * 255, 0, 255).astype(np.uint8))
    img = img.filter(ImageFilter.GaussianBlur(blur))
    if not border:
        return img
    w2, h2 = img.size
    framed = Image.new("RGB", (w2 + 26, h2 + 26), (247, 244, 236))
    framed.paste(img, (13, 13))
    return framed.filter(ImageFilter.GaussianBlur(0.4))


def silhouette_mass(img, shapes, darkness=(26, 19, 16), rim=0.55, rim_side=-1):
    """A backlit figure: a near-black mass with a warm rim on the side the light comes from."""
    w, h = img.size
    arr = np.asarray(img).astype(np.float32) / 255.0
    mask = silhouette(w, h, shapes)
    if mask.max() <= 0.0:
        return img
    dark = np.array(darkness, dtype=np.float32) / 255.0
    body = np.broadcast_to(dark[None, None, :], (h, w, 3)).astype(np.float32).copy()
    xs = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :]
    t = xs if rim_side < 0 else 1.0 - xs
    edge = np.clip(1.0 - np.abs(t - 0.5) * 2.1, 0, 1) * mask
    body += (rim * edge)[:, :, None] * np.array([1.0, 0.86, 0.62], dtype=np.float32)[None, None, :]
    m = mask[:, :, None]
    return Image.fromarray(np.clip((arr * (1.0 - m) + body * m) * 255, 0, 255).astype(np.uint8))


def adult_shapes(cx, ground, height, lean=0.0, skirt=False):
    r = height * 0.070
    top = ground - height
    shoulder = top + r * 2.15
    waist = ground - height * 0.44
    x = cx + lean
    face, hair = head(x, top, r)
    shapes = face + hair
    shapes.append(("p", [(x - r * 2.7, shoulder), (x + r * 2.7, shoulder),
                         (x + r * 2.2, waist), (x - r * 2.2, waist)]))
    shapes.append(("e", (x - r * 3.6, shoulder - r * 0.4, x - r * 1.6, shoulder + r * 3.8)))
    shapes.append(("e", (x + r * 1.6, shoulder - r * 0.4, x + r * 3.6, shoulder + r * 3.8)))
    if skirt:
        shapes.append(("p", [(x - r * 2.2, waist - r * 0.3), (x + r * 2.2, waist - r * 0.3),
                             (x + r * 3.5, ground), (x - r * 3.5, ground)]))
    else:
        shapes.append(("p", [(x - r * 2.1, waist - r * 0.3), (x - r * 0.2, waist - r * 0.3),
                             (x - r * 0.4, ground), (x - r * 2.4, ground)]))
        shapes.append(("p", [(x + r * 0.2, waist - r * 0.3), (x + r * 2.1, waist - r * 0.3),
                             (x + r * 2.4, ground), (x + r * 0.4, ground)]))
    return shapes


def child_shapes(cx, ground, height):
    r = height * 0.110
    top = ground - height
    shoulder = top + r * 2.2
    face, hair = head(cx, top, r)
    shapes = face + hair
    shapes.append(("p", [(cx - r * 2.4, shoulder), (cx + r * 2.4, shoulder),
                         (cx + r * 3.2, ground), (cx - r * 3.2, ground)]))
    shapes.append(("e", (cx - r * 3.2, shoulder - r * 0.3, cx - r * 1.5, shoulder + r * 3.0)))
    shapes.append(("e", (cx + r * 1.5, shoulder - r * 0.3, cx + r * 3.2, shoulder + r * 3.0)))
    return shapes


def make_family_photo():
    w, h = 600, 450
    img = backlit(w, h, seed=9)
    ground = h - 30
    shapes = adult_shapes(214, ground, 322, lean=3) + adult_shapes(330, ground - 2, 292, lean=-3, skirt=True)
    shapes += child_shapes(404, ground - 46, 150)
    img = silhouette_mass(img, shapes, darkness=(24, 18, 16), rim=0.5)
    save(bleach(finish_photo(img, seed=12, warm=1.0, blur=1.25), seed=31), "photo_family.png")


def make_dalia_rafiq():
    w, h = 600, 450
    img = backlit(w, h, seed=17)
    ground = h - 26
    shapes = child_shapes(232, ground, 176)
    # Rafiq, sitting, turned three-quarters towards her
    shapes += [("e", (300, ground - 176, 476, ground - 12)),
               ("e", (306, ground - 204, 384, ground - 108)),
               ("e", (356, ground - 246, 430, ground - 158)),
               ("e", (404, ground - 214, 456, ground - 176)),
               ("p", [(360, ground - 240), (376, ground - 300), (398, ground - 242)]),
               ("p", [(402, ground - 242), (424, ground - 296), (434, ground - 234)]),
               ("e", (256, ground - 152, 330, ground - 124))]     # her arm round his neck
    img = silhouette_mass(img, shapes, darkness=(26, 19, 16), rim=0.55)
    save(bleach(finish_photo(img, seed=18, warm=1.05, blur=1.3), seed=32), "photo_dalia_rafiq.png")


def make_wedding_photo():
    w, h = 600, 450
    rnd = random.Random(23)
    dots = [(rnd.uniform(10, w - 10), rnd.uniform(20, 210), rnd.uniform(8, 24), (250, 214, 148))
            for _ in range(22)]
    img = bokeh(w, h, (0.20, 0.17, 0.16), (0.10, 0.09, 0.10), dots, seed=23)
    ground = h - 22
    # the dress is the bright shape in a dark room, so this one is not a silhouette
    dress = adult_shapes(348, ground, 308, lean=-4, skirt=True)
    suit = adult_shapes(262, ground, 324, lean=5)
    img = silhouette_mass(img, suit, darkness=(18, 15, 14), rim=0.35)
    w2, h2 = img.size
    arr = np.asarray(img).astype(np.float32) / 255.0
    mask = silhouette(w2, h2, dress)
    arr = arr * (1.0 - mask[:, :, None]) + np.array([0.90, 0.88, 0.82], dtype=np.float32)[None, None, :] * mask[:, :, None]
    img = Image.fromarray(np.clip(arr * 255, 0, 255).astype(np.uint8))
    save(bleach(finish_photo(img, seed=24, warm=0.8, blur=1.3), seed=33, lift=0.68), "photo_wedding.png")


def bleach(img, seed=5, lift=0.60, stain=True):
    """A print that has faced a window for a year: the dyes are gone, the paper is not.

    Faces cannot be painted here, so the photo is treated as what a year of sun does to a
    print: the figures survive as warm ghosts on bleached paper. It reads as a photograph
    at wall distance because that is exactly what a bleached photograph looks like.
    """
    arr = np.asarray(img).astype(np.float32) / 255.0
    grey = arr.mean(axis=2, keepdims=True)
    arr = arr * 0.30 + grey * 0.70                     # desaturate
    arr = lift + (1.0 - lift) * arr                     # lift everything towards paper
    arr = arr * np.array([1.0, 0.975, 0.925], dtype=np.float32)[None, None, :]
    h, w = arr.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    if stain:
        # a water stain that came through the wall, and the tide mark around it
        cx, cy, rr = w * 0.72, h * 0.30, min(w, h) * 0.30
        d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
        ring = np.exp(-((d - rr) ** 2) / (2 * (rr * 0.10) ** 2))
        inside = np.clip(1.0 - d / rr, 0, 1)
        arr *= (1.0 - 0.10 * inside)[:, :, None]
        arr += (0.05 * ring)[:, :, None] * np.array([1.0, 0.90, 0.72], dtype=np.float32)[None, None, :]
        # a hairline crack in the emulsion
        for k in range(2):
            pts = [(rng_x(w, k), h * (0.10 + 0.22 * k))]
            for step in range(9):
                pts.append((pts[-1][0] + w * 0.07, pts[-1][1] + h * (0.05 if step % 2 else -0.03)))
            mask = Image.new("L", (w, h), 0)
            ImageDraw.Draw(mask).line(pts, fill=90, width=1)
            mask = mask.filter(ImageFilter.GaussianBlur(0.6))
            arr -= (np.asarray(mask).astype(np.float32) / 255.0)[:, :, None] * 0.06
    rng = np.random.default_rng(seed)
    arr += rng.normal(0.0, 0.014, (h, w, 1)).astype(np.float32)
    img = Image.fromarray(np.clip(arr * 255, 0, 255).astype(np.uint8))
    return img.filter(ImageFilter.GaussianBlur(0.8))


def rng_x(w, k):
    return w * (0.18 + 0.22 * k)


# ---------------------------------------------------------------- the calendar


def make_calendar():
    w, h = 400, 520
    img = paper(w, h, seed=41)
    d = ImageDraw.Draw(img)
    d.rectangle([16, 16, w - 16, h - 16], fill=(250, 248, 242), outline=(206, 200, 188), width=2)
    d.rectangle([16, 16, w - 16, 92], fill=(178, 52, 48))
    font_big = ImageFont.load_default(size=40)
    font_num = ImageFont.load_default(size=17)
    font_small = ImageFont.load_default(size=13)
    d.text((36, 30), "MARCH", font=font_big, fill=(252, 246, 240))
    d.text((w - 130, 46), "2026", font=font_small, fill=(250, 226, 222))

    cols, cell = 7, (w - 72) / 7.0
    x0, y0 = 36, 140
    for i, head in enumerate(["M", "T", "W", "T", "F", "S", "S"]):
        d.text((x0 + i * cell + cell / 2 - 4, y0 - 26), head, font=font_small, fill=(120, 116, 108))
    for day in range(1, 32):
        idx = day - 1
        row, col = divmod(idx, 7)
        cx = x0 + col * cell
        cy = y0 + row * (cell * 0.86)
        if col >= 5:
            d.rectangle([cx + 1, cy - 2, cx + cell - 1, cy + cell * 0.80], fill=(244, 238, 230))
        d.text((cx + 5, cy + 2), str(day), font=font_num, fill=(74, 70, 64))

    row, col = divmod(13, 7)
    cx = x0 + col * cell + cell / 2
    cy = y0 + row * (cell * 0.86) + cell * 0.36
    for _ in range(2):
        d.ellipse([cx - cell * 0.42, cy - cell * 0.40, cx + cell * 0.42, cy + cell * 0.40],
                  outline=(186, 48, 42), width=3)
    d.text((36, h - 78), "14   Dalia, recital 6pm", font=font_small, fill=(120, 44, 40))
    d.text((36, h - 56), "leave the hall lamp on", font=font_small, fill=(96, 92, 86))
    save(img.filter(ImageFilter.GaussianBlur(0.3)), "calendar_march.png")


if __name__ == "__main__":
    make_drawing()
    make_family_photo()
    make_dalia_rafiq()
    make_wedding_photo()
    make_calendar()
