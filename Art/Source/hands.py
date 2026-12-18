"""Gloved hand builder shared by the first-person arms and the soldier.

A hand is described by the axis it grips: C = point on the gripped object, F = direction of the
palm toward the fingers, T = thumb side, r = radius of the object. GRIPS are in weapon space.
HumanCharacter.cs has its own wrist frames for the soldier; only its DG_* and AK_R are close to these.
"""
import math

from mathutils import Vector

import kitlib as K

# name: side, C, r, F, T, fo (palm offset along F), finger curls, thumb directions (F, T, N), elbow
GRIPS = {
    # Both AK grips come from grip_solver.py. Right: finger on the trigger, thumb around the grip.
    # Left: handguard in the web of the thumb, thumb along the wood toward the muzzle.
    "AK_R": dict(side=1, C=(-0.0015, -0.0901, -0.0898), r=0.018, F=(0.103, 0.065, 0.993), T=(-0.130, 0.990, -0.051), fo=0.016,
                 curls=((0, 45, 28), (54, 80, 50), (62, 74, 46), (58, 61, 38)),
                 thumb=((0.649, 0.351, 0.675), (0.864, -0.070, 0.499), (0.881, -0.386, 0.274)), elbow=(0.16, -0.22, -0.36)),
    "AK_L": dict(side=-1, C=(0.0102, -0.0027, 0.1911), r=0.026, F=(0.809, -0.050, 0.586), T=(-0.581, 0.083, 0.810), fo=0.012,
                 curls=((23, 60, 37), (50, 61, 38), (65, 51, 31), (72, 37, 23)), gauntlet=0.055,
                 thumb=((0.712, 0.654, 0.256), (0.710, 0.657, 0.251), (0.710, 0.658, 0.250)), elbow=(-0.25, -0.3, -0.06)),
    "DG_R": dict(side=1, C=(0, -0.080, -0.072), r=0.018, F=(-0.28, -0.065, 0.956), T=(0, 0.997, 0.068), fo=0.022,
                 curls=((14, 48, 30), (56, 88, 45), (60, 88, 45), (64, 86, 45)),
                 thumb=((0.45, 0.50, 0.72), (0.88, 0.15, 0.40), (0.98, 0.0, 0.10)), elbow=(0.12, -0.240, -0.336)),
    "DG_L": dict(side=-1, C=(0.004, -0.0857, -0.0466), r=0.036, F=(0.36, -0.121, 0.925), T=(0, 0.988, 0.1305), fo=0.020,
                 curls=((56, 74, 35), (58, 74, 35), (60, 74, 35), (62, 74, 35)),
                 thumb=((0.60, 0.60, 0.45), (0.94, 0.20, 0.20), (0.99, 0.05, 0.05)), elbow=(-0.18, -0.233, -0.297)),
    # Reverse grip: index finger through the ring (ring axis = knife X), blade leaves at
    # the little finger. Long sleeve: its end must stay off screen during slashes
    "KN_R": dict(side=1, C=(0, 0, 0.0079), r=0.0155, F=(0, -1, 0), T=(0, 0, -1), fo=-0.007,
                 curls=((80, 42, 30), (37, 82, 60), (44, 91, 48), (36, 77, 31)),
                 thumb=((0.92, 0.06, 0.39), (0.18, -0.93, 0.33), (-0.28, -0.95, 0.14)), elbow=(-0.116, 0.573, -0.12)),
    # Free hand next to the knife, palm down. Placed for the game view: origin = Karambit_Rig, not the knife
    "KN_L": dict(side=-1, C=(-0.40, 0.02, 0.10), r=0.016, F=(0.50, 0.16, 0.85), T=(0.80, -0.18, -0.45), fo=0.0,
                 curls=((14, 22, 14), (20, 26, 16), (26, 30, 18), (30, 34, 20)),
                 thumb=((0.68, 0.62, 0.30), (0.88, 0.32, 0.32), (0.94, 0.08, 0.32)), elbow=(-0.58, -0.16, -0.17)),
}

PALM = 0.090


def frame(g):
    F = Vector(g["F"]).normalized()
    T = Vector(g["T"])
    T = (T - F * F.dot(T)).normalized()
    N = F.cross(T) if g["side"] > 0 else T.cross(F)
    return F, T, N


def wrist(g):
    F, T, N = frame(g)
    return Vector(g["C"]) - N * (g["r"] + 0.0135) + F * (g["fo"] - PALM)


def hand_parts(g, name, M, voxel=0.0021, faces=5200, forearm=True, W=None, axes=None, scale=1.0):
    """Returns Blender objects for glove, armor plates, cuff and (optionally) the sleeve."""
    F, T, N = axes or frame(g)
    W = Vector(W) if W is not None else wrist(g)
    s = scale

    def P(f, t, n):
        return W + (F * f + T * t + N * n) * s
    caps = []

    def cap(a, b, ra, rb):
        caps.append((a, b, ra * s, rb * s))
    # Palm: four metacarpal beams, thenar and hypothenar pads
    mcp = [(0.089, 0.0285, -0.001), (0.0925, 0.0095, -0.003), (0.089, -0.0100, -0.002), (0.081, -0.0280, 0.001)]
    for (f, t, n) in mcp:
        cap(P(0.012, t * 0.62, 0), P(f, t, n), 0.0155, 0.0122)
    cap(P(0.022, 0.018, 0.007), P(0.060, 0.026, 0.006), 0.0165, 0.0120)
    cap(P(0.020, -0.018, 0.006), P(0.062, -0.026, 0.005), 0.0155, 0.0115)
    cap(P(-0.008, 0, 0), P(0.020, 0, 0), 0.0225, 0.0225)
    cap(P(-0.008, 0.009, 0), P(0.020, 0.013, 0), 0.0200, 0.0190)
    cap(P(-0.008, -0.009, 0), P(0.020, -0.013, 0), 0.0200, 0.0190)
    lens = ((0.043, 0.027, 0.021), (0.047, 0.030, 0.022), (0.043, 0.028, 0.021), (0.034, 0.022, 0.019))
    rad = ((0.0112, 0.0098, 0.0090, 0.0078), (0.0115, 0.0100, 0.0092, 0.0080), (0.0110, 0.0096, 0.0088, 0.0077),
           (0.0098, 0.0085, 0.0078, 0.0069))
    knuckles = []
    for i in range(4):
        p = P(*mcp[i])
        a = 0.0
        fan = (1.5 - i) * 0.035
        for k in range(3):
            a += math.radians(g["curls"][i][k])
            d = ((F + T * fan).normalized() * math.cos(a) + N * math.sin(a)).normalized()
            q = p + d * lens[i][k] * s
            cap(p, q, rad[i][k], rad[i][k + 1])
            if k == 0:
                knuckles.append((p, q, d, i))
            p = q
    p = P(0.024, 0.026, 0.008)
    for (f, t, n), l, ra, rb in zip(g["thumb"], (0.040, 0.033, 0.026), (0.0150, 0.0118, 0.0106), (0.0118, 0.0106, 0.0086)):
        d = (F * f + T * t + N * n).normalized()
        q = p + d * l * s
        cap(p, q, ra, rb)
        p = q
    gauntlet = g.get("gauntlet", 0.0)       # glove length behind the wrist before the sleeve starts
    if forearm and gauntlet:
        cap(W, W + (Vector(g["elbow"]) - W).normalized() * (gauntlet + 0.035), 0.0235, 0.0290)
    glove = K.blob(name + "_glove", caps, M["glove"], voxel * s, 4, faces=faces)
    obs = [glove]

    # Molded knuckle guard and finger plates on the back of the hand
    pl = K.Part()
    for p0, q0, d, i in knuckles:
        out = (-N * math.cos(math.radians(g["curls"][i][0])) + F * math.sin(math.radians(g["curls"][i][0]))).normalized()
        c = p0 + (p0 * 0 - N * 0.75 + F * 0.35).normalized() * 0.0118 * s
        pl.tube(M["armor"], [c - F * 0.011 * s - N * -0.003 * s, c - F * 0.005 * s, c + F * 0.004 * s, c + F * 0.010 * s + N * 0.004 * s],
                [0.0035 * s, 0.0072 * s, 0.0072 * s, 0.0035 * s], 12)
        m = p0.lerp(q0, 0.55) + out * (rad[i][1] * 0.80) * s
        pl.tube(M["armor"], [m - d * 0.012 * s, m - d * 0.009 * s, m + d * 0.009 * s, m + d * 0.012 * s],
                [0.0020 * s, 0.0046 * s, 0.0046 * s, 0.0020 * s], 10)
    # Wrist strap
    ring = []
    for k in range(24):
        a = 2 * math.pi * k / 24
        ring.append((math.cos(a), math.sin(a)))

    def band(f, w, t, n):
        return [tuple(W + (F * f + T * c * t + N * q * n) * s) for c, q in ring]
    pl.loft(M["strap"], [band(-0.013, 0, 0.0300, 0.0235), band(-0.0115, 0, 0.0335, 0.0270), band(0.0045, 0, 0.0335, 0.0270),
                         band(0.006, 0, 0.0300, 0.0235)], cap=False)
    obs.append(pl.to_object(name + "_plates"))

    if forearm:
        E = Vector(g["elbow"])
        d = (E - W).normalized()
        a = W + d * (0.030 + gauntlet)
        L = (E - a).length
        sl = [(a, a + d * L * 0.5, 0.0345, 0.0410), (a + d * L * 0.5, E, 0.0410, 0.0480)]
        sleeve = K.blob(name + "_sleeve", sl, M["cloth"], 0.0035, 2, displace=[(0.045, 0.011), (0.016, 0.0035)], faces=3200)
        cuff = K.Part()
        u = d.cross(Vector((0, 1, 0))).normalized()
        v = d.cross(u)
        pts = [tuple(a - d * 0.030 + (u * c + v * q) * 0.0335) for c, q in ring]
        rings = []
        for o, r in ((0.0, 0.031), (0.002, 0.0365), (0.020, 0.0375), (0.024, 0.034)):
            rings.append([tuple(a - d * 0.030 + d * o + (u * c + v * q) * r) for c, q in ring])
        cuff.loft(M["cloth"], rings, cap=False)
        obs += [sleeve, cuff.to_object(name + "_cuff")]
    return obs


def glove_materials():
    return {
        "glove": K.material("H_Glove", (0.050, 0.047, 0.041), 0.74, 0, (0.032, 0.030, 0.027), 90, bump=0.35, bump_scale=700),
        "armor": K.material("H_Armor", (0.020, 0.020, 0.021), 0.45, 0, (0.028, 0.028, 0.03), 200,
                            wear=(0.16, 0.16, 0.16), wear_amount=0.7),
        "strap": K.material("H_Strap", (0.030, 0.030, 0.028), 0.85, 0, (0.02, 0.02, 0.019), 120, bump=0.4, bump_scale=600),
        "cloth": K.material("H_Cloth", (0.115, 0.115, 0.080), 0.90, 0, (0.070, 0.074, 0.052), 26, bump=0.5, bump_scale=420),
    }
