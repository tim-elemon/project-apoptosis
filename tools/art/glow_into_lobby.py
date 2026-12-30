"""Puts the glow masks into the lobby's smooth, already painted GLBs and stores their pictures as JPEG.
Usage: python glow_into_lobby.py <folder with lobby_*.glb and *_glow.png> <output folder>
Those GLBs came from the smooth sculpts (no facets), which the user prefers in the lobby.
"""
import io, json, struct, sys
from pathlib import Path
from PIL import Image

src, out = Path(sys.argv[1]), Path(sys.argv[2])
for path in sorted(src.glob("lobby_*.glb")):
    raw = path.read_bytes()
    n = struct.unpack("<I", raw[12:16])[0]
    doc, blob = json.loads(raw[20:20 + n]), raw[28 + n:]
    pictures = {im["bufferView"]: im for im in doc["images"]}
    data, new = [], bytearray()
    for i, v in enumerate(doc["bufferViews"]):
        d = blob[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
        if i in pictures:
            b = io.BytesIO()
            Image.open(io.BytesIO(d)).convert("RGB").save(b, "JPEG", quality=92)
            d, pictures[i]["mimeType"] = b.getvalue(), "image/jpeg"
        data.append(d)
    for mesh in doc["meshes"]:
        glow = src / f"{path.stem}_{mesh['name']}_glow.png"
        mat = doc["materials"][mesh["primitives"][0]["material"]]
        if glow.exists():
            data.append(glow.read_bytes())
            doc["bufferViews"].append(dict(buffer=0))
            doc["images"].append(dict(bufferView=len(data) - 1, mimeType="image/png"))
            doc["textures"].append(dict(sampler=0, source=len(doc["images"]) - 1))
            mat["emissiveTexture"], mat["emissiveFactor"] = dict(index=len(doc["textures"]) - 1), [1, 1, 1]
    for v, d in zip(doc["bufferViews"], data):
        new += b"\0" * (-len(new) % 4)
        v["byteOffset"], v["byteLength"] = len(new), len(d)
        new += d
    new += b"\0" * (-len(new) % 4)
    doc["buffers"] = [dict(byteLength=len(new))]
    head = json.dumps(doc).encode()
    head += b" " * (-len(head) % 4)
    (out / path.name).write_bytes(struct.pack("<4sII", b"glTF", 2, 28 + len(head) + len(new)) + struct.pack("<I4s", len(head), b"JSON")
                                  + head + struct.pack("<I4s", len(new), b"BIN\0") + new)
    print(path.name, len(raw) // 1024, "->", (out / path.name).stat().st_size // 1024, "KB", [m["name"] for m in doc["meshes"]])
