"""
Paints the damage decals of the house: claw gouges beside the front door, a wet bare footprint and a smeared
handprint. Original work, procedural only. Shapes are distance fields (tapered capsules) whose edges are bent by
noise; the normal map of the claws comes from a height field of the same shapes.

Usage (from the project root):  python Tools/gen_decals.py
Writes Claws_diff, Claws_nor, Claws_nor_mirror, Footprint_diff and Handprint_diff (.png)
into Assets/_Project/Textures/Decals/. Placed by GoreDecorBuilder.
"""
import os

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "Assets", "_Project", "Textures", "Decals")

# ---------------------------------------------------------------- claws (1024 x 1536, 1 px is about 0.65 mm)
CLAW_SEED = 1985
# entry x, entry y, length, widest width, lean (sideways per px down), bend (sideways px at the tail), skips (from, to)
CLAWS = [
    (235, 235, 930, 24, -0.055, -38, [(0.66, 0.72)]),
    (420, 105, 1240, 34, -0.010, -58, []),
    (615, 150, 1110, 30, 0.035, -66, [(0.44, 0.51), (0.74, 0.77)]),
    (800, 300, 760, 18, 0.105, -40, [(0.53, 0.58)]),
]
CLAW_RAGGED = 1.0          # how torn the edges are
CLAW_DEPTH = 0.80          # groove depth as a share of its half width (normal map only)
CLAW_LIP = 3.5             # height of the raised lip in px (normal map only)
CLAW_RIM = 7.0             # width of the fresh plaster rim on the right-hand side, px
CLAW_CHIPS = 24            # flakes broken out per gouge
CLAW_FIBRES = 9            # straw fibres per gouge
CLAW_HALO = 0.14           # alpha of the dirt round the wounds
CLAW_DUST = 0.17           # alpha of the dust smeared below the ends
CLAW_CORE = (58, 46, 36)   # clay and straw inside the wall
CLAW_PLASTER = (176, 168, 150)
CLAW_STRAW = (158, 136, 92)
CLAW_DIRT = (92, 80, 64)

# ---------------------------------------------------------------- footprint (512 x 1024), a left foot, toes up
FOOT_SEED = 40
FOOT_LENGTH = 0.62         # share of the sheet height (the quad in game is 0.6 m long)
FOOT_ALPHA = 0.75          # never more opaque than this
FOOT_SOFT = 9.0            # softness of the edge, px
FOOT_WET = (23, 22, 23)
FOOT_THIN = (42, 37, 33)
# from (u, v), to (u, v), radius at each end, pressure. v: 0 heel to 1 toe tip; u: + towards the big toe. Unit = length.
FOOT_PARTS = [
    ((-0.005, 0.110), (0.005, 0.175), 0.108, 0.098, 1.00),    # heel
    ((-0.045, 0.210), (-0.105, 0.560), 0.056, 0.072, 0.36),   # outer edge; the arch beside it stays dry
    ((-0.105, 0.625), (0.068, 0.675), 0.090, 0.108, 0.98),    # ball
    ((0.112, 0.862), (0.124, 0.936), 0.052, 0.060, 0.95),     # toes, a little too long
    ((0.024, 0.862), (0.030, 0.968), 0.026, 0.032, 0.82),
    ((-0.050, 0.848), (-0.062, 0.940), 0.024, 0.029, 0.76),
    ((-0.116, 0.815), (-0.136, 0.895), 0.022, 0.027, 0.68),
    ((-0.170, 0.772), (-0.196, 0.832), 0.021, 0.026, 0.60),
]

# ---------------------------------------------------------------- handprint (1024 x 1024), a right hand, thumb left
HAND_SEED = 51
HAND_LENGTH = 750          # wrist to middle fingertip, px
HAND_TOP = 52              # middle fingertip, px from the top
HAND_SHIFT_X = 40          # the thumb sticks out to the left
HAND_SOFT = 4.5
HAND_ALPHA = 0.92
HAND_DRAG = 150            # how far the hand slid down, px (the quad is 0.25 m: 150 px is about 4 cm)
HAND_DRAG_SIDE = 16
HAND_SMEAR = 0.60          # strength of the smear compared with the print
HAND_RIDGE = 11.0          # spacing of the skin ridges, px
HAND_RIDGE_DEPTH = 0.26
HAND_BLOOD = (52, 22, 16)
HAND_SOOT = (27, 19, 16)


# ---------------------------------------------------------------- helpers

def grain(rng, h, w, sx, sy=None):
    """Tileable smooth noise, mean 0 and deviation 1; sx and sy are the feature sizes in pixels."""
    sy = sx if sy is None else sy
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.rfftfreq(w)[None, :]
    k = np.exp(-2.0 * np.pi ** 2 * ((fx * sx) ** 2 + (fy * sy) ** 2))
    k[0, 0] = 0.0
    n = np.fft.irfft2(np.fft.rfft2(rng.standard_normal((h, w))) * k, s=(h, w))
    return (n / n.std()).astype(np.float32)


def blur(a, sigma):
    fy = np.fft.fftfreq(a.shape[0])[:, None]
    fx = np.fft.rfftfreq(a.shape[1])[None, :]
    k = np.exp(-2.0 * (np.pi * sigma) ** 2 * (fx * fx + fy * fy))
    return np.fft.irfft2(np.fft.rfft2(a) * k, s=a.shape).astype(np.float32)


def smoothstep(a, lo, hi):
    """0 at lo, 1 at hi (hi may be below lo)."""
    t = np.clip((a - lo) / (hi - lo), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def window(shape, a, b, reach):
    """The part of the sheet round the segment a-b."""
    h, w = shape
    x0, x1 = max(0, int(min(a[0], b[0]) - reach)), min(w, int(max(a[0], b[0]) + reach) + 1)
    y0, y1 = max(0, int(min(a[1], b[1]) - reach)), min(h, int(max(a[1], b[1]) + reach) + 1)
    return slice(y0, y1), slice(x0, x1)


def capsule(x, y, a, b, ra, rb):
    """Tapered capsule: signed distance to its edge, position along it (0..1), distance to its axis."""
    dx, dy = b[0] - a[0], b[1] - a[1]
    t = np.clip(((x - a[0]) * dx + (y - a[1]) * dy) / max(dx * dx + dy * dy, 1e-6), 0.0, 1.0)
    d = np.hypot(x - a[0] - t * dx, y - a[1] - t * dy)
    return d - (ra + (rb - ra) * t), t, d


def colour(c):
    return np.array(c, dtype=np.float32)


def over(rgb, alpha, col, mask):
    """Lays a colour (one value or a whole sheet) with the given coverage over a straight-alpha picture."""
    out = mask + alpha * (1.0 - mask)
    mixed = (col * mask[..., None] + rgb * (alpha * (1.0 - mask))[..., None]) / np.maximum(out, 1e-5)[..., None]
    return np.where(out[..., None] > 1e-5, mixed, rgb).astype(np.float32), out.astype(np.float32)


def to8(a):
    return np.floor(np.clip(a, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8)


def save_rgba(rgb, alpha, name):
    Image.fromarray(np.dstack([to8(rgb / 255.0), to8(alpha)])).save(os.path.join(OUT, name))
    print("%-22s mean alpha %.4f" % (name, float(alpha.mean())))


def save_normal(n, name):
    Image.fromarray(to8(n * 0.5 + 0.5)).save(os.path.join(OUT, name))
    print("%-22s mean alpha 1.0000 (RGB normal map)" % name)


# ---------------------------------------------------------------- claws

def claws():
    rng = np.random.default_rng(CLAW_SEED)
    w, h = 1024, 1536
    shape = (h, w)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    x = xx + CLAW_RAGGED * (3.0 * grain(rng, h, w, 8) + 1.3 * grain(rng, h, w, 2.2))
    y = yy + CLAW_RAGGED * (2.2 * grain(rng, h, w, 8) + 1.0 * grain(rng, h, w, 2.2))

    sdf = np.full(shape, 1e4, np.float32)       # signed distance to the nearest gouge
    across = np.ones(shape, np.float32)         # 0 on the axis of the gouge, 1 at its edge
    lateral = np.zeros(shape, np.float32)       # signed distance from the axis, + to the right
    along = np.zeros(shape, np.float32)         # distance run along the gouge
    radius = np.zeros(shape, np.float32)
    entry = np.ones(shape, np.float32)          # deeper where the claw went in

    lines = []
    for index, (x0, y0, length, width, lean, bend, skips) in enumerate(CLAWS):
        n = int(length / 9)
        t = np.linspace(0.0, 1.0, n + 1)
        phase = rng.uniform(0.0, 6.28)
        cx = x0 + lean * length * t + bend * t ** 2 + 3.0 * np.sin(t * 11.0 + phase) * t
        cy = y0 + length * t
        profile = smoothstep(t, 0.0, 0.035) ** 0.7 * (1.0 - t) ** 0.65 * (1.0 + 0.35 * np.exp(-((t - 0.09) / 0.08) ** 2))
        profile /= profile.max()
        profile *= 1.0 + 0.11 * np.sin(t * 27.0 + phase * 2.0) * smoothstep(t, 0.15, 0.35)
        for a, b in skips:                      # the claw jumped: the groove closes and opens again
            profile *= smoothstep(np.maximum(a - t, t - b), 0.0, 0.035)
        r = 0.5 * width * profile
        arc = np.concatenate([[0.0], np.cumsum(np.hypot(np.diff(cx), np.diff(cy)))])
        lines.append((cx, cy, r, t))

        for i in range(n):
            if max(r[i], r[i + 1]) < 0.7:
                continue
            a = (float(cx[i]), float(cy[i]))
            b = (float(cx[i + 1]), float(cy[i + 1]))
            ra, rb = float(r[i]), float(r[i + 1])
            win = window(shape, a, b, max(ra, rb) + 40.0)
            sd, s, d = capsule(x[win], y[win], a, b, ra, rb)
            better = sd < sdf[win]
            cross = (x[win] - a[0]) * (b[1] - a[1]) - (y[win] - a[1]) * (b[0] - a[0])
            here = ra + (rb - ra) * s
            tt = float(t[i]) + s * float(t[i + 1] - t[i])
            values = (
                (sdf, sd),
                (across, np.clip(d / np.maximum(here, 0.5), 0.0, 1.0)),
                (lateral, d * np.sign(cross)),
                (along, float(arc[i]) + s * float(arc[i + 1] - arc[i]) + index * 397.0),
                (radius, here),
                (entry, 1.0 + 0.6 * np.exp(-((tt - 0.07) / 0.10) ** 2)),
            )
            for target, value in values:
                view = target[win]
                view[better] = value[better]

    groove = smoothstep(sdf, 0.9, -0.9)
    side = smoothstep(lateral, -1.5, 1.5)
    open_ = smoothstep(radius, 1.0, 5.0)        # no rim or lip round the hair-thin ends

    # ---- flakes: small angular pieces broken out along the edges, most of them near the entry
    chip_sheet = Image.new("L", (w, h), 0)
    draw = ImageDraw.Draw(chip_sheet)
    for cx, cy, r, t in lines:
        for k in range(CLAW_CHIPS):
            at = float(rng.beta(1.1, 2.4))
            i = int(at * (len(t) - 1))
            if r[i] < 2.0:
                continue
            hand = 1.0 if rng.random() < 0.6 else -1.0
            size = 2.5 + rng.uniform(1.5, 10.0) * (1.15 - at)
            if k < 3:                           # the plaster bursts where the claw struck
                i = int(rng.uniform(0.02, 0.10) * (len(t) - 1))
                size = rng.uniform(9.0, 17.0)
            px = float(cx[i]) + hand * (float(r[i]) + rng.uniform(-1.0, 2.5))
            py = float(cy[i]) + rng.uniform(-7.0, 7.0)
            corners = int(rng.integers(3, 7))
            points = []
            for c in range(corners):
                angle = (c + rng.uniform(-0.3, 0.3)) * 6.2832 / corners
                reach = size * rng.uniform(0.35, 1.15)
                points.append((px + float(np.cos(angle)) * reach * 0.75, py + float(np.sin(angle)) * reach * 1.35))
            draw.polygon(points, fill=255)
    chips = np.asarray(chip_sheet, np.float32) / 255.0
    ix = np.clip(np.rint(x).astype(np.int32), 0, w - 1)
    iy = np.clip(np.rint(y).astype(np.int32), 0, h - 1)
    chips = blur(chips[iy, ix], 0.6)            # sampled through the same warp: ragged, not ruled
    chips = np.clip(chips, 0.0, 1.0)
    flakes = np.clip(chips - groove, 0.0, 1.0)
    wound = np.maximum(groove, chips)

    # ---- the inside: fine scratches that follow each gouge
    streak = grain(rng, h, w, 1.3, 34)
    scratch = streak[along.astype(np.int32) % h, np.rint(lateral * 1.2 + 512.0).astype(np.int32) % w]
    mid = grain(rng, h, w, 5)
    fine = grain(rng, h, w, 1.2)
    deep = np.clip((1.0 - across) * 1.4, 0.0, 1.0)
    shade = (1.0 - 0.36 * deep) * (1.0 + 0.22 * scratch + 0.10 * mid + 0.07 * fine)
    core = colour(CLAW_CORE) * np.clip(shade, 0.35, 1.7)[..., None]

    fresh = np.clip(0.55 + 0.30 * grain(rng, h, w, 6), 0.0, 1.0)[..., None]
    broken = colour(CLAW_CORE) * 1.2 * (1.0 - fresh) + colour(CLAW_PLASTER) * 0.86 * fresh
    broken = broken * np.clip(1.0 + 0.08 * fine + 0.06 * mid, 0.7, 1.2)[..., None]

    rim_width = CLAW_RIM * np.clip(0.75 + 0.45 * grain(rng, h, w, 12), 0.0, 1.6)
    rim = smoothstep(sdf, rim_width + 0.8, rim_width - 0.8) * smoothstep(rim_width, 0.8, 2.5)
    rim = rim * side * open_ * (1.0 - groove)
    pale = colour(CLAW_PLASTER) * np.clip(1.0 + 0.07 * fine + 0.05 * mid, 0.8, 1.15)[..., None]

    # ---- a few straw fibres torn out of the clay
    straw_sheet = Image.new("L", (w, h), 0)
    draw = ImageDraw.Draw(straw_sheet)
    for cx, cy, r, t in lines:
        for _ in range(CLAW_FIBRES):
            i = int(rng.uniform(0.04, 0.72) * (len(t) - 1))
            if r[i] < 3.0:
                continue
            px = float(cx[i]) + rng.uniform(-0.8, 0.8) * float(r[i])
            py = float(cy[i]) + rng.uniform(-9.0, 9.0)
            angle = rng.uniform(-1.3, 1.3)
            half = rng.uniform(5.0, 15.0)
            dx, dy = float(np.sin(angle)) * half, float(np.cos(angle)) * half
            kink = rng.uniform(-2.5, 2.5)
            draw.line([(px - dx, py - dy), (px + kink, py), (px + dx, py + dy)], fill=int(rng.integers(150, 256)), width=2)
    straw = blur(np.asarray(straw_sheet, np.float32) / 255.0, 0.6)
    straw = np.clip(straw, 0.0, 1.0) * smoothstep(sdf, 4.0, 0.0)

    # ---- dirt: a soft halo, and the dust the hand carried on below the ends
    halo = np.clip(blur(wound, 18.0) * 2.2, 0.0, 1.0) * np.clip(0.75 + 0.30 * grain(rng, h, w, 14), 0.0, 1.0)
    halo *= CLAW_HALO
    smear = np.zeros(shape, np.float32)
    for cx, cy, r, t in lines:
        j = int(0.88 * (len(t) - 1))
        drop = rng.uniform(110.0, 170.0)
        slope = float((cx[-1] - cx[-6]) / (cy[-1] - cy[-6]))
        a = (float(cx[j]), float(cy[j]))
        b = (float(cx[-1]) + slope * drop, float(cy[-1]) + drop)
        win = window(shape, a, b, 54.0)
        sd, s, _ = capsule(x[win], y[win], a, b, 7.0, 24.0)
        view = smear[win]
        np.maximum(view, smoothstep(sd, 14.0, -10.0) * (1.0 - s) ** 0.8, out=view)
    smear *= CLAW_DUST * (0.35 + 0.65 * smoothstep(grain(rng, h, w, 2.0, 30), -0.8, 1.4))
    dirt = np.clip(np.maximum(halo, smear), 0.0, 0.175)

    rgb = np.zeros((h, w, 3), np.float32) + colour(CLAW_DIRT)
    alpha = dirt.astype(np.float32)
    rgb, alpha = over(rgb, alpha, pale, rim * 0.92)
    rgb, alpha = over(rgb, alpha, broken, flakes)
    rgb, alpha = over(rgb, alpha, core, groove)
    rgb, alpha = over(rgb, alpha, colour(CLAW_STRAW), straw)
    save_rgba(rgb, alpha, "Claws_diff.png")

    # ---- height in pixels: a sharp groove, shallow flakes, a raised lip mostly on the rim side
    height = -CLAW_DEPTH * radius * entry * np.clip(1.0 - across ** 1.4, 0.0, 1.0) * groove
    height -= 2.5 * flakes
    height += CLAW_LIP * np.exp(-((sdf - 4.0) / 3.2) ** 2) * (0.25 + 0.75 * side) * open_ * (1.0 - groove)
    height += groove * (0.9 * scratch + 0.45 * fine) + 1.3 * straw
    height = blur(height.astype(np.float32), 1.1)

    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5
    gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5   # rows run down, green points up (OpenGL)
    normal = np.dstack([-gx, gy, np.ones(shape, np.float32)])
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    save_normal(normal, "Claws_nor.png")
    # For the second mark the material mirrors the UVs, which moves the pixels but not the directions stored in
    # them: so this copy has only its left-right direction reversed and is deliberately not flipped as a picture.
    save_normal(normal * np.array([-1.0, 1.0, 1.0], np.float32), "Claws_nor_mirror.png")


# ---------------------------------------------------------------- footprint

def footprint():
    rng = np.random.default_rng(FOOT_SEED)
    w, h = 512, 1024
    shape = (h, w)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    x = xx + 4.0 * grain(rng, h, w, 14) + 1.6 * grain(rng, h, w, 3)
    y = yy + 4.0 * grain(rng, h, w, 14) + 1.6 * grain(rng, h, w, 3)
    length = FOOT_LENGTH * h

    def at(p):
        return w * 0.5 + p[0] * length, h * 0.5 + (0.5 - p[1]) * length

    press = np.zeros(shape, np.float32)
    for start, end, ra, rb, pressure in FOOT_PARTS:
        a, b = at(start), at(end)
        ra, rb = ra * length, rb * length
        win = window(shape, a, b, max(ra, rb) + 40.0)
        sd, _, _ = capsule(x[win], y[win], a, b, ra, rb)
        part = smoothstep(sd, FOOT_SOFT, -FOOT_SOFT) * (0.70 + 0.30 * smoothstep(-sd, 0.0, max(ra, rb) * 0.8))
        view = press[win]
        np.maximum(view, part * pressure, out=view)

    mottle = np.clip(0.88 + 0.16 * grain(rng, h, w, 20) + 0.07 * grain(rng, h, w, 6), 0.0, 1.15)
    holes = 1.0 - 0.45 * smoothstep(grain(rng, h, w, 4), 0.7, 1.9)     # the water gathers, it does not cover evenly
    solid = np.clip(press * 1.5, 0.0, 1.0)
    edge = np.clip(solid - blur(solid, 7.0), 0.0, 1.0)                 # a little more is left where it dries
    water = press * mottle * holes + 0.22 * edge
    creep = blur(solid, 16.0) * 0.20 * np.clip(0.85 + 0.30 * grain(rng, h, w, 18), 0.0, 1.2)
    water = np.maximum(water, creep)

    # drops of melt around heel and toes
    for _ in range(22):
        base = at((0.0, 0.10 if rng.random() < 0.45 else 0.88))
        px = base[0] + rng.normal(0.0, 0.13) * length
        py = base[1] + rng.normal(0.0, 0.08) * length
        px, py = float(np.clip(px, 30, w - 30)), float(np.clip(py, 30, h - 30))
        r = float(rng.uniform(1.8, 5.5))
        win = window(shape, (px, py), (px, py), r + 16.0)
        sd, _, _ = capsule(x[win], y[win], (px, py), (px, py), r, r)
        view = water[win]
        np.maximum(view, smoothstep(sd, 2.5, -2.0) * float(rng.uniform(0.35, 0.75)), out=view)

    water = np.clip(blur(water.astype(np.float32), 1.4), 0.0, 1.0)
    alpha = water * FOOT_ALPHA
    k = water[..., None]
    rgb = colour(FOOT_THIN) * (1.0 - k) + colour(FOOT_WET) * k
    rgb = rgb + (2.5 * grain(rng, h, w, 3))[..., None]
    save_rgba(rgb, alpha, "Footprint_diff.png")


# ---------------------------------------------------------------- handprint

def handprint():
    rng = np.random.default_rng(HAND_SEED)
    w, h = 1024, 1024
    shape = (h, w)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    x = xx + 3.5 * grain(rng, h, w, 16) + 1.7 * grain(rng, h, w, 3)
    y = yy + 3.5 * grain(rng, h, w, 16) + 1.7 * grain(rng, h, w, 3)
    length = float(HAND_LENGTH)

    def at(u, v):
        """u: sideways from the middle, - to the thumb. v: 0 wrist, 1 middle fingertip."""
        return w * 0.5 + HAND_SHIFT_X + u * length, HAND_TOP + (1.0 - v) * length

    press = np.zeros(shape, np.float32)

    def pad(a, b, ra, rb, pressure):
        ra, rb = ra * length, rb * length
        win = window(shape, a, b, max(ra, rb) + 30.0)
        sd, _, _ = capsule(x[win], y[win], a, b, ra, rb)
        part = smoothstep(sd, HAND_SOFT, -HAND_SOFT) * (0.72 + 0.28 * smoothstep(-sd, 0.0, max(ra, rb) * 0.7))
        view = press[win]
        np.maximum(view, part * pressure, out=view)

    # palm: two thick heels, the row under the fingers, and a hollow that barely touched
    pad(at(-0.130, 0.095), at(-0.170, 0.235), 0.082, 0.092, 0.96)
    pad(at(0.108, 0.085), at(0.148, 0.270), 0.078, 0.066, 0.84)
    pad(at(-0.098, 0.400), at(0.000, 0.418), 0.056, 0.058, 0.90)
    pad(at(0.030, 0.414), at(0.140, 0.368), 0.056, 0.050, 0.72)
    pad(at(-0.070, 0.062), at(0.070, 0.052), 0.052, 0.050, 0.50)
    pad(at(-0.005, 0.190), at(0.020, 0.300), 0.105, 0.095, 0.20)

    # fingers: base, tip, radius, then the pads along them as (from, to, pressure)
    joints = [(0.00, 0.29, 0.72), (0.36, 0.64, 0.56), (0.71, 1.02, 1.00)]
    fingers = [
        ((-0.105, 0.475), (-0.172, 0.930), 0.046, joints),
        ((-0.004, 0.490), (-0.010, 1.000), 0.047, joints),
        ((0.092, 0.470), (0.128, 0.945), 0.044, joints),
        ((0.172, 0.420), (0.262, 0.795), 0.037, joints),
        ((-0.200, 0.225), (-0.385, 0.505), 0.055, [(0.04, 0.52, 0.74), (0.59, 1.02, 0.96)]),
    ]
    for base, tip, r, parts in fingers:
        reach = float(np.hypot(tip[0] - base[0], tip[1] - base[1]))
        for t0, t1, pressure in parts:
            inset = r / reach
            s0, s1 = t0 + inset, t1 - inset
            if s1 < s0:
                s0 = s1 = 0.5 * (t0 + t1)
            a = at(base[0] + (tip[0] - base[0]) * s0, base[1] + (tip[1] - base[1]) * s0)
            b = at(base[0] + (tip[0] - base[0]) * s1, base[1] + (tip[1] - base[1]) * s1)
            pad(a, b, r * 0.94, r, pressure)

    press *= np.clip(0.86 + 0.19 * grain(rng, h, w, 36) + 0.08 * grain(rng, h, w, 9), 0.4, 1.15)

    # skin ridges, bent like the folds of a palm
    phase = (y + 0.0011 * (x - w * 0.5) ** 2 + 7.0 * grain(rng, h, w, 26)) * (2.0 * np.pi / HAND_RIDGE)
    printed = press * (1.0 - HAND_RIDGE_DEPTH * smoothstep(np.sin(phase), 0.0, 0.9))

    # the slide downwards: copies of the print, fainter and more broken into streaks the further they are
    best = np.zeros(shape, np.float32)
    far = np.zeros(shape, np.float32)
    steps = max(1, HAND_DRAG // 4)
    for k in range(1, steps + 1):
        f = k / steps
        moved = np.roll(press, (int(round(f * HAND_DRAG)), int(round(f * HAND_DRAG_SIDE))), axis=(0, 1))
        value = moved * (1.0 - f) ** 1.1
        better = value > best
        best[better] = value[better]
        far[better] = f
    streak = grain(rng, h, w, 2.2, 45)
    smear = best * smoothstep(streak, -1.5 + 2.7 * far, -0.5 + 2.7 * far) * HAND_SMEAR

    ink = np.maximum(printed, smear)
    ink *= 1.0 - 0.42 * smoothstep(grain(rng, h, w, 1.8), 0.9, 2.2)          # dry skin leaves pinholes
    ink *= np.clip(0.93 + 0.13 * grain(rng, h, w, 2.5, 30), 0.0, 1.1)
    ink = np.clip(ink, 0.0, 1.0)
    halo = blur(press, 15.0) * 0.12
    alpha = np.maximum(ink * HAND_ALPHA, halo).astype(np.float32)
    alpha = np.clip(blur(alpha, 0.7), 0.0, HAND_ALPHA)

    soot = np.clip(0.42 + 0.34 * grain(rng, h, w, 60) + 0.14 * grain(rng, h, w, 8), 0.0, 1.0)[..., None]
    rgb = colour(HAND_BLOOD) * (1.0 - soot) + colour(HAND_SOOT) * soot
    rgb = rgb * np.clip(1.12 - 0.22 * alpha + 0.05 * grain(rng, h, w, 2), 0.8, 1.2)[..., None]   # thin is browner
    save_rgba(rgb, alpha, "Handprint_diff.png")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    claws()
    footprint()
    handprint()
