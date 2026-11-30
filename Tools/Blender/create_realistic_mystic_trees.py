"""Build a clean, original set of realistic forest trees for The Lost Kingdom.

Run with Blender 5.x in background mode. Geometry is generated from branch,
twig and individual leaf/needle meshes; no existing project tree mesh is read.
"""
import bpy
import math
import os
import random
from mathutils import Vector, Matrix

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Art", "Trees")
FBX_DIR = os.path.join(OUT, "FBX")
TEX_DIR = os.path.join(OUT, "Textures")
BLEND_DIR = os.path.join(ROOT, "Tools", "Blender", "TreesSource")
os.makedirs(FBX_DIR, exist_ok=True)
os.makedirs(TEX_DIR, exist_ok=True)
os.makedirs(BLEND_DIR, exist_ok=True)

try:
    import numpy as np
except ImportError:
    np = None

def make_texture_maps():
    """Write seamless-looking bark, leaf and conifer maps with no third-party assets."""
    if np is None:
        print("NumPy unavailable in Blender; texture maps will be skipped")
        return
    rng = np.random.default_rng(58731)
    h, w = 768, 768
    x = np.arange(w, dtype=np.float32)[None, :] / w
    y = np.arange(h, dtype=np.float32)[:, None] / h
    noise = rng.random((h, w), dtype=np.float32)
    streak = (np.sin(x * math.tau * 91 + np.sin(y * math.tau * 7) * 1.7) + 1) * .5
    streak2 = (np.sin(x * math.tau * 227 + np.sin(y * math.tau * 16) * 2.6) + 1) * .5
    broad = (np.sin(x * math.tau * 13 + np.sin(y * math.tau * 3) * 1.2) + 1) * .5
    bark = np.clip(.35 + streak * .25 + streak2 * .12 + broad * .13 + noise * .17, .08, .94)
    # Deep vertical fissures interrupt the narrow grain without making a tiled stripe pattern.
    cracks = np.clip((np.sin(x * math.tau * 39 + noise * 2.3) + 1) * .5, 0, 1) ** 14
    bark = np.clip(bark - cracks * .22, .04, .98)
    bark_rgb = np.stack([bark * 1.02, bark * .83, bark * .60], axis=-1)
    bark_img = bpy.data.images.new("Bark Albedo - original procedural", width=w, height=h, alpha=False)
    bark_img.pixels.foreach_set(np.dstack([bark_rgb, np.ones((h, w), dtype=np.float32)]).astype(np.float32).ravel())
    bark_img.filepath_raw = os.path.join(TEX_DIR, "Bark_Albedo.png"); bark_img.file_format = 'PNG'; bark_img.save()
    gy, gx = np.gradient(bark)
    nx, ny, nz = -gx * 14, -gy * 2.5, np.ones_like(bark)
    length = np.sqrt(nx * nx + ny * ny + nz * nz)
    normal = np.stack([nx / length * .5 + .5, ny / length * .5 + .5, nz / length * .5 + .5], axis=-1)
    normal_img = bpy.data.images.new("Bark Normal - original procedural", width=w, height=h, alpha=False)
    normal_img.colorspace_settings.name = "Non-Color"
    normal_img.pixels.foreach_set(np.dstack([normal, np.ones((h, w), dtype=np.float32)]).astype(np.float32).ravel())
    normal_img.filepath_raw = os.path.join(TEX_DIR, "Bark_Normal.png"); normal_img.file_format = 'PNG'; normal_img.save()
    rough = np.clip(.75 + (noise - .5) * .20 - cracks * .16, .42, .98)
    rough_img = bpy.data.images.new("Bark Roughness - original procedural", width=w, height=h, alpha=False)
    rough_img.pixels.foreach_set(np.dstack([rough, rough, rough, np.ones((h, w), dtype=np.float32)]).astype(np.float32).ravel())
    rough_img.filepath_raw = os.path.join(TEX_DIR, "Bark_Roughness.png"); rough_img.file_format = 'PNG'; rough_img.save()
    for fname, base in (("Leaf_Albedo.png", np.array([.19, .34, .105], dtype=np.float32)),
                        ("Needle_Albedo.png", np.array([.075, .205, .095], dtype=np.float32))):
        size = 512
        r = rng.random((size, size), dtype=np.float32)
        xx = np.arange(size, dtype=np.float32)[None, :] / size
        yy = np.arange(size, dtype=np.float32)[:, None] / size
        patch = (np.sin(xx * math.tau * 17 + np.sin(yy * math.tau * 8)) + 1) * .5
        veins = np.exp(-np.abs(xx - .5) * 45) * .13
        value = np.clip(.68 + patch * .45 + (r - .5) * .17 + veins, .42, 1.22)
        rgb = np.clip(value[..., None] * base, 0, 1)
        img = bpy.data.images.new(fname.replace(".png", ""), width=size, height=size, alpha=False)
        img.pixels.foreach_set(np.dstack([rgb, np.ones((size, size), dtype=np.float32)]).astype(np.float32).ravel())
        img.filepath_raw = os.path.join(TEX_DIR, fname); img.file_format = 'PNG'; img.save()

def load_image(path):
    image = bpy.data.images.load(path, check_existing=True)
    image.filepath = os.path.abspath(path)
    return image

make_texture_maps()

def make_material(name, texture_file, base_color, roughness, normal_file=None):
    mat = bpy.data.materials.new(name); mat.diffuse_color = (*base_color, 1); mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = roughness
    tex = nodes.new("ShaderNodeTexImage"); tex.image = load_image(os.path.join(TEX_DIR, texture_file)); tex.label = texture_file
    links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    if texture_file == "Bark_Albedo.png":
        rough = nodes.new("ShaderNodeTexImage"); rough.image = load_image(os.path.join(TEX_DIR, "Bark_Roughness.png")); rough.image.colorspace_settings.name = "Non-Color"
        links.new(rough.outputs["Color"], bsdf.inputs["Roughness"])
    if normal_file:
        ntex = nodes.new("ShaderNodeTexImage"); ntex.image = load_image(os.path.join(TEX_DIR, normal_file)); ntex.label = normal_file; ntex.image.colorspace_settings.name = "Non-Color"
        normal = nodes.new("ShaderNodeNormalMap"); links.new(ntex.outputs["Color"], normal.inputs["Color"]); links.new(normal.outputs["Normal"], bsdf.inputs["Normal"])
    mat.use_backface_culling = False
    return mat

BARK_MAT = make_material("Bark • fissured brown", "Bark_Albedo.png", (.37, .25, .15), .84, "Bark_Normal.png")
LEAF_MAT = make_material("Foliage • broadleaf green", "Leaf_Albedo.png", (.54, .70, .37), .72)
NEEDLE_MAT = make_material("Foliage • conifer needles", "Needle_Albedo.png", (.30, .52, .31), .78)

class Builder:
    def __init__(self):
        self.v, self.f, self.uv = [], [], []
    def face(self, inds, uvs):
        self.f.append(tuple(inds)); self.uv.extend(uvs)
    def tube(self, points, radii, sides=8):
        points = [Vector(p) for p in points]
        if len(points) < 2: return
        rings = []
        for i, p in enumerate(points):
            tangent = (points[min(i + 1, len(points)-1)] - points[max(i - 1, 0)]).normalized()
            ref = Vector((0, 0, 1)) if abs(tangent.z) < .92 else Vector((0, 1, 0))
            u = tangent.cross(ref).normalized(); v = tangent.cross(u).normalized()
            ring = []
            radius = radii[min(i, len(radii)-1)]
            for j in range(sides):
                a = math.tau * j / sides
                co = p + (u * math.cos(a) + v * math.sin(a)) * radius
                ring.append(len(self.v)); self.v.append(tuple(co))
            rings.append(ring)
        total_len = sum((points[i+1]-points[i]).length for i in range(len(points)-1))
        passed = 0
        for i in range(len(rings)-1):
            seg = (points[i+1]-points[i]).length
            v0 = passed / max(.001,total_len); v1 = (passed+seg) / max(.001,total_len)
            for j in range(sides):
                j1 = (j+1) % sides
                self.face((rings[i][j], rings[i][j1], rings[i+1][j1], rings[i+1][j]),
                          ((j/sides,v0),( (j+1)/sides,v0),((j+1)/sides,v1),(j/sides,v1)))
            passed += seg
    def leaf(self, center, direction, length, width, rng):
        c = Vector(center); d = Vector(direction).normalized()
        ref = Vector((0,0,1)) if abs(d.z) < .86 else Vector((0,1,0))
        side = d.cross(ref).normalized() * width * rng.uniform(.84,1.12)
        bend = ref.cross(d).normalized() * length * rng.uniform(.025,.09)
        base = c - d * length * .48
        tip = c + d * length * .52
        left = c - side
        right = c + side
        ridge = c + bend
        inds = []
        for p in (base,left,ridge,right,tip): inds.append(len(self.v)); self.v.append(tuple(p))
        uv = ((.5,.02),(.04,.48),(.5,.52),(.96,.48),(.5,.98))
        for tri in ((0,1,2),(1,4,2),(4,3,2),(3,0,2)):
            self.face(tuple(inds[k] for k in tri),tuple(uv[k] for k in tri))
    def needle(self, start, direction, length, width):
        s=Vector(start); d=Vector(direction).normalized(); ref=Vector((0,0,1)) if abs(d.z)<.9 else Vector((0,1,0))
        side=d.cross(ref).normalized()*width
        base=s; mid=s+d*length*.56; tip=s+d*length
        inds=[]
        for p in (base,mid+side,mid-side,tip): inds.append(len(self.v)); self.v.append(tuple(p))
        self.face((inds[0],inds[1],inds[3]),((.5,0),(0,.55),(.5,1)))
        self.face((inds[0],inds[3],inds[2]),((.5,0),(.5,1),(1,.55)))
    def object(self,name,material):
        # Author growth along Y, then convert to Blender's Z-up before FBX Y-up export.
        rot=Matrix.Rotation(math.pi/2,4,'X')
        verts=[tuple(rot @ Vector(v)) for v in self.v]
        mesh=bpy.data.meshes.new(name); mesh.from_pydata(verts,[],self.f); mesh.materials.append(material); mesh.update()
        uv=mesh.uv_layers.new(name="UVMap"); uv.data.foreach_set("uv",[v for pair in self.uv for v in pair])
        for p in mesh.polygons: p.use_smooth=True
        ob=bpy.data.objects.new(name,mesh); ASSET_COLLECTION.objects.link(ob)
        return ob

def trunk_path(height, lean_x, lean_y, bend, count=10):
    pts=[]; radii=[]
    for i in range(count+1):
        t=i/count
        pts.append(Vector((lean_x*t*t + math.sin(t*5+bend)*.045*t, height*t, lean_y*t*t + math.cos(t*4+bend)*.035*t)))
        radii.append(max(.018, (1-t)**1.12 * .5 + .012))
    return pts,radii

def branch_path(start, end, radial, lift, rng, steps=7):
    start,end,radial=Vector(start),Vector(end),Vector(radial)
    side=Vector((-radial.z,0,radial.x))
    length=(end-start).length
    bow=side*rng.uniform(-.09,.09)*length
    p1=start+(end-start)*.31+Vector((0,lift*length*.55,0))+bow*.35
    p2=start+(end-start)*.72+Vector((0,lift*length*.88,0))+bow
    pts=[]
    for i in range(steps):
        t=i/(steps-1); q=1-t
        p=start*(q*q*q)+p1*(3*q*q*t)+p2*(3*q*t*t)+end*(t*t*t)
        if i not in (0,steps-1):
            p += Vector((rng.uniform(-.025,.025),rng.uniform(-.015,.015),rng.uniform(-.025,.025)))*length
        pts.append(p)
    return pts

def add_conifer(bark, foliage, cfg, rng, lod=0):
    h,spread,base=cfg["height"],cfg["spread"],cfg["radius"]
    lean_x,lean_z=rng.uniform(-.42,.42),rng.uniform(-.36,.36)
    trunk,rs=trunk_path(h,lean_x,lean_z,rng.random()*6)
    for i,r in enumerate(rs): rs[i]*=base/.5
    bark.tube(trunk,rs,10 if lod==0 else 7)
    layers=cfg["layers"] if lod==0 else max(6,cfg["layers"]//2)
    branches=cfg["arms"] if lod==0 else max(4,cfg["arms"]//2)
    tiers=[]
    for tier in range(layers):
        t=.20 + .75*tier/max(1,layers-1) + rng.uniform(-.018,.018)
        y=h*t; trunk_pt=Vector((lean_x*t*t,y,lean_z*t*t))
        profile=max(.06,((1-t)/.80))**(.72 if cfg["shape"]=="spruce" else .58)
        length=spread*(.22+.78*profile)*rng.uniform(.78,1.18)
        arms=[]
        arm_count=max(4,branches+rng.randint(-2,2))
        for a in range(arm_count):
            ang=math.tau*(a/arm_count)+tier*2.39996+rng.uniform(-.22,.22)
            radial=Vector((math.cos(ang),0,math.sin(ang)))
            start=trunk_pt+radial*base*.38
            out=radial*length
            droop=(.50 if cfg["shape"]=="spruce" else .12)*profile*length
            elbow=start+out*.48+Vector((0,.11*length,0))
            end=start+out+Vector((0,.10*length-droop,0))
            curve=branch_path(start,end,radial,(.10 if cfg["shape"]=="pine" else -.18),rng,7 if lod==0 else 5)
            bark.tube(curve,[base*.28*profile*(1-i/(len(curve)-1))**1.25+.003 for i in range(len(curve))],6 if lod==0 else 5)
            arms.append((start,end,radial,length))
        tiers.append(arms)
    density=1 if lod==0 else .26
    for arms in tiers:
        for start,end,radial,length in arms:
            for k in range(4 if lod==0 else 2):
                t=.28+k*.29+rng.uniform(-.05,.05)
                origin=start.lerp(end,t)
                vertical=Vector((0,rng.uniform(.18,.55),0))
                tang=radial*rng.uniform(.20,.46)+vertical
                tip=origin+tang*length*.48
                twig=branch_path(origin,tip,tang,.22,rng,5)
                bark.tube(twig,[.035*length*(1-i/(len(twig)-1))+.002 for i in range(len(twig))],5)
                count=rng.randint(28,38) if lod==0 else rng.randint(9,14)
                for n in range(count):
                    at=origin.lerp(tip,rng.uniform(.15,1.0))
                    angle=rng.random()*math.tau
                    side=Vector((math.cos(angle),rng.uniform(-.35,.8),math.sin(angle)))
                    direction=(tang.normalized()*rng.uniform(.05,.32)+side*.85+Vector((0,-.08,0))).normalized()
                    foliage.needle(at,direction,rng.uniform(.52,.82)*density,rng.uniform(.035,.058)*density)

def add_broadleaf(bark, foliage, cfg, rng, lod=0):
    h,spread,base=cfg["height"],cfg["spread"],cfg["radius"]
    lean_x,lean_z=rng.uniform(-.38,.38),rng.uniform(-.32,.32)
    trunk,rs=trunk_path(h,lean_x,lean_z,rng.random()*8,12)
    for i,r in enumerate(rs): rs[i]*=base/.5
    bark.tube(trunk,rs,12 if lod==0 else 8)
    if cfg["shape"] in ("oak","wide"):
        for i in range(5):
            a=math.tau*i/5+rng.uniform(-.18,.18); radial=Vector((math.cos(a),0,math.sin(a)))
            bark.tube((Vector((0,.08,0)),radial*base*1.8+Vector((0,.015,0)),radial*base*2.6+Vector((0,.02,0))),
                      (base*.38,base*.20,.012),7)
    tiers=cfg["layers"] if lod==0 else max(4,cfg["layers"]//2)
    arms=cfg["arms"] if lod==0 else max(3,cfg["arms"]//2)
    cluster_centers=[]
    for tier in range(tiers):
        t=.32+.52*tier/max(1,tiers-1)+rng.uniform(-.022,.022)
        trunk_center=Vector((lean_x*t*t,h*t,lean_z*t*t))
        if cfg["shape"]=="column": profile=.42+.58*math.sin((t-.22)*math.pi)
        elif cfg["shape"]=="vase": profile=.50+.68*math.sin((t-.20)*math.pi*.78)
        elif cfg["shape"]=="young": profile=.42+.42*math.sin((t-.15)*math.pi)
        else: profile=.60+.55*math.sin((t-.22)*math.pi)
        branch_len=spread*profile*rng.uniform(.72,1.22)
        arm_count=max(3,arms+rng.randint(-1,2))
        for a in range(arm_count):
            ang=math.tau*(a/arm_count)+tier*2.39996+rng.uniform(-.35,.35)
            radial=Vector((math.cos(ang),0,math.sin(ang)))
            up=Vector((0,rng.uniform(.18,.52),0))
            start=trunk_center+radial*base*.3
            elbow=start+radial*branch_len*.52+up*branch_len*.16
            tip=start+radial*branch_len+up*branch_len*.25
            primary=branch_path(start,tip,radial,rng.uniform(.16,.42),rng,8 if lod==0 else 5)
            bark.tube(primary,[base*.30*max(.25,1-t*.55)*(1-i/(len(primary)-1))**1.2+.003 for i in range(len(primary))],7 if lod==0 else 5)
            second_count=3 if lod==0 else 2
            for s in range(second_count):
                st=elbow.lerp(tip,(s+1)/(second_count+1))
                side_angle=ang + (1 if s%2 else -1)*rng.uniform(.55,1.15)
                side=Vector((math.cos(side_angle),0,math.sin(side_angle)))
                end=st+side*branch_len*rng.uniform(.25,.48)+Vector((0,branch_len*rng.uniform(.05,.34),0))
                twig=branch_path(st,end,side,.24,rng,6 if lod==0 else 4)
                bark.tube(twig,[base*.12*(1-i/(len(twig)-1))+.002 for i in range(len(twig))],5)
                cluster_centers.append((end,radial,profile))
            cluster_centers.append((tip,radial,profile))
    leaves_per=cfg["leaves"] if lod==0 else max(5,cfg["leaves"]//4)
    for center,radial,profile in cluster_centers:
        radius=cfg["cluster"]*rng.uniform(.43,.70)*profile
        for i in range(leaves_per):
            # Ellipsoidal crowns made of individual cupped leaves, with a slight upward bias.
            d=Vector((rng.gauss(0,1),rng.gauss(.48,.7),rng.gauss(0,1))).normalized()
            pos=center+Vector((d.x*radius,d.y*radius*.56,d.z*radius))
            orient=(d+radial*.27+Vector((0,.22,0))).normalized()
            foliage.leaf(pos,orient,rng.uniform(.20,.31),rng.uniform(.065,.105),rng)

TREES = [
 ("ScotsPine_A", "conifer", {"height":15.0,"spread":3.55,"radius":.52,"layers":13,"arms":8,"shape":"pine"}, 18271),
 ("ScotsPine_B", "conifer", {"height":13.1,"spread":3.95,"radius":.48,"layers":11,"arms":9,"shape":"pine"}, 29237),
 ("NorwaySpruce_A", "conifer", {"height":17.4,"spread":3.4,"radius":.57,"layers":16,"arms":9,"shape":"spruce"}, 31013),
 ("NorwaySpruce_B", "conifer", {"height":14.8,"spread":3.15,"radius":.45,"layers":13,"arms":8,"shape":"spruce"}, 39041),
 ("AncientOak_A", "broad", {"height":13.4,"spread":5.9,"radius":.88,"layers":8,"arms":7,"shape":"oak","cluster":1.05,"leaves":43}, 48121),
 ("AncientOak_B", "broad", {"height":11.2,"spread":5.0,"radius":.72,"layers":7,"arms":6,"shape":"oak","cluster":.92,"leaves":39}, 57109),
 ("SilverBirch_A", "broad", {"height":16.8,"spread":3.4,"radius":.38,"layers":8,"arms":6,"shape":"column","cluster":.70,"leaves":36}, 66103),
 ("TallBeech_A", "broad", {"height":18.2,"spread":4.35,"radius":.66,"layers":8,"arms":7,"shape":"column","cluster":.82,"leaves":40}, 75229),
 ("RedMaple_A", "broad", {"height":12.2,"spread":5.45,"radius":.57,"layers":7,"arms":7,"shape":"wide","cluster":.95,"leaves":43}, 84221),
 ("ForestElm_A", "broad", {"height":15.7,"spread":4.9,"radius":.63,"layers":8,"arms":6,"shape":"vase","cluster":.86,"leaves":39}, 93227),
 ("YoungRowan_A", "broad", {"height":6.4,"spread":2.25,"radius":.22,"layers":5,"arms":4,"shape":"young","cluster":.60,"leaves":28}, 102233),
 ("YoungAspen_A", "broad", {"height":7.5,"spread":2.55,"radius":.26,"layers":5,"arms":5,"shape":"young","cluster":.66,"leaves":30}, 112237),
]

def clear_scene():
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
    for col in list(bpy.data.collections):
        if col.name == "Collection": bpy.data.collections.remove(col)

clear_scene()
ASSET_COLLECTION = bpy.data.collections.new("Mystic Forest Original Trees")
bpy.context.scene.collection.children.link(ASSET_COLLECTION)
for tree_name,kind,cfg,seed in TREES:
    for lod in (0,1):
        rng=random.Random(seed+lod*97)
        bark,foliage=Builder(),Builder()
        if kind=="conifer": add_conifer(bark,foliage,cfg,rng,lod)
        else: add_broadleaf(bark,foliage,cfg,rng,lod)
        root=bpy.data.objects.new(tree_name+f"_LOD{lod}_ROOT",None); ASSET_COLLECTION.objects.link(root)
        bo=bark.object(tree_name+f"_Bark_LOD{lod}",BARK_MAT); bo.parent=root
        fm=NEEDLE_MAT if kind=="conifer" else LEAF_MAT
        fo=foliage.object(tree_name+f"_Foliage_LOD{lod}",fm); fo.parent=root
        root.location=(0,0,0)
    # Export both true generated LODs with a named root, and bake/copy texture dependencies.
    bpy.ops.object.select_all(action='DESELECT')
    root=bpy.data.objects.get(tree_name+"_LOD1_ROOT")
    root.select_set(True)
    for child in root.children: child.select_set(True)
    root0=bpy.data.objects.get(tree_name+"_LOD0_ROOT")
    root0.select_set(True)
    for child in root0.children: child.select_set(True)
    bpy.context.view_layer.objects.active=root0
    filepath=os.path.join(FBX_DIR,tree_name+".fbx")
    bpy.ops.export_scene.fbx(filepath=filepath,use_selection=True,object_types={'EMPTY','MESH'},path_mode='COPY',embed_textures=True,
        apply_scale_options='FBX_SCALE_ALL',global_scale=1.0,axis_forward='-Z',axis_up='Y',use_space_transform=True,
        bake_space_transform=False,use_mesh_modifiers=True,use_tspace=True,mesh_smooth_type='FACE',add_leaf_bones=False,
        bake_anim=False,use_custom_props=False,use_metadata=False)
    print("Exported",filepath)

# Render six representative silhouettes for visual inspection, then restore the source scene.
preview_names=["ScotsPine_A","NorwaySpruce_A","AncientOak_A","SilverBirch_A","RedMaple_A","YoungRowan_A"]
mid=(len(preview_names)-1)*7.5*.5
for i,name in enumerate(preview_names):
    root=bpy.data.objects[name+"_LOD0_ROOT"]; root.location=(i*7.5,0,0); root.hide_render=False
    bpy.data.objects[name+"_LOD1_ROOT"].hide_render=True
floor_mesh=bpy.data.meshes.new("preview_ground_mesh")
floor_mesh.from_pydata([(-28,-45,-.18),(72,-45,-.18),(72,30,-.18),(-28,30,-.18)],[],[(0,1,2,3)])
floor=bpy.data.objects.new("preview_ground",floor_mesh); ASSET_COLLECTION.objects.link(floor)
floor_mat=bpy.data.materials.new("preview_floor"); floor_mat.diffuse_color=(.075,.10,.075,1); floor.data.materials.append(floor_mat)
def area(name,loc,power,color,size):
    data=bpy.data.lights.new(name,"AREA"); data.energy=power; data.color=color; data.shape="DISK"; data.size=size
    obj=bpy.data.objects.new(name,data); ASSET_COLLECTION.objects.link(obj); obj.location=loc
    obj.rotation_euler=(Vector((mid,0,8))-obj.location).to_track_quat('-Z','Y').to_euler(); return obj
area("preview_key",(mid-4,-11,25),4500,(1.0,.83,.63),12)
area("preview_fill",(mid+18,-3,14),2500,(.63,.77,1.0),11)
area("preview_rim",(mid+2,11,21),3500,(.72,1.0,.73),10)
cam_data=bpy.data.cameras.new("Tree Collection Preview Camera"); cam=bpy.data.objects.new("Tree Collection Preview Camera",cam_data); ASSET_COLLECTION.objects.link(cam)
cam.location=(mid,-36,14); cam.rotation_euler=(Vector((mid,0,8))-cam.location).to_track_quat('-Z','Y').to_euler(); cam.data.lens=36
scene=bpy.context.scene; scene.camera=cam
scene.render.engine='BLENDER_EEVEE'; scene.render.resolution_x=1440; scene.render.resolution_y=810; scene.render.resolution_percentage=75
scene.render.image_settings.file_format='PNG'; scene.render.filepath=os.path.join(ROOT,"Previews","Blender_New_Tree_Collection.png")
scene.world.color=(.035,.045,.04)
bpy.ops.render.render(write_still=True)
for ob in list(ASSET_COLLECTION.objects):
    if ob.name.startswith("preview_") or ob.name.startswith("preview_key") or ob.name.startswith("preview_fill") or ob.name.startswith("preview_rim") or ob.name.startswith("Tree Collection Preview Camera"):
        bpy.data.objects.remove(ob,do_unlink=True)
for name in preview_names:
    bpy.data.objects[name+"_LOD0_ROOT"].location=(0,0,0)
    bpy.data.objects[name+"_LOD1_ROOT"].hide_render=False
scene.camera=None

# Save the reusable original Blender source outside Assets so Unity imports only FBX/PNG deliverables.
blend_path=os.path.join(BLEND_DIR,"MysticForest_Original_Realistic_Trees.blend")
bpy.ops.wm.save_as_mainfile(filepath=blend_path)
print("Saved Blender source",blend_path)
