"""Draws the paper props of ZEMHERI: notes, the page with the five rules, village cards, cassette, clock dial, photograph.
Original work, no outside sources except the project's own font (Cormorant Garamond, OFL).
Usage: python Tools/gen_paper_textures.py   (writes Assets/_Project/Textures/Papers)"""
import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "Assets", "_Project", "Textures", "Papers")
FONT = os.path.join(ROOT, "Assets", "ThirdParty", "GoogleFonts", "CormorantGaramond", "CormorantGaramond-Variable.ttf")
S = 2  # supersampling


def noise(w, h, cell, seed):
    rng = np.random.default_rng(seed)
    small = rng.random((max(2, h // cell + 2), max(2, w // cell + 2))).astype(np.float32)
    img = Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    return np.asarray(img, np.float32) / 255.0


def paper(w, h, seed, base=(214, 198, 164), dirt=1.0):
    n = noise(w, h, 90, seed) * 0.5 + noise(w, h, 22, seed + 1) * 0.3 + noise(w, h, 4, seed + 2) * 0.2
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    edge = np.minimum(np.minimum(xx, w - xx) / w, np.minimum(yy, h - yy) / h)
    burn = np.clip(1 - edge / 0.09, 0, 1) ** 2 * (0.4 + n)
    shade = 0.80 + 0.34 * n - 0.38 * burn * dirt
    rgb = np.stack([np.full((h, w), c, np.float32) * shade ** p for c, p in zip(base, (0.9, 1.05, 1.35))], -1)
    # fold lines: a light ridge beside a dark one
    for axis, at in ((0, 0.5), (1, 0.34), (1, 0.67)):
        d = (yy / h - at) * h if axis == 0 else (xx / w - at) * w
        rgb *= (1 - 0.20 * np.exp(-(d / 2.2) ** 2) + 0.08 * np.exp(-((d - 5) / 3.0) ** 2))[..., None]
    img = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8))
    rng = random.Random(seed)
    stain = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(stain)
    for _ in range(rng.randint(1, 3)):
        r, x, y = rng.uniform(0.08, 0.2) * w, rng.uniform(0, w), rng.uniform(0, h)
        d.ellipse([x - r, y - r, x + r, y + r], outline=int(70 * dirt), width=int(r * 0.10))
        d.ellipse([x - r, y - r, x + r, y + r], fill=int(22 * dirt))
    stain = stain.filter(ImageFilter.GaussianBlur(5))
    return Image.composite(Image.new("RGB", (w, h), (92, 62, 34)), img, stain)


def torn(img, seed, rough=0.012):
    w, h = img.size
    rng = np.random.default_rng(seed)

    def ragged(n):
        a = np.interp(np.arange(n), np.linspace(0, n, 26), rng.random(26)) + 0.5 * np.interp(np.arange(n), np.linspace(0, n, 130), rng.random(130))
        return a * rough * w

    yy, xx = np.mgrid[0:h, 0:w]
    l, r, t, b = ragged(h), ragged(h), ragged(w), ragged(w)
    inside = (xx > l[:, None]) & (xx < w - 1 - r[:, None]) & (yy > t[None, :]) & (yy < h - 1 - b[None, :])
    out = img.convert("RGBA")
    out.putalpha(Image.fromarray((inside * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8)))
    return out


def word(draw, x, y, size, length, rng, ink, width):
    """One cursive-looking word: loops along a baseline, with a few tall and hanging strokes."""
    pts, t = [], 0.0
    letters = max(2, int(length / (size * 0.42)))
    for i in range(letters):
        kind = rng.random()
        up = size * (1.05 if kind < 0.22 else 0.45) * rng.uniform(0.85, 1.12)
        down = size * (0.55 if 0.22 <= kind < 0.34 else 0.02)
        step = length / letters
        for k in range(9):
            a = k / 9 * math.tau
            px = x + t + step * k / 9 + math.sin(a) * step * 0.34
            py = y - (1 - math.cos(a)) * 0.5 * up + (down * math.sin(a) if down > size * 0.1 and a > math.pi else 0)
            pts.append((px, py + rng.uniform(-0.5, 0.5)))
        t += step
    draw.line(pts, fill=ink, width=width, joint="curve")
    if rng.random() < 0.3:
        dx = x + rng.uniform(0.2, 0.8) * length
        draw.ellipse([dx - width, y - size * 0.95, dx + width, y - size * 0.95 + 2 * width], fill=ink)


def writing(img, seed, lines, top, left, right, size, ink=(20, 16, 24, 250), scratch=None, numbers=False):
    rng = random.Random(seed)
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    w, h = img.size
    pitch = (h * (1 - top) - size) / max(1, lines)
    font = ImageFont.truetype(FONT, int(size * 1.7))
    for i in range(lines):
        y = h * top + pitch * (i + 0.6) + rng.uniform(-2, 2)
        x = w * left
        if numbers:
            d.text((x - size * 1.5, y - size * 1.45), str(i + 1) + ".", font=font, fill=ink)
        end = w * (right if i < lines - 1 or numbers else rng.uniform(0.35, 0.7))
        if numbers:
            end = w * rng.uniform(0.62, right)
        while x < end:
            length = rng.uniform(1.0, 4.2) * size
            word(d, x, y + (x / w - 0.5) * -size * 0.25, size, min(length, max(size, end - x)), rng, ink, max(3, int(size * 0.15)))
            x += length + size * rng.uniform(0.45, 0.7)
        if scratch is not None and i == scratch:
            for _ in range(46):   # a knife: pale gouges with a dark lip
                sx, sy = w * rng.uniform(left - 0.02, 0.62), y - size * rng.uniform(-0.35, 1.0)
                ex, ey = sx + w * rng.uniform(0.10, 0.28), sy + rng.uniform(-10, 10)
                d.line([(sx, sy + 2), (ex, ey + 2)], fill=(60, 44, 30, 200), width=3)
                d.line([(sx, sy), (ex, ey)], fill=(232, 220, 194, 235), width=3)
    img = img.convert("RGBA")
    return Image.alpha_composite(img, layer.filter(ImageFilter.GaussianBlur(0.6))).convert("RGB")


def save(img, name, size):
    img.resize(size, Image.LANCZOS).save(os.path.join(OUT, name))


def notes():
    w, h = 1024 * S // 2 * 2 // 2, 720 * S // 2
    for k in range(5):
        img = paper(w, h, 10 + k * 7, base=[(214, 198, 164), (206, 192, 166), (222, 208, 178), (198, 180, 142), (210, 200, 176)][k])
        img = writing(img, 100 + k, [9, 8, 10, 7, 9][k], [0.10, 0.16, 0.08, 0.14, 0.10][k], 0.08, 0.93, [22, 25, 20, 27, 22][k],
                      ink=[(20, 16, 24, 250), (16, 22, 56, 250), (34, 20, 14, 250), (18, 14, 18, 250), (16, 24, 52, 250)][k])
        save(torn(img, 40 + k, 0.010 if k % 2 else 0.018), "Note_%d.png" % (k + 1), (1024, 720))
    rules = writing(paper(w, h, 77, base=(224, 212, 184)), 501, 5, 0.10, 0.13, 0.92, 40, scratch=4, numbers=True)
    save(torn(rules, 90, 0.008), "Note_Rules.png", (1024, 720))


def kilim_card(name, field, motif, symbol):
    w, h = 512, 768
    img = paper(w, h, hash(name) % 1000 if False else sum(map(ord, name)), base=(206, 190, 156), dirt=1.2)
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    f, m = field + (225,), motif + (235,)
    d.rectangle([34, 34, w - 34, h - 34], outline=f, width=8)
    d.rectangle([92, 92, w - 92, h - 92], outline=f, width=4)
    step = 58
    for y0 in (63, h - 63):
        for x in range(63, w - 40, step):
            d.polygon([(x, y0 - 19), (x + 19, y0), (x, y0 + 19), (x - 19, y0)], fill=m)
            d.polygon([(x, y0 - 8), (x + 8, y0), (x, y0 + 8), (x - 8, y0)], fill=(214, 198, 164, 255))
    for x0 in (63, w - 63):
        for y in range(63 + step, h - 80, step):
            d.polygon([(x0, y - 19), (x0 + 19, y), (x0, y + 19), (x0 - 19, y)], fill=m)
            d.polygon([(x0, y - 8), (x0 + 8, y), (x0, y + 8), (x0 - 8, y)], fill=(214, 198, 164, 255))
    cx, cy = w // 2, h // 2
    for r, c in ((178, f), (158, (212, 196, 162, 255)), (140, m), (128, (212, 196, 162, 255))):   # stepped medallion
        pts = []
        for i in range(8):
            t = i / 8
            pts.append((cx + r * t, cy - 1.25 * r * (1 - t)))
            pts.append((cx + r * (t + 0.125), cy - 1.25 * r * (1 - t)))
        full = pts + [(2 * cx - x, y) for x, y in reversed(pts)]
        d.polygon(full + [(x, 2 * cy - y) for x, y in reversed(full)][::1], fill=c)
        d.polygon([(cx + sx * x0, cy + sy * y0) for sx, sy in ((1, -1),) for x0, y0 in ((0, 1.25 * r), (r, 0))] + [(cx, cy + 1.25 * r), (cx - r, cy)], fill=c)
    ink = field + (255,)
    if symbol == "eye":
        d.ellipse([cx - 84, cy - 44, cx + 84, cy + 44], outline=ink, width=9)
        d.ellipse([cx - 32, cy - 32, cx + 32, cy + 32], fill=ink)
        d.ellipse([cx - 11, cy - 11, cx + 11, cy + 11], fill=(212, 196, 162, 255))
    elif symbol == "key":
        d.ellipse([cx - 34, cy - 104, cx + 34, cy - 36], outline=ink, width=13)
        d.rectangle([cx - 7, cy - 40, cx + 7, cy + 92], fill=ink)
        d.rectangle([cx + 7, cy + 44, cx + 40, cy + 58], fill=ink)
        d.rectangle([cx + 7, cy + 74, cx + 32, cy + 88], fill=ink)
    else:
        d.ellipse([cx - 28, cy - 98, cx + 28, cy - 42], fill=ink)
        d.polygon([(cx, cy - 46), (cx + 62, cy + 92), (cx - 62, cy + 92)], fill=ink)
        d.line([(cx - 74, cy - 6), (cx, cy - 22), (cx + 74, cy - 6)], fill=ink, width=12, joint="curve")
    wear = noise(w, h, 9, 5) * 0.6 + noise(w, h, 60, 6) * 0.4
    a = np.asarray(layer.split()[3], np.float32) * np.clip(1.5 - wear * 1.0, 0.35, 1)
    layer.putalpha(Image.fromarray(a.astype(np.uint8)))
    save(torn(Image.alpha_composite(img.convert("RGBA"), layer).convert("RGB"), 7, 0.004), name, (512, 768))


def cassette():
    w, h = 1100, 700
    img = Image.new("RGB", (w, h), (24, 24, 27))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([14, 14, w - 14, h - 14], 40, outline=(52, 52, 58), width=8)
    label = paper(940, 420, 33, base=(212, 200, 170)).convert("RGB")
    label = writing(label, 612, 1, 0.02, 0.09, 0.8, 44, ink=(30, 34, 70, 235))
    img.paste(label.crop((0, 0, 940, 420)), (80, 70))
    d.rectangle([80, 70, 1020, 86], fill=(134, 44, 34))
    d.rectangle([80, 420, 1020, 440], fill=(134, 44, 34))
    d.rounded_rectangle([270, 255, 830, 400], 66, fill=(18, 18, 20))
    d.rounded_rectangle([440, 278, 660, 378], 10, fill=(44, 34, 28))
    for cx in (350, 750):
        d.ellipse([cx - 52, 275, cx + 52, 379], fill=(206, 200, 190))
        d.ellipse([cx - 36, 291, cx + 36, 363], fill=(14, 14, 16))
        for k in range(6):
            a = k * math.tau / 6
            d.line([(cx + 36 * math.cos(a), 327 + 36 * math.sin(a)), (cx + 22 * math.cos(a), 327 + 22 * math.sin(a))], fill=(206, 200, 190), width=11)
    d.polygon([(230, h - 22), (280, 545), (820, 545), (870, h - 22)], fill=(33, 33, 37), outline=(60, 60, 66))
    for x in (330, 440, 660, 770):
        d.ellipse([x - 14, 610, x + 14, 638], fill=(10, 10, 11))
    for x, y in ((46, 46), (w - 46, 46), (46, h - 46), (w - 46, h - 46), (w // 2, 500)):
        d.ellipse([x - 13, y - 13, x + 13, y + 13], fill=(96, 94, 92))
        d.line([(x - 8, y - 8), (x + 8, y + 8)], fill=(34, 34, 36), width=4)
    grime = noise(w, h, 40, 9)
    a = np.asarray(img, np.float32) * (0.72 + 0.4 * grime)[..., None]
    save(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), "Cassette.png", (1024, 652))


def clock():
    w = 1024
    img = paper(w, w, 55, base=(206, 190, 152), dirt=0.8)
    layer = Image.new("RGBA", (w, w), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    ink, c = (30, 24, 20, 240), w / 2
    for r, t in ((478, 8), (408, 4), (300, 3)):
        d.ellipse([c - r, c - r, c + r, c + r], outline=ink, width=t)
    for k in range(60):
        a = k * math.tau / 60
        r0 = 412 if k % 5 else 440
        d.line([(c + math.sin(a) * r0, c - math.cos(a) * r0), (c + math.sin(a) * 474, c - math.cos(a) * 474)], fill=ink, width=4 if k % 5 else 14)
    font = ImageFont.truetype(FONT, 118)
    try:
        font.set_variation_by_axes([700])
    except Exception:
        pass
    for k, s in enumerate(["XII", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI"]):
        a = k * math.tau / 12
        tile = Image.new("RGBA", (300, 200), (0, 0, 0, 0))
        ImageDraw.Draw(tile).text((150, 100), s, font=font, fill=ink, anchor="mm")
        tile = tile.rotate(-math.degrees(a), expand=True, resample=Image.BICUBIC)
        x, y = c + math.sin(a) * 352, c - math.cos(a) * 352
        layer.alpha_composite(tile, (int(x - tile.width / 2), int(y - tile.height / 2)))
    d.ellipse([c - 16, c - 16, c + 16, c + 16], fill=ink)
    crack = random.Random(4)
    x, y = c + 330, c - 380
    pts = [(x, y)]
    for _ in range(14):
        x -= crack.uniform(18, 52)
        y += crack.uniform(24, 60)
        pts.append((x, y))
    d.line(pts, fill=(70, 58, 44, 200), width=3)
    save(Image.alpha_composite(img.convert("RGBA"), layer).convert("RGB"), "Clock_Dial.png", (1024, 1024))


def photograph():
    """Cut into four pieces in the game: field and treeline / the tall far thing / heavy boots / the shorter brother."""
    w, h = 1024, 768
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    horizon = 0.37
    sky = 150 + 40 * (1 - yy / h) + 26 * (noise(w, h, 130, 3) - 0.5)
    ground = 212 + 24 * (noise(w, h, 70, 8) - 0.5) - 34 * (yy / h - 0.6)
    line = h * (horizon + 0.012 * np.sin(xx / 170))
    img = Image.fromarray(np.clip(np.where(yy < line, sky, ground), 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img)
    rng = random.Random(12)
    for _ in range(46):
        x, s = rng.uniform(0, w), rng.uniform(36, 92)
        if 720 < x < 860:
            continue   # a gap in the trees, where it stands
        y = h * (horizon + 0.012)
        d.polygon([(x, y - s), (x + s * 0.24, y), (x - s * 0.24, y)], fill=rng.randint(74, 108))
    img = img.filter(ImageFilter.GaussianBlur(2.4))
    thing = Image.new("L", (w, h), 0)   # taller than the trees, arms that end too low
    g = ImageDraw.Draw(thing)
    g.ellipse([770, 126, 800, 166], fill=235)
    g.polygon([(758, 164), (812, 164), (804, 318), (766, 318)], fill=235)
    g.line([(760, 170), (744, 236), (740, 304)], fill=235, width=9, joint="curve")
    g.line([(810, 170), (826, 236), (830, 304)], fill=235, width=9, joint="curve")
    g.polygon([(766, 250), (783, 250), (778, 330), (768, 330)], fill=235)
    g.polygon([(787, 250), (804, 250), (802, 330), (792, 330)], fill=235)
    img = Image.composite(Image.new("L", (w, h), 34), img, thing.filter(ImageFilter.GaussianBlur(2.6)))
    d = ImageDraw.Draw(img)
    for x, top, sc in ((300, 300, 0.92), (704, 404, 0.68)):
        d.ellipse([x - 40 * sc, top, x + 40 * sc, top + 96 * sc], fill=150)
        d.pieslice([x - 48 * sc, top - 22 * sc, x + 48 * sc, top + 62 * sc], 180, 360, fill=46)
        d.polygon([(x - 76 * sc, top + 104 * sc), (x + 76 * sc, top + 104 * sc), (x + 92 * sc, top + 320 * sc), (x - 92 * sc, top + 320 * sc)], fill=56)
        for s in (-1, 1):
            cx = x + s * 44 * sc
            d.rectangle([cx - 26 * sc, top + 316 * sc, cx + 26 * sc, top + 410 * sc], fill=52)
            d.rounded_rectangle([cx - 36 * sc, top + 396 * sc, cx + 38 * sc, top + 446 * sc], 12, fill=26)
            d.line([(x + s * 72 * sc, top + 120 * sc), (x + s * 104 * sc, top + 290 * sc)], fill=50, width=int(34 * sc))
        for ex in (-15, 15):
            d.ellipse([x + ex * sc - 5 * sc, top + 42 * sc, x + ex * sc + 5 * sc, top + 52 * sc], fill=38)
        d.ellipse([x - 120 * sc, top + 432 * sc, x + 120 * sc, top + 462 * sc], outline=170, width=5)
    img = img.filter(ImageFilter.GaussianBlur(1.3))
    f = np.asarray(img, np.float32) / 255 * (0.86 + 0.28 * noise(w, h, 3, 21)) + 0.05 * (noise(w, h, 160, 22) - 0.5)
    f = np.clip(f * (1 - 0.45 * (((xx / w - 0.5) ** 2 + (yy / h - 0.5) ** 2) * 2)), 0, 1)
    rgb = np.stack([f ** 0.92 * 226 + 16, f ** 1.05 * 200 + 12, f ** 1.3 * 160 + 10], -1)
    out = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8))
    ImageDraw.Draw(out).rectangle([0, 0, w - 1, h - 1], outline=(216, 204, 176), width=26)
    save(out, "Photograph.png", (1024, 768))


def child_drawing():
    """Red and black crayon: one child in the lit house, one outside in the snow, the same red scarf, an arrow."""
    w, h = 1024, 720
    img = paper(w, h, 61, base=(222, 212, 188), dirt=0.7)
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    rng = random.Random(9)
    black, red, blue, yellow = (28, 24, 26, 225), (164, 30, 26, 230), (70, 92, 138, 190), (206, 160, 50, 215)

    def crayon(pts, ink, width):
        for _ in range(3):
            d.line([(x + rng.uniform(-3, 3), y + rng.uniform(-3, 3)) for x, y in pts], fill=ink, width=width, joint="curve")

    def child(x, y, s):
        crayon([(x + math.cos(a / 10 * math.tau) * 24 * s, y + math.sin(a / 10 * math.tau) * 26 * s) for a in range(11)], black, 5)
        crayon([(x, y + 28 * s), (x, y + 96 * s)], black, 6)
        crayon([(x - 34 * s, y + 52 * s), (x + 34 * s, y + 52 * s)], black, 5)
        crayon([(x - 24 * s, y + 138 * s), (x, y + 96 * s), (x + 24 * s, y + 138 * s)], black, 5)
        for k in range(4):
            crayon([(x - 20 * s, y + (30 + 3 * k) * s), (x + 20 * s, y + (32 + 3 * k) * s)], red, 7)
        crayon([(x + 14 * s, y + 38 * s), (x + 22 * s, y + 78 * s)], red, 9)
        for e in (-8, 8):
            d.ellipse([x + e * s - 4, y - 6, x + e * s + 4, y + 2], fill=black)

    crayon([(110, 600), (110, 300), (270, 150), (430, 300), (430, 600), (110, 600)], black, 8)
    crayon([(90, 312), (270, 140), (450, 312)], red, 10)
    for k in range(26):
        crayon([(205 + k * 5, 598), (207 + k * 5, 350)], yellow, 5)
    crayon([(200, 600), (200, 345), (340, 345), (340, 600)], black, 7)
    child(270, 420, 1.0)
    child(740, 400, 1.05)
    for _ in range(90):
        x, y = rng.uniform(470, 980), rng.uniform(60, 640)
        d.ellipse([x - 5, y - 5, x + 5, y + 5], outline=blue, width=3)
    crayon([(20, 622), (300, 612), (620, 628), (1000, 616)], blue, 7)
    crayon([(900, 230), (790, 350)], red, 8)
    crayon([(838, 336), (788, 352), (800, 300)], red, 8)
    for pts in ([(866, 210), (866, 140)], [(866, 142), (898, 156), (868, 174)], [(868, 174), (904, 192), (866, 210)],
                [(948, 142), (914, 144), (916, 208), (950, 206)], [(916, 176), (942, 174)], [(964, 210), (962, 142), (996, 206), (994, 140)]):
        crayon(pts, red, 7)   # BEN
    a = np.asarray(layer.split()[3], np.float32) * np.clip(1.45 - noise(w, h, 3, 71) * 1.1, 0.25, 1)
    layer.putalpha(Image.fromarray(a.astype(np.uint8)))
    save(torn(Image.alpha_composite(img.convert("RGBA"), layer).convert("RGB"), 91, 0.008), "Drawing.png", (1024, 720))


def recorder():
    """Top of a flat 1980s cassette recorder. No brand."""
    w, h = 1200, 800
    img = Image.new("RGB", (w, h), (38, 37, 38))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([10, 10, w - 10, h - 10], 26, outline=(70, 68, 66), width=6)
    d.rounded_rectangle([50, 50, 530, 520], 18, fill=(24, 24, 25), outline=(92, 90, 86), width=5)
    for y in range(80, 500, 22):
        for x in range(82, 510, 22):
            d.ellipse([x - 6, y - 6, x + 6, y + 6], fill=(6, 6, 7))
    d.rounded_rectangle([580, 50, 1150, 440], 16, fill=(16, 16, 17), outline=(128, 124, 116), width=6)
    tape = Image.open(os.path.join(OUT, "Cassette.png")).resize((500, 318))
    img.paste(Image.blend(tape, Image.new("RGB", tape.size, (18, 20, 22)), 0.45), (615, 86))
    d.rectangle([580, 470, 1150, 476], fill=(150, 146, 138))
    font = ImageFont.truetype(FONT, 34)
    d.ellipse([1096, 492, 1118, 514], fill=(190, 26, 18))
    d.text((1030, 484), "REC", font=font, fill=(196, 190, 178))
    d.rectangle([50, 560, 1150, 566], fill=(84, 82, 80))
    grime = noise(w, h, 34, 19) * 0.6 + noise(w, h, 6, 20) * 0.4
    a = np.asarray(img, np.float32) * (0.66 + 0.55 * grime)[..., None]
    save(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), "Recorder_Top.png", (1024, 683))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    notes()
    kilim_card("Card_Belief.png", (38, 52, 84), (112, 34, 30), "eye")
    kilim_card("Card_Item.png", (44, 62, 44), (128, 86, 34), "key")
    kilim_card("Card_Person.png", (92, 40, 28), (40, 48, 70), "person")
    cassette()
    clock()
    photograph()
    child_drawing()
    recorder()
    print("\n".join(sorted(f for f in os.listdir(OUT) if f.endswith(".png"))))
