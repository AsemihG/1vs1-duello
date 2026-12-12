"""Export every COL_Kit asset (with its UCX_ children) to Assets/Art/Models/Arena/<name>.fbx.

blender -b Art/Source/Arena.blend --python Art/Source/export_fbx.py
"""
import os

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Art", "Models", "Arena"))
os.makedirs(OUT, exist_ok=True)

kit = bpy.data.collections["COL_Kit"]
roots = [o for o in kit.objects if o.parent is None and o.type == "MESH"]
written = []
for ob in roots:
    saved = ob.location.copy()
    ob.location = (0, 0, 0)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    for ch in ob.children:
        ch.select_set(True)
    bpy.context.view_layer.objects.active = ob
    path = os.path.join(OUT, ob.name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="STRIP",
    )
    ob.location = saved
    written.append(os.path.basename(path))

print("EXPORTED", len(written), written)
