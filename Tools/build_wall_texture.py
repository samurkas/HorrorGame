"""
Builds the plaster of the house from two CC0 Poly Haven scans.

The worn scan repeats every 2 m, and its dark patches then read as a pattern on every wall. Here the plain scan is the
base of a 4 m tile that is the same in every picture. Picture 0 has no damage at all; pictures 1 to 5 have one to three
patches cut out of the worn scan, each at its own place. WallDamageBuilder gives every piece of wall the picture whose
patches do not run into the end of that piece. A separate fine layer (the detail map) keeps the wall sharp close up.

Usage (from the project root):  python Tools/build_wall_texture.py
Writes Assets/_Project/Textures/Wall/Kardere_Wall[_1.._5]_{diff,nor}.jpg, _mask.png, Kardere_Wall_fine.png
and Kardere_Wall_patches.txt (picture, left, bottom, right, top of every patch in metres)
"""
import os
import sys

import numpy as np
from PIL import Image

SIZE = 2048                       # pixels for the whole tile
METRES = 4.0
PH = "Assets/ThirdParty/PolyHaven/"
OUT = "Assets/_Project/Textures/Wall/"

# Patches of the worn scan as x0, y0, x1, y1 in a 600 px preview of it (its vertical timber at 385-445 is left out).
PATCH = {
    "A": (140, -8, 332, 116), "B": (96, 106, 222, 264), "C": (320, 78, 370, 170), "D": (222, 188, 352, 324),
    "E": (76, 266, 214, 340), "F": (280, 328, 320, 402), "G": (120, 400, 242, 484), "H": (254, 432, 384, 650),
    "I": (464, 342, 640, 552),
}

# For each picture: patch, centre x and height above the floor in metres, size (1 = as scanned), mirrored in x, in y.
# Damp climbs from the floor, so most of the damage sits low; the wall is 2.6 m high.
VARIANTS = [
    [],
    [("H", 1.10, 0.66, 1.45, False, False), ("C", 2.95, 2.18, 1.05, False, False)],
    [("I", 2.55, 0.52, 1.35, True, False)],
    [("A", 1.75, 0.34, 1.55, False, True), ("F", 3.45, 1.55, 1.10, False, True)],
    [("D", 2.15, 1.92, 1.15, True, False), ("G", 0.95, 0.40, 1.25, True, False)],
    [("E", 3.05, 0.30, 1.30, True, True), ("B", 1.30, 0.62, 1.10, False, True)],
]


def load(path, size=None, mode="RGB"):
    im = Image.open(path).convert(mode)
    if size:
        im = im.resize((size, size), Image.LANCZOS)
    return np.asarray(im, dtype=np.float32) / 255.0


def blur(a, sigma):
    """Gaussian blur that wraps round the edges, so the result still tiles."""
    fy = np.fft.fftfreq(a.shape[0])[:, None]
    fx = np.fft.rfftfreq(a.shape[1])[None, :]
    k = np.exp(-2.0 * (np.pi * sigma) ** 2 * (fx * fx + fy * fy))
    return np.fft.irfft2(np.fft.rfft2(a) * k, s=a.shape).astype(np.float32)


def blur_flat(a, sigma):
    """Gaussian blur of a cut-out: what lies outside counts as empty."""
    pad = int(3 * sigma) + 1
    return blur(np.pad(a, pad), sigma)[pad:-pad, pad:-pad]


def clouds(rng, falloff, stretch=1.0):
    """Tileable noise, mean 0 and deviation 1; stretch > 1 draws it out downwards like damp running down a wall."""
    fy = np.fft.fftfreq(SIZE)[:, None] * stretch
    fx = np.fft.rfftfreq(SIZE)[None, :]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1.0
    spectrum = np.fft.rfft2(rng.standard_normal((SIZE, SIZE))) / f ** falloff
    spectrum[0, 0] = 0.0
    n = np.fft.irfft2(spectrum, s=(SIZE, SIZE))
    return (n / n.std()).astype(np.float32)


def smoothstep(a, lo, hi):
    t = np.clip((a - lo) / (hi - lo), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def patch_mask(worn):
    """1 where the scan has lost its plaster: darker or browner than the plaster round it."""
    lum = worn.mean(axis=2)
    brown = worn[..., 0] - worn[..., 2]
    plaster = np.percentile(lum, 72)
    raw = ((lum < plaster * 0.80) | (brown > 0.135)).astype(np.float32)
    solid = (blur(raw, 7.0) > 0.42).astype(np.float32)      # drops specks and thin scratches, fills pinholes
    return smoothstep(blur(solid, 5.0), 0.12, 0.62)


def without_cut_pieces(mask):
    """Clears the small pieces that run into the border of the cut-out: a neighbour's corner would end in a straight line."""
    small = mask[::4, ::4] > 0.05
    border = np.zeros_like(small)
    border[[0, -1], :] = border[:, [0, -1]] = True
    clear = np.zeros_like(small)
    todo = small & border
    while todo.any():
        piece = np.zeros_like(small)
        piece[tuple(np.argwhere(todo)[0])] = True
        while True:
            grown = piece.copy()
            grown[1:] |= piece[:-1]
            grown[:-1] |= piece[1:]
            grown[:, 1:] |= piece[:, :-1]
            grown[:, :-1] |= piece[:, 1:]
            grown &= small
            if (grown == piece).all():
                break
            piece = grown
        if piece.sum() < 0.35 * small.sum():
            clear |= piece
        todo &= ~piece
    big = np.asarray(Image.fromarray(clear).resize(mask.shape[::-1], Image.NEAREST))
    return np.where(big, 0.0, mask).astype(np.float32)


def main():
    if not os.path.isdir(PH + "worn_plaster_wall"):
        sys.exit("run this from the project root")
    os.makedirs(OUT, exist_ok=True)
    rng = np.random.default_rng(1985)

    worn = load(PH + "worn_plaster_wall/worn_plaster_wall_diff_2k.jpg")
    worn_n = load(PH + "worn_plaster_wall/worn_plaster_wall_nor_2k.jpg") * 2.0 - 1.0
    worn_r = load(PH + "worn_plaster_wall/worn_plaster_wall_rough_2k.jpg", mode="L")
    mask = patch_mask(worn)
    intact = np.median(worn[(mask < 0.02) & (worn.mean(axis=2) > 0.38)], axis=0)

    # ---- plain plaster, its own large stains taken out, so nothing in it can repeat visibly
    half = SIZE // 2
    plain = load(PH + "plaster_grey_04/plaster_grey_04_diff_2k.jpg", half)
    for c in range(3):
        plain[..., c] /= blur(plain[..., c], 60.0)
    plain_n = load(PH + "plaster_grey_04/plaster_grey_04_nor_2k.jpg", half) * 2.0 - 1.0
    plain_r = load(PH + "plaster_grey_04/plaster_grey_04_rough_2k.jpg", half, "L")
    diff = np.tile(plain, (2, 2, 1)) * intact
    nor = np.tile(plain_n, (2, 2, 1))
    rough = np.tile(plain_r, (2, 2))

    # ---- ageing at the scale of the whole tile
    broad, damp, soot = clouds(rng, 1.9), clouds(rng, 1.7, 4.5), clouds(rng, 1.4)
    diff *= (1.0 + 0.085 * broad)[..., None]
    wet = smoothstep(damp, 0.7, 2.2)[..., None]
    diff *= 1.0 - wet * np.array([0.24, 0.26, 0.30], dtype=np.float32)
    diff *= (1.0 - 0.10 * smoothstep(soot, 0.6, 2.4))[..., None]
    rough = np.clip(rough - 0.10 * wet[..., 0], 0.0, 1.0)

    boxes = []
    for number, placed in enumerate(VARIANTS):
        picture(number, placed, diff.copy(), nor.copy(), rough.copy(), (worn, worn_n, worn_r, mask), intact, boxes)
    with open(OUT + "Kardere_Wall_patches.txt", "w", newline="\n") as f:
        f.write("\n".join(boxes) + "\n")

    # ---- fine layer: only the grain, as a linear multiplier round 0.5 (the shader doubles it)
    grain = load(PH + "plaster_grey_04/plaster_grey_04_diff_2k.jpg", 1024, "L")
    grain = grain / blur(grain, 10.0)
    save(0.5 + (grain - grain.mean()) * 0.95, "Kardere_Wall_fine.png", optimize=True)


def save(a, name, **kw):
    Image.fromarray(np.round(np.clip(a, 0.0, 1.0) * 255.0).astype(np.uint8)).save(OUT + name, **kw)


def picture(number, placed, diff, nor, rough, scan, intact, boxes):
    lost = np.zeros((SIZE, SIZE), dtype=np.float32)
    per_metre = SIZE / METRES
    for name, cx, up, scale, flip_x, flip_y in placed:
        x0, y0, x1, y1 = [round(v * 2048 / 600) for v in PATCH[name]]
        rows, cols = np.arange(y0, y1) % 2048, np.arange(x0, x1) % 2048
        cut = [a[np.ix_(rows, cols)] for a in scan]
        h, w = cut[3].shape
        edge = np.minimum.outer(np.minimum(np.arange(h), np.arange(h)[::-1]), np.full(w, 1e9))
        edge = np.minimum(edge, np.minimum(np.arange(w), np.arange(w)[::-1])[None, :])
        cut[3] = without_cut_pieces(cut[3]) * np.clip(edge / 14.0, 0.0, 1.0)
        nw, nh = round(w * scale * per_metre / 1024), round(h * scale * per_metre / 1024)

        def fit(a):
            if a.ndim == 3:
                return np.dstack([fit(a[..., i]) for i in range(a.shape[2])])
            r = np.asarray(Image.fromarray(a.astype(np.float32), "F").resize((nw, nh), Image.LANCZOS))
            r = r[:, ::-1] if flip_x else r
            return r[::-1] if flip_y else r

        c, n, r, m = [fit(a) for a in cut]
        n = n * np.array([-1.0 if flip_x else 1.0, -1.0 if flip_y else 1.0, 1.0], dtype=np.float32)
        m = np.clip(blur_flat(m, 2.2), 0.0, 1.0)
        # Old lime that has been washed over: the bare places keep some of the colour of the wall.
        c = c * 0.72 + (c.mean(axis=2, keepdims=True) * intact / intact.mean()) * 0.18 + intact * 0.10
        rows = (np.arange(nh) + round((METRES - up) * per_metre) - nh // 2) % SIZE
        cols = (np.arange(nw) + round(cx * per_metre) - nw // 2) % SIZE
        at = np.ix_(rows, cols)
        diff[at] = diff[at] * (1.0 - m[..., None]) + np.clip(c, 0.0, 1.0) * m[..., None]
        nor[at] = nor[at] * (1.0 - m[..., None]) + n * m[..., None]
        rough[at] = rough[at] * (1.0 - m) + r * m
        lost[at] = np.maximum(lost[at], m)
        seen = np.argwhere(m > 0.05)
        left, right = cx - nw / 2 / per_metre + np.array([seen[:, 1].min(), seen[:, 1].max()]) / per_metre
        top, bottom = up + nh / 2 / per_metre - np.array([seen[:, 0].min(), seen[:, 0].max()]) / per_metre
        boxes.append("%d %.3f %.3f %.3f %.3f" % (number, left, bottom, right, top))

    # ---- the plaster has a thickness: a small step down into every patch, and dirt caught under its edge
    height = -blur(lost, 1.6)
    nor[..., 0] -= (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 1.9
    nor[..., 1] += (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 1.9        # rows run down, green points up
    nor[..., 2] = np.maximum(nor[..., 2], 0.05)
    nor /= np.linalg.norm(nor, axis=2, keepdims=True)
    rim = np.clip(blur(lost, 9.0) - lost, 0.0, 1.0)
    diff *= (1.0 - 0.16 * rim)[..., None]

    stem = "Kardere_Wall_" + ("%d_" % number if number else "")
    save(diff, stem + "diff.jpg", quality=92, subsampling=0)
    save(nor * 0.5 + 0.5, stem + "nor.jpg", quality=92, subsampling=0)
    packed = np.zeros((SIZE // 2, SIZE // 2, 4), dtype=np.float32)
    packed[..., 3] = 1.0 - rough.reshape(SIZE // 2, 2, SIZE // 2, 2).mean(axis=(1, 3))
    packed[..., 1] = 1.0
    save(packed, stem + "mask.png", optimize=True)

    linear = np.where(diff <= 0.04045, diff / 12.92, ((np.clip(diff, 0, 1) + 0.055) / 1.055) ** 2.4)
    print("picture %d: plaster %s, lost %.1f%%, mean linear albedo %.3f" % (number, np.round(intact, 2), lost.mean() * 100, linear.mean()))


if __name__ == "__main__":
    main()
