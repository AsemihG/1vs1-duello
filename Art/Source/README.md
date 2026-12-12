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
