"""
Ages the photograph of the two brothers, scratches out the tall one's face and tears the print into four pieces.

Source: Tools/sources/photograph_brothers.png (AI: ElevenLabs, model gpt-image-2.5-sunburst; see Docs/Credits.md).
Usage (from the project root):  python Tools/build_photograph.py
Writes to Assets/_Project/Textures/Papers/: Photograph.png (the whole print), Photograph_Framed.png (the one in the
corridor, cut so that the thing behind the well stays out of the picture) and Photo_Piece1..4.png, and prints the place
of every piece inside the print for the builder.
"""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SRC, OUT = "Tools/sources/photograph_brothers.png", "Assets/_Project/Textures/Papers/"
BORDER = 30
FACE = (886, 270)            # the tall brother's face in the source picture
rng = np.random.default_rng(1984)


def noise_line(n, size, amp):
    """A wandering line: a few octaves of smoothed random steps."""
    out = np.zeros(n)
    for octave in range(5):
        step = max(2, size >> octave)
        knots = rng.uniform(-1, 1, n // step + 3)
        x = np.arange(n) / step
        i = x.astype(int)
        t = x - i
        t = t * t * (3 - 2 * t)
        out += (knots[i] * (1 - t) + knots[i + 1] * t) * amp / (1.7 ** octave)
    return out


def scratched(im):
    """Nail scratches: the emulsion is gone, the paper shows, with a dark edge on one side."""
    layer = Image.new("L", (im.width * 2, im.height * 2), 0)
    d = ImageDraw.Draw(layer)
    for i in range(46):
        turn = rng.choice([0.55, 0.75, -0.6, 1.2]) + rng.normal(0, 0.16)
        length = rng.uniform(20, 44)
        cx, cy = FACE[0] + rng.normal(0, 7), FACE[1] + rng.normal(0, 8)
        dx, dy = np.cos(turn) * length / 2, np.sin(turn) * length / 2
        bend = rng.normal(0, 2.5)
        points = [((cx - dx) * 2, (cy - dy) * 2), ((cx + bend) * 2, (cy - bend) * 2), ((cx + dx) * 2, (cy + dy) * 2)]
        d.line(points, fill=int(rng.uniform(170, 255)), width=int(rng.integers(2, 5)))
    mask = np.asarray(layer.resize(im.size, Image.LANCZOS), dtype=np.float32) / 255
    a = np.asarray(im, dtype=np.float32) / 255
    edge = np.clip(np.roll(mask, (1, 1), (0, 1)) - mask, 0, 1)
    a = a * (1 - 0.6 * edge[..., None])
    return a * (1 - mask[..., None]) + np.array([0.90, 0.88, 0.83]) * mask[..., None]


def aged(a):
    """Silver print gone warm, faded blacks, a brown bloom from the corners."""
    lum = a.mean(axis=2)
    h, w = lum.shape
    y, x = np.mgrid[0:h, 0:w]
    corner = np.clip(np.hypot((x - w / 2) / (w / 2), (y - h / 2) / (h / 2)) - 0.75, 0, 1)
    lum = 0.075 + lum * 0.86
    tone = np.stack([lum ** 0.93, lum ** 1.0, lum ** 1.12], axis=2)
    return np.clip(tone * (1 - corner[..., None] * np.array([0.22, 0.32, 0.48])), 0, 1)


def bordered(a, border):
    h, w = a.shape[:2]
    paper = np.ones((h + 2 * border, w + 2 * border, 3)) * np.array([0.87, 0.835, 0.745])
    paper += rng.normal(0, 0.012, paper.shape[:2])[..., None]
    paper[border:-border, border:-border] = a
    return np.clip(paper, 0, 1)


def save(a, name, **kw):
    Image.fromarray(np.round(np.clip(a, 0, 1) * 255).astype(np.uint8)).save(OUT + name, **kw)


source = Image.open(SRC).convert("RGB")
picture = aged(scratched(source))
whole = bordered(picture, BORDER)
H, W = whole.shape[:2]
save(whole, "Photograph.png", optimize=True)
save(bordered(picture[117:720, 230:1085], 18), "Photograph_Framed.png", optimize=True)

# ---- the tears: one down the middle, one across that dips behind the tall man so that he stays whole on his piece
b = BORDER
across = np.interp(np.arange(W), [0, 330 + b, 650 + b, 720 + b, 930 + b, 962 + b, W], [262 + b, 272 + b, 262 + b, 207 + b, 200 + b, 334 + b, 342 + b])
across = across + noise_line(W, 90, 7)
down = np.interp(np.arange(H), [0, H * 0.35, H], [690 + b, 655 + b, 612 + b]) + noise_line(H, 80, 8)
yy, xx = np.mgrid[0:H, 0:W]
left, top = xx < down[:, None], yy < across[None, :]
grain = np.asarray(Image.fromarray((rng.random((H, W)) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.6)), dtype=np.float32) / 255 - 0.5

for index, mask in enumerate([left & top, ~left & ~top, left & ~top, ~left & top]):
    solid = Image.fromarray((mask * 255).astype(np.uint8))
    inner = np.asarray(solid.filter(ImageFilter.GaussianBlur(4.5)), dtype=np.float32) / 255
    alpha = np.asarray(solid.filter(ImageFilter.GaussianBlur(0.8)), dtype=np.float32) / 255
    # The print tears back from the edge and leaves the white core of the paper bare; not along the straight cut border.
    pad = np.pad(mask, 12, mode="edge")
    inner = np.asarray(Image.fromarray((pad * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4.5)), dtype=np.float32)[12:-12, 12:-12] / 255
    core = np.clip((0.80 + grain * 1.5 - inner) * 9, 0, 1) * mask
    rgb = whole * (1 - core[..., None]) + np.array([0.93, 0.91, 0.86]) * core[..., None]
    ys, xs = np.where(alpha > 0.02)
    x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
    x0, y0 = max(0, x0 - -(x1 - x0) % 4), max(0, y0 - -(y1 - y0) % 4)   # block compression wants multiples of four
    x1, y1 = x0 + -(-(x1 - x0) // 4) * 4, y0 + -(-(y1 - y0) // 4) * 4
    save(np.dstack([rgb, alpha])[y0:y1, x0:x1], "Photo_Piece%d.png" % (index + 1), optimize=True)
    print("piece %d rect %.4ff, %.4ff, %.4ff, %.4ff" % (index + 1, x0 / W, 1 - y1 / H, (x1 - x0) / W, (y1 - y0) / H))
print("print", W, H)
