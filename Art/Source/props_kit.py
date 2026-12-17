"""Night utilities (Gölge Düellosu): SM_RoadFlare, SM_Flashbang, SM_Decoy -> Assets/Resources/Weapons/.

blender -b --python Art/Source/props_kit.py -- [nobake] [res=1024]
Original designs without brand marks or text. Origin = centre of the bottom, long axis +Z (Unity),
the size ThrowableUtility.cs gives their colliders.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kitlib as K  # noqa: E402

ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
MODELS = os.path.join(ROOT, "Assets", "Resources", "Weapons")
TEX = os.path.join(ROOT, "Assets", "Art", "Textures", "Weapons")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RES = next((int(a[4:]) for a in ARGS if a.startswith("res=")), 1024)


def mats():
    M = {}
    M["paper"] = K.material("P_FlarePaper", (0.42, 0.035, 0.025), 0.62, 0, (0.30, 0.02, 0.015), 140, bump=0.15,
                            bump_scale=500, wear=(0.55, 0.30, 0.24), wear_amount=0.35)
    M["tape"] = K.material("P_Tape", (0.78, 0.74, 0.62), 0.38, 0, (0.66, 0.62, 0.52), 200)
    M["cap"] = K.material("P_Cap", (0.018, 0.018, 0.02), 0.55, 0, (0.03, 0.03, 0.032), 250, bump=0.2, bump_scale=800)
    M["char"] = K.material("P_Char", (0.03, 0.026, 0.024), 0.95, 0, (0.08, 0.06, 0.05), 300, bump=0.6, bump_scale=900)
    M["slag"] = K.material("P_Slag", (0.55, 0.50, 0.46), 0.9, 0, (0.30, 0.22, 0.18), 400, bump=0.8, bump_scale=1200)
    M["olive"] = K.material("P_Olive", (0.095, 0.105, 0.07), 0.55, 0.15, (0.07, 0.08, 0.05), 90,
                            wear=(0.36, 0.36, 0.34), wear_amount=0.8, scratch=0.4)
    M["band"] = K.material("P_Band", (0.62, 0.48, 0.05), 0.5, 0, (0.5, 0.36, 0.03), 120,
                           wear=(0.36, 0.36, 0.34), wear_amount=0.6)
    M["steel"] = K.material("P_Steel", (0.32, 0.32, 0.33), 0.38, 1.0, (0.22, 0.22, 0.23), 150,
                            wear=(0.6, 0.6, 0.62), wear_amount=0.5)
    M["hole"] = K.material("P_Hole", (0.006, 0.006, 0.007), 0.85)
    M["poly"] = K.material("P_Polymer", (0.11, 0.115, 0.12), 0.6, 0, (0.085, 0.09, 0.095), 260, bump=0.3, bump_scale=900,
                           wear=(0.2, 0.2, 0.21), wear_amount=0.4)
    M["rubber"] = K.material("P_Rubber", (0.02, 0.02, 0.021), 0.82, 0, (0.035, 0.035, 0.037), 300, bump=0.25, bump_scale=900)
    M["led"] = K.material("P_Led", (0.9, 0.32, 0.03), 0.18, 0)
    return M


def circle(cx, cy, z, r, n=36):
    return [(cx + math.cos(2 * math.pi * i / n) * r, cy + math.sin(2 * math.pi * i / n) * r, z) for i in range(n)]


def road_flare(M):
    """Waxed paper tube, black base cap, burnt striking end (the game only shows it lit)."""
    b = K.Part()
    b.cyl(M["cap"], (0, 0, 0), (0, 0, 0.016), 0.0146, seg=28, chamfer=0.0012)
    b.cyl(M["cap"], (0, 0, 0.016), (0, 0, 0.019), 0.0150, 0.0140, seg=28)           # lip
    b.cyl(M["paper"], (0, 0, 0.018), (0, 0, 0.206), 0.0136, seg=28)
    for z0, z1 in ((0.052, 0.060), (0.150, 0.158)):                                  # reflective bands, no print
        b.cyl(M["tape"], (0, 0, z0), (0, 0, z1), 0.01375, seg=28)
    b.cyl(M["char"], (0, 0, 0.206), (0, 0, 0.219), 0.0134, 0.0118, seg=28)
    b.cyl(M["slag"], (0, 0, 0.219), (0, 0, 0.226), 0.0108, 0.0062, seg=24)
    b.cyl(M["slag"], (0, 0, 0.226), (0, 0, 0.2285), 0.0062, 0.0025, seg=20)
    # Fold-out wire stand on the base, so it can stand in the dirt
    b.tube(M["steel"], [(0, 0, 0.002), (0.004, 0, -0.012), (0.004, 0, -0.024)], 0.0011, 8)
    b.tube(M["steel"], [(0, 0, 0.002), (-0.004, 0, -0.012), (-0.004, 0, -0.024)], 0.0011, 8)
    return b.to_object("SM_RoadFlare", smooth=34)


def flashbang(M):
    """Original stun device: ventilated steel can, painted band, fuze with lever, ring and pin."""
    b = K.Part()
    b.cyl(M["steel"], (0, 0, 0), (0, 0, 0.007), 0.0250, 0.0262, seg=36, chamfer=0.0012)
    b.cyl(M["olive"], (0, 0, 0.007), (0, 0, 0.098), 0.0262, seg=36, chamfer=0.0015)
    b.cyl(M["band"], (0, 0, 0.083), (0, 0, 0.090), 0.02645, seg=36)
    # Three rings of vent slots, staggered
    for row, z in enumerate((0.026, 0.045, 0.064)):
        for i in range(8):
            a = 2 * math.pi * (i + 0.5 * (row % 2)) / 8
            r = 0.0253                                        # flush with the can: reads as an opening
            b.box(M["hole"], (math.cos(a) * r, math.sin(a) * r, z), (0.0072, 0.0022, 0.012),
                  rot=(0, 0, math.degrees(a) - 90), bevel=0.0012)
    # Fuze body
    b.cyl(M["steel"], (0, 0, 0.098), (0, 0, 0.104), 0.0150, 0.0130, seg=28)
    b.cyl(M["steel"], (0, 0, 0.104), (0, 0, 0.118), 0.0105, seg=24, chamfer=0.001)
    b.cyl(M["steel"], (0, 0, 0.118), (0, 0, 0.122), 0.0085, 0.0060, seg=24)
    # Lever (spoon) along the side
    b.box(M["olive"], (0.0178, 0, 0.1195), (0.0255, 0.012, 0.0028), rot=(0, -4, 0), bevel=0.0009)
    b.box(M["olive"], (0.0283, 0, 0.083), (0.0028, 0.012, 0.070), rot=(0, 3, 0), bevel=0.0009)
    # Pin through the fuze and the pull ring
    b.cyl(M["steel"], (-0.014, 0, 0.111), (0.010, 0, 0.111), 0.0012, seg=10)
    ring = [(-0.026 + math.cos(2 * math.pi * i / 32) * 0.011, math.sin(2 * math.pi * i / 32) * 0.004,
             0.111 + math.sin(2 * math.pi * i / 32) * 0.011) for i in range(32)]
    b.tube(M["steel"], ring, 0.0013, 10, closed=True)
    return b.to_object("SM_Flashbang", smooth=34)


def decoy(M):
    """Throwable noise maker: rubber-bumpered polymer puck, speaker grille on top, status light."""
    b = K.Part()
    b.cyl(M["poly"], (0, 0, 0), (0, 0, 0.066), 0.0375, seg=40, chamfer=0.005)
    for z in (0.012, 0.054):
        b.tube(M["rubber"], circle(0, 0, z, 0.0376, 40), 0.0026, 12, closed=True)
    b.cyl(M["hole"], (0, 0, 0.0655), (0, 0, 0.0675), 0.0255, seg=40)
    for r in (0.008, 0.0145, 0.021):
        b.tube(M["steel"], circle(0, 0, 0.0676, r, 40), 0.0014, 8, closed=True)
    b.cyl(M["steel"], (0, 0, 0.066), (0, 0, 0.0705), 0.0035, seg=16, chamfer=0.0008)   # centre cap
    for i in range(4):                                                                  # grille spokes
        a = math.pi * i / 4
        b.box(M["steel"], (0, 0, 0.0676), (0.044, 0.0022, 0.0016), rot=(0, 0, math.degrees(a)))
    b.cyl(M["led"], (0.029, 0.0, 0.064), (0.029, 0.0, 0.0695), 0.0032, 0.0022, seg=14)
    b.cyl(M["rubber"], (-0.022, 0.022, 0.064), (-0.022, 0.022, 0.082), 0.0022, 0.0014, seg=10)  # short antenna
    return b.to_object("SM_Decoy", smooth=34)


def main():
    K.reset()
    M = mats()
    items = {"RoadFlare": road_flare(M), "Flashbang": flashbang(M), "Decoy": decoy(M)}
    for i, ob in enumerate(items.values()):                  # apart, so bakes do not shade each other
        ob.location.x += 0.6 * i
    bpy.context.view_layer.update()
    prev = os.environ.get("KIT_PREVIEW")
    for name, ob in items.items():
        for o in items.values():
            o.hide_render = o is not ob
        if "nobake" not in ARGS:
            K.unwrap([ob])
            K.bake_set([ob], name, TEX, RES)
        x = ob.location.x
        ob.location.x = 0
        bpy.context.view_layer.update()
        if "nobake" not in ARGS:
            K.export_fbx([ob], os.path.join(MODELS, ob.name + ".fbx"))
        print("TRIS", name, sum(len(p.vertices) - 2 for p in ob.data.polygons))
        if prev:
            t = {"RoadFlare": (0, 0, 0.11), "Flashbang": (0, 0, 0.06), "Decoy": (0, 0, 0.035)}[name]
            d = {"RoadFlare": 0.42, "Flashbang": 0.28, "Decoy": 0.22}[name]
            K.preview(f"{prev}/p_{name}.png", (d * 0.75, d * 0.5, t[2] + d * 0.55), t, res=(1000, 800))
        ob.location.x = x
    for o in items.values():
        o.hide_render = False
    if "nobake" not in ARGS:
        for o in [o for o in bpy.data.objects if o.name.startswith("PREV_")]:
            bpy.data.objects.remove(o, do_unlink=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Props.blend"), compress=True)


main()
