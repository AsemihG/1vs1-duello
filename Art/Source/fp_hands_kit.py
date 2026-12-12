"""First-person arms: one mesh per grip, origin = weapon rig origin (Assets/Resources/Weapons/SM_FP_*.fbx).

blender -b Art/Source/Weapons.blend --python Art/Source/fp_hands_kit.py [-- nobake] [res=2048]
"""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import hands as H  # noqa: E402
import kitlib as K  # noqa: E402

ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RES = next((int(a[4:]) for a in ARGS if a.startswith("res=")), 2048)
weapons = {n: [o for o in bpy.data.objects if o.name == n or (o.parent and o.parent.name == n)]
           for n in ("SM_AK47", "SM_Deagle", "SM_Karambit")}
for obs in weapons.values():
    for o in obs:
        o.hide_render = True
M = H.glove_materials()
fp = {}
for tag, g in H.GRIPS.items():
    fp[tag] = K.join(H.hand_parts(g, tag, M), "SM_FP_" + tag)
    print("TRIS", tag, sum(len(p.vertices) - 2 for p in fp[tag].data.polygons), "WRIST", tuple(round(c, 4) for c in H.wrist(g)))
if "nobake" not in ARGS:
    obs = list(fp.values())
    # Bake with the hands apart: in place they overlap and would darken each other.
    for i, o in enumerate(obs):
        o.location = (i * 2.0, 0, 0)
    K.unwrap(obs, 0.003)
    K.bake_set(obs, "FPHands", os.path.join(ROOT, "Assets", "Art", "Textures", "Weapons"), RES)
    for o in obs:
        o.location = (0, 0, 0)
        K.export_fbx([o], os.path.join(ROOT, "Assets", "Resources", "Weapons", o.name + ".fbx"))
prev = os.environ.get("KIT_PREVIEW")
if prev:
    for w, tags, rig in (("SM_AK47", ("AK_R", "AK_L"), (0.27, -0.24, 0.44)), ("SM_Deagle", ("DG_R", "DG_L"), (0.25, -0.24, 0.46)),
                         ("SM_Karambit", ("KN_R",), (0.28, -0.22, 0.42))):
        for n, obs in weapons.items():
            for o in obs:
                o.hide_render = n != w
        for t, o in fp.items():
            o.hide_render = t not in tags
        eye = tuple(-c for c in rig)
        K.preview(f"{prev}/fp_{w}.png", eye, (eye[0], eye[1], eye[2] + 1), fov=75)
        K.preview(f"{prev}/fps_{w}.png", (-0.75, 0.10, 0.25), (0, -0.05, 0.02), lens=50, res=(1100, 700))
        K.preview(f"{prev}/fpr_{w}.png", (0.75, 0.10, 0.25), (0, -0.05, 0.02), lens=50, res=(1100, 700))
