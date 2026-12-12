"""Rigged soldier SM_Soldier.fbx: one skinned mesh, one texture set, 20 bones.

blender -b --python Art/Source/soldier_kit.py [-- nobake] [res=2048]
Authored in Unity coordinates (faces +Z, feet at y = 0). Face is covered (balaclava + goggles),
all gear is original. HumanCharacter.cs poses the bones by name and puts the hitboxes on them.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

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
    M = H.glove_materials()
    M["trouser"] = K.material("S_Trouser", (0.100, 0.098, 0.072), 0.92, 0, (0.062, 0.064, 0.048), 24, bump=0.5, bump_scale=420)
    M["vest"] = K.material("S_Vest", (0.060, 0.058, 0.046), 0.88, 0, (0.040, 0.039, 0.032), 40, bump=0.5, bump_scale=500,
                           wear=(0.13, 0.125, 0.10), wear_amount=0.6, wear_radius=0.004)
    M["web"] = K.material("S_Web", (0.042, 0.041, 0.034), 0.9, 0, (0.03, 0.03, 0.025), 60, bump=0.4, bump_scale=600)
    M["helmet"] = K.material("S_Helmet", (0.085, 0.084, 0.060), 0.66, 0, (0.062, 0.062, 0.046), 30, bump=0.3, bump_scale=500,
                             wear=(0.17, 0.16, 0.12), wear_amount=0.7, wear_radius=0.004)
    M["knit"] = K.material("S_Knit", (0.022, 0.022, 0.022), 0.95, 0, (0.032, 0.031, 0.030), 70, bump=0.6, bump_scale=380)
    M["lens"] = K.material("S_Lens", (0.012, 0.014, 0.018), 0.08, 0.35, (0.02, 0.016, 0.012), 8)
    M["rubber"] = K.material("S_Rubber", (0.016, 0.016, 0.016), 0.82, 0, (0.024, 0.023, 0.022), 60)
    M["boot"] = K.material("S_Boot", (0.085, 0.060, 0.038), 0.78, 0, (0.055, 0.040, 0.027), 34, bump=0.4, bump_scale=260,
                           wear=(0.16, 0.12, 0.08), wear_amount=0.5, wear_radius=0.003)
    M["scarf"] = K.material("S_Scarf", (0.300, 0.225, 0.135), 0.95, 0, (0.215, 0.160, 0.098), 46, bump=0.6, bump_scale=300)
    M["band"] = K.material("S_Band", (0.36, 0.022, 0.018), 0.85, 0, (0.27, 0.016, 0.014), 50, bump=0.4, bump_scale=420)
    return M


SKIN = []   # (object, bone chain)


def add(ob, *bones):
    SKIN.append((ob, bones))
    return ob


def ell(y, hw, hh, z=0.0, x=0.0, p=2.4, n=32):
    """Horizontal ring (around the Y axis)."""
    return K.ring((x, y, z), hw, hh, p=p, n=n, plane="yup")


def torso(M):
    c = []
    for s in (-1, 1):
        c += [((s * 0.070, 0.965, 0.0), (s * 0.055, 1.10, 0.004), 0.103, 0.098),
              ((s * 0.055, 1.10, 0.004), (s * 0.078, 1.30, 0.0), 0.098, 0.112),
              ((s * 0.078, 1.30, 0.0), (s * 0.095, 1.40, -0.015), 0.112, 0.088),
              ((s * 0.045, 1.455, -0.018), (s * 0.170, 1.432, -0.02), 0.058, 0.066),
              ((s * 0.052, 0.935, -0.050), (s * 0.055, 0.99, -0.05), 0.082, 0.07)]
    c.append(((0, 1.42, -0.016), (0, 1.50, -0.010), 0.075, 0.062))
    add(K.blob("torso", c, M["cloth"], 0.008, 3, [(0.11, 0.016), (0.035, 0.005)], faces=4200), "Hips", "Spine", "Chest")
    col = K.Part()                                        # jacket collar
    col.loft(M["cloth"], [ell(1.475, 0.076, 0.078, -0.012), ell(1.500, 0.073, 0.076, -0.008), ell(1.524, 0.072, 0.074, -0.004),
                          ell(1.526, 0.066, 0.068, -0.004), ell(1.500, 0.064, 0.066, -0.008)], cap=False)
    add(col.to_object("collar"), "Neck", "Chest")


def scarf(M):
    """Wrapped neck scarf: breaks up the neck line between vest and helmet."""
    c = []
    for lvl, (y, r, rr) in enumerate(((1.496, 0.092, 0.032), (1.532, 0.082, 0.031), (1.562, 0.070, 0.025))):
        pts = [V((math.sin(a) * r * 1.05, y + 0.011 * math.sin(a * 2 + lvl * 2.1) - 0.012 * math.cos(a), 0.002 + math.cos(a) * r))
               for a in [2 * math.pi * k / 10 for k in range(11)]]
        c += [(p, q, rr, rr) for p, q in zip(pts, pts[1:])]
    c += [((0.01, 1.50, 0.095), (-0.015, 1.435, 0.118), 0.034, 0.030), ((-0.015, 1.435, 0.118), (-0.010, 1.395, 0.138), 0.030, 0.012)]
    add(K.blob("scarf", c, M["scarf"], 0.0055, 2, [(0.035, 0.016), (0.014, 0.004)], faces=2600), "Neck", "Chest")


def limbs(M):
    for tag, s in (("L", -1), ("R", 1)):
        _, sh, el = J["UpperArm" + tag]
        wr = J["Forearm" + tag][2]
        d = (wr - el).normalized()
        c = [(sh - V((s * 0.015, 0, 0)), sh.lerp(el, 0.35), 0.071, 0.061), (sh.lerp(el, 0.35), el, 0.061, 0.049),
             (el, el.lerp(wr, 0.35), 0.049, 0.048), (el.lerp(wr, 0.35), wr - d * 0.045, 0.048, 0.037)]
        add(K.blob("sleeve" + tag, c, M["cloth"], 0.0055, 3, [(0.055, 0.014), (0.02, 0.004)], faces=2600),
            "Clavicle" + tag, "UpperArm" + tag, "Forearm" + tag)
        u = d.cross(V((0, 0, 1))).normalized()
        w = d.cross(u)
        e = K.Part()
        rg = lambda o, r: [tuple(wr - d * 0.052 + d * o + (u * math.cos(a) + w * math.sin(a)) * r)
                           for a in [2 * math.pi * k / 20 for k in range(20)]]
        e.loft(M["cloth"], [rg(0, 0.034), rg(0.003, 0.040), rg(0.024, 0.040), rg(0.027, 0.035)], cap=False)
        add(e.to_object("cuff" + tag), "Forearm" + tag)
        # Elbow pad and red team band
        ed = (el - sh).normalized()
        eu = ed.cross(V((0, 0, 1))).normalized()
        g = K.Part()
        arm = sh.lerp(el, 0.40)
        ew = ed.cross(eu)
        rb = lambda o, r: [tuple(arm + ed * o + (eu * math.cos(a) + ew * math.sin(a)) * r)
                           for a in [2 * math.pi * k / 28 for k in range(28)]]
        g.loft(M["band"], [rb(-0.030, 0.062), rb(-0.028, 0.0695), rb(0.026, 0.0675), rb(0.028, 0.060)], cap=False)
        add(g.to_object("band" + tag), "UpperArm" + tag)

        # Hand in its gripping pose, following the forearm
        side = 1 if tag == "R" else -1
        F = d
        T = V((0, 0, 1))
        T = (T - F * F.dot(T)).normalized()
        N = F.cross(T) if side > 0 else T.cross(F)
        grip = H.GRIPS["AK_R" if tag == "R" else "DG_L"]
        for o in H.hand_parts(grip, "hand" + tag, M, voxel=0.0034, faces=1700, forearm=False, W=wr, axes=(F, T, N), scale=1.04):
            add(o, "Hand" + tag)

        _, hip, kn = J["Thigh" + tag]
        an = J["Shin" + tag][2]
        c = [(hip + V((-s * 0.008, 0.015, 0)), hip.lerp(kn, 0.4), 0.100, 0.088), (hip.lerp(kn, 0.4), kn, 0.088, 0.067),
             (kn, kn.lerp(an, 0.35) + V((0, 0, -0.012)), 0.067, 0.066), (kn.lerp(an, 0.35) + V((0, 0, -0.012)), V((an.x, 0.235, an.z)), 0.066, 0.058)]
        add(K.blob("trouser" + tag, c, M["trouser"], 0.0065, 3, [(0.075, 0.020), (0.028, 0.005)], faces=3400),
            "Hips", "Thigh" + tag, "Shin" + tag)
        # Knee pad
        kp = K.Part()
        for y, hw, dz in ((0.0, 0.052, 0.0),):
            rings = []
            for i in range(9):
                t = i / 8
                yy = kn.y + 0.075 - 0.150 * t
                b = math.sin(math.pi * (0.10 + 0.80 * t))
                rings.append([(kn.x + math.sin(a) * (0.050 + 0.018 * b), yy, kn.z + 0.008 + math.cos(a) * (0.062 + 0.018 * b))
                              for a in [math.radians(-82 + 164 * k / 12) for k in range(13)]]
                             + [(kn.x + math.sin(a) * (0.046 + 0.010 * b), yy, kn.z + 0.004 + math.cos(a) * (0.052 + 0.010 * b))
                                for a in [math.radians(82 - 164 * k / 12) for k in range(13)]])
            kp.loft(M["rubber"], rings)
        for dy in (-0.052, 0.050):
            kp.loft(M["web"], [ell(kn.y + dy - 0.011, 0.071, 0.073, kn.z - 0.002, kn.x), ell(kn.y + dy + 0.011, 0.072, 0.074, kn.z - 0.002, kn.x)], cap=False)
        add(kp.to_object("knee" + tag), "Thigh" + tag, "Shin" + tag)

        # Boot: shaft, foot, sole, laces
        fx = J["Foot" + tag][2].x
        c = [((an.x, 0.250, -0.028), (an.x, 0.115, -0.030), 0.057, 0.052), ((an.x, 0.095, -0.035), (an.x, 0.070, -0.048), 0.047, 0.044),
             ((an.x, 0.100, -0.015), (fx, 0.062, 0.085), 0.050, 0.047), ((fx - s * 0.012, 0.056, 0.080), (fx - s * 0.010, 0.048, 0.135), 0.041, 0.036),
             ((fx + s * 0.010, 0.054, 0.080), (fx + s * 0.010, 0.046, 0.118), 0.039, 0.033)]
        boot = K.blob("boot" + tag, c, M["boot"], 0.0048, 3, [(0.04, 0.004)], faces=1700)
        add(boot, "Shin" + tag, "Foot" + tag)
        so = K.Part()
        out = []
        for k in range(28):
            a = 2 * math.pi * k / 28
            z = 0.030 + math.cos(a) * 0.134
            wd = 0.033 + 0.009 * math.sin((z + 0.12) / 0.30 * math.pi) + (0.004 if z > 0.05 else 0)
            out.append((an.x + (fx - an.x) * max(0, min(1, (z + 0.03) / 0.12)) + math.copysign(abs(math.sin(a)) ** 0.75, math.sin(a)) * wd, z))
        so.loft(M["rubber"], [[(x, y, z) for x, z in out] for y in (0.0, 0.004, 0.026, 0.030)])
        for i in range(6):
            t = i / 5
            so.tube(M["web"], [(an.x + (fx - an.x) * (1 - t) + q * 0.020, 0.112 + 0.115 * t + (0.004 if q == 0 else 0), 0.062 - 0.048 * t - abs(q) * 0.006 + 0.004)
                               for q in (-1, -0.5, 0, 0.5, 1)], 0.0032, 8)
        add(so.to_object("sole" + tag), "Foot" + tag)


def vest(M):
    v = K.Part()
    # Plate carrier shell
    v.loft(M["vest"], [ell(y, hw, hh, z, p=2.9) for y, hw, hh, z in
                       ((1.085, 0.158, 0.118, 0.002), (1.090, 0.170, 0.130, 0.002), (1.16, 0.174, 0.133, 0.001), (1.25, 0.183, 0.138, -0.001),
                        (1.33, 0.186, 0.138, -0.004), (1.345, 0.176, 0.128, -0.004))])
    # Front / back plates
    v.side(M["vest"], [(0.118, 1.105), (0.140, 1.105), (0.152, 1.14), (0.152, 1.35), (0.128, 1.415), (0.095, 1.415)], 0.118, bevel=0.012, seg=3)
    v.side(M["vest"], [(-0.118, 1.105), (-0.142, 1.105), (-0.152, 1.14), (-0.154, 1.36), (-0.136, 1.43), (-0.105, 1.43)], 0.122, bevel=0.012, seg=3)
    for s in (-1, 1):                                     # shoulder straps
        rings = []
        for i in range(13):
            a = math.radians(-8 + 196 * i / 12)
            c = V((s * 0.092, 1.400 + math.sin(a) * 0.118, -0.016 + math.cos(a) * 0.128))
            n = V((0, math.sin(a), math.cos(a)))
            rings.append([tuple(c + V((x * 0.030, 0, 0)) + n * h) for x, h in ((-1, -0.004), (-1, 0.008), (-0.6, 0.012), (0.6, 0.012), (1, 0.008), (1, -0.004))])
        v.loft(M["vest"], rings)
    # Webbing rows
    for z0, sg, ys in ((0.1525, 1, (1.335, 1.362, 1.389)), (-0.1545, -1, (1.14, 1.175, 1.21, 1.245, 1.28, 1.315, 1.35))):
        for y in ys:
            v.box(M["web"], (0, y, z0 - (0.012 if (sg > 0 and y > 1.37) else 0)), (0.205, 0.015, 0.005), bevel=0.0015)
    # Three rifle magazine pouches with flaps
    for x in (-0.078, 0, 0.078):
        v.box(M["vest"], (x, 1.205, 0.171), (0.070, 0.150, 0.042), bevel=0.010, seg=3)
        v.box(M["vest"], (x, 1.268, 0.174), (0.074, 0.048, 0.048), (4, 0, 0), bevel=0.009, seg=3)
        v.box(M["web"], (x, 1.222, 0.194), (0.020, 0.055, 0.004), bevel=0.0015)
        v.box(M["rubber"], (x, 1.246, 0.1985), (0.024, 0.016, 0.006), bevel=0.002)
    # Chest admin pouch, radio + antenna, side pouches, back pack
    v.box(M["vest"], (0.045, 1.352, 0.163), (0.088, 0.050, 0.022), bevel=0.007)
    v.box(M["rubber"], (-0.182, 1.275, 0.052), (0.036, 0.130, 0.058), (0, 8, 0), bevel=0.007)
    v.tube(M["rubber"], [(-0.184, 1.335, 0.040), (-0.188, 1.42, 0.036), (-0.196, 1.56, 0.010)], [0.0055, 0.0045, 0.003], 8)
    v.cyl(M["rubber"], (-0.180, 1.338, 0.066), (-0.180, 1.352, 0.066), 0.008, seg=12, chamfer=0.001)
    v.box(M["vest"], (0.184, 1.185, 0.030), (0.044, 0.130, 0.105), bevel=0.012, seg=3)
    v.box(M["vest"], (-0.180, 1.150, -0.030), (0.040, 0.100, 0.095), bevel=0.012, seg=3)
    v.box(M["vest"], (0, 1.245, -0.185), (0.205, 0.235, 0.070), (2, 0, 0), bevel=0.022, seg=4)
    v.box(M["vest"], (0, 1.195, -0.226), (0.150, 0.110, 0.030), (2, 0, 0), bevel=0.011, seg=3)
    for x in (-0.07, 0.07):
        v.box(M["web"], (x, 1.245, -0.222), (0.018, 0.225, 0.004), (2, 0, 0), bevel=0.001)
    add(v.to_object("vest"), "Spine", "Chest")
    # Belt line
    b = K.Part()
    b.loft(M["web"], [ell(y, hw, hh, 0.0, p=2.4, n=40) for y, hw, hh in ((0.985, 0.168, 0.118), (0.988, 0.180, 0.130), (1.033, 0.178, 0.128), (1.036, 0.166, 0.116))], cap=False)
    b.box(M["rubber"], (0, 1.010, 0.133), (0.055, 0.040, 0.012), bevel=0.004)
    for x, z, ry in ((0.150, 0.075, 50), (-0.150, 0.075, -50), (-0.172, -0.020, -90), (0.085, -0.122, 160), (-0.085, -0.122, -160)):
        b.box(M["vest"], (x, 0.985, z), (0.070, 0.100, 0.044), (0, ry, 0), bevel=0.010, seg=3)
    add(b.to_object("belt"), "Hips")
    h = K.Part()                                          # thigh holster (right) with pistol grip
    h.box(M["rubber"], (0.205, 0.800, 0.012), (0.034, 0.170, 0.075), (6, 0, 4), bevel=0.010, seg=3)
    h.box(M["rubber"], (0.212, 0.905, -0.030), (0.026, 0.085, 0.040), (-18, 0, 4), bevel=0.007)
    h.box(M["web"], (0.188, 0.920, 0.012), (0.010, 0.130, 0.040), bevel=0.003)
    h.loft(M["web"], [ell(0.782, 0.099, 0.100, 0.005, 0.104), ell(0.806, 0.101, 0.102, 0.005, 0.104)], cap=False)
    add(h.to_object("holster"), "ThighR")


def head(M):
    c = [((0, 1.50, -0.008), (0, 1.60, 0.000), 0.066, 0.066), ((0, 1.685, -0.018), (0, 1.690, 0.008), 0.088, 0.078),
         ((0, 1.600, 0.030), (0, 1.625, 0.045), 0.047, 0.050), ((0, 1.640, 0.030), (0, 1.700, 0.026), 0.066, 0.062),
         ((0, 1.655, 0.088), (0, 1.632, 0.099), 0.012, 0.0155)]
    for s in (-1, 1):
        c.append(((s * 0.030, 1.620, 0.015), (s * 0.040, 1.655, 0.030), 0.045, 0.047))
    add(K.blob("head", c, M["knit"], 0.0042, 4, [(0.03, 0.002)], faces=3000), "Neck", "Head")
    h = K.Part()
    # High-cut helmet shell: rings from brim to crown, brim is lower at the back
    rings = []
    n = 40
    for i in range(10):
        t = i / 9
        a = math.radians(2 + 84 * t)
        k = math.cos(a) ** 0.80
        ring = []
        for j in range(n):
            b = 2 * math.pi * j / n
            sx, cz = math.sin(b), math.cos(b)
            brim = 1.702 + 0.026 * max(0, cz) ** 1.5 - 0.052 * max(0, -cz) ** 1.3 + 0.030 * (1 - abs(cz)) ** 3
            y = brim + (1.822 - brim) * math.sin(a)
            ring.append((sx * 0.116 * k, y, -0.006 + cz * 0.138 * k))
        rings.append(ring)
    inner = [tuple((V(p) - V((0, 0, -0.006))) * 1 + V((0, 0, -0.006)) + V((-p[0] * 0.07, 0.004, -(p[2] + 0.006) * 0.07))) for p in rings[0]]
    h.loft(M["helmet"], [inner] + rings)
    for s in (-1, 1):
        h.box(M["rubber"], (s * 0.1075, 1.752, -0.008), (0.009, 0.018, 0.105), (0, 0, s * 14), bevel=0.003)        # rails
        h.tube(M["web"], [(s * 0.104, 1.715, 0.045), (s * 0.090, 1.655, 0.048), (s * 0.052, 1.585, 0.060), (0, 1.566, 0.066)], 0.0045, 8)
        h.tube(M["web"], [(s * 0.104, 1.700, -0.055), (s * 0.092, 1.655, -0.010), (s * 0.072, 1.610, 0.048)], 0.0042, 8)
        h.loft(M["rubber"], [[(s * (0.078 + dx), 1.668 + math.sin(a) * r * 1.22, -0.012 + math.cos(a) * r) for a in [2 * math.pi * q / 24 for q in range(24)]]
                             for dx, r in ((0.0, 0.026), (0.004, 0.032), (0.020, 0.032), (0.027, 0.026), (0.029, 0.015))])                  # headset
    h.box(M["rubber"], (0, 1.768, 0.123), (0.040, 0.044, 0.014), (-24, 0, 0), bevel=0.004)                                           # mount
    h.box(M["vest"], (0, 1.742, -0.140), (0.070, 0.042, 0.024), (10, 0, 0), bevel=0.007)                                            # battery
    # Goggles: frame, lens, strap
    def visor(o, hy, w, y0=1.688):
        pts = []
        for k in range(13):
            a = math.radians(-64 + 128 * k / 12)
            nose = 0.012 * math.exp(-(a * 5) ** 2)
            pts.append((a, y0 + hy, nose))
        top = [(math.sin(a) * (w + o), y0 + hy, -0.002 + math.cos(a) * (0.099 + o)) for a, _, _ in pts]
        bot = [(math.sin(a) * (w + o), y0 - hy + nz, -0.002 + math.cos(a) * (0.099 + o)) for a, _, nz in reversed(pts)]
        return top + bot
    h.loft(M["rubber"], [visor(-0.010, 0.026, 0.088), visor(0.010, 0.029, 0.088), visor(0.014, 0.026, 0.088)])
    h.loft(M["lens"], [visor(0.010, 0.0205, 0.084), visor(0.0165, 0.0205, 0.084)])
    h.loft(M["web"], [ell(1.677, 0.098, 0.106, -0.010, n=36), ell(1.702, 0.099, 0.108, -0.010, n=36)], cap=False)
    add(h.to_object("helmet"), "Head")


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


def main():
    K.reset()
    M = mats()
    torso(M)
    scarf(M)
    limbs(M)
    vest(M)
    head(M)
    for ob, bones in SKIN:
        skin(ob, bones)
    if "nobake" not in ARGS:
        # Bake with the parts apart: surfaces hidden in the bind pose (arm holes, under the belt)
        # come into view when the soldier moves and must not carry black occlusion.
        parts = [o for o, _ in SKIN]
        for i, o in enumerate(parts):
            o.location = (i * 3.0, 0, 0)
        K.unwrap(parts, 0.002)
        K.bake_set(parts, "Soldier", os.path.join(ROOT, "Assets", "Art", "Textures", "Characters"), RES)
        for o in parts:
            o.location = (0, 0, 0)
        bpy.context.view_layer.update()
    body = K.join([o for o, _ in SKIN], "SM_Soldier")
    print("TRIS", sum(len(p.vertices) - 2 for p in body.data.polygons))
    rig = armature()
    body.parent = rig
    body.modifiers.new("Armature", "ARMATURE").object = rig
    if "nobake" not in ARGS:
        K.export_fbx([rig, body], os.path.join(ROOT, "Assets", "Resources", "Characters", "SM_Soldier.fbx"), armature=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Soldier.blend"), compress=True)
    prev = os.environ.get("KIT_PREVIEW")
    if prev:
        for n, e, t, ln in (("front", (1.3, 1.5, 3.0), (0, 0.93, 0), 50), ("back", (-1.5, 1.6, -2.9), (0, 0.93, 0), 50),
                            ("bust", (0.45, 1.66, 0.95), (0, 1.50, 0), 50)):
            K.preview(f"{prev}/s_{n}.png", e, t, res=(800, 1000), lens=ln)


main()
