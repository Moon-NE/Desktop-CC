"""Bake sparse, pose-space garment correctives from the uncorrected player samples."""
import struct
import sys
from pathlib import Path
import numpy as np
from mathutils.bvhtree import BVHTree

folder, output = map(Path,sys.argv[sys.argv.index("--")+1:])
rows = np.fromfile(folder/"garment.tri","<i4").reshape(-1,4)
weights = np.fromfile(folder/"skin.weights",dtype=[("ids","<i4",4),("weights","<f4",4)])
samples = [folder/f"{clip}-{frame}.xyz" for clip in ("A3","M_00","M_27") for frame in (12,78,166)]
with output.open("wb") as data:
    data.write(struct.pack("<ii",len(weights),len(samples)))
    for file in samples:
        name = file.stem
        xyz = np.fromfile(file,"<f4").reshape(-1,3).astype(float)
        normals = np.fromfile(file.with_suffix(".norm"),"<f4").reshape(-1,3)
        transforms=np.fromfile(file.with_suffix(".bones"),"<f4").reshape(-1,3,3)
        original=xyz.copy()
        for cloth_id,body_id in [(1,3),(2,4)]:
            cloth=rows[rows[:,0]==cloth_id,1:]
            body=rows[rows[:,0]==body_id,1:]
            body_tree=BVHTree.FromPolygons(xyz.tolist(),body.tolist(),all_triangles=True)
            nodes=np.unique(cloth)
            # Coincident PMX seam vertices (including UV/material splits) must
            # move together. Keep one representative per posed position.
            weld, first, inverse=np.unique(np.round(xyz[nodes],5),axis=0,return_index=True,return_inverse=True)
            vertex_ids=nodes[first]
            remap=np.zeros(len(xyz),dtype=int)
            remap[nodes]=inverse
            faces=remap[cloth]
            points=xyz[vertex_ids].copy()
            start=points.copy()
            max_push=.050 if cloth_id==1 else .115

            def surface(point):
                nearest,normal,face,distance=body_tree.find_nearest(point)
                if face is None or distance>max_push:return None
                direction=np.array(normal)
                if np.dot(direction,normals[body[face]].mean(axis=0))<0:direction=-direction
                return np.dot(point-np.array(nearest),direction),direction

            for iteration in range(9):
                cloth_tree=BVHTree.FromPolygons(points.tolist(),faces.tolist(),all_triangles=True)
                contacts={a for a,b in cloth_tree.overlap(body_tree)}
                if not contacts:break
                ring=set(faces[list(contacts)].ravel())
                active=set(ring)
                # Include buried vertices beside crossing faces and smooth across seams.
                for step in range(6):
                    ring=set(faces[np.isin(faces,list(ring)).any(axis=1)].ravel())
                    active.update(ring)
                changes={}
                for i in active:
                    sample=surface(points[i])
                    if sample is None:continue
                    distance,normal=sample
                    if distance<.002:
                        changes[i]=normal*min(max_push,.002-distance)
                for f in contacts:
                    ids=faces[f]
                    sample=surface(points[ids].mean(axis=0))
                    if sample is None:continue
                    distance,normal=sample
                    for i in ids:
                        push=min(.010,max(.002,.004-distance))
                        delta=changes.get(i,np.zeros(3))
                        changes[i]=delta+normal*max(0,push-np.dot(delta,normal))
                for i,delta in changes.items():
                    candidate=points[i]+delta-start[i]
                    points[i]=start[i]+candidate*min(1,max_push/max(1e-9,np.linalg.norm(candidate)))
            xyz[nodes]+= (points-start)[inverse]
        moved=np.flatnonzero(np.linalg.norm(xyz-original,axis=1)>.00002)
        blended=(transforms[weights["ids"][moved]]*weights["weights"][moved,:,None,None]).sum(axis=1)
        local=np.linalg.solve(blended,(xyz[moved]-original[moved])[...,None]).squeeze(-1)
        key=("Fit_"+name.replace("-","_")).encode("ascii")
        data.write(struct.pack("<B",len(key))+key+struct.pack("<i",len(moved)))
        for vertex,delta in zip(moved,local):data.write(struct.pack("<i3f",int(vertex),*delta))
        print(name,len(moved),"corrected vertices",flush=True)
