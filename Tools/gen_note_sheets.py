"""Draws the sheets the page reader shows: notebook, letter, slip, torn page, form, calendar leaf, birch bark, map, tally, scratch.
The writing itself is set by the game (NoteReaderUI) in each hand's own font. Original work; the calendar's print uses
Old Standard TT (OFL).
Usage: python Tools/gen_note_sheets.py [name ...]   (writes Assets/_Project/Textures/Sheets)"""
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen_paper_textures import ROOT, noise  # noqa: E402

OUT = os.path.join(ROOT, "Assets", "_Project", "Textures", "Sheets")
PRINT = os.path.join(ROOT, "Assets", "ThirdParty", "GoogleFonts", "OldStandardTT", "OldStandard-Bold.ttf")


def fibres(w, h, seed, amount):
    """Short hair-thin strands pressed into the pulp."""
    rng = random.Random(seed)
    layer = Image.new("L", (w, h), 128)
    d = ImageDraw.Draw(layer)
    for _ in range(int(w * h / 5200 * amount)):
        x, y, a, r = rng.uniform(0, w), rng.uniform(0, h), rng.uniform(0, math.tau), rng.uniform(6, 26)
        bend = rng.uniform(-0.6, 0.6)
        pts = [(x + r * t * math.cos(a + bend * t), y + r * t * math.sin(a + bend * t)) for t in (0, 0.35, 0.7, 1)]
        d.line(pts, fill=128 + rng.choice((-1, 1)) * rng.randint(8, 34), width=1)
    return (np.asarray(layer.filter(ImageFilter.GaussianBlur(0.6)), np.float32) - 128) / 128


def sheet(w, h, seed, base, age=1.0, folds=(), wear=1.0):
    """A clean, softly lit sheet: broad discolouring, pulp, darker rims, folds given as (axis, place, strength)."""
    broad = noise(w, h, 260, seed) * 0.6 + noise(w, h, 90, seed + 1) * 0.4
    fine = noise(w, h, 5, seed + 2) * 0.5 + noise(w, h, 2, seed + 3) * 0.5
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    edge = np.minimum(np.minimum(xx, w - xx), np.minimum(yy, h - yy)) / min(w, h)
    rim = np.clip(1 - edge / 0.16, 0, 1) ** 2.2 * (0.35 + broad)
    corner = np.clip(1 - np.minimum(np.hypot(xx, yy), np.minimum(np.hypot(w - xx, yy), np.minimum(np.hypot(xx, h - yy), np.hypot(w - xx, h - yy)))) / (0.34 * min(w, h)), 0, 1) ** 2
    shade = 1.0 - 0.16 * age * (broad - 0.35) - 0.05 * (fine - 0.5) - 0.26 * age * rim - 0.16 * age * corner
    shade += fibres(w, h, seed, wear) * 0.10
    rgb = np.stack([c * np.clip(shade, 0, 1.1) ** p for c, p in zip(base, (0.85, 1.0, 1.32))], -1)
    for axis, at, strength in folds:
        line = (yy - at * h) if axis == 0 else (xx - at * w)
        along = xx if axis == 0 else yy
        wander = np.interp(along, np.linspace(0, w if axis == 0 else h, 9), np.random.default_rng(seed + int(at * 97)).normal(0, 1.6, 9)).astype(np.float32)
        d = line - wander
        worn = 0.55 + 0.9 * noise(w, h, 14, seed + 9)
        crease = -0.24 * np.exp(-(d / 1.6) ** 2) * worn + 0.10 * np.exp(-((d - 4) / 2.6) ** 2)
        slope = 0.045 * np.sign(d) * np.exp(-np.abs(d) / (0.10 * min(w, h)))   # the two halves catch the light differently
        rgb *= (1 + strength * (crease + slope))[..., None]
    return np.clip(rgb, 0, 255)


def blot(rgb, seed, count, size=(0.05, 0.13), colour=(150, 92, 34), strength=0.30):
    """Water that dried: hardly any colour inside, a thin brown line where it stopped."""
    h, w = rgb.shape[:2]
    rng = random.Random(seed)
    layer = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(layer)
    for _ in range(count):
        r, x, y = rng.uniform(*size) * w, rng.choice((rng.uniform(-0.02, 0.2), rng.uniform(0.8, 1.02))) * w, rng.uniform(0, h)
        phase = rng.uniform(0, 6)
        pts = []
        for k in range(120):
            a = k / 120 * math.tau
            rr = r * (1 + 0.13 * math.sin(2 * a + phase) + 0.06 * math.sin(5 * a + 2 * phase) + 0.025 * math.sin(11 * a + phase))
            pts.append((x + rr * math.cos(a), y + rr * math.sin(a)))
        d.polygon(pts, fill=34)
        d.line(pts + pts[:2], fill=150, width=3)
    return stain(rgb, layer, seed, colour, strength)


def tea(rgb, seed, x, y, r, strength=0.42):
    """The ring a tea glass leaves, broken where it stood dry."""
    h, w = rgb.shape[:2]
    rng = random.Random(seed)
    layer = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(layer)
    start = rng.uniform(0, 360)
    for k in range(120):
        a0 = start + k * 2.5
        t = 5 + 3.5 * math.sin(k * 0.09 + seed)
        d.arc([x - r, y - r, x + r, y + r], a0, a0 + 3.2, fill=int(150 + 80 * math.sin(k * 0.13)), width=max(2, int(t)))
    d.arc([x - r + 9, y - r + 9, x + r - 9, y + r - 9], start + 40, start + 190, fill=80, width=2)
    return stain(rgb, layer, seed, (128, 74, 26), strength)


def stain(rgb, layer, seed, colour, strength):
    h, w = rgb.shape[:2]
    m = np.asarray(layer.filter(ImageFilter.GaussianBlur(1.5)), np.float32) / 255 * strength * (0.55 + 0.9 * noise(w, h, 34, seed))
    return rgb * (1 - m[..., None] * (1 - np.array(colour, np.float32) / 255))


def rag(n, seed, coarse, fine, tiny=0.0):
    rng = np.random.default_rng(seed)
    at = np.arange(n)
    out = np.zeros(n, np.float32)
    for amount, step in ((coarse, 90), (fine, 16), (tiny, 4)):
        k = max(2, n // step)
        out += (np.interp(at, np.linspace(0, n, k), rng.random(k)) * amount).astype(np.float32)
    return out


def cut(rgb, left, right, top, bottom, torn_side=None, soft=0.7):
    """Alpha from four edge profiles in pixels. A torn side shows the pale core of the paper."""
    h, w = rgb.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = {"left": xx - left[:, None], "right": w - 1 - right[:, None] - xx, "top": yy - top[None, :], "bottom": h - 1 - bottom[None, :] - yy}
    inside = np.minimum(np.minimum(d["left"], d["right"]), np.minimum(d["top"], d["bottom"]))
    rgb = rgb.copy()
    for side in torn_side or ():
        core = 5 + 9 * noise(w, h, 18, 71)
        pale = np.clip(1 - d[side] / core, 0, 1)[..., None] ** 0.7
        rgb = rgb * (1 - 0.8 * pale) + np.array((238, 230, 212), np.float32) * 0.8 * pale
        lip = np.exp(-((d[side] - core) / 2.0) ** 2)[..., None]
        rgb *= 1 - 0.20 * lip
    a = np.clip(inside / soft + 0.5, 0, 1) * 255
    return Image.fromarray(np.dstack([np.clip(rgb, 0, 255), a]).astype(np.uint8), "RGBA")


def straight(n, seed, amount=2.0):
    return rag(n, seed, amount, amount * 0.5)


def save(img, name):
    os.makedirs(OUT, exist_ok=True)
    img.save(os.path.join(OUT, name + ".png"))
    print(name, img.size)


# ---------------------------------------------------------------- the sheets

def notebook():
    """A page out of a school notebook: a red margin, stitch holes and the torn strip along the spine. The game rules it."""
    w, h = 1048, 1288
    p = tea(blot(sheet(w, h, 11, (226, 212, 178), 1.0, ((0, 0.52, 0.55),)), 12, 2), 19, 848, 1108, 92)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    red = np.exp(-((xx - 128 - 1.5 * np.sin(yy / 260)) / 1.5) ** 2) * (0.45 + 0.4 * noise(w, h, 20, 13))
    p *= 1 - red[..., None] * np.array((0.10, 0.62, 0.60), np.float32)
    img = cut(p, 16 + rag(h, 14, 9, 12, 7), straight(h, 15), straight(w, 16), straight(w, 17), ("left",))
    a = np.array(img)
    for k in range(5):   # where the thread ran
        cy, cx = h * (0.10 + 0.20 * k), 30
        hole = np.hypot((xx - cx) * 1.3, yy - cy) + 3 * noise(w, h, 9, 18)
        a[..., 3] = np.minimum(a[..., 3], np.clip((hole - 7) * 90, 0, 255))
        a[..., :3] = (a[..., :3] * (1 - 0.35 * np.exp(-np.clip(hole - 7, 0, None) / 5))[..., None]).astype(np.uint8)
    save(Image.fromarray(a), "Sheet_Notebook")


def letter():
    w, h = 1048, 1288
    p = blot(sheet(w, h, 31, (232, 222, 198), 0.85, ((0, 0.335, 0.8), (0, 0.665, 0.8), (1, 0.5, 0.55))), 32, 1)
    save(cut(p, straight(h, 34), straight(h, 35), straight(w, 36), straight(w, 37)), "Sheet_Letter")


def slip():
    """A strip cut with a knife along a ruler, folded small."""
    w, h = 1232, 620
    p = blot(sheet(w, h, 51, (222, 206, 170), 1.0, ((1, 0.33, 0.9), (1, 0.66, 0.9), (0, 0.5, 0.9))), 52, 2, (0.04, 0.08))
    save(cut(p, straight(h, 54, 3), straight(h, 55, 3), 6 + rag(w, 56, 10, 3), straight(w, 57, 3)), "Sheet_Slip")


def torn():
    """The upper part of a page: the rest was pulled off, not cut."""
    w, h = 1048, 900
    p = blot(sheet(w, h, 71, (216, 198, 160), 1.15, ((0, 0.42, 0.7), (1, 0.62, 0.5))), 72, 2)
    slope = np.linspace(0, 105, w).astype(np.float32)
    wave = 26 * np.sin(np.linspace(0, 7.5, w) + 0.8).astype(np.float32)
    save(cut(p, straight(h, 74, 4), straight(h, 75, 4), 10 + rag(w, 76, 16, 14, 7), 44 + slope * 0.7 + wave + rag(w, 77, 34, 20, 9), ("top", "bottom")), "Sheet_Torn")


def form():
    """A printed form of the time: a double rule, a few dotted lines, two punch holes and half a stamp."""
    w, h = 1048, 1288
    p = blot(sheet(w, h, 91, (218, 214, 196), 0.9, ((0, 0.5, 0.8),)), 92, 2)
    layer = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(layer)
    for y, t in ((150, 5), (160, 2), (h - 176, 2)):
        d.line([(84, y), (w - 84, y)], fill=190, width=t)
    for x in (84, w - 84):
        d.line([(x, 160), (x, h - 176)], fill=120, width=2)
    for x in range(110, w - 110, 9):
        d.point([(x, 118), (x + 1, 118), (x, 119)], fill=200)
        d.point([(x, h - 128), (x + 1, h - 128), (x, h - 127)], fill=200)
    ink = np.asarray(layer.filter(ImageFilter.GaussianBlur(0.7)), np.float32) / 255 * (0.35 + 0.75 * noise(w, h, 7, 93))
    p *= 1 - ink[..., None] * np.array((0.68, 0.66, 0.58), np.float32)
    # the stamp: rings and a star, pressed unevenly, turned a little, running off the frame
    s = 300
    st = Image.new("L", (s, s), 0)
    d = ImageDraw.Draw(st)
    for r, t in ((138, 7), (124, 3), (78, 3)):
        d.ellipse([s / 2 - r, s / 2 - r, s / 2 + r, s / 2 + r], outline=255, width=t)
    pts = []
    for k in range(10):
        r = 46 if k % 2 == 0 else 19
        a = -math.pi / 2 + k * math.pi / 5
        pts.append((s / 2 + r * math.cos(a), s / 2 + r * math.sin(a)))
    d.polygon(pts, fill=255)
    for k in range(34):   # letters too blurred to read
        a = k / 34 * math.tau
        if 0.44 < k / 34 < 0.56:
            continue
        cx, cy = s / 2 + 101 * math.cos(a), s / 2 + 101 * math.sin(a)
        rr = random.Random(k)
        for _ in range(3):
            ang = a + rr.choice((0, math.pi / 2)) + rr.uniform(-0.2, 0.2)
            d.line([(cx - 9 * math.cos(ang), cy - 9 * math.sin(ang)), (cx + 9 * math.cos(ang), cy + 9 * math.sin(ang))], fill=255, width=4)
    st = st.rotate(-17, Image.BICUBIC).filter(ImageFilter.GaussianBlur(0.9))
    m = np.zeros((h, w), np.float32)
    x0, y0 = w - 410, h - 420
    m[y0:y0 + s, x0:x0 + s] = np.asarray(st, np.float32) / 255
    m *= np.clip(noise(w, h, 40, 94) * 1.5 - 0.15, 0.1, 1) * (0.6 + 0.4 * noise(w, h, 3, 95))
    p *= 1 - 0.62 * m[..., None] * np.array((0.42, 0.86, 0.72), np.float32)
    img = cut(p, straight(h, 96), straight(h, 97), straight(w, 98), straight(w, 99))
    a = np.array(img)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    for cy in (h * 0.40, h * 0.60):
        hole = np.hypot(xx - 42, yy - cy)
        a[..., 3] = np.minimum(a[..., 3], np.clip((hole - 15) * 160, 0, 255))
        a[..., :3] = (a[..., :3] * (1 - 0.3 * np.exp(-np.clip(hole - 15, 0, None) / 4))[..., None]).astype(np.uint8)
    save(Image.fromarray(a), "Sheet_Form")


def calendar():
    """A leaf from a wall block calendar: Monday, 14 January 1985, the number ringed by hand in red ink."""
    w, h = 900, 1288
    p = blot(sheet(w, h, 111, (228, 218, 192), 1.0, ((0, 0.6, 0.35),)), 112, 1)
    layer = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(layer)

    def text(s, size, y):
        d.text((w / 2, y), s, font=ImageFont.truetype(PRINT, size), fill=235, anchor="mm")

    text("1985", 84, 134)
    d.line([(84, 196), (w - 84, 196)], fill=220, width=5)
    d.line([(84, 206), (w - 84, 206)], fill=200, width=2)
    text("OCAK", 112, 282)
    text("14", 430, 556)
    text("PAZARTESİ", 92, 806)
    d.line([(84, 872), (w - 84, 872)], fill=200, width=2)
    p *= 1 - (np.asarray(layer.filter(ImageFilter.GaussianBlur(0.9)), np.float32) / 255 * (0.80 + 0.12 * noise(w, h, 3, 113) + 0.14 * noise(w, h, 70, 119)))[..., None] * np.array((0.86, 0.87, 0.86), np.float32)
    ring = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(ring)
    for lap, (rx, ry, width) in enumerate(((262, 214, 15), (272, 206, 11))):
        pts = []
        for k in range(86):
            a = -2.2 + k / 80 * math.tau + lap * 0.4
            wob = 1 + 0.03 * math.sin(3 * a + lap) + 0.012 * math.sin(9 * a)
            pts.append((w / 2 + rx * wob * math.cos(a), 548 + ry * wob * math.sin(a)))
        for k in range(len(pts) - 1):
            d.line([pts[k], pts[k + 1]], fill=240, width=int(width * (0.7 + 0.3 * math.sin(k * 0.21 + lap))), joint="curve")
    m = np.asarray(ring.filter(ImageFilter.GaussianBlur(1.1)), np.float32) / 255 * (0.7 + 0.35 * noise(w, h, 16, 114))
    p *= 1 - m[..., None] * np.array((0.30, 0.92, 0.88), np.float32)
    save(cut(p, straight(h, 115), straight(h, 116), 14 + rag(w, 117, 18, 20, 9), straight(w, 118), ("top",)), "Sheet_Calendar")


def bark():
    """A strip of birch bark: chalky, with dark breathing pores across it and a rolled, darker rim."""
    w, h = 1232, 660
    grain = noise(w, h, 120, 131) * 0.5 + noise(w, h, 26, 132) * 0.3 + noise(w, h, 5, 133) * 0.2
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    streak = np.asarray(Image.fromarray((noise(w // 26, h, 5, 134) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255
    shade = 0.80 + 0.22 * grain + 0.10 * (streak - 0.5)
    p = np.stack([c * shade ** q for c, q in zip((222, 208, 186), (0.9, 1.05, 1.3))], -1)
    layer = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(layer)
    rng = random.Random(135)
    for _ in range(170):
        x, y, l, t = rng.uniform(0, w), rng.uniform(0, h), rng.uniform(14, 120), rng.uniform(1.5, 6)
        d.polygon([(x, y), (x + l * 0.3, y - t), (x + l * 0.7, y - t * 0.8), (x + l, y), (x + l * 0.6, y + t), (x + l * 0.25, y + t * 0.9)], fill=rng.randint(70, 215))
    pores = np.asarray(layer.filter(ImageFilter.GaussianBlur(1.0)), np.float32) / 255
    # keep the middle calm enough to read what is scratched into it
    calm = np.clip(np.maximum(np.abs(xx / w - 0.5), np.abs(yy / h - 0.5)) * 2, 0, 1) ** 7
    p *= 1 - (pores * (0.13 + 0.77 * calm))[..., None] * np.array((0.70, 0.76, 0.80), np.float32)
    top, bottom = 18 + rag(w, 136, 26, 12, 5), 18 + rag(w, 137, 26, 12, 5)
    roll = np.clip(1 - np.minimum(yy - top[None, :], h - bottom[None, :] - yy) / 34, 0, 1) ** 1.5
    p *= 1 - (0.62 * roll)[..., None] * np.array((0.75, 0.85, 0.95), np.float32)
    save(cut(p, 14 + rag(h, 138, 26, 18, 8), 14 + rag(h, 139, 26, 18, 8), top, bottom), "Sheet_Bark")


# ---------------------------------------------------------------- drawings and marks that lie on a sheet

def pencil(size, strokes, name, colour=(38, 34, 40), blur=0.7, seed=5, grain=0.55):
    w, h = size
    layer = Image.new("L", size, 0)
    d = ImageDraw.Draw(layer)
    rng = random.Random(seed)
    for pts, width in strokes:
        path = []
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            n = max(2, int(math.hypot(x1 - x0, y1 - y0) / 14))
            path += [(x0 + (x1 - x0) * k / n + rng.uniform(-1.4, 1.4), y0 + (y1 - y0) * k / n + rng.uniform(-1.4, 1.4)) for k in range(n)]
        path.append(pts[-1])
        for k in range(len(path) - 1):
            d.line([path[k], path[k + 1]], fill=rng.randint(170, 245), width=max(1, int(width * rng.uniform(0.75, 1.2))))
    a = np.asarray(layer.filter(ImageFilter.GaussianBlur(blur)), np.float32) * (1 - grain + grain * 1.4 * noise(w, h, 3, seed))
    rgb = np.empty((h, w, 3), np.float32)
    rgb[:] = colour
    save(Image.fromarray(np.dstack([rgb, np.clip(a, 0, 255)]).astype(np.uint8), "RGBA"), name)


def tally():
    """Forty winters: four rows of ten."""
    rng = random.Random(41)
    strokes = []
    for row in range(4):
        for k in range(10):
            x, y = 40 + k * 62 + rng.uniform(-6, 6), 26 + row * 92 + rng.uniform(-5, 5)
            strokes.append(([(x + rng.uniform(-5, 5), y), (x + rng.uniform(-7, 7), y + rng.uniform(58, 72))], 6))
    pencil((680, 392), strokes, "Mark_Tally", seed=42)


def grave_map():
    """The hill above the village: a path, pines, two graves side by side, one with a cross in the margin, one with a question mark."""
    rng = random.Random(61)
    s = []
    s.append(([(20, 330), (120, 262), (240, 214), (380, 190), (520, 200), (660, 246), (800, 330)], 5))   # the hill
    s.append(([(60, 470), (150, 430), (230, 452), (300, 400), (352, 350), (400, 318)], 3))               # the path
    for x, y in ((56, 454), (92, 486), (20, 498)):                                                        # houses
        s.append(([(x, y), (x, y - 22), (x + 16, y - 38), (x + 32, y - 22), (x + 32, y), (x, y)], 3))
    for _ in range(9):                                                                                    # pines
        x = rng.uniform(500, 780)
        y = rng.uniform(150, 215) + (x - 520) * 0.12
        s.append(([(x, y), (x, y - 58)], 3))
        for k in range(3):
            r = 8 + k * 7
            s.append(([(x - r, y - 46 + k * 16), (x, y - 58 + k * 16), (x + r, y - 46 + k * 16)], 3))
    for x in (392, 474):                                                                                  # the graves
        s.append(([(x, 300), (x, 246), (x + 12, 232), (x + 30, 232), (x + 42, 246), (x + 42, 300), (x, 300)], 4))
        s.append(([(x - 6, 306), (x + 48, 306), (x + 56, 340), (x - 14, 340), (x - 6, 306)], 3))
    s += [([(396, 372), (430, 408)], 6), ([(430, 372), (396, 408)], 6)]
    s.append(([(480, 384), (486, 370), (500, 366), (512, 376), (508, 390), (497, 398), (496, 408)], 6))
    s.append(([(495, 420), (497, 422)], 8))
    for k in range(26):                                                                                   # snow slope hatching
        x = 150 + k * 22 + rng.uniform(-6, 6)
        y = 300 + abs(x - 420) * 0.18 + rng.uniform(-10, 40)
        if 370 < x < 540:
            continue
        s.append(([(x, y), (x + 13, y + 10)], 2))
    pencil((820, 520), s, "Mark_Map", seed=62)


def scratch():
    """Where a knife went back and forth until the paper was almost through."""
    w, h = 760, 96
    rng = random.Random(81)
    pale, dark = Image.new("L", (w, h), 0), Image.new("L", (w, h), 0)
    dp, dd = ImageDraw.Draw(pale), ImageDraw.Draw(dark)
    for _ in range(150):
        x = rng.uniform(6, w - 210)
        y = h / 2 + rng.gauss(0, 15)
        l, slope = rng.uniform(70, 200), rng.uniform(-9, 9)
        dp.line([(x, y), (x + l, y + slope)], fill=rng.randint(120, 255), width=rng.randint(1, 4))
        dd.line([(x, y + 2), (x + l, y + slope + 2)], fill=rng.randint(60, 210), width=1)
    for _ in range(9):   # what is left of the ink
        x = rng.uniform(20, w - 60)
        dd.line([(x, h / 2 + rng.uniform(-14, 6)), (x + rng.uniform(6, 26), h / 2 + rng.uniform(-10, 14))], fill=255, width=3)
    p = np.asarray(pale.filter(ImageFilter.GaussianBlur(0.8)), np.float32) / 255
    k = np.asarray(dark.filter(ImageFilter.GaussianBlur(0.6)), np.float32) / 255
    rgb = np.array((240, 231, 210), np.float32) * (1 - k[..., None]) + np.array((58, 40, 28), np.float32) * k[..., None]
    save(Image.fromarray(np.dstack([rgb, np.clip(np.maximum(p, k * 0.9), 0, 1) * 255]).astype(np.uint8), "RGBA"), "Mark_Scratch")


ALL = [notebook, letter, slip, torn, form, calendar, bark, tally, grave_map, scratch]

if __name__ == "__main__":
    wanted = sys.argv[1:]
    for make in ALL:
        if not wanted or make.__name__ in wanted:
            make()
