"""Weapon models: SM_AK47 (+ MagGroup, BoltGroup), SM_Deagle (+ SlideGroup, MagGroup, Hammer), SM_Karambit.

blender -b --python Art/Source/weapons_kit.py -- [nobake] [only=AK47] [res=2048]
only= rebuilds one weapon and takes the others, baked, from Weapons.blend.
Original geometry without brand marks. Positions match the sockets the game code animates:
origin = receiver centre, +Z = muzzle. MagGroup, BoltGroup and SlideGroup pivot at the origin.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kitlib as K  # noqa: E402

ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
MODELS = os.path.join(ROOT, "Assets", "Resources", "Weapons")
TEX = os.path.join(ROOT, "Assets", "Art", "Textures", "Weapons")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ONLY = next((a[5:] for a in ARGS if a.startswith("only=")), None)
RES = next((int(a[4:]) for a in ARGS if a.startswith("res=")), 2048)


def mats():
    M = {}
    M["blued"] = K.material("W_Blued", (0.035, 0.037, 0.042), 0.42, 0.9, (0.02, 0.021, 0.025), 90,
                            wear=(0.42, 0.42, 0.43), wear_amount=0.75)
    M["steel"] = K.material("W_Steel", (0.30, 0.30, 0.31), 0.34, 1.0, (0.2, 0.2, 0.21), 120)
    M["wood"] = K.material("W_Wood", (0.30, 0.105, 0.03), 0.36, 0, (0.15, 0.045, 0.013), 60, bump=0.2,
                           bump_scale=160, grain=(1.6, 0.14, 1.6), wear=(0.42, 0.22, 0.10), wear_amount=0.5)
    M["bakelite"] = K.material("W_Bakelite", (0.22, 0.055, 0.02), 0.33, 0, (0.17, 0.040, 0.015), 70,
                               wear=(0.36, 0.14, 0.07), wear_amount=0.5)
    M["polymer"] = K.material("W_Polymer", (0.016, 0.017, 0.022), 0.62, 0, (0.026, 0.027, 0.032), 300, bump=0.35,
                              bump_scale=900, wear=(0.55, 0.54, 0.52), wear_amount=0.65)
    M["dark"] = K.material("W_Dark", (0.005, 0.005, 0.007), 0.85)
    M["chrome"] = K.material("W_Chrome", (0.76, 0.75, 0.72), 0.27, 0.9, (0.64, 0.63, 0.60), 200,
                             wear=(0.92, 0.91, 0.88), wear_amount=0.7)
    # CARBON CHALK Karambit: obsidian carbon claw blade with razor chalk-white bevel & deep crimson ring/rivets
    M["blade"] = K.material("W_Blade", (0.040, 0.042, 0.050), 0.28, 0.92, (0.024, 0.026, 0.032), 160,
                            wear=(0.96, 0.95, 0.92), wear_amount=1.0, wear_radius=0.0018)
    M["gold"] = K.material("W_Gold", (0.65, 0.025, 0.045), 0.34, 0.20, (0.45, 0.015, 0.030), 70,
                           wear=(0.88, 0.12, 0.16), wear_amount=0.45)
    return M


def laminate(nt, co):
    """Plywood furniture: thin sheets stacked across the gun (X), so curved faces show contour lines."""
    N, L = nt.nodes.new, nt.links.new

    def node(kind, *ins, op=None, out=0):
        n = N(kind)
        if op:
            n.operation = op
        for i, v in enumerate(ins):
            if v is None:
                continue
            if hasattr(v, "node"):
                L(v, n.inputs[i])
            else:
                n.inputs[i].default_value = v
        return n.outputs[out]

    def noise(scale, detail, size=1.0):
        mp = N("ShaderNodeMapping")
        L(co, mp.inputs["Vector"])
        mp.inputs["Scale"].default_value = scale
        n = N("ShaderNodeTexNoise")
        L(mp.outputs[0], n.inputs["Vector"])
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value = size, detail
        return n.outputs["Fac"]
    x = node("ShaderNodeSeparateXYZ", co)
    sheet = node("ShaderNodeMath", node("ShaderNodeMath", x, 560.0, op="MULTIPLY"),
                 node("ShaderNodeMath", noise((34, 5, 34), 2), 4.2, op="MULTIPLY"), op="ADD")
    tone = node("ShaderNodeTexWhiteNoise", None, node("ShaderNodeMath", sheet, op="FLOOR"))
    tone.node.noise_dimensions = "1D"
    glue = node("ShaderNodeMath", node("ShaderNodeMath", sheet, op="FRACT"), 0.14, op="LESS_THAN")
    fibre = noise((900, 16, 900), 4)
    f = node("ShaderNodeMath", node("ShaderNodeMath", tone, 0.62, op="MULTIPLY"),
             node("ShaderNodeMath", fibre, 0.55, op="MULTIPLY"), op="ADD")
    r = N("ShaderNodeValToRGB")
    L(f, r.inputs[0])
    r.color_ramp.elements[0].position, r.color_ramp.elements[0].color = 0.18, (0.140, 0.055, 0.014, 1)
    r.color_ramp.elements[1].position, r.color_ramp.elements[1].color = 0.95, (0.740, 0.390, 0.095, 1)
    e = r.color_ramp.elements.new(0.55)
    e.color = (0.460, 0.220, 0.048, 1)
    m = N("ShaderNodeMix")
    m.data_type = "RGBA"
    L(node("ShaderNodeMath", glue, 0.75, op="MULTIPLY"), m.inputs[0])
    L(r.outputs[0], m.inputs[6])
    m.inputs[7].default_value = (0.035, 0.018, 0.008, 1)
    return m.outputs[2]


def akm_mats(M):
    """CARBON CHALK AK-47: obsidian carbon steel, crisp chalk-white worn edges, kraft-ochre wood & vermilion marks."""
    k = K.material
    M["gun"] = k("A_Gunmetal", (0.022, 0.024, 0.030), 0.44, 0.85, (0.015, 0.017, 0.022), 70, bump=0.10, bump_scale=1500,
                 wear=(0.88, 0.86, 0.83), wear_amount=0.95, wear_radius=0.0014, rounded=0.0009, scratch=0.40)
    M["gunmag"] = k("A_MagSteel", (0.016, 0.018, 0.024), 0.48, 0.85, (0.012, 0.013, 0.018), 26, bump=0.14, bump_scale=1300,
                    wear=(0.82, 0.80, 0.77), wear_amount=0.95, wear_radius=0.0015, rounded=0.0009, scratch=0.55)
    M["bright"] = k("A_BrightSteel", (0.78, 0.76, 0.73), 0.30, 0.92, (0.58, 0.57, 0.54), 110, bump=0.12, bump_scale=900,
                    grain=(1, 0.06, 1), wear=(0.95, 0.94, 0.91), wear_amount=0.75, wear_radius=0.001, rounded=0.0007, scratch=0.35)
    M["lam"] = k("A_Laminate", (0.55, 0.27, 0.06), 0.42, 0, None, 60, bump=0.14, bump_scale=420, grain=(1.6, 0.10, 1.6),
                 wear=(0.86, 0.56, 0.22), wear_amount=0.60, wear_radius=0.0018, rounded=0.0012, color_fn=laminate)
    M["bake"] = k("A_Bakelite", (0.032, 0.033, 0.038), 0.52, 0, (0.020, 0.021, 0.026), 46, bump=0.35, bump_scale=1100,
                  wear=(0.56, 0.55, 0.52), wear_amount=0.65, wear_radius=0.0015, rounded=0.0010)
    M["mark"] = k("A_Mark", (0.98, 0.06, 0.12), 0.5, 0, (0.85, 0.05, 0.10), 300)
    return M


def ribbon(part, mat, path, half_w, thick):
    """Flat steel strip bent in the YZ plane: path = [(z, y)], half_w / thick one value or one per point."""
    n = len(path)
    hw = [half_w] * n if isinstance(half_w, (int, float)) else half_w
    th = [thick] * n if isinstance(thick, (int, float)) else thick
    rings = []
    for i, (z, y) in enumerate(path):
        a, b = path[max(0, i - 1)], path[min(n - 1, i + 1)]
        t = Vector((0, b[1] - a[1], b[0] - a[0])).normalized()
        u = Vector((0, t.z, -t.y))
        c = Vector((0, y, z))
        rings.append([c + Vector((sx * hw[i], 0, 0)) + u * (sy * th[i] / 2) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    part.loft(mat, rings)


def spline(pts, k=4):
    """Catmull-Rom through 2D points."""
    out = []
    for i in range(len(pts) - 1):
        p = [Vector(pts[max(0, min(len(pts) - 1, j))]) for j in (i - 1, i, i + 1, i + 2)]
        for s in range(k):
            t = s / k
            out.append(tuple(0.5 * (2 * p[1] + (p[2] - p[0]) * t + (2 * p[0] - 5 * p[1] + 4 * p[2] - p[3]) * t * t
                                    + (3 * p[1] - p[0] - 3 * p[2] + p[3]) * t ** 3)))
    return out + [tuple(pts[-1])]


def carve(ob, *cutters):
    """Boolean cuts; cutter faces keep the cutter's material."""
    for c in cutters:
        m = ob.modifiers.new("B", "BOOLEAN")
        m.operation, m.object, m.solver = "DIFFERENCE", c, "EXACT"
        m.material_mode = "TRANSFER"
    K.apply_mods(ob)
    for c in cutters:
        bpy.data.objects.remove(c, do_unlink=True)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-5)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = not (len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(34))
    bm.to_mesh(ob.data)
    bm.free()
    return ob


def rivet(p, mat, x, y, z, r=0.0034, h=0.0013):
    s = 1 if x > 0 else -1
    p.tube(mat, [(x - s * 0.0004, y, z), (x + s * h * 0.50, y, z), (x + s * h, y, z)], [r, r * 0.92, r * 0.50], 10)


def rib(part, mat, path, side, width, height):
    """Pressed stiffening rib on a side face: flat top, sloped flanks, fading out at both ends."""
    n, rings = len(path), []
    for i, p in enumerate(path):
        t = (path[min(n - 1, i + 1)] - path[max(0, i - 1)]).normalized()
        w = Vector((0, t.z, -t.y))
        k = 0.0 if i in (0, n - 1) else 1.0
        hw = width / 2 * (0.55 + 0.45 * k)
        rings.append([p + w * (o * hw) + Vector((side * h, 0, 0)) for o, h in ((-1, -0.0006), (-0.55, height * k), (0.55, height * k), (1, -0.0006))])
    part.loft(mat, rings)


def sight_marks(M, y, z0, z1):
    """Range numbers P, 1-10 and their lines on the sight leaf, read from behind the gun."""
    obs = []
    labels = ["P"] + [str(i) for i in range(1, 11)]
    for i, s in enumerate(labels):
        z = z0 + (z1 - z0) * i / 10
        side = -1 if i % 2 else 1
        cu = bpy.data.curves.new("mark", "FONT")
        cu.body, cu.size, cu.resolution_u = s, 0.0046, 1
        cu.align_x, cu.align_y = "CENTER", "CENTER"
        to = bpy.data.objects.new("mark", cu)
        bpy.context.scene.collection.objects.link(to)
        me = bpy.data.meshes.new_from_object(to.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bpy.data.objects.remove(to, do_unlink=True)
        for v in me.vertices:
            v.co = K.u2b((side * 0.0037 + v.co.x, y, z + v.co.y))
        bm = bmesh.new()
        bm.from_mesh(me)
        xs = [side * -0.0010, side * -0.0056]
        bm.faces.new([bm.verts.new(K.u2b((x, y, z + o))) for x, o in ((xs[0], -0.0003), (xs[1], -0.0003), (xs[1], 0.0003), (xs[0], 0.0003))])
        bm.normal_update()
        bmesh.ops.reverse_faces(bm, faces=[f for f in bm.faces if f.normal.z < 0])
        bm.to_mesh(me)
        bm.free()
        me.materials.clear()
        me.materials.append(M["mark"])
        for f in me.polygons:
            f.material_index = 0
        ob = bpy.data.objects.new("mark", me)
        bpy.context.scene.collection.objects.link(ob)
        obs.append(ob)
    return obs


def ak47(M):
    """AKM pattern rifle, 1.04 m. Handguard and grip sizes are what hands.py solved the fingers on: keep them."""
    R = K.ring
    akm_mats(M)
    G = M["gun"]
    parts = []

    def done(p, name, smooth=34):
        parts.append(p.to_object(name, smooth=smooth))
        return parts[-1]

    # --- stamped receiver, with the magazine-well dimples pressed in
    r = K.Part()
    r.side(G, [(-0.135, 0.022), (-0.135, -0.026), (-0.118, -0.040), (0.112, -0.040), (0.128, -0.032), (0.128, 0.022)], 0.0185, bevel=0.0022, seg=2)
    rec = done(r, "receiver")
    cuts = []
    for s in (-1, 1):
        c = K.Part()
        c.box(G, (s * 0.0190, -0.0195, 0.0450), (0.0056, 0.0180, 0.0520), bevel=0.0026, seg=2)
        cuts.append(c.to_object("cut"))
    c = K.Part()                                          # magazine well
    c.box(M["dark"], (0, -0.036, 0.045), (0.0270, 0.030, 0.071))
    cuts.append(c.to_object("cut"))
    carve(rec, *cuts)
    d = K.Part()
    for s in (-1, 1):
        x = s * 0.0185
        for z, y in ((0.094, 0.010), (0.112, 0.010), (0.103, -0.018), (0.119, -0.018), (-0.098, 0.004), (-0.118, 0.004), (-0.112, -0.018)):
            rivet(d, G, x, y, z)
        rivet(d, G, x, -0.012, -0.012, 0.0030)
        rivet(d, G, x, -0.030, 0.090, 0.0027)
        for z, y in ((-0.046, -0.0095), (-0.022, -0.0095)):  # trigger and hammer pins
            d.cyl(G, (x - s * 0.001, y, z), (x + s * 0.0007, y, z), 0.0026, seg=12, chamfer=0.0003)
    # front trunnion and handguard ferrule
    d.loft(G, [R((0, 0.004, z), w, h, p=4.5, n=28) for z, w, h in ((0.124, 0.0195, 0.0235), (0.126, 0.0212, 0.0255), (0.1385, 0.0212, 0.0255), (0.140, 0.0200, 0.0240))])
    d.box(G, (0, 0.0245, -0.1325), (0.026, 0.012, 0.010), bevel=0.0025)                              # rear trunnion
    # selector lever: stamped plate, stiffening rib, finger tab, stop notch
    d.side(G, [(-0.086, 0.010), (-0.083, 0.0175), (-0.074, 0.0195), (-0.060, 0.0170), (0.016, 0.0085), (0.031, 0.0035), (0.033, -0.0010), (0.026, -0.0025),
               (0.012, 0.0005), (-0.062, 0.0070), (-0.074, 0.0035), (-0.083, 0.0045)], 0.0008, x=0.0204, bevel=0.0004, seg=1)
    rib(d, G, [Vector(q) for q in ((0.0208, 0.0128, -0.060), (0.0208, 0.0122, -0.054), (0.0208, 0.0060, 0.002), (0.0208, 0.0052, 0.010))], 1, 0.0056, 0.0017)
    d.box(G, (0.0236, -0.0006, 0.0290), (0.0060, 0.0016, 0.0080), (0, 0, -8), bevel=0.0006)
    d.tube(G, [(0.0185, 0.0115, -0.076), (0.0216, 0.0115, -0.076), (0.0230, 0.0115, -0.076), (0.0234, 0.0115, -0.076)], [0.0072, 0.0072, 0.0060, 0.0032], 18)
    d.box(G, (-0.0192, 0.004, -0.072), (0.0016, 0.0035, 0.026), bevel=0.0006, seg=1)                 # side plate edge, left
    # bottom: guard, trigger, magazine catch
    ribbon(d, G, [(-0.066, -0.0408)] + spline([(-0.056, -0.0412), (-0.0505, -0.0480), (-0.0465, -0.0620), (-0.0380, -0.0700), (-0.0180, -0.0722), (-0.0010, -0.0700),
                                              (0.0068, -0.0600), (0.0080, -0.0460), (0.0125, -0.0412)], 3) + [(0.026, -0.0408)], 0.0060, 0.0017)
    for z in (-0.061, 0.0200):
        for s in (-1, 1):
            d.tube(G, [(s * 0.0035, -0.0410, z), (s * 0.0035, -0.0424, z), (s * 0.0035, -0.0429, z)], [0.0020, 0.0019, 0.0008], 10)
    tp = spline([(-0.0270, -0.0380), (-0.0240, -0.0470), (-0.0250, -0.0570), (-0.0200, -0.0650)], 4)
    ribbon(d, M["bright"], tp, [0.0036 - 0.0006 * i / (len(tp) - 1) for i in range(len(tp))], [0.0060 - 0.0034 * i / (len(tp) - 1) for i in range(len(tp))])
    ribbon(d, G, spline([(0.0120, -0.0390), (0.0135, -0.0480), (0.0160, -0.0580), (0.0130, -0.0655)], 4), 0.0055, 0.0030)
    for s in (-1, 1):
        d.box(G, (s * 0.0068, -0.0440, 0.0135), (0.0016, 0.0100, 0.0110), bevel=0.0006, seg=1)
    done(d, "fittings")

    # --- ribbed dust cover; ejection port cut open, the bolt carrier shows inside
    ribs = (-0.104, -0.079, -0.054, -0.029)
    zs = {-0.1335: 0, -0.1325: 0, -0.129: 0, -0.0150: 0, 0.006: 0, 0.027: 0, 0.048: 0, 0.069: 0, 0.0900: 0, 0.0935: 0}
    for z in ribs:
        for o, h in ((-0.0046, 0), (-0.0021, 0.75), (0.0, 1), (0.0021, 0.75), (0.0046, 0)):
            zs[z + o] = h
    rings = []
    for z in sorted(zs):
        k = {-0.1335: 0.90, -0.1325: 0.96}.get(z, 1.0)
        k = 0.97 if z == 0.0935 else k
        ring = []
        for i in range(21):
            a = math.pi * i / 20
            win = max(0.0, min(1.0, (math.sin(a) - 0.22) / 0.25))
            rad = 1 + zs[z] * win * 0.075
            c, s = math.cos(a), math.sin(a)
            ring.append((math.copysign(abs(c) ** 0.80, c) * 0.0178 * k * rad, 0.0195 + s ** 0.86 * 0.0235 * k * rad, z))
        rings.append(ring)
    p = K.Part()
    p.loft(G, rings)
    cover = done(p, "cover")
    c = K.Part()
    c.box(M["dark"], (0.0115, 0.0285, 0.0375), (0.0350, 0.0165, 0.1040), bevel=0.003, seg=2)
    c2 = K.Part()                                         # slot for the charging handle
    c2.box(M["dark"], (0.0165, 0.0235, -0.0200), (0.0140, 0.0080, 0.0700), bevel=0.002, seg=1)
    carve(cover, c.to_object("cut"), c2.to_object("cut"))
    p = K.Part()
    p.box(G, (0, 0.0290, -0.1350), (0.0100, 0.0135, 0.0060), bevel=0.0018, seg=2)                    # recoil spring guide button
    p.box(M["bright"], (0, 0.0290, -0.1383), (0.0062, 0.0090, 0.0016), bevel=0.0005, seg=1)

    # --- rear sight: base, leaf with range marks, slider, notch
    p.side(G, [(0.0925, 0.022), (0.0925, 0.038), (0.099, 0.0465), (0.124, 0.0480), (0.139, 0.0440), (0.1395, 0.022)], 0.0148, bevel=0.0022, seg=2)
    for s in (-1, 1):
        p.side(G, [(0.100, 0.044), (0.102, 0.0500), (0.112, 0.0530), (0.136, 0.0505), (0.138, 0.043)], 0.0012, x=s * 0.0098, bevel=0.0005, seg=1)
    p.box(G, (0, 0.0527, 0.1060), (0.0150, 0.0022, 0.0620), (-1.0, 0, 0), bevel=0.0006, seg=1)
    p.box(G, (0, 0.0530, 0.0990), (0.0210, 0.0062, 0.0075), (-1.0, 0, 0), bevel=0.0012)              # slider
    p.cyl(G, (0.0100, 0.0530, 0.0990), (0.0126, 0.0530, 0.0990), 0.0029, seg=12, chamfer=0.0004)
    p.cyl(G, (-0.0120, 0.0500, 0.1325), (0.0120, 0.0500, 0.1325), 0.0017, seg=10)
    for s in (-1, 1):
        p.box(G, (s * 0.0046, 0.0578, 0.0760), (0.0058, 0.0090, 0.0040), bevel=0.0007, seg=1)
    p.box(G, (0, 0.0550, 0.0763), (0.0154, 0.0042, 0.0054), bevel=0.0006, seg=1)
    done(p, "rearsight")
    parts += sight_marks(M, 0.05445, 0.1045, 0.1335)

    # --- furniture
    w = K.Part()
    lower = [(0.1395, 0.0198, 0.0222), (0.1415, 0.0218, 0.0242), (0.150, 0.0228, 0.0252), (0.170, 0.0238, 0.0264), (0.195, 0.0245, 0.0271), (0.220, 0.0246, 0.0270),
             (0.250, 0.0241, 0.0262), (0.275, 0.0229, 0.0248), (0.300, 0.0215, 0.0235), (0.3135, 0.0208, 0.0228), (0.3150, 0.0200, 0.0218)]
    w.loft(M["lam"], [R((0, 0.0, z), a, b, p=3.0, n=28) for z, a, b in lower])
    upper = [(0.1420, 0.0135, 0.0120), (0.1440, 0.0158, 0.0138), (0.160, 0.0168, 0.0150), (0.210, 0.0175, 0.0157), (0.260, 0.0169, 0.0150), (0.2840, 0.0158, 0.0138), (0.2860, 0.0140, 0.0122)]
    w.loft(M["lam"], [R((0, 0.0445, z), a, b, p=2.3, n=28) for z, a, b in upper])
    stock = [(-0.1300, -0.0070, 0.0150, 0.0195), (-0.1330, -0.0075, 0.0163, 0.0208), (-0.1500, -0.0100, 0.0168, 0.0218), (-0.1750, -0.0158, 0.0178, 0.0240),
             (-0.2000, -0.0225, 0.0188, 0.0283), (-0.2300, -0.0300, 0.0196, 0.0341), (-0.2650, -0.0385, 0.0202, 0.0412), (-0.3000, -0.0472, 0.0206, 0.0483),
             (-0.3300, -0.0545, 0.0206, 0.0541), (-0.3500, -0.0592, 0.0204, 0.0578)]
    w.loft(M["lam"], [R((0, y, z), a, b, tilt=-8, p=2.9, n=28) for z, y, a, b in stock])
    furn = done(w, "furniture", 50)
    cuts = []
    for s in (-1, 1):                                     # cooling slots in the upper handguard
        for z in (0.190, 0.224):
            c = K.Part()
            c.box(M["dark"], (s * 0.0178, 0.0470, z), (0.0060, 0.0052, 0.0230), bevel=0.0018, seg=2)
            cuts.append(c.to_object("cut"))
    carve(furn, *cuts)
    h = K.Part()
    # handguard retainer with sling loop, gas tube ferrules
    h.loft(G, [R((0, 0.001, z), a, b, p=3.6, n=32) for z, a, b in ((0.3125, 0.0205, 0.0225), (0.3140, 0.0222, 0.0243), (0.3270, 0.0222, 0.0243), (0.3290, 0.0205, 0.0226))])
    h.tube(G, [(-0.0222, 0.004, 0.3205), (-0.0300, 0.005, 0.3205), (-0.0345, 0.000, 0.3205), (-0.0350, -0.012, 0.3205), (-0.0330, -0.021, 0.3205),
               (-0.0270, -0.0235, 0.3205), (-0.0200, -0.0195, 0.3205)], 0.0016, 6)
    h.box(G, (0.0222, -0.004, 0.3205), (0.0040, 0.0150, 0.0070), bevel=0.0012)
    for z in (0.1405, 0.2850):
        h.loft(G, [R((0, 0.0440, z + o), a, b, p=2.3, n=28) for o, a, b in ((0, 0.0150, 0.0130), (0.0008, 0.0176, 0.0154), (0.0052, 0.0176, 0.0154), (0.0060, 0.0150, 0.0130))])
    # steel butt plate, screws, trap door, swivel
    bp = [(-0.3495, -0.0590, 0.0209, 0.0583), (-0.3505, -0.0592, 0.0213, 0.0588), (-0.3585, -0.0608, 0.0213, 0.0588), (-0.3610, -0.0613, 0.0200, 0.0574), (-0.3620, -0.0615, 0.0170, 0.0545)]
    h.loft(M["gunmag"], [R((0, y, z), a, b, tilt=-8, p=2.9, n=28) for z, y, a, b in bp])
    for y in (-0.0230, -0.1000):
        zc = -0.3625 + (y + 0.0615) * math.tan(math.radians(8))
        h.tube(M["bright"], [(0, y, zc + 0.002), (0, y, zc - 0.0006), (0, y, zc - 0.0012)], [0.0046, 0.0044, 0.0022], 14)
    zc = -0.3622
    h.tube(G, [(0, -0.0600, zc + 0.002), (0, -0.0600, zc - 0.0003), (0, -0.0600, zc - 0.0008)], [0.0095, 0.0095, 0.0086], 22)
    h.tube(G, [(-0.0185, -0.066, -0.290), (-0.0222, -0.066, -0.290), (-0.0228, -0.066, -0.290)], [0.0085, 0.0085, 0.0070], 16)
    h.tube(G, [(-0.0215, -0.066, -0.281), (-0.0280, -0.0665, -0.279), (-0.0290, -0.073, -0.2795), (-0.0290, -0.088, -0.284), (-0.0290, -0.0935, -0.290), (-0.0290, -0.088, -0.296),
               (-0.0290, -0.073, -0.3005), (-0.0280, -0.0665, -0.301), (-0.0215, -0.066, -0.299)], 0.0015, 6)
    h.side(G, [(-0.128, 0.0125), (-0.128, 0.0160), (-0.172, 0.0100), (-0.176, 0.0070), (-0.172, 0.0055)], 0.0070, bevel=0.0010, seg=1)        # upper tang
    for z, y in ((-0.146, 0.0137), (-0.163, 0.0113)):
        h.tube(M["bright"], [(0, y - 0.002, z), (0, y + 0.0005, z), (0, y + 0.0010, z)], [0.0032, 0.0031, 0.0016], 12)
    done(h, "furniture_steel")

    # --- pistol grip: bakelite, same size as the old one, swell and flared base
    g = K.Part()
    g.loft(M["bake"], [R((0, y, z), a, b, tilt=-18, p=2.5, plane="yup", n=24) for y, z, a, b in
                       ((-0.0370, -0.0700, 0.0125, 0.0195), (-0.0400, -0.0712, 0.0138, 0.0204), (-0.0520, -0.0760, 0.0149, 0.0190), (-0.0640, -0.0805, 0.0157, 0.0192),
                        (-0.0780, -0.0856, 0.0161, 0.0199), (-0.0920, -0.0906, 0.0161, 0.0204), (-0.1060, -0.0955, 0.0161, 0.0211), (-0.1200, -0.1003, 0.0165, 0.0221),
                        (-0.1285, -0.1032, 0.0166, 0.0222), (-0.1310, -0.1040, 0.0150, 0.0203))])
    for s in (-1, 1):                                     # raised gripping ridges on both sides
        for i in range(7):
            y = -0.0590 - i * 0.0082
            z = -0.0786 + (y + 0.0590) * 0.355
            x = 0.0150 + 0.0011 * min(1.0, i / 3)
            g.tube(M["bake"], [(s * (x - 0.0022), y + 0.0030, z + 0.0125), (s * (x - 0.0002), y + 0.0024, z + 0.0095), (s * (x + 0.0002), y, z),
                               (s * (x - 0.0002), y - 0.0024, z - 0.0095), (s * (x - 0.0022), y - 0.0030, z - 0.0125)], [0.0004, 0.0011, 0.0012, 0.0011, 0.0004], 5)
    g.cyl(M["bright"], (0, -0.1300, -0.1037), (0, -0.1318, -0.1043), 0.0042, seg=14, chamfer=0.0005)
    done(g, "grip", 40)

    # --- barrel group
    b = K.Part()
    b.tube(G, [(0, 0.014, z) for z in (0.130, 0.330, 0.332, 0.440, 0.442, 0.640)], [0.0092, 0.0092, 0.0084, 0.0084, 0.0078, 0.0078], 22)
    n = 48                                                # fluted gas tube
    b.loft(G, [[(math.cos(a) * rr, 0.0445 + math.sin(a) * rr, z) for a, rr in
                [(2 * math.pi * i / n, 0.0098 * k - (0.0011 * f if i % 6 in (2, 3, 4) else 0)) for i in range(n)]]
               for z, k, f in ((0.290, 1, 0), (0.298, 1, 0), (0.301, 1, 1), (0.352, 1, 1), (0.355, 1, 0), (0.376, 1, 0))])
    b.loft(G, [R((0, 0.0445, z), a, a, p=2, n=24) for z, a in ((0.364, 0.0098), (0.365, 0.0112), (0.371, 0.0112), (0.372, 0.0098))])
    for s in (-1, 1):
        for z in (0.378, 0.3845):                          # gas ports
            b.cyl(M["dark"], (s * 0.0088, 0.0470, z), (s * 0.0115, 0.0470, z), 0.0016, seg=10)
    # gas block with the 45 degree port
    b.side(G, [(0.3745, 0.0345), (0.3745, 0.0530), (0.3790, 0.0560), (0.3930, 0.0560), (0.4330, 0.0225), (0.4330, 0.0045), (0.3960, 0.0045), (0.3920, 0.0200), (0.3870, 0.0330)],
           0.0105, bevel=0.0030, seg=2)
    for z0, z1 in ((0.3945, 0.4005), (0.4275, 0.4365)):
        b.loft(G, [R((0, 0.014, z), a, a, p=2, n=20) for z, a in ((z0, 0.0120), (z0 + 0.0008, 0.0138), (z1 - 0.0008, 0.0138), (z1, 0.0120))])
    b.tube(G, [(0, 0.0052, 0.414), (0, -0.0005, 0.414), (0, -0.0075, 0.414)], [0.0060, 0.0058, 0.0046], 14)         # rod guide
    # front sight: base, hood ears, post
    b.side(G, [(0.5600, 0.0035), (0.5600, 0.0230), (0.5690, 0.0440), (0.5720, 0.0590), (0.5945, 0.0590), (0.5965, 0.0440), (0.6040, 0.0240), (0.6040, 0.0035)], 0.0075, bevel=0.0022, seg=2)
    for z0, z1 in ((0.5560, 0.5640), (0.5995, 0.6080)):
        b.loft(G, [R((0, 0.014, z), a, a, p=2, n=20) for z, a in ((z0, 0.0118), (z0 + 0.0009, 0.0136), (z1 - 0.0009, 0.0136), (z1, 0.0118))])
    for s in (-1, 1):
        rings = []
        for i in range(11):
            a = math.radians(168 - 136 * i / 10)           # from the base up and over, open at the top
            c, u = Vector((s * math.sin(a) * 0.0122, 0.0715 + math.cos(a) * 0.0138, 0.5832)), Vector((s * math.sin(a), math.cos(a), 0))
            hw = 0.0052 - 0.0012 * i / 10
            rings.append([c + u * o + Vector((0, 0, zz)) for o, zz in ((-0.0011, -hw), (0.0011, -hw), (0.0011, hw), (-0.0011, hw))])
        b.loft(G, rings)
    b.tube(G, [(0, 0.0570, 0.5832), (0, 0.0625, 0.5832), (0, 0.0630, 0.5832), (0, 0.0738, 0.5832)], [0.0036, 0.0036, 0.0013, 0.0011], 12)
    b.cyl(G, (-0.0088, 0.0500, 0.5832), (0.0088, 0.0500, 0.5832), 0.0034, seg=14, chamfer=0.0004)
    # slant compensator: the cut faces up, the lower lip reaches forward
    seg = 22

    def slant(z, rr, k):
        return [(math.cos(a) * rr, 0.014 + math.sin(a) * rr, z - k * math.sin(a) * rr) for a in [2 * math.pi * i / seg for i in range(seg)]]
    b.loft(G, [slant(0.6080, 0.0095, 0), slant(0.6090, 0.0108, 0), slant(0.6210, 0.0108, 0), slant(0.6225, 0.0119, 0), slant(0.6400, 0.0119, 0.2), slant(0.6660, 0.0119, 1.0),
               slant(0.6662, 0.0112, 1.0), slant(0.6645, 0.0090, 1.0), slant(0.6420, 0.0088, 0.2)], cap=False)
    b.loft(M["dark"], [slant(0.6425, 0.0089, 0.2), slant(0.6420, 0.0050, 0.2), slant(0.6300, 0.0040, 0)])
    # cleaning rod under the barrel
    b.tube(M["bright"], [(0, -0.0038, z) for z in (0.325, 0.6235, 0.6245, 0.6320, 0.6330, 0.6365, 0.6375)], [0.0023, 0.0023, 0.0032, 0.0032, 0.0022, 0.0022, 0.0012], 10)
    done(b, "barrel")
    for o in parts:
        print("PART", o.name, sum(len(f.vertices) - 2 for f in o.data.polygons))
    body = K.join(parts, "SM_AK47")

    # --- 30 round ribbed steel magazine
    def mp(t, off=0.0):
        """Point on the magazine's centre arc; off = distance toward the muzzle."""
        a, rr = math.radians(38 * t), 0.36
        tl = math.radians(4 + 34 * t)
        return Vector((0, -0.030 - rr * math.sin(a) * 0.86 + math.sin(tl) * off, 0.045 + rr * (1 - math.cos(a)) * 0.92 + math.cos(tl) * off)), math.degrees(tl)
    S = M["gunmag"]
    g = K.Part()
    rings = []
    for i in range(15):
        t = i / 14
        c, tl = mp(t)
        rings.append(R(c, 0.0122, 0.0335 - 0.002 * t, tilt=tl, p=6, n=24, plane="yup"))
    g.loft(S, rings)
    for s in (-1, 1):
        for off, t0 in ((-0.0215, 0.20), (-0.0075, 0.20), (0.0065, 0.20), (0.0205, 0.20)):
            path = [mp(t0 + (0.93 - t0) * i / 12, off)[0] + Vector((s * 0.0121, 0, 0)) for i in range(13)]
            rib(g, S, path, s, 0.0088, 0.0019)
        path = [mp(0.155, o)[0] + Vector((s * 0.0121, 0, 0)) for o in (-0.026, -0.022, 0.0, 0.022, 0.026)]                   # cross rib under the receiver
        rib(g, S, path, s, 0.0070, 0.0015)
    spine = [mp(0.10 + 0.86 * i / 12, -0.0335)[0] for i in range(13)]
    ribbon(g, S, [(p.z, p.y) for p in spine], 0.0048, 0.0042)
    c, tl = mp(1.0)                                       # floor plate with rolled edge
    g.loft(S, [R(c + Vector((0, o, -o * 0.75)), a, b, tilt=tl, p=6, n=28, plane="yup") for o, a, b in
               ((0.0035, 0.0128, 0.0330), (0.0030, 0.0146, 0.0352), (-0.0020, 0.0146, 0.0352), (-0.0034, 0.0132, 0.0335))])
    c0 = mp(0.0)[0]                                       # feed lips, follower, locking lugs
    for s in (-1, 1):
        g.box(S, c0 + Vector((s * 0.0088, 0.0035, -0.004)), (0.0040, 0.0090, 0.0500), (-4, 0, s * 18), bevel=0.0010, seg=1)
    g.box(M["bright"], c0 + Vector((0, 0.0005, 0)), (0.0130, 0.0040, 0.0540), (-4, 0, 0), bevel=0.0010, seg=1)
    g.box(S, c0 + Vector((0, -0.012, 0.0330)), (0.0100, 0.0080, 0.0050), (-4, 0, 0), bevel=0.0010, seg=1)
    g.box(S, c0 + Vector((0, -0.014, -0.0345)), (0.0090, 0.0090, 0.0050), (-4, 0, 0), bevel=0.0010, seg=1)
    mag = g.to_object("MagGroup", smooth=34)

    # --- bolt carrier and charging handle
    c = K.Part()
    B = M["bright"]
    c.tube(B, [(0.0048, 0.0262, z) for z in (-0.0140, -0.0130, 0.0500, 0.0520, 0.0700, 0.0710)], [0.0096, 0.0106, 0.0106, 0.0094, 0.0094, 0.0084], 24)
    c.box(B, (0.0122, 0.0232, 0.0190), (0.0080, 0.0066, 0.0600), bevel=0.0012)
    c.box(B, (0.0180, 0.0238, 0.0560), (0.0120, 0.0072, 0.0150), bevel=0.0018)
    hp = [(0.0200, 0.0238, 0.0565), (0.0250, 0.0240, 0.0570), (0.0300, 0.0246, 0.0568), (0.0350, 0.0256, 0.0552), (0.0395, 0.0268, 0.0530), (0.0418, 0.0274, 0.0519), (0.0428, 0.0277, 0.0514)]
    c.tube(B, hp, [0.0048, 0.0042, 0.0038, 0.0040, 0.0046, 0.0034, 0.0014], 14)
    bolt = c.to_object("BoltGroup", smooth=34)
    return body, [mag, bolt]


def deagle_mats(M):
    """CARBON CHALK Deagle: two-tone obsidian frame, bone-chalk machined slide/barrel & vermilion sights."""
    k = K.material
    M["dg"] = k("D_Gunmetal", (0.022, 0.024, 0.030), 0.40, 0.90, (0.015, 0.016, 0.022), 60, bump=0.10, bump_scale=1100, grain=(1, 0.06, 1),
                wear=(0.88, 0.87, 0.84), wear_amount=0.95, wear_radius=0.0013, rounded=0.0008, scratch=0.40)
    M["dgslide"] = k("D_ChalkSlide", (0.74, 0.72, 0.69), 0.36, 0.85, (0.56, 0.55, 0.52), 70, bump=0.08, bump_scale=1200, grain=(1, 0.06, 1),
                     wear=(0.94, 0.93, 0.90), wear_amount=0.75, wear_radius=0.0011, rounded=0.0008, scratch=0.35)
    M["dgdark"] = k("D_DarkSteel", (0.012, 0.013, 0.017), 0.50, 0.85, (0.008, 0.009, 0.012), 70, bump=0.12, bump_scale=1300,
                    wear=(0.55, 0.54, 0.52), wear_amount=0.80, wear_radius=0.0009, rounded=0.0006, scratch=0.35)
    M["dgbright"] = k("D_BareSteel", (0.82, 0.81, 0.78), 0.28, 0.95, (0.66, 0.65, 0.62), 60, bump=0.05, bump_scale=1400,
                      wear=(0.95, 0.94, 0.91), wear_amount=0.65, wear_radius=0.001, rounded=0.0006, scratch=0.35)
    M["dgrub"] = k("D_Rubber", (0.014, 0.015, 0.018), 0.78, 0, (0.010, 0.011, 0.014), 60, bump=0.35, bump_scale=1400,
                   wear=(0.24, 0.24, 0.25), wear_amount=0.5, wear_radius=0.0016, rounded=0.0010)
    M["dgstip"] = k("D_Stipple", (0.012, 0.013, 0.016), 0.86, 0, (0.022, 0.023, 0.026), 620, bump=1.0, bump_scale=620,
                    wear=(0.22, 0.22, 0.23), wear_amount=0.5, wear_radius=0.0014, rounded=0.0008)
    M["dgsight"] = k("D_Sight", (0.014, 0.015, 0.019), 0.65, 0.3, None, 200, bump=0.1, bump_scale=1500,
                     wear=(0.65, 0.64, 0.62), wear_amount=0.55, wear_radius=0.0007, rounded=0.0005)
    return M


def deagle(M):
    """Heavy .50 pistol: fixed triangular barrel, short slide. Grip size is what hands.py solved the fingers on: keep it."""
    R = K.ring
    deagle_mats(M)
    G, S, D, B = M["dg"], M["dgslide"], M["dgdark"], M["dgbright"]
    cy = 0.0300                                             # bore axis

    def sec(half):
        pts = half + [(-x, y) for x, y in reversed(half)]
        return lambda z, k=1.0: [(x * k, 0.028 + (y - 0.028) * k, z) for x, y in pts]
    parts = []

    # --- fixed barrel: flat rib, bevelled flanks, two scope slots, recessed bore
    bar = sec([(0.0150, 0.0000), (0.0170, 0.0026), (0.0172, 0.0285), (0.0164, 0.0315), (0.0080, 0.0520), (0.0070, 0.0545), (0.0062, 0.0572)])
    b = K.Part()
    b.loft(S, [bar(0.0550, 0.94), bar(0.0565), bar(0.1745), bar(0.1760, 0.985), bar(0.1770, 0.95)])
    barrel = b.to_object("barrel", smooth=24)
    cuts = []
    for z in (0.0820, 0.1180):
        c = K.Part()
        c.box(D, (0, 0.0575, z), (0.040, 0.0076, 0.0056), bevel=0.0006, seg=1)
        cuts.append(c.to_object("cut"))
    c = K.Part()                                            # crown and bore
    c.tube(B, [(0, cy, z) for z in (0.1800, 0.1768, 0.1752, 0.1748)], [0.0112, 0.0108, 0.0092, 0.0068], 44)
    cuts.append(c.to_object("cut"))
    c = K.Part()
    c.tube(M["dark"], [(0, cy, 0.1780), (0, cy, 0.1400)], 0.0066, 36)
    cuts.append(c.to_object("cut"))
    parts.append(carve(barrel, *cuts))

    b = K.Part()
    # bare steel chamber in the ejection port, with the barrel lug below it
    b.tube(B, [(0, cy, z) for z in (-0.0085, -0.0070, 0.0200, 0.0215, 0.0235, 0.0250, 0.0600)], [0.0128, 0.0142, 0.0142, 0.0134, 0.0134, 0.0146, 0.0146], 44)
    b.tube(M["dark"], [(0, cy, -0.0080), (0, cy, -0.0088)], [0.0076, 0.0070], 20)
    b.side(G, [(-0.0060, -0.002), (-0.0060, 0.0200), (0.0560, 0.0200), (0.0560, -0.002)], 0.0132, bevel=0.0010, seg=1)
    # front sight: ramped blade on a base
    b.side(M["dgsight"], [(0.1400, 0.0568), (0.1400, 0.0590), (0.1715, 0.0590), (0.1730, 0.0568)], 0.0046, bevel=0.0006, seg=1)
    b.side(M["dgsight"], [(0.1430, 0.0580), (0.1480, 0.0615), (0.1640, 0.0705), (0.1672, 0.0705), (0.1690, 0.0580)], 0.0017, bevel=0.0004, seg=1)
    parts.append(b.to_object("chamber", smooth=34))

    # --- frame with dust cover
    f = K.Part()
    f.side(G, [(-0.0800, -0.0010), (-0.0890, -0.0040), (-0.0900, -0.0110), (-0.0760, -0.0250), (-0.0200, -0.0320), (0.0280, -0.0310), (0.0400, -0.0270),
               (0.0480, -0.0170), (0.1715, -0.0170), (0.1745, -0.0140), (0.1745, -0.0010)], 0.0155, bevel=0.0022, seg=4)
    # beavertail, curved over the hand
    tail = spline([(-0.0640, -0.0120), (-0.0800, -0.0090), (-0.0930, -0.0074), (-0.1035, -0.0088), (-0.1085, -0.0112)], 4)
    n = len(tail) - 1
    rings = []
    for i, (z, y) in enumerate(tail):
        t = i / n
        rings.append(R((0, y, z), 0.0150 - 0.0055 * t ** 2 - (0.0025 if i == n else 0), 0.0070 - 0.0042 * t - (0.0012 if i == n else 0), tilt=-18 * t, p=3.0, n=32))
    f.loft(G, rings)
    # Picatinny rail: neck and separate teeth
    f.box(G, (0, -0.0185, 0.1095), (0.0150, 0.0060, 0.1250), bevel=0.0008, seg=1)
    tooth = [(0.0078, -0.0175), (0.0106, -0.0200), (0.0106, -0.0222), (0.0082, -0.0250)]
    tooth = tooth + [(-x, y) for x, y in reversed(tooth)]
    for i in range(12):
        z = 0.0515 + i * 0.0105
        f.loft(G, [[(x * k, -0.0212 + (y + 0.0212) * k, zz) for x, y in tooth] for zz, k in ((z, 0.94), (z + 0.0005, 1), (z + 0.0049, 1), (z + 0.0054, 0.94))])
    # squared trigger guard with a ribbed front
    gp = [(0.0330, -0.0270), (0.0338, -0.0360), (0.0345, -0.0600), (0.0342, -0.0625), (0.0332, -0.0648), (0.0315, -0.0664), (0.0292, -0.0675), (0.0240, -0.0680)] + \
        spline([(0.0000, -0.0680), (-0.0140, -0.0655), (-0.0250, -0.0590), (-0.0320, -0.0500), (-0.0390, -0.0430)], 5)
    ribbon(f, G, gp, [0.0058] + [0.0055] * 7 + [0.0052] * (len(gp) - 8), 0.0042)
    for i in range(6):
        f.box(G, (0, -0.0400 - i * 0.0036, 0.0364 + i * 0.0001), (0.0096, 0.0017, 0.0012), bevel=0.0004, seg=1)
    tp = spline([(0.0010, -0.0280), (0.0035, -0.0380), (0.0010, -0.0480), (0.0050, -0.0575)], 5)
    ribbon(f, D, tp, [0.0042 - 0.0008 * i / (len(tp) - 1) for i in range(len(tp))], [0.0078 - 0.0048 * i / (len(tp) - 1) for i in range(len(tp))])
    for s in (-1, 1):                                       # frame pins
        for z, y, r in ((0.0020, -0.0225, 0.0024), (-0.0520, -0.0150, 0.0027), (-0.0680, -0.0115, 0.0020)):
            f.tube(D, [(s * 0.0150, y, z), (s * 0.0158, y, z), (s * 0.0161, y, z)], [r, r, r * 0.8], 14)
    # left side: takedown latch, slide release
    f.tube(D, [(-0.0150, -0.0095, 0.0405), (-0.0176, -0.0095, 0.0405), (-0.0182, -0.0095, 0.0405)], [0.0056, 0.0056, 0.0046], 22)
    f.side(D, [(0.0380, -0.0100), (0.0385, -0.0215), (0.0405, -0.0235), (0.0430, -0.0215), (0.0435, -0.0100)], 0.0013, x=-0.0168, bevel=0.0005, seg=1)
    f.side(D, [(-0.0330, -0.0070), (-0.0330, -0.0120), (-0.0290, -0.0135), (-0.0120, -0.0130), (0.0160, -0.0118), (0.0200, -0.0090), (0.0160, -0.0062), (-0.0120, -0.0050), (-0.0200, -0.0040)],
           0.0011, x=-0.0164, bevel=0.0005, seg=1)
    f.box(D, (-0.0185, -0.0092, -0.0255), (0.0046, 0.0066, 0.0130), bevel=0.0010, seg=2)
    for i in range(5):
        f.box(D, (-0.0208, -0.0092, -0.0303 + i * 0.0024), (0.0012, 0.0062, 0.0011), bevel=0.0003, seg=1)
    f.tube(D, [(-0.0160, -0.0090, 0.0130), (-0.0180, -0.0090, 0.0130), (-0.0184, -0.0090, 0.0130)], [0.0034, 0.0034, 0.0026], 16)
    # magazine release with a guard ring
    f.tube(G, [(-0.0135, -0.0420, -0.0345), (-0.0172, -0.0420, -0.0345), (-0.0177, -0.0420, -0.0345)], [0.0064, 0.0064, 0.0056], 22)
    f.tube(D, [(-0.0160, -0.0420, -0.0345), (-0.0196, -0.0420, -0.0345), (-0.0201, -0.0420, -0.0345)], [0.0044, 0.0044, 0.0036], 18)
    parts.append(f.to_object("frame", smooth=34))

    # --- wraparound rubber grip
    g = K.Part()
    shape = ((-0.0200, -0.0510, 0.0150, 0.0300), (-0.0270, -0.0532, 0.0158, 0.0285), (-0.0340, -0.0555, 0.0165, 0.0275), (-0.0470, -0.0595, 0.0172, 0.0272), (-0.0600, -0.0635, 0.0177, 0.0272),
             (-0.0780, -0.0687, 0.0179, 0.0274), (-0.0950, -0.0735, 0.0180, 0.0278), (-0.1120, -0.0781, 0.0181, 0.0284), (-0.1280, -0.0825, 0.0182, 0.0290), (-0.1440, -0.0868, 0.0179, 0.0294))
    g.loft(M["dgrub"], [R((0, y, z), w, h, tilt=-14, p=2.9, plane="yup", n=48) for y, z, w, h in shape])
    g.loft(G, [R((0, y, z), w, h, tilt=-14, p=2.9, plane="yup", n=48) for y, z, w, h in                              # steel heel
               ((-0.1425, -0.0864, 0.0168, 0.0285), (-0.1440, -0.0868, 0.0183, 0.0299), (-0.1500, -0.0884, 0.0183, 0.0300), (-0.1512, -0.0888, 0.0172, 0.0290))])
    g.loft(M["dark"], [R((0, y, z), 0.0122, 0.0228, tilt=-14, p=4, plane="yup", n=24) for y, z in ((-0.1490, -0.0882), (-0.1520, -0.0890))])
    a = math.radians(14)

    def zax(y):                                            # grip centre line
        return -0.0555 + (y + 0.034) * 0.287
    for s in (-1, 1):                                       # stippled side panels
        rows = []
        for y, ha, hb, d in ((-0.0520, 0.0120, 0.0100, -0.0012), (-0.0535, 0.0135, 0.0120, 0.0009), (-0.0700, 0.0165, 0.0160, 0.0011), (-0.0950, 0.0172, 0.0168, 0.0011),
                             (-0.1200, 0.0178, 0.0174, 0.0010), (-0.1330, 0.0160, 0.0150, 0.0009), (-0.1345, 0.0145, 0.0135, -0.0012)):
            w = 0.0172 if y > -0.06 else 0.0179
            row = []
            for u, e in ((-1.0, -0.0030), (-0.94, 0.0), (-0.5, 1.0), (0.0, 1.15), (0.5, 1.0), (0.94, 0.0), (1.0, -0.0030)):
                o = u * (ha if u > 0 else hb)
                x = w * (1 - (abs(o) / 0.0275) ** 2.9) ** (1 / 2.9) + d + (e if e < 0 else 0)
                row.append((s * x, y - o * math.sin(a), zax(y) + o * math.cos(a)))
            # close the strip on the inside
            rows.append(row + [(s * 0.010, p[1], p[2]) for p in (row[-1], row[0])])
        g.loft(M["dgstip"], rows)
        g.tube(D, [(s * 0.0170, -0.1385, zax(-0.1385)), (s * 0.0187, -0.1385, zax(-0.1385)), (s * 0.0190, -0.1385, zax(-0.1385))], [0.0038, 0.0038, 0.0030], 16)
        g.box(M["dark"], (s * 0.0190, -0.1385, zax(-0.1385)), (0.0004, 0.0010, 0.0056), (30, 0, 0))
    for i in range(13):                                     # ribbed backstrap
        y = -0.0560 - i * 0.0063
        z = zax(y) - 0.0260 - 0.0016 * max(0.0, (-y - 0.06) / 0.085)
        g.box(M["dgrub"], (0, y + 0.0070, z + 0.0002), (0.0140, 0.0026, 0.0016), (-14, 0, 0), bevel=0.0006, seg=1)
    parts.append(g.to_object("grip", smooth=40))
    body = K.join(parts, "SM_Deagle")

    # --- short slide: angled serrations, arms reaching along the chamber
    sl = sec([(0.0155, 0.0000), (0.0174, 0.0024), (0.0177, 0.0290), (0.0168, 0.0320), (0.0102, 0.0500), (0.0086, 0.0550), (0.0070, 0.0566)])
    s = K.Part()
    s.loft(S, [sl(-0.0835, 0.93), sl(-0.0825, 0.975), sl(-0.0808), sl(-0.0125), sl(-0.0112, 0.975)])
    block = s.to_object("block", smooth=24)
    cuts = []
    for sd in (-1, 1):
        for i in range(9):
            c = K.Part()
            c.box(D, (sd * 0.0183, 0.0185, -0.0545 + i * 0.0046), (0.0034, 0.0250, 0.0034), (14, 45, 0))
            cuts.append(c.to_object("cut"))
    c = K.Part()                                            # channel the hammer swings in
    c.box(M["dark"], (0, 0.0130, -0.0830), (0.0094, 0.0300, 0.0120), bevel=0.0008, seg=1)
    cuts.append(c.to_object("cut"))
    sparts = [carve(block, *cuts)]
    s = K.Part()
    for sd in (-1, 1):
        s.side(S, [(-0.0140, 0.0004), (-0.0140, 0.0240), (-0.0070, 0.0190), (0.0440, 0.0165), (0.0530, 0.0100), (0.0530, 0.0004)], 0.0019, x=sd * 0.0157, bevel=0.0008, seg=2)
        # thumb safety: hub, lever, serrated pad
        s.tube(D, [(sd * 0.0170, 0.0120, -0.0705), (sd * 0.0196, 0.0120, -0.0705), (sd * 0.0203, 0.0120, -0.0705)], [0.0056, 0.0056, 0.0046], 22)
        s.side(D, [(-0.0735, 0.0150), (-0.0660, 0.0160), (-0.0520, 0.0125), (-0.0490, 0.0090), (-0.0520, 0.0062), (-0.0680, 0.0078), (-0.0740, 0.0090)], 0.0013, x=sd * 0.0193, bevel=0.0005, seg=1)
        for i in range(5):
            s.box(D, (sd * 0.0208, 0.0096, -0.0605 + i * 0.0022), (0.0015, 0.0052, 0.0011), bevel=0.0003, seg=1)
    # bolt face with extractor
    s.tube(B, [(0, cy, -0.0130), (0, cy, -0.0100), (0, cy, -0.0092)], [0.0118, 0.0118, 0.0108], 24)
    s.box(B, (0.0117, cy + 0.0030, -0.0230), (0.0098, 0.0052, 0.0260), bevel=0.0010, seg=1)
    # rear sight: dovetailed base, trapezoid notch
    s.side(M["dgsight"], [(-0.0755, 0.0555), (-0.0745, 0.0602), (-0.0610, 0.0602), (-0.0585, 0.0555)], 0.0104, bevel=0.0007, seg=1)
    for sd in (-1, 1):
        pts = [(sd * 0.0021, 0.0590), (sd * 0.0034, 0.0692), (sd * 0.0078, 0.0692), (sd * 0.0102, 0.0590)]
        s.loft(M["dgsight"], [[(x, y - dy * (y > 0.06), z) for x, y in pts] for z, dy in ((-0.0742, 0.0006), (-0.0738, 0), (-0.0690, 0), (-0.0630, 0.0050))])
    sparts.append(s.to_object("slidebits", smooth=34))
    slide = K.join(sparts, "SlideGroup")

    # --- magazine
    g = K.Part()
    g.loft(D, [R((0, y, z), w, h, tilt=-14, p=4.5, plane="yup", n=24) for y, z, w, h in
               ((-0.0290, -0.0542, 0.0090, 0.0205), (-0.0360, -0.0562, 0.0112, 0.0215), (-0.1530, -0.0892, 0.0112, 0.0215))])
    g.box(B, (0, -0.0285, -0.0541), (0.0110, 0.0030, 0.0350), (-14, 0, 0), bevel=0.0008, seg=1)                       # follower
    for sd in (-1, 1):
        g.box(D, (sd * 0.0078, -0.0285, -0.0570), (0.0028, 0.0070, 0.0320), (-14, 0, sd * 16), bevel=0.0007, seg=1)
        for i in range(6):                                  # witness holes
            y = -0.0620 - i * 0.0130
            g.cyl(M["dark"], (sd * 0.0105, y, zax(y) - 0.0110), (sd * 0.01135, y, zax(y) - 0.0110), 0.0017, seg=12)
    g.loft(D, [R((0, y, z), w, h, tilt=-14, p=3.0, plane="yup", n=48) for y, z, w, h in
               ((-0.1518, -0.0889, 0.0170, 0.0288), (-0.1526, -0.0891, 0.0181, 0.0299), (-0.1595, -0.0911, 0.0183, 0.0302), (-0.1615, -0.0916, 0.0172, 0.0290))])
    mag = g.to_object("MagGroup", smooth=34)

    # --- spur hammer; the game turns it about this pivot
    piv = (0, 0.004, -0.083)
    h = K.Part()
    hp = spline([(-0.0790, -0.0020), (-0.0785, 0.0120), (-0.0835, 0.0235), (-0.0900, 0.0275), (-0.1005, 0.0292)], 4)
    hb = spline([(-0.1025, 0.0262), (-0.0950, 0.0222), (-0.0905, 0.0150), (-0.0880, 0.0060), (-0.0870, -0.0020)], 4)
    h.side(D, hp + hb, 0.0037, bevel=0.0007, seg=2)
    for i in range(5):                                      # spur serrations
        t = i / 4
        h.box(D, (0, 0.0285 + 0.0011 * t, -0.0915 - 0.0090 * t), (0.0076, 0.0014, 0.0011), (-8, 0, 0), bevel=0.0003, seg=1)
    h.cyl(B, (-0.0041, 0.0040, -0.0830), (0.0041, 0.0040, -0.0830), 0.0030, seg=16, chamfer=0.0004)
    ham = h.to_object("Hammer", pivot=piv, smooth=34)
    return body, [slide, mag, ham]


def karambit(M):
    R = K.ring
    b = K.Part()
    # Finger ring around the spin pivot (z = -0.02)
    seg = 40
    b.tube(M["gold"], [(0, math.sin(2 * math.pi * i / seg) * 0.0205, -0.020 + math.cos(2 * math.pi * i / seg) * 0.0205) for i in range(seg)],
           0.0046, 14, closed=True)
    b.tube(M["blade"], [(0, math.sin(2 * math.pi * i / seg) * 0.0168, -0.020 + math.cos(2 * math.pi * i / seg) * 0.0168) for i in range(seg)],
           0.0026, 8, closed=True)
    # Full tang + contoured scales following one arc
    def arc(t):
        z = 0.002 + 0.118 * t
        return Vector((0, 0.004 + 0.020 * math.sin(t * math.pi * 0.72), z)), 14 - 42 * t
    b.loft(M["blade"], [R(arc(t)[0], 0.0024, 0.0128, tilt=arc(t)[1], p=3) for t in [i / 14 for i in range(15)]])
    for sd in (-1, 1):
        rings = []
        for i in range(19):
            t = 0.06 + 0.92 * i / 18
            c, tl = arc(t)
            grooves = 0.0017 * math.cos(t * math.pi * 2 * 2.6)
            end = min(1.0, min(i, 18 - i) / 2.0 * 0.55 + 0.45)
            rings.append(R(c + Vector((sd * 0.0055, grooves * 0.6, 0)), 0.0058 * end, (0.0138 + grooves) * (0.75 + 0.25 * end), tilt=tl, p=2.5, n=18))
        b.loft(M["polymer"], rings)
        for t in (0.2, 0.52, 0.84):
            c, _ = arc(t)
            b.cyl(M["gold"], c + Vector((sd * 0.010, 0, 0)), c + Vector((sd * 0.0122, 0, 0)), 0.0033, seg=14, chamfer=0.0006)
    # Curved claw blade: diamond section that thins toward the inner edge
    spine, edge = [], []
    for i in range(25):
        t = i / 24
        a = math.radians(98 - 108 * t)                      # along the claw
        cy, cz, rad = -0.071, 0.128, 0.094
        o = Vector((0, cy + math.sin(a) * rad, cz + math.cos(a) * rad))
        w = 0.030 * (1 - t) ** 0.62 + 0.0004
        i_ = Vector((0, cy + math.sin(a) * (rad - w), cz + math.cos(a) * (rad - w)))
        spine.append(o)
        edge.append(i_)
    rings = []
    for i, (o, e) in enumerate(zip(spine, edge)):
        t = i / 24
        th = 0.0030 * (1 - t) ** 0.5 + 0.0003
        m1, m2 = o.lerp(e, 0.10), o.lerp(e, 0.48)
        rings.append([o, m1 + Vector((th, 0, 0)), m2 + Vector((th * 0.92, 0, 0)), e, m2 - Vector((th * 0.92, 0, 0)), m1 - Vector((th, 0, 0))])
    b.loft(M["blade"], rings)
    b.box(M["blade"], (0, 0.018, 0.123), (0.0105, 0.034, 0.0055), (14, 0, 0), bevel=0.0014)      # guard
    return b.to_object("SM_Karambit", smooth=28), []


def from_blend(name):
    """Finished weapon out of Weapons.blend."""
    with bpy.data.libraries.load(os.path.join(HERE, "Weapons.blend")) as (src, dst):
        dst.objects = [o for o in src.objects if o == "SM_" + name or o.startswith(name + "_")]
    for lib in list(bpy.data.libraries):                    # objects are appended copies; a listed library blocks saving over it
        bpy.data.libraries.remove(lib)
    for o in dst.objects:
        bpy.context.scene.collection.objects.link(o)
    body = next(o for o in dst.objects if o.name == "SM_" + name)
    return body, [o for o in dst.objects if o != body]


def main():
    K.reset()
    M = mats()
    out = {}
    for name, fn in (("AK47", ak47), ("Deagle", deagle), ("Karambit", karambit)):
        body, kids = from_blend(name) if ONLY and name != ONLY else fn(M)
        out[name] = (body, kids)
    prev = os.environ.get("KIT_PREVIEW")
    if "nobake" not in ARGS:
        for name, (body, kids) in out.items():
            if ONLY and name != ONLY:
                continue
            for n2, (b2, k2) in out.items():
                for o in [b2] + k2:
                    o.hide_render = n2 != name
            K.unwrap([body] + kids, *((0.0015,) if name != "Karambit" else ()))
            if name != "Karambit":                          # moving parts apart: no baked shadow where they leave
                for i, o in enumerate(kids):
                    o.location.x += 2.0 * (i + 1)
            K.bake_set([body] + kids, name, TEX, RES)
            if name != "Karambit":
                for i, o in enumerate(kids):
                    o.location.x -= 2.0 * (i + 1)
                bpy.context.view_layer.update()
            # Blender names are unique per file, the game looks parts up by their plain name.
            plain = [k.name.split(".")[0] for k in kids]
            for k, n in zip(kids, plain):
                k.parent = body
                k.name = n
            K.export_fbx([body] + kids, os.path.join(MODELS, body.name + ".fbx"))
            for k, n in zip(kids, plain):
                k.name = f"{name}_{n}"
    for name, (body, kids) in out.items():
        print("TRIS", name, sum(len(p.vertices) - 2 for o in [body] + kids for p in o.data.polygons))
        for n2, (b2, k2) in out.items():
            for o in [b2] + k2:
                o.hide_render = n2 != name
        if prev:
            t, d = {"AK47": ((0, -0.02, 0.15), 1.35), "Deagle": ((0, -0.04, 0.045), 0.62), "Karambit": ((0, -0.03, 0.09), 0.5)}[name]
            if ONLY and name != ONLY:
                continue
            K.preview(f"{prev}/w_{name}.png", (t[0] + d * 0.85, t[1] + d * 0.3, t[2] - d * 0.45), t)
            if name == "AK47":
                K.preview(f"{prev}/w_{name}_left.png", (-1.35, 0.15, 0.15), t, res=(1800, 800), lens=42)
                K.preview(f"{prev}/w_{name}_right.png", (1.35, 0.10, 0.15), t, res=(1800, 800), lens=42)
                K.preview(f"{prev}/w_{name}_rec.png", (0.34, 0.20, -0.10), (0, 0.0, 0.03), lens=50)
                K.preview(f"{prev}/w_{name}_front.png", (0.30, 0.16, 0.80), (0, 0.02, 0.50), lens=50)
                K.preview(f"{prev}/w_{name}_sight.png", (-0.05, 0.20, -0.12), (0, 0.04, 0.10), lens=60)
            if name == "Deagle":
                K.preview(f"{prev}/w_{name}_left.png", (-0.48, 0.03, 0.03), t, res=(1600, 1000), lens=48)
                K.preview(f"{prev}/w_{name}_right.png", (0.48, 0.03, 0.03), t, res=(1600, 1000), lens=48)
                K.preview(f"{prev}/w_{name}_rear.png", (-0.14, 0.15, -0.27), (0, 0.01, 0.0), lens=55)
                K.preview(f"{prev}/w_{name}_front.png", (0.16, 0.10, 0.36), (0, 0.01, 0.10), lens=55)
    for n2, (b2, k2) in out.items():
        for o in [b2] + k2:
            o.hide_render = False
    if "nobake" not in ARGS:
        for o in [o for o in bpy.data.objects if o.name.startswith("PREV_")]:
            bpy.data.objects.remove(o, do_unlink=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Weapons.blend"), compress=True)


main()
