"""Weapon models: SM_AK47 (+ MagGroup, BoltGroup), SM_Deagle (+ SlideGroup, MagGroup, Hammer), SM_Karambit.

blender -b --python Art/Source/weapons_kit.py -- [preview] [res=2048]
Original geometry without brand marks. Positions match the sockets the game code animates:
origin = receiver centre, +Z = muzzle. MagGroup, BoltGroup and SlideGroup pivot at the origin.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kitlib as K  # noqa: E402

ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
MODELS = os.path.join(ROOT, "Assets", "Resources", "Weapons")
TEX = os.path.join(ROOT, "Assets", "Art", "Textures", "Weapons")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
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
    M["polymer"] = K.material("W_Polymer", (0.022, 0.022, 0.024), 0.62, 0, (0.03, 0.03, 0.032), 300, bump=0.35,
                              bump_scale=900)
    M["dark"] = K.material("W_Dark", (0.006, 0.006, 0.007), 0.8)
    M["chrome"] = K.material("W_Chrome", (0.60, 0.60, 0.61), 0.27, 1.0, (0.54, 0.54, 0.555), 200,
                             wear=(0.8, 0.8, 0.8), wear_amount=0.6)
    M["blade"] = K.material("W_Blade", (0.26, 0.27, 0.29), 0.33, 1.0, (0.21, 0.215, 0.23), 160,
                            wear=(0.72, 0.73, 0.75), wear_amount=1.0)
    M["gold"] = K.material("W_Gold", (0.75, 0.46, 0.13), 0.28, 1.0, (0.6, 0.33, 0.08), 70)
    return M


def ak47(M):
    R = K.ring
    b = K.Part()
    # Receiver, trunnion, rivets
    b.side(M["blued"], [(-0.135, 0.022), (-0.135, -0.028), (-0.115, -0.040), (0.118, -0.040), (0.128, -0.030),
                        (0.128, 0.022)], 0.0185, bevel=0.0025)
    for z in (-0.115, -0.095, 0.095, 0.112):
        for s in (-1, 1):
            b.cyl(M["blued"], (s * 0.018, -0.008, z), (s * 0.0205, -0.008, z), 0.0042, 0.003, 10)
    for s in (-1, 1):                                     # magazine well dimple
        b.box(M["blued"], (s * 0.0185, -0.022, 0.045), (0.004, 0.018, 0.05), bevel=0.0018)
    # Ribbed dust cover
    prof = [(-0.132, 0.0), (-0.122, 1.0), (0.085, 1.0), (0.092, 0.96)]
    rings = []
    for z, k in prof:
        hh = 0.023 * max(0.35, k)
        rings.append([(math.cos(a) * 0.0175, 0.020 + math.sin(a) * hh, z)
                      for a in [math.pi * i / 14 for i in range(15)]])
    b.loft(M["blued"], rings)
    for z in (-0.095, -0.062, -0.029, 0.004, 0.060):
        arc = [(math.cos(a) * 0.0175, 0.020 + math.sin(a) * 0.0232, z) for a in [math.pi * i / 14 for i in range(1, 14)]]
        b.tube(M["blued"], arc, 0.0022, 8)
    b.box(M["dark"], (0.0150, 0.0245, 0.030), (0.008, 0.016, 0.080), bevel=0.002)       # ejection port
    # Rear sight
    b.box(M["blued"], (0, 0.028, 0.115), (0.030, 0.034, 0.046), bevel=0.003)
    b.box(M["blued"], (0, 0.049, 0.112), (0.015, 0.005, 0.062), (4, 0, 0), bevel=0.001)
    for s in (-1, 1):
        b.box(M["blued"], (s * 0.0055, 0.0565, 0.084), (0.005, 0.010, 0.005), bevel=0.0008)
    # Handguards (wood) and gas tube
    b.loft(M["wood"], [R((0, 0.000, z), w, h, p=3.0) for z, w, h in
                       ((0.138, 0.0205, 0.023), (0.143, 0.0225, 0.025), (0.19, 0.0245, 0.027), (0.24, 0.0245, 0.0265),
                        (0.30, 0.0215, 0.0235), (0.315, 0.0205, 0.0225))])
    b.box(M["blued"], (0, 0.001, 0.322), (0.043, 0.047, 0.014), bevel=0.004)
    b.loft(M["wood"], [R((0, 0.0445, z), w, h, p=2.2) for z, w, h in
                       ((0.142, 0.014, 0.0125), (0.15, 0.0165, 0.0145), (0.21, 0.0175, 0.0155), (0.285, 0.016, 0.014),
                        (0.292, 0.014, 0.012))])
    for s in (-1, 1):
        for i in range(3):
            b.box(M["dark"], (s * 0.0172, 0.0445, 0.185 + i * 0.026), (0.002, 0.005, 0.016), bevel=0.0008)
    b.cyl(M["blued"], (0, 0.0445, 0.285), (0, 0.0445, 0.405), 0.0095, seg=20)
    b.cyl(M["blued"], (0, 0.0445, 0.30), (0, 0.0445, 0.312), 0.0118, seg=20, chamfer=0.001)
    # Barrel, gas block, front sight, brake
    b.cyl(M["blued"], (0, 0.014, 0.12), (0, 0.014, 0.655), 0.0085, 0.0078, 24)
    b.side(M["blued"], [(0.385, 0.004), (0.43, 0.004), (0.43, 0.026), (0.412, 0.055), (0.385, 0.056)], 0.0105, bevel=0.003)
    b.cyl(M["blued"], (0, 0.014, 0.382), (0, 0.014, 0.434), 0.0135, seg=20, chamfer=0.0015)
    b.side(M["blued"], [(0.560, 0.003), (0.604, 0.003), (0.604, 0.024), (0.592, 0.058), (0.574, 0.058), (0.560, 0.024)],
           0.0085, bevel=0.0025)
    b.cyl(M["blued"], (0, 0.014, 0.556), (0, 0.014, 0.608), 0.0135, seg=20, chamfer=0.0015)
    b.tube(M["blued"], [(math.sin(a) * 0.0125, 0.0715 + math.cos(a) * 0.0135, 0.583)
                        for a in [math.radians(x) for x in range(35, 326, 18)]], 0.0026, 8)
    b.cyl(M["blued"], (0, 0.055, 0.583), (0, 0.0755, 0.583), 0.0016, 0.0013, 8)
    b.tube(M["blued"], [(0, 0.014, 0.612), (0, 0.014, 0.614), (0, 0.014, 0.640), (0, 0.0125, 0.664)],
           [0.0105, 0.0122, 0.0122, 0.0112], 22)
    b.cyl(M["dark"], (0, 0.0140, 0.6545), (0, 0.0125, 0.6652), 0.0062, seg=16)
    b.cyl(M["steel"], (0, -0.0035, 0.33), (0, -0.0035, 0.628), 0.0026, seg=10)        # cleaning rod
    # Stock: steel tang, wood body, butt plate
    st = [(-0.128, -0.006, 0.0155, 0.0205), (-0.150, -0.010, 0.0165, 0.0215), (-0.19, -0.020, 0.0185, 0.0265),
          (-0.25, -0.035, 0.0198, 0.038), (-0.31, -0.050, 0.0205, 0.0505), (-0.352, -0.0595, 0.0205, 0.0585)]
    b.loft(M["wood"], [R((0, y, z), w, h, tilt=-8, p=2.8) for z, y, w, h in st])
    b.loft(M["blued"], [R((0, y, z), w, h, tilt=-8, p=2.8) for z, y, w, h in
                        ((-0.352, -0.0595, 0.0208, 0.0590), (-0.359, -0.0605, 0.0208, 0.0590), (-0.362, -0.061, 0.019, 0.057))])
    b.cyl(M["blued"], (-0.0195, -0.012, -0.20), (-0.0235, -0.012, -0.20), 0.008, seg=14)
    # Pistol grip (black polymer), trigger group
    b.loft(M["polymer"], [R((0, y, z), w, h, tilt=-18, p=2.5, plane="yup") for y, z, w, h in
                          ((-0.036, -0.070, 0.0135, 0.0205), (-0.052, -0.076, 0.0150, 0.0190), (-0.075, -0.0845, 0.0160, 0.0198),
                           (-0.100, -0.0935, 0.0160, 0.0208), (-0.122, -0.101, 0.0165, 0.0222), (-0.130, -0.104, 0.0155, 0.0205))])
    b.tube(M["blued"], [(0, -0.040, -0.052), (0, -0.056, -0.050), (0, -0.0685, -0.040), (0, -0.0715, -0.020),
                        (0, -0.0685, 0.000), (0, -0.056, 0.0075), (0, -0.040, 0.0085)], 0.0026, 10)
    b.tube(M["steel"], [(0, -0.037, -0.026), (0, -0.048, -0.0235), (0, -0.0575, -0.025), (0, -0.063, -0.0205)],
           [0.0035, 0.0033, 0.0028, 0.002], 10)
    b.box(M["blued"], (0, -0.050, 0.0165), (0.012, 0.022, 0.006), (14, 0, 0), bevel=0.0015)
    # Selector lever (right side)
    b.side(M["blued"], [(-0.080, 0.014), (-0.072, 0.019), (0.020, 0.0075), (0.030, 0.0005), (0.020, -0.001), (-0.078, 0.006)],
           0.0012, x=0.0207, bevel=0.0006, seg=1)
    b.cyl(M["blued"], (0.0185, 0.012, -0.076), (0.0232, 0.012, -0.076), 0.0068, 0.006, 14)
    body = b.to_object("SM_AK47")

    # Curved magazine
    g = K.Part()
    ring_list, n = [], 13
    for i in range(n):
        t = i / (n - 1)
        a = math.radians(-4 - 34 * t)
        rr = 0.36
        c = Vector((0, -0.030 - rr * (math.sin(math.radians(38 * t))) * 0.86, 0.045 + rr * (1 - math.cos(math.radians(38 * t))) * 0.92))
        ring_list.append(R(c, 0.0125, 0.0335 - 0.002 * t, tilt=-math.degrees(a), p=5, n=24, plane="yup"))
    g.loft(M["bakelite"], ring_list)
    for off in (-0.014, 0.010):                            # stiffening ribs on both faces
        for s in (-1, 1):
            path = []
            for i in range(2, n - 1):
                t = i / (n - 1)
                a = math.radians(4 + 34 * t)
                c = (-0.030 - 0.36 * math.sin(math.radians(38 * t)) * 0.86, 0.045 + 0.36 * (1 - math.cos(math.radians(38 * t))) * 0.92)
                path.append((s * 0.0122, c[0] + math.sin(a) * off, c[1] + math.cos(a) * off))
            g.tube(M["bakelite"], path, 0.0024, 8)
    end = ring_list[-1]
    ce = sum((Vector(p) for p in end), Vector()) / len(end)
    g.box(M["blued"], ce, (0.029, 0.007, 0.072), (-38, 0, 0), bevel=0.002)
    mag = g.to_object("MagGroup")

    c = K.Part()
    c.cyl(M["steel"], (0.0062, 0.0255, -0.012), (0.0062, 0.0255, 0.068), 0.0112, seg=20, chamfer=0.001)
    c.box(M["steel"], (0.0215, 0.0235, 0.060), (0.016, 0.009, 0.013), bevel=0.002)
    c.tube(M["steel"], [(0.026, 0.0235, 0.060), (0.034, 0.0245, 0.059), (0.0425, 0.026, 0.0565)], [0.0048, 0.0042, 0.0052], 12)
    bolt = c.to_object("BoltGroup")
    return body, [mag, bolt]


def deagle(M):
    R = K.ring
    s = K.Part()
    # Slide with the triangular barrel shroud: cross-section (x, y) lofted along z
    half = [(0.0155, 0.000), (0.0175, 0.004), (0.0175, 0.030), (0.0155, 0.036), (0.0085, 0.054), (0.0060, 0.057)]
    sec = half + [(-x, y) for x, y in reversed(half)]

    def slab(z, k=1.0):
        return [(x * k, 0.026 + (y - 0.026) * k, z) for x, y in sec]
    s.loft(M["chrome"], [slab(-0.083, 0.93), slab(-0.0805), slab(0.170), slab(0.1735, 0.95)])
    for i in range(9):                                      # rear serrations
        for sd in (-1, 1):
            s.box(M["dark"], (sd * 0.0173, 0.017, -0.073 + i * 0.0052), (0.0016, 0.024, 0.0020), (0, 0, 0))
    s.box(M["dark"], (0.0105, 0.041, 0.040), (0.013, 0.014, 0.050), (0, 0, 21), bevel=0.002)      # ejection port
    for i in range(12):                                     # ribbed top rail
        s.box(M["chrome"], (0, 0.0585, -0.030 + i * 0.0150), (0.0115, 0.0045, 0.0090), bevel=0.0010)
    s.side(M["polymer"], [(0.150, 0.060), (0.166, 0.060), (0.166, 0.072), (0.162, 0.072)], 0.0018, bevel=0.0004, seg=1)
    for sd in (-1, 1):
        s.box(M["polymer"], (sd * 0.0075, 0.0635, -0.066), (0.0085, 0.011, 0.010), bevel=0.001)
    s.cyl(M["chrome"], (0, 0.026, 0.168), (0, 0.026, 0.1765), 0.0115, seg=24, chamfer=0.0012)
    s.cyl(M["dark"], (0, 0.026, 0.160), (0, 0.026, 0.1769), 0.0066, seg=20)
    slide = s.to_object("SlideGroup")

    b = K.Part()
    b.side(M["chrome"], [(-0.082, -0.001), (-0.088, -0.010), (-0.074, -0.024), (-0.020, -0.032), (0.028, -0.030),
                         (0.040, -0.024), (0.168, -0.024), (0.172, -0.018), (0.172, -0.001)], 0.0150, bevel=0.0022)
    b.box(M["chrome"], (0, -0.0245, 0.110), (0.020, 0.008, 0.090), bevel=0.002)
    # Trigger guard with squared front, trigger
    b.tube(M["chrome"], [(0, -0.030, 0.032), (0, -0.046, 0.033), (0, -0.060, 0.0315), (0, -0.0660, 0.022), (0, -0.0665, 0.000),
                         (0, -0.0640, -0.018), (0, -0.054, -0.030)], 0.0037, 12)
    b.tube(M["blued"], [(0, -0.028, 0.002), (0, -0.040, 0.0035), (0, -0.050, 0.0010), (0, -0.0565, 0.0045)],
           [0.0045, 0.0042, 0.0036, 0.0025], 12)
    # Grip
    grip = ((-0.020, -0.051, 0.0150, 0.0300), (-0.034, -0.0555, 0.0165, 0.0275), (-0.060, -0.0635, 0.0178, 0.0272),
            (-0.095, -0.0735, 0.0180, 0.0278), (-0.128, -0.0825, 0.0182, 0.0290), (-0.150, -0.0885, 0.0178, 0.0295))
    b.loft(M["polymer"], [R((0, y, z), w, h, tilt=-14, p=2.9, plane="yup") for y, z, w, h in grip])
    for sd in (-1, 1):                                      # grip panel ribs and screw
        for i in range(8):
            y = -0.052 - i * 0.0105
            z = -0.0615 - i * 0.0030
            b.box(M["polymer"], (sd * 0.0178, y, z), (0.0030, 0.0036, 0.034), (-14, 0, 0), bevel=0.001)
        b.cyl(M["steel"], (sd * 0.0165, -0.140, -0.086), (sd * 0.0190, -0.140, -0.086), 0.0035, seg=12)
        b.box(M["blued"], (sd * 0.0165, -0.004, -0.060), (0.004, 0.009, 0.020), (6, 0, 0), bevel=0.0012)   # safety
    b.cyl(M["blued"], (-0.0150, -0.046, -0.032), (-0.0195, -0.046, -0.032), 0.0045, seg=14, chamfer=0.0006)
    body = b.to_object("SM_Deagle")

    g = K.Part()
    g.loft(M["blued"], [R((0, y, z), 0.0112, 0.0215, tilt=-14, p=4, plane="yup") for y, z in
                        ((-0.030, -0.0545), (-0.152, -0.0890))])
    g.loft(M["polymer"], [R((0, y, z), w, h, tilt=-14, p=3.2, plane="yup") for y, z, w, h in
                          ((-0.1515, -0.0888, 0.0180, 0.0300), (-0.1575, -0.0905, 0.0185, 0.0310), (-0.1620, -0.0917, 0.0170, 0.0295))])
    mag = g.to_object("MagGroup")

    piv = (0, 0.004, -0.083)
    h = K.Part()
    h.side(M["blued"], [(-0.079, -0.002), (-0.087, -0.002), (-0.0915, 0.016), (-0.1010, 0.024), (-0.0985, 0.030), (-0.0860, 0.027),
                        (-0.0800, 0.014)], 0.0038, bevel=0.0010)
    ham = h.to_object("Hammer", pivot=piv)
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


def main():
    K.reset()
    M = mats()
    out = {}
    for name, fn in (("AK47", ak47), ("Deagle", deagle), ("Karambit", karambit)):
        body, kids = fn(M)
        out[name] = (body, kids)
    prev = os.environ.get("KIT_PREVIEW")
    if "nobake" not in ARGS:
        for name, (body, kids) in out.items():
            for n2, (b2, k2) in out.items():
                for o in [b2] + k2:
                    o.hide_render = n2 != name
            K.unwrap([body] + kids)
            K.bake_set([body] + kids, name, TEX, RES)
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
            K.preview(f"{prev}/w_{name}.png", (t[0] + d * 0.85, t[1] + d * 0.3, t[2] - d * 0.45), t)
    for n2, (b2, k2) in out.items():
        for o in [b2] + k2:
            o.hide_render = False
    if "nobake" not in ARGS:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Weapons.blend"), compress=True)


main()
