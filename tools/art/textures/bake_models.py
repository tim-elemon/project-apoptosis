"""Paints the Sculta models: bakes colour, normal, roughness and glow maps, and writes textured GLBs.

The arena's own tissue textures are projected onto each sculpt and recoloured, so models and
walls share one hand. The sculpts are low poly like the arena: every facet gets one flat tone of its own.

    python tools/art/textures/bake_models.py <sculpt folder> <output folder> [model ...]

Needs numpy, scipy and pillow. The sculpts are the .sculta files in assets/sculta, exported as GLB.
"""
import io
import json
import struct
import sys
from multiprocessing import Pool
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree

HERE = Path(__file__).parents[3] / "assets/textures"
INK = np.array([0.10, 0.03, 0.06])


def rgb(h):
    return np.array([int(h[i : i + 2], 16) / 255 for i in (0, 2, 4)])


# dark, mid, light: colour ramp. skin: which tissue texture, and its repeats per model length.
# facet: how different neighbouring facets are.
# soft: how much of the tissue pattern shows (low for man-made things). relief: normal strength. glow: "veins", "pits" (creases), "all" or None. tint: colour of the veins.
def paint(dark, mid, light, skin="cardiac", repeat=2.2, relief=1.0, glow=None, tint=None, wet=0.32, size=1024, soft=1.0, facet=0.40):
    return dict(dark=rgb(dark), mid=rgb(mid), light=rgb(light), skin=skin, repeat=repeat, relief=relief,
                glow=glow, tint=rgb(tint or light), wet=wet, size=size, soft=soft, facet=facet)


BONE = paint("5c3a34", "c9a78c", "f3e2c4", "rib", 1.6, 0.9, wet=0.40)
TENDON = paint("2c0f16", "7a2f3a", "c4705e", "cardiac", 2.4, 1.2, wet=0.42, size=512)


def made(dark, mid, light, glow=None, tint=None, wet=0.34, size=512, soft=0.22):
    return paint(dark, mid, light, "biolab", 1.3, 0.25, glow, tint, wet, size, soft, 0.16)


ENAMEL = made("4a6068", "bccdd2", "f6fdfd")
STEEL = made("1f2c34", "647a84", "bccfd4", wet=0.26)
RUBBER = made("0e1418", "2a363c", "5c6e76", wet=0.5, size=256)
FLUID = made("2f8c98", "9be6ea", "f0fffd", "all", "a8f4f8", wet=0.1)
MODELS = {
    # Lobby props: one file holds many, and the word before the underscore says which prop a part belongs to.
    "lobby_ward": {
        "bed_frame": ENAMEL, "bed_sheet": made("8aa2aa", "dbe8ea", "ffffff", wet=0.7, soft=0.4),
        "bed_blanket": paint("6d7478", "cfd4d6", "ffffff", "alveolar", 1.6, 0.5, wet=0.75, soft=0.5),
        "bed_patient": paint("6e3f3a", "d8a78e", "ffe6cc", "alveolar", 2.4, 0.4, wet=0.45, soft=0.35),
        "monitor_case": ENAMEL, "monitor_leads": RUBBER, "iv_stand": STEEL,
        "iv_bag": FLUID, "iv_line": made("6b8f94", "b8dcdc", "f0fffd", wet=0.15, size=256),
        "vent_case": ENAMEL, "vent_bellows": made("0c4a54", "2f9aa6", "9ce8e8", wet=0.4, size=256), "vent_hose": RUBBER,
    },
    "lobby_lab": {
        "bench_body": ENAMEL, "bench_glass": FLUID, "bench_vials": made("5a1020", "d8405a", "ffc0b0", "all", "ff7080", size=256),
        "scope_body": STEEL, "centrifuge_body": ENAMEL, "centrifuge_rotor": STEEL, "cabinet_body": ENAMEL,
        "cabinet_jars": made("6a3a08", "e0a040", "fff0b8", "all", "ffd880", size=256),
        "lamp_arm": ENAMEL, "lamp_bulbs": made("a8c8d0", "e8f8fc", "ffffff", "all", "f0fcff", size=256),
        "door_body": made("2c3c44", "8299a2", "d6e6ea", size=1024), "tube_base": STEEL, "tube_cap": STEEL,
        "growth_flesh": paint("33080f", "a5303c", "ee8a78", "cardiac", 2.0, 1.3, "veins", "ff7a5c"),
    },
    "lobby_people": {
        "doctor_coat": made("7890a0", "dde9ee", "ffffff", wet=0.7, soft=0.4),
        "doctor_skin": paint("6e3a30", "d49a7c", "ffe0c0", "alveolar", 2.4, 0.4, wet=0.45, soft=0.3, size=512),
        "doctor_dark": made("121a24", "34485a", "6c869a", wet=0.6, size=256),
        "doctor_hair": paint("4a4a4a", "a8a8a8", "f0f0f0", "cardiac", 2.0, 1.0, wet=0.5, size=256),
        "doctor_kit": made("0c2a34", "2a8ea0", "a0f0f4", wet=0.2, size=256),
        "mac_body": paint("4a1408", "d8643c", "ffc49a", "alveolar", 1.7, 1.0, "veins", "ffa070", wet=0.2),
        "mac_core": paint("3a0a28", "9c3468", "f09cc0", "hepatic", 1.0, 0.8, "all", "ff90c0", wet=0.14, size=512),
        "neutro_body": paint("5a2c06", "e8a032", "fff0a8", "alveolar", 1.7, 1.0, "veins", "ffd060", wet=0.2),
        "neutro_core": paint("3c0c40", "8a3c9c", "e8a0f0", "hepatic", 1.0, 0.8, "all", "e080ff", wet=0.14, size=512),
        "b_body": paint("101a4c", "3f6cc8", "a8dcfc", "alveolar", 1.7, 0.9, "veins", "80d0ff", wet=0.18),
        "b_arms": paint("4a4c70", "c4c4dc", "fcf4e4", "rib", 1.4, 0.8, wet=0.3, size=512),
        "b_core": paint("0c3a78", "4cb4ff", "d8f6ff", "hepatic", 1.0, 0.8, "all", "7cd0ff", wet=0.14, size=512),
        "nkt_body": paint("2a060e", "a82440", "f88474", "cardiac", 1.8, 1.3, "veins", "ff4a50", wet=0.22),
        "nkt_claws": BONE | dict(size=512),
        "nkt_core": paint("5c0418", "ff3c5c", "ffc0b0", "hepatic", 1.0, 0.8, "all", "ff6070", wet=0.14, size=512),
    },
    "bacterium": {
        "body": paint("2a0f3c", "8b3bb0", "e2a2ec", "alveolar", 1.9, 1.0, "veins", "ff9cf4"),
        "flagellum": paint("240a30", "7a2f98", "d58ce2", "cardiac", 2.0, 1.0, size=512),
    },
    "staph": {"cluster": paint("5a2605", "dc9a1e", "ffe89a", "hepatic", 1.5, 1.0, "veins", "ffe070")},
    "streptococcus": {"body": paint("0c1c48", "2f7fc4", "a8e6f4", "biolab", 1.7, 1.0, "veins", "8ff0ff")},
    "tuberculosis": {"body": paint("17301f", "7fae7a", "e8f4c4", "cardiac", 1.8, 1.2, "veins", "d8ff9c", wet=0.24)},
    "salmonella": {
        "body": paint("3f0c06", "d4502a", "ffc27c", "hepatic", 2.2, 1.0, "veins", "ffb060"),
        "tail_l": paint("38100a", "b03a20", "f09a60", "cardiac", 2.0, 1.0, size=512),
        "tail_r": paint("38100a", "b03a20", "f09a60", "cardiac", 2.0, 1.0, size=512),
    },
    "organ": {
        "core": paint("4a0810", "d43c44", "ffb49c", "cardiac", 1.2, 1.0, "veins", "ff8a70", wet=0.2, soft=0.7, facet=0.55),
        "ring_band": paint("5a1420", "e8a890", "fff0dc", "rib", 1.4, 0.8, wet=0.4, size=512, soft=0.6, facet=0.5),
        "pedestal": paint("2c0610", "8c2834", "d87868", "cardiac", 1.4, 1.0, wet=0.4, size=512, facet=0.5),
    },
    "influenza": {
        "body": paint("063a3c", "1fa79c", "a8f6e0", "alveolar", 1.4, 1.0, "veins", "7cffe4", size=512),
        "spikes": paint("4a2a3c", "d8a0b0", "fff0ec", "rib", 1.2, 0.8, wet=0.36, size=512),
    },
    "aspergillus": {
        "body": paint("2a1206", "c85a18", "ffd070", "hepatic", 1.2, 1.0, "all", "ff9a30", size=512),
        "spores": paint("0c1c1a", "3c6458", "a4d0a8", "hepatic", 1.4, 1.1, wet=0.5, size=1024),
        "tail": paint("1a1c10", "6c7048", "ccd09a", "rib", 1.6, 1.0, wet=0.5, size=256),
    },
    "entamoeba": {"body": paint("120e3c", "4c46a8", "b8b4f4", "alveolar", 1.7, 1.1, "veins", "a8a0ff", wet=0.18)},
    "candida": {
        "body": paint("5c3c34", "e0c8a8", "fffaea", "alveolar", 1.5, 0.9, "veins", "fff0b0", wet=0.4),
        "buds": paint("6a3a3a", "e8b8a0", "fff0dc", "alveolar", 1.5, 0.9, wet=0.4, size=512),
        "tail": paint("6a3a3a", "e8b8a0", "fff0dc", "alveolar", 1.5, 0.9, wet=0.4, size=512),
    },
    "trypanosoma": {
        "body": paint("06301c", "24a860", "b4f8b0", "cardiac", 1.8, 1.2, "veins", "90ffb0", wet=0.2, size=512),
        "fin": paint("0a3c30", "4cd0a0", "dcffe4", "cardiac", 1.6, 1.0, "veins", "b0ffd8", wet=0.2, size=512),
        "tail": paint("06301c", "24a860", "b4f8b0", "cardiac", 1.8, 1.0, size=256),
    },
    "klebsiella": {
        "capsule": paint("1c2f0a", "86a62c", "ecf49a", "alveolar", 1.6, 1.0, "veins", "d4ff5c", wet=0.18),
    },
    "macrophage_gun": {
        "receiver": BONE,
        "muscle": paint("33080f", "a5303c", "ee8a78", "cardiac", 2.6, 1.3, "veins", "ff7a5c"),
        "grip": TENDON,
        "nozzle": paint("3a0a18", "b8405c", "ffa89c", "cardiac", 1.4, 1.1),
        "chamber": paint("6b1c08", "f07a34", "ffe0a0", "hepatic", 1.2, 0.8, "all", "ffb060", wet=0.14, size=512),
    },
    "neutrophil_smg": {
        "receiver": paint("43200f", "c98a4c", "f8dfae", "rib", 1.7, 1.0, wet=0.38),
        "muscle": paint("3a0c06", "b2482a", "f6a468", "cardiac", 2.6, 1.3, "veins", "ffb040"),
        "grip": TENDON,
        "chamber": paint("6b3606", "ffac30", "fff0a8", "hepatic", 1.2, 0.8, "all", "ffd060", wet=0.14, size=512),
    },
    "bcell_sniper": {
        "receiver": paint("3a4064", "b4b8d0", "f6f0e4", "rib", 1.5, 0.9, wet=0.36),
        "muscle": paint("101a48", "3c58ac", "8fc0f0", "cardiac", 2.6, 1.2, "veins", "6cc8ff"),
        "grip": paint("0e1434", "343f84", "8a92d0", "cardiac", 2.4, 1.2, wet=0.42, size=512),
        "scope_lens": paint("0a3c70", "58c8ff", "e4fbff", "biolab", 1.0, 0.4, "all", "8fe6ff", wet=0.08, size=256),
        "chamber": paint("0c3a78", "4cb4ff", "d8f6ff", "hepatic", 1.2, 0.8, "all", "7cd0ff", wet=0.14, size=512),
    },
    "nkt_shotgun": {
        "receiver": paint("2a060e", "a02038", "f07868", "cardiac", 2.2, 1.4, "veins", "ff4a50"),
        "bone": BONE,
        "grip": TENDON,
        "chamber": paint("5c0418", "ff3c5c", "ffc0b0", "hepatic", 1.2, 0.8, "all", "ff6070", wet=0.14, size=512),
    },
    # Level 9 guns: the same flesh as the class's first gun, in a deeper mood.
    "macrophage_mortar": {
        "receiver": BONE,
        "muscle": paint("2a0614", "8c2444", "e07a80", "cardiac", 2.2, 1.4, "veins", "ff7a5c"),
        "grip": TENDON,
        "nozzle": paint("2e0716", "a03252", "ff9a94", "cardiac", 1.3, 1.2),
        "chamber": paint("6b1c08", "f07a34", "ffe0a0", "hepatic", 1.2, 0.8, "all", "ffb060", wet=0.14, size=512),
    },
    "neutrophil_spray": {
        "receiver": paint("38220c", "b08a3c", "f4e4a0", "rib", 1.7, 1.0, wet=0.38),
        "muscle": paint("2c1c04", "9a7a1c", "ecdc70", "cardiac", 2.6, 1.3, "veins", "e8ff50"),
        "grip": TENDON,
        "chamber": paint("4a4a04", "d8e030", "fbffb0", "hepatic", 1.2, 0.8, "all", "f0ff60", wet=0.1, size=512),
    },
    "bcell_repeater": {
        "receiver": paint("2c3458", "9aa4c8", "f0f0ec", "rib", 1.5, 0.9, wet=0.34),
        "muscle": paint("0c2048", "2c74b4", "8ce0f4", "cardiac", 2.6, 1.2, "veins", "6cf0ff"),
        "grip": paint("0e1434", "343f84", "8a92d0", "cardiac", 2.4, 1.2, wet=0.42, size=512),
        "chamber": paint("0c4a78", "3cd4ff", "d8fcff", "hepatic", 1.2, 0.8, "all", "7ce8ff", wet=0.14, size=512),
    },
    "nkt_double": {
        "receiver": paint("1e040c", "7c142c", "e05a58", "cardiac", 2.0, 1.5, "veins", "ff3a40"),
        "bone": paint("4a2c26", "b8927a", "ecd6b4", "rib", 1.6, 1.0, wet=0.36),
        "grip": TENDON,
        "chamber": paint("5c0418", "ff3c5c", "ffc0b0", "hepatic", 1.2, 0.8, "all", "ff6070", wet=0.14, size=512),
    },
    # Sickly violet, so that it stands out in every red room.
    "tumor": {
        "body": paint("2c1238", "9a5cb0", "ecc8f0", "hepatic", 1.4, 1.2, "veins", "e8a0ff", wet=0.2),
    },
    "objective": {
        "node_body": paint("1c4430", "68b080", "dcffd0", "alveolar", 1.6, 1.0, "veins", "a0ffb0", wet=0.2),
        "node_cord": paint("243c2c", "7ca088", "d8ecd0", "cardiac", 1.8, 1.0, wet=0.3, size=512),
        "wound_lips": paint("2c0408", "a01828", "ff7a70", "cardiac", 1.8, 1.4, wet=0.14, size=512),
        "wound_blood": paint("400006", "d00818", "ff4a40", "cardiac", 1.0, 0.8, "all", "ff2030", wet=0.06, size=256),
        "artery_wall": paint("4a0c14", "c8404c", "ffb0a0", "rib", 1.4, 1.1, wet=0.24, size=512),
        "artery_blood": paint("500008", "e01020", "ff6050", "cardiac", 1.0, 0.8, "all", "ff2838", wet=0.06, size=256),
        "red_cell": paint("5a0410", "dc2438", "ff8c80", "alveolar", 1.0, 0.6, wet=0.12, size=512),
        "strand_spine": paint("1c2c5c", "6c8cdc", "dce8ff", "rib", 1.4, 0.8, wet=0.2, size=512),
        "strand_rungs": paint("5c4a14", "ecc860", "fff4c4", "rib", 1.2, 0.5, wet=0.2, size=256),
        "base": paint("9a9a9a", "e6e6e6", "ffffff", "rib", 1.0, 0.4, wet=0.2, size=256),
        "nerve_body": paint("4a3014", "e0b070", "fff0c8", "alveolar", 1.5, 0.9, wet=0.2, size=512),
        "nerve_core": paint("6a4a04", "ffd850", "fff8d0", "hepatic", 1.0, 0.6, "all", "ffe070", wet=0.1, size=256),
        "plaque": paint("6c5a40", "e4d4a8", "fffaf0", "rib", 1.6, 0.9, wet=0.6, size=512),
        "pacer_can": made("4c5a68", "b4c4d2", "f4faff", wet=0.3, size=512),
        "pacer_flesh": paint("33080f", "b0343f", "f09080", "cardiac", 1.8, 1.2, wet=0.2, size=512),
    },
    "fx_props": {
        "nucleoid": paint("8a4a08", "ffcf4a", "fff6cc", "cardiac", 1.0, 0.8, "all", "ffe48a", wet=0.2, size=512),
        "chunk": paint("4a3a3c", "b8a8a8", "ffffff", "cardiac", 0.9, 1.4, wet=0.22, size=512),
        "shred": paint("4a3a3c", "b8a8a8", "ffffff", "alveolar", 0.9, 1.2, wet=0.22, size=512),
        "claw": paint("4a1014", "d09a80", "fbe8c8", "rib", 0.8, 1.0, wet=0.3, size=512),
    },
}

# Seen from afar and always moving, so they need big plain facets and a calm skin.
for _name in ("bacterium", "staph", "streptococcus", "tuberculosis", "salmonella", "klebsiella", "influenza", "aspergillus",
              "entamoeba", "candida", "trypanosoma", "fx_props", "tumor", "objective"):
    for _look in MODELS[_name].values():
        _look.update(facet=0.62, soft=0.55, repeat=_look["repeat"] * 0.6)
# In the hub only living things have tissue; the rest is plain facets, or it looks like stone.
for _name in ("lobby_ward", "lobby_lab", "lobby_people"):
    for _part, _look in MODELS[_name].items():
        if _part.split("_")[0] in ("mac", "neutro", "b", "nkt", "growth"):
            _look.update(facet=0.62, soft=0.55, repeat=_look["repeat"] * 0.6)
        else:
            _look.update(facet=0.34, soft=0.05, relief=0.1)

COMP = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDTH = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def read_glb(path):
    raw = path.read_bytes()
    n = struct.unpack("<I", raw[12:16])[0]
    doc, blob = json.loads(raw[20 : 20 + n]), raw[28 + n :]

    def get(i):
        a = doc["accessors"][i]
        v = doc["bufferViews"][a["bufferView"]]
        start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        width = WIDTH[a["type"]]
        kind = np.dtype(COMP[a["componentType"]])
        step = v.get("byteStride", width * kind.itemsize)
        rows = np.frombuffer(blob, np.uint8, a["count"] * step - (step - width * kind.itemsize), start)
        if step == width * kind.itemsize:
            return rows.view(kind).reshape(-1, width)
        idx = np.arange(a["count"])[:, None] * step + np.arange(width * kind.itemsize)
        return rows[idx].copy().view(kind).reshape(-1, width)

    parts = {}
    for node in doc["nodes"]:
        if "mesh" in node:
            move = np.array(node.get("translation", (0, 0, 0)))
            for p in doc["meshes"][node["mesh"]]["primitives"]:
                at = p["attributes"]
                name = node.get("name") or doc["meshes"][node["mesh"]]["name"]
                parts[name] = dict(pos=get(at["POSITION"]) + move, nor=get(at["NORMAL"]).copy(),
                                   uv=get(at["TEXCOORD_0"]).copy(), tri=get(p["indices"]).reshape(-1, 3).astype(int))
    return parts


def raster(part, size):
    """Object position and normal for every texel, spread past the island edges so seams do not show."""
    pos, nor = np.zeros((size, size, 3)), np.zeros((size, size, 3))
    hit = np.zeros((size, size), bool)
    uv = part["uv"] * size - 0.5
    for t in part["tri"]:
        a, b, c = uv[t]
        lo = np.maximum(np.floor(np.min([a, b, c], 0)).astype(int), 0)
        hi = np.minimum(np.ceil(np.max([a, b, c], 0)).astype(int) + 1, size)
        den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-9 or (hi <= lo).any():
            continue
        x, y = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], hi[1]))
        u = ((b[1] - c[1]) * (x - c[0]) + (c[0] - b[0]) * (y - c[1])) / den
        v = ((c[1] - a[1]) * (x - c[0]) + (a[0] - c[0]) * (y - c[1])) / den
        ok = (u > -0.02) & (v > -0.02) & (u + v < 1.02)
        w = np.stack([u, v, 1 - u - v], -1)[ok]
        pos[y[ok], x[ok]] = w @ part["pos"][t]
        nor[y[ok], x[ok]] = w @ part["nor"][t]
        hit[y[ok], x[ok]] = True
    near = ndimage.distance_transform_edt(~hit, return_distances=False, return_indices=True)
    pos, nor = pos[tuple(near)], nor[tuple(near)]
    return pos, nor / np.maximum(np.linalg.norm(nor, axis=2, keepdims=True), 1e-6), hit


def surface_points(parts, count, rng):
    a, b, c = (np.concatenate([p["pos"][p["tri"][:, i]] for p in parts.values()]) for i in range(3))
    area = np.linalg.norm(np.cross(b - a, c - a), axis=1)
    pick = rng.choice(len(a), count, p=area / area.sum())
    r1, r2 = np.sqrt(rng.random((count, 1))), rng.random((count, 1))
    return (1 - r1) * a[pick] + r1 * (1 - r2) * b[pick] + r1 * r2 * c[pick]


def noise3(grid, p):
    return ndimage.map_coordinates(grid, (p.reshape(-1, 3).T * 8) % 64, order=1, mode="grid-wrap").reshape(p.shape[:-1])


def tissue(name):
    """Brightness of a tissue texture with its large light and dark patches evened out."""
    a = np.asarray(Image.open(HERE / f"{name}.jpg").convert("L").resize((1024, 1024))) / 255
    a = a - ndimage.gaussian_filter(a, 90, mode="wrap")
    lo, hi = np.percentile(a, [3, 97])
    return np.clip((a - lo) / (hi - lo), 0, 1)


def smooth(a, lo, hi):
    t = np.clip((a - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def bake(name, part_name, part, parts, look, seed):
    rng = np.random.default_rng(seed)
    size = look["size"]
    pos, nor, hit = raster(part, size)
    everything = np.concatenate([p["pos"] for p in parts.values()])
    length = np.ptp(everything, 0).max()
    p = (pos - everything.min(0)) / length
    grid = ndimage.gaussian_filter(rng.standard_normal((64, 64, 64)), 1.0, mode="wrap")
    grid = (grid - grid.min()) / np.ptp(grid)

    # Crease and edge maps: how close other surface is, a little outside and a little inside the skin.
    step = max(2, size // 256)
    half = (slice(None, None, step), slice(None, None, step))
    tree = cKDTree(surface_points(parts, 160000, rng))
    open_, edge = np.zeros(pos[half].shape[:2]), np.zeros(pos[half].shape[:2])
    steps = np.array([0.012, 0.028, 0.06, 0.11]) * length
    for h in steps:
        d = tree.query((pos[half] + nor[half] * h).reshape(-1, 3), workers=1)[0].reshape(open_.shape)
        open_ += np.clip(d / h, 0, 1) / len(steps)
    for h in steps[1:3]:
        d = tree.query((pos[half] - nor[half] * h).reshape(-1, 3), workers=1)[0].reshape(open_.shape)
        edge += (1 - np.clip(d / h, 0, 1)) / 2
    open_, edge = (np.asarray(Image.fromarray(a.astype(np.float32)).resize((size, size), Image.BILINEAR)) for a in (open_, edge))

    # Tissue texture from three sides, bent by noise so the projection never lines up.
    skin = 0.5 + (tissue(look["skin"]) - 0.5) * look["soft"]
    bend = np.stack([noise3(grid, p * 0.9 + k * 3.1) for k in range(3)], -1) - 0.5
    q = (p + bend * 0.10) * look["repeat"] * 1024
    weight = np.abs(nor) ** 5
    weight /= weight.sum(2, keepdims=True)
    detail = sum(weight[..., k] * ndimage.map_coordinates(skin, q[..., [(k + 1) % 3, (k + 2) % 3]].reshape(-1, 2).T, order=1,
                 mode="grid-wrap").reshape(size, size) for k in range(3))
    blot = noise3(grid, p * 0.55 + 7) * 0.6 + noise3(grid, p * 1.7) * 0.4

    crease = 0.6 * (1 - smooth(open_, 0.2, 0.7))
    lit = smooth(edge, 0.30, 0.75)
    # Facets that face the same way share a tone, so the two halves of a flat side stay one side.
    turn = np.round(nor * 5) @ np.array([12.9898, 78.233, 37.719])
    facet = np.modf(np.abs(np.sin(turn) * 43758.5453))[0] - 0.5
    up = nor[..., 1] * 0.5 + 0.5  # glTF is Y up
    tone = np.clip(0.50 * detail + 0.10 * (blot - 0.5) + 0.26 * (up - 0.5) + 0.12 * lit + look["facet"] * facet + 0.25, 0, 1)
    ramp = np.where(tone[..., None] < 0.5, look["dark"] + (look["mid"] - look["dark"]) * tone[..., None] * 2,
                    look["mid"] + (look["light"] - look["mid"]) * (tone[..., None] - 0.5) * 2)

    seeds = cKDTree(rng.random((260, 3)) * 1.3 - 0.15)
    d = seeds.query((p + bend * 0.12).reshape(-1, 3), k=2)[0]
    vein = np.exp(-(((d[:, 1] - d[:, 0]) / 0.007) ** 2)).reshape(size, size) * smooth(blot, 0.45, 0.62)
    glow = {"veins": vein, "all": 0.35 + 0.65 * detail * (1 - crease), None: np.zeros_like(vein)}[look["glow"]]
    if look["glow"] == "veins":
        ramp = ramp + (look["tint"] - ramp) * (vein * 0.85)[..., None]
    ink = np.clip(0.88 * crease + 0.35 * smooth(0.30 - detail, 0, 0.30), 0, 0.92)[..., None]
    colour = ramp * (1 - ink) + INK * ink

    height = detail * 0.8 + vein * 0.5 * (look["glow"] == "veins") + blot * 0.5
    height = ndimage.gaussian_filter(height, 1.2)
    gy, gx = np.gradient(height)
    scale = look["relief"] * size / 170
    n = np.dstack([-gx * scale, gy * scale, np.ones_like(gx)])
    # A chart border is a jump in the height map, not a real edge.
    n[ndimage.binary_dilation(~hit, iterations=2)] = (0, 0, 1)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    rough = np.clip(look["wet"] + 0.30 * (1 - detail) + 0.25 * crease, 0.05, 1)

    def image(a):
        buf = io.BytesIO()
        Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(buf, "JPEG", quality=90)
        return buf.getvalue()

    return part_name, dict(colour=image(colour), normal=image(n * 0.5 + 0.5),
                           rough=image(np.dstack([np.zeros_like(rough), rough, np.zeros_like(rough)])),
                           glow=image(colour * glow[..., None] ** (1 / 2.2)) if look["glow"] else None)  # Godot adds it as light, so it needs the colour


def write_glb(path, parts, maps):
    blob, views, accessors = bytearray(), [], []
    doc = dict(asset=dict(version="2.0"), scene=0, scenes=[dict(nodes=[])], nodes=[], meshes=[], materials=[],
               textures=[], images=[], samplers=[{}])

    def view(data):
        while len(blob) % 4:
            blob.append(0)
        views.append(dict(buffer=0, byteOffset=len(blob), byteLength=len(data)))
        blob.extend(data)
        return len(views) - 1

    def accessor(a, kind, comp):
        extra = dict(min=a.min(0).tolist(), max=a.max(0).tolist()) if kind == "VEC3" else {}
        accessors.append(dict(bufferView=view(a.tobytes()), componentType=comp, count=len(a), type=kind, **extra))
        return len(accessors) - 1

    def texture(png):
        doc["images"].append(dict(bufferView=view(png), mimeType="image/png" if png[:4] == b"\x89PNG" else "image/jpeg"))
        doc["textures"].append(dict(sampler=0, source=len(doc["images"]) - 1))
        return dict(index=len(doc["textures"]) - 1)

    for i, (name, part) in enumerate(parts.items()):
        m = maps[name]
        look = dict(name=f"{name}_mat", pbrMetallicRoughness=dict(baseColorTexture=texture(m["colour"]), metallicFactor=0))
        look["normalTexture"] = texture(m["normal"])
        look["pbrMetallicRoughness"]["metallicRoughnessTexture"] = texture(m["rough"])
        if m["glow"]:
            look["emissiveTexture"], look["emissiveFactor"] = texture(m["glow"]), [1, 1, 1]
        doc["materials"].append(look)
        doc["meshes"].append(dict(name=name, primitives=[dict(material=i, indices=accessor(
            part["tri"].astype(np.uint32).reshape(-1), "SCALAR", 5125), attributes=dict(
                POSITION=accessor(part["pos"].astype(np.float32), "VEC3", 5126),
                NORMAL=accessor(part["nor"].astype(np.float32), "VEC3", 5126),
                TEXCOORD_0=accessor(part["uv"].astype(np.float32), "VEC2", 5126)))]))
        doc["nodes"].append(dict(name=name, mesh=i))
        doc["scenes"][0]["nodes"].append(i)
    doc.update(bufferViews=views, accessors=accessors, buffers=[dict(byteLength=len(blob))])
    head = json.dumps(doc).encode()
    head += b" " * (-len(head) % 4)
    blob.extend(b"\0" * (-len(blob) % 4))
    path.write_bytes(struct.pack("<4sII", b"glTF", 2, 28 + len(head) + len(blob)) + struct.pack("<I4s", len(head), b"JSON")
                     + head + struct.pack("<I4s", len(blob), b"BIN\0") + bytes(blob))


def neighbours(name, part, parts):
    """The parts that touch this one, so they shade each other. Files with several props keep them apart."""
    if name == "fx_props":
        return {part: parts[part]}
    if name.startswith("lobby_") or name == "objective":
        return {k: v for k, v in parts.items() if k.split("_")[0] == part.split("_")[0]}
    return parts


def main():
    source, out = Path(sys.argv[1]), Path(sys.argv[2])
    names = sys.argv[3:] or list(MODELS)
    with Pool(14) as pool:
        jobs = {}
        for name in names:
            parts = {k: v for k, v in read_glb(source / f"{name}.glb").items() if k in MODELS[name]}
            missing = set(MODELS[name]) - set(parts)
            assert not missing, f"{name}: no mesh called {missing}"
            jobs[name] = parts, [pool.apply_async(bake, (name, k, v, neighbours(name, k, parts), MODELS[name][k], i + 5))
                                 for i, (k, v) in enumerate(parts.items())]
        for name, (parts, waiting) in jobs.items():
            write_glb(out / f"{name}.glb", parts, dict(w.get() for w in waiting))
            print(name, {k: len(p["tri"]) for k, p in parts.items()}, (out / f"{name}.glb").stat().st_size // 1024, "KB")


if __name__ == "__main__":
    main()
