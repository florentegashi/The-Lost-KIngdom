"""
The Lost Kingdom - procedural forest tree generator for Blender (2.93 - 4.x).

  blender -b -P blender_trees.py -- --tex ./textures --out ./TreesOut [--variants 3]

7 species x N variants, each with LOD0/LOD1/LOD2, bark + alpha-cutout materials, root flare.
One FBX per tree. Meshes named <Tree>_LOD0/_LOD1/_LOD2 under one parent => Unity auto-creates a LODGroup.
Geometry core is plain Python (no bpy) so it can be tested outside Blender.
"""
import math, os, random, sys

def v_add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def v_sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def v_mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def v_dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def v_cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def v_len(a): return math.sqrt(v_dot(a, a))
def v_norm(a):
    l = v_len(a)
    return (0.0, 0.0, 1.0) if l < 1e-9 else (a[0] / l, a[1] / l, a[2] / l)
def rand_unit(r): return v_norm((r.gauss(0, 1), r.gauss(0, 1), r.gauss(0, 1)))
def perp_frame(d):
    ref = (0, 0, 1) if abs(d[2]) < 0.9 else (1, 0, 0)
    a = v_norm(v_cross(d, ref)); return a, v_cross(d, a)

BARK, LEAF = 0, 1

class Mesh:
    def __init__(self): self.verts, self.faces, self.uvs, self.mats = [], [], [], []
    def vert(self, p): self.verts.append(p); return len(self.verts) - 1
    def face(self, ids, uv, mat): self.faces.append(tuple(ids)); self.uvs.append(uv); self.mats.append(mat)
    def tris(self): return sum(len(f) - 2 for f in self.faces)

def add_tube(m, pts, radii, sides, tile=1.0):
    n = len(pts); tans = [v_norm(v_sub(pts[min(i + 1, n - 1)], pts[max(i - 1, 0)])) for i in range(n)]
    a, _ = perp_frame(tans[0]); dist = [0.0]
    for i in range(1, n): dist.append(dist[-1] + v_len(v_sub(pts[i], pts[i - 1])))
    tu = max(1, round(2 * math.pi * radii[0] / tile)); rings = []
    for i in range(n):
        t = tans[i]; a = v_norm(v_sub(a, v_mul(t, v_dot(a, t)))); b = v_cross(t, a)
        rings.append([m.vert(v_add(pts[i], v_add(v_mul(a, math.cos(2 * math.pi * k / sides) * radii[i]),
                                                 v_mul(b, math.sin(2 * math.pi * k / sides) * radii[i]))))
                      for k in range(sides)])
    for i in range(n - 1):
        for k in range(sides):
            j = (k + 1) % sides; u0, u1 = k / sides * tu, (k + 1) / sides * tu
            v0, v1 = dist[i] / tile, dist[i + 1] / tile
            m.face([rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]],
                   [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], BARK)
    tip = m.vert(v_add(pts[-1], v_mul(tans[-1], max(radii[-1], 0.01))))
    for k in range(sides):
        j = (k + 1) % sides
        m.face([rings[-1][k], rings[-1][j], tip], [(k / sides * tu, dist[-1] / tile), ((k + 1) / sides * tu, dist[-1] / tile), (0.5 * tu, dist[-1] / tile + 0.2)], BARK)

def add_card(m, r, base, up, w, h):
    """Two crossed alpha-cutout quads (leaf/needle sprig) rooted at `base`, pointing along `up`."""
    up = v_norm(up); side = v_cross(up, rand_unit(r))
    side = v_norm(side) if v_len(side) > 1e-4 else (1.0, 0.0, 0.0)
    for s in (side, v_cross(up, side)):
        p0 = v_sub(base, v_mul(s, w / 2)); p1 = v_add(base, v_mul(s, w / 2))
        ids = [m.vert(p) for p in (p0, p1, v_add(p1, v_mul(up, h)), v_add(p0, v_mul(up, h)))]
        m.face(ids, [(0, 0), (1, 0), (1, 1), (0, 1)], LEAF)

def make_path(start, d, length, segs, bend, gravity, r):
    pts = [start]; d = v_norm(d); step = length / segs
    for _ in range(segs):
        d = v_norm(v_add(d, (r.uniform(-bend, bend), r.uniform(-bend, bend), r.uniform(-bend, bend) + gravity)))
        pts.append(v_add(pts[-1], v_mul(d, step)))
    return pts

def crown_profile(kind, u):
    if kind == 'cone': return 1.0 - 0.95 * u
    if kind == 'oval': return 0.45 + 0.55 * math.sin(math.pi * (0.05 + 0.9 * u))
    return 0.55 + 0.45 * math.sin(math.pi * (0.1 + 0.8 * u))

DEFAULT = dict(height=8, radius=0.3, taper=0.85, flare=1.0, sides=10, trunk_segs=10, trunk_bend=0.05,
    roots=5, levels=2, children=[10, 4], child_start=0.4, profile='round', branch_len=3.0, branch_angle=50,
    angle_jitter=12, len_ratio=0.5, rad_ratio=0.55, seg_per_branch=5, bend=0.12, gravity=0.0,
    leaf_size=0.9, leaf_aspect=1.0, leaf_per_tip=4, leaf_along=0, leaf_anchor=0.3, bark_tile=1.0)

SPECIES = {
 'Pine':    dict(height=15, radius=0.30, taper=0.8, flare=0.6, trunk_bend=0.08, children=[22, 3], child_start=0.5,
                 profile='cone', branch_len=3.0, branch_angle=80, len_ratio=0.45, gravity=0.02, leaf_size=0.9,
                 leaf_aspect=1.2, leaf_per_tip=3, leaf_along=1, leaf_anchor=0.1,
                 bark='bark_pine', leaves=['needle_b', 'needle_a', 'needle_b']),
 'Spruce':  dict(height=12, radius=0.25, taper=0.9, flare=0.8, children=[46, 5], child_start=0.10, profile='cone',
                 branch_len=3.1, branch_angle=85, len_ratio=0.35, gravity=-0.05, leaf_size=0.7, leaf_aspect=1.3,
                 leaf_per_tip=3, leaf_along=1, leaf_anchor=0.1,
                 bark='bark_spruce', leaves=['needle_a', 'needle_a', 'needle_b']),
 'Oak':     dict(height=7, radius=0.50, taper=0.6, flare=1.6, trunk_bend=0.12, levels=3, children=[7, 5, 4],
                 child_start=0.38, profile='round', branch_len=5.0, branch_angle=55, angle_jitter=18, len_ratio=0.55,
                 rad_ratio=0.6, gravity=0.03, bend=0.2, leaf_size=0.8, leaf_per_tip=5, leaf_anchor=0.4,
                 bark='bark_oak', leaves=['leaf_broad_b', 'leaf_broad_a', 'leaf_broad_b']),
 'Beech':   dict(height=10, radius=0.30, taper=0.75, levels=3, children=[10, 5, 3], child_start=0.35, profile='oval',
                 branch_len=3.5, branch_angle=42, len_ratio=0.55, gravity=0.05, leaf_size=0.75, leaf_per_tip=5,
                 bark='bark_beech', leaves=['leaf_broad_a', 'leaf_broad_c', 'leaf_broad_a']),
 'Birch':   dict(height=12, radius=0.13, taper=0.85, flare=0.5, trunk_bend=0.10, children=[12, 4], child_start=0.30,
                 profile='oval', branch_len=2.0, branch_angle=35, len_ratio=0.5, gravity=-0.02, sides=8,
                 leaf_size=0.55, leaf_per_tip=4, leaf_along=1, bark='bark_birch',
                 leaves=['leaf_broad_c', 'leaf_broad_a', 'leaf_broad_c']),
 'Young':   dict(height=3.2, radius=0.05, taper=0.7, flare=0.2, roots=0, sides=7, trunk_segs=6, children=[9, 3],
                 child_start=0.25, profile='round', branch_len=1.2, branch_angle=48, leaf_size=0.45, leaf_per_tip=3,
                 bark='bark_young', leaves=['leaf_broad_a', 'leaf_broad_c', 'leaf_broad_b']),
 'WideCanopy': dict(height=6, radius=0.60, taper=0.5, flare=1.8, trunk_bend=0.10, levels=3, children=[6, 6, 5],
                 child_start=0.35, profile='round', branch_len=4.6, branch_angle=68, len_ratio=0.5, gravity=0.0,
                 bend=0.18, leaf_size=1.0, leaf_per_tip=6, leaf_anchor=0.4,
                 bark='bark_oak', leaves=['leaf_broad_b', 'leaf_broad_c', 'leaf_broad_a']),
}

def build_tree(spec, seed, lod=0):
    spec = {**DEFAULT, **spec}; r = random.Random(seed)
    H = spec['height'] * r.uniform(0.88, 1.15); R = spec['radius'] * r.uniform(0.85, 1.2) * (H / spec['height']) ** 0.5
    scale = (H / spec['height']) ** 0.8
    levels = max(1, spec['levels'] - lod); cnt_mul = (1.0, 0.75, 0.6)[lod]; seg_mul = (1.0, 0.6, 0.4)[lod]
    leaf_mul = (1.0, 0.5, 0.22)[lod]; leaf_scale = (1.0, 1.35, 2.1)[lod]
    base_sides = (spec['sides'], max(5, spec['sides'] // 2), 4)[lod]
    m = Mesh()
    sides_at = lambda lvl: max(4, base_sides - 3 * lvl)

    def leaves(pts, level):
        d_end = v_norm(v_sub(pts[-1], pts[-2])); size = spec['leaf_size'] * leaf_scale
        for _ in range(max(1, round(spec['leaf_per_tip'] * leaf_mul))):
            up = v_norm(v_add(d_end, v_mul(rand_unit(r), 0.9))); s = size * r.uniform(0.8, 1.2)
            h = s * spec['leaf_aspect']
            add_card(m, r, v_sub(pts[-1], v_mul(up, h * spec['leaf_anchor'])), up, s, h)
        if spec['leaf_along'] > 0:
            for i in range(1, len(pts) - 1, 1 if lod == 0 else 2):
                d = v_norm(v_sub(pts[i + 1], pts[i - 1]))
                for _ in range(max(1, round(spec['leaf_along'] * leaf_mul))):
                    out = v_cross(d, rand_unit(r)); out = v_norm(v_add(v_norm(out), v_mul(d, 0.5)))
                    out = v_norm(v_add(out, (0, 0, -0.25 if spec['gravity'] < 0 else 0.1)))
                    s = size * r.uniform(0.7, 1.1); add_card(m, r, pts[i], out, s, s * spec['leaf_aspect'])

    def grow(start, d, length, r0, level):
        segs = max(2, round(spec['seg_per_branch'] * seg_mul))
        pts = make_path(start, d, length, segs, spec['bend'], spec['gravity'], r)
        last = level >= levels
        radii = [max(0.008, r0 * (1 - (0.8 if last else 0.7) * i / segs)) for i in range(segs + 1)]
        add_tube(m, pts, radii, sides_at(level), spec['bark_tile'])
        if last: leaves(pts, level); return
        for k in range(max(1, round(spec['children'][level] * cnt_mul))):
            t = r.uniform(0.25, 0.95); i = min(segs - 1, int(t * segs))
            dd = v_norm(v_sub(pts[i + 1], pts[i])); a, b = perp_frame(dd)
            th = math.radians(spec['branch_angle'] + r.uniform(-1, 1) * spec['angle_jitter']); ph = r.uniform(0, 2 * math.pi)
            cd = v_add(v_mul(dd, math.cos(th)), v_mul(v_add(v_mul(a, math.cos(ph)), v_mul(b, math.sin(ph))), math.sin(th)))
            grow(v_sub(pts[i], v_mul(cd, radii[i] * 0.6)), cd, length * spec['len_ratio'] * r.uniform(0.7, 1.1),
                 radii[i] * spec['rad_ratio'], level + 1)

    segs = max(4, round(spec['trunk_segs'] * seg_mul)); tl = H + 0.25
    lean = (r.uniform(-0.06, 0.06), r.uniform(-0.06, 0.06), 1.0)
    trunk = make_path((0, 0, -0.25), lean, tl, segs, spec['trunk_bend'], 0.0, r)
    radii = [max(0.01, R * (1 - spec['taper'] * (i / segs) ** 0.8) *
             (1 + spec['flare'] * math.exp(-max(trunk[i][2], 0) / 0.6))) for i in range(segs + 1)]
    add_tube(m, trunk, radii, base_sides, spec['bark_tile'])
    nb = max(1, round(spec['children'][0] * cnt_mul)); az0 = r.uniform(0, 6.28)
    for k in range(nb):
        t = spec['child_start'] + (0.97 - spec['child_start']) * (k + r.uniform(0.2, 0.8)) / nb
        u = (t - spec['child_start']) / (0.97 - spec['child_start']); i = min(segs - 1, int(t * segs))
        dd = v_norm(v_sub(trunk[i + 1], trunk[i])); a, b = perp_frame(dd)
        ph = az0 + k * 2.39996 + r.uniform(-0.3, 0.3)         # golden-angle spiral
        th = math.radians(spec['branch_angle'] + r.uniform(-1, 1) * spec['angle_jitter'])
        cd = v_add(v_mul(dd, math.cos(th)), v_mul(v_add(v_mul(a, math.cos(ph)), v_mul(b, math.sin(ph))), math.sin(th)))
        blen = spec['branch_len'] * crown_profile(spec['profile'], u) * r.uniform(0.8, 1.15) * scale
        grow(v_sub(trunk[i], v_mul(cd, radii[i] * 0.6)), cd, blen, radii[i] * 0.5, 1)
    if lod < 2:
        for k in range(spec['roots']):
            ph = 2 * math.pi * k / spec['roots'] + r.uniform(-0.4, 0.4); d = (math.cos(ph), math.sin(ph), -0.3)
            pts = make_path((0, 0, 0.12 * R + 0.1), d, R * r.uniform(3, 5), 4, 0.1, -0.1, r)
            add_tube(m, pts, [R * 0.6 * (1 - 0.8 * i / 4) + 0.01 for i in range(5)], 6 if lod == 0 else 4, spec['bark_tile'])
    return m

def tree_list(variants):
    return [(f"{sp}_{chr(65 + v)}", sp, v, sum(map(ord, sp)) * 131 + v * 7919)
            for sp in SPECIES for v in range(variants)]

def jitter_spec(spec, v):
    s = dict(spec); rr = random.Random(v * 99 + 5)
    s['branch_angle'] = s.get('branch_angle', 50) + rr.uniform(-8, 8)
    s['branch_len'] = s.get('branch_len', 3) * rr.uniform(0.85, 1.2)
    s['trunk_bend'] = s.get('trunk_bend', 0.05) * rr.uniform(0.6, 1.8)
    s['leaf_per_tip'] = max(2, s.get('leaf_per_tip', 4) + rr.choice((-1, 0, 1)))
    s['children'] = [max(2, round(c * rr.uniform(0.8, 1.25))) for c in s.get('children', DEFAULT['children'])]
    s['leaf'] = spec['leaves'][v % len(spec['leaves'])]
    return s

# ------------------------------------------------------------------ Blender side
def _args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    g = lambda k, d: a[a.index(k) + 1] if k in a else d
    here = os.path.dirname(os.path.abspath(__file__)) if '__file__' in globals() else os.getcwd()
    return g('--tex', os.path.join(here, 'textures')), g('--out', os.path.join(here, 'TreesOut')), int(g('--variants', '3'))

def main():
    import bpy
    tex_dir, out_dir, variants = _args(); os.makedirs(out_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats = {}

    def image(name, nc=False):
        img = bpy.data.images.load(os.path.join(tex_dir, name))
        if nc: img.colorspace_settings.name = 'Non-Color'
        return img

    def material(key, albedo, normal=None, cutout=False, rough=0.9):
        if key in mats: return mats[key]
        mt = bpy.data.materials.new(key); mt.use_nodes = True; nt = mt.node_tree
        bsdf = nt.nodes['Principled BSDF']; bsdf.inputs['Roughness'].default_value = rough
        tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = image(albedo)
        nt.links.new(tx.outputs['Color'], bsdf.inputs['Base Color'])
        if normal:
            nm = nt.nodes.new('ShaderNodeNormalMap'); nx = nt.nodes.new('ShaderNodeTexImage'); nx.image = image(normal, True)
            nt.links.new(nx.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
        if cutout:
            nt.links.new(tx.outputs['Alpha'], bsdf.inputs['Alpha'])
            for prop, val in (('blend_method', 'CLIP'), ('alpha_threshold', 0.5), ('use_backface_culling', False)):
                try: setattr(mt, prop, val)
                except Exception: pass
        mats[key] = mt; return mt

    col = bpy.data.collections.new('Showcase'); bpy.context.scene.collection.children.link(col)
    items = tree_list(variants); cols = 7
    for idx, (name, sp, v, seed) in enumerate(items):
        spec = jitter_spec(SPECIES[sp], v); parent = bpy.data.objects.new(name, None)
        bpy.context.scene.collection.objects.link(parent); lod_objs = []
        bark = material(spec['bark'], spec['bark'] + '_albedo.png', spec['bark'] + '_normal.png')
        leaf = material(spec['leaf'], spec['leaf'] + '.png', cutout=True, rough=0.7)
        for lod in range(3):
            mesh = build_tree(spec, seed, lod); me = bpy.data.meshes.new(f'{name}_LOD{lod}')
            me.from_pydata(mesh.verts, [], mesh.faces); me.update()
            uvl = me.uv_layers.new(name='UVMap'); li = 0
            for fi, poly in enumerate(me.polygons):
                poly.material_index = mesh.mats[fi]; poly.use_smooth = True
                for k, uv in enumerate(mesh.uvs[fi]): uvl.data[li + k].uv = uv
                li += len(mesh.faces[fi])
            me.materials.append(bark); me.materials.append(leaf)
            ob = bpy.data.objects.new(f'{name}_LOD{lod}', me); ob.parent = parent
            bpy.context.scene.collection.objects.link(ob); lod_objs.append(ob)
            print(f'{name}_LOD{lod}: {mesh.tris()} tris')
        bpy.ops.object.select_all(action='DESELECT'); parent.select_set(True)
        for ob in lod_objs: ob.select_set(True)
        bpy.context.view_layer.objects.active = parent
        bpy.ops.export_scene.fbx(filepath=os.path.join(out_dir, f'{name}.fbx'), use_selection=True,
                                 path_mode='COPY', embed_textures=True, add_leaf_bones=False)
        show = bpy.data.objects.new(name, lod_objs[0].data)
        show.location = ((idx % cols) * 14, (idx // cols) * 14, 0); col.objects.link(show)
        for ob in lod_objs: bpy.data.objects.remove(ob)
        bpy.data.objects.remove(parent)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out_dir, 'forest_showcase.blend'))
    print('Done:', len(items), 'trees ->', out_dir)

if __name__ == '__main__' or 'bpy' in sys.modules:
    try:
        import bpy  # noqa
        main()
    except ImportError: