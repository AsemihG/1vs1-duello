"""Poly Haven models (CC0, https://polyhaven.com/license) prepared for the arena.

Downloads the 1K source .blend files (checked against the MD5 published by the API), merges
parts, adds UCX collision proxies and writes:
  Assets/Art/Models/Arena/SM_*.fbx
  Assets/Art/Textures/Arena/T_PH_*_{BaseColor,Normal,MS}.png   (MS: metallic R, smoothness A)

Run: blender -b --factory-startup --disable-autoexec --python Art/Source/polyhaven_kit.py -- <download folder> [preview folder]
The download folder is a cache outside the repo. Blender coordinates: X width, Y depth
(front = -Y), Z up, pivot at the bottom centre.
"""
import hashlib
import json
import math
import os
import sys
import urllib.request

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Art"))
MODELS = os.path.join(ASSETS, "Models", "Arena")
TEXTURES = os.path.join(ASSETS, "Textures", "Arena")
ARGS = sys.argv[sys.argv.index("--") + 1:]
CACHE = os.path.abspath(ARGS[0])
PREVIEW = os.path.abspath(ARGS[1]) if len(ARGS) > 1 else None
HEADERS = {"User-Agent": "arena-asset-kit/1.0"}


def get(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers=HEADERS), timeout=90).read()


def fetch(slug):
    """Path of the 1K .blend, downloading whatever the cache does not have yet."""
    folder = os.path.join(CACHE, slug)
    blend = os.path.join(folder, f"{slug}_1k.blend")
    if os.path.exists(blend):
        return blend
    entry = json.loads(get(f"https://api.polyhaven.com/files/{slug}"))["blend"]["1k"]["blend"]
    files = list(entry.get("include", {}).items()) + [(os.path.basename(entry["url"]), entry)]
    for name, info in files:
        assert info["url"].startswith("https://dl.polyhaven.org/") and ".." not in name, name
        data = get(info["url"])
        assert hashlib.md5(data).hexdigest() == info["md5"], f"checksum mismatch: {name}"
        out = os.path.join(folder, name)
        os.makedirs(os.path.dirname(out), exist_ok=True)
        with open(out, "wb") as f:
            f.write(data)
    return blend


# ------------------------------------------------------------------ textures

def pixels(slug, stem, channel):
    folder = os.path.join(CACHE, slug, "textures")
    for ext in ("jpg", "png", "exr"):
        path = os.path.join(folder, f"{stem}_{channel}_1k.{ext}")
        if os.path.exists(path):
            img = bpy.data.images.load(path)
            img.colorspace_settings.name = "Non-Color"      # raw values, no conversion
            a = np.empty(img.size[0] * img.size[1] * 4, dtype=np.float32)
            img.pixels.foreach_get(a)
            size = tuple(img.size)
            bpy.data.images.remove(img)
            return a.reshape(-1, 4), size
    return None, None


def save(name, a, size):
    img = bpy.data.images.new(name, size[0], size[1], alpha=True)
    img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "CHANNEL_PACKED"
    img.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel())
    img.filepath_raw = os.path.join(TEXTURES, name + ".png")
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def textures(slug, stem, short):
    diff, size = pixels(slug, stem, "diff")
    diff[:, 3] = 1
    save(f"T_PH_{short}_BaseColor", diff, size)
    nor, size = pixels(slug, stem, "nor_gl")
    nor[:, 3] = 1
    save(f"T_PH_{short}_Normal", nor, size)
    rough, size = pixels(slug, stem, "rough")
    metal, msize = pixels(slug, stem, "metal")
    ms = np.ones_like(rough)
    ms[:, 0] = metal[:, 0] if metal is not None and msize == size else 0
    ms[:, 2] = 0
    ms[:, 3] = 1 - rough[:, 0]
    save(f"T_PH_{short}_MS", ms, size)


# ------------------------------------------------------------------ meshes

def floor_z(ob):
    """Height of the walking surface: the upward-facing level with the largest area."""
    area = {}
    for p in ob.data.polygons:
        if p.normal.z > 0.9:
            z = round((ob.matrix_world @ p.center).z, 2)
            area[z] = area.get(z, 0) + p.area
    return max(area, key=area.get)


def baked(ob, offset=(0, 0, 0)):
    """World-space copy of the object with its modifiers applied."""
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    me.transform(Matrix.Translation(Vector(offset)) @ ob.matrix_world)
    new = bpy.data.objects.new(ob.name + "_baked", me)
    bpy.context.scene.collection.objects.link(new)
    return new


def join(name, parts, mats):
    """mats: source material name -> MAT_PH_* name."""
    for p in parts:
        for i, m in enumerate(p.data.materials):
            mat = bpy.data.materials.get(mats[m.name]) if m.name in mats else m
            if mat is None:
                mat = m.copy()
                mat.name = mats[m.name]
            p.data.materials[i] = mat
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = ob.data.name = name
    return ob


def ucx(parent, boxes):
    """Convex proxies. box: (center, size) or (center, size, top scale x, top scale y)."""
    for i, (c, s, *taper) in enumerate(boxes):
        tx, ty = taper or (1, 1)
        v = [(c[0] + sx * s[0] / 2 * (tx if sz > 0 else 1), c[1] + sy * s[1] / 2 * (ty if sz > 0 else 1),
              c[2] + sz * s[2] / 2) for sz in (-1, 1) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        me = bpy.data.meshes.new(f"UCX_{parent.name}_{i:02d}")
        me.from_pydata(v, [], [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)])
        ob = bpy.data.objects.new(me.name, me)
        bpy.context.scene.collection.objects.link(ob)
        ob.parent = parent
        ob.hide_render = True


def export(ob):
    bpy.ops.object.select_all(action="DESELECT")
    for o in [ob, *ob.children]:
        o.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(MODELS, ob.name + ".fbx"), use_selection=True, object_types={"MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=True,
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
    c = [ob.matrix_world @ Vector(b) for b in ob.bound_box]
    lo, hi = ([round(f(v[i] for v in c), 2) for i in range(3)] for f in (min, max))
    print("KIT", ob.name, "tris", sum(len(p.vertices) - 2 for p in ob.data.polygons), "min", lo, "max", hi)


def preview(ob):
    sc = bpy.context.scene
    for o in bpy.data.objects:
        o.hide_render = o is not ob
    c = sum((Vector(b) for b in ob.bound_box), Vector()) / 8
    r = max(ob.dimensions)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 4
    sun.rotation_euler = (0.7, 0.2, 0.5)
    for o in (cam, sun):
        sc.collection.objects.link(o)
    cam.location = c + Vector((0.6, -1.5, 0.6)) * r
    cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x = sc.render.resolution_y = 640
    sc.render.resolution_percentage = 100
    if hasattr(sc.render.image_settings, "media_type"):
        sc.render.image_settings.media_type = "IMAGE"
    sc.render.image_settings.file_format = "PNG"
    sc.render.filepath = os.path.join(PREVIEW, ob.name + ".png")
    bpy.ops.render.render(write_still=True)


def simple(slug, source, name, short, boxes):
    """One model made of the named objects, standing on the ground."""
    bpy.ops.wm.open_mainfile(filepath=fetch(slug), use_scripts=False)
    textures(slug, slug, short)
    ob = join(name, [baked(bpy.data.objects[s]) for s in source], {slug: f"MAT_PH_{short}"})
    return finish(ob, boxes)


def finish(ob, boxes):
    ucx(ob, boxes)
    export(ob)
    if PREVIEW:
        preview(ob)


def fire_escape():
    slug = "modular_fire_escape"
    bpy.ops.wm.open_mainfile(filepath=fetch(slug), use_scripts=False)
    textures(slug, slug + "_01", "FireEscape_A")
    textures(slug, slug + "_02", "FireEscape_B")
    P = {k: bpy.data.objects[f"{slug}_{k}"] for k in (
        "platform_bottom", "platform_middle", "railing_bottom", "railing_middle", "platform_railing", "stairs", "ladder_bottom")}

    def low(o):
        return min((o.matrix_world @ Vector(b)).z for b in o.bound_box)

    back = 0.78                 # wall plane of the kit: moved to y = 0
    storey = P["stairs"].dimensions.z
    f1, f2 = floor_z(P["platform_bottom"]), floor_z(P["platform_middle"])
    parts = [
        baked(P["platform_bottom"], (0, -back, -f1)),
        baked(P["railing_bottom"], (0, -back, -low(P["railing_bottom"]))),
        baked(P["stairs"], (0, -back, -low(P["stairs"]))),
        baked(P["platform_middle"], (0, -back, storey - f2)),
        baked(P["railing_middle"], (0, -back, storey - low(P["railing_middle"]))),
        baked(P["platform_railing"], (0, -back, storey - low(P["platform_railing"]))),
        # Drop ladder in the railing gap, its top one metre above the lower platform
        baked(P["ladder_bottom"], (1.85 - 3.87, -back, 1.0 - 4.33)),
    ]
    ob = join("SM_FireEscape", parts, {slug + "_01": "MAT_PH_FireEscape_A", slug + "_02": "MAT_PH_FireEscape_B"})
    finish(ob, [])              # background only, out of reach: no collision


def main():
    simple("covered_car", ["covered_car"] + [f"covered_car_wheel_0{i}" for i in range(1, 5)],
           "SM_CarCovered", "CarCovered",
           [((0.04, -0.04, 0.45), (1.74, 4.30, 0.90), 0.94, 0.97), ((0.04, 0.10, 1.08), (1.50, 2.7, 0.40), 0.8, 0.6)])
    simple("concrete_road_barrier_02", ["concrete_road_barrier_02_LOD2"], "SM_BarrierConcrete", "BarrierConcrete",
           [((0, 0, 0.53), (1.56, 0.43, 1.06))])
    simple("utility_box_01", ["utility_box_01_box_low"], "SM_UtilityBox_A", "UtilityBox_A", [((0, 0, 0.56), (0.52, 0.43, 1.12))])
    simple("utility_box_02", ["utility_box_02"], "SM_UtilityBox_B", "UtilityBox_B", [((0, 0, 0.56), (0.92, 0.43, 1.12))])
    simple("rollershutter_door", ["rollershutter_door"], "SM_RollerShutter", "RollerShutter", [((0, -0.06, 1.2), (1.08, 0.12, 2.4))])
    fire_escape()


main()
