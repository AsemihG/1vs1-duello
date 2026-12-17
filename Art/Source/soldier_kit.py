"""Rigged soldier SM_Soldier.fbx: one skinned mesh (~18k triangles), one texture set, 19 bones.

blender -b --python Art/Source/soldier_kit.py [-- nobake] [dense] [res=2048]
Gas mask and cloth hood, slate jacket, olive-grey vest. No insignia or brand marks, all original.
Authored in Unity coordinates (faces +Z, feet at y = 0, 1.80 m). Every part is modelled dense
(fabric folds, seams, bevels), decimated to its `tris` budget and baked dense -> light.
HumanCharacter.cs poses the bones by name and puts the hitboxes on them: do not move J.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import hands as H  # noqa: E402
import kitlib as K  # noqa: E402

ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RES = next((int(a[4:]) for a in ARGS if a.startswith("res=")), 2048)
V = Vector

# ------------------------------------------------------------------ skeleton
ARM_DIR = V((0.62, -0.785, 0.0)).normalized()
SH, UP, FO = 0.190, 0.285, 0.255
J = {
    "Hips": (None, V((0, 0.96, 0)), V((0, 1.08, 0))),
    "Spine": ("Hips", V((0, 1.08, 0)), V((0, 1.26, -0.01))),
    "Chest": ("Spine", V((0, 1.26, -0.01)), V((0, 1.49, -0.015))),
    "Neck": ("Chest", V((0, 1.49, -0.015)), V((0, 1.575, 0.0))),
    "Head": ("Neck", V((0, 1.575, 0.0)), V((0, 1.79, 0.0))),
}
for tag, s in (("L", -1), ("R", 1)):
    d = V((ARM_DIR.x * s, ARM_DIR.y, 0))
    sh = V((SH * s, 1.432, -0.02))
    el = sh + d * UP
    wr = el + (d + V((0, 0, 0.10))).normalized() * FO
    J["Clavicle" + tag] = ("Chest", V((0.03 * s, 1.44, -0.01)), sh)
    J["UpperArm" + tag] = ("Clavicle" + tag, sh, el)
    J["Forearm" + tag] = ("UpperArm" + tag, el, wr)
    J["Hand" + tag] = ("Forearm" + tag, wr, wr + (wr - el).normalized() * 0.09)
    hip, kn, an = V((0.098 * s, 0.925, 0)), V((0.112 * s, 0.505, 0.012)), V((0.120 * s, 0.095, -0.025))
    J["Thigh" + tag] = ("Hips", hip, kn)
    J["Shin" + tag] = ("Thigh" + tag, kn, an)
    J["Foot" + tag] = ("Shin" + tag, an, V((0.135 * s, 0.03, 0.13)))


def mats():
    """CARBON CHALK rival palette: bone-white hood/coat, obsidian ink mask/straps/boots, vermilion visor."""
    k = K.material
    M = H.glove_materials()
    M["glove"] = k("S_Glove", (0.014, 0.015, 0.018), 0.72, 0, (0.022, 0.024, 0.028), 90, bump=0.35, bump_scale=700)
    M["cloth"] = k("S_Jacket", (0.820, 0.800, 0.760), 0.92, 0, (0.520, 0.505, 0.480), 22, bump=0.5, bump_scale=520,
                   wear=(0.940, 0.925, 0.895), wear_amount=0.35, wear_radius=0.004)
    M["trouser"] = k("S_Trouser", (0.720, 0.700, 0.665), 0.93, 0, (0.440, 0.430, 0.410), 24, bump=0.5, bump_scale=480,
                     wear=(0.860, 0.840, 0.805), wear_amount=0.35, wear_radius=0.004)
    M["hood"] = k("S_Hood", (0.875, 0.855, 0.815), 0.95, 0, (0.580, 0.565, 0.535), 30, bump=0.5, bump_scale=560)
    M["mask"] = k("S_MaskRubber", (0.012, 0.013, 0.016), 0.58, 0, (0.020, 0.022, 0.026), 70, bump=0.15, bump_scale=600,
                  wear=(0.045, 0.045, 0.048), wear_amount=0.45, wear_radius=0.002)
    M["lens"] = k("S_Lens", (0.010, 0.010, 0.014), 0.18, 0.0, (0.018, 0.018, 0.024), 8)
    M["blue"] = k("S_Blue", (0.024, 0.025, 0.030), 0.55, 0, (0.016, 0.017, 0.022), 60,
                  wear=(0.12, 0.12, 0.14), wear_amount=0.35, wear_radius=0.0015)
    M["metal"] = k("S_Metal", (0.045, 0.048, 0.055), 0.42, 0.85, (0.032, 0.034, 0.040), 90,
                   wear=(0.45, 0.44, 0.42), wear_amount=0.75, wear_radius=0.0015)
    M["polymer"] = k("S_Polymer", (0.015, 0.016, 0.020), 0.55, 0, (0.022, 0.024, 0.028), 120, bump=0.2, bump_scale=900,
                     wear=(0.08, 0.08, 0.085), wear_amount=0.55, wear_radius=0.0015)
    M["vest"] = k("S_Vest", (0.640, 0.625, 0.595), 0.90, 0, (0.380, 0.370, 0.350), 34, bump=0.5, bump_scale=560,
                  wear=(0.820, 0.800, 0.765), wear_amount=0.45, wear_radius=0.003)
    M["web"] = k("S_Web", (0.018, 0.020, 0.025), 0.90, 0, (0.014, 0.015, 0.019), 60, bump=0.4, bump_scale=700,
                 wear=(0.065, 0.068, 0.075), wear_amount=0.4, wear_radius=0.0015)
    M["tan"] = k("S_Tan", (0.028, 0.030, 0.036), 0.82, 0, (0.020, 0.022, 0.028), 40, bump=0.4, bump_scale=520,
                 wear=(0.09, 0.09, 0.10), wear_amount=0.45, wear_radius=0.002)
    M["cord"] = k("S_Cord", (0.018, 0.019, 0.023), 0.9, 0, (0.012, 0.013, 0.016), 80, bump=0.4, bump_scale=900)
    M["rubber"] = k("S_Rubber", (0.012, 0.013, 0.016), 0.85, 0, (0.020, 0.020, 0.022), 60)
    M["boot"] = k("S_Boot", (0.014, 0.015, 0.018), 0.60, 0, (0.022, 0.022, 0.024), 34, bump=0.35, bump_scale=300,
                  wear=(0.075, 0.075, 0.078), wear_amount=0.5, wear_radius=0.0025)
    return M


SKIN = []   # (object, bone chain, triangle budget)


def add(ob, *bones, tris=600):
    SKIN.append((ob, bones, tris))
    return ob


def ell(y, hw, hh, z=0.0, x=0.0, p=2.4, n=32):
    """Horizontal ring (around the Y axis)."""
    return K.ring((x, y, z), hw, hh, p=p, n=n, plane="yup")


# ------------------------------------------------------------------ cloth and straps

def smooth01(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def unity(co):
    return V((-co.x, co.z, -co.y))


def folds(ob, path, amp, pitch=0.034, skew=0.5, seed=0.0, seams=()):
    """Sculpted fabric folds around a limb or the trunk.

    path: joints of the limb (Unity). amp(s): fold height in metres at distance s from its start.
    Folds run around the limb, slightly spiralled, and break up; seams are angles with a stitched groove."""
    segs, acc = [], 0.0
    for a, b in zip(path, path[1:]):
        segs.append((a, (b - a).normalized(), (b - a).length, acc))
        acc += (b - a).length
    me = ob.data
    nrm = [v.normal.copy() for v in me.vertices]
    for v, n in zip(me.vertices, nrm):
        p = unity(v.co)
        best = None
        for i, (a, d, ln, s0) in enumerate(segs):
            t = (p - a).dot(d)
            tc = max(0.0 if i else -1.0, min(ln if i < len(segs) - 1 else 9.0, t))
            q = p - (a + d * tc)
            if best is None or q.length < best[0]:
                best = (q.length, s0 + tc, q, d)
        _, s, q, d = best
        u = (V((0, 0, 1)) - d * d.z).normalized()
        w = d.cross(u)
        th = math.atan2(q.dot(w), q.dot(u))
        c, sn = math.cos(th), math.sin(th)
        warp = noise.noise(V((c * 1.3 + seed, sn * 1.3, s * 9))) * 0.8
        z = s / pitch + skew * math.sin(th + seed) + warp
        n1 = math.exp(-(noise.noise(V((c * 0.8 + seed * 3, sn * 0.8, z))) / 0.17) ** 2)
        n2 = math.exp(-(noise.noise(V((c * 1.5 - seed, sn * 1.5 + 7, z * 1.7))) / 0.16) ** 2)
        big = noise.noise(V((c * 0.8, sn * 0.8 + seed, s * 11)))
        h = amp(s) * (n1 * 0.85 + n2 * 0.25 + big * 0.7 - 0.45)
        for sa in seams:
            da = abs((th - sa + math.pi) % (2 * math.pi) - math.pi) * q.length
            h += -0.0016 * math.exp(-(da / 0.0022) ** 2) + 0.0009 * math.exp(-((da - 0.006) / 0.0030) ** 2)
        v.co += n * h
    me.update()


def bvh_of(ob):
    # unity() mirrors, so the winding is reversed to keep normals pointing out
    return BVHTree.FromPolygons([unity(v.co) for v in ob.data.vertices], [list(reversed(p.vertices)) for p in ob.data.polygons])


def strap(part, mat, pts, width, thick, bvh, ctr, closed=False, step=0.010, lift=0.0005):
    """Flat webbing laid on a surface. The polyline is resampled, then every point is shot at `bvh`
    from outside toward ctr(p), the axis point next to it."""
    pts = [V(p) for p in pts]
    if closed:
        pts.append(pts[0])
    path = []
    for a, b in zip(pts, pts[1:]):
        k = max(1, int((b - a).length / step))
        path += [a.lerp(b, i / k) for i in range(k)]
    if not closed:
        path.append(pts[-1])
    pos, nor = [], []
    for p in path:
        c = V(ctr(p))
        d = (c - p).normalized()
        hit = bvh.ray_cast(c - d * 0.40, d)
        if hit[0] is None:
            hit = bvh.find_nearest(p)
        pos.append(hit[0])
        nor.append(hit[1] if hit[1].dot(d) < 0 else -hit[1])
    n = len(pos)

    def at(i):
        return i % n if closed else max(0, min(n - 1, i))
    for _ in range(3):                                    # tight webbing bridges the folds
        pos = [(pos[at(i - 1)] + pos[i] * 2 + pos[at(i + 1)]) / 4 for i in range(n)]
        nor = [(nor[at(i - 1)] + nor[i] + nor[at(i + 1)]).normalized() for i in range(n)]
    rings = []
    for i in range(n):
        t = (pos[at(i + 1)] - pos[at(i - 1)]).normalized()
        nn = (nor[i] - t * nor[i].dot(t)).normalized()
        w = t.cross(nn)
        rings.append([tuple(pos[i] + nn * (lift + h) + w * (x * width / 2))
                      for x, h in ((-1, -0.004), (-1, thick * 0.6), (-0.8, thick), (0.8, thick), (1, thick * 0.6), (1, -0.004))])
    part.loft(mat, rings, cap=not closed, closed=closed)


def disc(part, mat, c, axis, prof, seg=24):
    """Turned shape: prof = [(distance along axis, radius)]."""
    c, axis = V(c), V(axis).normalized()
    u = axis.cross(V((0, 1, 0))).normalized()
    w = u.cross(axis)
    part.loft(mat, [[tuple(c + axis * o + (u * math.cos(a) + w * math.sin(a)) * r) for a in [2 * math.pi * q / seg for q in range(seg)]]
                    for o, r in prof])


# ------------------------------------------------------------------ body

def torso(M):
    c = []
    for s in (-1, 1):
        c += [((s * 0.070, 0.965, 0.0), (s * 0.055, 1.10, 0.004), 0.106, 0.100),
              ((s * 0.055, 1.10, 0.004), (s * 0.078, 1.30, 0.0), 0.100, 0.112),
              ((s * 0.078, 1.30, 0.0), (s * 0.095, 1.40, -0.015), 0.112, 0.088),
              ((s * 0.045, 1.455, -0.018), (s * 0.170, 1.432, -0.02), 0.058, 0.068),
              ((s * 0.052, 0.935, -0.050), (s * 0.055, 0.99, -0.05), 0.082, 0.07)]
    c.append(((0, 1.42, -0.016), (0, 1.50, -0.010), 0.075, 0.062))
    t = K.blob("torso", c, M["cloth"], 0.0042, 4)
    folds(t, [V((0, 0.94, 0)), V((0, 1.47, 0))], lambda s: 0.0030 + 0.0040 * (1 - smooth01(0.10, 0.22, s)), 0.060, 0.7, 2.3)
    for v in t.data.vertices:                             # stays inside the vest shell after decimation
        if 1.07 < v.co.z < 1.35:
            v.co.x = max(-0.168, min(0.168, v.co.x))
            v.co.y = max(-0.122, min(0.122, v.co.y))
    t.data.update()
    t.data.materials.append(M["trouser"])                 # below the belt it is the seat of the trousers
    for f in t.data.polygons:
        f.material_index = int(f.center.z < 1.005)
    add(t, "Hips", "Spine", "Chest", tris=800)


def limbs(M):
    for tag, s in (("L", -1), ("R", 1)):
        _, sh, el = J["UpperArm" + tag]
        wr = J["Forearm" + tag][2]
        d = (wr - el).normalized()
        a0 = sh - V((s * 0.015, 0, 0))
        c = [(a0, sh.lerp(el, 0.35), 0.073, 0.064), (sh.lerp(el, 0.35), el, 0.064, 0.053),
             (el, el.lerp(wr, 0.35), 0.053, 0.051), (el.lerp(wr, 0.35), wr - d * 0.045, 0.051, 0.039)]
        sl = K.blob("sleeve" + tag, c, M["cloth"], 0.0029, 3)
        L1 = (el - a0).length
        folds(sl, [a0, el, wr], lambda q: 0.0035 + 0.0075 * math.exp(-((q - L1) / 0.060) ** 2)
              + 0.0035 * smooth01(L1 + 0.12, L1 + 0.20, q) + 0.0030 * math.exp(-(q / 0.07) ** 2),
              0.046, 0.8, 1.7 if s > 0 else 5.1, seams=(math.pi * 0.5 * s,))
        add(sl, "Clavicle" + tag, "UpperArm" + tag, "Forearm" + tag, tris=800)
        u = d.cross(V((0, 0, 1))).normalized()
        w = d.cross(u)
        e = K.Part()

        def rg(o, r):
            return [tuple(wr - d * 0.052 + d * o + (u * math.cos(a) + w * math.sin(a)) * r)
                    for a in [2 * math.pi * k / 24 for k in range(24)]]
        e.loft(M["cloth"], [rg(0, 0.034), rg(0.003, 0.0415), rg(0.028, 0.0405), rg(0.031, 0.0345)], cap=False)
        tp = wr - d * 0.038 + w * 0.0405 * (1 if w.z > 0 else -1)                                        # cuff tab
        e.box(M["polymer"], tp, (0.026, 0.014, 0.006), (0, 0, -52 * s), bevel=0.002)
        add(e.to_object("cuff" + tag), "Forearm" + tag, tris=130)

        # Hand in its gripping pose, following the forearm
        side = 1 if tag == "R" else -1
        F = d
        T = V((0, 0, 1))
        T = (T - F * F.dot(T)).normalized()
        N = F.cross(T) if side > 0 else T.cross(F)
        grip = H.GRIPS["AK_R" if tag == "R" else "DG_L"]
        obs = H.hand_parts(grip, "hand" + tag, M, voxel=0.0023, faces=9000, forearm=False, W=wr, axes=(F, T, N), scale=1.04)
        for o, n in zip(obs, (750, 220)):
            add(o, "Hand" + tag, tris=n)
        legs(M, tag, s)


def legs(M, tag, s):
    _, hip, kn = J["Thigh" + tag]
    an = J["Shin" + tag][2]
    top, low = hip + V((-s * 0.008, 0.015, 0)), kn.lerp(an, 0.35) + V((0, 0, -0.012))
    hem = V((an.x, 0.262, an.z))
    c = [(top, hip.lerp(kn, 0.4), 0.102, 0.092), (hip.lerp(kn, 0.4), kn, 0.092, 0.073),
         (kn, low, 0.073, 0.072), (low, hem, 0.072, 0.071), (hem, V((an.x, 0.225, an.z)), 0.071, 0.058)]
    tr = K.blob("trouser" + tag, c, M["trouser"], 0.0036, 3)
    L1 = (kn - top).length
    folds(tr, [top, kn, V((an.x, 0.20, an.z))],
          lambda q: 0.0040 + 0.0035 * math.exp(-((q - L1 - 0.03) / 0.085) ** 2) + 0.0038 * smooth01(L1 + 0.12, L1 + 0.22, q)
          + 0.0035 * math.exp(-(q / 0.10) ** 2), 0.058, 0.9, 3.3 if s > 0 else 8.2, seams=(math.pi * 0.5 * s,))
    add(tr, "Hips", "Thigh" + tag, "Shin" + tag, tris=900)
    bv = bvh_of(tr)

    def axis(p):
        t = (hip.y - p.y) / (hip.y - kn.y)
        return (hip.x + (kn.x - hip.x) * t, p.y, hip.z + (kn.z - hip.z) * t)

    def loop(y, dy):
        cx, _, cz = axis(V((0, y, 0)))
        return [(cx + math.sin(a) * 0.12, y + dy * math.cos(a), cz + math.cos(a) * 0.12) for a in [2 * math.pi * k / 24 for k in range(24)]]
    h = K.Part()                                          # thigh harness
    for y in (0.805, 0.725):
        strap(h, M["web"], loop(y, 0.006), 0.030, 0.0035, bv, axis, closed=True, step=0.014, lift=0.002)
    drop = [(hip.x + s * 0.12, y, hip.z + 0.045) for y in (0.975, 0.90, 0.80, 0.72)]
    strap(h, M["web"], drop, 0.026, 0.0035, bv, axis, step=0.014, lift=0.003)
    for y in (0.805, 0.725):                              # buckle on the front of each loop
        cx = axis(V((0, y, 0)))[0]
        p = bv.ray_cast(V((cx, y, 0.5)), V((0, 0, -1)))[0]
        h.box(M["polymer"], (p.x, p.y + 0.005, p.z + 0.005), (0.036, 0.036, 0.009), bevel=0.003)
        h.box(M["metal"], (p.x, p.y + 0.005, p.z + 0.010), (0.022, 0.005, 0.004), bevel=0.001)
    add(h.to_object("harness" + tag), "Hips", "Thigh" + tag, tris=380)
    k = K.Part()                                          # cargo pocket with flap
    py = 0.625
    xt, xb = (bv.ray_cast(V((s * 0.5, py + o, kn.z)), V((-s, 0, 0)))[0].x for o in (0.065, -0.065))
    px, rz = (xt + xb) / 2 - s * 0.002, -math.degrees(math.atan((xt - xb) / 0.13))
    k.box(M["trouser"], (px + s * 0.003, py, kn.z), (0.024, 0.150, 0.118), (0, 0, rz), bevel=0.009, seg=3)
    px += (xt - xb) / 0.13 * 0.055
    k.box(M["trouser"], (px + s * 0.008, py + 0.055, kn.z), (0.022, 0.046, 0.124), (0, 0, rz), bevel=0.006, seg=3)
    for z in (-0.035, 0.035):
        k.cyl(M["polymer"], (px + s * 0.017, py + 0.048, kn.z + z), (px + s * 0.0215, py + 0.048, kn.z + z), 0.006, seg=12, chamfer=0.001)
    add(k.to_object("pocket" + tag), "Thigh" + tag, tris=120)
    boots(M, tag, s, an)


def boots(M, tag, s, an):
    fx = J["Foot" + tag][2].x
    c = [((an.x, 0.262, -0.026), (an.x, 0.125, -0.030), 0.060, 0.053), ((an.x, 0.125, -0.030), (an.x, 0.070, -0.046), 0.053, 0.045),
         ((an.x, 0.045, -0.050), (an.x, 0.040, -0.020), 0.041, 0.040), ((an.x, 0.110, -0.012), (fx, 0.066, 0.080), 0.050, 0.046),
         ((an.x, 0.045, -0.010), (fx, 0.042, 0.070), 0.041, 0.047), ((fx - s * 0.012, 0.050, 0.080), (fx - s * 0.010, 0.048, 0.125), 0.044, 0.039),
         ((fx + s * 0.010, 0.048, 0.075), (fx + s * 0.010, 0.044, 0.112), 0.042, 0.036)]
    b = K.blob("boot" + tag, c, M["boot"], 0.0028, 4)
    folds(b, [V((an.x, 0.30, -0.028)), V((an.x, 0.08, -0.035))], lambda q: 0.0042 * math.exp(-((q - 0.165) / 0.030) ** 2), 0.020, 0.3, 4.4)
    for v in b.data.vertices:                             # flat footbed, stitched toe cap and heel counter
        z = -v.co.y
        if v.co.z < 0.080:
            for z0 in (0.088, -0.052):
                v.co -= v.normal * 0.0016 * math.exp(-((z - z0) / 0.0030) ** 2)
        v.co.z = max(v.co.z, 0.026)
    b.data.update()
    add(b, "Shin" + tag, "Foot" + tag, tris=600)
    bv = bvh_of(b)

    # Sole: convex outline of the boot itself, 3 mm wider
    q = [(-v.co.x, -v.co.y) for v in b.data.vertices if v.co.z < 0.060]
    sup = []
    for m in range(36):
        e = 2 * math.pi * m / 36
        sup.append(max(x * math.sin(e) + z * math.cos(e) for x, z in q) + 0.0015)
    out = []
    for m in range(36):                                   # envelope of the support lines
        e, dh = 2 * math.pi * m / 36, (sup[(m + 1) % 36] - sup[m - 1]) / (4 * math.pi / 36)
        out.append((sup[m] * math.sin(e) + dh * math.cos(e), sup[m] * math.cos(e) - dh * math.sin(e)))
    for _ in range(2):
        out = [((out[i - 1][0] + 2 * out[i][0] + out[(i + 1) % 36][0]) / 4, (out[i - 1][1] + 2 * out[i][1] + out[(i + 1) % 36][1]) / 4) for i in range(36)]
    cx, cz = sum(x for x, _ in out) / 36, sum(z for _, z in out) / 36
    so = K.Part()
    so.loft(M["rubber"], [[(cx + (x - cx) * g, y, cz + (z - cz) * g) for x, z in out] for y, g in
                          ((0.0, 0.95), (0.004, 0.995), (0.010, 0.995), (0.012, 0.975), (0.015, 0.975), (0.017, 0.995), (0.026, 0.995), (0.029, 0.965))])
    add(so.to_object("sole" + tag), "Foot" + tag, tris=170)

    la = K.Part()                                         # laces: eyelets and crossing cords, laid on the boot
    rows = []
    for i in range(7):
        t = i / 6
        y, hw, zc = 0.112 + 0.128 * t, 0.019 + 0.004 * t, 0.062 - 0.050 * min(1, t * 1.6)
        x0 = fx + (an.x - fx) * min(1, 0.4 + t)
        o = V((0, 0.55 * (1 - t) ** 1.5, 1)).normalized()
        rows.append((x0, y, zc, hw, o))
        for e in (-1, 1):
            hit = bv.ray_cast(V((x0 + e * hw, y, zc)) + o * 0.2, -o)
            disc(la, M["metal"], hit[0] - hit[1] * 0.002, hit[1], [(0, 0.0046), (0.0035, 0.0046), (0.0045, 0.003)], 8)
    for r0, r1 in zip(rows, rows[1:]):
        for e in (-1, 1):
            cord = []
            for i in range(6):
                t = i / 5
                x0, y, zc, hw = (p * (1 - t) + r * t for p, r in zip(r0[:4], r1[:4]))
                o = r0[4].lerp(r1[4], t).normalized()
                hit = bv.ray_cast(V((x0 + e * hw * (1 - 2 * t), y, zc)) + o * 0.2, -o)
                cord.append(hit[0] + hit[1] * (0.0024 + 0.0012 * math.sin(math.pi * t) * (e + 1)))
            la.tube(M["cord"], cord, 0.0023, 5)
    add(la.to_object("laces" + tag), "Shin" + tag, "Foot" + tag, tris=330)


# ------------------------------------------------------------------ gear

def vest(M):
    v = K.Part()
    v.loft(M["vest"], [ell(y, hw, hh, z, p=2.9) for y, hw, hh, z in
                       ((1.075, 0.158, 0.120, 0.002), (1.080, 0.172, 0.134, 0.002), (1.16, 0.177, 0.137, 0.001), (1.25, 0.186, 0.141, -0.001),
                        (1.33, 0.189, 0.141, -0.004), (1.345, 0.178, 0.130, -0.004))])
    v.side(M["vest"], [(0.118, 1.095), (0.142, 1.095), (0.156, 1.13), (0.156, 1.35), (0.130, 1.425), (0.095, 1.425)], 0.124, bevel=0.012, seg=3)
    v.side(M["vest"], [(-0.118, 1.095), (-0.144, 1.095), (-0.156, 1.13), (-0.158, 1.36), (-0.138, 1.435), (-0.105, 1.435)], 0.126, bevel=0.012, seg=3)
    for s in (-1, 1):                                     # padded shoulder straps with a webbing strip
        for m, w, h0, t, a0, a1 in ((M["vest"], 0.034, 0.0, 0.013, -8, 188), (M["web"], 0.016, 0.0125, 0.004, 4, 176)):
            rings = []
            for i in range(17):
                a = math.radians(a0 + (a1 - a0) * i / 16)
                c = V((s * 0.095, 1.402 + math.sin(a) * 0.104, -0.016 + math.cos(a) * 0.130))
                n = V((0, math.sin(a), math.cos(a)))
                rings.append([tuple(c + V((x * w, 0, 0)) + n * (h0 + h * t))
                              for x, h in ((-1, -0.3), (-1, 0.6), (-0.7, 1), (0.7, 1), (1, 0.6), (1, -0.3))])
            v.loft(m, rings)
    for z0, ys in ((0.1575, (1.325,)), (-0.1595, (1.13, 1.165, 1.375, 1.405))):
        for y in ys:
            v.box(M["web"], (0, y, z0 + (0.009 if y > 1.39 else 0)), (0.222, 0.020, 0.005), bevel=0.0015)
    for s in (-1, 1):                                     # cummerbund straps
        for y in (1.12, 1.16, 1.20):
            v.box(M["web"], (s * 0.1815, y, -0.005), (0.006, 0.020, 0.150), bevel=0.0015)
    add(v.to_object("vest"), "Spine", "Chest", tris=900)

    g = K.Part()                                          # three large magazine pouches
    for x in (-0.083, 0, 0.083):
        g.box(M["vest"], (x, 1.180, 0.180), (0.076, 0.185, 0.052), bevel=0.011, seg=3)
        g.box(M["vest"], (x, 1.256, 0.184), (0.081, 0.060, 0.058), (4, 0, 0), bevel=0.010, seg=3)
        g.box(M["web"], (x, 1.205, 0.2075), (0.022, 0.092, 0.004), bevel=0.0015)
        g.box(M["polymer"], (x, 1.222, 0.2125), (0.030, 0.022, 0.007), bevel=0.0025)
        g.box(M["metal"], (x, 1.222, 0.2165), (0.016, 0.005, 0.002), bevel=0.0008)
        g.box(M["web"], (x, 1.118, 0.2065), (0.070, 0.012, 0.003), bevel=0.001)
    add(g.to_object("pouches"), "Spine", tris=520)

    k = K.Part()                                          # chest knife in a tan sheath
    tilt, roll = math.radians(-13), math.radians(30)      # leans with the plate, handle toward the neck
    ax = V((-math.sin(roll), math.cos(roll) * math.cos(tilt), math.cos(roll) * math.sin(tilt)))
    nz = V((0, -math.sin(tilt), math.cos(tilt)))
    c = V((0.036, 1.356, 0.1585))
    rot = (math.degrees(tilt), 0, math.degrees(roll))

    def kb(m, along, out, size, bevel, seg=2):
        k.box(m, c + ax * along + nz * out, size, rot, bevel=bevel, seg=seg)
    kb(M["tan"], -0.020, 0.002, (0.038, 0.100, 0.018), 0.005, 3)
    kb(M["tan"], 0.022, 0.003, (0.046, 0.020, 0.025), 0.004)
    kb(M["tan"], -0.068, 0.002, (0.028, 0.016, 0.015), 0.005)
    kb(M["metal"], 0.037, 0.005, (0.048, 0.008, 0.013), 0.002)
    disc(k, M["polymer"], c + ax * 0.040 + nz * 0.006, ax,
         [(0, 0.0095), (0.012, 0.0115), (0.022, 0.0100), (0.034, 0.0118), (0.046, 0.0100), (0.058, 0.0118), (0.070, 0.0105), (0.074, 0.0080)], 14)
    kb(M["web"], -0.034, 0.011, (0.044, 0.012, 0.004), 0.001)
    for o in (0.004, -0.056):
        k.cyl(M["metal"], c + ax * o + nz * 0.004, c + ax * o + nz * 0.0125, 0.0035, seg=10)
    add(k.to_object("knife"), "Chest", tris=290)

    b = K.Part()                                          # shoulder buckles, radio, microphone
    for s in (-1, 1):
        a = math.radians(28)
        p = V((s * 0.095, 1.402 + math.sin(a) * 0.121, -0.016 + math.cos(a) * 0.148))
        b.box(M["polymer"], p, (0.052, 0.040, 0.010), (-28, 0, 0), bevel=0.003)
        b.box(M["metal"], p + V((0, 0.002, 0.005)), (0.034, 0.007, 0.005), (-28, 0, 0), bevel=0.0015)
        b.box(M["metal"], p + V((0, -0.019, 0.004)), (0.046, 0.006, 0.006), (-28, 0, 0), bevel=0.002)
    rx = -0.196
    b.box(M["polymer"], (rx, 1.265, 0.052), (0.038, 0.135, 0.060), (0, 8, 0), bevel=0.007)
    b.box(M["vest"], (rx, 1.235, 0.052), (0.046, 0.085, 0.068), (0, 8, 0), bevel=0.008)
    b.tube(M["rubber"], [(rx, 1.325, 0.038), (rx - 0.001, 1.350, 0.046), (rx - 0.002, 1.385, 0.062)], [0.0062, 0.0056, 0.0050], 8)
    b.cyl(M["polymer"], (rx, 1.330, 0.064), (rx, 1.344, 0.064), 0.008, seg=12, chamfer=0.001)
    mic = V((-0.098, 1.495, 0.092))                       # push-to-talk unit on the left shoulder strap
    b.box(M["polymer"], mic, (0.040, 0.058, 0.022), (-44, 0, 0), bevel=0.006, seg=3)
    for o in (-0.010, -0.003, 0.004):
        b.box(M["rubber"], mic + V((0, 0.0075 + o * 0.67, 0.009 - o * 0.74)), (0.026, 0.003, 0.006), (-44, 0, 0), bevel=0.0008)
    add(b.to_object("comms"), "Chest", tris=420)

    w = K.Part()                                          # coiled cord from the microphone to the radio
    ctl = [V((-0.112, 1.474, 0.110)), V((-0.140, 1.440, 0.135)), V((-0.158, 1.385, 0.130)), V((-0.180, 1.345, 0.098)), V((-0.194, 1.332, 0.066))]

    def bez(t):
        q = ctl
        while len(q) > 1:
            q = [a.lerp(c, t) for a, c in zip(q, q[1:])]
        return q[0]
    path, turns = [], 11
    n = turns * 6
    for i in range(n + 1):
        t = i / n
        d = (bez(min(1, t + 0.01)) - bez(max(0, t - 0.01))).normalized()
        u = d.cross(V((1, 0, 0))).normalized()
        r = 0.0078 * min(1, 8 * t, 8 * (1 - t))
        a = 2 * math.pi * turns * t
        path.append(bez(t) + (u * math.cos(a) + d.cross(u) * math.sin(a)) * r)
    w.tube(M["rubber"], path, 0.0031, 4)
    add(w.to_object("cord"), "Chest", tris=540)

    r = K.Part()                                          # back and sides
    r.box(M["vest"], (0.190, 1.180, 0.020), (0.046, 0.135, 0.110), bevel=0.012, seg=3)
    r.box(M["vest"], (0.193, 1.232, 0.020), (0.050, 0.042, 0.115), bevel=0.009, seg=3)
    r.box(M["vest"], (-0.186, 1.135, -0.045), (0.042, 0.100, 0.095), bevel=0.012, seg=3)
    r.box(M["vest"], (0, 1.270, -0.190), (0.215, 0.180, 0.070), (2, 0, 0), bevel=0.022, seg=4)
    r.box(M["vest"], (0, 1.235, -0.231), (0.160, 0.095, 0.030), (2, 0, 0), bevel=0.011, seg=3)
    for x in (-0.075, 0.075):
        r.box(M["web"], (x, 1.270, -0.2265), (0.020, 0.172, 0.004), (2, 0, 0), bevel=0.001)
        r.box(M["polymer"], (x, 1.325, -0.2295), (0.028, 0.022, 0.007), (2, 0, 0), bevel=0.002)
    add(r.to_object("packs"), "Spine", "Chest", tris=380)

    b = K.Part()                                          # belt
    b.loft(M["web"], [ell(y, hw, hh, 0.0, p=2.4, n=40) for y, hw, hh in
                      ((0.982, 0.170, 0.120), (0.986, 0.184, 0.134), (1.034, 0.182, 0.132), (1.038, 0.168, 0.118))], cap=False)
    b.box(M["polymer"], (0, 1.010, 0.137), (0.058, 0.044, 0.012), bevel=0.004)
    b.box(M["metal"], (0, 1.010, 0.144), (0.030, 0.026, 0.004), bevel=0.0015)
    for x, z, ry in ((-0.150, 0.080, -50), (-0.180, -0.020, -90), (0.085, -0.126, 160), (-0.085, -0.126, -160)):
        b.box(M["vest"], (x, 0.988, z), (0.072, 0.104, 0.046), (0, ry, 0), bevel=0.010, seg=3)
        b.box(M["vest"], (x * 1.02, 1.022, z * 1.02), (0.077, 0.036, 0.050), (0, ry, 0), bevel=0.008, seg=3)
    add(b.to_object("belt"), "Hips", tris=440)

    h = K.Part()                                          # drop-leg pistol holster, right thigh
    h.box(M["polymer"], (0.196, 0.775, 0.004), (0.012, 0.180, 0.105), (0, 0, 3), bevel=0.005)
    h.box(M["polymer"], (0.216, 0.770, 0.010), (0.034, 0.150, 0.062), (6, 0, 3), bevel=0.010, seg=3)
    h.box(M["polymer"], (0.217, 0.832, 0.004), (0.036, 0.040, 0.080), (6, 0, 3), bevel=0.008, seg=3)
    h.box(M["metal"], (0.219, 0.858, 0.010), (0.023, 0.034, 0.070), (6, 0, 3), bevel=0.004)
    h.box(M["rubber"], (0.221, 0.886, -0.034), (0.026, 0.075, 0.036), (-64, 0, 3), bevel=0.007)
    h.box(M["web"], (0.226, 0.858, -0.004), (0.030, 0.014, 0.082), (6, 0, 3), bevel=0.003)
    h.box(M["web"], (0.196, 0.920, 0.006), (0.006, 0.150, 0.036), (0, 0, 4), bevel=0.002)
    add(h.to_object("holster"), "ThighR", tris=320)


def head(M):
    # Cloth hood over a balaclava, its skirt tucked under the vest straps
    c = [((0, 1.50, -0.008), (0, 1.60, -0.002), 0.073, 0.070), ((0, 1.698, -0.020), (0, 1.700, 0.004), 0.100, 0.090),
         ((0, 1.610, 0.022), (0, 1.630, 0.036), 0.054, 0.056), ((0, 1.640, 0.022), (0, 1.700, 0.018), 0.074, 0.070),
         ((0, 1.615, -0.030), (0, 1.66, -0.030), 0.072, 0.082)]
    for s in (-1, 1):
        c += [((s * 0.030, 1.620, 0.010), (s * 0.040, 1.655, 0.022), 0.050, 0.053),
              ((s * 0.030, 1.520, -0.010), (s * 0.088, 1.478, -0.014), 0.062, 0.040),
              ((0, 1.525, 0.010), (s * 0.055, 1.482, 0.038), 0.066, 0.050)]
    c += [((-0.055, 1.482, 0.038), (0.055, 1.482, 0.038), 0.050, 0.050), ((-0.035, 1.452, 0.058), (0.035, 1.452, 0.058), 0.040, 0.040)]
    hood = K.blob("hood", c, M["hood"], 0.0030, 5)
    folds(hood, [V((0, 1.43, 0)), V((0, 1.80, 0))], lambda q: 0.0008 + 0.0115 * (1 - smooth01(0.10, 0.185, q)), 0.044, 1.0, 6.6)
    for v in hood.data.vertices:                          # crown seam from brow to nape
        if v.co.z > 1.70:
            v.co -= v.normal * (0.0013 * math.exp(-(v.co.x / 0.0022) ** 2) - 0.0008 * math.exp(-((abs(v.co.x) - 0.006) / 0.003) ** 2))
    hood.data.update()
    add(hood, "Chest", "Neck", "Head", tris=950)
    bv = bvh_of(hood)

    # Face piece
    c = [((0, 1.650, 0.066), (0, 1.622, 0.078), 0.040, 0.036), ((0, 1.622, 0.070), (0, 1.590, 0.048), 0.038, 0.030),
         ((0, 1.735, 0.066), (0, 1.700, 0.072), 0.030, 0.032)]
    for s in (-1, 1):
        c += [((s * 0.034, 1.712, 0.056), (s * 0.038, 1.680, 0.056), 0.040, 0.041), ((s * 0.038, 1.675, 0.052), (s * 0.028, 1.625, 0.056), 0.040, 0.034),
              ((s * 0.012, 1.728, 0.066), (s * 0.034, 1.712, 0.056), 0.033, 0.038)]
    add(K.blob("mask", c, M["mask"], 0.0021, 5), "Head", tris=650)
    m = K.Part()
    rim = []                                              # sealing flange on the hood, around the face piece
    for k in range(40):
        a = 2 * math.pi * k / 40
        x, y = math.sin(a) * 0.079, 1.668 + math.cos(a) * (0.086 if math.cos(a) > 0 else 0.079)
        rim.append((x * (1 - 0.28 * max(0, -math.cos(a)) ** 2), y, 0.06))
    strap(m, M["mask"], rim, 0.020, 0.005, bv, lambda p: (p.x * 0.35, 1.668 + (p.y - 1.668) * 0.45, 0.0), closed=True, step=0.012)
    for s in (-1, 1):                                     # round eyepieces: rubber seat, metal ring, domed lens
        ax = V((s * 0.36, 0.02, 0.93)).normalized()
        e = V((s * 0.0365, 1.693, 0.0905))
        disc(m, M["mask"], e - ax * 0.014, ax, [(0, 0.034), (0.012, 0.0335), (0.018, 0.0315), (0.020, 0.029)])
        disc(m, M["metal"], e - ax * 0.002, ax, [(0, 0.0295), (0.0095, 0.0295), (0.0115, 0.0285), (0.0115, 0.0255), (0.008, 0.0245)])
        disc(m, M["lens"], e, ax, [(0.002, 0.0252), (0.0080, 0.0250), (0.0105, 0.0205), (0.0122, 0.0140), (0.0130, 0.0060)])
    add(m.to_object("eyes"), "Head", tris=1150)

    f = K.Part()
    ax = V((0, -0.22, 1)).normalized()                    # exhale valve
    o = V((0, 1.630, 0.104))
    disc(f, M["mask"], o, ax, [(0, 0.031), (0.010, 0.030), (0.013, 0.0275)])
    disc(f, M["polymer"], o, ax, [(0.008, 0.0265), (0.021, 0.0265), (0.024, 0.0245), (0.024, 0.0200), (0.0205, 0.0190)])
    for k in range(5):
        y = (k - 2) * 0.0078
        hw = math.sqrt(max(0, 0.0205 ** 2 - y * y))
        f.box(M["polymer"], o + ax * 0.0225 + V((0, y, y * 0.22)), (hw * 2, 0.0032, 0.0045), (12, 0, 0), bevel=0.0008)
    disc(f, M["metal"], o, ax, [(0.018, 0.0055), (0.0245, 0.0055), (0.0258, 0.0042)], 12)
    ax = V((-0.78, -0.26, 0.57)).normalized()             # filter canister, left cheek
    o = V((-0.046, 1.630, 0.078))
    disc(f, M["mask"], o, ax, [(0, 0.030), (0.020, 0.027), (0.023, 0.0245)])
    disc(f, M["polymer"], o, ax, [(0.018, 0.0220), (0.029, 0.0220)])
    disc(f, M["metal"], o, ax, [(0.027, 0.030), (0.029, 0.0375), (0.032, 0.0395), (0.0400, 0.0395), (0.0405, 0.0385), (0.0420, 0.0385), (0.0425, 0.0395),
                                (0.0680, 0.0395), (0.0700, 0.0385), (0.0715, 0.0360), (0.0715, 0.0300), (0.0690, 0.0285), (0.0690, 0.0120), (0.0710, 0.0105)], 28)
    disc(f, M["blue"], o, ax, [(0.0465, 0.0390), (0.0468, 0.0403), (0.0617, 0.0403), (0.0620, 0.0390)], 28)
    ax = V((0.80, -0.20, 0.56)).normalized()              # blanking plug with voice diaphragm, right cheek
    o = V((0.046, 1.632, 0.076))
    disc(f, M["mask"], o, ax, [(0, 0.027), (0.016, 0.0245), (0.018, 0.022)])
    disc(f, M["polymer"], o, ax, [(0.014, 0.0215), (0.0225, 0.0215), (0.0245, 0.0200), (0.0245, 0.0150), (0.0228, 0.0140), (0.0228, 0.0050), (0.0240, 0.0040)], 20)
    add(f.to_object("filters"), "Head", tris=1350)

    h = K.Part()                                          # head harness: straps meeting at a pad on the back of the head
    pad = V((0, 1.712, -0.130))

    def ctr(p):
        return (0, 1.695 if p.y > 1.69 else p.y, -0.010)
    for s in (-1, 1):
        for pts in ([(s * 0.072, 1.716, 0.066), (s * 0.115, 1.726, 0.0), (s * 0.085, 1.722, -0.090), pad],
                    [(s * 0.070, 1.640, 0.060), (s * 0.110, 1.662, 0.0), (s * 0.080, 1.690, -0.090), pad]):
            strap(h, M["rubber"], pts, 0.016, 0.0035, bv, ctr, lift=0.003)
        for y, z in ((1.7185, 0.050), (1.6455, 0.044)):
            p = bv.ray_cast(V((s * 0.4, y, z)), V((-s, 0, 0)))[0]
            h.box(M["metal"], p + V((s * 0.002, 0, 0)), (0.007, 0.022, 0.012), (0, -s * 28, 0), bevel=0.002)
    strap(h, M["rubber"], [(0, 1.752, 0.085), (0, 1.830, 0.030), (0, 1.830, -0.050), (0, 1.77, -0.115), pad], 0.018, 0.0035, bv,
          lambda p: (0, 1.695, -0.010), lift=0.003)
    p = bv.ray_cast(V((0, 1.712, -0.4)), V((0, 0, 1)))[0]
    h.box(M["rubber"], p + V((0, 0, -0.001)), (0.046, 0.046, 0.009), bevel=0.004)
    add(h.to_object("headstraps"), "Head", tris=420)


def armature():
    a = bpy.data.armatures.new("Rig")
    ob = bpy.data.objects.new("Soldier", a)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    for n, (par, h, t) in J.items():
        e = a.edit_bones.new(n)
        e.head, e.tail = K.u2b(h), K.u2b(t)
        if par:
            e.parent = a.edit_bones[par]
    bpy.ops.object.mode_set(mode="OBJECT")
    return ob


def seg_dist(p, a, b):
    d = b - a
    t = max(0.0, min(1.0, (p - a).dot(d) / d.length_squared))
    return (p - (a + d * t)).length


def skin(ob, bones):
    """Smooth distance weights inside the part's own bone chain; rigid parts get one bone."""
    gr = {b: ob.vertex_groups.new(name=b) for b in bones}
    if len(bones) == 1:
        gr[bones[0]].add(range(len(ob.data.vertices)), 1.0, "REPLACE")
        return
    segs = {b: (K.u2b(J[b][1]), K.u2b(J[b][2])) for b in bones}
    for v in ob.data.vertices:
        p = ob.matrix_world @ v.co
        w = {b: 1.0 / (seg_dist(p, *segs[b]) ** 5 + 1e-9) for b in bones}
        tot = sum(w.values())
        for b, x in w.items():
            if x / tot > 0.01:
                gr[b].add([v.index], x / tot, "REPLACE")


def lighten(ob, tris):
    """Decimated copy of a dense part: the in-game mesh."""
    lo = ob.copy()
    lo.data = ob.data.copy()
    lo.name = ob.name + "_lo"
    bpy.context.scene.collection.objects.link(lo)
    have = sum(len(p.vertices) - 2 for p in lo.data.polygons)
    lo.modifiers.new("T", "TRIANGULATE")
    if have > tris:
        lo.modifiers.new("D", "DECIMATE").ratio = tris / have
    K.apply_mods(lo)
    bm = bmesh.new()
    bm.from_mesh(lo.data)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = not (len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(62))
    bm.to_mesh(lo.data)
    bm.free()
    return lo


def main():
    K.reset()
    M = mats()
    torso(M)
    limbs(M)
    vest(M)
    head(M)
    highs, lows = [o for o, _, _ in SKIN], []
    for ob, bones, tris in SKIN:
        lo = lighten(ob, tris)
        skin(lo, bones)
        lows.append(lo)
        print("PART", ob.name, sum(len(p.vertices) - 2 for p in ob.data.polygons), "->", len(lo.data.polygons))
    bake, dense = "nobake" not in ARGS, "dense" in ARGS
    if bake:
        # Bake with the parts apart: surfaces hidden in the bind pose (arm holes, under the belt)
        # come into view when the soldier moves and must not carry black occlusion.
        K.unwrap(lows, 0.002)
        for i, (h, o) in enumerate(zip(highs, lows)):
            h.location = o.location = (i * 3.0, 0, 0)
        K.bake_set(lows, "Soldier", os.path.join(ROOT, "Assets", "Art", "Textures", "Characters"), RES, highs)
        for o in highs + lows:
            o.location = (0, 0, 0)
        bpy.context.view_layer.update()
    if not dense:
        for h in highs:
            bpy.data.objects.remove(h, do_unlink=True)
    body = K.join(lows, "SM_Soldier")
    ys = [v.co.z for v in body.data.vertices]
    print("TRIS", len(body.data.polygons), "HEIGHT", round(min(ys), 4), round(max(ys), 4))
    rig = armature()
    body.parent = rig
    body.modifiers.new("Armature", "ARMATURE").object = rig
    if bake:
        K.export_fbx([rig, body], os.path.join(ROOT, "Assets", "Resources", "Characters", "SM_Soldier.fbx"), armature=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Soldier.blend"), compress=True)
    body.hide_render = dense                              # `nobake dense`: look at the sculpt instead
    prev = os.environ.get("KIT_PREVIEW")
    if prev:
        for n, e, t, ln in (("front", (0.9, 1.4, 3.2), (0, 0.92, 0), 58), ("back", (-1.5, 1.6, -2.9), (0, 0.92, 0), 58),
                            ("bust", (-0.38, 1.66, 0.95), (0, 1.54, 0), 50), ("side", (1.0, 1.70, 0.10), (0, 1.58, 0), 50),
                            ("boots", (0.5, 0.65, 1.1), (0, 0.25, 0), 50)):
            K.preview(f"{prev}/s_{n}.png", e, t, res=(800, 1000), lens=ln)


main()
