"""Finds a natural grip on a weapon by contact: prints a row for hands.GRIPS.

blender -b --disable-autoexec --python Art/Source/grip_solver.py -- AK_L [seed=0] [steps=500]

The hand is the capsule skeleton of hands.py. Joints only bend as far as a real hand and neighbours bend alike;
the thumb has one hinge axis, so it can not kink sideways. The cost pulls palm, fingers and thumb onto the surface of
the weapon and pushes them out of it. START holds what a person decides: where the hand goes and which way it points.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import fp_anims as P  # noqa: E402
import fp_hands_kit as A  # noqa: E402

START = {
    # C, F, T, r, fo as in hands.GRIPS. Left hand: handguard in the web of the thumb, thumb along the wood toward the muzzle.
    "AK_L": dict(side=-1, C=(0.006, 0.000, 0.195), F=(0.68, 0.18, 0.71), T=(-0.60, 0.42, 0.68), r=0.026, fo=0.012, elbow=(-0.29, -0.23, -0.10),
                 curls=((20, 58), (38, 60), (50, 56), (56, 46)), thumb=(0.75, 0.60, 0.28, 10, 12), gun="AK",
                 aim=(0.14, 0.08, 0.98), at=(-0.033, 0.000), wrist=20, top=0.034),
    "AK_R": dict(side=1, C=(0, -0.090, -0.086), F=(-0.25, -0.20, 0.94), T=(0, 0.95, 0.31), r=0.018, fo=0.016, elbow=(0.16, -0.22, -0.36),
                 curls=((25, 30), (55, 70), (60, 70), (62, 70)), thumb=(0.55, 0.25, 0.80, 20, 25), gun="AK",
                 aim=(-0.1, -0.15, 0.98), at=(-0.028, -0.066), trigger=(0.001, -0.050, -0.011)),
}
BODY = {"AK": ("SM_AK47", "AK47_")}
BEAMS = [((0.012, m[1] * 0.62, 0), tuple(m), 0.0155, 0.0122) for m in A.MCP] + [((0.022, 0.018, 0.007), (0.060, 0.026, 0.006), 0.0165, 0.0120),
         ((0.020, -0.018, 0.006), (0.062, -0.026, 0.005), 0.0155, 0.0115), ((-0.008, 0, 0), (0.020, 0, 0), 0.0225, 0.0225)]
H = P.heads()


def bones():
    """Points with radii per bone, on the straight arm."""
    out = {}
    t = np.linspace(0, 1, 5)[:, None]
    for i, n in enumerate(P.FINGERS):
        for k in range(3):
            a, b = (np.asarray(v) for v in H[f"{n}{k + 1}"])
            out[f"{n}{k + 1}"] = (a + (b - a) * t, A.RAD[i][k] + (A.RAD[i][k + 1] - A.RAD[i][k]) * t[:, 0])
    for k in range(3):
        a, b = (np.asarray(v) for v in H[f"Thumb{k + 1}"])
        out[f"Thumb{k + 1}"] = (a + (b - a) * t, A.TRAD[k] + (A.TRAD[k + 1] - A.TRAD[k]) * t[:, 0])
    pts, rad = [], []
    for a, b, ra, rb in BEAMS:
        a, b = np.asarray(a, float), np.asarray(b, float)
        pts.append(a + (b - a) * t)
        rad.append(ra + (rb - ra) * t[:, 0])
    out["Hand"] = (np.concatenate(pts), np.concatenate(rad))
    return out


class Field:
    """Signed distance to the weapon around the hand, on a grid."""

    def __init__(self, gun, c, half=0.15, h=0.0025):
        body, pre = BODY[gun]
        with bpy.data.libraries.load(os.path.join(HERE, "Weapons.blend")) as (src, dst):
            dst.objects = [n for n in src.objects if n == body or n.startswith(pre)]
        v, f = [], []
        for o in dst.objects:
            if o.type == "MESH":
                k = len(v)
                v += [Vector((-q.co.x, q.co.z, -q.co.y)) for q in o.data.vertices]
                f += [[k + i for i in q.vertices] for q in o.data.polygons]
        tree = BVHTree.FromPolygons(v, f)
        self.o, self.h = np.asarray(c) - half, h
        n = int(2 * half / h) + 1
        g, near = np.full((n, n, n), 0.05), np.zeros((n, n, n, 3))
        for i in range(n):
            for j in range(n):
                for k in range(n):
                    q = Vector(self.o + np.array((i, j, k)) * h)
                    co, _, _, d = tree.find_nearest(q, 0.05)
                    if co is not None:
                        g[i, j, k], near[i, j, k] = d, q - co
        # The model has inner faces, so normals do not tell inside from outside: fill from the empty corner instead.
        free, out = g > 0.9 * h, np.zeros((n, n, n), bool)
        out[g >= 0.05] = True
        while True:
            m = out.copy()
            for ax in range(3):
                for d in (1, -1):
                    m |= np.roll(out, d, ax)
            m &= free
            if (m == out).all():
                break
            out = m
        idx = np.stack(np.meshgrid(*[np.arange(n)] * 3, indexing="ij"), -1)
        to = np.clip(np.rint(idx + near / np.maximum(g, 1e-9)[..., None] * 1.9), 0, n - 1).astype(int)
        seen = out | (~free & out[to[..., 0], to[..., 1], to[..., 2]])
        g = np.where(seen, g, -g)
        self.g = g

    def __call__(self, p):
        q = np.clip((p - self.o) / self.h, 0, len(self.g) - 1.001)
        i = q.astype(int)
        f = q - i
        r = 0
        for a in (0, 1):
            for b in (0, 1):
                for c in (0, 1):
                    r = r + self.g[i[:, 0] + a, i[:, 1] + b, i[:, 2] + c] * np.abs(1 - a - f[:, 0]) * np.abs(1 - b - f[:, 1]) * np.abs(1 - c - f[:, 2])
        return r


def decode(x, s):
    """Parameters -> grip dict. 0:3 shift, 3:6 turn, 6:14 curls, 14:16 thumb direction, 16 hinge, 17:19 thumb bends."""
    F, T = A.unit(s["F"]), np.asarray(s["T"], float)
    T = A.unit(T - F * (F @ T))
    N = np.cross(F, T) * s["side"]
    for ax, an in zip((F, T, N), x[3:6]):
        F, T = A.rot(ax, math.radians(an), F), A.rot(ax, math.radians(an), T)
    curls = [(x[6 + 2 * i], x[7 + 2 * i], 0.62 * x[7 + 2 * i]) for i in range(4)]
    d1 = A.unit(np.array(s["thumb"][:3]) + np.array((0, x[14], x[15])))
    ref = A.unit(np.array((0.3, -0.55, 0.78)))               # the pad side: bending goes toward palm and fingers
    ax = A.unit(np.cross(d1, ref))
    ax = A.rot(d1, math.radians(x[16]), ax)
    d2 = A.rot(ax, math.radians(x[17]), d1)
    d3 = A.rot(ax, math.radians(x[17] + x[18]), d1)
    C = np.asarray(s["C"], float) + x[:3]
    return dict(side=s["side"], C=tuple(C), r=s["r"], F=tuple(F), T=tuple(T), fo=s["fo"], curls=curls, thumb=(tuple(d1), tuple(d2), tuple(d3)), elbow=s["elbow"])


B = bones()


def over(v, lo, hi):
    return max(lo - v, 0, v - hi)


def cost(x, s, field, tell=False):
    g = decode(x, s)
    pose = P.Pose.grip(g)
    J = P.joints(pose)
    gap, pos = {}, {}
    for n, (p, r) in B.items():
        q = p @ J[n][:3, :3].T + J[n][:3, 3]
        pos[n] = q
        gap[n] = field(q) - r
    c = {}
    deep = np.concatenate([np.maximum(-v - 0.0012, 0) for v in gap.values()])
    c["inside"] = 6e6 * (deep ** 2).sum()
    touch = lambda v: (max(v, -0.0005) * 1000) ** 2           # noqa: E731  mm
    palm = gap["Hand"].reshape(-1, 5)
    c["palm"] = 0.8 * sum(touch(palm[k].min()) for k in ((0, 1, 2, 4) if s["side"] < 0 else (1, 2, 3, 4)))
    trig = "trigger" in s
    for i, n in enumerate(P.FINGERS):
        if trig and i == 0:
            tip = pos["Index3"][3]
            c["trigger"] = 0.25 * (((tip - np.array(s["trigger"])) * 1000) ** 2).sum()
            continue
        c[n] = 0.25 * touch(gap[n + "1"].min()) + 0.8 * touch(gap[n + "2"].min()) + 1.6 * touch(gap[n + "3"][2:].min())
    k = np.array(g["curls"])
    c["limits"] = sum(over(a, 0, 78) ** 2 + over(b, 8, 100) ** 2 for a, b, _ in k) * 0.5
    f = k[1:] if trig else k
    c["alike"] = 0.02 * (np.diff(f[:, :2], axis=0) ** 2).sum() + 0.02 * (np.minimum(np.diff(f[:, 0]), 0) ** 2).sum()
    c["even"] = 0.004 * ((f[:, 1] - f[:, 0] - 8) ** 2).sum()    # knuckle and middle joint share the bend
    for n in ("1", "2", "3"):
        c["thumb" + n] = (0.3, 0.8, 1.4)[int(n) - 1] * touch(gap["Thumb" + n][2:].min())
    c["bend"] = 0.03 * ((x[17] - 16) ** 2 + (x[18] - 18) ** 2) + 2.0 * (over(x[17], 0, 40) ** 2 + over(x[18], 0, 45) ** 2) + 0.004 * x[16] ** 2
    d = A.unit(pos["Thumb3"][-1] - pos["Thumb2"][0])
    c["aim"] = 250 * (1 - d @ A.unit(s["aim"]))
    c["at"] = 0.03 * (((pos["Thumb3"][3][:2] - np.array(s["at"])) * 1000) ** 2).sum()
    c["base"] = 80 * ((np.array(g["thumb"][0]) - A.unit(s["thumb"][:3])) ** 2).sum()
    e = np.linalg.inv(pose.place())[:3, :3] @ A.unit(pose.elbow)
    c["wrist"] = 0.05 * (over(math.degrees(math.atan2(e[2], -e[0])), -45, 30) ** 2 + over(math.degrees(math.atan2(e[1], -e[0])), -25, 15) ** 2)
    if "wrist" in s:                                         # forearm in line with the hand: no visible break at the cuff
        c["wrist"] += 0.8 * max(math.degrees(math.acos(min(1.0, -e[0]))) - s["wrist"], 0) ** 2
    if "top" in s:                                           # fingertips stay on the wood, below the gas tube
        c["top"] = 0.6 * sum(max((pos[n + "3"][-1][1] - s["top"]) * 1000, 0) ** 2 for n in P.FINGERS)
    c["stay"] = 0.02 * ((x[3:6]) ** 2).sum() + 0.010 * ((x[:3] * 1000) ** 2).sum()
    own = pos["Thumb3"][:, None] - np.concatenate([pos[n + j] for n in P.FINGERS for j in "23"])[None]
    c["own"] = 4e5 * max(0.0175 - np.linalg.norm(own, axis=2).min(), 0) ** 2
    if tell:
        print({a: round(float(b), 1) for a, b in c.items()})
        print("wrist bend", round(math.degrees(math.acos(min(1.0, -e[0])))))
        print("gap mm", {n: round(float(v.min() * 1000), 1) for n, v in gap.items()})
    return float(sum(c.values()))


def solve(s, field, seed, steps):
    """Small CMA-ES."""
    rng = np.random.default_rng(seed)
    x = np.zeros(19)
    x[6:14] = np.array(s["curls"], float).ravel()
    x[17:19] = s["thumb"][3:]
    sc = np.array([0.006] * 3 + [8] * 3 + [12] * 8 + [0.15, 0.15, 12, 9, 9])
    n, lam = 19, 22
    mu = lam // 2
    w = np.log(mu + 0.5) - np.log(np.arange(1, mu + 1))
    w /= w.sum()
    me = 1 / (w ** 2).sum()
    cs, ds = (me + 2) / (n + me + 5), 1 + (me + 2) / (n + me + 5) + 2 * max(0, math.sqrt((me - 1) / (n + 1)) - 1)
    cc, c1 = (4 + me / n) / (n + 4 + 2 * me / n), 2 / ((n + 1.3) ** 2 + me)
    cm = min(1 - c1, 2 * (me - 2 + 1 / me) / ((n + 2) ** 2 + me))
    C, ps, pc, sg, m = np.eye(n), np.zeros(n), np.zeros(n), 0.4, np.zeros(n)
    best = (1e18, None)
    for it in range(steps):
        D, E = np.linalg.eigh(C)
        D = np.sqrt(np.maximum(D, 1e-12))
        Y = (rng.standard_normal((lam, n)) * D) @ E.T
        v = np.array([cost(x + (m + sg * y) * sc, s, field) for y in Y])
        o = np.argsort(v)
        if v[o[0]] < best[0]:
            best = (v[o[0]], x + (m + sg * Y[o[0]]) * sc)
        y = w @ Y[o[:mu]]
        m = m + sg * y
        ps = (1 - cs) * ps + math.sqrt(cs * (2 - cs) * me) * (E @ ((E.T @ y) / D))
        pc = (1 - cc) * pc + math.sqrt(cc * (2 - cc) * me) * y
        C = (1 - c1 - cm) * C + c1 * np.outer(pc, pc) + cm * (Y[o[:mu]].T * w) @ Y[o[:mu]]
        sg *= math.exp((cs / ds) * (np.linalg.norm(ps) / math.sqrt(n) - 1))
    return best


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    opt = dict(a.split("=", 1) for a in args if "=" in a)
    for tag in [a for a in args if a in START]:
        s = START[tag]
        field = Field(s["gun"], s["C"])
        runs = [solve(s, field, k, int(opt.get("steps", 350))) for k in range(int(opt.get("seed", 0)), int(opt.get("seed", 0)) + int(opt.get("runs", 2)))]
        v, x = min(runs, key=lambda q: q[0])
        print(tag, "cost", [round(q[0], 1) for q in runs])
        cost(x, s, field, True)
        g = decode(x, s)
        n = lambda t, k=3: "(" + ", ".join(f"{a:.{k}g}" if abs(a) >= 1 else f"{a:.{k}f}" for a in t) + ")"     # noqa: E731
        print(f'    "{tag}": dict(side={g["side"]}, C={n(g["C"], 4)}, r={g["r"]}, F={n(g["F"])}, T={n(g["T"])}, fo={g["fo"]},\n'
              f'                 curls=({", ".join("(%d, %d, %d)" % tuple(round(a) for a in c) for c in g["curls"])}),\n'
              f'                 thumb=({", ".join(n(t) for t in g["thumb"])}), elbow={g["elbow"]}),')


if __name__ == "__main__":
    main()
