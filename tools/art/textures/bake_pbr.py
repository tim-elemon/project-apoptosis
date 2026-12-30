"""Bakes tiling normal, roughness and glow maps from each colour map, plus the light-shaft texture.

Run from the repo root: python tools/art/textures/bake_pbr.py   (needs numpy and pillow)
"""
from multiprocessing import Pool
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).parents[3] / "assets/textures"
SIZE = 1024
# relief: normal-map steepness (kept low on purpose, strong relief read as pitted skin).
# wet: base roughness, lower is glossier. cells: capillary mesh density, 0 for no glow map.
MATERIALS = {
    "cardiac": dict(relief=2.1, wet=0.34, cells=7),
    "alveolar": dict(relief=3.6, wet=0.36, cells=9),
    "hepatic": dict(relief=1.5, wet=0.40, cells=8),
    "rib": dict(relief=2.2, wet=0.32, cells=0),
    "biolab": dict(relief=1.7, wet=0.38, cells=0),
}

fx = np.fft.fftfreq(SIZE)[None, :]
fy = np.fft.fftfreq(SIZE)[:, None]


def blur(a, sigma):
    """Gaussian blur that wraps, so the result still tiles."""
    kernel = np.exp(-2 * (np.pi * sigma) ** 2 * (fx**2 + fy**2))
    return np.real(np.fft.ifft2(np.fft.fft2(a) * kernel))


def unit(a, low=2, high=98):
    lo, hi = np.percentile(a, [low, high])
    return np.clip((a - lo) / (hi - lo), 0, 1)


def noise(rng, sigma):
    return unit(blur(rng.standard_normal((SIZE, SIZE)), sigma), 0, 100)


def capillaries(rng, cells):
    """Thin branching lines: borders between wrapped, warped Voronoi cells, broken up by noise."""
    y, x = np.mgrid[0:SIZE, 0:SIZE] / SIZE
    x = x + (noise(rng, 40) - 0.5) * 0.16
    y = y + (noise(rng, 40) - 0.5) * 0.16
    grid = np.arange(cells)
    points = [((i + rng.random()) / cells, (j + rng.random()) / cells) for i in grid for j in grid]
    near = np.full((SIZE, SIZE), 9.0)
    second = near.copy()
    for px, py in points:
        dx = np.abs((x - px + 0.5) % 1 - 0.5)
        dy = np.abs((y - py + 0.5) % 1 - 0.5)
        d = np.hypot(dx, dy)
        second = np.where(d < near, near, np.minimum(second, d))
        near = np.minimum(near, d)
    line = np.exp(-(((second - near) * cells / 0.045) ** 2))
    patches = np.clip((noise(rng, 70) - 0.42) * 3.2, 0, 1)
    return np.clip(line * patches + 0.45 * blur(line * patches, 7), 0, 1)


def save(name, a):
    Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save(HERE / name, optimize=True)


def bake_material(job):
    seed, (name, m) = job
    rng = np.random.default_rng(seed + 11)
    rgb = np.asarray(Image.open(HERE / f"{name}.jpg").convert("RGB").resize((SIZE, SIZE))) / 255
    light = rgb @ [0.299, 0.587, 0.114]
    height = unit(0.65 * blur(light, 9) + 0.35 * blur(light, 3.5))
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / 2
    gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / 2
    # Image rows run down, OpenGL normal maps want +Y up, so gy keeps its sign.
    n = np.dstack([-gx * m["relief"], gy * m["relief"], np.ones_like(gx) * 0.2])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    tilt = np.degrees(np.arccos(n[..., 2]))
    print(f"{name}: mean tilt {tilt.mean():.1f} deg, 95th percentile {np.percentile(tilt, 95):.1f}")
    save(f"{name}_normal.png", n * 0.5 + 0.5)
    save(f"{name}_rough.png", m["wet"] + 0.34 * (1 - height) + 0.10 * (noise(rng, 30) - 0.5))
    if m["cells"]:
        save(f"{name}_glow.png", capillaries(rng, m["cells"]))


def bake_light_shaft():
    # Light shaft: white with the falloff, streaks and drifting dust already painted into alpha.
    # It is painted along X then turned upright: a Beam runs its texture along image Y, and it tiles so it can scroll.
    rng = np.random.default_rng(5)
    across = np.linspace(-1, 1, SIZE)[:, None]
    soft_edge = np.clip(1 - np.abs(across), 0, 1) ** 1.7
    streaks = unit(np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((SIZE, SIZE)))
                   * np.exp(-2 * np.pi**2 * ((260 * fx) ** 2 + (16 * fy) ** 2)))))
    dust = np.clip((unit(blur(rng.standard_normal((SIZE, SIZE)), 2.2), 0, 100) - 0.80) * 5, 0, 1)
    alpha = soft_edge * (0.5 + 0.5 * streaks) + 0.35 * dust * soft_edge
    rgba = np.dstack([np.ones((SIZE, SIZE, 3)), np.clip(alpha, 0, 1).T])
    Image.fromarray((rgba * 255).astype(np.uint8), "RGBA").resize((512, 512)).save(HERE / "light_shaft.png", optimize=True)


if __name__ == "__main__":
    with Pool() as pool:
        shaft = pool.apply_async(bake_light_shaft)
        pool.map(bake_material, enumerate(MATERIALS.items()))
        shaft.get()
