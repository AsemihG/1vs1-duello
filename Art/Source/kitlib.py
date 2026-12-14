"""Shared helpers for the weapon and character kits.

Geometry is authored in UNITY coordinates (X right, Y up, Z forward, metres) and converted
once in `to_object`, so positions can be compared directly with the C# code.
"""
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

# Unity (x, y, z) -> Blender (-x, -z, y); the FBX export maps it back.
U2B = Matrix(((-1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))


def u2b(p):
    return Vector((-p[0], -p[2], p[1]))


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"


# ------------------------------------------------------------------ procedural materials

def material(name, color, rough, metal=0.0, color2=None, scale=60.0, bump=0.0, bump_scale=None,
             wear=None, wear_amount=0.0, weave=0.0, wear_radius=0.0014, grain=None, rounded=0.0, scratch=0.0, color_fn=None):
    """Principled material: two-tone noise, optional fabric weave and worn edges (pointiness).

    rounded: radius of the soft edges baked into the normal map. scratch: amount of fine scratches in the
    wear colour. color_fn(node_tree, object_coords): returns a colour socket that replaces color/color2."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    N, L = nt.nodes.new, nt.links.new
    out, b = N("ShaderNodeOutputMaterial"), N("ShaderNodeBsdfPrincipled")
    b.name = "BSDF"
    L(b.outputs[0], out.inputs[0])
    raw = co = N("ShaderNodeTexCoord").outputs["Object"]

    if grain:                                  # stretch the noise along one Blender axis
        mp = N("ShaderNodeMapping")
        L(co, mp.inputs["Vector"])
        mp.inputs["Scale"].default_value = grain
        co = mp.outputs[0]

    def noise(s, detail=6.0):
        n = N("ShaderNodeTexNoise")
        L(co, n.inputs["Vector"])
        n.inputs["Scale"].default_value = s
        n.inputs["Detail"].default_value = detail
        return n.outputs["Fac"]

    def ramp(fac, lo, hi):
        r = N("ShaderNodeMapRange")
        L(fac, r.inputs[0])
        r.inputs[1].default_value, r.inputs[2].default_value = lo, hi
        return r.outputs[0]

    def mix(fac, a, c):
        x = N("ShaderNodeMix")
        x.data_type = "RGBA"
        L(fac, x.inputs[0])
        for sock, v in ((x.inputs[6], a), (x.inputs[7], c)):
            if isinstance(v, tuple):
                sock.default_value = (*v, 1)
            else:
                L(v, sock)
        return x.outputs[2]

    def mixf(fac, a, c):
        x = N("ShaderNodeMix")
        L(fac, x.inputs[0])
        x.inputs[2].default_value, x.inputs[3].default_value = a, c
        return x.outputs[0]

    n1 = noise(scale)
    if color_fn:
        col = color_fn(nt, raw)
    else:
        col = mix(ramp(n1, 0.35, 0.65), color, color2 or tuple(c * 0.75 for c in color))
    rgh = mixf(ramp(n1, 0.3, 0.7), rough * 0.88, min(1.0, rough * 1.12))
    met = None
    if wear:
        # Edge mask: where the rounded (bevel) normal leaves the real normal. Vertex
        # "pointiness" is useless here, large flat faces have too few vertices.
        geo = N("ShaderNodeNewGeometry")
        bev = N("ShaderNodeBevel")
        bev.samples = 8
        bev.inputs["Radius"].default_value = wear_radius
        dot = N("ShaderNodeVectorMath")
        dot.operation = "DOT_PRODUCT"
        L(geo.outputs["Normal"], dot.inputs[0])
        L(bev.outputs[0], dot.inputs[1])
        inv = N("ShaderNodeMath")
        inv.operation = "SUBTRACT"
        inv.inputs[0].default_value = 1.0
        L(dot.outputs["Value"], inv.inputs[1])
        jit = N("ShaderNodeMath")
        jit.operation = "MULTIPLY"
        L(inv.outputs[0], jit.inputs[0])
        L(ramp(noise(scale * 2.2), 0.38, 0.62), jit.inputs[1])
        f = ramp(jit.outputs[0], 0.02, 0.14)
        k = N("ShaderNodeMath")
        k.operation = "MULTIPLY"
        L(f, k.inputs[0])
        k.inputs[1].default_value = wear_amount
        for i in range(2 if scratch else 0):               # thin lines: stretched noise close to its middle value
            mp = N("ShaderNodeMapping")
            L(raw, mp.inputs["Vector"])
            mp.inputs["Rotation"].default_value = ((0.5, 0.2, 0.3), (-0.35, -0.3, 0.9))[i]
            mp.inputs["Scale"].default_value = ((700, 14, 700), (12, 520, 520))[i]
            sn = N("ShaderNodeTexNoise")
            L(mp.outputs[0], sn.inputs["Vector"])
            sn.inputs["Scale"].default_value, sn.inputs["Detail"].default_value = 1.0, 1.0
            line = ramp(sn.outputs["Fac"], 0.74, 0.80)
            where = ramp(noise(38 + 17 * i, 3.0), 0.54, 0.66)
            s1, s2, mx = (N("ShaderNodeMath") for _ in range(3))
            s1.operation, s2.operation, mx.operation = "MULTIPLY", "MULTIPLY", "MAXIMUM"
            L(line, s1.inputs[0])
            L(where, s1.inputs[1])
            L(s1.outputs[0], s2.inputs[0])
            s2.inputs[1].default_value = scratch
            L(k.outputs[0], mx.inputs[0])
            L(s2.outputs[0], mx.inputs[1])
            k = mx
        col = mix(k.outputs[0], col, wear)
        if metal > 0:
            rgh2 = N("ShaderNodeMix")
            L(k.outputs[0], rgh2.inputs[0])
            L(rgh, rgh2.inputs[2])
            rgh2.inputs[3].default_value = 0.32
            rgh = rgh2.outputs[0]
    L(col, b.inputs["Base Color"])
    L(rgh, b.inputs["Roughness"])
    b.inputs["Metallic"].default_value = metal
    h = None
    if bump > 0:
        h = noise(bump_scale or scale * 3, 8.0)
    if weave > 0:
        w = []
        for axis in ("X", "Z"):
            wv = N("ShaderNodeTexWave")
            wv.bands_direction = axis
            wv.inputs["Scale"].default_value = weave
            L(co, wv.inputs["Vector"])
            w.append(wv.outputs["Fac"])
        mul = N("ShaderNodeMath")
        mul.operation = "MAXIMUM"
        L(w[0], mul.inputs[0])
        L(w[1], mul.inputs[1])
        h = mul.outputs[0]
    soft = None
    if rounded:
        soft = N("ShaderNodeBevel")
        soft.samples = 12
        soft.inputs["Radius"].default_value = rounded
        L(soft.outputs[0], b.inputs["Normal"])
    if h is not None:
        bp = N("ShaderNodeBump")
        bp.inputs["Strength"].default_value = bump or 0.3
        bp.inputs["Distance"].default_value = 0.001
        L(h, bp.inputs["Height"])
        if soft:
            L(soft.outputs[0], bp.inputs["Normal"])
        L(bp.outputs[0], b.inputs["Normal"])
    return m


# ------------------------------------------------------------------ hard surface builder

class Part:
    """Accumulates geometry in Unity coordinates; several materials, one mesh."""

    def __init__(self):
        self.bm = bmesh.new()
        self.mats = []

    def _tag(self, faces, mat):
        if mat not in self.mats:
            self.mats.append(mat)
        i = self.mats.index(mat)
        for f in faces:
            f.material_index = i

    def _xf(self, verts, rot, center):
        m = Matrix.Translation(Vector(center))
        for a, ax in zip(rot, "XYZ"):
            if a:
                m = m @ Matrix.Rotation(math.radians(a), 4, ax)
        bmesh.ops.transform(self.bm, matrix=m, verts=verts)

    def box(self, mat, center, size, rot=(0, 0, 0), bevel=0.0, seg=2):
        r = bmesh.ops.create_cube(self.bm, size=1.0)
        vs = r["verts"]
        bmesh.ops.scale(self.bm, vec=Vector(size), verts=vs)
        if bevel:
            es = list({e for v in vs for e in v.link_edges})
            out = bmesh.ops.bevel(self.bm, geom=es, offset=min(bevel, min(size) * 0.48), segments=seg,
                                  profile=0.5, affect="EDGES")
            vs = list({v for f in out["faces"] for v in f.verts} | {v for v in vs if v.is_valid})
        fs = {f for v in vs for f in v.link_faces}
        vs = list({v for f in fs for v in f.verts})
        self._xf(vs, rot, center)
        self._tag(fs, mat)

    def loft(self, mat, rings, cap=True, closed=False):
        """rings: list of equally long point lists."""
        vr = [[self.bm.verts.new(p) for p in r] for r in rings]
        fs = []
        n = len(vr[0])
        pairs = list(zip(vr, vr[1:])) + ([(vr[-1], vr[0])] if closed else [])
        for a, b in pairs:
            for i in range(n):
                j = (i + 1) % n
                fs.append(self.bm.faces.new((a[i], a[j], b[j], b[i])))
        if cap and not closed:
            fs.append(self.bm.faces.new(list(reversed(vr[0]))))
            fs.append(self.bm.faces.new(vr[-1]))
        self._tag(fs, mat)

    def tube(self, mat, path, radius, seg=16, cap=True, closed=False):
        """Round tube along a path of points; radius may be one value or one per point."""
        pts = [Vector(p) for p in path]
        n = len(pts)
        rad = [radius] * n if isinstance(radius, (int, float)) else radius
        rings, ref = [], None
        for i, p in enumerate(pts):
            if closed:
                t = pts[(i + 1) % n] - pts[i - 1]
            else:
                a, b = pts[max(0, i - 1)], pts[min(n - 1, i + 1)]
                t = b - a
                if t.length < 1e-9:
                    t = pts[-1] - pts[0]
            t.normalize()
            if ref is None:
                ref = Vector((1, 0, 0)) if abs(t.x) < 0.9 else Vector((0, 1, 0))
            u = (ref - t * ref.dot(t)).normalized()
            v = t.cross(u)
            ref = u
            rings.append([p + (u * math.cos(2 * math.pi * k / seg) + v * math.sin(2 * math.pi * k / seg)) * rad[i]
                          for k in range(seg)])
        self.loft(mat, rings, cap, closed)

    def cyl(self, mat, a, b, r, r2=None, seg=20, chamfer=0.0):
        a, b = Vector(a), Vector(b)
        r2 = r if r2 is None else r2
        if chamfer:
            d = (b - a).normalized() * chamfer
            self.tube(mat, [a, a + d, b - d, b], [r - chamfer, r, r2, r2 - chamfer], seg)
        else:
            self.tube(mat, [a, b], [r, r2], seg)

    def side(self, mat, profile_zy, half_w, x=0.0, bevel=0.0, seg=2):
        """Side profile [(z, y)] extruded across X, with rounded rims."""
        lv = [self.bm.verts.new((x - half_w, y, z)) for z, y in profile_zy]
        rv = [self.bm.verts.new((x + half_w, y, z)) for z, y in profile_zy]
        n = len(lv)
        fs = [self.bm.faces.new(lv), self.bm.faces.new(list(reversed(rv)))]
        for i in range(n):
            j = (i + 1) % n
            fs.append(self.bm.faces.new((lv[j], lv[i], rv[i], rv[j])))
        if bevel:
            es = list({e for f in fs for e in f.edges})
            out = bmesh.ops.bevel(self.bm, geom=es, offset=bevel, segments=seg, profile=0.5, affect="EDGES",
                                  clamp_overlap=True)
            vs = {v for f in out["faces"] for v in f.verts}
            todo, seen = list(vs), set(vs)
            while todo:
                for e in todo.pop().link_edges:
                    for w in e.verts:
                        if w not in seen:
                            seen.add(w)
                            todo.append(w)
            fs = {f for v in seen for f in v.link_faces}
        self._tag(fs, mat)

    def to_object(self, name, smooth=38.0, pivot=(0, 0, 0)):
        bmesh.ops.transform(self.bm, matrix=U2B @ Matrix.Translation(-Vector(pivot)), verts=self.bm.verts)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        for e in self.bm.edges:
            e.smooth = not (len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(smooth))
        for f in self.bm.faces:
            f.smooth = True
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        ob.location = u2b(pivot)
        return ob


def ring(center, hw, hh, tilt=0.0, p=2.6, n=20, plane="zup"):
    """Superellipse ring. plane 'zup': lies across Z (normal along Z, tilted around X by tilt deg).
    plane 'yup': lies across Y (for grips and magazines): hw along X, hh along Z."""
    pts = []
    t = math.radians(tilt)
    for k in range(n):
        a = 2 * math.pi * k / n
        c, s = math.cos(a), math.sin(a)
        x = math.copysign(abs(c) ** (2 / p), c) * hw
        o = math.copysign(abs(s) ** (2 / p), s) * hh
        if plane == "zup":
            y, z = o * math.cos(t), -o * math.sin(t)
        else:
            y, z = o * math.sin(t), o * math.cos(t)
        pts.append((center[0] + x, center[1] + y, center[2] + z))
    return pts


# ------------------------------------------------------------------ organic blobs

def blob(name, capsules, mat, voxel=0.0025, smooth=6, displace=None, faces=None):
    """Smooth organic form: union of tapered capsules [(a, b, ra, rb)] -> voxel remesh -> smooth.
    displace: list of (noise scale, strength)."""
    p = Part()
    for a, b, ra, rb in capsules:
        a, b = Vector(a), Vector(b)
        d = b - a
        ln = d.length
        ax = d / ln if ln > 1e-6 else Vector((0, 1, 0))
        path, rad = [], []
        for k in range(1, 6):
            t = math.pi / 2 * k / 6
            path.append(a - ax * ra * math.cos(t))
            rad.append(ra * math.sin(t))
        path.append(a)
        rad.append(ra)
        path.append(b + ax * 1e-5)
        rad.append(rb)
        for k in range(5, 0, -1):
            t = math.pi / 2 * k / 6
            path.append(b + ax * rb * math.cos(t))
            rad.append(rb * math.sin(t))
        p.tube(mat, path, rad, 18)
    ob = p.to_object(name)
    mod = ob.modifiers.new("R", "REMESH")
    mod.mode = "VOXEL"
    mod.voxel_size = voxel
    mod = ob.modifiers.new("S", "SMOOTH")
    mod.factor, mod.iterations = 0.5, smooth
    for i, (sc, st) in enumerate(displace or []):
        tex = bpy.data.textures.new(f"{name}_{i}", "CLOUDS")
        tex.noise_scale = sc
        tex.noise_depth = 2
        d = ob.modifiers.new(f"D{i}", "DISPLACE")
        d.texture, d.strength, d.mid_level = tex, st, 0.5
    apply_mods(ob)
    if faces and len(ob.data.polygons) > faces:
        d = ob.modifiers.new("Dec", "DECIMATE")
        d.ratio = faces / (len(ob.data.polygons) * 2)
        apply_mods(ob)
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    for f in ob.data.polygons:
        f.use_smooth = True
        f.material_index = 0
    return ob


def apply_mods(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    old = ob.data
    ob.modifiers.clear()
    ob.data = me
    bpy.data.meshes.remove(old)
    me.name = ob.name


def join(obs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    if len(obs) > 1:
        bpy.ops.object.join()
    obs[0].name = obs[0].data.name = name
    return obs[0]


# ------------------------------------------------------------------ unique UV + bake

def unwrap(obs, margin=0.004):
    """One shared, non-overlapping UV layout for all objects (one texture set per asset)."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        while o.data.uv_layers:
            o.data.uv_layers.remove(o.data.uv_layers[0])
        o.data.uv_layers.new(name="UVMap")
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=margin, area_weight=0.2,
                             correct_aspect=False, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(margin=margin)
    bpy.ops.object.mode_set(mode="OBJECT")


def bake_set(obs, name, out_dir, res=2048, highs=None, cage=0.006, ray=0.020):
    """Bake every material of `obs` into T_<name>_BaseColor / _Normal / _MS
    (R metallic, G ambient occlusion, A smoothness) and swap in one image material MAT_<name>.
    highs: dense version of each object, same order; its surface is baked onto the light one.
    cage / ray: how far above the light surface the search starts, and its length; keep small between fingers. One value, or one per pair."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    try:
        pr = bpy.context.preferences.addons["cycles"].preferences
        for kind in ("OPTIX", "CUDA"):
            try:
                pr.compute_device_type = kind
                pr.get_devices()
                if any(d.type == kind for d in pr.devices):
                    for d in pr.devices:
                        d.use = True
                    sc.cycles.device = "GPU"
                    break
            except TypeError:
                continue
    except KeyError:
        pass
    sc.render.bake.margin = 8
    if sc.world is None:
        sc.world = bpy.data.worlds.new("W")
    mats = {m for o in list(obs) + list(highs or []) for m in o.data.materials if m}
    target = None
    if highs:
        target = bpy.data.materials.new("BAKE_TARGET")
        target.use_nodes = True
        for o in obs:
            o.data.materials.clear()
            o.data.materials.append(target)
            for f in o.data.polygons:
                f.material_index = 0
    imgs = {}

    def run(tag, kind, samples, non_color, emit=None):
        img = bpy.data.images.new(f"{name}_{tag}", res, res, alpha=False, float_buffer=False)
        img.colorspace_settings.name = "Non-Color" if non_color else "sRGB"
        undo = []
        for m in mats | ({target} if target else set()):
            nt = m.node_tree
            extra = []
            if not target or m is target:
                t = nt.nodes.new("ShaderNodeTexImage")
                t.image = img
                for n in nt.nodes:
                    n.select = False
                t.select = True
                nt.nodes.active = t
                extra.append(t)
            if emit and m is not target:
                b = nt.nodes["BSDF"]
                e = nt.nodes.new("ShaderNodeEmission")
                s = b.inputs[emit]
                if s.is_linked:
                    nt.links.new(s.links[0].from_socket, e.inputs[0])
                else:
                    v = s.default_value
                    e.inputs[0].default_value = tuple(v) if hasattr(v, "__len__") else (v, v, v, 1)
                out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
                nt.links.new(e.outputs[0], out.inputs[0])
                extra.append(e)
                undo.append((nt, b, out))
            undo.append((nt, extra, None))
        sc.cycles.samples = samples
        bpy.ops.object.select_all(action="DESELECT")
        for o in obs:
            o.select_set(True)
        sc.render.bake.use_clear = True
        if highs:
            for i, (hi, lo) in enumerate(zip(highs, obs)):
                bpy.ops.object.select_all(action="DESELECT")
                hi.select_set(True)
                lo.select_set(True)
                bpy.context.view_layer.objects.active = lo
                bpy.ops.object.bake(type=kind, use_selected_to_active=True, use_cage=True, cage_extrusion=cage[i] if isinstance(cage, (list, tuple)) else cage,
                                    max_ray_distance=ray[i] if isinstance(ray, (list, tuple)) else ray)
                sc.render.bake.use_clear = False
        else:
            bpy.context.view_layer.objects.active = obs[0]
            bpy.ops.object.bake(type=kind)
        for nt, a, out in undo:
            if out is None:
                for n in a:
                    nt.nodes.remove(n)
            else:
                nt.links.new(a.outputs[0], out.inputs[0])
        px = np.empty(res * res * 4, np.float32)
        img.pixels.foreach_get(px)
        imgs[tag] = img
        return px.reshape(-1, 4)

    base = run("BaseColor", "EMIT", 8, False, "Base Color")
    metal = run("Metal", "EMIT", 1, True, "Metallic")
    rough = run("Rough", "EMIT", 4, True, "Roughness")
    ao = run("AO", "AO", 48, True)
    run("Normal", "NORMAL", 8, True)
    ms = np.ones_like(base)
    ms[:, 0], ms[:, 1], ms[:, 2], ms[:, 3] = metal[:, 0], ao[:, 0], 0, 1 - rough[:, 0]
    im = bpy.data.images.new(f"{name}_MS", res, res, alpha=True)
    im.colorspace_settings.name = "Non-Color"
    im.alpha_mode = "CHANNEL_PACKED"
    im.pixels.foreach_set(ms.ravel())
    imgs["MS"] = im
    # A little crevice dirt in the albedo: the game has no SSAO guarantee.
    base[:, :3] *= (0.55 + 0.45 * ao[:, :1])
    imgs["BaseColor"].pixels.foreach_set(base.ravel())
    os.makedirs(out_dir, exist_ok=True)
    for tag in ("BaseColor", "Normal", "MS"):
        i = imgs[tag]
        i.filepath_raw = os.path.join(out_dir, f"T_{name}_{tag}.png")
        i.file_format = "PNG"
        i.save()

    m = bpy.data.materials.new("MAT_" + name)
    m.use_nodes = True
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")

    def tex(i):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = i
        return t
    nt.links.new(tex(imgs["BaseColor"]).outputs[0], b.inputs["Base Color"])
    tm = tex(imgs["MS"])
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(tm.outputs[0], sep.inputs[0])
    nt.links.new(sep.outputs[0], b.inputs["Metallic"])
    inv = nt.nodes.new("ShaderNodeInvert")
    nt.links.new(tm.outputs[1], inv.inputs[1])
    nt.links.new(inv.outputs[0], b.inputs["Roughness"])
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tex(imgs["Normal"]).outputs[0], nm.inputs[1])
    nt.links.new(nm.outputs[0], b.inputs["Normal"])
    for o in obs:
        o.data.materials.clear()
        o.data.materials.append(m)
        for f in o.data.polygons:
            f.material_index = 0
    return m


def export_fbx(obs, path, armature=False):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True,
        object_types={"MESH", "EMPTY", "ARMATURE"} if armature else {"MESH", "EMPTY"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        bake_space_transform=not armature, use_mesh_modifiers=not armature, mesh_smooth_type="FACE",
        use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")


def preview(path, eye, target, res=(1400, 800), lens=50, samples=48, fov=None):
    """Quick Cycles render; eye/target in Unity coordinates."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    w = sc.world or bpy.data.worlds.new("W")
    sc.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.62, 0.72, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.7
    if "PREV_Sun" not in bpy.data.objects:
        for nm, rot, e in (("PREV_Sun", (50, 0, 30), 3.0), ("PREV_Rim", (60, 0, 200), 1.5)):
            d = bpy.data.lights.new(nm, "SUN")
            d.energy, d.angle = e, 0.1
            o = bpy.data.objects.new(nm, d)
            o.rotation_euler = [math.radians(a) for a in rot]
            sc.collection.objects.link(o)
    cd = bpy.data.cameras.new("PREV")
    cd.lens = lens
    cd.clip_start = 0.01
    if fov:
        cd.sensor_fit = "VERTICAL"
        cd.angle = math.radians(fov)
    cam = bpy.data.objects.new("PREV", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.location = u2b(eye)
    cam.rotation_euler = (u2b(target) - u2b(eye)).to_track_quat("-Z", "Y").to_euler()
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.view_settings.view_transform = "AgX"
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
