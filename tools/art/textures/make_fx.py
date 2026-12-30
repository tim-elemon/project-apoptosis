"""Paints the inked effect sprites: ring, splat and strand. White where the game tints them, black ink, clear outside.
Usage: python tools/art/textures/make_fx.py <output folder>     (needs numpy and pillow)
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

N = 256
rng = np.random.default_rng(11)
yy, xx = (np.mgrid[0:N, 0:N] + 0.5) / N * 2 - 1
radius, angle = np.hypot(xx, yy), np.arctan2(yy, xx)


def wave(a, terms, amp):
    """Smooth random function of an angle that closes on itself."""
    return sum(amp / k * np.sin(k * a + rng.uniform(0, 6.28)) * rng.uniform(0.5, 1) for k in terms)


def edge(d, soft=0.02):
    return np.clip(d / soft + 0.5, 0, 1)


def save(path, value, alpha):
    v = (np.clip(value, 0, 1) * 255).astype(np.uint8)
    a = (np.clip(alpha, 0, 1) * 255).astype(np.uint8)
    Image.fromarray(np.dstack([v, v, v, a])).save(path, optimize=True)


def polygon(a, sides, low, high, turn=0.0):
    """Radius of a jagged polygon at each angle, and which side it is: straight edges like the low poly arena."""
    corners = np.sort((np.arange(sides) + rng.uniform(-0.3, 0.3, sides)) / sides * 2 * np.pi) + turn
    r = rng.uniform(low, high, sides)
    a = (a - corners[0]) % (2 * np.pi)
    at = np.append(corners - corners[0], 2 * np.pi)
    side = np.clip(np.searchsorted(at, a, "right") - 1, 0, sides - 1)
    a0, a1, r0, r1 = at[side], at[side + 1], r[side], r[(side + 1) % sides]
    return r0 * r1 * np.sin(a1 - a0) / (r0 * np.sin(a - a0) + r1 * np.sin(a1 - a)), side


def ring(path):
    outer, a = polygon(angle, 13, 0.80, 0.97)
    inner, b = polygon(angle, 11, 0.52, 0.74, 0.2)
    body = np.minimum(outer - radius, radius - inner)
    tones = rng.uniform(0.62, 1.0, (13, 11))
    save(path, np.where(body > 0.022, tones[a, b], 0.06), edge(body))


def splat(path):
    """A flat shard with facets, and a few chips flying off."""
    out, side = polygon(angle, 8, 0.40, 0.62)
    mid = polygon(angle, 5, 0.16, 0.26)[0]
    d = out - radius
    value = np.where(radius < mid, 1.0, rng.uniform(0.55, 0.92, 8)[side])
    for _ in range(7):
        a, r, s = rng.uniform(0, 6.28), rng.uniform(0.68, 0.86), rng.uniform(0.05, 0.13)
        x, y = xx - np.cos(a) * r, yy - np.sin(a) * r
        chip, half = polygon(np.arctan2(y, x), 3, s * 0.8, s * 1.2, a)
        here = chip - np.hypot(x, y)
        value = np.where(here > 0, 0.68 + 0.14 * half, value)
        d = np.maximum(d, here)
    save(path, np.where(d > 0.018, value, 0.06), edge(d))


def strand(path):
    """Three twisted fibres running along x; tiles from left to right."""
    x, y = (xx + 1) * np.pi, yy
    value, alpha, front = np.zeros((N, N)), np.zeros((N, N)), np.full((N, N), -2.0)
    for i in range(3):
        phase = i * 2 * np.pi / 3
        centre, depth = 0.5 * np.sin(x + phase), np.cos(x + phase)
        d = 0.26 - np.abs(y - centre)
        here = (d > 0) & (depth > front)
        shade = np.where(d > 0.07, 0.72 + 0.26 * depth, 0.06)
        value, front = np.where(here, shade, value), np.where(here, depth, front)
        alpha = np.maximum(alpha, edge(d, 0.03))
    save(path, value, alpha)


def vignette(path):
    """Flesh closing in from the edges of a 16:9 screen; the middle stays clear."""
    h, w = 576, 1024
    y, x = (np.mgrid[0:h, 0:w] + 0.5) / [[[h / 2]], [[w / 2]]] - 1
    a = np.arctan2(y, x)
    # A box with round corners, 1 at the edge of the screen.
    out = (np.abs(x) ** 5 + np.abs(y) ** 5) ** 0.2
    d = out - (0.9 + wave(a, range(5, 18), 0.16))
    folds = 0.6 + 0.12 * np.sin(d * 55 + wave(a, range(3, 14), 5)) - 0.9 * d
    value = np.where(d > 0.014, folds, np.where(d > 0, 0.12, 0.85))
    alpha = np.where(d > 0, np.clip(0.7 + d * 2.5, 0, 1), 0.62 * np.clip(1 + d / 0.42, 0, 1) ** 2)
    save(path, value, alpha)


if __name__ == "__main__":
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    ring(out / "fx_ring.png")
    splat(out / "fx_splat.png")
    strand(out / "fx_strand.png")
    vignette(out / "hurt_vignette.png")
