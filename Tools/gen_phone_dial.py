"""The corridor telephone's dial: the number plate under the finger wheel, and the wheel itself with its ten holes (alpha).

Run: python Tools/gen_phone_dial.py
"""
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

S = 1024            # drawn large, saved at half
OUT = "Assets/_Project/Textures/Papers/"
FONTS = "Assets/ThirdParty/GoogleFonts/"
HOLES = [(str((k + 1) % 10), math.radians(45 + 28 * k)) for k in range(10)]   # 1 at the upper right, 0 at the bottom
HOLE_AT, HOLE_R, HUB_R = 0.355 * S, 0.077 * S, 0.185 * S


def spot(angle, r):
    return S / 2 + math.cos(angle) * r, S / 2 - math.sin(angle) * r


def noise(seed, cell, amount):
    rng = np.random.default_rng(seed)
    small = Image.fromarray((rng.random((S // cell + 2, S // cell + 2)) * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC)
    return (np.asarray(small, np.float32) / 255 - 0.5) * amount


def plate():
    im = Image.new("RGB", (S, S), (206, 196, 170))
    d = ImageDraw.Draw(im)
    digits = ImageFont.truetype(FONTS + "OldStandardTT/OldStandard-Bold.ttf", int(HOLE_R * 1.45))
    for text, a in HOLES:
        x, y = spot(a, HOLE_AT)
        d.text((x, y), text, font=digits, fill=(24, 22, 24), anchor="mm")
    d.ellipse([S / 2 - HUB_R, S / 2 - HUB_R, S / 2 + HUB_R, S / 2 + HUB_R], fill=(222, 212, 184), outline=(70, 60, 50), width=5)
    hand = FONTS + "MarckScript/MarckScript-Regular.ttf"
    d.text((S / 2, S / 2 - 34), "Kardere", font=ImageFont.truetype(hand, 84), fill=(26, 28, 58), anchor="mm")
    d.text((S / 2, S / 2 + 62), "6", font=ImageFont.truetype(hand, 104), fill=(26, 28, 58), anchor="mm")
    a = np.asarray(im, np.float32) / 255
    # forty years of fingers: greasy brown round every number
    grime = Image.new("L", (S, S), 0)
    g = ImageDraw.Draw(grime)
    for _, angle in HOLES:
        x, y = spot(angle, HOLE_AT)
        g.ellipse([x - HOLE_R, y - HOLE_R, x + HOLE_R, y + HOLE_R], outline=255, width=30)
    grime = np.asarray(grime.filter(ImageFilter.GaussianBlur(20)), np.float32)[..., None] / 255
    a *= 1 - grime * np.array([0.42, 0.50, 0.62], np.float32)
    a *= 1 + (noise(3, 90, 0.20) + noise(4, 12, 0.08))[..., None]
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    round_ = np.clip(0.485 * S - np.hypot(xx - S / 2, yy - S / 2), 0, 1)
    return Image.fromarray((np.dstack([a.clip(0, 1), round_]) * 255).astype(np.uint8), "RGBA").resize((S // 2, S // 2), Image.LANCZOS)


def wheel():
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    r = np.hypot(xx - S / 2, yy - S / 2)
    outside = r - 0.488 * S                       # distance beyond the solid part, negative inside it
    outside = np.maximum(outside, HUB_R * 0.93 - r)
    for _, a in HOLES:
        x, y = spot(a, HOLE_AT)
        outside = np.maximum(outside, HOLE_R - np.hypot(xx - x, yy - y))
    alpha = np.clip(0.5 - outside / 2.5, 0, 1)
    # a rounded lip: lit from the upper left
    gy, gx = np.gradient(outside)
    lip = np.exp(-((outside + 9) / 7) ** 2)
    light = (-gx * 0.6 - gy * 0.8) * lip
    base = np.array([0.050, 0.047, 0.050], np.float32)
    rgb = base[None, None] * (1 + noise(7, 6, 0.5)[..., None]) + np.clip(light, 0, 1)[..., None] * 0.34
    worn = np.clip(1 - np.abs(r - HOLE_AT) / (0.10 * S), 0, 1) * (0.5 + noise(8, 40, 1.0))
    rgb += worn[..., None] * 0.030
    out = np.dstack([rgb, alpha])
    return Image.fromarray((out.clip(0, 1) * 255).astype(np.uint8), "RGBA").resize((S // 2, S // 2), Image.LANCZOS)


plate().save(OUT + "Phone_Plate.png", optimize=True)
wheel().save(OUT + "Phone_Wheel.png", optimize=True)
print("Phone_Plate, Phone_Wheel")
