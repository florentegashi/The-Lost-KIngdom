# Mystic Forest realistic tree exports

`generate_realistic_trees.py` creates three tree meshes and exports the FBX and PNG files to `Tools/Blender/TreeExports`. The script has been run in Blender 5.3.0 and produced all three FBX files successfully. It keeps unrelated objects in an open Blender file and only replaces its own `LK Realistic Tree Exports` collection.

## Run it in Blender (3 steps)

1. Open Blender, switch to the **Scripting** workspace, and open `Tools/Blender/generate_realistic_trees.py` in the Text Editor.
2. Press **Run Script**. Blender builds the fir, cursed oak, and medium forest tree and writes the FBX/texture files.
3. In File Explorer, open `Tools/Blender/TreeExports`. The files are `Tree_Realistic_01.fbx`, `Tree_Realistic_02.fbx`, `Tree_Realistic_03.fbx`, plus the `Textures` folder. The tree meshes are also left in Blender in a preview lineup.

The tree base is a straight cylindrical trunk extending 0.5 m below local Z=0; the mesh object origin stays at (0, 0, 0). No roots are generated. Place the prefab so the terrain covers the buried extension. A fixed flat base cannot conform by itself to steep or irregular slopes, so adjust the prefab height/rotation for the local terrain when needed.

## Import into Unity

1. Copy the three FBX files and the `Textures` folder into `Assets/Art/Trees` (create the folder if needed). Keeping the PNG files beside the FBX lets Unity resolve the material textures. Select each FBX and set **Scale Factor** to `1`, **Normals** to **Import**, and **Generate Colliders** off; click **Apply**.
2. For the bark material, use **Universal Render Pipeline/Lit** in URP or **HDRP/Lit** in HDRP. Assign `bark_albedo.png` to Base Map and `bark_normal.png` to Normal Map (mark the latter as a Normal Map texture if Unity prompts). Set smoothness low to retain the bark's high roughness; enable GPU instancing if placing many copies. Assign `foliage_albedo.png` to the foliage Base Map and use a dark forest-green tint. The foliage is modeled as opaque, intersecting mesh clusters, so alpha clipping is not needed. Enable **Render Face: Both** / disable backface culling if leaf card backs appear invisible.
3. Make a prefab for each imported model. Add a **Capsule Collider** to the prefab root and size it to cover only the trunk (vertical direction, center at trunk center, radius about the trunk radius); do not add colliders to foliage. Drag the prefab onto the Unity Terrain's **Paint Trees** palette, then paint instances. Keep the root at terrain height so the 0.5 m buried trunk extension is hidden; on a slope, adjust the prefab alignment or terrain placement and check the base in Scene view.

The project's existing `ForestTreeImportPostprocessor` handles model materials for assets in `Assets/Art/Trees`, but it adds its automatic LOD group and capsule only when the imported FBX contains `_LOD0` meshes. These three exports are single-mesh trees without LOD children, so create the trunk-only capsule manually as described above. HDRP materials also need to be assigned in the Inspector when using HDRP; the existing postprocessor selects URP/Lit.

## Output files

- `Tree_Realistic_01.fbx` — tall layered fir
- `Tree_Realistic_02.fbx` — twisted broad-canopy oak
- `Tree_Realistic_03.fbx` — medium forest tree
- `Textures/bark_albedo.png`, `Textures/bark_normal.png`, `Textures/foliage_albedo.png`

