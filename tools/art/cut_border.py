"""Cuts the moving parts out of the user's drawing of the screen border (borderleft.png).
Usage: python cut_border.py <outdir>. Writes border_still.png (the drawing without iris, tongue and tentacles) and
border_parts.png: 16 frames of the swaying tongue and tentacles, 4 x 4, and the iris under them. The numbers printed go in
src/client/Border.client.luau. Run it again after changing the drawing; the outlines below are in its pixels."""
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import binary_fill_holes, label, map_coordinates

HERE, OUT = Path(__file__).parent, Path(sys.argv[1])
art = np.array(Image.open(HERE.parents[1] / "assets/ui/borderleft.png").convert("RGBA")).astype(float)
H, W = art.shape[:2]

# Outline, height of the root, sway of the tip in px, beats per loop, start of the beat. Later ones are drawn on top.
PARTS = [
    ([(184, 906), (193, 906), (205, 930), (209, 948), (208, 962), (201, 976), (201, 1002), (187, 1002), (187, 972), (193, 954), (190, 930)], 1002, 7, 1, 0.0),
    ([(213, 940), (223, 940), (222, 964), (217, 1002), (202, 1002), (202, 978), (209, 962)], 1002, 5, 1, 0.9),
    ([(223, 965), (235, 965), (235, 1002), (218, 1002), (220, 985)], 1002, 4, 1, 1.8),
    ([(236, 980), (248, 980), (248, 1002), (236, 1002)], 1002, 2.5, 1, 2.7),
    ([(248, 988), (260, 988), (260, 1002), (248, 1002)], 1002, 2, 1, 3.6),
    ([(171, 934), (195, 940), (195, 955), (191, 968), (190, 988), (150, 988), (150, 983), (168, 972), (174, 950)], 988, 4.5, 2, 1.0),
]
X, Y, FW, FH = 140, 902, 128, 100  # what one frame covers
FRAMES, COLS, PAD = 16, 4, 4


def inside(points):
    mask = Image.new("L", (W, H))
    ImageDraw.Draw(mask).polygon([(int(a), int(b)) for a, b in points], fill=1)
    return np.array(mask).astype(bool)


def over(below, above):
    a, b = above[..., 3:] / 255, below[..., 3:] / 255
    alpha = a + b * (1 - a)
    rgb = (above[..., :3] * a + below[..., :3] * b * (1 - a)) / np.maximum(alpha, 1e-6)
    return np.concatenate([rgb, alpha * 255], -1)


def bend(layer, root, sway):
    y, x = np.mgrid[0:layer.shape[0], 0:layer.shape[1]].astype(float)
    top = np.nonzero(layer[..., 3].any(1))[0][0]
    moved = x - sway * np.clip((root - y) / (root - top), 0, 1) ** 1.7
    full = layer.copy()
    full[..., :3] *= full[..., 3:] / 255
    out = np.stack([map_coordinates(full[..., c], [y, moved], order=1) for c in range(4)], -1)
    out[..., :3] /= np.maximum(out[..., 3:] / 255, 1e-6)
    return out


still, layers = art.copy(), []
for points, root, *how in PARTS:
    mask = inside(points)
    mask[root:] = False
    layer = art.copy()
    layer[~mask] = 0
    layers.append((layer[Y:Y + FH, X:X + FW], root - Y, *how))
    still[mask] = 0

# The iris: the dark blob in the middle of the eye. Behind it, the white of the eye is filled in from around it.
EX, EY, ER = 34, 825, 17
y, x = np.mgrid[0:H, 0:W]
near = np.hypot(x - EX, y - EY) < ER
blobs, _ = label(near & (art[..., :3].mean(-1) < 120))
iris = binary_fill_holes(blobs == np.bincount(blobs[near & (blobs > 0)]).argmax())
eye = art.copy()
eye[~iris] = 0
hole = (near & (np.hypot(x - EX, y - EY) < ER - 0.5))[EY - 20:EY + 20, EX - 20:EX + 20]
white = still[EY - 20:EY + 20, EX - 20:EX + 20]
for _ in range(600):
    blur = sum(np.roll(white, s, a) for s, a in ((1, 0), (-1, 0), (1, 1), (-1, 1))) / 4
    white[hole] = blur[hole]

rows = FRAMES // COLS
sheet = np.zeros(((FH + PAD) * rows + 2 * ER + 2, (FW + PAD) * COLS, 4))
for f in range(FRAMES):
    frame = np.zeros((FH, FW, 4))
    for layer, root, sway, beats, start in layers:
        frame = over(frame, bend(layer, root, sway * np.sin(f / FRAMES * 2 * np.pi * beats + start)))
    r, c = divmod(f, COLS)
    sheet[r * (FH + PAD):][:FH, c * (FW + PAD):][:, :FW] = frame
top = (FH + PAD) * rows
sheet[top:top + 2 * ER, :2 * ER] = eye[EY - ER:EY + ER, EX - ER:EX + ER]
Image.fromarray(still.round().clip(0, 255).astype("uint8")).save(OUT / "border_still.png")
Image.fromarray(sheet.round().clip(0, 255).astype("uint8")).save(OUT / "border_parts.png")
print(f"sway at {X},{Y} size {FW}x{FH}, step {FW + PAD}x{FH + PAD}; iris at {EX - ER},{EY - ER} size {2 * ER}, in the sheet at 0,{top}")
