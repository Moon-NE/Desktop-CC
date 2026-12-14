"""Check the player-evaluated garment surfaces, using Blender's triangle BVH."""
import json
import struct
import sys
from pathlib import Path
from mathutils.bvhtree import BVHTree

folder = Path(sys.argv[sys.argv.index("--") + 1])
groups = {i: [] for i in range(1, 5)}
for group, a, b, c in struct.iter_unpack("<4i", (folder/"garment.tri").read_bytes()):
    groups[group].append((a,b,c))
assert all(groups.values())
results = {}
for file in sorted(folder.glob("*.xyz")):
    points = list(struct.iter_unpack("<3f",file.read_bytes()))
    trees = {i: BVHTree.FromPolygons(points,triangles,all_triangles=True)
             for i,triangles in groups.items()}
    counts = {}
    for label, garment, body in (("sleeve_arm",1,3),("skirt_leg",2,4)):
        hits = trees[garment].overlap(trees[body])
        faces = {a for a,b in hits}
        counts[label] = {"crossing_garment_triangles":len(faces),"tested_triangles":len(groups[garment])}
    results[file.stem] = counts
print(json.dumps(results, indent=2))
(folder/"garment-intersections.json").write_text(json.dumps(results,indent=2))
