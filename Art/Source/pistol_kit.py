"""Sidearm: Poly Haven "service_pistol" (CC0) fitted to the game's pistol slot -> SM_Deagle.fbx, T_Deagle_*.

blender -b Art/Source/Weapons.blend --disable-autoexec --python Art/Source/pistol_kit.py -- <download folder>

The asset keeps the slot's contract names (SHADOW_DUEL_PLAN.md section 5): body SM_Deagle with the moving parts
SlideGroup, MagGroup and Hammer. Replaces the pistol in Weapons.blend too; weapons_kit.py only passes it through.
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
sys.path.insert(0, HERE)
import kitlib as K  # noqa: E402

SLUG, RES = "service_pistol", "2k"
CACHE = os.path.join(os.path.abspath(sys.argv[sys.argv.index("--") + 1]), SLUG)
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
TEX = os.path.join(ROOT, "Assets", "Art", "Textures", "Weapons")
HEADERS = {"User-Agent": "arena-asset-kit/1.0"}

# Source: muzzle +X, up +Z. Its grip centre (GRIP) lands on the point the gloves of hands.py close around.
SCALE = 1.10
GRIP = Vector((-0.008, 0, -0.012))
HAND = (0, -0.088, -0.072)
PARTS = {"SM_Deagle": ("pistol_a", "trigger_a"), "SlideGroup": ("slide_a",), "MagGroup": ("magazine_loaded",), "Hammer": ("hammer_a",)}
MAG_HOME = Vector((0.1, 0, 0))                              # the source shows the magazine lying next to the grip


def get(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers=HEADERS), timeout=90).read()


def fetch():
    """Download the .blend and its textures, whatever the cache does not have yet."""
    files = json.loads(get(f"https://api.polyhaven.com/files/{SLUG}"))
    entry = files["blend"][RES]["blend"]
    ao = files["AO"][RES]["jpg"]
    todo = list(entry["include"].items()) + [(os.path.basename(entry["url"]), entry), (f"textures/{SLUG}_ao_{RES}.jpg", ao)]
    for name, info in todo:
        assert info["url"].startswith("https://dl.polyhaven.org/") and ".." not in name, name
        out = os.path.join(CACHE, name)
        if os.path.exists(out):
            continue
        data = get(info["url"])
        assert hashlib.md5(data).hexdigest() == info["md5"], f"checksum mismatch: {name}"
        os.makedirs(os.path.dirname(out), exist_ok=True)
        with open(out, "wb") as f:
            f.write(data)
    return os.path.join(CACHE, os.path.basename(entry["url"]))


def pixels(channel, ext):
    img = bpy.data.images.load(os.path.join(CACHE, "textures", f"{SLUG}_{channel}_{RES}.{ext}"))
    img.colorspace_settings.name = "Non-Color"              # raw values, no conversion
    a = np.empty(img.size[0] * img.size[1] * 4, dtype=np.float32)
    img.pixels.foreach_get(a)
    size = tuple(img.size)
    bpy.data.images.remove(img)
    return a.reshape(-1, 4), size


def save(name, a, size):
    img = bpy.data.images.new(name, size[0], size[1], alpha=True)
    img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "CHANNEL_PACKED"
    img.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel())
    img.filepath_raw = os.path.join(TEX, name + ".png")
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def textures():
    base, size = pixels("diff", "jpg")
    base[:, 3] = 1
    save("T_Deagle_BaseColor", base, size)
    nor, size = pixels("nor_gl", "exr")
    nor[:, 3] = 1
    save("T_Deagle_Normal", nor, size)
    ms = np.zeros_like(nor)
    ms[:, 0] = pixels("metal", "exr")[0][:, 0]
    ms[:, 1] = pixels("ao", "jpg")[0][:, 0]
    ms[:, 3] = 1 - pixels("rough", "exr")[0][:, 0]
    save("T_Deagle_MS", ms, size)


def main():
    blend = fetch()
    textures()

    mat = bpy.data.materials["MAT_Deagle"]
    for o in [o for o in bpy.data.objects if o.name == "SM_Deagle" or o.name.startswith("Deagle_")]:
        bpy.data.objects.remove(o, do_unlink=True)
    wanted = [f"{SLUG}_{s}" for parts in PARTS.values() for s in parts]
    with bpy.data.libraries.load(blend) as (src, dst):
        dst.objects = [o for o in src.objects if o in wanted]
    for lib in list(bpy.data.libraries):                    # a listed library would stay in Weapons.blend
        bpy.data.libraries.remove(lib)
    source = {o.name: o for o in dst.objects}
    for o in dst.objects:
        bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.update()

    fit = Matrix.Translation(K.u2b(HAND)) @ Matrix.Rotation(-math.pi / 2, 4, "Z") @ Matrix.Scale(SCALE, 4) @ Matrix.Translation(-GRIP)
    dg = bpy.context.evaluated_depsgraph_get()
    out = {}
    for name, parts in PARTS.items():
        obs = []
        for s in parts:
            ob = source[f"{SLUG}_{s}"]
            me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
            me.transform(fit @ Matrix.Translation(MAG_HOME if name == "MagGroup" else Vector()) @ ob.matrix_world)
            me.materials.clear()
            me.materials.append(mat)
            new = bpy.data.objects.new(name, me)
            bpy.context.scene.collection.objects.link(new)
            obs.append(new)
        out[name] = K.join(obs, name) if len(obs) > 1 else obs[0]
    pivot = fit @ source[f"{SLUG}_hammer_a"].matrix_world.translation
    out["Hammer"].data.transform(Matrix.Translation(-pivot))
    out["Hammer"].location = pivot
    for o in source.values():
        bpy.data.objects.remove(o, do_unlink=True)

    body = out.pop("SM_Deagle")
    bpy.context.view_layer.update()
    for name, o in out.items():
        o.parent = body
        o.name = name
    print("TRIS", sum(len(p.vertices) - 2 for o in [body, *out.values()] for p in o.data.polygons))
    for o in [body, *out.values()]:
        c = [o.matrix_world @ Vector(b) for b in o.bound_box]
        print("SIZE", o.name, [(round(min(a), 4), round(max(a), 4)) for a in ([-p.x for p in c], [p.z for p in c], [-p.y for p in c])])
    K.export_fbx([body, *out.values()], os.path.join(ROOT, "Assets", "Resources", "Weapons", "SM_Deagle.fbx"))
    for name, o in out.items():
        o.name = "Deagle_" + name                           # names are unique per .blend
    for i in bpy.data.images:
        if i.name.startswith("Deagle_"):
            i.reload()
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Weapons.blend"), compress=True)


main()
