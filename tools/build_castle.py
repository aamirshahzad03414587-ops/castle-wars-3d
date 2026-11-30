# Realistic stone castle pieces for Castle Wars: geometry modelled here in Blender, textured with Poly Haven CC0
# photo textures (castle_wall_slates, medieval_blocks_02) and Quaternius Medieval Village MegaKit CC0 tiles/doors.
# Run: blender -b --python tools/build_castle.py -- <outdir> [preview.png]
import bpy, bmesh, sys, os, math, json
from mathutils import Vector
args = sys.argv[sys.argv.index('--') + 1:]
out = args[0]; preview = args[1] if len(args) > 1 else None
PH = '/workspace/castlewars3d/assets-src/polyhaven/'
K = '/workspace/castlewars3d/assets-src/quat/village/Medieval Village MegaKit[Standard]/glTF/'
TILE = 3.0  # metres per texture repeat

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()

MATS = {}
def image(path, name, non_color=False):
    img = bpy.data.images.get(name)
    if img is None:
        img = bpy.data.images.load(path); img.name = name
        if non_color: img.colorspace_settings.name = 'Non-Color'
    return img

# t94u art bible (docs/ART.md): one flat-shaded low-poly style with one palette and no photo textures.
LOWPOLY = os.environ.get('CW_LOWPOLY', '1') == '1'
PALETTE = {  # material name -> flat colour (the same space as flat_mat's other tints)
    'MI_CastleSlates': (0.58, 0.56, 0.52), 'MI_CastleBlocks': (0.44, 0.42, 0.39), 'MI_RoundTiles': (0.62, 0.22, 0.12),
    'MI_WoodTrim': (0.36, 0.22, 0.12), 'MI_WoodTrim_Wear': (0.36, 0.22, 0.12), 'MI_Plaster': (0.86, 0.79, 0.63),
    'MI_RockFace': (0.46, 0.43, 0.39), 'MI_Soil': (0.40, 0.29, 0.18), 'MI_Turf': (0.30, 0.48, 0.17),
}
def palette_for(name):
    if name in PALETTE: return PALETTE[name]
    low = name.lower()
    for key, rgb in (('tile', PALETTE['MI_RoundTiles']), ('roof', PALETTE['MI_RoundTiles']), ('wood', PALETTE['MI_WoodTrim']), ('plank', PALETTE['MI_WoodTrim']),
                     ('plaster', PALETTE['MI_Plaster']), ('brick', PALETTE['MI_CastleBlocks']), ('stone', PALETTE['MI_CastleSlates']), ('rock', PALETTE['MI_RockFace'])):
        if key in low: return rgb
    return (0.6, 0.55, 0.48)

def stone_mat(name, base, normal, rough=0.85, tint=None):
    if LOWPOLY: return flat_mat(name, palette_for(name), rough)
    if name in MATS: return MATS[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes['Principled BSDF']
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = image(PH + base, name.replace('MI_', 'T_') + '_BaseColor')
    nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
    n = nt.nodes.new('ShaderNodeTexImage'); n.image = image(PH + normal, name.replace('MI_', 'T_') + '_Normal', True)
    nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(n.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    b.inputs['Roughness'].default_value = rough
    MATS[name] = m
    return m

def flat_mat(name, rgb, rough=0.8):
    if name in MATS: return MATS[name]
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Roughness'].default_value = rough
    MATS[name] = m
    return m

def kit_mat(piece, matname):
    """The MegaKit's own textured material (e.g. MI_RoundTiles), taken from one of its glTF pieces."""
    if LOWPOLY: return flat_mat(matname, palette_for(matname), 0.85)
    if matname in MATS: return MATS[matname]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=K + piece + '.gltf')
    for o in [o for o in bpy.data.objects if o not in before]: bpy.data.objects.remove(o, do_unlink=True)
    m = next(mm for mm in bpy.data.materials if mm.name.startswith(matname))
    MATS[matname] = m
    return m

def Slate(): return stone_mat('MI_CastleSlates', 'castle_wall_slates_diff_1k.jpg', 'castle_wall_slates_nor_gl_1k.jpg')
def Blocks(): return stone_mat('MI_CastleBlocks', 'medieval_blocks_02_diff_1k.jpg', 'medieval_blocks_02_nor_gl_1k.jpg')
def Dark(): return flat_mat('MI_Interior', (0.035, 0.03, 0.025), 1.0)
def Tiles(): return kit_mat('Roof_Tower_RoundTiles', 'MI_RoundTiles')
def Wood(): return kit_mat('Door_4_Round', 'MI_WoodTrim')

PARTS = []
def obj_from_bm(bm, name, mat, mapping='box'):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat)
    uv(o, mapping)
    PARTS.append(o)
    return o

def uv(o, mapping):
    me = o.data
    if not me.uv_layers: me.uv_layers.new(name='UVMap')
    layer = me.uv_layers.active.data
    for p in me.polygons:
        n = p.normal
        for li in p.loop_indices:
            co = o.matrix_world @ me.vertices[me.loops[li].vertex_index].co
            if mapping == 'cyl' and abs(n.z) < 0.6:
                c = o.matrix_world.translation
                ang = math.atan2(co.y - c.y, co.x - c.x)
                r = math.hypot(co.x - c.x, co.y - c.y)
                layer[li].uv = (ang * r / TILE, co.z / TILE)
            elif abs(n.z) >= max(abs(n.x), abs(n.y)):
                layer[li].uv = (co.x / TILE, co.y / TILE)
            elif abs(n.x) >= abs(n.y):
                layer[li].uv = (co.y / TILE, co.z / TILE)
            else:
                layer[li].uv = (co.x / TILE, co.z / TILE)

def box(sx, sy, sz, x, y, z, mat, name='box'):
    """Axis box, centred on x,y with its base at z."""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * sx + x, v.co.y * sy + y, (v.co.z + 0.5) * sz + z))
    if LOWPOLY:
        # clean bevels: one chamfer on every edge, sized to the box so thin boards stay thin
        off = min(0.06, 0.18 * min(abs(sx), abs(sy), abs(sz)))
        if off > 0.004: bmesh.ops.bevel(bm, geom=list(bm.edges), offset=off, segments=1, affect='EDGES', profile=0.5)
    return obj_from_bm(bm, name, mat)

def cyl(r, h, x, y, z, mat, seg=20, name='cyl', r2=None):
    if LOWPOLY: seg = max(6, int(round(seg * 0.5)))  # low-poly facets
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=h)
    for v in bm.verts: v.co = Vector((v.co.x + x, v.co.y + y, v.co.z + h / 2 + z))
    o = obj_from_bm(bm, name, mat, 'cyl')
    return o

def cone(r, h, x, y, z):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=10 if LOWPOLY else 20, radius1=r, radius2=0.02, depth=h)
    for v in bm.verts: v.co = Vector((v.co.x + x, v.co.y + y, v.co.z + h / 2 + z))
    o = obj_from_bm(bm, 'roof', Tiles(), 'cyl')
    # roof tiles run down the slope: scale UVs so a tile course is ~0.5 m
    for d in o.data.uv_layers.active.data: d.uv = (d.uv[0] * 2.0, d.uv[1] * 2.0)
    return o

def merlons_rect(w, d, z, cx=0, cy=0, mw=0.8, mh=0.9, thick=0.55, gap=0.75):
    """Parapet with merlons around a w x d rectangle whose top is at z."""
    box(w + thick, thick, 0.5, cx, cy - d / 2, z, Slate(), 'parapet'); box(w + thick, thick, 0.5, cx, cy + d / 2, z, Slate(), 'parapet')
    box(thick, d, 0.5, cx - w / 2, cy, z, Slate(), 'parapet'); box(thick, d, 0.5, cx + w / 2, cy, z, Slate(), 'parapet')
    for side in (-1, 1):
        n = max(2, int(w / (mw + gap)))
        for i in range(n + 1):
            t = -w / 2 + i * w / n
            box(mw, thick, mh, cx + t, cy + side * d / 2, z + 0.5, Slate(), 'merlon')
        n = max(2, int(d / (mw + gap)))
        for i in range(1, n):
            t = -d / 2 + i * d / n
            box(thick, mw, mh, cx + side * w / 2, cy + t, z + 0.5, Slate(), 'merlon')

def merlons_ring(r, z, cx=0, cy=0, count=None, mh=0.9):
    count = count or max(6, int(2 * math.pi * r / 1.5))
    cyl(r, 0.5, cx, cy, z, Slate(), 28, 'ring')
    for i in range(count):
        a = 2 * math.pi * i / count
        o = box(0.75, 0.5, mh, cx + math.cos(a) * (r - 0.25), cy + math.sin(a) * (r - 0.25), z + 0.5, Slate(), 'merlon')

def slit(x, y, z, facing, h=1.3, w=0.32):
    """A dark arrow slit set into a wall face; facing is the outward normal axis ('x+','x-','y+','y-')."""
    d = 0.12
    if facing[0] == 'y': box(w, d, h, x, y + (d / 2 if facing[1] == '+' else -d / 2) * 0.5, z, Dark(), 'slit')
    else: box(d, w, h, x + (d / 2 if facing[1] == '+' else -d / 2) * 0.5, y, z, Dark(), 'slit')

def arch_door(x, y, z, w, h, facing='y-', wood=True):
    """A round-headed doorway: dark opening with a stone arch ring and a wooden door from the MegaKit."""
    depth = 0.25
    sgn = -1 if facing[1] == '-' else 1
    box(w, depth, h - w / 2, x, y + sgn * 0.06, z, Dark(), 'door')
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=w / 2, radius2=w / 2, depth=depth)
    rot = __import__('mathutils').Matrix.Rotation(math.radians(90), 4, 'X')
    bmesh.ops.transform(bm, matrix=rot, verts=bm.verts)
    for v in bm.verts: v.co = Vector((v.co.x + x, v.co.y + y + sgn * 0.06, v.co.z + z + h - w / 2))
    obj_from_bm(bm, 'arch', Dark())
    box(w + 0.7, 0.35, 0.4, x, y + sgn * 0.12, z + h, Blocks(), 'lintel')
    if wood:
        box(w * 0.92, 0.1, h - w / 2, x, y + sgn * 0.14, z, Wood(), 'doorleaf')

def keep(great):
    s = 12.0 if great else 9.0
    hgt = 15.0 if great else 11.0
    box(s + 1.6, s + 1.6, 1.4, 0, 0, 0, Blocks(), 'plinth')
    box(s, s, hgt, 0, 0, 1.4, Slate(), 'keep')
    box(s + 0.5, s + 0.5, 0.45, 0, 0, 1.4 + hgt - 0.45, Blocks(), 'string course')
    merlons_rect(s + 0.3, s + 0.3, 1.4 + hgt)
    box(s - 0.2, s - 0.2, 0.08, 0, 0, 1.4 + hgt, Blocks(), 'roof deck')
    arch_door(0, -s / 2, 1.4, 2.6, 4.2, 'y-')
    box(4.2, 2.6, 1.4, 0, -s / 2 - 1.9, 0, Blocks(), 'steps')
    for f in range(2 if not great else 3):
        z = 5.5 + f * 3.6
        for t in (-s / 3, s / 3):
            slit(t, -s / 2, z, 'y-'); slit(t, s / 2, z, 'y+'); slit(-s / 2, t, z, 'x-'); slit(s / 2, t, z, 'x+')
        slit(0, s / 2, z, 'y+')
    tr = 1.9 if great else 1.5
    th = hgt + 5.0 if great else hgt + 3.5
    for cx in (-s / 2, s / 2):
        for cy in (-s / 2, s / 2):
            cyl(tr + 0.25, 1.4, cx, cy, 0, Blocks(), 20, 'tower plinth')
            cyl(tr, th, cx, cy, 1.4, Slate(), 20, 'turret')
            cyl(tr + 0.35, 0.5, cx, cy, 1.4 + th - 0.5, Blocks(), 20, 'corbel')
            merlons_ring(tr + 0.35, 1.4 + th, cx, cy)
            cone(tr + 0.55, tr * 2.6, cx, cy, 1.4 + th + 1.3)
            for k in range(2):
                a = math.atan2(cy, cx)
                slit(cx + math.cos(a) * tr, cy + math.sin(a) * tr, 5 + k * 4, 'x+' if cx > 0 else 'x-')
    if great:
        # an inner great tower rising above the keep roof
        cyl(2.6, 6.5, 0, 1.0, 1.4 + hgt, Slate(), 24, 'donjon')
        merlons_ring(2.9, 1.4 + hgt + 6.5, 0, 1.0)
        cone(3.1, 6.5, 0, 1.0, 1.4 + hgt + 6.5 + 1.3)

def round_tower(r=2.4, h=12.0, roof=True):
    cyl(r + 0.35, 1.2, 0, 0, 0, Blocks(), 24, 'plinth')
    cyl(r, h, 0, 0, 1.2, Slate(), 24, 'tower')
    cyl(r + 0.4, 0.55, 0, 0, 1.2 + h - 0.55, Blocks(), 24, 'corbel')
    merlons_ring(r + 0.4, 1.2 + h)
    arch_door(0, -r + 0.05, 1.2, 1.5, 2.8, 'y-')
    for k in range(3):
        for a in (0.6, 2.2, 3.9, 5.3):
            slit(math.cos(a + k) * r, math.sin(a + k) * r, 4.2 + k * 3.0, 'x+' if math.cos(a + k) > 0 else 'x-')
    if roof: cone(r + 0.6, r * 2.4, 0, 0, 1.2 + h + 1.3)

def square_tower(s=4.4, h=10.0):
    box(s + 0.8, s + 0.8, 1.0, 0, 0, 0, Blocks(), 'plinth')
    box(s, s, h, 0, 0, 1.0, Slate(), 'tower')
    box(s + 0.4, s + 0.4, 0.4, 0, 0, 1.0 + h - 0.4, Blocks(), 'course')
    merlons_rect(s + 0.2, s + 0.2, 1.0 + h)
    arch_door(0, -s / 2, 1.0, 1.4, 2.6, 'y-')
    for k in range(2):
        z = 4.0 + k * 3.2
        slit(0, -s / 2, z + 0.8, 'y-'); slit(0, s / 2, z, 'y+'); slit(-s / 2, 0, z, 'x-'); slit(s / 2, 0, z, 'x+')

def wall(length=6.0, h=5.5, thick=1.8):
    box(length, thick + 0.6, 0.9, 0, 0, 0, Blocks(), 'footing')
    box(length, thick, h, 0, 0, 0.9, Slate(), 'curtain')
    # parapet + merlons on the outer (south, -y) face, low wall on the inner face
    top = 0.9 + h
    box(length, 0.45, 0.5, 0, -thick / 2 + 0.22, top, Slate(), 'parapet')
    box(length, 0.35, 0.6, 0, thick / 2 - 0.17, top, Slate(), 'inner parapet')
    n = int(length / 1.5)
    for i in range(n):
        box(0.8, 0.45, 0.9, -length / 2 + 0.75 + i * length / n, -thick / 2 + 0.22, top + 0.5, Slate(), 'merlon')

def gate():
    w, d, h = 7.0, 5.0, 8.0
    box(w + 0.8, d + 0.8, 1.0, 0, 0, 0, Blocks(), 'plinth')
    box(w, d, h, 0, 0, 1.0, Slate(), 'gatehouse')
    merlons_rect(w + 0.2, d + 0.2, 1.0 + h)
    arch_door(0, -d / 2, 0.0, 3.4, 5.2, 'y-')
    arch_door(0, d / 2, 0.0, 3.4, 5.2, 'y+', wood=False)
    for x in (-w / 2 - 1.2, w / 2 + 1.2):
        cyl(2.3, 1.0, x, -0.4, 0, Blocks(), 20, 'plinth')
        cyl(2.0, h + 2.5, x, -0.4, 1.0, Slate(), 20, 'flank')
        merlons_ring(2.3, 1.0 + h + 2.5, x, -0.4)
        for k in range(3): slit(x, -0.4 - 2.0, 3.0 + k * 2.6, 'y-')

MANIFEST = {}
def record(mat):
    if mat is None or not mat.use_nodes or mat.name in MANIFEST: return
    b = next((n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if b is None: return
    def up(sock):
        if not sock.is_linked: return None
        n = sock.links[0].from_node
        if n.type == 'TEX_IMAGE': return n
        for i in n.inputs:
            r = up(i)
            if r: return r
    tex, nrm = up(b.inputs['Base Color']), up(b.inputs['Normal'])
    nm = lambda t: bpy.path.clean_name(os.path.splitext(t.image.name)[0]) if t and t.image else ''
    MANIFEST[mat.name] = {'base': nm(tex), 'normal': nm(nrm), 'tint': [1, 1, 1, 1] if tex else [round(v, 4) for v in b.inputs['Base Color'].default_value],
        'metallic': round(b.inputs['Metallic'].default_value, 3), 'roughness': round(b.inputs['Roughness'].default_value, 3)}

def finish(name):
    objs = [o for o in PARTS]
    for o in objs:
        for m in o.data.materials: record(m)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    texdir = os.path.join(out, 'Textures'); os.makedirs(texdir, exist_ok=True)
    for img in bpy.data.images:
        if img.size[0] == 0: continue
        if img.size[0] > 1024: img.scale(1024, max(1, int(img.size[1] * 1024 / img.size[0])))
        img.filepath_raw = os.path.join(texdir, bpy.path.clean_name(os.path.splitext(img.name)[0]) + '.png'); img.file_format = 'PNG'; img.save()
    if preview: return obj
    bpy.ops.object.select_all(action='DESELECT'); obj.select_set(True)
    path = os.path.join(out, name + '.fbx')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, path_mode='STRIP', apply_scale_options='FBX_SCALE_UNITS',
        bake_anim=False, mesh_smooth_type='FACE', axis_forward='-Z', axis_up='Y', bake_space_transform=True)
    print('BUILT', name, len(obj.data.polygons), 'faces', [round(v, 2) for v in obj.dimensions])

BUILDS = {
    'Castle_Keep': lambda: keep(False),
    'Castle_GreatKeep': lambda: keep(True),
    'Castle_Tower': lambda: round_tower(),
    'Castle_WatchTower': lambda: square_tower(),
    'Castle_Wall': lambda: wall(),
    'Castle_Gate': lambda: gate(),
}
os.makedirs(out, exist_ok=True)
names = os.environ.get('CW_CASTLE', ','.join(BUILDS)).split(',')
for n in names:
    reset(); PARTS.clear()
    BUILDS[n]()
    o = finish(n)
    if preview:
        sc = bpy.context.scene
        sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = False
        sc.render.resolution_x = 900; sc.render.resolution_y = 700
        cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
        dist = max(o.dimensions) * 1.9
        cam.location = (dist * 0.6, -dist * 0.8, dist * 0.55)
        tgt = bpy.data.objects.new('tgt', None); sc.collection.objects.link(tgt); tgt.location = (0, 0, o.dimensions.z * 0.45)
        c = cam.constraints.new('TRACK_TO'); c.target = tgt; c.track_axis = 'TRACK_NEGATIVE_Z'; c.up_axis = 'UP_Y'
        l = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); l.data.energy = 4; l.rotation_euler = (math.radians(50), 0, math.radians(30)); sc.collection.objects.link(l)
        w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (0.5, 0.55, 0.6, 1)
        sc.render.filepath = preview.replace('.png', '_' + n + '.png'); bpy.ops.render.render(write_still=True)
if not preview:
    json.dump({'items': [dict(name=k, **v) for k, v in MANIFEST.items()]}, open(os.path.join(out, 'materials.json'), 'w'), indent=1)
    print('MANIFEST', len(MANIFEST))
