"""First-person arms: one mesh per grip, origin = weapon rig origin (Assets/Resources/Weapons/SM_FP_*.fbx).

blender -b Art/Source/Weapons.blend --python Art/Source/fp_hands_kit.py [-- nobake] [res=2048]

One right arm is built open and straight, textured once, then bent into every grip of hands.GRIPS (mirrored for
the left). So all arms share one UV layout and get the whole texture. FPArms.blend keeps the open pair and the grips.

Arm space is (f, t, n): f toward the fingers, t toward the thumb, n out of the palm, wrist at the origin.
Joint positions, bone lengths and radii equal hands.hand_parts: the grips were solved on them, keep them.
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import hands as H  # noqa: E402
import kitlib as K  # noqa: E402

ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RES = next((int(a[4:]) for a in ARGS if a.startswith("res=")), 2048)

MCP = np.array([(0.089, 0.0285, -0.001), (0.0925, 0.0095, -0.003), (0.089, -0.0100, -0.002), (0.081, -0.0280, 0.001)])
LENS = ((0.043, 0.027, 0.021), (0.047, 0.030, 0.022), (0.043, 0.028, 0.021), (0.034, 0.022, 0.019))
RAD = ((0.0112, 0.0098, 0.0090, 0.0078), (0.0115, 0.0100, 0.0092, 0.0080), (0.0110, 0.0096, 0.0088, 0.0077),
       (0.0098, 0.0085, 0.0078, 0.0069))
THUMB0, TLEN, TRAD = np.array((0.024, 0.026, 0.008)), (0.040, 0.033, 0.026), (0.0150, 0.0118, 0.0106, 0.0086)
OPEN = 0.15                                                 # finger spread of the open hand
CUFF, SLEEVE = 0.024, 0.30                                  # sleeve start behind the wrist, sleeve length


def unit(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


FDIR = [unit((1, (1.5 - i) * OPEN, 0)) for i in range(4)]
TDIR = [unit(d) for d in ((0.72, 0.64, 0.26), (0.88, 0.42, 0.20), (0.95, 0.28, 0.12))]
TJ = [THUMB0]
for _d, _l in zip(TDIR, TLEN):
    TJ.append(TJ[-1] + _d * _l)


def to_unity(p):
    return (-p[1], -p[2], p[0])


def get(ob):
    v = np.empty(len(ob.data.vertices) * 3)
    ob.data.vertices.foreach_get("co", v)
    v = v.reshape(-1, 3)
    return np.stack((-v[:, 1], v[:, 0], -v[:, 2]), 1)


def put(ob, p):
    ob.data.vertices.foreach_set("co", np.stack((p[:, 1], -p[:, 0], -p[:, 2]), 1).ravel())
    ob.data.update()


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def seg_dist(p, a, b, ra, rb):
    ab = b - a
    t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1)
    return np.linalg.norm(p - a - t[:, None] * ab, axis=1) - (ra + (rb - ra) * t)


# ------------------------------------------------------------------ bending

def spin(p, c, axis, ang):
    """Rotate every point about c by its own angle."""
    q, co, si = p - c, np.cos(ang)[:, None], np.sin(ang)[:, None]
    return c + q * co + np.cross(axis, q) * si + axis * (q @ axis)[:, None] * (1 - co)


def between(a, b):
    ax = np.cross(a, b)
    s = np.linalg.norm(ax)
    return (ax / s if s > 1e-6 else np.array((0, 0, 1.0))), math.atan2(s, a @ b)


def rot(axis, ang, v):
    return spin(np.asarray(v, float)[None], np.zeros(3), axis, np.array([ang]))[0]


def belong(p):
    """Soft membership: four fingers (sum 1) and the thumb."""
    df = []
    for i in range(4):
        a, ds = MCP[i], []
        for k in range(3):
            b = a + FDIR[i] * LENS[i][k]
            ds.append(seg_dist(p, a, b, RAD[i][k], RAD[i][k + 1]))
            a = b
        df.append(np.min(ds, 0))
    df = np.array(df)
    w = np.exp(-(df - df.min(0)) / 0.0009)
    palm = np.min([seg_dist(p, np.array((0.012, m[1] * 0.62, 0)), m, 0.0155, 0.0122) for m in MCP], 0)
    dt = np.min([seg_dist(p, TJ[k], TJ[k + 1], TRAD[k], TRAD[k + 1]) for k in range(3)], 0)
    return w / w.sum(0), 1 / (1 + np.exp(-(np.minimum(palm, df.min(0)) - dt) / 0.0028))


def bend(p, curls, fan, thumb, elbow, gauntlet=0.0, sleeve=None):
    """Open arm -> pose. curls in degrees, thumb and elbow in arm space; sleeve = (u along the sleeve or -1)."""
    p = p.copy()
    wf, wt = belong(p)
    out = np.zeros_like(p)
    N = np.array((0, 0, 1.0))
    for i in range(4):
        D, q = FDIR[i], p
        side = np.cross(D, N)                               # turning about side moves the finger into the palm
        u = (p - MCP[i]) @ D
        js = (0.0, LENS[i][0], LENS[i][0] + LENS[i][1])
        for k in (2, 1, 0):
            h = 0.0105 if k else 0.0115
            w = step(js[k] - h, js[k] + h, u)
            q = spin(q, MCP[i] + D * js[k], side, w * math.radians(curls[i][k]))
        w0 = step(-0.0115, 0.0115, u)
        ax, an = between(D, unit((1, (1.5 - i) * fan, 0)))
        q = spin(q, MCP[i], ax, w0 * an)
        out += wf[i][:, None] * q
    q, A, prev = p, [], []
    for k in range(3):                                      # thumb: shortest turn per joint
        d = unit(thumb[k])
        for ax, an in reversed(prev):
            d = rot(ax, -an, d)
        A.append(between(TDIR[k], d))
        prev.insert(0, A[-1])
        prev = [a for a in A]
    for k in (2, 1, 0):
        u = (p - TJ[k]) @ TDIR[k]
        w = step(-0.010, 0.010, u) if k else step(-0.016, 0.022, u)
        q = spin(q, TJ[k], A[k][0], w * A[k][1])
    out += wt[:, None] * (q - out)
    # forearm
    ln = np.linalg.norm(elbow)
    if sleeve is not None:
        on = sleeve >= 0
        stretch = (ln - CUFF - gauntlet) / SLEEVE
        out[on, 0] = np.where(sleeve[on] > 0, -CUFF - gauntlet - sleeve[on] * SLEEVE * stretch, p[on, 0] - gauntlet)
    ax, an = between(np.array((-1.0, 0, 0)), unit(elbow))
    return spin(out, np.zeros(3), ax, step(0.004, -0.046, p[:, 0]) * an)


# ------------------------------------------------------------------ surface description of the open hand

def describe(p):
    """Per vertex: s > 0 on the palm side of the side seam, finger index or 4 thumb / -1 palm, u along it, local n."""
    wf, wt = belong(p)
    best = wf.argmax(0)
    s = p[:, 2] - 0.0005
    part, u, loc = np.full(len(p), -1), np.zeros(len(p)), p[:, 2].copy()
    for i in range(4):
        ui = (p - MCP[i]) @ FDIR[i]
        m = (best == i) & (ui > 0.006) & (wt < 0.5)
        ln = p[:, 2] - MCP[i][2]
        part[m], u[m], loc[m] = i, ui[m], ln[m]
        s = np.where(best == i, s + (ln - 0.0005 - s) * step(-0.02, 0.01, ui), s)
    pad = unit((0.15, -0.45, 0.88))
    seg = np.argmin([np.linalg.norm(p - np.clip((p - TJ[k]) @ TDIR[k], 0, TLEN[k])[:, None] * TDIR[k] - TJ[k], axis=1) for k in range(3)], 0)
    ax, jo, off = np.array(TDIR)[seg], np.array(TJ)[seg], np.array((0, TLEN[0], TLEN[0] + TLEN[1]))[seg]
    q = p - jo
    ut = (q * ax).sum(1)
    q = q - ax * ut[:, None]
    ln = q @ pad
    s = s * (1 - wt) + (ln - 0.0005) * wt
    m = wt > 0.5
    part[m], u[m], loc[m] = 4, (ut + off)[m], ln[m]
    return s, part, u, loc


def rbox(f, t, f0, f1, t0, t1, r=0.008):
    """Signed distance to a rounded rectangle, negative inside."""
    a, b = np.abs(f - (f0 + f1) / 2) - (f1 - f0) / 2 + r, np.abs(t - (t0 + t1) / 2) - (t1 - t0) / 2 + r
    return np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - r


PATCH = (0.016, 0.072, -0.0335, 0.0035)                     # grip panel on the palm


def slim(p):
    """Glove fingers are narrower than thick."""
    out = p.copy()
    wf, wt = belong(p)
    for i in range(4):
        u = (p - MCP[i]) @ FDIR[i]
        lat = np.cross(FDIR[i], (0, 0, 1.0))
        d = (p - MCP[i]) @ lat
        out -= lat * (d * 0.09 * wf[i] * (1 - wt) * step(0.006, 0.024, u))[:, None]
    return out


def sculpt(ob, M):
    """Seams, creases, panels on the dense glove; palm side becomes suede."""
    p = get(ob)
    nr = np.empty(len(p) * 3)
    ob.data.vertex_normals.foreach_get("vector", nr)
    nr = nr.reshape(-1, 3)
    nr = np.stack((-nr[:, 1], nr[:, 0], -nr[:, 2]), 1)
    s, part, u, ln = describe(p)
    d = np.zeros(len(p))
    hand = p[:, 0] > -0.004
    d -= 0.00075 * np.exp(-(s / 0.0007) ** 2) * hand        # side seam, with a soft welt on both sides
    d += 0.00030 * np.exp(-((np.abs(s) - 0.0019) / 0.0010) ** 2) * hand
    for i in range(5):
        m = part == i
        js, r = ((LENS[i][0], LENS[i][0] + LENS[i][1]), 0.0095) if i < 4 else ((TLEN[0], TLEN[0] + TLEN[1]), 0.0115)
        end = sum(LENS[i]) if i < 4 else sum(TLEN)
        for j in js:
            x = u - j
            back, front = step(0.0, -0.6 * r, ln), step(0.0, 0.6 * r, ln)
            g = np.zeros(len(p))
            for o, a in ((-0.0048, 0.55), (-0.0017, 1.0), (0.0015, 0.9), (0.0046, 0.5)):
                wob = 0.0006 * np.sin(p[:, 1] * 900 + o * 4000 + i)
                g -= a * 0.00058 * np.exp(-((x - o + wob) / 0.00062) ** 2)
            g += 0.0006 * np.exp(-(x / 0.0060) ** 2)
            f = -0.0011 * np.exp(-(x / 0.0010) ** 2) - 0.0005 * np.exp(-((x - 0.0036) / 0.0008) ** 2)
            d += m * (g * back + f * front)
        # fingernail under the glove and a cap seam before the tip
        tip = np.hypot((u - end + 0.002) / 0.0072, (np.sqrt(np.maximum(0, 1 - 0)) * 0))
        nail = step(0.0, -0.75 * r, ln) * np.clip(1.15 - tip, 0, 0.4) / 0.4
        d += m * 0.00045 * step(0.1, 0.9, nail)
        d -= m * 0.00045 * np.exp(-((u - end + 0.0135) / 0.0005) ** 2) * step(0.0, 0.5 * r, ln)
    palm = (part < 0) & (p[:, 2] > 0.004)
    b = rbox(p[:, 0], p[:, 1], *PATCH)
    d += palm * (0.0007 * step(0.0008, -0.0012, b) - 0.0006 * np.exp(-((b - 0.0009) / 0.0006) ** 2))
    for c0, k, a in ((0.078, 0.10, 0.0007), (0.0665, -0.16, 0.0005)):    # palm lines
        d -= palm * a * np.exp(-((p[:, 0] - c0 - k * p[:, 1]) / 0.0012) ** 2) * (b > 0.001)
    # leather wrinkles: cross folds at the wrist, loose skin elsewhere
    w = np.array([noise.fractal((q[0] * 210, q[1] * 60, q[2] * 60), 1.0, 2.0, 3) for q in p])
    v = np.array([noise.ridged_multi_fractal((q[0] * 95 + 7, q[1] * 80, q[2] * 80), 1.0, 2.0, 4, 1.0, 2.0) for q in p])
    wrist = step(0.035, 0.012, p[:, 0])
    d += w * (0.00010 + 0.00085 * wrist) - 0.00016 * np.clip(v - 1.0, 0, 1.5)
    put(ob, p + nr * d[:, None])
    ob.data.materials.clear()
    for m in (M["glove"], M["suede"], M["panel"]):
        ob.data.materials.append(m)
    lv = np.empty(len(ob.data.loops), np.int32)
    ob.data.loops.foreach_get("vertex_index", lv)
    st = np.empty(len(ob.data.polygons), np.int32)
    ob.data.polygons.foreach_get("loop_start", st)
    vi = lv[st]
    mi = np.where((s[vi] > 0) & hand[vi], 1, 0)
    mi[palm[vi] & (b[vi] < 0.0004)] = 2
    ob.data.polygons.foreach_set("material_index", mi.astype(np.int32))
    ob.data.update()


def stitches(ob, M):
    """Thread along the seams, laid on the dense glove."""
    bvh = BVHTree.FromObject(ob, bpy.context.evaluated_depsgraph_get())
    p = K.Part()

    def b(v):
        return Vector((v[1], -v[0], -v[2]))

    def run(path, ray, gap=0.0031, ln=0.0020):
        path = [np.asarray(q, float) for q in path]
        acc, nxt = 0.0, 0.0
        for a, c in zip(path, path[1:]):
            L = np.linalg.norm(c - a)
            while nxt < acc + L:
                q = a + (c - a) * ((nxt - acc) / L)
                t = (c - a) / L
                nxt += gap
                e = []
                for o in (-ln / 2, ln / 2):
                    h = bvh.ray_cast(b(q + t * o - np.asarray(ray) * 0.03), b(ray).normalized(), 0.06)
                    if h[0] is None:
                        break
                    e.append(h[0] + h[1] * 0.00012)
                if len(e) == 2 and (e[0] - e[1]).length < ln * 1.6:
                    m = (e[0] + e[1]) / 2
                    u = [K.Vector((-q2[0], q2[2], -q2[1])) for q2 in (e[0], m, e[1])]
                    p.tube(M["thread"], u, [0.00022, 0.00036, 0.00022], 5)
            acc += L
    down = (0, 0, -1.0)                                     # rays into the palm
    for ins in (0.0024,):
        f0, f1, t0, t1 = PATCH
        f0, f1, t0, t1, r = f0 + ins, f1 - ins, t0 + ins, t1 - ins, 0.0062
        loop = []
        for cf, ct, a0 in ((f1 - r, t1 - r, 0), (f0 + r, t1 - r, 90), (f0 + r, t0 + r, 180), (f1 - r, t0 + r, 270)):
            for k in range(7):
                a = math.radians(a0 + 15 * k)
                loop.append((cf + r * math.cos(a), ct + r * math.sin(a), 0))
        run(loop + loop[:1], down)
    for i in range(4):                                      # along both edges of every finger back, and across the tip
        lat = np.cross(FDIR[i], (0, 0, 1.0))
        for sd in (-1, 1):
            pts = []
            for k in range(15):
                u = 0.026 + (sum(LENS[i]) - 0.030) * k / 14
                r = np.interp(u, (0, LENS[i][0], LENS[i][0] + LENS[i][1], sum(LENS[i])), RAD[i]) * 0.91
                pts.append(MCP[i] + FDIR[i] * u + lat * sd * r * 0.80)
            run(pts, (0, 0, 1.0))
    run([(0.004 + 0.076 * k / 12, -0.0330 - 0.0045 * math.sin(math.pi * k / 12), 0) for k in range(13)], (0, 0, 1.0))
    run([(0.030 + 0.010 * k, 0.0060 + 0.0010 * k, 0) for k in range(3)], (0, 0, 1.0))
    st = p.to_object("stitch", smooth=80)
    return st


# ------------------------------------------------------------------ parts

def wrist_ring(f, a, grow=0.0):
    k = float(step(-0.018, 0.006, f))                       # the wrist narrows toward the arm
    return np.array((f, math.cos(a) * (0.0278 + 0.0042 * k + grow), math.sin(a) * (0.0262 + grow)))


def sleeve_r(a, u):
    """Jacket sleeve radius: hem at the cuff, cross folds bunched toward it and at the elbow."""
    x, y = math.cos(a), math.sin(a)
    r = 0.0362 + 0.0125 * u ** 0.8
    amp = 0.0052 * (0.35 + 0.65 * math.exp(-u * 5.0) + 0.55 * math.exp(-((u - 0.85) / 0.22) ** 2)) * float(step(0.075, 0.15, u))
    n = noise.noise((x * 0.9 + 3, y * 0.9, u * 13 + 0.9 * x))
    m = noise.noise((x * 1.7, y * 1.7 + 5, u * 24 - 1.4 * y))
    ridge = (1 - abs(n) * 2.6) * 0.75 + (1 - abs(m) * 2.6) * 0.35 - 0.55
    return r + amp * ridge


def sleeve_mesh(M, name, seg, rows, fine):
    p = K.Part()
    rings = []

    def ring(f, r):
        return [to_unity((f, math.cos(a) * r(a), math.sin(a) * r(a) * 0.94)) for a in (2 * math.pi * k / seg for k in range(seg))]
    rings.append(ring(-CUFF - 0.016, lambda a: 0.0315))
    rings.append(ring(-CUFF - 0.0012, lambda a: 0.0335))
    for k in range(rows + 1):
        u = (k / rows) ** 1.15
        edge = 0.0016 * (1 - float(step(0, 0.006, u)))
        hem = 0.0011 * float(step(0.078, 0.070, u)) - (0.0008 * math.exp(-((u - 0.076) / 0.0022) ** 2) if fine else 0)
        small = (lambda a: 0.0006 * noise.fractal((math.cos(a) * 5, math.sin(a) * 5, u * 62), 1, 2, 3)) if fine else (lambda a: 0)
        rings.append(ring(-CUFF - max(u, 1e-4) * SLEEVE, lambda a: sleeve_r(a, u) + hem - edge + small(a)))
    rings.append(ring(-CUFF - SLEEVE, lambda a: 0.020))
    p.loft(M["cloth"], rings)
    return p.to_object(name, smooth=180)


def sleeve_u(p):
    u = (-CUFF - p[:, 0]) / SLEEVE
    inner = np.hypot(p[:, 1], p[:, 2] / 0.94) < 0.0338
    return np.where(inner & (u < 0.2), 0.0, np.maximum(u, 0.0))


def flap(part, mat, f0, f1, a0, a1, ring, thick, seg, point=0.0):
    """Curved strap end lying on ring(f, angle, grow); tapered tip at a1."""
    rows = []
    for k in range(seg + 1):
        t = k / seg
        a = math.radians(a0 + (a1 - a0) * t)
        cut = point * max(0.0, (t - 0.82) / 0.18) ** 1.6
        lo, hi = f0 + cut, f1 - cut
        e = 0.0008
        h = thick * (0.35 if k in (0, seg) else 1.0)
        rows.append([to_unity(ring(f, a, g)) for f, g in ((lo, -0.0006), (lo, h * 0.7), (lo + e, h), (hi - e, h), (hi, h * 0.7), (hi, -0.0006))])
    part.loft(mat, rows)


def trims(M):
    """Knuckle guard, finger pads, velcro wrist strap, cuff tab. Light geometry, used for both."""
    p = K.Part()

    def dome(c, d, half_f, half_t, h, sink, rows=4, seg=14):
        """Low oval pad on the back of the hand; d = direction along the finger."""
        c, d = np.asarray(c, float), unit(d)
        lat = np.cross(d, (0, 0, 1.0))
        rings = []
        for k in range(rows):
            x = k / (rows - 1)
            q = (1.0, 0.97, 0.80, 0.42)[k] if rows == 4 else 1 - 0.6 * x
            z = (-sink, h * 0.45, h * 0.88, h)[k] if rows == 4 else h * x
            ring = []
            for j in range(seg):
                a = 2 * math.pi * j / seg
                cx, sx = math.cos(a), math.sin(a)
                o = math.copysign(abs(cx) ** 0.75, cx) * half_f * q
                l = math.copysign(abs(sx) ** 0.75, sx) * half_t * q
                drop = (l / half_t) ** 2 * half_t * 0.42      # wrap over the round knuckle
                ring.append(to_unity(c + d * o + lat * l + np.array((0, 0, -z + drop))))
            rings.append(ring)
        p.loft(M["armor"], rings)
    for i in range(4):
        m = MCP[i]
        back = m[2] - 0.0122
        dome((m[0] - 0.0015, m[1], back + 0.0014), FDIR[i], 0.0150, 0.0088 if i < 3 else 0.0080, 0.0042, 0.0030, seg=12)
        dome((m[0] - 0.0020, m[1], back - 0.0022), FDIR[i], 0.0088, 0.0044, 0.0030, 0.0010, seg=8)      # raised core
        c = m + FDIR[i] * LENS[i][0] * 0.56
        r = (RAD[i][0] + RAD[i][1]) / 2
        dome((c[0], c[1], m[2] - r + 0.0010), FDIR[i], 0.0092, 0.0058 if i < 3 else 0.0050, 0.0021, 0.0020, seg=10)
    seg = 28
    rows = []
    for f, g in ((-0.0168, -0.0040), (-0.0168, 0.0010), (-0.0155, 0.0017), (0.0055, 0.0017), (0.0068, 0.0010), (0.0070, -0.0040)):
        rows.append([to_unity(wrist_ring(f, 2 * math.pi * k / seg, g)) for k in range(seg)])
    p.loft(M["strap"], rows, cap=False)
    flap(p, M["velcro"], -0.0150, 0.0050, -165, -62, lambda f, a, g: wrist_ring(f, a, g + 0.0017), 0.0016, 10, point=0.0055)
    flap(p, M["armor"], -0.0125, 0.0025, -72, -50, lambda f, a, g: wrist_ring(f, a, g + 0.0017), 0.0026, 4, point=0.004)

    def cuff(f, a, g):
        u = max(0.0, (-CUFF - f) / SLEEVE)
        r = 0.0362 + 0.0125 * u ** 0.8 + 0.0011 + g
        return np.array((f, math.cos(a) * r, math.sin(a) * r * 0.94))
    flap(p, M["cloth"], -CUFF - 0.0190, -CUFF - 0.0035, -40, 48, cuff, 0.0018, 8, point=0.0045)
    return p.to_object("trims", smooth=44)


def build(M):
    """Returns [(light, dense)] of the open right arm."""
    caps = []

    def cap(a, b, ra, rb):
        caps.append((to_unity(a), to_unity(b), ra, rb))
    for (f, t, n) in MCP:
        cap((0.012, t * 0.62, 0), (f, t, n), 0.0155, 0.0122)
    cap((0.022, 0.018, 0.007), (0.060, 0.026, 0.006), 0.0165, 0.0120)
    cap((0.020, -0.018, 0.006), (0.062, -0.026, 0.005), 0.0155, 0.0115)
    cap((-0.008, 0, 0), (0.020, 0, 0), 0.0225, 0.0225)
    cap((-0.008, 0.009, 0), (0.020, 0.013, 0), 0.0200, 0.0190)
    cap((-0.008, -0.009, 0), (0.020, -0.013, 0), 0.0200, 0.0190)
    for i in range(4):
        a = MCP[i]
        for k in range(3):
            b = a + FDIR[i] * LENS[i][k]
            cap(a, b, RAD[i][k], RAD[i][k + 1])
            a = b
    for k in range(3):
        cap(TJ[k], TJ[k + 1], TRAD[k], TRAD[k + 1])
    cap((0.0, 0, 0), (-0.068, 0, 0), 0.0235, 0.0265)
    light = K.blob("glove", caps, M["glove"], 0.0017, 12)
    dense = K.blob("glove_hi", caps, M["glove"], 0.0007, 70)
    for o in (light, dense):
        put(o, slim(get(o)))
    bpy.ops.object.select_all(action="DESELECT")
    light.select_set(True)
    bpy.context.view_layer.objects.active = light
    bpy.ops.object.quadriflow_remesh(mode="FACES", target_faces=3600, use_preserve_sharp=False, use_preserve_boundary=False, seed=3)
    dec = light.modifiers.new("D", "DECIMATE")             # flat palm and wrist give their faces to the fingers
    dec.ratio = 3050 / (2 * len(light.data.polygons))
    K.apply_mods(light)
    bm = bmesh.new()                                       # loops where the wrist bends
    bm.from_mesh(light.data)
    for f in (-0.008, -0.024, -0.040):
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-4, plane_co=(0, -f, 0), plane_no=(0, 1, 0))
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(light.data)
    bm.free()
    skin = BVHTree.FromObject(dense, bpy.context.evaluated_depsgraph_get())
    for v in light.data.vertices:                          # remeshing shrank it a little
        v.co = skin.find_nearest(v.co)[0]
    for f in light.data.polygons:
        f.use_smooth = True
    print("GLOVE faces", len(light.data.polygons), "dense", len(dense.data.polygons))
    for f in light.data.polygons:
        f.use_smooth = True
    sculpt(dense, M)
    dense = K.join([dense, stitches(dense, M)], "glove_hi")
    tr = trims(M)
    tr_hi = tr.copy()
    tr_hi.data = tr.data.copy()
    bpy.context.scene.collection.objects.link(tr_hi)
    return [(light, dense), (tr, tr_hi), (sleeve_mesh(M, "sleeve", 24, 11, False), sleeve_mesh(M, "sleeve_hi", 220, 460, True))]


def seams(light):
    """Cut the glove like a real one: a back and a palm half."""
    c = np.array([tuple(f.center) for f in light.data.polygons])
    s = describe(np.stack((-c[:, 1], c[:, 0], -c[:, 2]), 1))[0] > 0
    side = {}
    for f in light.data.polygons:
        for e in f.edge_keys:
            side.setdefault(e, []).append(s[f.index])
    for e in light.data.edges:
        v = side.get(e.key, [])
        e.use_seam = bool(len(v) == 2 and v[0] != v[1])


def unwrap(lows):
    glove, trim, sleeve = lows
    K.unwrap([trim], 0.004)
    seams(glove)
    co = get(sleeve)
    for e in sleeve.data.edges:                             # one seam under the arm, rings at cuff lip and elbow cap
        a, b = co[e.vertices[0]], co[e.vertices[1]]
        under = all(abs(math.atan2(q[2], q[1]) - math.pi / 2) < 0.12 for q in (a, b))
        lip = all(abs(q[0] + CUFF + 0.0012) < 1e-4 and np.hypot(q[1], q[2] / 0.94) < 0.034 for q in (a, b))
        end = all(q[0] < -CUFF - SLEEVE + 1e-4 and np.hypot(q[1], q[2] / 0.94) > 0.03 for q in (a, b))
        e.use_seam = bool(under or lip or end)
    for o in (glove, sleeve):
        while o.data.uv_layers:
            o.data.uv_layers.remove(o.data.uv_layers[0])
        o.data.uv_layers.new(name="UVMap")
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0.004)
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    for o in lows:
        o.select_set(True)
    bpy.context.view_layer.objects.active = glove
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = np.empty(len(sleeve.data.loops) * 2)               # the sleeve needs less detail than the hand
    sleeve.data.uv_layers[0].data.foreach_get("uv", uv)
    sleeve.data.uv_layers[0].data.foreach_set("uv", uv * 0.62)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(margin=0.004)
    bpy.ops.object.mode_set(mode="OBJECT")


def materials():
    """CARBON CHALK first-person hands: obsidian gloves with chalk stitching + bone-white coat sleeves."""
    k = K.material
    return {
        "glove": k("F_Glove", (0.016, 0.017, 0.022), 0.62, 0, (0.010, 0.011, 0.015), 70, bump=0.55, bump_scale=1500,
                   wear=(0.52, 0.51, 0.49), wear_amount=0.55, wear_radius=0.0015),
        "suede": k("F_Suede", (0.026, 0.026, 0.030), 0.90, 0, (0.018, 0.018, 0.022), 95, bump=0.45, bump_scale=2600),
        "panel": k("F_GripPanel", (0.020, 0.020, 0.024), 0.82, 0, (0.032, 0.032, 0.036), 420, bump=0.9, bump_scale=950),
        "armor": k("F_Armor", (0.010, 0.011, 0.014), 0.42, 0, (0.016, 0.017, 0.020), 200, bump=0.12, bump_scale=1800,
                   wear=(0.86, 0.84, 0.81), wear_amount=0.85, wear_radius=0.0011, rounded=0.0009),
        "strap": k("F_Strap", (0.014, 0.015, 0.019), 0.84, 0, (0.009, 0.010, 0.013), 900, bump=0.8, bump_scale=1100, grain=(1, 0.25, 1), rounded=0.0005),
        "velcro": k("F_Velcro", (0.020, 0.020, 0.024), 0.95, 0, (0.010, 0.010, 0.013), 1300, bump=1.0, bump_scale=1500, rounded=0.0005),
        "thread": k("F_Thread", (0.90, 0.88, 0.84), 0.65),
        "cloth": k("F_Cloth", (0.78, 0.76, 0.72), 0.92, 0, (0.42, 0.41, 0.39), 30, bump=0.6, bump_scale=1250,
                   wear=(0.94, 0.92, 0.89), wear_amount=0.40, wear_radius=0.0018),
    }


def posed(arm, u, name, side, place, **pose):
    """Bent copy of the arm. place(f, t, n arrays) -> Unity coordinates."""
    me = arm.data.copy()
    ob = bpy.data.objects.new(name, me)
    me.name = name
    bpy.context.scene.collection.objects.link(ob)
    q = place(bend(get(arm), sleeve=u, **pose))
    me.vertices.foreach_set("co", np.stack((-q[:, 0], -q[:, 2], q[:, 1]), 1).ravel())
    if side < 0:
        me.flip_normals()
    me.update()
    return ob


def main():
    weapons = {n: [o for o in bpy.data.objects if o.name == n or (o.parent and o.parent.name == n)]
               for n in ("SM_AK47", "SM_Deagle", "SM_Karambit")}
    for obs in weapons.values():
        for o in obs:
            o.hide_render = True
    pairs = build(materials())
    lows, highs = [a for a, _ in pairs], [b for _, b in pairs]
    unwrap(lows)
    bake = "nobake" not in ARGS
    # Light and dense parts in pairs, each pair on its own: no shadows between parts that slide over each other.
    if bake:
        for i, (a, b) in enumerate(pairs):
            a.location.x = b.location.x = i * 2.0
        bpy.context.view_layer.update()
        K.bake_set(lows, "FPHands", os.path.join(ROOT, "Assets", "Art", "Textures", "Weapons"), RES, highs, cage=(0.0026, 0.0010, 0.0090), ray=(0.0070, 0.0030, 0.0220))
        for a, b in pairs:
            a.location.x = b.location.x = 0
    prev = os.environ.get("KIT_PREVIEW")
    if prev:
        for a, b in pairs:
            a.hide_render = True
        for tag, eye in (("back", (0.10, 0.48, -0.06)), ("palm", (-0.10, -0.48, -0.06))):
            K.preview(f"{prev}/dense_{tag}.png", eye, (0, 0, 0.03), lens=52, res=(1100, 1100))
        for a, b in pairs:
            a.hide_render = False
    for b in highs:
        bpy.data.objects.remove(b, do_unlink=True)
    n = [len(o.data.vertices) for o in lows]
    u = np.concatenate([np.full(n[0] + n[1], -1.0), sleeve_u(get(lows[2]))])
    tab = get(lows[1])[:, 0] < -CUFF + 0.001                # the cuff tab rides on the sleeve
    k = np.arange(n[0], n[0] + n[1])[tab]
    u[k] = (-CUFF - get(lows[1])[tab, 0]) / SLEEVE
    arm = K.join(lows, "arm")
    print("TRIS one arm", sum(len(p.vertices) - 2 for p in arm.data.polygons))

    fp = {}
    for tag, g in H.GRIPS.items():
        F, T, N = (np.array(a) for a in H.frame(g))
        W = np.array(H.wrist(g))
        e = np.array(g["elbow"]) - W
        fp[tag] = posed(arm, u, "SM_FP_" + tag, g["side"], lambda q: W + q[:, :1] * F + q[:, 1:2] * T + q[:, 2:] * N,
                        curls=g["curls"], fan=0.035, thumb=g["thumb"], elbow=np.array((e @ F, e @ T, e @ N)), gauntlet=max(0.0, g.get("gauntlet", 0.0) - 0.025))
    for side, nm in ((1, "R"), (-1, "L")):                  # the open pair, for rigging
        fp["open" + nm] = posed(arm, u, "SM_FP_Open_" + nm, side, lambda q: np.stack((side * (0.16 - q[:, 1]), -q[:, 2], q[:, 0]), 1),
                                curls=((6, 10, 6), (7, 11, 7), (8, 12, 7), (10, 13, 8)), fan=0.10, thumb=TDIR, elbow=np.array((-0.34, 0, 0)))
    bpy.data.objects.remove(arm, do_unlink=True)
    for o in fp.values():
        print("SIZE", o.name, [round(c, 3) for c in o.dimensions])
    if bake:
        for tag in H.GRIPS:
            K.export_fbx([fp[tag]], os.path.join(ROOT, "Assets", "Resources", "Weapons", fp[tag].name + ".fbx"))
    if prev:
        shots = [("SM_AK47", ("AK_R", "AK_L"), (0.165, -0.168, 0.34)), ("SM_Deagle", ("DG_R", "DG_L"), (0.140, -0.130, 0.41)),
                 ("SM_Karambit", ("KN_R",), (0.28, -0.22, 0.42)), ("open", ("openR", "openL"), None)]
        for w, tags, rig in shots:
            for n2, obs in weapons.items():
                for o in obs:
                    o.hide_render = n2 != w
            for t, o in fp.items():
                o.hide_render = t not in tags
            if rig is None:
                K.preview(f"{prev}/open_back.png", (0, 0.75, -0.04), (0, 0, -0.04), lens=40, res=(1400, 1000))
                K.preview(f"{prev}/open_palm.png", (0, -0.75, -0.04), (0, 0, -0.04), lens=40, res=(1400, 1000))
                continue
            eye = tuple(-c for c in rig)
            K.preview(f"{prev}/fp_{w}.png", eye, (eye[0], eye[1], eye[2] + 1), fov=62)
            K.preview(f"{prev}/fps_{w}.png", (-0.62, 0.10, 0.15), (0, -0.05, 0.02), lens=50, res=(1300, 850))
            K.preview(f"{prev}/fpr_{w}.png", (0.62, 0.10, 0.15), (0, -0.05, 0.02), lens=50, res=(1300, 850))
    if bake:
        keep = set(fp.values())
        for o in [o for o in bpy.data.objects if o not in keep]:
            bpy.data.objects.remove(o, do_unlink=True)
        for o in keep:
            o.hide_render = False
        bpy.ops.outliner.orphans_purge(do_recursive=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "FPArms.blend"), compress=True)


main()
