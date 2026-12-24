"""Draws the textures of the kitchen tableware (own work, no source images).
Usage: python Tools/gen_tableware.py  ->  Assets/_Project/Textures/Soup_Tarhana.png, Copper_Hammered_N.png, Copper_Worn.png"""
import os
import numpy as np
from PIL import Image, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "_Project", "Textures")
rng = np.random.default_rng(1985)


def noise(size, cells, octaves=4, tile=True):
    total, amp, norm = np.zeros((size, size)), 1.0, 0.0
    for o in range(octaves):
        n = cells * 2 ** o
        g = rng.random((n, n))
        g = np.pad(g, ((2, 2), (2, 2)), mode="wrap")
        img = Image.fromarray((g * 255).astype(np.uint8)).resize((size * (n + 4) // n,) * 2, Image.BICUBIC)
        off = size * 2 // n
        total += np.asarray(img, float)[off:off + size, off:off + size] / 255 * amp
        norm += amp
        amp *= 0.5
    return total / norm


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# ---------- soup: tarhana with a swirl of browned pepper butter and dried mint ----------
S = 512
y, x = np.mgrid[0:S, 0:S] / (S - 1) * 2 - 1
r = np.hypot(x, y)
a = np.arctan2(y, x)
warp = noise(S, 5)
base = np.stack([np.full((S, S), c) for c in (0.63, 0.335, 0.135)], -1)
base *= (0.86 + 0.26 * noise(S, 9))[..., None]
base *= (1 - 0.32 * smooth(r, 0.72, 1.0))[..., None]                       # thicker, darker towards the wall
swirl = np.sin(a * 1.0 + r * 9.0 + warp * 5.5)
butter = smooth(swirl, 0.80, 0.97) * smooth(r, 0.10, 0.22) * (1 - smooth(r, 0.55, 0.78))
butter *= smooth(noise(S, 14, 3), 0.34, 0.52)
base = base * (1 - butter[..., None] * 0.85) + np.array([0.50, 0.085, 0.015]) * butter[..., None] * 0.85
for _ in range(46):                                                       # drops of fat
    ang, rad = rng.random() * 6.283, rng.random() ** 0.6 * 0.72
    cx, cy, rr = np.cos(ang) * rad, np.sin(ang) * rad, rng.uniform(0.006, 0.024)
    d = np.hypot(x - cx, y - cy)
    base = base * (1 - (smooth(-d, -rr, -rr * 0.8) * 0.45)[..., None]) + np.array([0.72, 0.30, 0.06]) * (smooth(-d, -rr, -rr * 0.8) * 0.45)[..., None]
for _ in range(150):                                                      # mint and pepper flakes
    ang, rad = rng.random() * 6.283, abs(rng.normal(0.18, 0.26))
    if rad > 0.85:
        continue
    cx, cy, t = np.cos(ang) * rad, np.sin(ang) * rad, rng.random() * 3.14
    u, v = (x - cx) * np.cos(t) + (y - cy) * np.sin(t), -(x - cx) * np.sin(t) + (y - cy) * np.cos(t)
    m = smooth(-np.hypot(u / rng.uniform(0.008, 0.02), v / rng.uniform(0.004, 0.009)), -1.0, -0.7) * 0.9
    col = np.array([0.10, 0.12, 0.05]) if rng.random() < 0.65 else np.array([0.34, 0.05, 0.02])
    base = base * (1 - m[..., None]) + col * m[..., None]
Image.fromarray((np.clip(base, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6)).save(os.path.join(OUT, "Soup_Tarhana.png"))

# ---------- hammered copper: tileable dents as a normal map, and a worn tint ----------
T = 512
ty, tx = np.mgrid[0:T, 0:T] / T
h = np.full((T, T), 9.0)
n = 11
for i in range(n):
    for j in range(n):
        cx, cy = (i + 0.5 * (j % 2) + rng.uniform(-0.22, 0.22) + 0.5) / n, (j + rng.uniform(-0.22, 0.22) + 0.5) / n
        dx, dy = np.abs(tx - cx), np.abs(ty - cy)
        d = np.hypot(np.minimum(dx, 1 - dx), np.minimum(dy, 1 - dy)) * n
        h = np.minimum(h, d * rng.uniform(0.9, 1.1))
h = np.clip(h, 0, 0.9) ** 2 + 0.10 * noise(T, 24)
gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 11
gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 11
l = np.sqrt(gx ** 2 + gy ** 2 + 1)
nrm = np.stack([-gx / l, gy / l, 1 / l], -1) * 0.5 + 0.5
Image.fromarray((nrm * 255).astype(np.uint8)).save(os.path.join(OUT, "Copper_Hammered_N.png"))

worn = 0.62 + 0.38 * smooth(noise(T, 4, 5), 0.30, 0.62)                    # soot and fingers
tint = np.stack([worn, worn ** 1.12, worn ** 1.22], -1)
gloss = np.clip(0.35 + 0.65 * smooth(noise(T, 7, 5), 0.30, 0.66), 0, 1)
Image.fromarray((np.dstack([tint, gloss]) * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "Copper_Worn.png"))
print("ok")
