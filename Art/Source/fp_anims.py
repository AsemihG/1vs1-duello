"""Finger bones and first-person clips (reload, draw, inspect) for the gloves -> SM_FP_*.fbx, FPAnims.blend.

blender -b Art/Source/FPArms.blend --disable-autoexec --python Art/Source/fp_anims.py -- [only=DG_Reload] [preview=<folder>] [noexport]

The rest pose of every armature is the grip itself, so an arm that plays nothing looks exactly like the static model.
Bone weights come from the bending formulas of fp_hands_kit.py. Clips are written in weapon space (Unity axes,
metres, before the game scales the rig) with time 0..1; the game stretches them over the reload or draw time.
The right arm also carries four sockets without weights: S_Rig (whole view model), S_Mag, S_Slide (slide or bolt)
and S_Hammer. The game applies their movement to the weapon.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import fp_hands_kit as A  # noqa: E402
import hands as H  # noqa: E402
import kitlib as K  # noqa: E402

ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OPT = dict(a.split("=", 1) for a in ARGS if "=" in a)
FPS = 60
FAN = 0.035
FINGERS = ("Index", "Middle", "Ring", "Pinky")
BONES = ["Hand", "Fore"] + [f"{n}{k}" for n in FINGERS + ("Thumb",) for k in (1, 2, 3)]
PARENT = {"Hand": "Root", "Fore": "Hand", **{f"{n}{k}": f"{n}{k - 1}" if k > 1 else "Hand" for n in FINGERS + ("Thumb",) for k in (1, 2, 3)}}
SOCKETS = ("S_Rig", "S_Mag", "S_Slide", "S_Hammer")
U2B = np.array(K.U2B)
B2U = np.linalg.inv(U2B)


# ------------------------------------------------------------------ small matrix helpers (4x4, column vectors)

def trans(v):
    m = np.eye(4)
    m[:3, 3] = v
    return m


def about(axis, ang, c=(0, 0, 0)):
    """Rotation by ang about an axis through c."""
    m = np.eye(4)
    m[:3, :3] = np.stack([A.rot(np.asarray(axis, float), ang, e) for e in np.eye(3)], 1)
    c = np.asarray(c, float)
    m[:3, 3] = c - m[:3, :3] @ c
    return m


def euler(x, y, z):
    """Unity's Quaternion.Euler in degrees."""
    x, y, z = (math.radians(a) for a in (x, y, z))
    return about((0, 1, 0), y) @ about((1, 0, 0), x) @ about((0, 0, 1), z)


def apply(m, p):
    return m[:3, :3] @ np.asarray(p, float) + m[:3, 3]


def ease(t):
    return t * t * t * (t * (6 * t - 15) + 10)


# ------------------------------------------------------------------ hand poses

class Pose:
    """Wrist W, palm axes (quaternion of F, T, FxT), finger curls, thumb directions, elbow."""

    def __init__(self, side, W, q, curls, thumb, elbow):
        self.side, self.W, self.q = side, np.asarray(W, float), q
        self.curls, self.thumb, self.elbow = np.asarray(curls, float), np.asarray(thumb, float), np.asarray(elbow, float)

    @staticmethod
    def grip(g):
        F, T, _ = H.frame(g)
        q = Matrix((F, T, F.cross(T))).transposed().to_quaternion()
        return Pose(g["side"], H.wrist(g), q, g["curls"], g["thumb"], g["elbow"])

    def place(self):
        """Arm space -> weapon space; mirrored for the left arm."""
        m = np.eye(4)
        m[:3, :3] = np.array(self.q.to_matrix())
        m[:3, 2] *= self.side
        m[:3, 3] = self.W
        return m

    def moved(self, m):
        """Carried along by a moving part."""
        r = Matrix(m[:3, :3].tolist()).to_quaternion()
        return Pose(self.side, apply(m, self.W), r @ self.q, self.curls, self.thumb, self.elbow + apply(m, self.W) - self.W)

    def change(self, **kw):
        p = Pose(self.side, self.W, self.q.copy(), self.curls, self.thumb, self.elbow)
        if "shift" in kw:
            p.W = p.W + np.asarray(kw["shift"], float)
            p.elbow = p.elbow + np.asarray(kw["shift"], float)
        if "turn" in kw:                                     # extra rotation about the palm centre, weapon axes
            c = p.W + np.array(p.q.to_matrix())[:, 0] * 0.07
            m = trans(c) @ euler(*kw["turn"]) @ trans(-c)
            e = p.elbow
            p = p.moved(m)
            p.elbow = e
        for k in ("curls", "thumb", "elbow"):
            if k in kw:
                setattr(p, k, np.asarray(kw[k], float))
        return p

    def mix(self, o, t):
        a, b = self.q, o.q.copy()
        if a.dot(b) < 0:
            b.negate()
        L = lambda x, y, s=t: x + (y - x) * s                 # noqa: E731
        return Pose(self.side, L(self.W, o.W), a.slerp(b, t), L(self.curls, o.curls), L(self.thumb, o.thumb), L(self.elbow, o.elbow))


def joints(pose):
    """Transform of every bone from the straight open arm to the pose, in weapon space (see fp_hands_kit.bend)."""
    P = pose.place()
    out = {"Hand": P}
    N = np.array((0, 0, 1.0))
    for i, n in enumerate(FINGERS):
        D, M = A.FDIR[i], A.MCP[i]
        side = np.cross(D, N)
        js = (0.0, A.LENS[i][0], A.LENS[i][0] + A.LENS[i][1])
        ax, an = A.between(D, A.unit((1, (1.5 - i) * FAN, 0)))
        m = P @ about(ax, an, M)
        for k in range(3):
            m = m @ about(side, math.radians(pose.curls[i][k]), M + D * js[k])
            out[f"{n}{k + 1}"] = m
    m, prev = P, []
    for k in range(3):
        d = A.unit(pose.thumb[k])
        for ax, an in reversed(prev):
            d = A.rot(ax, -an, d)
        prev.append(A.between(A.TDIR[k], d))
        m = m @ about(*prev[k], A.TJ[k])
        out[f"Thumb{k + 1}"] = m
    e = np.linalg.inv(P) @ np.append(pose.elbow, 1)
    out["Fore"] = P @ about(*A.between(np.array((-1.0, 0, 0)), A.unit(e[:3])))
    return out


def heads():
    """Joint positions on the straight arm, with the end of each bone."""
    h = {"Hand": ((0, 0, 0), (0.05, 0, 0)), "Fore": ((0, 0, 0), (-0.12, 0, 0))}
    for i, n in enumerate(FINGERS):
        p = A.MCP[i]
        for k in range(3):
            q = p + A.FDIR[i] * A.LENS[i][k]
            h[f"{n}{k + 1}"] = (p, q)
            p = q
    for k in range(3):
        h[f"Thumb{k + 1}"] = (A.TJ[k], A.TJ[k + 1])
    return h


def weights(p):
    """Vertices of the straight arm -> weight per bone; the steps are those of fp_hands_kit.bend."""
    wf, wt = A.belong(p)
    out = {}
    hand = np.zeros(len(p))
    for i, n in enumerate(FINGERS):
        u = (p - A.MCP[i]) @ A.FDIR[i]
        w = wf[i] * (1 - wt)
        a, b = A.LENS[i][0], A.LENS[i][0] + A.LENS[i][1]
        s = [A.step(-0.0115, 0.0115, u), A.step(a - 0.0105, a + 0.0105, u), A.step(b - 0.0105, b + 0.0105, u), 0 * u]
        hand += w * (1 - s[0])
        for k in range(3):
            out[f"{n}{k + 1}"] = w * np.maximum(s[k] - s[k + 1], 0)
    s = [A.step(-0.016, 0.022, (p - A.TJ[0]) @ A.TDIR[0])] + [A.step(-0.010, 0.010, (p - A.TJ[k]) @ A.TDIR[k]) for k in (1, 2)] + [0 * wt]
    hand += wt * (1 - s[0])
    for k in range(3):
        out[f"Thumb{k + 1}"] = wt * np.maximum(s[k] - s[k + 1], 0)
    f = A.step(0.004, -0.046, p[:, 0])
    out = {k: v * (1 - f) for k, v in out.items()}
    out["Hand"], out["Fore"] = hand * (1 - f), f
    top = np.sort(np.stack(list(out.values())), 0)[-4:].min(0)  # Unity keeps four bones per vertex
    out = {k: np.where((v >= top) & (v > 0.004), v, 0) for k, v in out.items()}
    total = sum(out.values())
    return {k: v / total for k, v in out.items()}


# ------------------------------------------------------------------ rigging

def regrip(tag, straight, u):
    """Bend the arm into the grip of hands.py again, so a changed grip needs no new bake."""
    g, pose = H.GRIPS[tag], Pose.grip(H.GRIPS[tag])
    P = pose.place()
    e = np.linalg.inv(P) @ np.append(pose.elbow, 1)
    p = A.bend(straight, g["curls"], FAN, g["thumb"], e[:3], max(0.0, g.get("gauntlet", 0.0) - 0.025), u)
    p = p @ P[:3, :3].T + P[:3, 3]
    me = bpy.data.objects["SM_FP_" + tag].data
    old = np.empty(len(p) * 3)
    me.vertices.foreach_get("co", old)
    new = p @ U2B[:3, :3].T
    print("REGRIP", tag, "moved up to %.2f mm" % (np.abs(new - old.reshape(-1, 3)).max() * 1000))
    me.vertices.foreach_set("co", new.ravel())
    me.update()


def rig(tag, W):
    mesh = bpy.data.objects["SM_FP_" + tag]
    J = joints(Pose.grip(H.GRIPS[tag]))
    arm = bpy.data.armatures.new("FP_" + tag)
    ob = bpy.data.objects.new("FP_" + tag, arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.edit_bones
    b = eb.new("Root")
    b.head, b.tail = (0, 0, 0), (0, 0, 0.05)
    for n, (h, t) in heads().items():
        b = eb.new(n)
        b.head, b.tail = K.u2b(apply(J[n], h)), K.u2b(apply(J[n], t))
    for n in BONES:
        eb[n].parent = eb[PARENT[n]]
    if tag.endswith("_R"):
        for n in SOCKETS:
            b = eb.new(n)
            b.head, b.tail = (0, 0, 0), (0, 0, 0.04)
            b.parent = eb["Root"]
    bpy.ops.object.mode_set(mode="OBJECT")
    mesh.vertex_groups.clear()
    for n, w in W.items():
        g = mesh.vertex_groups.new(name=n)
        for i in np.nonzero(w)[0]:
            g.add([int(i)], float(w[i]), "REPLACE")
    mesh.parent = ob
    mesh.modifiers.new("Armature", "ARMATURE").object = ob
    for b in ob.pose.bones:
        b.rotation_mode = "QUATERNION"
    return ob


def pose_matrices(tag, pose, parts):
    """Armature-space (Blender) matrix of every bone."""
    ob = bpy.data.objects["FP_" + tag]
    rest = REST[tag]
    now = joints(pose)
    out = {"Root": np.array(ob.data.bones["Root"].matrix_local)}
    for n in BONES:
        out[n] = U2B @ now[n] @ rest[n] @ B2U @ np.array(ob.data.bones[n].matrix_local)
    for n, m in parts.items():
        if n in ob.data.bones:
            out[n] = U2B @ m @ B2U @ np.array(ob.data.bones[n].matrix_local)
    return out


def local(ob, mats):
    """Channel values (location, rotation) of the pose bones for the given armature-space matrices."""
    res = {}
    for n, m in mats.items():
        b = ob.data.bones[n]
        r = np.array(b.matrix_local)
        if b.parent:
            pr = np.array(b.parent.matrix_local)
            basis = np.linalg.inv(np.linalg.inv(pr) @ r) @ np.linalg.inv(mats[b.parent.name]) @ m
        else:
            basis = np.linalg.inv(r) @ m
        M = Matrix(basis.tolist())
        res[n] = (M.to_translation(), M.to_quaternion())
    return res


# ------------------------------------------------------------------ tracks

def curve(keys, t):
    """Smooth curve through (time, value...) keys; flat at the first and last key and wherever the value turns."""
    ts = [k[0] for k in keys]
    v = np.array([np.hstack(k[1:]) for k in keys], float)
    if t <= ts[0]:
        return v[0]
    if t >= ts[-1]:
        return v[-1]
    i = next(j for j in range(len(ts) - 1) if ts[j] <= t <= ts[j + 1])

    def slope(j):
        if j in (0, len(ts) - 1):
            return np.zeros(v.shape[1])
        a, b = (v[j] - v[j - 1]) / (ts[j] - ts[j - 1]), (v[j + 1] - v[j]) / (ts[j + 1] - ts[j])
        return np.where(a * b > 0, 2 * a * b / np.where(a + b == 0, 1, a + b), 0)
    h = ts[i + 1] - ts[i]
    x = (t - ts[i]) / h
    return (2 * x ** 3 - 3 * x ** 2 + 1) * v[i] + (x ** 3 - 2 * x ** 2 + x) * h * slope(i) + (3 * x ** 2 - 2 * x ** 3) * v[i + 1] + (x ** 3 - x ** 2) * h * slope(i + 1)


def hand_at(keys, t, parts):
    """keys: (time, pose[, part the hand is fixed to])."""
    def world(k):
        return k[1].moved(parts[k[2]]) if len(k) > 2 else k[1]
    if t <= keys[0][0]:
        return world(keys[0])
    for a, b in zip(keys, keys[1:]):
        if t <= b[0]:
            return world(a).mix(world(b), ease((t - a[0]) / (b[0] - a[0])))
    return world(keys[-1])


def rig_at(keys, t):
    v = curve(keys, t)
    return trans(v[:3]) @ euler(*v[3:])


# ------------------------------------------------------------------ pistol

DG_R, DG_L = Pose.grip(H.GRIPS["DG_R"]), Pose.grip(H.GRIPS["DG_L"])
WELL = np.array((0, -1.0, -0.22)) / math.hypot(1, 0.22)       # the magazine slides along the grip


def under(center, elbow):
    """Left palm below the magazine, fingers up its front."""
    return Pose.grip(dict(side=-1, C=center, r=0.001, F=(0.46, 0.10, 0.88), T=(-0.85, 0.28, 0.42), fo=0.018,
                          curls=((46, 52, 30), (48, 54, 30), (52, 56, 32), (58, 58, 34)),
                          thumb=((0.60, 0.45, 0.66), (0.70, 0.10, 0.70), (0.72, -0.10, 0.68)), elbow=elbow))


DG_MAG = under((0.002, -0.134, -0.068), (-0.16, -0.36, -0.30))
DG_PUSH = DG_MAG.change(shift=(0, -0.002, 0), curls=((26, 30, 18), (28, 32, 18), (30, 34, 20), (34, 38, 22)))
DG_AWAY = DG_L.change(shift=(-0.10, -0.30, -0.06), turn=(40, 0, 0), curls=((18, 28, 16), (20, 30, 18), (24, 32, 20), (28, 34, 22)))
DG_OPEN = DG_L.change(shift=(-0.030, -0.030, 0.004), curls=((24, 38, 20), (26, 40, 22), (28, 42, 24), (32, 44, 24)))
# Press check: palm below the front of the slide, thumb on its left, fingers on its right; the gun stays in view
DG_RACK = Pose.grip(dict(side=-1, C=(0.0, -0.022, 0.048), r=0.020, F=(0.80, 0.10, 0.59), T=(-0.59, 0.10, 0.80), fo=0.030,
                         curls=((70, 66, 40), (72, 66, 40), (74, 66, 40), (76, 62, 38)),
                         thumb=((0.62, 0.42, 0.66), (0.74, 0.28, 0.61), (0.90, 0.20, 0.38)), elbow=(-0.26, -0.30, -0.16)))
DG_RACK_IN = DG_RACK.change(shift=(-0.022, -0.040, 0.004), curls=((38, 44, 26), (40, 44, 26), (42, 44, 26), (44, 42, 26)))
DG_R_TALK = DG_R.change(thumb=((0.50, 0.40, 0.76), (0.86, -0.05, 0.50), (0.92, -0.20, 0.34)))       # thumb on the release
DG_R_DROP = DG_R.change(thumb=((0.50, 0.62, 0.60), (0.92, 0.30, 0.24), (0.93, 0.02, 0.36)))         # thumb pushes the slide stop down
DG_R_SAFE = DG_R.change(curls=np.array(DG_R.curls) * np.array(((0.35, 0.22, 0.3), (1, 1, 1), (1, 1, 1), (1, 1, 1))))

DG_SHOW = [(0.0, (0, 0, 0), (0, 0, 0)), (0.13, (-0.040, 0.066, 0.0), (-18, -13, -20)), (0.30, (-0.046, 0.074, -0.004), (-22, -17, -25)),
           (0.54, (-0.044, 0.070, -0.002), (-20, -16, -23)), (0.655, (-0.043, 0.084, 0.0), (-24, -16, -22)), (0.71, (-0.042, 0.070, 0.0), (-18, -14, -19))]


def dg_mag(t):
    """Old magazine falls out, the new one comes up with the hand."""
    if t < 0.07:
        return np.eye(4)
    if t < 0.34:
        x = (t - 0.07) / 0.27
        d = 0.50 * x * x + 0.10 * x
        return trans(WELL * d) @ euler(26 * max(0, x - 0.35), 0, -20 * max(0, x - 0.35))
    v = curve([(0.34, (-0.10, -0.36, -0.12), (-26, 14, 16)), (0.50, WELL * 0.128 + (-0.010, 0, 0.0), (-5, 3, 4)), (0.545, WELL * 0.108, (0, 0, 0)),
               (0.64, WELL * 0.010, (0, 0, 0)), (0.662, (0, 0, 0), (0, 0, 0))], t)
    return trans(v[:3] + (0, 0, 0)) @ trans((0, -0.1, -0.07)) @ euler(*v[3:]) @ trans((0, 0.1, 0.07))


DG_RELOAD_L = [(0.0, DG_L), (0.07, DG_OPEN), (0.27, DG_AWAY), (0.34, DG_MAG, "S_Mag"), (0.60, DG_MAG, "S_Mag"), (0.655, DG_PUSH, "S_Mag"), (0.70, DG_PUSH, "S_Mag")]


def slide(keys):
    return lambda t: trans((0, 0, float(curve(keys, t)[0])))


CLIPS = {
    # name: seconds (for the preview and the key count only), tracks
    "DG_Reload": dict(sec=1.1, L=DG_RELOAD_L + [(0.82, DG_OPEN), (0.94, DG_L)], R=[(0, DG_R), (0.04, DG_R_TALK), (0.10, DG_R_TALK), (0.20, DG_R_SAFE), (0.80, DG_R_SAFE), (0.95, DG_R)],
                      rig=DG_SHOW + [(0.86, (-0.012, 0.018, 0), (-5, -4, -6)), (1.0, (0, 0, 0), (0, 0, 0))], mag=dg_mag),
    "DG_ReloadEmpty": dict(sec=1.1, L=DG_RELOAD_L + [(0.84, DG_OPEN), (0.95, DG_L)],
                           R=[(0, DG_R), (0.04, DG_R_TALK), (0.10, DG_R_TALK), (0.20, DG_R_SAFE), (0.69, DG_R_SAFE), (0.77, DG_R_DROP.change(curls=DG_R_SAFE.curls)),
                              (0.81, DG_R_TALK.change(curls=DG_R_SAFE.curls)), (0.86, DG_R_SAFE), (0.97, DG_R)],
                           rig=DG_SHOW + [(0.80, (-0.034, 0.052, -0.002), (-12, -10, -14)), (0.838, (-0.033, 0.046, 0.008), (-5, -9, -12)),
                                          (0.88, (-0.022, 0.028, 0.002), (-7, -7, -9)), (1.0, (0, 0, 0), (0, 0, 0))],
                           mag=dg_mag, slide=slide([(0.0, -0.040), (0.805, -0.040), (0.83, 0.0)])),
    "DG_Equip": dict(sec=0.72, L=[(0.0, DG_AWAY), (0.24, DG_AWAY), (0.46, DG_RACK_IN), (0.52, DG_RACK, "S_Slide"), (0.66, DG_RACK, "S_Slide"), (0.74, DG_RACK_IN), (0.96, DG_L)],
                     R=[(0, DG_R_SAFE), (0.70, DG_R_SAFE), (0.92, DG_R)],
                     rig=[(0.0, (0.03, -0.20, -0.06), (36, -14, 24)), (0.32, (-0.030, 0.030, -0.006), (-7, -14, -10)), (0.52, (-0.034, 0.036, -0.004), (-8, -14, -11)),
                          (0.64, (-0.034, 0.032, -0.018), (-12, -14, -11)), (0.71, (-0.028, 0.028, 0.004), (-4, -11, -8)), (1.0, (0, 0, 0), (0, 0, 0))],
                     slide=slide([(0.52, 0.0), (0.645, -0.044), (0.655, -0.044), (0.695, 0.0)])),
    "DG_Inspect": dict(sec=2.8, L=[(0.0, DG_L), (0.05, DG_OPEN), (0.17, DG_AWAY), (0.80, DG_AWAY), (0.93, DG_OPEN), (0.99, DG_L)],
                       R=[(0, DG_R), (0.10, DG_R_SAFE), (0.90, DG_R_SAFE), (0.98, DG_R)],
                       rig=[(0.0, (0, 0, 0), (0, 0, 0)), (0.16, (-0.095, 0.050, -0.020), (-10, 34, -10)), (0.28, (-0.100, 0.052, -0.022), (-13, 42, -15)), (0.42, (-0.098, 0.050, -0.022), (-9, 38, -11)),
                            (0.58, (-0.085, 0.074, -0.020), (-16, -38, 34)), (0.70, (-0.083, 0.078, -0.022), (-20, -46, 42)), (0.80, (-0.084, 0.074, -0.020), (-16, -40, 35)), (1.0, (0, 0, 0), (0, 0, 0))]),
}

# ------------------------------------------------------------------ rifle

AK_R, AK_L = Pose.grip(H.GRIPS["AK_R"]), Pose.grip(H.GRIPS["AK_L"])
LUG = np.array((0, -0.026, 0.079))                           # the magazine rocks about its front lug
AK_MAG = Pose.grip(dict(side=-1, C=(0.0, -0.135, 0.062), r=0.016, F=(0.22, 0.30, 0.93), T=(0.02, 0.94, -0.34), fo=-0.004,
                        curls=((14, 66, 44), (14, 68, 44), (16, 68, 42), (18, 66, 40)),
                        thumb=((0.30, 0.72, 0.62), (0.45, 0.62, 0.64), (0.62, 0.40, 0.68)), elbow=(-0.20, -0.36, -0.20)))
AK_MAG_IN = AK_MAG.change(shift=(-0.040, -0.006, -0.015), curls=((6, 26, 20), (6, 28, 20), (8, 28, 20), (10, 28, 20)))
AK_L_OPEN = AK_L.change(shift=(-0.030, -0.030, -0.010), curls=((6, 22, 18), (8, 26, 18), (14, 28, 14), (20, 22, 18)))
AK_BOLT = Pose.grip(dict(side=1, C=(0.036, 0.018, 0.054), r=0.008, F=(-0.16, 0.16, 0.97), T=(-0.10, 0.98, -0.16), fo=0.030,
                         curls=((52, 66, 34), (56, 68, 36), (62, 70, 38), (66, 70, 38)),
                         thumb=((0.60, 0.55, 0.58), (0.80, 0.25, 0.54), (0.90, 0.05, 0.43)), elbow=(0.20, -0.20, -0.30)))
AK_BOLT_IN = AK_BOLT.change(shift=(0.030, -0.006, 0.014), curls=((20, 40, 20), (22, 42, 20), (26, 44, 22), (30, 44, 22)))
AK_R_OPEN = AK_R.change(shift=(0.030, -0.004, -0.012), curls=((10, 24, 14), (24, 38, 20), (26, 40, 20), (28, 42, 22)))
AK_R_SAFE = AK_R.change(curls=np.array(AK_R.curls) * np.array(((0.30, 0.22, 0.3), (1, 1, 1), (1, 1, 1), (1, 1, 1))))


def rock(deg, shift=(0, 0, 0)):
    return trans(shift) @ trans(LUG) @ euler(deg, 0, 0) @ trans(-LUG)


def ak_mag(t):
    if t < 0.115:
        return np.eye(4)
    v = curve([(0.115, (0, 0, 0), (0, 0, 0)), (0.185, (0, -0.004, 0.004), (-27, 0, 0)), (0.31, (-0.13, -0.36, -0.02), (-34, 10, 22))], t) if t < 0.31 else \
        curve([(0.31, (-0.13, -0.36, -0.02), (-34, 10, 22)), (0.455, (-0.004, -0.034, 0.010), (-30, 2, 3)), (0.50, (0, -0.004, 0.004), (-27, 0, 0)), (0.575, (0, 0, 0), (0, 0, 0))], t)
    return trans(v[:3]) @ trans(LUG) @ euler(*v[3:]) @ trans(-LUG)


AK_SHOW = [(0.0, (0, 0, 0), (0, 0, 0)), (0.13, (-0.032, 0.066, 0.026), (-15, -12, -23)), (0.19, (-0.036, 0.076, 0.030), (-18, -14, -28)), (0.32, (-0.036, 0.070, 0.028), (-15, -13, -25)),
           (0.49, (-0.036, 0.074, 0.030), (-16, -14, -26)), (0.575, (-0.034, 0.086, 0.028), (-21, -13, -24)), (0.63, (-0.033, 0.070, 0.030), (-15, -12, -21))]
AK_RELOAD_L = [(0.0, AK_L), (0.045, AK_L_OPEN), (0.085, AK_MAG_IN), (0.115, AK_MAG, "S_Mag"), (0.60, AK_MAG, "S_Mag"), (0.645, AK_MAG_IN), (0.73, AK_L_OPEN), (0.78, AK_L)]
AK_RACK_R = [(0.0, AK_R), (0.10, AK_R_SAFE), (0.60, AK_R_SAFE), (0.645, AK_R_OPEN), (0.745, AK_BOLT_IN), (0.78, AK_BOLT, "S_Slide"), (0.855, AK_BOLT, "S_Slide"), (0.885, AK_BOLT_IN), (0.96, AK_R_OPEN), (1.0, AK_R)]

CLIPS.update({
    "AK_Reload": dict(sec=1.4, L=AK_RELOAD_L, R=[(0, AK_R), (0.10, AK_R_SAFE), (0.75, AK_R_SAFE), (0.90, AK_R)],
                      rig=AK_SHOW + [(0.80, (-0.012, 0.022, 0.010), (-5, -4, -8)), (1.0, (0, 0, 0), (0, 0, 0))], mag=ak_mag),
    "AK_ReloadEmpty": dict(sec=1.4, L=AK_RELOAD_L, R=AK_RACK_R,
                           rig=AK_SHOW + [(0.78, (-0.050, 0.046, 0.020), (-7, 6, 12)), (0.835, (-0.052, 0.044, 0.004), (-9, 7, 13)), (0.875, (-0.046, 0.038, 0.022), (-4, 5, 9)), (1.0, (0, 0, 0), (0, 0, 0))],
                           mag=ak_mag, slide=slide([(0.785, 0.0), (0.835, -0.076), (0.85, -0.076), (0.872, 0.0)])),
    "AK_Equip": dict(sec=0.85, L=[(0.0, AK_L_OPEN), (0.22, AK_L)],
                     R=[(0.0, AK_R), (0.22, AK_R), (0.28, AK_R_OPEN), (0.44, AK_BOLT_IN), (0.50, AK_BOLT, "S_Slide"), (0.665, AK_BOLT, "S_Slide"), (0.72, AK_BOLT_IN), (0.87, AK_R_OPEN), (0.97, AK_R)],
                     rig=[(0.0, (0.02, -0.21, -0.07), (27, -17, -19)), (0.31, (-0.046, 0.034, 0.006), (-6, 4, 9)), (0.50, (-0.050, 0.040, 0.010), (-7, 6, 11)), (0.63, (-0.052, 0.038, -0.008), (-9, 7, 12)),
                          (0.71, (-0.044, 0.032, 0.014), (-4, 4, 8)), (1.0, (0, 0, 0), (0, 0, 0))],
                     slide=slide([(0.50, 0.0), (0.63, -0.076), (0.655, -0.076), (0.70, 0.0)])),
    "AK_Inspect": dict(sec=3.0, L=[(0.0, AK_L)],
                       R=[(0, AK_R), (0.10, AK_R_SAFE), (0.90, AK_R_SAFE), (0.98, AK_R)],
                       rig=[(0.0, (0, 0, 0), (0, 0, 0)), (0.16, (-0.150, 0.060, 0.030), (-10, 34, -14)), (0.28, (-0.158, 0.064, 0.030), (-13, 41, -20)), (0.42, (-0.154, 0.060, 0.030), (-9, 37, -15)),
                            (0.58, (-0.070, 0.088, 0.010), (-18, -24, 42)), (0.70, (-0.066, 0.092, 0.008), (-22, -29, 52)), (0.80, (-0.068, 0.088, 0.010), (-18, -25, 44)), (1.0, (0, 0, 0), (0, 0, 0))]),
})

# ------------------------------------------------------------------ knife: the game spins it, the fingers let it through

KN_R = Pose.grip(H.GRIPS["KN_R"])
KN_R_LOOSE = KN_R.change(curls=((80, 42, 30), (22, 30, 18), (16, 26, 16), (12, 24, 14)),
                         thumb=((0.78, 0.50, 0.38), (0.80, 0.42, 0.42), (0.84, 0.30, 0.45)))
CLIPS.update({
    "KN_Inspect": dict(sec=1.65, R=[(0.0, KN_R), (0.07, KN_R_LOOSE), (0.46, KN_R_LOOSE), (0.60, KN_R)]),
    "KN_Equip": dict(sec=0.55, R=[(0.0, KN_R), (0.10, KN_R_LOOSE), (0.72, KN_R_LOOSE), (0.98, KN_R)]),
})

# Preview only: view model placement copied from WeaponSystem.cs
HIP = {"AK": ((0.178, -0.174, 0.385), (0.2, -2.0, -1.0), 1.0), "DG": ((0.148, -0.092, 0.405), (0.5, -3.5, 0.4), 1.05)}
MODEL = {"AK": ("SM_AK47", "AK47_"), "DG": ("SM_Deagle", "Deagle_")}
REST = {}


def sample(clip, t):
    c = CLIPS[clip]
    parts = {n: np.eye(4) for n in SOCKETS}
    if "rig" in c:
        parts["S_Rig"] = rig_at(c["rig"], t)
    if "mag" in c:
        parts["S_Mag"] = c["mag"](t)
    if "slide" in c:
        parts["S_Slide"] = c["slide"](t)
    return {s: hand_at(c[s], t, parts) for s in "LR" if s in c}, parts


def bake(clip):
    gun = clip.split("_")[0]
    frames = round(CLIPS[clip]["sec"] * FPS)
    data = [sample(clip, f / frames) for f in range(frames + 1)]
    for s in "LR":
        if s not in CLIPS[clip]:
            continue
        tag = f"{gun}_{s}"
        ob = bpy.data.objects["FP_" + tag]
        ob.animation_data_create()
        act = bpy.data.actions.new(f"{tag}_{clip.split('_')[1]}")
        ob.animation_data.action = act
        last = {}
        for f, (hands, parts) in enumerate(data):
            for n, (loc, q) in local(ob, pose_matrices(tag, hands[s], parts)).items():
                b = ob.pose.bones[n]
                if n in last and last[n].dot(q) < 0:
                    q.negate()
                last[n] = q
                b.rotation_quaternion = q
                b.keyframe_insert("rotation_quaternion", frame=f)
                if n in ("Hand", "S_Rig", "S_Mag", "S_Slide"):
                    b.location = loc
                    b.keyframe_insert("location", frame=f)
        tr = ob.animation_data.nla_tracks.new()              # one take per strip
        tr.name = clip.split("_")[1]
        st = tr.strips.new(tr.name, 0, act)
        st.name = tr.name
        tr.mute = True
        ob.animation_data.action = None
        for b in ob.pose.bones:
            b.matrix_basis = Matrix()
    return data


def export(tag):
    ob = bpy.data.objects["FP_" + tag]
    for o in bpy.data.objects:
        o.select_set(o is ob or o.parent is ob and o.type == "MESH")
    tracks = ob.animation_data.nla_tracks if ob.animation_data else []
    for t in tracks:
        t.mute = False
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(ROOT, "Assets", "Resources", "Weapons", f"SM_FP_{tag}.fbx"), use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False,
        mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False, path_mode="STRIP",
        bake_anim=bool(tracks), bake_anim_use_all_bones=False, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.02)
    for t in tracks:
        t.mute = True


def preview(clip, folder, shots=12):
    """Frames of one clip from the player's eye, quick viewport shading."""
    gun = clip.split("_")[0]
    if gun not in HIP:
        return
    hip, base, scale = HIP[gun]
    view = trans(hip) @ euler(*base)
    body, pre = MODEL[gun]
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light, sc.display.shading.color_type = "STUDIO", "TEXTURE"
    sc.display.shading.show_cavity = True
    sc.render.resolution_x, sc.render.resolution_y, sc.render.film_transparent = 960, 600, False
    cam = bpy.data.objects.get("EYE")
    if not cam:
        cd = bpy.data.cameras.new("EYE")
        cam = bpy.data.objects.new("EYE", cd)
        sc.collection.objects.link(cam)
        cd.sensor_fit, cd.angle, cd.clip_start = "VERTICAL", math.radians(62), 0.01
        cam.rotation_euler = (math.radians(90), 0, math.radians(0))
        cam.matrix_world = Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Rotation(math.pi / 2, 4, "X")
    sc.camera = cam
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.hide_render = not (o.name == body or o.name.startswith(pre) or o.name.startswith(f"SM_FP_{gun}_"))
    for i in range(shots):
        t = float(OPT.get("from", 0)) + (float(OPT.get("to", 1)) - float(OPT.get("from", 0))) * i / (shots - 1)
        hands, parts = sample(clip, t)
        root = Matrix((U2B @ view @ parts["S_Rig"] @ np.diag((scale, scale, scale, 1)) @ B2U).tolist())
        for s, p in hands.items():
            ob = bpy.data.objects[f"FP_{gun}_{s}"]
            ob.matrix_world = root
            for n, (loc, q) in local(ob, pose_matrices(f"{gun}_{s}", p, {})).items():
                ob.pose.bones[n].location, ob.pose.bones[n].rotation_quaternion = loc, q
        bpy.data.objects[body].matrix_world = root
        for n, part in (("MagGroup", "S_Mag"), ("SlideGroup", "S_Slide"), ("BoltGroup", "S_Slide")):
            o = bpy.data.objects.get(pre + n)
            if o:
                o.matrix_world = root @ Matrix((U2B @ parts[part] @ B2U).tolist())
        sc.render.filepath = os.path.join(folder, f"{clip}_{i:02d}.png")
        bpy.ops.render.render(write_still=True)
    for o in bpy.data.objects:
        if o.name.startswith("FP_") or o.name == body:
            o.matrix_world = Matrix()
        if o.type == "ARMATURE":
            for b in o.pose.bones:
                b.matrix_basis = Matrix()


def main():
    for n in ("SM_FP_Open_R", "SM_FP_Open_L"):
        bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
    pairs = A.build(A.materials())
    parts = [A.get(low) for low, _ in pairs]
    straight = np.concatenate(parts)
    tab = np.where(parts[1][:, 0] < -A.CUFF + 0.001, (-A.CUFF - parts[1][:, 0]) / A.SLEEVE, -1.0)    # the cuff tab rides on the sleeve
    u = np.concatenate([np.full(len(parts[0]), -1.0), tab, A.sleeve_u(parts[2])])
    for pair in pairs:
        for o in pair:
            bpy.data.objects.remove(o, do_unlink=True)
    W = weights(straight)
    for tag, g in H.GRIPS.items():
        REST[tag] = {n: np.linalg.inv(m) for n, m in joints(Pose.grip(g)).items()}
        assert len(bpy.data.objects["SM_FP_" + tag].data.vertices) == len(straight)
        regrip(tag, straight, u)
        rig(tag, W)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    clips = [c for c in CLIPS if c.startswith(OPT.get("only", ""))]
    if "preview" in OPT:
        with bpy.data.libraries.load(os.path.join(HERE, "Weapons.blend")) as (src, dst):
            dst.objects = list(src.objects)
        for o in dst.objects:
            bpy.context.scene.collection.objects.link(o)
        for c in clips:
            preview(c, OPT["preview"], int(OPT.get("shots", 12)))
    if "blend" in OPT:
        bpy.ops.wm.save_as_mainfile(filepath=OPT["blend"])
    if "noexport" in ARGS:
        return
    bpy.context.scene.render.fps = FPS
    for c in clips:
        bake(c)
    for tag in H.GRIPS:
        export(tag)
    for o in [o for o in bpy.data.objects if not (o.name.startswith("FP_") or o.name.startswith("SM_FP_"))]:
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "FPAnims.blend"), compress=True)


if __name__ == "__main__":
    main()
