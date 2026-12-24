"""Draws the iris of the Karakoncolos (own work): a pin-sharp pupil in a fibrous iris, bloodshot towards the rim.
Usage: python Tools/gen_monster_eye.py   ->  Assets/_Project/Textures/Monster_Eye.png"""
import os
import numpy as np
from PIL import Image

N, S = 256, 4
rng = np.random.default_rng(40)
y, x = np.mgrid[0:N * S, 0:N * S] / (N * S - 1) * 2 - 1
r, a = np.hypot(x, y), np.arctan2(y, x)


def angular(freqs):
    out = np.zeros_like(a)
    for f in freqs:
        out += np.sin(a * f + rng.uniform(0, 6.28) + r * rng.uniform(-3, 3)) / len(freqs) ** 0.5
    return out


iris_edge, pupil = 0.60, 0.13 + 0.012 * angular([3, 5, 8])
fibres = 0.5 + 0.30 * angular([31, 47, 63, 88, 121])
depth = np.clip((r - pupil) / (iris_edge - 0.13), 0, 1)
iris = (0.95 - 0.55 * depth) * (0.45 + 0.75 * np.clip(fibres, 0, 1))
iris *= 1 - np.clip((r - 0.50) / 0.10, 0, 1) * 0.85          # dark limbal ring
iris *= np.clip((r - pupil) / 0.035, 0, 1)                    # the pupil
veins = np.clip(angular([7, 11, 17, 23]) - 0.9, 0, 1) * np.clip((r - 0.6) * 3, 0, 1)
white = np.clip((r - iris_edge) / 0.05, 0, 1) * (0.10 + 0.22 * veins) * np.clip((1.0 - r) / 0.25, 0, 1)
v = np.clip(iris * (r < iris_edge + 0.01) + white, 0, 1)
rgb = np.dstack([v, v * (0.92 - 0.35 * depth), v * (0.85 - 0.45 * depth)])
glint = np.clip(1 - np.hypot(x + 0.22, y + 0.26) / 0.09, 0, 1)[..., None]
rgb = np.clip(rgb + glint * 0.9, 0, 1)
out = os.path.join(os.path.dirname(__file__), "..", "Assets", "_Project", "Textures", "Monster_Eye.png")
Image.fromarray((rgb * 255).astype("uint8")).resize((N, N), Image.LANCZOS).save(out)
print(os.path.normpath(out))
