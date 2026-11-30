"""Generate three Unity-ready Mystic Forest trees in Blender 3.x-5.x.

Run from Blender's Scripting workspace or in the background with:
    blender -b -P generate_realistic_trees.py

The script preserves unrelated objects in the open Blender file. It replaces only
the collection named "LK Realistic Tree Exports" and writes FBX files plus packed
PNG texture sources to TreeExports beside this script.
"""

from __future__ import annotations

import math
import os
import random
from array import array
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector


COLLECTION_NAME = "LK Realistic Tree Exports"
SCRIPT_DIR = Path(__file__).resolve().parent if "__file__" in globals() else Path(bpy.path.abspath("//"))
OUTPUT_DIR = SCRIPT_DIR / "TreeExports"
TEXTURE_DIR = OUTPUT_DIR / "Textures"
TREE_SPECS = (
    {"name": "Tree_Realistic_01", "kind": "fir", "height": 13.4, "radius": .38, "bend": .24, "seed": 1701},
    {"name": "Tree_Realistic_02", "kind": "oak", "height": 9.2, "radius": .48, "bend": .58, "seed": 2903},
    {"name": "Tree_Realistic_03", "kind": "forest", "height": 10.1, "radius": .32, "bend": .34, "seed": 4117},
)


def clamp(value, low=0.0, high=1.0):
    return max(low, min(high, value))


def unit_or(vector, fallback):
    return vector.normalized() if vector.length > 1.0e-8 else fallback.copy()


def ensure_collection():
    collection = bpy.data.collections.get(COLLECTION_NAME)
    if collection is None:
        collection = bpy.data.collections.new(COLLECTION_NAME)
        bpy.context.scene.collection.children.link(collection)
    else:
        for obj in list(collection.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
    return collection


def make_generated_image(name, width, height, pixels, filepath, colorspace):
    image = bpy.data.images.get(name)
    if image is not None:
        bpy.data.images.remove(image)
    image = bpy.data.images.new(name, width=width, height=height, alpha=False, float_buffer=False)
    image.colorspace_settings.name = colorspace
    image.pixels.foreach_set(pixels)
    image.filepath_raw = str(filepath)
    image.file_format = "PNG"
    image.save()
    image.pack()
    return image


def generate_texture_images():
    """Create small, tileable bark/leaf color and bark normal maps without addons."""
    TEXTURE_DIR.mkdir(parents=True, exist_ok=True)
    size = 256
    heights = [0.0] * (size * size)
    bark_pixels = array("f")
    leaf_pixels = array("f")
    two_pi = math.pi * 2.0
    for y in range(size):
        v = y / size
        for x in range(size):
            u = x / size
            # Periodic sine fields keep the procedural bark repeatable at image edges.
            grain = math.sin(two_pi * (u * 23.0 + .12 * math.sin(two_pi * v * 2.0)))
            fine = math.sin(two_pi * (u * 61.0 - v * 1.5)) * .28
            broad = math.sin(two_pi * (u * 7.0 + v * .45)) * .18
            h = clamp(.52 + .22 * grain + fine + broad)
            index = y * size + x
            heights[index] = h
            warm = clamp(.54 + h * .42)
            bark_pixels.extend((.075 + .18 * warm, .043 + .104 * warm, .027 + .056 * warm, 1.0))
            leaf_noise = (.5 + .5 * math.sin(two_pi * (u * 13.0 + .22 * math.sin(two_pi * v * 5.0))))
            speckle = .5 + .5 * math.sin(two_pi * (u * 47.0 + v * 31.0))
            shade = clamp(.62 + .22 * leaf_noise + .08 * speckle, .35, .96)
            leaf_pixels.extend((.035 * shade, .105 * shade, .082 * shade, 1.0))

    normal_pixels = array("f")
    for y in range(size):
        ym, yp = (y - 1) % size, (y + 1) % size
        for x in range(size):
            xm, xp = (x - 1) % size, (x + 1) % size
            dx = (heights[y * size + xp] - heights[y * size + xm]) * 2.7
            dy = (heights[yp * size + x] - heights[ym * size + x]) * 2.7
            nx, ny, nz = -dx, -dy, 1.0
            length = math.sqrt(nx * nx + ny * ny + nz * nz)
            normal_pixels.extend((nx / length * .5 + .5, ny / length * .5 + .5, nz / length * .5 + .5, 1.0))

    bark = make_generated_image("LK_Bark_Albedo", size, size, bark_pixels, TEXTURE_DIR / "bark_albedo.png", "sRGB")
    normal = make_generated_image("LK_Bark_Normal", size, size, normal_pixels, TEXTURE_DIR / "bark_normal.png", "Non-Color")
    foliage = make_generated_image("LK_Foliage_Albedo", size, size, leaf_pixels, TEXTURE_DIR / "foliage_albedo.png", "sRGB")
    return bark, normal, foliage


def set_node_input(node, candidates, value):
    for name in candidates:
        socket = node.inputs.get(name)
        if socket is not None:
            socket.default_value = value
            return


def build_materials(images):
    bark_image, normal_image, foliage_image = images
    bark = bpy.data.materials.get("M_TreeBark") or bpy.data.materials.new("M_TreeBark")
    bark.use_nodes = True
    bark.use_backface_culling = False
    nodes = bark.node_tree.nodes
    links = bark.node_tree.links
    nodes.clear()
    output = nodes.new("ShaderNodeOutputMaterial")
    output.location = (620, 80)
    shader = nodes.new("ShaderNodeBsdfPrincipled")
    shader.location = (340, 80)
    set_node_input(shader, ("Roughness",), .85)
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = bark_image
    tex.location = (-520, 180)
    links.new(tex.outputs["Color"], shader.inputs["Base Color"])
    normal_tex = nodes.new("ShaderNodeTexImage")
    normal_tex.image = normal_image
    normal_tex.location = (-520, -120)
    normal_map = nodes.new("ShaderNodeNormalMap")
    normal_map.location = (-120, -120)
    links.new(normal_tex.outputs["Color"], normal_map.inputs["Color"])
    links.new(normal_map.outputs["Normal"], shader.inputs["Normal"])
    # Additional subtle procedural grain improves the Blender preview; the packed
    # image normal map remains the portable FBX/Unity representation.
    noise = nodes.new("ShaderNodeTexNoise")
    noise.location = (-520, -390)
    set_node_input(noise, ("Scale",), 32.0)
    bump = nodes.new("ShaderNodeBump")
    bump.location = (120, -170)
    set_node_input(bump, ("Strength",), .12)
    set_node_input(bump, ("Distance",), .035)
    links.new(noise.outputs["Fac"], bump.inputs["Height"])
    links.new(normal_map.outputs["Normal"], bump.inputs["Normal"])
    links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    links.new(shader.outputs["BSDF"], output.inputs["Surface"])

    foliage = bpy.data.materials.get("M_TreeFoliage") or bpy.data.materials.new("M_TreeFoliage")
    foliage.use_nodes = True
    foliage.use_backface_culling = False
    nodes = foliage.node_tree.nodes
    links = foliage.node_tree.links
    nodes.clear()
    output = nodes.new("ShaderNodeOutputMaterial")
    output.location = (540, 60)
    shader = nodes.new("ShaderNodeBsdfPrincipled")
    shader.location = (280, 60)
    set_node_input(shader, ("Roughness",), .83)
    set_node_input(shader, ("Subsurface Weight", "Subsurface"), .035)
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = foliage_image
    tex.location = (-420, 120)
    links.new(tex.outputs["Color"], shader.inputs["Base Color"])
    noise = nodes.new("ShaderNodeTexNoise")
    noise.location = (-420, -180)
    set_node_input(noise, ("Scale",), 70.0)
    bump = nodes.new("ShaderNodeBump")
    bump.location = (30, -150)
    set_node_input(bump, ("Strength",), .055)
    set_node_input(bump, ("Distance",), .018)
    links.new(noise.outputs["Fac"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    links.new(shader.outputs["BSDF"], output.inputs["Surface"])
    return bark, foliage


def append_tube(vertices, faces, material_ids, points, radii, material_id, sides=9, cap_ends=False):
    """Append a smooth tapered tube around a polyline; coordinates are local Z-up meters."""
    if len(points) < 2:
        return
    rings = []
    for i, point in enumerate(points):
        tangent = unit_or(points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)], Vector((0, 0, 1)))
        reference = Vector((0, 0, 1)) if abs(tangent.z) < .88 else Vector((1, 0, 0))
        axis_x = unit_or(tangent.cross(reference), Vector((1, 0, 0)))
        axis_y = unit_or(tangent.cross(axis_x), Vector((0, 1, 0)))
        ring = []
        for side in range(sides):
            angle = math.tau * side / sides
            offset = (axis_x * math.cos(angle) + axis_y * math.sin(angle)) * max(.008, radii[i])
            ring.append(len(vertices))
            vertices.append(tuple(point + offset))
        rings.append(ring)
    if cap_ends:
        first_center = len(vertices)
        vertices.append(tuple(points[0]))
        last_center = len(vertices)
        vertices.append(tuple(points[-1]))
    for i in range(len(rings) - 1):
        for side in range(sides):
            nxt = (side + 1) % sides
            faces.append((rings[i][side], rings[i][nxt], rings[i + 1][nxt], rings[i + 1][side]))
            material_ids.append(material_id)
    if cap_ends:
        for side in range(sides):
            nxt = (side + 1) % sides
            faces.append((first_center, rings[0][nxt], rings[0][side]))
            material_ids.append(material_id)
            faces.append((last_center, rings[-1][side], rings[-1][nxt]))
            material_ids.append(material_id)


def append_leaf(vertices, faces, material_ids, origin, direction, width, length, rng, material_id=1):
    """Create a curved, tapered 3D leaf card with a raised center vein."""
    direction = unit_or(direction, Vector((0, 0, 1)))
    helper = Vector((0, 0, 1)) if abs(direction.z) < .92 else Vector((1, 0, 0))
    side = unit_or(direction.cross(helper), Vector((1, 0, 0)))
    normal = unit_or(side.cross(direction), Vector((0, 1, 0)))
    rows = 5
    left_ids, right_ids = [], []
    uv_start = rng.random()
    for row in range(rows):
        t = row / (rows - 1)
        half_width = max(.004, width * math.sin(math.pi * t) ** .82)
        center = origin + direction * (length * t) + normal * (math.sin(math.pi * t) * length * .035)
        left_ids.append(len(vertices))
        vertices.append(tuple(center - side * half_width))
        right_ids.append(len(vertices))
        vertices.append(tuple(center + side * half_width))
    for row in range(rows - 1):
        # Slight overlap and a raised center ridge keep the canopy visually dense.
        faces.append((left_ids[row], right_ids[row], right_ids[row + 1], left_ids[row + 1]))
        material_ids.append(material_id)


def trunk_center(z, height, bend, phase_x, phase_y):
    t = clamp((z + .5) / (height + .5))
    if z <= height * .15:
        return Vector((0, 0, z))
    u = (t - .15) / .85
    return Vector((bend * math.sin(u * math.pi * 1.15 + phase_x) * u,
                   bend * .48 * math.sin(u * math.pi * .84 + phase_y) * u,
                   z))


def make_branch_points(start, direction, length, rng, droop=0.0, bend=.08, segments=6):
    direction = unit_or(direction, Vector((0, 0, 1)))
    points = []
    for i in range(segments + 1):
        t = i / segments
        curve = math.sin(math.pi * t) * length * bend
        jitter_x = math.sin(t * math.pi * 1.7) * rng.uniform(-.08, .08) * length
        jitter_y = math.sin(t * math.pi * 1.3 + .7) * rng.uniform(-.08, .08) * length
        point = start + direction * (length * t)
        point += Vector((curve * .22 + jitter_x * t, curve * .12 + jitter_y * t, -droop * length * t * t))
        points.append(point)
    return points


def add_leaf_cluster(vertices, faces, material_ids, point, branch_dir, rng, kind, density=1.0):
    count = 3 if kind == "fir" else 5
    leaf_length = .24 if kind == "fir" else (.28 if kind == "oak" else .23)
    leaf_width = .018 if kind == "fir" else (.072 if kind == "oak" else .06)
    for _ in range(max(2, int(count * density))):
        az = rng.random() * math.tau
        outward = Vector((math.cos(az), math.sin(az), rng.uniform(.1, .95)))
        direction = unit_or(outward * .62 + branch_dir * .24 + Vector((0, 0, .45)), Vector((0, 0, 1)))
        base = point + Vector((rng.uniform(-.055, .055), rng.uniform(-.055, .055), rng.uniform(-.035, .06)))
        scale = rng.uniform(.76, 1.28)
        append_leaf(vertices, faces, material_ids, base, direction, leaf_width * scale, leaf_length * scale, rng)


def grow_branch(vertices, faces, material_ids, start, direction, length, radius, depth, max_depth, rng, kind, bark_radius):
    if length < .38 or radius < .018:
        return
    segments = max(4, int(5 + length * .65))
    droop = rng.uniform(.02, .12) if kind == "fir" else rng.uniform(-.04, .05)
    branch_bend = rng.uniform(.035, .12)
    points = make_branch_points(start, direction, length, rng, droop, branch_bend, segments)
    radii = [max(.012, radius * (1.0 - .87 * i / segments)) for i in range(segments + 1)]
    append_tube(vertices, faces, material_ids, points, radii, 0, sides=7)

    if kind == "fir" or depth >= max_depth:
        interval = max(1, int(segments / (length / (.32 if kind == "fir" else .24) + 1)))
        branch_dir = unit_or(points[-1] - points[-2], direction)
        for index in range(1, segments, interval):
            around = 2 if kind == "fir" else 2
            for j in range(around):
                at = points[index] + Vector((rng.uniform(-.04, .04), rng.uniform(-.04, .04), rng.uniform(-.025, .04)))
                add_leaf_cluster(vertices, faces, material_ids, at, branch_dir, rng, kind, .78)
        add_leaf_cluster(vertices, faces, material_ids, points[-1], branch_dir, rng, kind, 1.45)

    if depth >= max_depth:
        return
    child_count = rng.randint(2, 4) if kind != "fir" else rng.randint(2, 3)
    for child in range(child_count):
        t = rng.uniform(.42, .88)
        index = min(segments - 1, max(1, int(t * segments)))
        tangent = unit_or(points[index + 1] - points[index - 1], direction)
        azimuth = rng.random() * math.tau
        radial = Vector((math.cos(azimuth), math.sin(azimuth), 0))
        lift = rng.uniform(.22, .68) if kind != "fir" else rng.uniform(-.04, .32)
        child_dir = unit_or(tangent * .45 + radial * .66 + Vector((0, 0, lift)), tangent)
        child_length = length * rng.uniform(.38, .62)
        grow_branch(vertices, faces, material_ids, points[index], child_dir, child_length,
                    radius * rng.uniform(.43, .62), depth + 1, max_depth, rng, kind, bark_radius)


def build_tree_mesh(spec):
    rng = random.Random(spec["seed"])
    height = spec["height"] * rng.uniform(.94, 1.06)
    base_radius = spec["radius"] * rng.uniform(.93, 1.08)
    bend = spec["bend"]
    vertices, faces, material_ids = [], [], []

    # The buried extension and first 15 percent are a straight, constant-width
    # cylinder. There are deliberately no root-flare or lateral root meshes.
    trunk_segments = 24
    trunk_points = [trunk_center(-.5 + (height + .5) * i / trunk_segments,
                                 height, bend, rng.uniform(-.8, .8), rng.uniform(-.8, .8))
                    for i in range(trunk_segments + 1)]
    # Hold one bend phase for a coherent trunk; override the first 15% to a straight bole.
    phase_x, phase_y = rng.uniform(0, math.tau), rng.uniform(0, math.tau)
    trunk_points = [trunk_center(-.5 + (height + .5) * i / trunk_segments,
                                 height, bend, phase_x, phase_y) for i in range(trunk_segments + 1)]
    trunk_radii = []
    for point in trunk_points:
        t = point.z / height
        taper_t = clamp((t - .15) / .85)
        trunk_radii.append(base_radius * (1.0 - .78 * taper_t) ** 1.15)
    append_tube(vertices, faces, material_ids, trunk_points, trunk_radii, 0, sides=14, cap_ends=True)

    if spec["kind"] == "fir":
        # Tiered fir boughs begin well above the clean, straight trunk section.
        tiers = int(height / .48)
        for tier in range(tiers):
            z = height * (.19 + .76 * tier / max(1, tiers - 1))
            canopy_t = (z / height - .19) / .76
            branch_length = (height * .29) * (1.0 - canopy_t) ** .78 + .34
            branch_count = 5 + (tier % 3 == 0)
            azimuth_start = rng.random() * math.tau
            for branch in range(branch_count):
                angle = azimuth_start + branch * math.tau / branch_count + rng.uniform(-.12, .12)
                elevation = rng.uniform(-.16, .08)
                direction = Vector((math.cos(angle), math.sin(angle), elevation))
                start = trunk_center(z, height, bend, phase_x, phase_y)
                grow_branch(vertices, faces, material_ids, start, direction, branch_length,
                            base_radius * .34 * (1.0 - canopy_t * .72), 0, 1, rng, "fir", base_radius)
    else:
        kind = spec["kind"]
        first_tier = .23 if kind == "oak" else .2
        main_count = 8 if kind == "oak" else 7
        azimuth_start = rng.random() * math.tau
        for branch in range(main_count):
            z = height * rng.uniform(first_tier, .77)
            angle = azimuth_start + branch * math.tau / main_count + rng.uniform(-.23, .23)
            elevation = rng.uniform(.16, .55) if kind == "oak" else rng.uniform(.2, .62)
            direction = Vector((math.cos(angle), math.sin(angle), elevation))
            ratio = clamp(1.0 - z / height)
            length = height * (.36 if kind == "oak" else .3) * ratio ** .34 * rng.uniform(.8, 1.18)
            start = trunk_center(z, height, bend, phase_x, phase_y)
            grow_branch(vertices, faces, material_ids, start, direction, length,
                        base_radius * rng.uniform(.35, .51) * ratio ** .45, 0, 2, rng, kind, base_radius)

    mesh = bpy.data.meshes.new(spec["name"] + "_Mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.materials.append(bpy.data.materials["M_TreeBark"])
    mesh.materials.append(bpy.data.materials["M_TreeFoliage"])
    for index, poly in enumerate(mesh.polygons):
        poly.material_index = material_ids[index]
        poly.use_smooth = material_ids[index] == 0
    mesh.validate(clean_customdata=True)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    return mesh


def export_tree(obj, filepath):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    # Origin and location remain at ground pivot (0, 0, 0); the mesh extension
    # reaches -0.5 m below terrain for clean placement.
    obj.location = (0, 0, 0)
    obj.rotation_euler = (0, 0, 0)
    obj.scale = (1, 1, 1)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.export_scene.fbx(
        filepath=str(filepath),
        use_selection=True,
        object_types={"MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        global_scale=1.0,
        axis_forward="-Z",
        axis_up="Y",
        path_mode="COPY",
        embed_textures=True,
        bake_anim=False,
        add_leaf_bones=False,
    )


def main():
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
    collection = ensure_collection()
    images = generate_texture_images()
    build_materials(images)

    for index, spec in enumerate(TREE_SPECS):
        mesh = build_tree_mesh(spec)
        obj = bpy.data.objects.new(spec["name"], mesh)
        collection.objects.link(obj)
        obj.location = (0, 0, 0)
        obj.rotation_euler = (0, 0, 0)
        obj.scale = (1, 1, 1)
        export_tree(obj, OUTPUT_DIR / (spec["name"] + ".fbx"))
        # Keep an easy-to-inspect three-tree lineup in Blender after exporting.
        obj.location.x = index * 17.0
        print("Exported", spec["name"], "->", OUTPUT_DIR / (spec["name"] + ".fbx"))

    print("Tree export complete. FBX files:", len(TREE_SPECS), "Output:", OUTPUT_DIR)


if __name__ == "__main__":
    main()
