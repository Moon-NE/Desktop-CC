"""Tag authored clothing pieces on the Unity mesh exported by OriginalWardrobeProbe.Export."""
import hashlib
import struct
import sys
from io import BytesIO
from pathlib import Path

import numpy as np


def connected_pieces(triangles, keys):
    parent = list(range(len(triangles)))
    def root(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    seen = {}
    for i, face in enumerate(keys[triangles]):
        for point in face:
            if point in seen:
                parent[root(i)] = root(seen[point])
            else:
                seen[point] = i
    groups = {}
    for i in range(len(triangles)):
        groups.setdefault(root(i), []).append(i)
    return [np.array(group) for group in groups.values()]


source, output = map(Path, sys.argv[1:])
reader = BytesIO(source.read_bytes())
def integer():
    return struct.unpack("<i", reader.read(4))[0]
vertices = np.frombuffer(reader.read(integer()*20), "<f4").reshape(-1, 5)
shared = np.unique(np.round(vertices[:,:3], 5), axis=0, return_inverse=True)[1]
with_uv = np.unique(np.round(vertices, 5), axis=0, return_inverse=True)[1]
with output.open("wb") as writer:
    writer.write(b"MW01")
    for slot in range(integer()):
        name = reader.read(reader.read(1)[0]).decode()
        raw = reader.read(integer()*4)
        triangles = np.frombuffer(raw, "<i4").reshape(-1, 3)
        if name not in ("服1", "服2"):
            continue
        islands = connected_pieces(triangles, shared)
        tags = np.zeros(len(triangles), np.uint8)
        def tag(indices, value):
            tags[np.concatenate([islands[i] for i in indices])] = value
        if name == "服1":
            assert len(islands) == 64 and len(islands[2]) == 7062
            # Outer and inner pleated panels plus their thin edge strips.
            cloth = islands[2]
            pieces = connected_pieces(triangles[cloth], with_uv)
            pleats = [9,10,11,12,13,14,15,16,17,19,20,21,22,23,24,25]
            tags[cloth[np.concatenate([pieces[i] for i in pleats])]] = 3
            # Paired boot buckles, studs and pendants. Keep both tongues and cuff bands.
            tag([0,1,21,22,23,25,26,27,29,30,32,33,34,36,37,38,40,41,46,47,48,49],4)
        else:
            assert len(islands) == 90 and len(islands[6]) == 4779
            # White cape, sleeves, chain, badges, back ribbons and pointed ends.
            tag([0,6,7,8,9,10,11,17,18,19,20,21,22,23,24,25,44,46,64,65,66,67,68,69,70,71,82,83,84,87,88,89],1)
            # Keep the high collar and its lining over the original neck opening.
            cape = islands[6]
            pieces = connected_pieces(triangles[cape], with_uv)
            tags[cape[np.concatenate([pieces[i] for i in [17,18,19,20]])]] = 0
            # Waist bag, strap, fasteners, charms and the waist belt.
            tag([1,26,27,28,29,30,31,34,35,36,37,38,39,40,41,42,48,63,72,73,74,75,76,77,78,79,80,81,85,86],2)
        writer.write(struct.pack("<ii", slot, len(tags)))
        writer.write(hashlib.sha256(raw).digest())
        writer.write(tags.tobytes())
        print(name, np.bincount(tags).tolist())
