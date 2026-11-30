# Assembles medieval town buildings from the Quaternius Medieval Village MegaKit (CC0) and exports FBX for Unity.
# Run: blender -b --python tools/build_village.py -- <outdir> [preview.png]
import bpy, sys, os, math, json
args = sys.argv[sys.argv.index('--')+1:]
out = args[0]; preview = args[1] if len(args) > 1 else None
K = '/workspace/castlewars3d/assets-src/quat/village/Medieval Village MegaKit[Standard]/glTF/'
cache = {}

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cache.clear()

def piece(name, x, y, z, rot=0.0, coll=None):
    """Instance a kit piece (linked duplicate of a cached import) at x,y,z with yaw rot degrees."""
    if name not in cache:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=K + name + '.gltf')
        new = [o for o in bpy.data.objects if o not in before]
        meshes = [o for o in new if o.type == 'MESH']
        for o in meshes:
            o.matrix_world = o.matrix_world.copy()
        cache[name] = meshes
        for o in new:
            if o.type != 'MESH': bpy.data.objects.remove(o, do_unlink=True)
        for o in meshes:
            o.parent = None
            o.hide_set(True); o.hide_render = True
    made = []
    for src in cache[name]:
        o = src.copy(); o.data = src.data
        bpy.context.scene.collection.objects.link(o)
        o.hide_set(False); o.hide_render = False
        o.rotation_mode = 'XYZ'; o.rotation_euler = (0, 0, math.radians(rot)); o.location = (x, y, z)
        made.append(o)
    return made

SIDE = {'S': (0, -1, 0.0), 'N': (0, 1, 180.0), 'E': (1, 0, 90.0), 'W': (-1, 0, -90.0)}

def house(w, d, floors, ground='Wall_UnevenBrick', upper='Wall_Plaster', roof=None, door_side='S', chimney=True, extra=None):
    """w, d in metres (multiples of 2). Walls face outward; the door is centred on door_side."""
    parts = []
    hx, hy = w / 2.0, d / 2.0
    for f in range(floors):
        z = f * 3.0
        style = ground if f == 0 else upper
        for side, (sx, sy, rot) in SIDE.items():
            length = w if side in 'SN' else d
            n = int(length // 2)
            for i in range(n):
                t = -length / 2.0 + 1.0 + i * 2.0
                if side in 'SN': x, y = t, sy * hy
                else: x, y = sx * hx, t
                centre = i == n // 2
                if f == 0 and side == door_side and centre:
                    kind = style + '_Door_Round'
                elif f == 0:
                    kind = style + ('_Window_Thin_Round' if (i % 2 == 1 and side in 'EW') else '_Straight')
                else:
                    kind = (upper + '_Window_Wide_Round') if i % 2 == 0 else (upper + '_WoodGrid' if upper == 'Wall_Plaster' else upper + '_Straight')
                if not os.path.exists(K + kind + '.gltf'): kind = style + '_Straight'
                parts += piece(kind, x, y, z, rot)
                if kind.endswith('_Door_Round'):
                    parts += piece('Door_1_Round', x - 0.53 * (1 if side in 'S' else -1) if side in 'SN' else x, y, z, rot)
        for cx in (-hx, hx):
            for cy in (-hy, hy):
                parts += piece('Corner_Exterior_Wood', cx, cy, z, 0)
    top = floors * 3.0
    rname = roof or 'Roof_RoundTiles_%dx%d' % (w, d)
    if not os.path.exists(K + rname + '.gltf'): rname = 'Roof_RoundTiles_6x8'
    parts += piece(rname, 0, 0, top, 0)
    gable = 'Roof_Front_Brick%d' % w
    if os.path.exists(K + gable + '.gltf'):
        parts += piece(gable, 0, -hy, top, 0)
        parts += piece(gable, 0, hy, top, 180)
    # a dark core so window openings read as rooms, not holes through the house
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, top / 2.0))
    core = bpy.context.active_object
    core.scale = (w - 0.5, d - 0.5, top - 0.1)
    mat = bpy.data.materials.get('MI_Interior') or bpy.data.materials.new('MI_Interior')
    mat.use_nodes = True
    mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.035, 0.03, 0.025, 1)
    core.data.materials.append(mat)
    parts.append(core)
    return parts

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
    objs = [o for o in bpy.context.scene.objects if o.type == 'MESH' and not o.hide_render]
    for o in objs:
        for m in o.data.materials: record(m)
    # join into one object (instances made real) so Unity gets one mesh with a few materials
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.make_single_user(object=True, obdata=True)
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    texdir = os.path.join(out, 'Textures'); os.makedirs(texdir, exist_ok=True)
    for img in bpy.data.images:
        if img.size[0] == 0: continue
        if img.size[0] > 1024: img.scale(1024, max(1, int(img.size[1] * 1024 / img.size[0])))
        img.filepath_raw = os.path.join(texdir, bpy.path.clean_name(os.path.splitext(img.name)[0]) + '.png'); img.file_format = 'PNG'; img.save()
    if preview:
        return obj
    bpy.ops.object.select_all(action='DESELECT'); obj.select_set(True)
    path = os.path.join(out, name + '.fbx')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, path_mode='STRIP', apply_scale_options='FBX_SCALE_UNITS', bake_anim=False, mesh_smooth_type='FACE', axis_forward='-Z', axis_up='Y', bake_space_transform=True)
    print('BUILT', name, len(obj.data.polygons), 'faces', [round(v, 2) for v in obj.dimensions])

BUILDS = {
    'Cottage': lambda: house(4, 4, 1, chimney=True),
    'House': lambda: house(6, 6, 2),
    'Townhouse': lambda: house(6, 8, 2, ground='Wall_Plaster', upper='Wall_Plaster'),
    'Hall': lambda: house(8, 10, 2),
    'LongHouse': lambda: house(6, 12, 1, ground='Wall_UnevenBrick', upper='Wall_UnevenBrick'),
    'Manor': lambda: house(8, 12, 2, ground='Wall_UnevenBrick', upper='Wall_Plaster'),
}
os.makedirs(out, exist_ok=True)
names = os.environ.get('CW_VILLAGE', ','.join(BUILDS)).split(',')
for n in names:
    reset()
    BUILDS[n]()
    o = finish(n)
    if preview:
        sc = bpy.context.scene
        sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = False
        sc.render.resolution_x = 900; sc.render.resolution_y = 700
        cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
        cam.location = (20, -24, 17); cam.rotation_euler = (math.radians(62), 0, math.radians(41))
        l = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); l.data.energy = 4; l.rotation_euler = (math.radians(50), 0, math.radians(30)); sc.collection.objects.link(l)
        w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (0.5, 0.55, 0.6, 1)
        sc.render.filepath = preview.replace('.png', '_' + n + '.png'); bpy.ops.render.render(write_still=True)
if not preview:
    json.dump({'items': [dict(name=k, **v) for k, v in MANIFEST.items()]}, open(os.path.join(out, 'materials.json'), 'w'), indent=1)
    print('MANIFEST', len(MANIFEST))
