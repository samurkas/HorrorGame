"""Draws the crack and tarnish overlay of the corridor mirror (own work, no source images).
Usage: python Tools/gen_mirror_cracks.py   ->  Assets/_Project/Textures/Mirror_CrackOverlay.png"""
import math, os, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

W, H, S = 768, 1080, 2
rnd = random.Random(1401)
np.random.seed(1401)
out = os.path.join(os.path.dirname(__file__), "..", "Assets", "_Project", "Textures", "Mirror_CrackOverlay.png")

impact = (W * S * 0.60, H * S * 0.40)
dark = Image.new("L", (W * S, H * S), 0)
light = Image.new("L", (W * S, H * S), 0)
dd, dl = ImageDraw.Draw(dark), ImageDraw.Draw(light)


def stroke(points, width, strength):
    for i in range(len(points) - 1):
        k = 1 - i / max(1, len(points) - 1) * 0.55
        w = max(1, int(round(width * k)))
        dd.line([points[i], points[i + 1]], fill=int(255 * strength), width=w)
        # One lip of the crack catches the light; it runs along only part of the length.
        if rnd.random() < 0.72:
            o = w * 0.5 + 1.2
            a, b = points[i], points[i + 1]
            dl.line([(a[0] + o, a[1] - o), (b[0] + o, b[1] - o)], fill=int(rnd.uniform(70, 230) * k), width=max(1, w // 2))


def walk(start, angle, length, step=26, wander=0.055):
    pts, a, done = [start], angle, 0
    while done < length:
        a += rnd.gauss(0, wander)
        if rnd.random() < 0.07:
            a += rnd.choice((-1, 1)) * rnd.uniform(0.12, 0.3)
        x, y = pts[-1]
        s = step * rnd.uniform(0.6, 1.4)
        pts.append((x + math.cos(a) * s, y + math.sin(a) * s))
        done += s
    return pts


rays = []
count = 13
for i in range(count):
    ang = i / count * math.tau + rnd.uniform(-0.16, 0.16)
    long = rnd.random() < 0.55
    length = rnd.uniform(900, 2100) if long else rnd.uniform(180, 560)
    pts = walk(impact, ang, length)
    rays.append(pts)
    stroke(pts, 5 if long else 3, 0.95)
    if long and rnd.random() < 0.8:                       # a branch
        at = rnd.randint(len(pts) // 5, len(pts) // 2)
        stroke(walk(pts[at], ang + rnd.choice((-1, 1)) * rnd.uniform(0.35, 0.7), rnd.uniform(300, 900)), 3, 0.85)


def at_radius(pts, r):
    for p in pts:
        if math.dist(p, impact) >= r:
            return p
    return None


for r, chance in ((46, 0.95), (95, 0.8), (170, 0.55), (290, 0.35), (470, 0.2)):   # the web between the rays
    for i in range(count):
        if rnd.random() > chance:
            continue
        a, b = at_radius(rays[i], r * rnd.uniform(0.9, 1.1)), at_radius(rays[(i + 1) % count], r * rnd.uniform(0.9, 1.1))
        if a and b:
            mid = ((a[0] + b[0]) / 2 + rnd.uniform(-9, 9), (a[1] + b[1]) / 2 + rnd.uniform(-9, 9))
            stroke([a, mid, b], 3, 0.9)

# Two splinters fell out next to the impact: bare black backing.
for i in (2, 3):
    a, b = at_radius(rays[i], 95), at_radius(rays[i + 1], 95)
    if a and b:
        dd.polygon([impact, a, b], fill=250)

dark = np.asarray(dark.resize((W, H), Image.LANCZOS), float) / 255
light = np.asarray(light.resize((W, H), Image.LANCZOS), float) / 255


def noise(cells):
    n = Image.fromarray((np.random.rand(cells * H // W + 1, cells) * 255).astype("uint8"))
    return np.asarray(n.resize((W, H), Image.BICUBIC), float) / 255


clouds = noise(9) * 0.5 + noise(24) * 0.3 + noise(70) * 0.2
v, u = np.mgrid[0:H, 0:W]
edge = np.minimum(np.minimum(u, W - 1 - u), np.minimum(v, H - 1 - v)) / W
rot = np.clip(1 - edge / 0.17, 0, 1) ** 1.5
foxing = np.clip((clouds - 0.60) * 7, 0, 1) * np.clip(1.15 - edge * 2.2, 0.12, 1)       # silver eaten away in spots
tarnish = np.clip(rot * (0.35 + clouds) + foxing * 0.65, 0, 0.93)
haze = 0.05 + 0.05 * clouds                                                               # years of dust

alpha = 1 - (1 - tarnish) * (1 - haze) * (1 - dark * 0.92) * (1 - light * 0.75)
rgb = np.empty((H, W, 3))
rgb[:] = (0.075, 0.066, 0.055)
rgb = rgb * (1 - 0.0) + (haze / np.maximum(alpha, 1e-3))[..., None] * 0.22
rgb = rgb * (1 - dark[..., None] * 0.8)
rgb = rgb * (1 - light[..., None]) + light[..., None] * np.array((0.78, 0.82, 0.84))
img = np.dstack([np.clip(rgb, 0, 1), np.clip(alpha, 0, 1)])
Image.fromarray((img * 255).astype("uint8"), "RGBA").save(out)
print(os.path.normpath(out))
