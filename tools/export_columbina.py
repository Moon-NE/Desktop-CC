"""Export the closed-eye PMX with its original bind pose, expressions and layers."""
import json
import shutil
import sys
from pathlib import Path

import bpy
from mathutils import Vector

project = Path(__file__).resolve().parents[1]
shared = project.parent / "_render_tools"
sys.path[:0] = [str(shared), str(shared / "python_deps")]
import mmd_tools
from mmd_tools.core import pmx

source = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
path = source / "少女_闭眼.pmx"
original = pmx.load(str(path))
output = project / "Assets/Columbina"
textures = output / "Textures"
textures.mkdir(parents=True, exist_ok=True)
mmd_tools.register()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.mmd_tools.import_model(filepath=str(path), types={"MESH", "ARMATURE", "MORPHS"}, scale=.08, rename_bones=False)
rig = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.context.scene.objects if o.type == "MESH" and any(m.type == "ARMATURE" for m in o.modifiers))
rig.name, mesh.name = "ColumbinaRig", "ColumbinaMesh"
rig.animation_data_clear()
rig.data.pose_position = "REST"
keys = mesh.data.shape_keys
keys.animation_data_clear()
for key in keys.key_blocks:
    key.value = 0

# The PMX binds the whole bodice to the spine. Transfer only a smooth frontal
# patch of that existing weight to the two springs used by Desktop CC.
bpy.context.view_layer.objects.active = rig
rig.hide_set(False)
bpy.ops.object.mode_set(mode="EDIT")
parent = rig.data.edit_bones["上半身2"]
chest = parent.head.copy()
height = rig.data.edit_bones["首"].head.z - chest.z
for side, sign in [("左", 1), ("右", -1)]:
    bone = rig.data.edit_bones.new(side + "胸上2")
    bone.parent = parent
    bone.head = chest + Vector((sign*.27, -.32, .30)) * height
    bone.tail = bone.head + Vector((0, -.12, .08)) * height
bpy.ops.object.mode_set(mode="OBJECT")
spine = mesh.vertex_groups["上半身2"]
springs = [mesh.vertex_groups.new(name=s + "胸上2") for s in ["左", "右"]]
counts = [0, 0]
for v in mesh.data.vertices:
    weight = next((g.weight for g in v.groups if g.group == spine.index), 0)
    if weight <= 0:
        continue
    x, y, z = (v.co - chest) / height
    radius = ((abs(x)-.27)/.30)**2 + ((z-.30)/.39)**2
    front = min(1, max(0, (-y-.02)/.32))
    falloff = max(0, 1-radius)
    moved = weight * falloff * falloff * front * .85
    if moved < .001:
        continue
    side = int(x < 0)
    spine.add([v.index], weight-moved, "REPLACE")
    springs[side].add([v.index], moved, "REPLACE")
    counts[side] += 1
assert min(counts) > 25, counts

slots = []
for i, slot in enumerate(mesh.material_slots):
    mat = slot.material
    info = next(m for m in original.materials if m.name == mat.name)
    src = Path(original.textures[info.texture].path)
    shutil.copyfile(src, textures / src.name)
    slots.append(dict(name=info.name, texture=src.name))
    mat.name = f"ColumbinaMat{i:02}"
(output / "materials.json").write_text(json.dumps(dict(materials=slots), ensure_ascii=False, indent=2), encoding="utf8")
shutil.copyfile(source / "readme【一定要看】.txt", output / "MODEL_LICENSE.txt")
bpy.ops.object.select_all(action="DESELECT")
for obj in (rig, mesh):
    obj.hide_set(False)
    obj.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=str(output / "Columbina.fbx"), use_selection=True,
    object_types={"MESH", "ARMATURE"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
    axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False, add_leaf_bones=False, bake_anim=False)
print("COLUMBINA_EXPORT_OK", counts)

