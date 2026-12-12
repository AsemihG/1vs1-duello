"""Bake the procedural MAT_* shaders from arena_kit.py into seamless tiling PBR textures.

For each material, one 0..1 UV tile is baked with Cycles to:
  Assets/Art/Textures/Arena/T_<Name>_BaseColor.png   (sRGB)
  Assets/Art/Textures/Arena/T_<Name>_Normal.png      (tangent space, OpenGL / Unity convention)
  Assets/Art/Textures/Arena/T_<Name>_MS.png          (R = metallic, A = smoothness; URP Lit metallic map)
Then every MAT_* in the .blend is swapped for an image-based version of itself (the
procedural original is kept as PROC_*), so previews and FBX exports match Unity.

Run after arena_kit.py:
  blender -b Art/Source/Arena.blend --python Art/Source/bake_textures.py [-- <resolution>]
"""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Art", "Textures", "Arena"))
os.makedirs(OUT, exist_ok=True)
RES = int(sys.argv[sys.argv.index("--") + 1]) if "--" in sys.argv else 1024

# Flat colour materials need no textures.
SKIP = {"MAT_Glass_Dirty", "MAT_Window_Dark", "MAT_Headlight", "MAT_Taillight"}

sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.device = "CPU"
sc.cycles.samples = 4
sc.render.bake.margin = 0
sc.render.bake.use_clear = True

# Bake plane covering exactly one UV tile
me = bpy.data.meshes.new("BAKE_Plane")
me.from_pydata([(0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0)], [], [(0, 1, 2, 3)])
uv = me.uv_layers.new()
for loop, co in zip(uv.data, [(0, 0), (1, 0), (1, 1), (0, 1)]):
    loop.uv = co
plane = bpy.data.objects.new("BAKE_Plane", me)
sc.collection.objects.link(plane)
bpy.ops.object.select_all(action="DESELECT")
plane.select_set(True)
bpy.context.view_layer.objects.active = plane


def new_image(name, non_color):
    img = bpy.data.images.new(name, RES, RES, alpha=True, float_buffer=False)
    img.colorspace_settings.name = "Non-Color" if non_color else "sRGB"
    return img


def bake(mat, img, bake_type, **kw):
    nt = mat.node_tree
    node = nt.nodes.new("ShaderNodeTexImage")
    node.image = img
    nt.nodes.active = node
    for n in nt.nodes:
        n.select = False
    node.select = True
    bpy.ops.object.bake(type=bake_type, **kw)
    nt.nodes.remove(node)


def save(img, path):
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()


def bsdf_of(mat):
    return next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")


def image_material(name, base, normal, ms, metallic_const):
    """Image-based replacement that mirrors what URP Lit will do."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    t_base = nt.nodes.new("ShaderNodeTexImage")
    t_base.image = base
    nt.links.new(t_base.outputs["Color"], bsdf.inputs["Base Color"])
    t_n = nt.nodes.new("ShaderNodeTexImage")
    t_n.image = normal
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(t_n.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    t_ms = nt.nodes.new("ShaderNodeTexImage")
    t_ms.image = ms
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(t_ms.outputs["Alpha"], inv.inputs[1])
    nt.links.new(inv.outputs[0], bsdf.inputs["Roughness"])
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(t_ms.outputs["Color"], sep.inputs["Color"])
    nt.links.new(sep.outputs[0], bsdf.inputs["Metallic"])
    return m


report = {}
targets = [m for m in bpy.data.materials if m.name.startswith("MAT_") and m.name not in SKIP]
for mat in targets:
    short = mat.name[4:]
    plane.data.materials.clear()
    plane.data.materials.append(mat)
    bsdf = bsdf_of(mat)
    metallic = 0.0 if bsdf.inputs["Metallic"].is_linked else bsdf.inputs["Metallic"].default_value

    img_base = new_image(f"T_{short}_BaseColor", False)
    bake(mat, img_base, "DIFFUSE", pass_filter={"COLOR"})
    img_n = new_image(f"T_{short}_Normal", True)
    bake(mat, img_n, "NORMAL", normal_space="TANGENT")
    img_r = new_image(f"T_{short}_Rough", True)
    bake(mat, img_r, "ROUGHNESS")

    # Pack metallic (R) + smoothness (A)
    n = RES * RES * 4
    rough = [0.0] * n
    img_r.pixels.foreach_get(rough)
    ms_px = [0.0] * n
    for i in range(0, n, 4):
        ms_px[i] = metallic
        ms_px[i + 3] = 1.0 - rough[i]
    img_ms = new_image(f"T_{short}_MS", True)
    img_ms.pixels.foreach_set(ms_px)

    paths = {}
    for img, suffix in ((img_base, "BaseColor"), (img_n, "Normal"), (img_ms, "MS")):
        p = os.path.join(OUT, f"T_{short}_{suffix}.png")
        save(img, p)
        paths[suffix] = p
    bpy.data.images.remove(img_r)
    report[mat.name] = {"metallic": round(metallic, 2),
                        "smooth_avg": round(1.0 - sum(rough[0::4]) / (RES * RES), 3)}

    # Swap the procedural shader for the baked one everywhere it is used
    proc_name = "PROC_" + short
    mat.name = proc_name
    baked = image_material("MAT_" + short, img_base, img_n, img_ms, metallic)
    mat.user_remap(baked)
    mat.use_fake_user = True

bpy.data.objects.remove(plane, do_unlink=True)
bpy.data.meshes.remove(me)
bpy.ops.wm.save_mainfile()
for k, v in report.items():
    print("BAKED", k, v)
