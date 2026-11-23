# Quirky Animals cleanup: one material/texture, mesh-free animation FBXs

## Context
The Quirky Series Animals Mega Pack Vol.1 (`Assets/Quirky Series/Ultimate Pack Vol.1/Mega Pack Vol.1/{Farm,Safari,Forest,Arctic,Pets} Vol.1`) has 45 animals. Each animal has its own material (`M_<Animal>.mat`) and texture (`T_<Animal>.png`), and each `<Animal>_Animations.fbx` also carries a full mesh. Goal: build clean copies in `Assets/Models` where every animal shares **one material + one texture**, and the animation FBXs contain **only the rig + clips**. The original pack stays untouched.

User decisions: **LOD2 mesh only**, **no new prefabs/controllers** (just FBX + material + texture), **organize by biome**, **keep the original pack**.

## What exploration found
- All 45 textures are **8×8 px palette swatches**, imported as Point filter, mipmaps on.
- All materials use the same shader (`_Shader/URP.../SoftSurfaceGraph.shadergraph`, guid `a44401f8…`) and differ **only** in `_MainTex`, so merging them loses nothing.
- Every model mesh has one UV layer, with UVs inside about [0.12, 0.88]. That means they can be scaled into an atlas cell with no edge bleeding.
- `Cow_Animations.fbx` = `Rig` (11 bones) + `Mesh` (skinned, material M_Cow) + 19 actions (`Rig|Attack`, …, `Rig|Walk`). It has **no shape-key animation**, so deleting the mesh loses no clips.
- `Cow_LOD*.fbx` = `Rig` + `Mesh` with 30 eye shape keys (`eyes.blink`, …). Those are driven by `Assets/Quirky Series/_Animations/Shapekey/*.anim` and stay intact.
- Unity import: the animation FBX is Generic, with avatar "Create From This Model". The LOD FBXs use "Copy From Other Avatar", pointing at the animation FBX. Clip settings (names, loopTime; Death does not loop) live in the `.fbx.meta` `clipAnimations` section.
- Blender 5.3 is installed (Steam path) and runs headless fine. Unity 6000.3.24f1 has this project open.

## Approach

### 1. Build the atlas texture (Blender Python, headless)
- Gather the 45 `T_*.png` files in a fixed order (biome, then alphabetical), and assign each animal an index `i` → cell `(col = i % 8, row = i // 8)`.
- Write **`T_Animals.png`, 64×64** (8×8 grid of 8 px cells, 19 cells spare), copying each 8×8 swatch into its cell.
- Record the mapping as `atlas_map.json` in the scratchpad, for the UV step and for the record.

### 2. Process the meshes (headless Blender batch script, one file at a time)
For each animal's `<Animal>_LOD2.fbx`:
1. Factory-empty scene → `import_scene.fbx` (same settings as the inspection run that read the files correctly).
2. On every mesh's active UV layer: `u' = (col + u) / 8`, `v' = (row + v) / 8`.
3. Replace all material slots with one material named **`M_Animals`**.
4. Export to `Assets/Models/Animals/<Biome>/<Animal>.fbx`, with mesh + armature, shape keys, no animation (`bake_anim=False`), `add_leaf_bones=False`, and axis/scale settings for Unity (`apply_scale_options='FBX_SCALE_UNITS'`, forward `-Z`, up `Y`, `apply_unit_scale`, `bake_space_transform` as needed). The exact settings get tuned on the Cow first (see step 5).

For each `<Animal>_Animations.fbx`:
1. Import → **delete all MESH objects** (and orphan meshes/materials).
2. Export the armature plus all actions to `Assets/Models/Animals/<Biome>/<Animal>_Animations.fbx`, using the same axis/scale settings, `object_types={'ARMATURE'}`, `bake_anim_use_all_actions=True`, `bake_anim_use_nla_strips=False`, `add_leaf_bones=False`.

The batch runs as a headless Blender process. It is more reliable than driving the open Blender UI for 90 files, and it leaves your open scene alone. The script lives in the scratchpad. I can open one result in your Blender session afterwards for a visual check.

### 3. Shared material in Unity
- `Assets/Models/Animals/T_Animals.png`: Point filter, **mipmaps off** (stops neighbouring cells blending at a distance), sRGB, no compression (same as the originals' default).
- `Assets/Models/Animals/M_Animals.mat`: copied from `M_Cow.mat` (same SoftSurfaceGraph shader and property values), with `_MainTex` set to `T_Animals.png`.

### 4. Unity import settings (C# run through the open Editor via the `unity:unity-cli` skill)
- **Model FBXs** (`<Animal>.fbx`): Rig = Generic. Avatar = Copy From Other → that animal's new `_Animations.fbx` avatar, the same pattern as the original pack. Import blend shapes on. Material remap `M_Animals` → `M_Animals.mat` (external object remap), with no embedded material extraction. Animation import off.
- **Animation FBXs** (`<Animal>_Animations.fbx`): Rig = Generic, Create From This Model. Copy the clip settings (names without the `Rig|` prefix, frame ranges, `loopTime`, etc.) from the matching original `.fbx.meta` `clipAnimations`, matching on take name. Materials import = None.
- Final layout:
  ```
  Assets/Models/Animals/
    T_Animals.png, M_Animals.mat
    Farm/    Cow.fbx, Cow_Animations.fbx, …
    Safari/  …   Forest/ …   Arctic/ …   Pets/ …
  ```

### 5. Pilot first, then batch
Run steps 2–4 on **Cow only**. Check it in Unity (see Verification) to lock down the export axis/scale settings. Then run all 45 animals.

## Critical files
- Read only: `Assets/Quirky Series/Ultimate Pack Vol.1/Mega Pack Vol.1/*/Models/*_LOD2.fbx`, `*/Animations/*_Animations.fbx` (+ `.meta` for clip settings), `*/Textures/T_*.png`, `Farm Vol.1/Materials/M_Cow.mat`
- Created: everything under `Assets/Models/Animals/`, plus scratchpad scripts (`build_atlas.py`, `process_fbx.py`, `atlas_map.json`) and a Unity editor script run once through the Editor (not left in the project)

## Verification
1. **Blender re-import check** (scripted): each new model FBX has 1 mesh, 1 material `M_Animals`, UVs inside its own atlas cell, and its shape keys present. Each animation FBX has 0 meshes, the armature, and the same bone count and action count as the original.
2. **Pixel check**: sample the atlas at every remapped UV and compare it with the original texture at the original UV, so no animal changes colour.
3. **Unity check on the Cow pilot, then a sample per biome**: drop the original `Cow.prefab` and a new `Cow.fbx` side by side in a scratch scene (not saved). Compare bounds/scale/rotation and colours (screenshot through the Editor), play a clip from the new `Cow_Animations.fbx` on the new model through a temporary Animator, and confirm a blink shape key still works. Check the Console for import errors.
4. Confirm `Assets/Quirky Series` is unchanged (`git status` shows only additions under `Assets/Models`).
