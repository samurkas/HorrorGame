"""The Karakoncolos' fur: long matted locks for the shells of MonsterBuilder.FurMaterials.

Alpha is the height a lock reaches (each shell keeps what is higher than its cutoff), so locks grow thinner towards
their tips; the colour carries the light and dark side of every lock. Tiles in both directions.
Run: python Tools/gen_fur.py
"""
import numpy as np
from PIL import Image

SIZE = 1024
OUT = "Assets/_Project/Textures/Monster_FurStrands.png"


def main():
    rng = np.random.default_rng(1985)
    height = np.zeros((SIZE, SIZE), np.float32)
    shade = np.full((SIZE, SIZE), 0.35, np.float32)
    # A few slow currents, so that neighbouring locks lean the same way and part from one another here and there.
    ys = np.arange(SIZE, dtype=np.float32)
    lean = [(rng.uniform(4, 13), rng.integers(1, 4), rng.uniform(0, 6.28), rng.integers(1, 3)) for _ in range(4)]

    for _ in range(2100):
        length = int(rng.uniform(150, 620))
        x0, y0 = rng.uniform(0, SIZE), int(rng.uniform(0, SIZE))
        width = rng.uniform(2.6, 8.5)
        top = rng.uniform(0.35, 1.0) ** 0.8
        tone = rng.uniform(0.45, 1.0)
        t = np.linspace(0, 1, length, dtype=np.float32)
        y = (y0 + np.arange(length)) % SIZE
        centre = np.full(length, x0, np.float32)
        for amount, waves, phase, across in lean:
            centre += amount * np.sin(ys[y] / SIZE * 6.2832 * waves + phase + x0 / SIZE * 6.2832 * across)
        centre += np.cumsum(rng.normal(0, 0.10, length)).astype(np.float32) + rng.uniform(-26, 26) * t ** 2
        half = width * np.clip(np.minimum(t * 9, 1), 0, 1) * (1 - t ** 1.7) + 0.6
        reach = int(np.ceil(half.max())) + 1
        dx = np.arange(-reach, reach + 1)[None, :]
        base = np.floor(centre).astype(int)
        across = (dx - (centre - base)[:, None]) / half[:, None]
        h = top * (0.55 + 0.45 * np.sin(np.clip(t * 1.25, 0, 1) * 1.5708))[:, None] * (1 - across ** 2)
        rows, cols = np.broadcast_to(y[:, None], h.shape), (base[:, None] + dx) % SIZE
        higher = h > height[rows, cols]
        light = tone * (0.72 + 0.28 * -across.clip(-1, 1)) * (0.62 + 0.38 * t[:, None])
        height[rows[higher], cols[higher]] = h[higher]
        shade[rows[higher], cols[higher]] = light[higher]

    # The shells' cutoffs run from 0.30 to 0.86: spread the heights so that each shell keeps a fixed part of the skin.
    cutoffs = np.array([0.30, 0.44, 0.58, 0.72, 0.86])
    kept = np.array([0.93, 0.70, 0.44, 0.22, 0.075])
    marks = np.quantile(height, 1 - kept)
    alpha = np.interp(height, np.concatenate([[0], marks, [height.max()]]), np.concatenate([[0], cutoffs, [1]]))

    rgb = shade[..., None] * np.array([1.0, 0.94, 0.88], np.float32)
    image = np.dstack([rgb, alpha])
    Image.fromarray((image.clip(0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT, optimize=True)
    print(OUT, [round(float((alpha > c).mean()), 3) for c in cutoffs])


if __name__ == "__main__":
    main()
