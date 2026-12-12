# Blender to Unity tree pipeline

The Unity tools watch `Assets/Models/Trees/`. They prepare model and texture imports, configure bark and leaf materials for the active render pipeline, and create trunk-collider prefabs in `Assets/Prefabs/Trees/`. The one-click command syncs exports from `C:\LostKingdom_Exports\Trees`, then scatters 80 trees by default into Level 1. The window lets you set the count (60–100) and random seed.

## Blender bake and FBX export snippet

Select one tree mesh object with UVs and materials named `M_RealisticBark` and `M_RealisticLeaves`, then run this in Blender's Scripting workspace. Baking requires Cycles; the FBX exporter writes the selected object, embeds copies where supported, and the PNGs remain beside the FBX for Unity's deterministic texture matching.

```python
import bpy
import os

EXPORT_DIR = r"C:\LostKingdom_Exports\Trees"
TREE_OBJECT = bpy.context.active_object
SIZE = 2048
os.makedirs(EXPORT_DIR, exist_ok=True)

if TREE_OBJECT is None or TREE_OBJECT.type != 'MESH':
    raise RuntimeError("Select the tree mesh before baking/exporting.")
if not TREE_OBJECT.data.uv_layers:
    raise RuntimeError("Create a UV map before baking textures.")

scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.render.resolution_x = SIZE
scene.render.resolution_y = SIZE
scene.render.resolution_percentage = 100
scene.render.bake.margin = 16
scene.render.bake.use_pass_color = True
scene.render.bake.use_pass_direct = False
scene.render.bake.use_pass_indirect = False
scene.render.image_settings.file_format = 'PNG'

materials = [m for m in TREE_OBJECT.data.materials if m and m.use_nodes]
if not any("bark" in m.name.lower() for m in materials):
    raise RuntimeError("Tree needs an M_RealisticBark material slot.")
if not any(("leaf" in m.name.lower() or "foliage" in m.name.lower()) for m in materials):
    raise RuntimeError("Tree needs an M_RealisticLeaves material slot.")

def make_targets(suffix, predicate):
    targets = {}
    for mat in materials:
        if not predicate(mat.name.lower()):
            continue
        image_name = ("Bark" if "bark" in mat.name.lower() else "Leaf") + "_" + suffix
        image = bpy.data.images.new(image_name, width=SIZE, height=SIZE, alpha=True)
        node = mat.node_tree.nodes.new("ShaderNodeTexImage")
        node.name = "BAKE_TARGET_" + image_name
        node.image = image
        for other in mat.node_tree.nodes:
            other.select = False
        node.select = True
        mat.node_tree.nodes.active = node
        targets[mat] = (image, node)
    return targets

def bake_and_save(bake_type, suffix, predicate):
    targets = make_targets(suffix, predicate)
    if not targets:
        return
    bpy.context.view_layer.objects.active = TREE_OBJECT
    TREE_OBJECT.select_set(True)
    bpy.ops.object.bake(type=bake_type)
    for image, _node in targets.values():
        image.filepath_raw = os.path.join(EXPORT_DIR, image.name + ".png")
        image.file_format = 'PNG'
        image.save()
    return targets

# A single diffuse bake writes each material's faces to its own named target image.
albedo_targets = bake_and_save(
    'DIFFUSE', 'Albedo',
    lambda n: 'bark' in n or 'leaf' in n or 'foliage' in n)

# Bake tangent-space bark normals separately. Give leaf slots temporary targets too
# so their diffuse image is not overwritten during the normal pass.
normal_targets = make_targets('Normal', lambda n: 'bark' in n or 'leaf' in n or 'foliage' in n)
scene.render.bake.normal_space = 'TANGENT'
bpy.ops.object.bake(type='NORMAL')
for mat, (image, _node) in normal_targets.items():
    if 'bark' in mat.name.lower():
        image.colorspace_settings.name = 'Non-Color'
        image.filepath_raw = os.path.join(EXPORT_DIR, 'Bark_Normal.png')
        image.file_format = 'PNG'
        image.save()

# Export each selected tree object as <object name>.fbx.
fbx_path = os.path.join(EXPORT_DIR, TREE_OBJECT.name + ".fbx")
fbx_args = {
    "filepath": fbx_path,
    "use_selection": True,
    "object_types": {'MESH'},
    "global_scale": 1.0,
    "apply_unit_scale": True,
    "bake_space_transform": False,
    "path_mode": 'COPY',
}
if "embed_textures" in bpy.ops.export_scene.fbx.get_rna_type().properties:
    fbx_args["embed_textures"] = True
bpy.ops.export_scene.fbx(**fbx_args)
```

Run the bake once per tree. Check that Blender wrote `Bark_Albedo.png`, `Bark_Normal.png`, and `Leaf_Albedo.png`; leaf cards should have a usable alpha channel if the source shader uses transparency. Keep the trunk mesh at its intended size, apply object scale, and place the origin at the ground contact point. Extend the lower trunk about 0.6 m below that origin if you want the Unity placement sink to bury exposed roots.

## Three-step Unity run

1. Export the FBX and PNG maps to `C:\LostKingdom_Exports\Trees\`. Open the Unity project and wait for script compilation.
2. Select **LostKingdom > Import & Populate Forest Trees** to run the default 80-tree pass in one click. For a different count and seed, open **LostKingdom > Forest Tree Tools**, set the 60–100 count, and press its import/populate button. The workflow copies top-level `.fbx` and `.png` files into `Assets/Models/Trees/`, refreshes imports, creates/updates prefabs, loads `Assets/Scenes/MysticForest.unity` when needed, scatters trees, and saves the scene. Use **Clear Generated Trees** in the window or menu to remove the generated group before another scatter.
3. In Scene View, select `Environment_RealisticTrees`. Verify the path, spawn, checkpoints, poison hazards, Crystal, and Portal remain clear; inspect the prefab collider capsule around each trunk; and check a few roots on both flat ground and sloped mesh overlays. The scatter raycasts the active Terrain/ground surfaces and places roots at the hit point minus 0.15 m, with at least 4 m of clearance around named gameplay objects and the road shoulder.

The pipeline falls back to any imported tree prefabs if one or more preferred names (`Tree_MysticOak_01`, `Tree_AncientForest_02`, `Tree_TallTimber_03`) are absent. The export folder is an external local path and must exist on the machine running Unity. Blender object pivots and mesh geometry vary, so inspect the first generated prefabs and adjust the source origin if the trunk base does not align with the collider.
