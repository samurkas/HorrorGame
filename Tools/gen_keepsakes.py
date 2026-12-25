"""Textures of the small things the story hangs on: the knitted mitten, the open journal, jar labels and the clock's face.
Original work; the only outside sources are the project's own OFL fonts.

Run: python Tools/gen_keepsakes.py
"""
import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

import gen_paper_textures as papers

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "Assets", "_Project", "Textures", "Keepsakes")
FONTS = os.path.join(ROOT, "Assets", "ThirdParty", "GoogleFonts")


def save(im, name):
    im.save(os.path.join(OUT, name), optimize=True)
    print(name, im.size)


def font(path, size):
    return ImageFont.truetype(os.path.join(FONTS, path), size)


def knit():
    """Stockinette, tileable: 8 stitches across, 10 rows. White, so that a material can dye it."""
    n, cols, rows = 512, 8, 10
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    u, v = xx / n * cols, yy / n * rows
    height = np.zeros((n, n), np.float32)
    twist = np.zeros((n, n), np.float32)
    for row in range(-1, rows + 1):
        for col in range(-1, cols + 1):
            for side in (-1, 1):
                cx, cy = col + 0.5 + side * 0.235, row + 0.5
                a = side * math.radians(24)
                dx, dy = u - cx, v - cy
                along = dx * math.sin(a) + dy * math.cos(a)
                across = dx * math.cos(a) - dy * math.sin(a)
                d = (across / 0.235) ** 2 + (along / 0.80) ** 2
                h = np.sqrt(np.clip(1 - d, 0, 1)) * (0.80 + 0.20 * np.clip(0.5 - dy, 0, 1))
                t = 0.5 + 0.5 * np.sin((along * 5.2 + across * 7.0 * side) * math.tau)
                twist = np.where(h > height, t, twist)
                height = np.maximum(height, h)
    rng = np.random.default_rng(7)
    fuzz = Image.fromarray((rng.random((n, n)) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.1))
    fuzz = (np.asarray(fuzz, np.float32) / 255 - 0.5) * 2.2
    shade = 0.20 + 0.80 * height ** 0.8 - 0.16 * twist * height + 0.12 * fuzz
    rgb = np.repeat(shade[..., None], 3, -1)
    save(Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8)), "Knit.png")

    relief = height * 9 + twist * height * 1.4 + fuzz * 0.5
    gx = (np.roll(relief, -1, 1) - np.roll(relief, 1, 1)) * 0.5
    gy = (np.roll(relief, -1, 0) - np.roll(relief, 1, 0)) * 0.5
    nrm = np.dstack([-gx, gy, np.ones_like(gx) * 1.6])
    nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)
    save(Image.fromarray(((nrm * 0.5 + 0.5) * 255).astype(np.uint8)), "Knit_N.png")


def journal():
    """The open case journal: two ruled pages in a hurried hand and a pencil plan of the house. Nothing in it is readable
    on purpose: what the journal says is on its own screen."""
    w, h = 1024, 716
    img = papers.paper(w, h, 71, base=(206, 192, 160), dirt=0.7, folds=False).convert("RGB")
    d = ImageDraw.Draw(img, "RGBA")
    for page in (0, 1):
        x0 = page * w // 2
        for y in range(92, h - 40, 27):
            d.line([(x0 + 26, y), (x0 + w // 2 - 26, y)], fill=(92, 112, 142, 80), width=2)
        d.line([(x0 + 72, 40), (x0 + 72, h - 30)], fill=(160, 62, 52, 90), width=2)
    rng = random.Random(3)
    for page, first, last in ((0, 0, 20), (1, 11, 19)):
        for i in range(first, last):
            if rng.random() < 0.16:
                continue
            x, end = page * w // 2 + 84, page * w // 2 + rng.uniform(260, 470)
            y = 88 + i * 27
            while x < end:
                length = rng.uniform(16, 74)
                papers.word(d, x, y, 17, min(length, max(17, end - x)), rng, (28, 30, 52, 235), 2)
                x += length + rng.uniform(8, 14)
    # the house from above, walls gone over twice, a cross at the door
    pencil = (40, 38, 40, 190)
    ox, oy, k = w // 2 + 92, 336, 27.5
    rooms = [(0, 0, 6, 5), (6, 0, 12, 5), (0, 5, 12, 7), (0, 7, 5, 11), (5, 7, 8.5, 11), (8.5, 7, 12, 11)]
    for x0, z0, x1, z1 in rooms:
        for _ in range(2):
            o = [rng.uniform(-2.2, 2.2) for _ in range(8)]
            pts = [(ox + x0 * k + o[0], oy - z0 * k * 0.86 + o[1]), (ox + x1 * k + o[2], oy - z0 * k * 0.86 + o[3]),
                   (ox + x1 * k + o[4], oy - z1 * k * 0.86 + o[5]), (ox + x0 * k + o[6], oy - z1 * k * 0.86 + o[7])]
            d.line(pts + pts[:1], fill=pencil, width=2)
    for a, b in (((2.4, -0.4), (3.6, 0.4)), ((2.4, 0.4), (3.6, -0.4))):
        d.line([(ox + a[0] * k, oy - a[1] * k), (ox + b[0] * k, oy - b[1] * k)], fill=(140, 34, 28, 230), width=4)
    a = np.asarray(img, np.float32)
    xx = np.arange(w, dtype=np.float32)
    gutter = np.exp(-((xx - w / 2) / 26) ** 2) * 0.55
    a = a * (1 - gutter)[None, :, None]
    save(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), "Journal_Open.png")


def labels():
    """Four jar labels in one picture, two hands, the last one smaller."""
    w = 512
    img = Image.new("RGB", (w, w))
    texts = [("Kuşburnu", "1984"), ("Turşu", "1984"), ("Erik", "1985"), ("Bal", "1991")]
    hands = ["Caveat/Caveat-Variable.ttf", "Caveat/Caveat-Variable.ttf", "MarckScript/MarckScript-Regular.ttf", "BadScript/BadScript-Regular.ttf"]
    for i, (name, year) in enumerate(texts):
        tile = papers.paper(w // 2, w // 2, 90 + i, base=(214, 202, 172), dirt=1.0, folds=False).convert("RGB")
        d = ImageDraw.Draw(tile)
        d.rectangle([14, 14, w // 2 - 15, w // 2 - 15], outline=(120, 44, 36), width=5)
        d.rectangle([24, 24, w // 2 - 25, w // 2 - 25], outline=(120, 44, 36), width=1)
        d.text((w // 4, w // 4 - 16), name, font=font(hands[i], (52, 64, 60, 44)[i]), fill=(26, 26, 46), anchor="mm")
        d.text((w // 4, w // 4 + 56), year, font=font(hands[i], 48 if i < 3 else 34), fill=(26, 26, 46), anchor="mm")
        img.paste(tile, ((i % 2) * w // 2, (i // 2) * w // 2))
    save(img, "Jar_Labels.png")


def clock():
    """The wall clock from the front, cut round: dial behind a turned walnut ring with a brass lip. Hands apart."""
    n, c = 1200, 600
    dial = Image.open(os.path.join(ROOT, "Assets", "_Project", "Textures", "Papers", "Clock_Dial.png")).convert("RGB")
    a = np.asarray(dial, np.float32)
    canvas = np.zeros((n, n, 3), np.float32)
    canvas[88:88 + 1024, 88:88 + 1024] = np.clip(a, 0, 255)
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    dx, dy = xx - c + 0.5, yy - c + 0.5
    r, ang = np.hypot(dx, dy), np.arctan2(dy, dx)
    light = (-dx * 0.55 - dy * 0.83) / np.maximum(r, 1)          # 1 toward the upper left
    inner, lip, outer = 490, 506, 594
    glass = 1 - 0.55 * np.clip((r - 300) / 190, 0, 1) ** 2.4     # darker toward the rim
    canvas *= glass[..., None]
    shadow = np.clip((r - 452) / 38, 0, 1) * np.clip(light, 0, 1) * 0.55     # the ring's shadow on the paper
    canvas *= (1 - shadow)[..., None]
    grain = papers.noise(n, n, 5, 3) * 0.35 + 0.65 * (0.5 + 0.5 * np.sin(r * 0.42 + 3 * np.sin(ang * 3) + 7 * papers.noise(n, n, 60, 4)))
    t = np.clip((r - lip) / (outer - lip), 0, 1)
    bead = np.sin(np.clip(t / 0.30, 0, 1) * math.pi) * 0.5 + np.sin(np.clip((t - 0.30) / 0.70, 0, 1) * math.pi)
    slope = np.where(t < 0.15, 1, np.where(t < 0.30, -1, np.where(t < 0.65, 1, -1)))
    wood = np.array([74, 43, 25], np.float32) * (0.55 + 0.55 * grain[..., None]) * (0.62 + 0.42 * bead[..., None])
    wood *= (1 - 0.42 * slope * light)[..., None]
    wood += (np.clip(-slope * light, 0, 1) ** 6 * bead * 40)[..., None]
    brass = np.array([168, 126, 62], np.float32) * (0.62 + 0.5 * np.clip(-light, -0.6, 1) + 0.10 * grain)[..., None]
    canvas = np.where(((r >= inner) & (r < lip))[..., None], brass, canvas)
    canvas = np.where((r >= lip)[..., None], wood, canvas)
    alpha = np.clip(outer - r, 0, 1) * 255
    out = np.dstack([np.clip(canvas, 0, 255), alpha]).astype(np.uint8)
    save(Image.fromarray(out, "RGBA").resize((1024, 1024), Image.LANCZOS), "Clock_Face.png")

    def hand(name, size, shape):
        big = Image.new("L", (size[0] * 4, size[1] * 4), 0)
        shape(ImageDraw.Draw(big), size[0] * 4, size[1] * 4)
        m = np.asarray(big.filter(ImageFilter.GaussianBlur(5)), np.float32) / 255
        gy, gx = np.gradient(m)
        rim = np.clip((gx * 0.6 + gy * 0.8) * 26, -1, 1)
        rgb = np.array([22, 19, 20], np.float32)[None, None] + np.clip(rim, 0, 1)[..., None] * 70
        im = Image.fromarray(np.dstack([rgb, np.asarray(big, np.float32)]).clip(0, 255).astype(np.uint8), "RGBA")
        save(im.resize(size, Image.LANCZOS), name)

    def hour(d, w, h):
        m = w / 2
        d.polygon([(m - 26, h), (m + 26, h), (m + 16, h * 0.36), (m - 16, h * 0.36)], fill=255)
        d.ellipse([m - w * 0.36, h * 0.17, m + w * 0.36, h * 0.17 + w * 0.72], fill=255)
        d.ellipse([m - w * 0.16, h * 0.17 + w * 0.20, m + w * 0.16, h * 0.17 + w * 0.52], fill=0)
        d.polygon([(m - 34, h * 0.20), (m + 34, h * 0.20), (m, 8)], fill=255)

    def minute(d, w, h):
        m = w / 2
        d.polygon([(m - 22, h), (m + 22, h), (m + 10, h * 0.36), (m - 10, h * 0.36)], fill=255)
        d.ellipse([m - w * 0.33, h * 0.30, m + w * 0.33, h * 0.30 + w * 0.66], fill=255)
        d.ellipse([m - w * 0.13, h * 0.30 + w * 0.20, m + w * 0.13, h * 0.30 + w * 0.46], fill=0)
        d.polygon([(m - 26, h * 0.315), (m + 26, h * 0.315), (m, 8)], fill=255)

    hand("Clock_Hour.png", (96, 320), hour)
    hand("Clock_Minute.png", (72, 448), minute)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    knit()
    journal()
    labels()
    clock()
