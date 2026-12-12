"""Render preview images of Arena.blend from each CAM_* camera.

blender -b Art/Source/Arena.blend --python Art/Source/render_preview.py -- <out_dir>
"""
import os
import sys

import bpy

out_dir = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(os.path.dirname(__file__), "renders")
os.makedirs(out_dir, exist_ok=True)

sc = bpy.context.scene
for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
    try:
        sc.render.engine = engine
        break
    except TypeError:
        continue
try:
    sc.eevee.taa_render_samples = 32
    sc.eevee.use_shadows = True
except AttributeError:
    pass
sc.render.resolution_percentage = 100

for cam in [o for o in bpy.data.objects if o.type == "CAMERA"]:
    sc.camera = cam
    sc.render.filepath = os.path.join(out_dir, cam.name + ".png")
    bpy.ops.render.render(write_still=True)
    print("rendered", sc.render.filepath)
