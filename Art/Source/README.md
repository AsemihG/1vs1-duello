# Arena art pipeline

The arena is authored content: Blender meshes → FBX → a saved Unity scene
(`Assets/Scenes/Arena.unity`). Nothing in the arena is generated at runtime.

## Files

| File | Purpose |
|---|---|
| `Arena.blend` | Editable Blender source. `COL_Kit` = one object per asset, `COL_Preview` = laid-out arena |
| `make_layout.py` | Writes `Assets/Art/Data/arena_layout.json` (where every prefab goes, Unity coordinates) |
| `arena_kit.py` | Builds all meshes + procedural materials into `Arena.blend` |
| `bake_textures.py` | Bakes the procedural materials to seamless PBR textures in `Assets/Art/Textures/Arena/` |
| `export_fbx.py` | Exports each asset to `Assets/Art/Models/Arena/SM_*.fbx` |
| `render_preview.py` | Renders `CAM_*` previews |

## Rebuild everything

```
set B="C:\Program Files\Blender Foundation\Blender 5.3\blender.exe"
python Art/Source/make_layout.py
%B% -b Art/Source/Arena.blend --python Art/Source/arena_kit.py
%B% -b Art/Source/Arena.blend --python Art/Source/bake_textures.py
%B% -b Art/Source/Arena.blend --python Art/Source/export_fbx.py
```

Then in Unity: **TacticalArena → 1. Arena Sahnesini Kur (Blender kitinden)**.
Running it again rebuilds the scene from the layout and drops manual scene edits.

## Conventions

- 1 unit = 1 m, pivot at bottom center. Blender Z-up is converted to Unity Y-up on export.
- UVs are box-projected in meters / tile size, so tiling textures keep a constant texel density.
- `SM_` mesh, `MAT_` material, `T_<Mat>_BaseColor|Normal|MS` textures (MS = metallic R, smoothness A).
- `UCX_<asset>_NN` children become convex MeshColliders on import.
- Car parts are separate children, found by name: `Glass_*` shatters, `Lamp_*` breaks, `Wheel_XX` goes
  flat together with `Rim_XX`. Every model gets a `SurfaceMaterial` (bullet sound, effects, footsteps).
- Import rules live in `Assets/Editor/ArenaAssetPostprocessor.cs`:
  wood crates get `PenetrableCrate` (bullets pass, 25% damage), steel crates block bullets.

## Weapons, first-person arms and soldier

Original models, built by script, without brand marks. One exception: the pistol is a CC0 model from Poly Haven.

| File | Purpose |
|---|---|
| `kitlib.py` | Shared helpers: hard-surface builder, organic forms, unique-UV baking, FBX export (Unity coordinates) |
| `weapons_kit.py` | AK-47, Karambit -> `Weapons.blend`, `Assets/Resources/Weapons/` (takes the pistol over unchanged) |
| `pistol_kit.py` | Pistol: https://polyhaven.com/a/service_pistol (CC0, 2K, MD5-checked) -> `SM_Deagle.fbx`, `T_Deagle_*`, `Weapons.blend`. 16 650 triangles, 10% larger than the source to fit the gloves |
| `hands.py` | Gloved hand and the grip of every weapon (`GRIPS`; wrist frames are repeated in `HumanCharacter.cs`) |
| `grip_solver.py` | Finds a natural grip by contact with the weapon and prints a row for `GRIPS`; then run `fp_anims.py` (no new bake needed) |
| `fp_hands_kit.py` | One first-person arm mesh per grip -> `FPArms.blend` (its `SM_FP_*` files have no bones: always run `fp_anims.py` afterwards) |
| `fp_anims.py` | Finger bones and the reload, draw and inspect clips (own work) -> `SM_FP_*`, `FPAnims.blend`; `preview=<folder> noexport only=DG_Reload` renders a clip from the player's eye |
| `soldier_kit.py` | Rigged soldier -> `Soldier.blend`, `Assets/Resources/Characters/` |

```
%B% -b --python Art/Source/weapons_kit.py
%B% -b Art/Source/Weapons.blend --disable-autoexec --python Art/Source/pistol_kit.py -- <download folder>
%B% -b Art/Source/Weapons.blend --python Art/Source/fp_hands_kit.py
%B% -b Art/Source/FPArms.blend --python Art/Source/fp_anims.py
%B% -b --python Art/Source/soldier_kit.py
```

The order matters: the arms read the weapons from `Weapons.blend`. Then in Unity:
**TacticalArena > Build Combat Materials**.

## Night props (Gölge Düellosu)

| File | Purpose |
|---|---|
| `props_kit.py` | Road flare, flashbang, decoy -> `Props.blend`, `Assets/Resources/Weapons/SM_RoadFlare|SM_Flashbang|SM_Decoy.fbx` (own 1K texture sets) |
| `night_arena_kit.py` | Floodlight tower and generator box, added to `Arena.blend`, exported to `Assets/Art/Models/Arena/` (arena tiling materials, no new textures) |

```
%B% -b --python Art/Source/props_kit.py
%B% -b Art/Source/Arena.blend --python Art/Source/night_arena_kit.py
python Art/Source/make_layout.py
```

Then in Unity: **TacticalArena > Build Combat Materials** and
**TacticalArena > 3. Yeni Parçaları Sahneye Ekle** (places layout items the scene does not have yet,
keeps manual edits and baked lighting).

- Utilities: origin at the bottom, long axis +Z; `ThrowableUtility.cs` sizes their colliders to match.
- `SM_FloodlightTower` child `LampGlass` becomes a `BreakableFloodlight`; the lamp faces Unity +Z.
- `SM_GeneratorBox` child `StatusLamp` is driven by `ArenaLightingController.cs` (green, red blinking in a blackout).
- Original designs, no brand marks or text.

- The game moves `MagGroup`, `BoltGroup`, `SlideGroup` and `Hammer` by name; their pivots must not change.
- `HumanCharacter.cs` finds the soldier's bones by name; the hitboxes are children of those bones.
- `T_*_MS` = metallic R, ambient occlusion G, smoothness A.

## Sounds

Recorded sounds go to `Assets/Resources/Audio/`; the file names are listed in
`ProceduralAudio.Recorded.cs`. Missing sounds fall back to the generated ones.
Note the source and license of every recorded sound here.

All current files were generated with ElevenLabs Sound Effects (text to sound, 12 December 2026; night mode
clips `flashlight_01`, `flare_01`, `flashbang_01` added 17 December 2026) and cut with `process_audio.py`.
**Before release:** make sure the ElevenLabs account was on a paid plan; free-plan output needs attribution
to elevenlabs.io.

## Interface

Images and fonts are in `Assets/Resources/UI/`; the interface itself is built in `GameUIManager*.cs`.

- `MenuHero.jpg`, `SettingsPreview.jpg` and `Weapon_0..2.png` (AK-47, pistol, Karambit) are our own
  pictures, rendered from the models above. Render them again if the models change.
- Fonts: Anton and Archivo, both SIL Open Font License. Keep the two `*-OFL.txt` files next to them.

## Poly Haven props (CC0)

`polyhaven_kit.py` downloads the 1K sources (MD5-checked, into a cache folder outside the repo), merges parts,
adds collision proxies and writes `SM_*.fbx` plus `T_PH_*` textures.

```
%B% -b --factory-startup --disable-autoexec --python Art/Source/polyhaven_kit.py -- <download folder>
python Art/Source/make_layout.py
```

Then in Unity: **TacticalArena > 5. Poly Haven Parçalarını Kur** (materials, darkroom tone, scene placement).

| Model | Source | Triangles |
|---|---|---|
| `SM_CarCovered` | https://polyhaven.com/a/covered_car | 12 592 |
| `SM_BarrierConcrete` | https://polyhaven.com/a/concrete_road_barrier_02 (LOD2) | 5 002 |
| `SM_UtilityBox_A` | https://polyhaven.com/a/utility_box_01 | 4 404 |
| `SM_UtilityBox_B` | https://polyhaven.com/a/utility_box_02 | 6 268 |
| `SM_RollerShutter` | https://polyhaven.com/a/rollershutter_door (plain variant) | 552 |
| `SM_FireEscape` | https://polyhaven.com/a/modular_fire_escape | 11 322 |

License: CC0 (https://polyhaven.com/license, checked 2026-12-18): commercial use and redistribution allowed, no credit required.
