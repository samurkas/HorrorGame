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


def writing(img, seed, lines, top, left, right, size, ink=(34, 28, 38, 225), scratch=None, numbers=False):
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
            word(d, x, y + (x / w - 0.5) * -size * 0.25, size, min(length, max(size, end - x)), rng, ink, max(2, int(size * 0.085)))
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
                      ink=[(34, 28, 38, 225), (28, 34, 66, 220), (44, 30, 24, 225), (30, 26, 30, 235), (28, 36, 62, 215)][k])
        save(torn(img, 40 + k, 0.010 if k % 2 else 0.018), "Note_%d.png" % (k + 1), (1024, 720))
    rules = writing(paper(w, h, 77, base=(224, 212, 184)), 501, 5, 0.12, 0.13, 0.92, 30, scratch=4, numbers=True)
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
    """Two brothers at the edge of a snowfield; a dark shape stands behind them. Cut into four pieces in the game."""
    w, h = 1024, 768
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    sky = 150 + 40 * (1 - yy / h) + 26 * (noise(w, h, 130, 3) - 0.5)
    ground = 214 + 22 * (noise(w, h, 70, 8) - 0.5) - 30 * (yy / h - 0.6)
    line = h * (0.52 + 0.02 * np.sin(xx / 170))
    a = np.where(yy < line, sky, ground)
    img = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img)
    rng = random.Random(12)
    for _ in range(26):
        x, s = rng.uniform(0, w), rng.uniform(50, 130)
        y = h * 0.53
        d.polygon([(x, y - s), (x + s * 0.24, y), (x - s * 0.24, y)], fill=rng.randint(84, 116))
    img = img.filter(ImageFilter.GaussianBlur(3.2))
    ghost = Image.new("L", (w, h), 0)
    g = ImageDraw.Draw(ghost)
    g.ellipse([474, 96, 560, 210], fill=205)
    g.polygon([(430, 200), (604, 200), (648, 560), (386, 560)], fill=205)
    g.line([(604, 230), (668, 470)], fill=205, width=30)
    g.line([(430, 230), (366, 470)], fill=205, width=30)
    img = Image.composite(Image.new("L", (w, h), 40), img, ghost.filter(ImageFilter.GaussianBlur(9)))
    d = ImageDraw.Draw(img)
    for x, top, sc in ((352, 236, 1.0), (668, 318, 0.80)):
        d.ellipse([x - 40 * sc, top, x + 40 * sc, top + 96 * sc], fill=150)
        d.pieslice([x - 48 * sc, top - 22 * sc, x + 48 * sc, top + 62 * sc], 180, 360, fill=46)
        d.polygon([(x - 76 * sc, top + 108 * sc), (x + 76 * sc, top + 108 * sc), (x + 92 * sc, top + 330 * sc), (x - 92 * sc, top + 330 * sc)], fill=58)
        for s in (-1, 1):
            d.rectangle([x + s * 44 * sc - 27 * sc, top + 326 * sc, x + s * 44 * sc + 27 * sc, top + 452 * sc], fill=48)
            d.line([(x + s * 72 * sc, top + 120 * sc), (x + s * 104 * sc, top + 290 * sc)], fill=52, width=int(34 * sc))
        for ex in (-15, 15):
            d.ellipse([x + ex * sc - 5, top + 42 * sc, x + ex * sc + 5, top + 52 * sc], fill=40)
    img = img.filter(ImageFilter.GaussianBlur(1.5))
    f = np.asarray(img, np.float32) / 255 * (0.86 + 0.28 * noise(w, h, 3, 21)) + 0.05 * (noise(w, h, 160, 22) - 0.5)
    vig = 1 - 0.45 * (((xx / w - 0.5) ** 2 + (yy / h - 0.5) ** 2) * 2)
    f = np.clip(f * vig, 0, 1)
    rgb = np.stack([f ** 0.92 * 226 + 16, f ** 1.05 * 200 + 12, f ** 1.3 * 160 + 10], -1)
    out = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(out)
    d.rectangle([0, 0, w - 1, h - 1], outline=(216, 204, 176), width=26)
    save(out, "Photograph.png", (1024, 768))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    notes()
    kilim_card("Card_Belief.png", (38, 52, 84), (112, 34, 30), "eye")
    kilim_card("Card_Item.png", (44, 62, 44), (128, 86, 34), "key")
    kilim_card("Card_Person.png", (92, 40, 28), (40, 48, 70), "person")
    cassette()
    clock()
    photograph()
    print("\n".join(sorted(f for f in os.listdir(OUT) if f.endswith(".png"))))
