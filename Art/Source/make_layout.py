"""Writes Assets/Art/Data/arena_layout.json: the single source of truth for where
each arena prefab sits. Positions are Unity world space (x right, y up, z forward),
measured at the prefab pivot (bottom center). Values mirror the old
ArenaMapBuilder.cs so gameplay lines and cover stay identical.

Run: python Art/Source/make_layout.py
"""
import json
import math
import os
import random

items = []


def put(prefab, x, z, y=0.0, rot_y=0.0, name=None, tilt_z=0.0):
    items.append({
        "name": name or prefab,
        "prefab": prefab,
        "position": [round(x, 3), round(y, 3), round(z, 3)],
        "rotation": [0.0, rot_y, tilt_z],
    })


# Ground (top surface at y = 0)
put("SM_Ground", 0, 0, name="Ground")

# Perimeter walls: 38 m along X (north/south), 28 m along Z (west/east)
for side, z in (("N", 14.5), ("S", -14.5)):
    for i, cx in enumerate(range(-17, 17, 4)):
        put("SM_Wall_4m", cx, z, rot_y=0 if side == "S" else 180, name=f"Wall_{side}_{i}")
    put("SM_Wall_2m", 18, z, rot_y=0 if side == "S" else 180, name=f"Wall_{side}_end")
for side, x in (("W", -18.5), ("E", 18.5)):
    for i, cz in enumerate(range(-12, 13, 4)):
        put("SM_Wall_4m", x, cz, rot_y=90 if side == "W" else -90, name=f"Wall_{side}_{i}")

for px in (-18, 0, 18):
    for pz in (-14, 14):
        put("SM_Pillar", px, pz, name=f"Pillar_{px}_{pz}")

# Cover. Wood crates are penetrable (bullets pass, 25% damage); steel blocks bullets.
cover = [
    ("SM_CrateSteel_A", "BlueCover_SpawnS", -3.3, -7.8),
    ("SM_CrateWood_A", "OrangePen_SpawnS", 3.3, -7.8),
    ("SM_CrateWood_A", "OrangePen_SpawnN", -3.3, 7.8),
    ("SM_CrateSteel_A", "BlueCover_SpawnN", 3.3, 7.8),
    ("SM_CrateSteel_B", "BlueCover_Mid", 0.0, 0.0),
    ("SM_CrateWood_B", "OrangePen_MidW", -5.8, 0.2),
    ("SM_CrateWood_B", "OrangePen_MidE", 5.8, -0.2),
    ("SM_CrateSteel_C", "BlueCover_FlankW", -12.2, -5.0),
    ("SM_CrateSteel_C", "BlueCover_FlankE", 12.2, 5.0),
    ("SM_CrateWood_C", "OrangePen_FlankNW", -12.2, 5.0),
    ("SM_CrateWood_C", "OrangePen_FlankSE", 12.2, -5.0),
    ("SM_CrateWood_D", "OrangeStep_W", -2.0, 0.0),
    ("SM_CrateWood_D", "OrangeStep_E", 2.0, 0.0),
    ("SM_CrateWood_E", "OrangeAngle_SW", -5.0, -4.5),
    ("SM_CrateWood_E", "OrangeAngle_NE", 5.0, 4.5),
]
for prefab, name, x, z in cover:
    put(prefab, x, z, name=name)

put("SM_CarWreck", 9.0, -0.3, rot_y=-15, tilt_z=-3.5, name="DamagedCar")

# Gölge Düellosu: floodlight towers in the corners, lamps facing the middle; the site generator
# against the west wall (its status lamp blinks red in a blackout).
for i, (x, z) in enumerate([(-16.75, -12.75), (16.75, -12.75), (-16.75, 12.75), (16.75, 12.75)]):
    put("SM_FloodlightTower", x, z, rot_y=round(math.degrees(math.atan2(-x, -z)), 2), name=f"FloodlightTower_{i}")
put("SM_GeneratorBox", -17.35, -3.0, rot_y=90, name="Generator")

# Poly Haven props (CC0, polyhaven_kit.py). Everything is mirrored through the centre (180 degrees)
# so neither spawn gains an advantage; the covered car is the west twin of DamagedCar.
put("SM_CarCovered", -9.1, -0.5, rot_y=165, name="CoveredCar")
for i, (x, z, rot) in enumerate([(-8.2, -8.6, 4), (-9.85, -8.85, 14), (8.2, 8.6, 184), (9.85, 8.85, 194)]):
    put("SM_BarrierConcrete", x, z, rot_y=rot, name=f"Barrier_{i}")
for i, (kind, x, z, rot) in enumerate([("B", -17.78, -0.9, 90), ("A", -17.78, -0.05, 90),
                                       ("B", 17.78, 0.9, -90), ("A", 17.78, 0.05, -90)]):
    put(f"SM_UtilityBox_{kind}", x, z, rot_y=rot, name=f"UtilityBox_{i}")
for i, (x, z, rot) in enumerate([(5.0, 14.0, 180), (6.12, 14.0, 180), (-5.0, -14.0, 0), (-6.12, -14.0, 0)]):   # above the wall plinth
    put("SM_RollerShutter", x, z, y=0.55, rot_y=rot, name=f"RollerShutter_{i}")
# Pivot is the lower platform at the wall; on the two tallest background buildings.
put("SM_FireEscape", 13.0, 20.5, y=6.3, rot_y=180, name="FireEscape_0")
put("SM_FireEscape", 4.0, -19.5, y=6.3, rot_y=0, name="FireEscape_1")

# Night atmosphere details: shootable bulkhead wall lamps, pulsing red warning beacons, metal barrels.
for i, (x, z, rot) in enumerate([
    (-9.0, 14.0, 180), (9.0, 14.0, 180),
    (-9.0, -14.0, 0), (9.0, -14.0, 0),
    (-18.0, 4.0, 90), (18.0, -4.0, -90),
]):
    put("SM_WallLamp", x, z, y=3.25, rot_y=rot, name=f"WallLamp_{i}")

for i, (x, z, y, rot) in enumerate([
    (-18.0, -3.0, 3.6, 90),     # above the generator
    (0.0, 13.25, 4.4, 180),     # north center pillar
    (0.0, -13.25, 4.4, 0),      # south center pillar
    (18.0, 3.0, 3.6, -90),      # east wall counterweight
]):
    put("SM_WarningBeacon", x, z, y=y, rot_y=rot, name=f"WarningBeacon_{i}")

for i, (x, z) in enumerate([
    (-17.3, -4.5), (-17.1, -5.2),      # beside the generator
    (17.3, 4.4), (17.1, 5.1),          # east flank wall
    (13.8, -13.3), (14.5, -13.2),      # SE wall corner
    (-13.8, 13.3), (-14.5, 13.2),      # NW wall corner
    (17.3, -10.5), (-17.3, 10.5),      # outer flank corners
]):
    put("SM_MetalBarrel", x, z, rot_y=(i * 53) % 360, name=f"MetalBarrel_{i}")

for i, (x, z, n) in enumerate([(10.2, 2.4, 2), (11.1, 3.1, 1), (-9.5, 2.6, 2), (-10.3, -2.0, 3),
                                (7.4, -8.4, 2), (-7.4, 8.4, 2), (14.5, 0.0, 2), (-14.5, 0.0, 2)]):
    put(f"SM_TireStack_{n}", x, z, rot_y=(i * 47) % 360, name=f"TireStack_{i}")

for i, (x, z) in enumerate([(-15.5, -9.8), (15.5, 9.8), (-15.8, 7.2), (15.2, -8.5)]):
    put("SM_DirtMound", x, z, rot_y=i * 70, name=f"DirtMound_{i}")

buildings = [("SM_Building_A", -28, 22), ("SM_Building_B", -12, 26), ("SM_Building_C", 14, 25),
             ("SM_Building_B", 28, -20), ("SM_Building_A", -27, -18), ("SM_Building_C", 4, -25)]
for i, (p, x, z) in enumerate(buildings):
    put(p, x, z, rot_y=(i % 4) * 90, name=f"DistantBuilding_{i}")

# Grass clumps hugging walls and corners, away from the main firing lanes
rng = random.Random(42)
n = 0
while n < 48:
    x = rng.uniform(-17.0, 17.0)
    z = rng.uniform(-13.0, 13.0)
    edge = min(17.0 - abs(x), 13.0 - abs(z))
    if edge > 3.0 and rng.random() > 0.15:
        continue
    put("SM_GrassClump", x, z, rot_y=rng.uniform(0, 360), name=f"Grass_{n}")
    n += 1

out = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Art", "Data", "arena_layout.json")
os.makedirs(os.path.dirname(out), exist_ok=True)
with open(out, "w", encoding="utf-8") as f:
    json.dump({"items": items}, f, indent=1)
print(f"wrote {len(items)} items -> {os.path.normpath(out)}")
