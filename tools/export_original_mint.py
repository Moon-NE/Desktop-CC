"""Export the complete supplied PMX in its bind pose, including non-deforming bones."""
import json
import shutil
import sys
from pathlib import Path

import bpy

project = Path(__file__).resolve().parents[1]
tools = project.parent / "_render_tools"
sys.path[:0] = [str(tools), str(tools / "python_deps")]
import mmd_tools
from mmd_tools.core import pmx

source = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
data = pmx.load(str(source))
out = project / "Assets/OriginalMint"
textures = out / "Textures"
textures.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
mmd_tools.register()
bpy.ops.mmd_tools.import_model(filepath=str(source), types={"MESH","ARMATURE","MORPHS"},
                               scale=.08, rename_bones=False, clean_model=False)
arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.context.scene.objects if o.type == "MESH" and
            any(mod.type == "ARMATURE" for mod in o.modifiers))
arm.name = "OriginalRig"
mesh.name = "OriginalMesh"
arm.animation_data_clear()
arm.data.pose_position = "REST"
mesh.data.shape_keys.animation_data_clear()
for key in mesh.data.shape_keys.key_blocks:
    key.value = 0
assert all(b.name in arm.data.bones for b in data.bones)
assert len(mesh.data.polygons) == len(data.faces)
slots = []
for index, slot in enumerate(mesh.material_slots):
    material = slot.material
    entry = next(m for m in data.materials if m.name == material.name)
    image = ""
    if entry.texture >= 0:
        path = Path(data.textures[entry.texture].path)
        image = path.name
        shutil.copy2(path, textures / image)
    slots.append(dict(name=entry.name, texture=image, triangles=entry.vertex_count//3))
    material.name = f"OriginalSlot{index:02d}"
(out / "model.json").write_text(json.dumps(dict(slots=slots, bones=[b.name for b in data.bones],
    triangles=len(data.faces)), ensure_ascii=False, indent=2), encoding="utf-8")
bpy.ops.object.select_all(action="DESELECT")
for obj in (arm, mesh):
    obj.hide_set(False)
    obj.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=str(out/"OriginalMint.fbx"), use_selection=True,
    object_types={"MESH","ARMATURE"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
    axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False, add_leaf_bones=False,
    use_armature_deform_only=False, bake_anim=False)
print("ORIGINAL_MINT_EXPORTED",len(data.bones),len(data.faces),len(slots))
