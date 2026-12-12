"""Arena kit for 1vs1-duello, built in Blender (5.x).

Creates every arena mesh as a real asset in Arena.blend:
  COL_Kit      one object per asset, pivot at bottom center, at the world origin
  COL_Preview  linked copies placed from Assets/Art/Data/arena_layout.json

Conventions
  * 1 Blender unit = 1 m. Blender X = Unity X, Blender Y = Unity Z, Blender Z = Unity Y.
  * UVs are box-projected in meters divided by each material's tile size,
    so tileable textures repeat at a constant texel density in Unity.
  * Child meshes named UCX_<asset>_N are convex collision proxies.

Run headless:
  blender -b Art/Source/Arena.blend --python Art/Source/arena_kit.py
"""
import json
import math
import os
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
LAYOUT = os.path.join(ROOT, "Assets", "Art", "Data", "arena_layout.json")

# --------------------------------------------------------------------------- scene

def reset_scene():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.collections,
                 bpy.data.lights, bpy.data.cameras, bpy.data.worlds, bpy.data.images):
        for block in list(coll):
            coll.remove(block)


def collection(name, parent=None):
    c = bpy.data.collections.new(name)
    (parent or bpy.context.scene.collection).children.link(c)
    return c


# --------------------------------------------------------------------------- materials
# Tile size (m) that one 0..1 UV span covers, per material.
TILE = {}


def principled(name, tile, build):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    uv = nt.nodes.new("ShaderNodeTexCoord")
    build(nt, bsdf, uv.outputs["UV"])
    TILE[name] = tile
    return m


def ramp(nt, fac, c0, c1, p0=0.3, p1=0.7):
    r = nt.nodes.new("ShaderNodeValToRGB")
    r.color_ramp.elements[0].position = p0
    r.color_ramp.elements[0].color = (*c0, 1)
    r.color_ramp.elements[1].position = p1
    r.color_ramp.elements[1].color = (*c1, 1)
    nt.links.new(fac, r.inputs["Fac"])
    return r.outputs["Color"]


_SEED = [0]


def _math(nt, op, a, b=None):
    m = nt.nodes.new("ShaderNodeMath")
    m.operation = op
    for i, v in enumerate((a, b)):
        if v is None:
            continue
        if isinstance(v, (int, float)):
            m.inputs[i].default_value = v
        else:
            nt.links.new(v, m.inputs[i])
    return m.outputs[0]


def noise(nt, uv, scale, detail=6.0, rough=0.55, aniso=(1.0, 1.0)):
    """Noise that tiles exactly every 1.0 in U and V.

    UV is wrapped onto a 4D torus: (Ru cos 2pi u, Ru sin 2pi u, Rv cos 2pi v) + W = Rv sin 2pi v,
    so a baked 0..1 square repeats with no seams. `scale` ~ features per tile.
    """
    _SEED[0] += 1
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(uv, sep.inputs[0])
    ru = scale * aniso[0] / (2 * math.pi)
    rv = scale * aniso[1] / (2 * math.pi)
    au = _math(nt, "MULTIPLY", sep.outputs[0], 2 * math.pi)
    av = _math(nt, "MULTIPLY", sep.outputs[1], 2 * math.pi)
    comb = nt.nodes.new("ShaderNodeCombineXYZ")
    off = _SEED[0] * 7.31
    nt.links.new(_math(nt, "ADD", _math(nt, "MULTIPLY", _math(nt, "COSINE", au), ru), off), comb.inputs[0])
    nt.links.new(_math(nt, "MULTIPLY", _math(nt, "SINE", au), ru), comb.inputs[1])
    nt.links.new(_math(nt, "MULTIPLY", _math(nt, "COSINE", av), rv), comb.inputs[2])
    n = nt.nodes.new("ShaderNodeTexNoise")
    n.noise_dimensions = "4D"
    n.inputs["Scale"].default_value = 1.0
    n.inputs["Detail"].default_value = detail
    n.inputs["Roughness"].default_value = rough
    nt.links.new(comb.outputs[0], n.inputs["Vector"])
    nt.links.new(_math(nt, "MULTIPLY", _math(nt, "SINE", av), rv), n.inputs["W"])
    return n.outputs["Fac"]


def mix(nt, a, b, fac, blend="MIX"):
    m = nt.nodes.new("ShaderNodeMix")
    m.data_type = "RGBA"
    m.blend_type = blend
    if isinstance(fac, float):
        m.inputs["Factor"].default_value = fac
    else:
        nt.links.new(fac, m.inputs["Factor"])
    for sock, val in ((m.inputs[6], a), (m.inputs[7], b)):
        if isinstance(val, tuple):
            sock.default_value = (*val, 1)
        else:
            nt.links.new(val, sock)
    return m.outputs[2]


def bump(nt, bsdf, height, strength, dist=0.02):
    b = nt.nodes.new("ShaderNodeBump")
    b.inputs["Strength"].default_value = strength
    b.inputs["Distance"].default_value = dist
    nt.links.new(height, b.inputs["Height"])
    nt.links.new(b.outputs["Normal"], bsdf.inputs["Normal"])


def set_rm(bsdf, rough, metal=0.0):
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal


def build_materials():
    M = {}

    def ground(nt, bsdf, uv):
        big = noise(nt, uv, 2.5, 4)
        fine = noise(nt, uv, 40.0, 8, 0.7)
        base = ramp(nt, big, (0.17, 0.13, 0.09), (0.30, 0.23, 0.16))
        pebbles = ramp(nt, fine, (0.12, 0.09, 0.06), (0.36, 0.30, 0.22), 0.45, 0.62)
        col = mix(nt, base, pebbles, 0.35, "OVERLAY")
        moss = ramp(nt, noise(nt, uv, 5.0, 3), (0, 0, 0), (1, 1, 1), 0.62, 0.72)
        col = mix(nt, col, (0.10, 0.12, 0.05), moss)
        nt.links.new(col, bsdf.inputs["Base Color"])
        set_rm(bsdf, 0.92)
        bump(nt, bsdf, fine, 0.45)
    M["ground"] = principled("MAT_Ground_Dirt", 4.0, ground)

    def sandstone(nt, bsdf, uv):
        br = nt.nodes.new("ShaderNodeTexBrick")
        br.offset = 0.5
        br.inputs["Scale"].default_value = 1.0
        br.inputs["Mortar Size"].default_value = 0.012
        br.inputs["Brick Width"].default_value = 0.5   # 2 m tile -> 1.0 m blocks
        br.inputs["Row Height"].default_value = 0.25   # 0.5 m courses; 4 rows keep the offset pattern periodic
        br.inputs["Bias"].default_value = -1.0         # per-brick hash isn't periodic; vary with tiling noise instead
        br.inputs["Color1"].default_value = (0.46, 0.34, 0.22, 1)
        br.inputs["Color2"].default_value = (0.38, 0.28, 0.18, 1)
        br.inputs["Mortar"].default_value = (0.24, 0.19, 0.14, 1)
        nt.links.new(uv, br.inputs["Vector"])
        grain = noise(nt, uv, 30.0, 8, 0.65)
        col = mix(nt, br.outputs["Color"], ramp(nt, grain, (0.5, 0.45, 0.4), (0.9, 0.85, 0.8)), 0.4, "MULTIPLY")
        dirt = ramp(nt, noise(nt, uv, 3.0, 4), (1, 1, 1), (0.6, 0.55, 0.5), 0.4, 0.75)
        col = mix(nt, col, dirt, 0.6, "MULTIPLY")
        nt.links.new(col, bsdf.inputs["Base Color"])
        set_rm(bsdf, 0.86)
        h = mix(nt, br.outputs["Fac"], grain, 0.3)
        bump(nt, bsdf, h, 0.6, 0.03)
    M["sandstone"] = principled("MAT_Sandstone_Blocks", 2.0, sandstone)

    def trim(nt, bsdf, uv):
        g = noise(nt, uv, 18.0, 8, 0.6)
        col = ramp(nt, g, (0.30, 0.24, 0.17), (0.42, 0.33, 0.24))
        nt.links.new(col, bsdf.inputs["Base Color"])
        set_rm(bsdf, 0.8)
        bump(nt, bsdf, g, 0.4)
    M["trim"] = principled("MAT_Sandstone_Trim", 2.0, trim)

    def wood(nt, bsdf, uv):
        streaks = noise(nt, uv, 3.0, 8, 0.6, aniso=(1.0, 22.0))   # grain runs along U
        blotch = noise(nt, uv, 2.0, 3)
        col = ramp(nt, streaks, (0.16, 0.085, 0.035), (0.34, 0.19, 0.08))
        col = mix(nt, col, ramp(nt, blotch, (0.75, 0.75, 0.75), (1, 1, 1)), 0.6, "MULTIPLY")
        nt.links.new(col, bsdf.inputs["Base Color"])
        set_rm(bsdf, 0.78)
        bump(nt, bsdf, streaks, 0.2)
    M["wood"] = principled("MAT_Wood_Planks", 1.0, wood)

    def wood_frame(nt, bsdf, uv):
        g = noise(nt, uv, 9.0, 6)
        col = ramp(nt, g, (0.09, 0.05, 0.02), (0.17, 0.09, 0.04))
        nt.links.new(col, bsdf.inputs["Base Color"])
        set_rm(bsdf, 0.75)
        bump(nt, bsdf, g, 0.3)
    M["wood_frame"] = principled("MAT_Wood_Frame", 1.0, wood_frame)

    def steel_paint(nt, bsdf, uv):
        scratches = noise(nt, uv, 60.0, 10, 0.75)
        wear = ramp(nt, noise(nt, uv, 6.0, 6), (0, 0, 0), (1, 1, 1), 0.66, 0.74)
        paint = ramp(nt, scratches, (0.025, 0.07, 0.17), (0.045, 0.11, 0.26))
        col = mix(nt, paint, (0.30, 0.20, 0.13), wear)
        nt.links.new(col, bsdf.inputs["Base Color"])
        rough = mix(nt, (0.45, 0.45, 0.45), (0.8, 0.8, 0.8), wear)
        nt.links.new(rough, bsdf.inputs["Roughness"])
        bsdf.inputs["Metallic"].default_value = 0.35
        bump(nt, bsdf, scratches, 0.15)
    M["steel_blue"] = principled("MAT_Steel_BluePaint", 2.0, steel_paint)

    def steel_dark(nt, bsdf, uv):
        g = noise(nt, uv, 25.0, 8)
        col = ramp(nt, g, (0.06, 0.07, 0.08), (0.16, 0.17, 0.19))
        nt.links.new(col, bsdf.inputs["Base Color"])
        set_rm(bsdf, 0.55, 0.85)
    M["steel_dark"] = principled("MAT_Steel_Dark", 1.0, steel_dark)

    def galvanized(nt, bsdf, uv):
        g = noise(nt, uv, 40.0, 8)
        col = ramp(nt, g, (0.45, 0.47, 0.50), (0.65, 0.67, 0.70))
        nt.links.new(col, bsdf.inputs["Base Color"])
        set_rm(bsdf, 0.35, 1.0)
    M["galvanized"] = principled("MAT_Steel_Galvanized", 1.0, galvanized)

    def rubber(nt, bsdf, uv):
        g = noise(nt, uv, 30.0, 6)
        col = ramp(nt, g, (0.03, 0.03, 0.03), (0.09, 0.085, 0.08))
        nt.links.new(col, bsdf.inputs["Base Color"])
        set_rm(bsdf, 0.9)
        bump(nt, bsdf, g, 0.3)
    M["rubber"] = principled("MAT_Rubber", 1.0, rubber)

    def car_paint(nt, bsdf, uv):
        rust = ramp(nt, noise(nt, uv, 3.5, 8, 0.65), (0, 0, 0), (1, 1, 1), 0.55, 0.68)
        col = mix(nt, (0.28, 0.045, 0.03), (0.17, 0.07, 0.03), rust)
        nt.links.new(col, bsdf.inputs["Base Color"])
        rough = mix(nt, (0.35, 0.35, 0.35), (0.9, 0.9, 0.9), rust)
        nt.links.new(rough, bsdf.inputs["Roughness"])
        bsdf.inputs["Metallic"].default_value = 0.3
    M["car_paint"] = principled("MAT_Car_PaintRust", 2.0, car_paint)

    def rust(nt, bsdf, uv):
        g = noise(nt, uv, 14.0, 8, 0.7)
        col = ramp(nt, g, (0.22, 0.11, 0.05), (0.45, 0.25, 0.10))
        nt.links.new(col, bsdf.inputs["Base Color"])
        set_rm(bsdf, 0.9, 0.2)
        bump(nt, bsdf, g, 0.5)
    M["rust"] = principled("MAT_Rust", 1.0, rust)

    def glass(nt, bsdf, uv):
        bsdf.inputs["Base Color"].default_value = (0.25, 0.32, 0.34, 1)
        bsdf.inputs["Alpha"].default_value = 0.35
        set_rm(bsdf, 0.15, 0.0)
    M["glass"] = principled("MAT_Glass_Dirty", 1.0, glass)

    def flat(color, rough):
        def build(nt, bsdf, uv):
            bsdf.inputs["Base Color"].default_value = (*color, 1)
            set_rm(bsdf, rough, 0.0)
        return build
    M["headlight"] = principled("MAT_Headlight", 1.0, flat((0.75, 0.72, 0.58), 0.15))
    M["taillight"] = principled("MAT_Taillight", 1.0, flat((0.52, 0.02, 0.015), 0.2))

    def plaster(nt, bsdf, uv):
        g = noise(nt, uv, 4.0, 6)
        f = noise(nt, uv, 35.0, 8)
        col = ramp(nt, g, (0.34, 0.27, 0.19), (0.47, 0.38, 0.27))
        col = mix(nt, col, ramp(nt, f, (0.8, 0.8, 0.8), (1, 1, 1)), 0.5, "MULTIPLY")
        nt.links.new(col, bsdf.inputs["Base Color"])
        set_rm(bsdf, 0.9)
        bump(nt, bsdf, f, 0.35)
    M["plaster"] = principled("MAT_Plaster_Sand", 4.0, plaster)

    def window(nt, bsdf, uv):
        bsdf.inputs["Base Color"].default_value = (0.03, 0.03, 0.035, 1)
        set_rm(bsdf, 0.6)
    M["window"] = principled("MAT_Window_Dark", 1.0, window)

    def grass(nt, bsdf, uv):
        g = noise(nt, uv, 3.0, 2)
        col = ramp(nt, g, (0.18, 0.26, 0.08), (0.42, 0.42, 0.16))
        nt.links.new(col, bsdf.inputs["Base Color"])
        set_rm(bsdf, 0.8)
    M["grass"] = principled("MAT_Grass_Dry", 1.0, grass)

    return M


# --------------------------------------------------------------------------- mesh building

class Builder:
    """Accumulates boxes/prisms into one bmesh with per-face material slots."""

    def __init__(self, name, mats):
        self.name = name
        self.bm = bmesh.new()
        self.mats = []
        for m in mats:
            if m not in self.mats:
                self.mats.append(m)

    def slot(self, mat):
        if mat not in self.mats:
            self.mats.append(mat)
        return self.mats.index(mat)

    def _tag(self, verts, mat):
        idx = self.slot(mat)
        faces = {f for v in verts for f in v.link_faces}
        for f in faces:
            f.material_index = idx
        return faces

    def box(self, mat, center, size, rot=(0, 0, 0)):
        """Axis box: center (x,y,z), size (sx,sy,sz), rot in degrees (XYZ)."""
        m = (Matrix.Translation(Vector(center))
             @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4()
             @ Matrix.Diagonal((*size, 1.0)))
        res = bmesh.ops.create_cube(self.bm, size=1.0, matrix=m)
        return self._tag(res["verts"], mat)

    def cylinder(self, mat, center, radius, depth, segments=16, rot=(0, 0, 0), radius2=None):
        m = (Matrix.Translation(Vector(center))
             @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4())
        res = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segments,
                                    radius1=radius, radius2=radius if radius2 is None else radius2,
                                    depth=depth, matrix=m)
        return self._tag(res["verts"], mat)

    def torus(self, mat, center, major, minor, height_scale=1.0, seg=24, ring=10, rot=(0, 0, 0)):
        verts = []
        grid = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            row = []
            for j in range(ring):
                b = 2 * math.pi * j / ring
                r = major + minor * math.cos(b)
                p = Vector((r * math.cos(a), r * math.sin(a), minor * math.sin(b) * height_scale))
                v = self.bm.verts.new(p)
                row.append(v)
                verts.append(v)
            grid.append(row)
        for i in range(seg):
            for j in range(ring):
                a, b = grid[i][j], grid[(i + 1) % seg][j]
                c, d = grid[(i + 1) % seg][(j + 1) % ring], grid[i][(j + 1) % ring]
                self.bm.faces.new((a, b, c, d))
        m = (Matrix.Translation(Vector(center))
             @ Euler([math.radians(x) for x in rot]).to_matrix().to_4x4())
        bmesh.ops.transform(self.bm, matrix=m, verts=verts)
        return self._tag(verts, mat)

    def prism(self, mat, profile_xz, y0, y1):
        """Extrude a closed X/Z profile (list of (x,z)) between y0 and y1."""
        front = [self.bm.verts.new((x, y0, z)) for x, z in profile_xz]
        back = [self.bm.verts.new((x, y1, z)) for x, z in profile_xz]
        n = len(profile_xz)
        self.bm.faces.new(list(reversed(front)))
        self.bm.faces.new(back)
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((front[i], front[j], back[j], back[i]))
        return self._tag(front + back, mat)

    def finish(self, coll, bevel=0.0, bevel_segments=2, smooth_angle=35.0):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me)
        coll.objects.link(ob)
        if bevel > 0:
            mod = ob.modifiers.new("Bevel", "BEVEL")
            mod.width = bevel
            mod.segments = bevel_segments
            mod.limit_method = "ANGLE"
            mod.angle_limit = math.radians(40)
            apply_modifiers(ob)
        shade_auto(ob, smooth_angle)
        box_uv(ob)
        return ob


def apply_modifiers(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = ob.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev)
    old = ob.data
    ob.modifiers.clear()
    ob.data = me
    me.name = old.name
    bpy.data.meshes.remove(old)


def shade_auto(ob, angle_deg):
    me = ob.data
    for p in me.polygons:
        p.use_smooth = True
    # Mark sharp edges above the angle so the FBX keeps hard edges.
    bm = bmesh.new()
    bm.from_mesh(me)
    lim = math.radians(angle_deg)
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0) > lim:
            e.smooth = False
    bm.to_mesh(me)
    bm.free()


def weight_normals(ob):
    """Large flat faces own their vertex normals; only the bevels shade round.
    Must run last: bmesh round-trips (UVs, sharp edges) drop custom normals."""
    mod = ob.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
    mod.mode = "FACE_AREA"
    mod.weight = 100
    mod.keep_sharp = True
    apply_modifiers(ob)


def box_uv(ob):
    """Box projection in meters / material tile size."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        mat = me.materials[f.material_index] if me.materials else None
        tile = TILE.get(mat.name, 1.0) if mat else 1.0
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for loop in f.loops:
            co = loop.vert.co
            if ax == 0:
                u, v = co.y * (1 if n.x > 0 else -1), co.z
            elif ax == 1:
                u, v = co.x * (-1 if n.y > 0 else 1), co.z
            else:
                u, v = co.x, co.y
            loop[uv].uv = (u / tile, v / tile)
    bm.to_mesh(me)
    bm.free()


def add_ucx(parent, coll, boxes):
    """Convex collision proxies: list of (center, size, rot)."""
    for i, (c, s, r) in enumerate(boxes):
        b = Builder(f"UCX_{parent.name}_{i:02d}", [])
        b.box(None, c, s, r)
        bm = b.bm
        me = bpy.data.meshes.new(b.name)
        bm.to_mesh(me)
        bm.free()
        ob = bpy.data.objects.new(b.name, me)
        coll.objects.link(ob)
        ob.parent = parent
        ob.display_type = "WIRE"
        ob.hide_render = True


# --------------------------------------------------------------------------- assets
# Blender axes: X width, Y depth, Z up.  Pivot = bottom center at origin.

def make_ground(M, coll):
    b = Builder("SM_Ground", [M["ground"]])
    b.box(M["ground"], (0, 0, -0.5), (36, 28, 1))
    ob = b.finish(coll)
    # Subdivide the top so vertex-level detail and lightmaps have room.
    return ob


def make_wall(M, coll, length):
    name = f"SM_Wall_{int(length)}m"
    b = Builder(name, [M["sandstone"], M["trim"]])
    h, t = 5.2, 1.0
    over = length + 0.2   # built too long, trimmed below so joints have no bevel groove
    b.box(M["trim"], (0, 0, 0.28), (over, t + 0.16, 0.56))            # plinth
    b.box(M["sandstone"], (0, 0, h / 2), (over, t, h))                  # body
    b.box(M["trim"], (0, 0, 3.4), (over, t + 0.06, 0.16))              # string course
    b.box(M["trim"], (0, 0, h + 0.15), (over, t + 0.25, 0.3))          # coping cap
    # Merlons along the top, two per 4 m so modules tile cleanly
    n = max(1, int(length / 2))
    for i in range(n):
        x = -length / 2 + (i + 0.5) * (length / n)
        b.box(M["trim"], (x, 0, h + 0.3 + 0.22), (0.9, t * 0.8, 0.44))
    ob = b.finish(coll, bevel=0.025)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    for sgn in (-1, 1):
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:],
                               plane_co=(sgn * length / 2, 0, 0), plane_no=(sgn, 0, 0), clear_outer=True)
    bm.to_mesh(ob.data)
    bm.free()
    box_uv(ob)
    return ob


def make_pillar(M, coll):
    b = Builder("SM_Pillar", [M["trim"], M["sandstone"]])
    b.box(M["trim"], (0, 0, 0.3), (1.75, 1.75, 0.6))
    b.box(M["sandstone"], (0, 0, 2.9), (1.5, 1.5, 4.6))
    b.box(M["trim"], (0, 0, 5.35), (1.75, 1.75, 0.3))
    b.box(M["trim"], (0, 0, 5.75), (1.35, 1.35, 0.5))
    b.cylinder(M["trim"], (0, 0, 6.12), 0.45, 0.24, segments=12)
    return b.finish(coll, bevel=0.03)


def make_wood_crate(M, coll, name, sx, sy, sz):
    """sx width, sy height, sz depth in Unity terms."""
    W, D, H = sx, sz, sy
    b = Builder(name, [M["wood"], M["wood_frame"], M["steel_dark"]])
    fr = 0.1
    # Core (keeps the crate visually solid between planks)
    b.box(M["wood_frame"], (0, 0, H / 2), (W - 0.06, D - 0.06, H - 0.06))
    # Horizontal planks on all four sides
    rows = max(2, round((H - 2 * fr) / 0.2))
    ph = (H - 2 * fr) / rows
    for r in range(rows):
        z = fr + (r + 0.5) * ph
        for sgn in (-1, 1):
            b.box(M["wood"], (0, sgn * (D / 2 - 0.03), z), (W - 2 * fr, 0.04, ph - 0.012))
            b.box(M["wood"], (sgn * (W / 2 - 0.03), 0, z), (0.04, D - 2 * fr, ph - 0.012))
    # Top and bottom boards
    cols = max(3, round((W - 2 * fr) / 0.22))
    pw = (W - 2 * fr) / cols
    for c in range(cols):
        x = -W / 2 + fr + (c + 0.5) * pw
        b.box(M["wood"], (x, 0, H - 0.025), (pw - 0.012, D - 2 * fr, 0.05))
    # Frame: 12 edge beams
    for sx_ in (-1, 1):
        for sy_ in (-1, 1):
            b.box(M["wood_frame"], (sx_ * (W / 2 - fr / 2), sy_ * (D / 2 - fr / 2), H / 2), (fr, fr, H))
    for z in (fr / 2, H - fr / 2):
        for sy_ in (-1, 1):
            b.box(M["wood_frame"], (0, sy_ * (D / 2 - fr / 2), z), (W, fr, fr))
        for sx_ in (-1, 1):
            b.box(M["wood_frame"], (sx_ * (W / 2 - fr / 2), 0, z), (fr, D, fr))
    # Steel corner brackets
    for sx_ in (-1, 1):
        for sy_ in (-1, 1):
            for z in (0.07, H - 0.07):
                b.box(M["steel_dark"], (sx_ * (W / 2 - 0.06), sy_ * (D / 2 - 0.06), z), (0.135, 0.135, 0.15))
    ob = b.finish(coll, bevel=0.012)
    _rotate_braces(ob, W, D, H, fr)
    return ob


def _rotate_braces(ob, W, D, H, fr):
    """Add a diagonal brace on each large face, flush with the crate bounds."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    ang = math.atan2(H - 2 * fr, W - 2 * fr)
    diag = math.hypot(W - 2 * fr, H - 2 * fr)
    frame_idx = [i for i, m in enumerate(me.materials) if m.name == "MAT_Wood_Frame"][0]
    for sy_ in (-1, 1):
        y = sy_ * (D / 2 - 0.025)
        m = (Matrix.Translation((0, y, H / 2))
             @ Matrix.Rotation(ang * sy_, 4, "Y")
             @ Matrix.Diagonal((diag - 0.08, 0.05, 0.1, 1)))
        res = bmesh.ops.create_cube(bm, size=1.0, matrix=m)
        for f in {f for v in res["verts"] for f in v.link_faces}:
            f.material_index = frame_idx
    bm.to_mesh(me)
    bm.free()
    box_uv(ob)


def make_steel_crate(M, coll, name, sx, sy, sz):
    W, D, H = sx, sz, sy
    b = Builder(name, [M["steel_blue"], M["steel_dark"], M["galvanized"]])
    rail = 0.12
    b.box(M["steel_blue"], (0, 0, H / 2), (W - 0.1, D - 0.1, H - 0.02))
    # Corrugation on long faces (trapezoid ribs)
    ribs = max(4, int((W - 2 * rail) / 0.28))
    pitch = (W - 2 * rail) / ribs
    for i in range(ribs):
        x = -W / 2 + rail + (i + 0.5) * pitch
        for sgn in (-1, 1):
            b.box(M["steel_blue"], (x, sgn * (D / 2 - 0.035), H / 2), (pitch * 0.55, 0.05, H - 2 * rail))
    # Corrugation on short faces
    ribs2 = max(3, int((D - 2 * rail) / 0.28))
    pitch2 = (D - 2 * rail) / ribs2
    for i in range(ribs2):
        y = -D / 2 + rail + (i + 0.5) * pitch2
        for sgn in (-1, 1):
            b.box(M["steel_blue"], (sgn * (W / 2 - 0.035), y, H / 2), (0.05, pitch2 * 0.55, H - 2 * rail))
    # Frame rails + corner posts
    for z in (rail / 2, H - rail / 2):
        for sgn in (-1, 1):
            b.box(M["steel_dark"], (0, sgn * (D / 2 - rail / 2), z), (W, rail, rail))
            b.box(M["steel_dark"], (sgn * (W / 2 - rail / 2), 0, z), (rail, D, rail))
    for sx_ in (-1, 1):
        for sy_ in (-1, 1):
            b.box(M["steel_dark"], (sx_ * (W / 2 - rail / 2), sy_ * (D / 2 - rail / 2), H / 2), (rail, rail, H))
            for z in (0.08, H - 0.08):
                b.box(M["galvanized"], (sx_ * (W / 2 - 0.08), sy_ * (D / 2 - 0.08), z), (0.16, 0.16, 0.16))
    # Door lock bars + handles on both short ends
    for sx_ in (-1, 1):
        for y in (-D * 0.18, D * 0.18):
            b.cylinder(M["galvanized"], (sx_ * (W / 2 + 0.005), y, H / 2), 0.022, H - 0.3, segments=8)
            b.box(M["galvanized"], (sx_ * (W / 2 + 0.03), y + 0.05, H * 0.45), (0.03, 0.16, 0.04))
    return b.finish(coll, bevel=0.01)


def car_part(b, coll, body, bevel=0.0, smooth_angle=35.0):
    """Finish a separate car part: same 90 degree turn as the body, pivot at its own center."""
    ob = b.finish(coll, bevel=bevel, smooth_angle=smooth_angle)
    ob.data.transform(Matrix.Rotation(math.radians(90), 4, "Z"))
    box_uv(ob)
    if bevel > 0:
        weight_normals(ob)
    co = [v.co for v in ob.data.vertices]
    c = Vector([(min(v[i] for v in co) + max(v[i] for v in co)) / 2 for i in range(3)])
    ob.data.transform(Matrix.Translation(-c))
    ob.parent = body
    ob.location = c
    return ob


def make_car(M, coll):
    """Wreck with an open cabin. Glass_*, Lamp_*, Wheel_* and Rim_* are separate children so
    the game can shatter, break and deflate them (see ArenaAssetPostprocessor.cs)."""
    b = Builder("SM_CarWreck", [M["car_paint"], M["rust"], M["steel_dark"], M["rubber"], M["galvanized"]])
    Wd = 1.8
    h = Wd / 2
    # Built with the length along X (front = +X), then rotated so it runs along Blender Y (Unity Z).
    side = [(-2.1, 0.32), (2.05, 0.32), (2.1, 0.62), (2.0, 0.86), (1.05, 0.92),
            (-1.35, 0.98), (-2.05, 0.9), (-2.12, 0.6)]
    for s in (-1, 1):
        b.prism(M["car_paint"], side, s * h, s * (h - 0.12))
    front = [(0.95, 0.32), (2.05, 0.32), (2.1, 0.62), (2.0, 0.86), (1.05, 0.92), (0.95, 0.922)]
    rear = [(-2.1, 0.32), (-1.3, 0.32), (-1.3, 0.979), (-1.35, 0.98), (-2.05, 0.9), (-2.12, 0.6)]
    for prof in (front, rear):
        b.prism(M["car_paint"], prof, -h + 0.12, h - 0.12)
    b.box(M["steel_dark"], (-0.175, 0, 0.38), (2.3, Wd - 0.2, 0.12))                 # floor
    # Roof and pillars
    b.box(M["car_paint"], (-0.1, 0, 1.45), (1.36, 1.72, 0.06), (0, -1.3, 0))
    for s in (-1, 1):
        y0, y1 = s * 0.86, s * 0.78
        b.prism(M["car_paint"], [(1.06, 0.9), (0.95, 0.9), (0.46, 1.43), (0.57, 1.43)], y0, y1)
        b.prism(M["steel_dark"], [(-0.05, 0.9), (-0.15, 0.9), (-0.15, 1.44), (-0.05, 1.44)], y0, y1)
        b.prism(M["car_paint"], [(-1.17, 0.95), (-1.36, 0.95), (-0.78, 1.46), (-0.64, 1.46)], y0, y1)
        b.box(M["steel_dark"], (0.82, s * 0.97, 1.0), (0.1, 0.16, 0.11))             # mirrors
    # Interior, visible through the glass
    b.box(M["rubber"], (0.78, 0, 0.82), (0.36, 1.54, 0.26))
    for y in (-0.36, 0.36):
        b.box(M["rubber"], (0.08, y, 0.56), (0.5, 0.5, 0.2))
        b.box(M["rubber"], (-0.2, y, 0.86), (0.14, 0.48, 0.62), (0, -10, 0))
        b.box(M["rubber"], (-0.27, y, 1.23), (0.1, 0.26, 0.14), (0, -10, 0))
    b.box(M["rubber"], (-1.05, 0, 0.8), (0.18, 1.44, 0.5), (0, -12, 0))
    b.torus(M["rubber"], (0.5, 0.36, 0.98), 0.16, 0.018, seg=16, ring=6, rot=(0, -65, 0))
    # Popped, rusty hood over the engine bay
    b.box(M["rust"], (1.55, 0.05, 1.12), (1.1, Wd - 0.06, 0.05), (4, -24, 0))
    b.box(M["steel_dark"], (1.5, 0, 0.8), (0.8, 0.9, 0.35))
    # Bumpers
    b.box(M["galvanized"], (2.15, 0, 0.42), (0.14, Wd + 0.04, 0.2))
    b.box(M["galvanized"], (-2.17, 0, 0.42), (0.12, Wd + 0.04, 0.2))
    # Wheel arches darkened
    for x in (-1.3, 1.3):
        for y in (-h - 0.005, h + 0.005):
            b.cylinder(M["steel_dark"], (x, y, 0.38), 0.42, 0.01, segments=16, rot=(90, 0, 0))
    # Front-right wheel is missing: exposed brake drum
    b.cylinder(M["rust"], (1.3, 0.78, 0.22), 0.16, 0.14, segments=12, rot=(90, 0, 0))
    ob = b.finish(coll, bevel=0.012)
    ob.data.transform(Matrix.Rotation(math.radians(90), 4, "Z"))
    box_uv(ob)

    # Breakable glass: thin convex slabs
    def pane(name, profile, y0, y1):
        g = Builder(name, [M["glass"]])
        g.prism(M["glass"], profile, y0, y1)
        car_part(g, coll, ob)

    pane("Glass_Windshield", [(1.025, 0.92), (1.0, 0.92), (0.515, 1.43), (0.54, 1.43)], -0.78, 0.78)
    pane("Glass_Rear", [(-1.27, 0.97), (-1.295, 0.97), (-0.74, 1.45), (-0.715, 1.45)], -0.78, 0.78)
    for tag, s in (("A", -1), ("B", 1)):
        pane(f"Glass_Front{tag}", [(0.95, 0.92), (-0.05, 0.93), (-0.05, 1.43), (0.47, 1.43)], s * 0.83, s * 0.81)
        pane(f"Glass_Back{tag}", [(-0.15, 0.93), (-1.19, 0.96), (-0.68, 1.44), (-0.15, 1.44)], s * 0.83, s * 0.81)

    # Breakable lights
    for tag, y in (("A", -0.6), ("B", 0.6)):
        l = Builder(f"Lamp_Head{tag}", [M["headlight"]])
        l.cylinder(M["headlight"], (2.08, y, 0.7), 0.11, 0.07, segments=16, rot=(0, 90, 0))
        car_part(l, coll, ob, bevel=0.01)
        l = Builder(f"Lamp_Tail{tag}", [M["taillight"]])
        l.box(M["taillight"], (-2.1, y * 1.1, 0.72), (0.07, 0.34, 0.13))
        car_part(l, coll, ob, bevel=0.01)

    # Wheels (pivot at the axle so they can go flat) with separate rims
    for tag, x, y in (("RA", -1.3, -0.82), ("RB", -1.3, 0.82), ("FA", 1.3, -0.82)):
        w = Builder(f"Wheel_{tag}", [M["rubber"]])
        w.cylinder(M["rubber"], (x, y, 0.35), 0.35, 0.24, segments=28, rot=(90, 0, 0))
        car_part(w, coll, ob, bevel=0.035)
        r = Builder(f"Rim_{tag}", [M["galvanized"], M["steel_dark"]])
        out = 1 if y > 0 else -1
        r.cylinder(M["galvanized"], (x, y + out * 0.117, 0.35), 0.2, 0.025, segments=20, rot=(90, 0, 0))
        r.cylinder(M["steel_dark"], (x, y + out * 0.135, 0.35), 0.06, 0.02, segments=12, rot=(90, 0, 0))
        car_part(r, coll, ob, bevel=0.005)

    # Colliders: solid lower body, open cabin (only roof and pillars stop bullets).
    # The body box ends behind the lamps, otherwise bullets never reach them.
    boxes = [((0, 0, 0.62), (1.8, 4.1, 0.6), (0, 0, 0)),
             ((0, 2.14, 0.42), (1.84, 0.16, 0.2), (0, 0, 0)),
             ((0, -2.14, 0.42), (1.84, 0.16, 0.2), (0, 0, 0)),
             ((0, -0.1, 1.45), (1.72, 1.36, 0.07), (0, 0, 0)),
             ((-0.05, 1.55, 1.12), (1.74, 1.1, 0.06), (24, 0, 0))]
    for sx in (-0.82, 0.82):
        boxes += [((sx, 0.76, 1.17), (0.08, 0.09, 0.7), (43, 0, 0)),
                  ((sx, -0.1, 1.17), (0.08, 0.1, 0.5), (0, 0, 0)),
                  ((sx, -0.99, 1.2), (0.08, 0.11, 0.72), (-49, 0, 0))]
    add_ucx(ob, coll, boxes)
    return ob


def make_tire_stack(M, coll, count):
    b = Builder(f"SM_TireStack_{count}", [M["rubber"], M["galvanized"]])
    rng = random.Random(count)
    for i in range(count):
        off = (rng.uniform(-0.05, 0.05), rng.uniform(-0.05, 0.05))
        b.torus(M["rubber"], (off[0], off[1], 0.14 + i * 0.27), 0.30, 0.12, height_scale=1.12, seg=24, ring=10,
                rot=(rng.uniform(-2, 2), rng.uniform(-2, 2), rng.uniform(0, 360)))
    b.cylinder(M["galvanized"], (0, 0, count * 0.27 - 0.02), 0.2, 0.03, segments=16)
    ob = b.finish(coll, smooth_angle=60)
    # One 12-sided hull: crossed boxes would leave invisible corners outside the tire.
    c = Builder(f"UCX_{ob.name}_00", [M["rubber"]])
    c.cylinder(M["rubber"], (0, 0, count * 0.135), 0.42, count * 0.27, segments=12)
    hull = c.finish(coll)
    hull.parent = ob
    hull.display_type = "WIRE"
    hull.hide_render = True
    return ob


def make_dirt_mound(M, coll):
    me = bpy.data.meshes.new("SM_DirtMound")
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=1.0)
    rng = random.Random(7)
    for v in list(bm.verts):
        if v.co.z < -0.05:
            continue
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -0.01], context="VERTS")
    for v in bm.verts:
        n = 1 + 0.12 * math.sin(v.co.x * 5 + 1) * math.cos(v.co.y * 4) + rng.uniform(-0.04, 0.04)
        v.co.x *= 1.4 * n
        v.co.y *= 1.2 * n
        v.co.z = max(0.0, v.co.z * 0.65 * n)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(M["ground"])
    ob = bpy.data.objects.new("SM_DirtMound", me)
    coll.objects.link(ob)
    shade_auto(ob, 80)
    box_uv(ob)
    return ob


def make_building(M, coll, name, w, h, d, seed):
    rng = random.Random(seed)
    b = Builder(name, [M["plaster"], M["trim"], M["window"], M["wood_frame"]])
    b.box(M["plaster"], (0, 0, h / 2), (w, d, h))
    b.box(M["trim"], (0, 0, h + 0.3), (w + 0.2, d + 0.2, 0.6))            # parapet
    b.box(M["plaster"], (0, 0, h + 0.62), (w - 0.6, d - 0.6, 0.1))
    floors = max(2, int(h / 3.2))
    for fl in range(floors):
        z = 1.6 + fl * (h - 1.6) / floors
        for face_axis in ("x", "y"):
            span = w if face_axis == "x" else d
            nwin = max(1, int(span / 2.6))
            for i in range(nwin):
                if rng.random() < 0.2:
                    continue
                t = -span / 2 + (i + 0.5) * span / nwin
                for sgn in (-1, 1):
                    if face_axis == "x":
                        c, s = (t, sgn * (d / 2 + 0.01), z), (0.9, 0.04, 1.3)
                        sill = (t, sgn * (d / 2 + 0.06), z - 0.72), (1.1, 0.14, 0.1)
                    else:
                        c, s = (sgn * (w / 2 + 0.01), t, z), (0.04, 0.9, 1.3)
                        sill = (sgn * (w / 2 + 0.06), t, z - 0.72), (0.14, 1.1, 0.1)
                    b.box(M["window"], c, s)
                    b.box(M["trim"], *sill)
    # Rooftop clutter: water tank + AC box
    b.cylinder(M["galvanized"] if "galvanized" in M else M["trim"], (w * 0.25, d * 0.2, h + 1.1), 0.55, 1.0, segments=12)
    b.box(M["trim"], (-w * 0.25, -d * 0.15, h + 0.95), (1.2, 0.8, 0.7))
    return b.finish(coll, bevel=0.04)


def make_grass(M, coll):
    rng = random.Random(3)
    me = bpy.data.meshes.new("SM_GrassClump")
    bm = bmesh.new()
    for i in range(14):
        a = rng.uniform(0, math.tau)
        r = rng.uniform(0, 0.18)
        x, y = math.cos(a) * r, math.sin(a) * r
        hgt = rng.uniform(0.22, 0.42)
        lean = Vector((rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12), 0))
        yaw = rng.uniform(0, math.pi)
        side = Vector((math.cos(yaw), math.sin(yaw), 0)) * 0.025
        base = Vector((x, y, 0))
        v1 = bm.verts.new(base - side)
        v2 = bm.verts.new(base + side)
        v3 = bm.verts.new(base + side * 0.5 + Vector((0, 0, hgt * 0.55)) + lean * 0.4)
        v4 = bm.verts.new(base - side * 0.5 + Vector((0, 0, hgt * 0.55)) + lean * 0.4)
        v5 = bm.verts.new(base + Vector((0, 0, hgt)) + lean)
        bm.faces.new((v1, v2, v3, v4))
        bm.faces.new((v4, v3, v5))
    bm.to_mesh(me)
    bm.free()
    me.materials.append(M["grass"])
    ob = bpy.data.objects.new("SM_GrassClump", me)
    coll.objects.link(ob)
    for p in me.polygons:
        p.use_smooth = True
    box_uv(ob)
    return ob


# --------------------------------------------------------------------------- preview

def place_preview(kit, coll):
    with open(LAYOUT, encoding="utf-8") as f:
        layout = json.load(f)["items"]
    for it in layout:
        src = kit.get(it["prefab"])
        if src is None:
            continue
        ob = bpy.data.objects.new(it["name"], src.data)
        coll.objects.link(ob)
        ux, uy, uz = it["position"]
        rx, ry, rz = it["rotation"]
        ob.location = (ux, uz, uy)
        # Unity yaw (clockwise from above, left-handed) -> Blender Z rotation (counter-clockwise)
        ob.rotation_euler = (0, math.radians(rz), math.radians(-ry))
        for ch in src.children:
            if ch.name.startswith("UCX_"):
                continue
            part = bpy.data.objects.new(it["name"] + "_" + ch.name, ch.data)
            coll.objects.link(part)
            part.parent = ob
            part.location = ch.location


def setup_world_and_camera():
    sc = bpy.context.scene
    world = bpy.data.worlds.new("WORLD_GoldenHour")
    sc.world = world
    world.use_nodes = True
    nt = world.node_tree
    bg = nt.nodes.get("Background")
    sky = nt.nodes.new("ShaderNodeTexSky")
    for t in ("MULTIPLE_SCATTERING", "NISHITA", "HOSEK_WILKIE"):
        try:
            sky.sky_type = t
            break
        except TypeError:
            continue
    try:
        sky.sun_elevation = math.radians(22)
        sky.sun_rotation = math.radians(215)
    except AttributeError:
        pass
    nt.links.new(sky.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 0.22

    sun_d = bpy.data.lights.new("LGT_Sun", "SUN")
    sun_d.energy = 3.2
    sun_d.color = (1.0, 0.9, 0.76)
    sun_d.angle = math.radians(1.5)
    sun = bpy.data.objects.new("LGT_Sun", sun_d)
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(46), 0, math.radians(215))

    cam_d = bpy.data.cameras.new("CAM_Overview")
    cam_d.lens = 24
    cam = bpy.data.objects.new("CAM_Overview", cam_d)
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.location = (12, -19.5, 15)
    direction = Vector((0, 2, 0)) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    cam2_d = bpy.data.cameras.new("CAM_PlayerSpawn")
    cam2_d.lens = 20
    cam2 = bpy.data.objects.new("CAM_PlayerSpawn", cam2_d)
    sc.collection.objects.link(cam2)
    cam2.location = (-1.0, -11.5, 1.62)
    cam2.rotation_euler = (math.radians(88), 0, math.radians(-8))

    sc.view_settings.view_transform = "AgX"
    sc.view_settings.exposure = -0.3
    for look in ("AgX - Medium High Contrast", "Medium High Contrast"):
        try:
            sc.view_settings.look = look
            break
        except TypeError:
            continue
    sc.render.resolution_x = 1600
    sc.render.resolution_y = 900


# --------------------------------------------------------------------------- main

def main():
    reset_scene()
    M = build_materials()
    M["galvanized"] = bpy.data.materials["MAT_Steel_Galvanized"]
    kit_c = collection("COL_Kit")
    prev_c = collection("COL_Preview")

    kit = {}
    for ob in [
        make_ground(M, kit_c),
        make_wall(M, kit_c, 4.0),
        make_wall(M, kit_c, 2.0),
        make_pillar(M, kit_c),
        make_wood_crate(M, kit_c, "SM_CrateWood_A", 2.2, 1.25, 1.2),
        make_wood_crate(M, kit_c, "SM_CrateWood_B", 2.0, 2.1, 1.8),
        make_wood_crate(M, kit_c, "SM_CrateWood_C", 2.0, 1.3, 1.6),
        make_wood_crate(M, kit_c, "SM_CrateWood_D", 1.3, 0.76, 1.3),
        make_wood_crate(M, kit_c, "SM_CrateWood_E", 1.8, 1.35, 1.1),
        make_steel_crate(M, kit_c, "SM_CrateSteel_A", 2.2, 1.25, 1.2),
        make_steel_crate(M, kit_c, "SM_CrateSteel_B", 2.3, 2.2, 2.1),
        make_steel_crate(M, kit_c, "SM_CrateSteel_C", 2.2, 1.8, 1.6),
        make_car(M, kit_c),
        make_tire_stack(M, kit_c, 1),
        make_tire_stack(M, kit_c, 2),
        make_tire_stack(M, kit_c, 3),
        make_dirt_mound(M, kit_c),
        make_building(M, kit_c, "SM_Building_A", 10, 12, 10, 1),
        make_building(M, kit_c, "SM_Building_B", 12, 9, 8, 2),
        make_building(M, kit_c, "SM_Building_C", 11, 14, 9, 3),
        make_grass(M, kit_c),
    ]:
        kit[ob.name] = ob
        if not ob.name.startswith(("SM_Grass", "SM_Dirt", "SM_Tire", "SM_Ground")):
            weight_normals(ob)

    # Spread kit pieces on a shelf away from the preview so both are readable.
    bpy.context.view_layer.update()
    x = 0.0
    for ob in kit_c.objects:
        if ob.parent is None:
            ob.location = (x, 60, 0)
            x += ob.dimensions.x + 2

    place_preview(kit, prev_c)
    setup_world_and_camera()

    stats = {}
    for name, ob in kit.items():
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        stats[name] = {"tris": tris, "dims": [round(d, 3) for d in ob.dimensions]}
    bpy.ops.wm.save_mainfile()
    return stats


if __name__ == "__main__":
    import pprint
    pprint.pprint(main())
