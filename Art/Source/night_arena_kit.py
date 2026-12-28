"""Night arena props (Gölge Düellosu): SM_FloodlightTower, SM_GeneratorBox,
SM_MetalBarrel, SM_WallLamp, SM_WarningBeacon.

blender -b Art/Source/Arena.blend --python Art/Source/night_arena_kit.py
Adds the night arena assets to COL_Kit of Arena.blend (replacing older versions), exports them to
Assets/Art/Models/Arena/ and saves the file. They reuse the arena's tiling materials, so no new
textures are baked. Original designs.

- SM_FloodlightTower: child LampGlass becomes a BreakableFloodlight on import (shoot it out, goes
  dark in a blackout). The lamp faces -Y in Blender (+Z in Unity after export).
- SM_GeneratorBox: child StatusLamp blinks red during a blackout (ArenaLightingController.cs).
- SM_WallLamp: child WallLampGlass becomes a BreakableLight (warm amber sconce at night, shootable,
  off in a blackout). Mounts flush at Y=0, projects toward -Y (+Z in Unity).
- SM_WarningBeacon: child WarningLamp pulses red at night and flashes fast during a blackout.
- SM_MetalBarrel: 200L ribbed steel oil drum, pivot at bottom center.
"""
import math
import os
import sys

import bpy
from mathutils import Euler, Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import arena_kit as A  # noqa: E402

OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Art", "Models", "Arena"))

# Tile sizes the arena materials were built with (arena_kit.build_materials).
A.TILE.update({"MAT_Steel_Galvanized": 1.0, "MAT_Steel_Dark": 1.0, "MAT_Steel_BluePaint": 2.0,
               "MAT_Sandstone_Trim": 2.0, "MAT_Rust": 1.0, "MAT_Headlight": 1.0, "MAT_Taillight": 1.0,
               "MAT_Rubber": 1.0})


def mats():
    m = bpy.data.materials
    return {"galv": m["MAT_Steel_Galvanized"], "dark": m["MAT_Steel_Dark"], "blue": m["MAT_Steel_BluePaint"],
            "trim": m["MAT_Sandstone_Trim"], "rust": m["MAT_Rust"], "lamp": m["MAT_Headlight"],
            "red": m["MAT_Taillight"], "rubber": m["MAT_Rubber"]}


def child(b, coll, parent, bevel=0.0):
    """Separate part with its pivot at its own centre (the game finds it by name)."""
    ob = b.finish(coll, bevel=bevel)
    co = [v.co for v in ob.data.vertices]
    c = Vector([(min(v[i] for v in co) + max(v[i] for v in co)) / 2 for i in range(3)])
    ob.data.transform(Matrix.Translation(-c))
    ob.parent = parent
    ob.location = c
    return ob


def floodlight_tower(M, coll):
    b = A.Builder("SM_FloodlightTower", [M["galv"], M["dark"], M["trim"]])
    H = 7.4
    b.box(M["trim"], (0, 0, 0.175), (0.9, 0.9, 0.35))                     # concrete footing
    b.box(M["dark"], (0, 0, 0.37), (0.52, 0.52, 0.04))                    # base plate
    for x in (-0.2, 0.2):
        for y in (-0.2, 0.2):
            b.cylinder(M["dark"], (x, y, 0.41), 0.022, 0.05, segments=8)  # anchor nuts
    b.cylinder(M["galv"], (0, 0, 0.39 + (H - 0.39) / 2), 0.115, H - 0.39, segments=16, radius2=0.085)
    b.box(M["dark"], (0, 0.14, 1.45), (0.26, 0.14, 0.36))                 # junction box
    b.cylinder(M["dark"], (0, 0.14, 0.88), 0.022, 0.78, segments=8)       # conduit to the box
    for z in [1.9 + 0.38 * i for i in range(14)]:                          # climbing pegs
        side = 1 if int((z - 1.9) / 0.38) % 2 else -1
        b.cylinder(M["dark"], (side * 0.17, 0, z), 0.014, 0.16, segments=6, rot=(0, 90, 0))
    b.box(M["galv"], (0, 0, H + 0.04), (2.0, 0.12, 0.12))                 # crossbar
    b.box(M["dark"], (0, -0.04, H - 0.18), (0.08, 0.08, 0.45), rot=(-28, 0, 0))   # brace

    # Lamp head: housing tilted 32 degrees down toward -Y, cooling fins behind it.
    head = Vector((0, -0.26, H + 0.42))
    R = Euler((math.radians(32), 0, 0)).to_matrix()
    b.box(M["dark"], tuple(head), (1.62, 0.34, 0.72), rot=(32, 0, 0))
    b.box(M["galv"], tuple(head + R @ Vector((0, -0.19, 0))), (1.68, 0.05, 0.78), rot=(32, 0, 0))   # bezel
    for i in range(7):
        x = -0.66 + i * 0.22
        b.box(M["dark"], tuple(head + R @ Vector((x, 0.22, 0))), (0.03, 0.12, 0.62), rot=(32, 0, 0))
    for x in (-0.86, 0.86):                                                # yoke to the crossbar
        b.box(M["galv"], (x, -0.12, H + 0.25), (0.06, 0.14, 0.5))
    tower = b.finish(coll, bevel=0.012)
    A.weight_normals(tower)

    g = A.Builder("LampGlass", [M["lamp"]])
    g.box(M["lamp"], tuple(head + R @ Vector((0, -0.205, 0))), (1.46, 0.035, 0.58), rot=(32, 0, 0))
    child(g, coll, tower, bevel=0.006)

    A.add_ucx(tower, coll, [((0, 0, 0.175), (0.9, 0.9, 0.35), (0, 0, 0)),
                            ((0, 0, 0.35 + H / 2), (0.24, 0.24, H), (0, 0, 0)),
                            ((0, 0, H + 0.04), (2.0, 0.12, 0.12), (0, 0, 0))])
    return tower


def generator_box(M, coll):
    """Weathered site generator / transformer cabinet; front (-Y) faces the arena."""
    b = A.Builder("SM_GeneratorBox", [M["blue"], M["dark"], M["galv"], M["rust"]])
    for y in (-0.38, 0.38):                                                # skid rails
        b.box(M["dark"], (0, y, 0.06), (1.72, 0.12, 0.12))
    b.box(M["blue"], (0, 0, 0.12 + 0.56), (1.5, 0.95, 1.12))
    b.box(M["dark"], (0, 0, 1.27), (1.6, 1.05, 0.06))                     # roof
    for i in range(7):                                                     # intake louvres
        b.box(M["dark"], (-0.36, -0.49, 0.38 + i * 0.09), (0.62, 0.05, 0.035), rot=(35, 0, 0))
    b.box(M["dark"], (-0.36, -0.478, 0.65), (0.7, 0.02, 0.7))             # louvre frame
    b.box(M["galv"], (0.4, -0.485, 0.72), (0.5, 0.03, 0.66))               # panel door
    b.box(M["dark"], (0.2, -0.51, 0.72), (0.03, 0.03, 0.16))               # handle
    for z in (0.5, 0.94):
        b.box(M["dark"], (0.66, -0.5, z), (0.03, 0.04, 0.09))              # hinges
    b.box(M["rust"], (0, -0.48, 0.16), (1.5, 0.02, 0.08))                  # rusted kick strip
    b.cylinder(M["dark"], (-0.5, 0.3, 1.55), 0.055, 0.6, segments=12)      # exhaust stack
    b.cylinder(M["rust"], (-0.5, 0.3, 1.87), 0.07, 0.06, segments=12)
    b.cylinder(M["rubber"], (0.5, 0.48 + 0.25, 0.3), 0.035, 0.5, segments=8, rot=(90, 0, 0))  # cable out the back
    gen = b.finish(coll, bevel=0.01)
    A.weight_normals(gen)

    s = A.Builder("StatusLamp", [M["red"]])
    s.cylinder(M["red"], (0.4, -0.51, 1.13), 0.035, 0.04, segments=12, rot=(90, 0, 0))
    child(s, coll, gen)

    A.add_ucx(gen, coll, [((0, 0, 0.65), (1.6, 1.0, 1.3), (0, 0, 0))])
    return gen


def metal_barrel(M, coll):
    """200L ribbed industrial steel drum, pivot at bottom center."""
    b = A.Builder("SM_MetalBarrel", [M["blue"], M["dark"], M["rust"], M["galv"]])
    b.cylinder(M["blue"], (0, 0, 0.44), 0.285, 0.85, segments=20)            # drum shell
    b.cylinder(M["rust"], (0, 0, 0.09), 0.289, 0.11, segments=20)            # weathered rust band
    b.torus(M["rust"], (0, 0, 0.016), 0.288, 0.016, seg=20, ring=8)          # bottom chime
    b.torus(M["dark"], (0, 0, 0.865), 0.288, 0.015, seg=20, ring=8)          # top chime lip
    b.torus(M["dark"], (0, 0, 0.30), 0.288, 0.014, height_scale=1.35, seg=20, ring=8)  # lower rib
    b.torus(M["dark"], (0, 0, 0.58), 0.288, 0.014, height_scale=1.35, seg=20, ring=8)  # upper rib
    b.cylinder(M["dark"], (0, 0, 0.855), 0.275, 0.014, segments=20)          # recessed lid
    b.cylinder(M["galv"], (0.14, 0.04, 0.873), 0.032, 0.022, segments=10)    # 2" fill bung
    b.cylinder(M["galv"], (-0.14, -0.04, 0.871), 0.018, 0.018, segments=8)   # vent bung
    barrel = b.finish(coll, bevel=0.0)
    A.weight_normals(barrel)
    A.add_ucx(barrel, coll, [((0, 0, 0.44), (0.59, 0.59, 0.88), (0, 0, 0))])
    return barrel


def wall_lamp(M, coll):
    """Industrial hooded bulkhead wall light; backplate sits on Y=0, projects toward -Y (+Z Unity)."""
    b = A.Builder("SM_WallLamp", [M["dark"], M["galv"], M["rust"]])
    b.box(M["dark"], (0, -0.015, 0), (0.28, 0.03, 0.32))                     # wall backplate
    for x in (-0.11, 0.11):
        for z in (-0.12, 0.12):
            b.cylinder(M["galv"], (x, -0.035, z), 0.012, 0.016, segments=6, rot=(90, 0, 0))
    b.cylinder(M["galv"], (0, -0.025, 0.36), 0.016, 0.44, segments=8)        # upper conduit
    b.box(M["dark"], (0, -0.035, 0.17), (0.07, 0.05, 0.07))                  # conduit junction
    b.box(M["dark"], (0, -0.09, 0.01), (0.16, 0.15, 0.12))                   # bracket neck

    # Angled housing & glare visor tilted 24 deg downward toward -Y
    head = Vector((0, -0.22, 0.0))
    R = Euler((math.radians(24), 0, 0)).to_matrix()
    b.box(M["dark"], tuple(head), (0.42, 0.22, 0.17), rot=(24, 0, 0))
    b.box(M["galv"], tuple(head + R @ Vector((0, -0.10, 0.095))), (0.45, 0.18, 0.022), rot=(24, 0, 0))  # hood visor
    for x in (-0.14, 0.0, 0.14):                                             # protective wire cage ribs
        b.box(M["dark"], tuple(head + R @ Vector((x, -0.135, -0.005))), (0.012, 0.012, 0.15), rot=(24, 0, 0))
    b.box(M["dark"], tuple(head + R @ Vector((0, -0.138, -0.005))), (0.40, 0.012, 0.012), rot=(24, 0, 0))

    lamp = b.finish(coll, bevel=0.006)
    A.weight_normals(lamp)

    g = A.Builder("WallLampGlass", [M["lamp"]])
    g.box(M["lamp"], tuple(head + R @ Vector((0, -0.115, -0.005))), (0.35, 0.03, 0.12), rot=(24, 0, 0))
    child(g, coll, lamp, bevel=0.004)

    A.add_ucx(lamp, coll, [((0, -0.15, 0.02), (0.44, 0.32, 0.32), (0, 0, 0))])
    return lamp


def warning_beacon(M, coll):
    """Caged red industrial warning beacon; backplate on Y=0, projects toward -Y (+Z Unity)."""
    b = A.Builder("SM_WarningBeacon", [M["dark"], M["galv"], M["rust"]])
    b.box(M["dark"], (0, -0.015, 0), (0.16, 0.03, 0.24))                     # wall/pillar mount plate
    for z in (-0.08, 0.08):
        for x in (-0.055, 0.055):
            b.cylinder(M["galv"], (x, -0.033, z), 0.009, 0.014, segments=6, rot=(90, 0, 0))
    b.box(M["dark"], (0, -0.12, -0.045), (0.055, 0.23, 0.045))               # horizontal arm
    b.box(M["dark"], (0, -0.09, 0.035), (0.035, 0.17, 0.03), rot=(-36, 0, 0))  # diagonal brace
    b.cylinder(M["dark"], (0, -0.22, 0.005), 0.082, 0.075, segments=14)      # beacon base collar
    b.cylinder(M["galv"], (0, -0.22, 0.048), 0.090, 0.018, segments=14)      # collar flange
    for ang in (0, 90, 180, 270):                                            # protective steel cage ribs
        r = math.radians(ang + 45)
        b.cylinder(M["dark"], (0.082 * math.cos(r), -0.22 + 0.082 * math.sin(r), 0.145), 0.008, 0.19, segments=6)
    b.torus(M["dark"], (0, -0.22, 0.145), 0.084, 0.008, seg=16, ring=6)      # middle guard ring
    b.cylinder(M["dark"], (0, -0.22, 0.242), 0.086, 0.022, segments=14)      # top weather cap

    beacon = b.finish(coll, bevel=0.005)
    A.weight_normals(beacon)

    w = A.Builder("WarningLamp", [M["red"]])
    w.cylinder(M["red"], (0, -0.22, 0.13), 0.062, 0.14, segments=14)
    w.cylinder(M["red"], (0, -0.22, 0.21), 0.062, 0.028, segments=14, radius2=0.036)
    child(w, coll, beacon)

    A.add_ucx(beacon, coll, [((0, -0.15, 0.08), (0.20, 0.30, 0.36), (0, 0, 0))])
    return beacon


def export(ob):
    saved = ob.location.copy()
    ob.location = (0, 0, 0)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    for ch in ob.children:
        ch.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, ob.name + ".fbx"), use_selection=True, object_types={"MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=True,
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
    ob.location = saved


def main():
    for name in ("SM_FloodlightTower", "SM_GeneratorBox", "SM_MetalBarrel", "SM_WallLamp", "SM_WarningBeacon"):
        old = bpy.data.objects.get(name)
        if old:
            for o in list(old.children) + [old]:
                bpy.data.objects.remove(o, do_unlink=True)
    M = mats()
    coll = bpy.data.collections["COL_Kit"]
    obs = [floodlight_tower(M, coll), generator_box(M, coll),
           metal_barrel(M, coll), wall_lamp(M, coll), warning_beacon(M, coll)]
    for ob in obs:
        export(ob)
        print("TRIS", ob.name, sum(len(p.vertices) - 2 for o in [ob] + [c for c in ob.children if not c.name.startswith("UCX_")]
                                   for p in o.data.polygons))
    # Shelf position next to the other kit pieces.
    x = max((o.location.x + o.dimensions.x for o in coll.objects if o.parent is None and o not in obs), default=0) + 2
    for ob in obs:
        ob.location = (x, 60, 0)
        x += max(ob.dimensions.x, 1.0) + 2
    prev = os.environ.get("KIT_PREVIEW")
    if prev:
        for o in bpy.data.objects:
            o.hide_render = o not in obs and o.parent not in obs
        for ob in obs:
            p = ob.location
            for o in obs:
                o.hide_render = o is not ob
                for c in o.children:
                    c.hide_render = o is not ob or c.name.startswith("UCX_")
            sc = bpy.context.scene
            cam = bpy.data.objects.new("PREV_Cam", bpy.data.cameras.new("PREV_Cam"))
            sc.collection.objects.link(cam)
            if ob.name == "SM_FloodlightTower":
                h, d = 8.2, 7.5
            elif ob.name == "SM_GeneratorBox":
                h, d = 1.6, 3.4
            elif ob.name == "SM_MetalBarrel":
                h, d = 0.9, 1.8
            else:
                h, d = 0.3, 1.0
            cam.location = p + Vector((d * 0.55, -d, h * 0.6))
            cam.rotation_euler = (p + Vector((0, 0, h * 0.35)) - cam.location).to_track_quat("-Z", "Y").to_euler()
            sc.camera = cam
            sc.render.engine = "BLENDER_EEVEE"
            sc.render.resolution_x, sc.render.resolution_y = 900, 1100 if h > 2 else 700
            sc.render.filepath = os.path.join(prev, f"n_{ob.name}.png")
            bpy.ops.render.render(write_still=True)
            bpy.data.objects.remove(cam)
        for o in bpy.data.objects:
            o.hide_render = o.name.startswith("UCX_")
    bpy.ops.wm.save_mainfile()


main()
