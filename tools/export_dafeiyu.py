"""Merge the supplied stocking variant onto the base skeleton and export both looks."""
import sys, json, shutil, importlib.util
from pathlib import Path
import bpy

project = Path(__file__).resolve().parents[1]
tools = project.parent / "_render_tools"
sys.path[:0] = [str(tools), str(tools / "python_deps")]
import mmd_tools
from mmd_tools.core import pmx

source = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
base = pmx.load(str(source / "大肥鱼.pmx"))
variant = pmx.load(str(source / "大肥鱼_吊带袜.pmx"))
assert [b.name for b in base.bones] == [b.name for b in variant.bones]
out = project / "Assets/Dafeiyu"
textures = out / "Textures"
textures.mkdir(exist_ok=True, parents=True)
(project / "DAFEIYU_MODEL_LICENSE.txt").write_text(base.comment.replace("\r",""), encoding="utf-8")
offset = 0
for material in variant.materials:
    count = material.vertex_count // 3
    if material.name in {"DS_M_Stocking", "DS_M_Body"}:
        indices = {}
        for tri in variant.faces[offset:offset+count]:
            for i in tri:
                if i not in indices:
                    indices[i] = len(base.vertices)
                    base.vertices.append(variant.vertices[i])
            base.faces.append(tuple(indices[i] for i in tri))
        if material.name == "DS_M_Stocking":
            tex = pmx.Texture()
            tex.path = str(source / "textures/DS_T_Upper_Stocking.png")
            material.texture = len(base.textures)
            base.textures.append(tex)
        else:
            material.name = "DS_M_StockingBody"
            material.texture = next(m.texture for m in base.materials if m.name == "DS_M_Body")
        base.materials.append(material)
    offset += count
merged = source.parent / "wardrobe.pmx"
pmx.save(str(merged), base, add_uv_count=1)
mmd_tools.register()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.mmd_tools.import_model(filepath=str(merged), types={"MESH","ARMATURE","MORPHS"}, scale=.08, rename_bones=False)
rig = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.context.scene.objects if o.type == "MESH" and any(m.type == "ARMATURE" for m in o.modifiers))
rig.name, mesh.name = "WhaleRig", "WhaleMesh"
rig.animation_data_clear()
rig.data.pose_position = "REST"
mesh.data.shape_keys.animation_data_clear()
for key in mesh.data.shape_keys.key_blocks:
    key.value=0
slots=[]
for i,slot in enumerate(mesh.material_slots):
    mat=slot.material
    node=mat.node_tree.nodes["mmd_base_tex"]
    texture=Path(bpy.path.abspath(node.image.filepath)).name
    shutil.copy2(source/"textures"/texture,textures/texture)
    slots.append(dict(name=mat.name,texture=texture))
    mat.name=f"WhaleMat{i:02}"
(out/"materials.json").write_text(json.dumps(dict(materials=slots),indent=2),encoding="utf-8")
bpy.ops.object.select_all(action="DESELECT")
for obj in (rig,mesh):
    obj.hide_set(False)
    obj.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(out/"Dafeiyu.fbx"),use_selection=True,object_types={"MESH","ARMATURE"},apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",axis_forward="-Z",axis_up="Y",use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False)
print("WHALE_EXPORT_OK")