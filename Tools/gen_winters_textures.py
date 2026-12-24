"""Draws the textures of the "Fifteen Winters" corridor and the first memory (own work, no source images).
Usage: python Tools/gen_winters_textures.py  ->  Assets/_Project/Textures/Winters_*.png"""
import math, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "_Project", "Textures")
rng = np.random.default_rng(2010)


def noise(h, w, cells, octaves=5):
    total, amp, norm = np.zeros((h, w)), 1.0, 0.0
    for o in range(octaves):
        n = cells * 2 ** o
        g = (rng.random((max(2, n * h // max(h, w)) + 3, max(2, n * w // max(h, w)) + 3)) * 255).astype(np.uint8)
        total += np.asarray(Image.fromarray(g).resize((w, h), Image.BICUBIC), float) / 255 * amp
        norm += amp
        amp *= 0.55
    return total / norm


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def save(name, rgb, alpha=None):
    a = np.clip(rgb, 0, 1)
    if alpha is not None:
        a = np.dstack([a, np.clip(alpha, 0, 1)])
    Image.fromarray((a * 255).astype(np.uint8)).save(os.path.join(OUT, name))


S = 512
y, x = np.mgrid[0:S, 0:S] / (S - 1) * 2 - 1
r = np.hypot(x, y)

# ---- frost: feathers growing out of a crowded middle ----
img = Image.new("L", (S * 2, S * 2), 0)
d = ImageDraw.Draw(img)


def feather(px, py, ang, length, width, depth):
    steps = max(3, int(length / 7))
    for i in range(steps):
        k = i / steps
        nx, ny = px + math.cos(ang) * 7, py + math.sin(ang) * 7
        d.line([(px, py), (nx, ny)], fill=int(235 * (1 - k * 0.6)), width=max(1, int(width * (1 - k))))
        if depth > 0 and i % 2 == 0:
            for side in (-1, 1):
                feather(px, py, ang + side * (0.95 + rng.normal(0, 0.08)), length * 0.34 * (1 - k * 0.7), width * 0.55, depth - 1)
        px, py = nx, ny
        ang += rng.normal(0, 0.035)


for i in range(46):
    a0 = rng.random() * 6.283
    rad = rng.random() * 0.34 * S
    feather(S + math.cos(a0) * rad, S + math.sin(a0) * rad, a0 + rng.normal(0, 0.5), rng.uniform(0.25, 0.62) * S, 5, 2)
lines = np.asarray(img.filter(ImageFilter.GaussianBlur(1.6)).resize((S, S), Image.LANCZOS), float) / 255
haze = np.asarray(img.filter(ImageFilter.GaussianBlur(26)).resize((S, S), Image.LANCZOS), float) / 255
alpha = np.clip(lines * 0.62 + haze * 0.85, 0, 1) * (1 - smooth(r + (noise(S, S, 5) - 0.5) * 0.35, 0.62, 0.98))
save("Winters_Frost.png", np.ones((S, S, 3)), alpha * 0.9)

# ---- a stain or a bare patch: ragged, with a darker tide line ----
n = noise(S, S, 4)
edge = r + (n - 0.5) * 1.25
body = 1 - smooth(edge, 0.52, 0.66)
tide = np.exp(-((edge - 0.55) / 0.045) ** 2)
fade = 1 - smooth(r, 0.86, 1.0)
tone = 0.75 + 0.5 * (noise(S, S, 12) - 0.5) - 0.28 * tide
save("Winters_Patch.png", np.repeat(tone[..., None], 3, 2) + 0.12, body * fade * (0.72 + 0.28 * tide))

# ---- blown snow: thick in the middle, thinning into single grains ----
n = noise(S, S, 6)
cover = 1 - smooth(r + (n - 0.5) * 1.0, 0.36, 0.92)
grain = noise(S, S, 90, 2)
alpha = smooth(cover + (grain - 0.5) * 0.9, 0.34, 0.62) * (1 - smooth(r, 0.90, 1.0))
shade = 0.86 + 0.28 * (noise(S, S, 14) - 0.5)
save("Winters_SnowPatch.png", np.stack([shade * 0.96, shade * 0.985, shade], -1), alpha)

# ---- the night behind the windows: pale snow light at the horizon, firs, a slope ----
W, H = 1024, 768
yy = np.linspace(0, 1, H)[:, None] * np.ones((1, W))
sky = 0.16 + 0.84 * smooth(yy, 0.05, 0.62)
sky = sky * (0.86 + 0.28 * noise(H, W, 5))
rgb = np.stack([sky * 0.40, sky * 0.50, sky * 0.64], -1)


def firs(base, height, count, tone, seed):
    im = Image.new("L", (W, H), 0)
    dr = ImageDraw.Draw(im)
    g = np.random.default_rng(seed)
    for _ in range(count):
        cx, hh = g.uniform(-20, W + 20), height * g.uniform(0.55, 1.15)
        by = base + g.uniform(-8, 14)
        dr.rectangle([cx - hh * 0.012, by - hh * 0.2, cx + hh * 0.012, by + 8], fill=255)
        layers = 9
        for k in range(layers):
            t = k / layers
            w2 = hh * 0.17 * (1 - t) * g.uniform(0.8, 1.15) + 1
            top = by - hh * (0.12 + 0.88 * (t + 1.5 / layers))
            bot = by - hh * (0.10 + 0.88 * t)
            dr.polygon([(cx, top), (cx - w2, bot + g.uniform(0, 5)), (cx - w2 * 0.4, bot - 3), (cx + w2 * 0.4, bot - 2), (cx + w2, bot + g.uniform(0, 5))], fill=255)
    m = np.asarray(im.filter(ImageFilter.GaussianBlur(1.3)), float)[..., None] / 255
    return m, np.array(tone)


for args in ((H * 0.66, 170, 46, (0.16, 0.21, 0.28), 1), (H * 0.70, 300, 15, (0.075, 0.10, 0.14), 2), (H * 0.74, 470, 5, (0.028, 0.036, 0.052), 3)):
    m, tone = firs(*args)
    rgb = rgb * (1 - m) + tone * m
ground = smooth(yy + (noise(H, W, 4) - 0.5) * 0.05, 0.665, 0.70)[..., None]
snow = 0.46 + 0.2 * noise(H, W, 8) - 0.10 * smooth(yy, 0.7, 1.0)
rgb = rgb * (1 - ground) + np.stack([snow * 0.62, snow * 0.76, snow * 0.98], -1) * ground
flakes = Image.new("L", (W, H), 0)
fd = ImageDraw.Draw(flakes)
for _ in range(420):
    fx, fy, fr = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(0.6, 2.2)
    fd.ellipse([fx - fr, fy - fr, fx + fr, fy + fr], fill=int(rng.uniform(70, 190)))
f = np.asarray(flakes.filter(ImageFilter.GaussianBlur(0.8)), float)[..., None] / 255
rgb = rgb * (1 - f) + np.array([0.75, 0.83, 0.95]) * f
save("Winters_NightView.png", rgb)
print("ok")
