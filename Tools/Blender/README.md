# Mystic Forest tree asset pipeline

The source generators in this folder create seven procedural species with three mesh LODs each. Generated output is kept outside `Assets` until Blender exports it, so previews and intermediate files do not enter Unity's asset database.

## Generate the textures and FBX files

Run these commands from `Tools/Blender` on a machine with Python 3, NumPy, Pillow, and Blender installed:

```powershell
python3 -m pip install numpy pillow
python3 make_textures.py
blender -b -P blender_trees.py -- --tex .\textures --out .\TreesOut --variants 3
```

This writes 21 FBX tree variants plus a Blender showcase under `TreesOut`. Copy the FBX files to `Assets/Art/Trees`; Unity's new `ForestTreeImportPostprocessor` configures their LODGroup, trunk capsule, and URP materials on import.

## Unity import settings

This project has Universal Render Pipeline assets assigned in its quality settings. The import postprocessor uses `Universal Render Pipeline/Lit`, preserves albedo and normal maps, enables GPU instancing, and configures leaf and needle materials for alpha clipping with two-sided rendering. It places one capsule on each tree prefab root, sized to cover the trunk only. The FBX LOD child names (`*_LOD0`, `*_LOD1`, `*_LOD2`) are collected into an LODGroup.

Keep the generated tree prefabs as static scenery. Adjust the capsule radius for any species whose trunk proportions change, and use the prefab preview to verify leaf alpha and LOD transitions before placing them in a level.

## Current machine status

The Unity project does not include generated FBX output yet. The Python launcher resolves to an unavailable Windows Store alias, and Blender is not installed in the standard application locations checked here. The two source scripts and this import setup are ready; run the commands above after Python and Blender are available.
