# t94u: the one low-poly character set (docs/ART.md). Every person shares one skeleton (the vinish knight rig, kept only
# for its bones) and one body plan, so proportions match; each body part is a faceted solid bound rigidly to one bone.
# Outfits differ only in palette colours and a few pieces (helm, hood, shield, cape, quiver).
# Run: blender -b --python tools/build_lowpoly_humans.py -- <outdir> [preview.png]
import bpy, bmesh, sys, os, math, json
from mathutils import Vector, Matrix
args = sys.argv[sys.argv.index('--') + 1:]
out = args[0]; preview = args[1] if len(args) > 1 else None
RIG = '/workspace/castlewars3d/assets-src/vinish/knights/great-helm-knight.glb'
MANIFEST = {}
MATS = {}

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True); MATS.clear()

def mat(name, rgb, rough=0.8, metal=0.0):
    if name in MATS: return MATS[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    MATS[name] = m
    MANIFEST[name] = {'base': '', 'normal': '', 'tint': [round(v, 4) for v in rgb] + [1.0], 'metallic': metal, 'roughness': rough}
    return m

# palette (linear, docs/ART.md)
SKIN = lambda: mat('LP_Skin', (0.62, 0.40, 0.28), 0.8)
HAIR = lambda: mat('LP_Hair', (0.14, 0.08, 0.04), 0.9)
STEEL = lambda: mat('Plate', (0.55, 0.56, 0.58), 0.45, 0.6)
MAIL = lambda: mat('Mail', (0.36, 0.37, 0.39), 0.6, 0.5)
LEATHER = lambda: mat('LP_Leather', (0.22, 0.12, 0.06), 0.8)
BOOT = lambda: mat('LP_Boot', (0.10, 0.06, 0.04), 0.8)
HOSE = lambda: mat('Hose_Grey', (0.24, 0.22, 0.20), 0.9)
CREAM = lambda: mat('Gambeson_Cream', (0.72, 0.64, 0.48), 0.9)
WOOD = lambda: mat('LP_Wood', (0.36, 0.22, 0.12), 0.85)
GOLD = lambda: mat('LP_Gold', (0.86, 0.66, 0.18), 0.35, 0.6)
TEAM = lambda: mat('Cloth_Team', (0.10, 0.20, 0.55), 0.9)
PLUME = lambda: mat('Plume_Team', (0.10, 0.20, 0.55), 0.9)
SHIELD = lambda: mat('Shield_Team', (0.12, 0.24, 0.60), 0.7)
CRIMSON = lambda: mat('LP_Crimson', (0.42, 0.05, 0.05), 0.9)
RUST = lambda: mat('LP_Rust', (0.26, 0.19, 0.15), 0.7, 0.3)
TUNIC_BROWN = lambda: mat('LP_TunicBrown', (0.38, 0.24, 0.12), 0.9)
TUNIC_GREEN = lambda: mat('LP_TunicGreen', (0.20, 0.32, 0.14), 0.9)
STRAW = lambda: mat('LP_Straw', (0.70, 0.55, 0.25), 0.95)
PURPLE = lambda: mat('LP_Royal', (0.28, 0.10, 0.40), 0.85)

PARTS = []  # (bmesh-built object, bone)
J = {}

def add(bm, m, bone):
    me = bpy.data.meshes.new(bone); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(bone, me); bpy.context.scene.collection.objects.link(o)
    me.materials.append(m); PARTS.append((o, bone))
    return o

def seg(a, b, r1, r2, m, bone, sides=8, squash=1.0):
    """A faceted tapered limb from a to b."""
    a, b = Vector(a), Vector(b); d = b - a; L = d.length
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=r1, radius2=r2, depth=L)
    for v in bm.verts: v.co = Vector((v.co.x, v.co.y * squash, v.co.z + L / 2))
    rot = d.normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
    for v in bm.verts: v.co = a + (rot @ v.co)
    return add(bm, m, bone)

def blk(c, s, m, bone, bevel=0.012):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * s[0] + c[0], v.co.y * s[1] + c[1], v.co.z * s[2] + c[2]))
    if bevel: bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect='EDGES', profile=0.5)
    return add(bm, m, bone)

def ball(c, r, m, bone, s=(1, 1, 1), sub=2):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    for v in bm.verts: v.co = Vector((v.co.x * s[0] + c[0], v.co.y * s[1] + c[1], v.co.z * s[2] + c[2]))
    return add(bm, m, bone)

def P(name, dx=0, dy=0, dz=0):
    v = J[name]; return (v.x + dx, v.y + dy, v.z + dz)

def body(o):
    """The shared body plan; o is the outfit dict."""
    side = {'L': 1, 'R': -1}
    for s in 'LR':
        # legs
        seg(P('UpperLeg_' + s), P('LowerLeg_' + s), 0.09, 0.07, o.get('legs', HOSE()), 'UpperLeg_' + s)
        seg(P('LowerLeg_' + s), P('Foot_' + s, dz=0.06), 0.068, 0.055, o.get('shins', BOOT()), 'LowerLeg_' + s)
        blk(P('Foot_' + s, dy=-0.05, dz=-0.035), (0.11, 0.25, 0.1), o.get('feet', BOOT()), 'Foot_' + s)
        # arms
        seg(P('UpperArm_' + s), P('LowerArm_' + s), 0.068, 0.056, o.get('arms', o['torso']), 'UpperArm_' + s)
        seg(P('LowerArm_' + s), P('Hand_' + s), 0.056, 0.047, o.get('forearms', o.get('arms', o['torso'])), 'LowerArm_' + s)
        hd = (Vector(P('Hand_' + s)) - Vector(P('LowerArm_' + s))).normalized()
        hc = Vector(P('Hand_' + s)) + hd * 0.055
        ball(hc, 0.05, o.get('hands', LEATHER()), 'Hand_' + s, (0.9, 0.9, 1.15))
        # joint caps: elbows, knees and shoulders stay closed when the limbs bend
        ball(P('LowerArm_' + s), 0.052, o.get('arms', o['torso']), 'LowerArm_' + s)
        ball(P('LowerLeg_' + s), 0.066, o.get('legs', HOSE()), 'LowerLeg_' + s)
        ball(P('UpperArm_' + s), 0.065, o.get('arms', o['torso']), 'UpperArm_' + s)
        ball(P('UpperLeg_' + s, dz=0.01), 0.085, o.get('legs', HOSE()), 'UpperLeg_' + s)
        if o.get('pauldrons'): ball(P('UpperArm_' + s, dz=0.02), 0.085, o['pauldrons'], 'UpperArm_' + s, (1.1, 1.0, 0.8))
    # hips, torso, neck, head
    blk(P('Hips', dz=-0.02), (0.34, 0.22, 0.2), o.get('belt', LEATHER()), 'Hips')
    seg(P('Spine', dz=-0.04), P('Chest'), 0.17, 0.18, o['torso'], 'Spine', 12, 0.72)
    seg(P('Chest'), P('Neck', dz=0.02), 0.185, 0.215, o['torso'], 'Chest', 12, 0.7)
    # rounded shoulders and chest top so the torso is not a can
    ball(P('Neck', dz=-0.04), 0.2, o['torso'], 'Chest', (1.08, 0.72, 0.45))
    if o.get('tabard'):
        seg(P('Hips', dz=0.12), P('Hips', dz=-0.15), 0.19, 0.215, o['tabard'], 'Hips', 12, 0.75)
        blk(P('Chest', dy=-0.118, dz=0.06), (0.24, 0.025, 0.34), o['tabard'], 'Chest', 0.008)
    seg(P('Neck', dz=-0.02), P('Head', dz=0.02), 0.055, 0.05, SKIN(), 'Neck', 6)
    ball(P('Head', dz=0.12), 0.115, SKIN(), 'Head', (0.92, 1.0, 1.08))
    for ex in (-0.04, 0.04): blk(P('Head', dx=ex, dy=-0.103, dz=0.135), (0.022, 0.01, 0.022), BOOT(), 'Head', 0)
    helm = o.get('helm')
    if helm == 'great':
        seg(P('Head', dz=0.0), P('Head', dz=0.27), 0.135, 0.13, STEEL(), 'Head', 8)
        blk(P('Head', dy=-0.13, dz=0.15), (0.17, 0.01, 0.025), BOOT(), 'Head', 0)
    elif helm == 'kettle':
        seg(P('Head', dz=0.17), P('Head', dz=0.29), 0.125, 0.06, o.get('helmmat', STEEL()), 'Head', 8)
        seg(P('Head', dz=0.16), P('Head', dz=0.185), 0.21, 0.21, o.get('helmmat', STEEL()), 'Head', 10)
    elif helm == 'nasal':
        seg(P('Head', dz=0.14), P('Head', dz=0.3), 0.125, 0.03, o.get('helmmat', STEEL()), 'Head', 8)
        blk(P('Head', dy=-0.12, dz=0.12), (0.025, 0.02, 0.1), o.get('helmmat', STEEL()), 'Head', 0)
    elif helm == 'hood':
        ball(P('Head', dy=0.05, dz=0.14), 0.135, o['hoodmat'], 'Head', (1.0, 1.0, 1.08))
        seg(P('Head', dy=0.1, dz=0.2), P('Head', dy=0.26, dz=0.08), 0.07, 0.01, o['hoodmat'], 'Head', 5)
        seg(P('Neck', dz=-0.06), P('Neck', dz=0.06), 0.21, 0.16, o['hoodmat'], 'Chest', 7, 0.8)
    elif helm == 'crown':
        seg(P('Head', dz=0.17), P('Head', dz=0.26), 0.12, 0.125, GOLD(), 'Head', 8)
        ball(P('Head', dz=0.2), 0.118, HAIR(), 'Head', (1, 1, 0.6))
    elif helm == 'straw':
        seg(P('Head', dz=0.19), P('Head', dz=0.21), 0.24, 0.24, STRAW(), 'Head', 10)
        seg(P('Head', dz=0.2), P('Head', dz=0.33), 0.12, 0.04, STRAW(), 'Head', 8)
    elif helm == 'cap':
        ball(P('Head', dz=0.19), 0.12, o.get('capmat', TUNIC_BROWN()), 'Head', (1.05, 1.05, 0.6))
    else:
        ball(P('Head', dz=0.17), 0.118, HAIR(), 'Head', (1.02, 1.04, 0.75))
    if o.get('plume'): seg(P('Head', dz=0.26), P('Head', dy=0.12, dz=0.42), 0.035, 0.01, PLUME(), 'Head', 5)
    if o.get('cape'):
        blk(P('Chest', dy=0.13, dz=-0.1), (0.36, 0.03, 0.62), o['cape'], 'Chest', 0.008)
    if o.get('shield'):
        lo = Vector(P('LowerArm_L')); hi = Vector(P('Hand_L')); mid = (lo + hi) / 2
        blk((mid.x + 0.075, mid.y, mid.z), (0.035, 0.42, 0.52), o['shield'], 'LowerArm_L', 0.01)
        ball((mid.x + 0.1, mid.y, mid.z), 0.05, STEEL(), 'LowerArm_L', (0.6, 1, 1))
    if o.get('quiver'):
        seg(P('Chest', dx=0.08, dy=0.14, dz=-0.15), P('Chest', dx=-0.06, dy=0.16, dz=0.3), 0.06, 0.07, LEATHER(), 'Chest', 6)
        for k in range(3): seg(P('Chest', dx=-0.06 + k * 0.02, dy=0.16, dz=0.28), P('Chest', dx=-0.08 + k * 0.03, dy=0.17, dz=0.4), 0.012, 0.012, mat('LP_Fletch', (0.85, 0.82, 0.75)), 'Chest', 4)
    if o.get('scabbard'):
        seg(P('Hips', dx=0.17, dy=0.0, dz=0.02), P('Hips', dx=0.2, dy=0.12, dz=-0.45), 0.025, 0.02, LEATHER(), 'Hips', 4)

OUTFITS = {
    'Swordsman': dict(torso=MAIL, arms=MAIL, tabard=TEAM, helm='great', pauldrons=STEEL, shield=SHIELD, legs=MAIL, scabbard=True),
    'BanditSwordsman': dict(torso=RUST, arms=LEATHER, tabard=CRIMSON, helm='nasal', helmmat=RUST, shield=CRIMSON, legs=HOSE, scabbard=True),
    'Spearman': dict(torso=CREAM, arms=CREAM, tabard=TEAM, helm='kettle', legs=HOSE),
    'BanditSpearman': dict(torso=TUNIC_BROWN, arms=TUNIC_BROWN, tabard=CRIMSON, helm='kettle', helmmat=RUST, legs=HOSE),
    'Archer': dict(torso=LEATHER, arms=TUNIC_GREEN, tabard=TEAM, helm='hood', hoodmat=TEAM, quiver=True, legs=TUNIC_GREEN),
    'Rider': dict(torso=STEEL, arms=STEEL, tabard=TEAM, helm='great', plume=True, pauldrons=STEEL, cape=TEAM, legs=STEEL),
    'BanditRider': dict(torso=RUST, arms=RUST, tabard=CRIMSON, helm='nasal', helmmat=RUST, plume=True, cape=CRIMSON, legs=LEATHER),
    'Commander': dict(torso=STEEL, arms=STEEL, tabard=PURPLE, helm='crown', pauldrons=GOLD, cape=TEAM, legs=STEEL, scabbard=True),
    'Townsman': dict(torso=TUNIC_BROWN, arms=TUNIC_BROWN, tabard=CREAM, helm='cap', capmat=TUNIC_GREEN, legs=HOSE, hands=SKIN),
    'Peasant': dict(torso=TUNIC_GREEN, arms=CREAM, tabard=TUNIC_BROWN, helm='straw', legs=TUNIC_BROWN, hands=SKIN),
}

def build(name):
    reset(); PARTS.clear(); J.clear()
    bpy.ops.import_scene.gltf(filepath=RIG)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    for o in [o for o in bpy.data.objects if o.type == 'MESH']: bpy.data.objects.remove(o, do_unlink=True)
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    for b in arm.data.bones: J[b.name] = arm.matrix_world @ b.head_local
    o = {k: (v() if callable(v) else v) for k, v in OUTFITS[name].items()}
    body(o)
    # one mesh, each part fully bound to its bone
    for obj, bone in PARTS:
        g = obj.vertex_groups.new(name=bone); g.add([v.index for v in obj.data.vertices], 1.0, 'REPLACE')
    bpy.ops.object.select_all(action='DESELECT')
    for obj, _ in PARTS: obj.select_set(True)
    bpy.context.view_layer.objects.active = PARTS[0][0]
    bpy.ops.object.join()
    mesh = bpy.context.view_layer.objects.active; mesh.name = name + '_Body'
    mesh.parent = arm
    mod = mesh.modifiers.new('Armature', 'ARMATURE'); mod.object = arm
    # the same turn the realistic set used so Unity's +Z is the front
    bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); mesh.select_set(True)
    bpy.context.view_layer.objects.active = arm
    arm.rotation_mode = 'XYZ'; arm.rotation_euler.z += math.pi
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    if preview:
        sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 16; sc.cycles.use_denoising = False; sc.render.resolution_x = 360; sc.render.resolution_y = 480
        cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
        cam.location = (1.6, 2.6, 1.4)
        t = bpy.data.objects.new('t', None); sc.collection.objects.link(t); t.location = (0, 0, 0.95)
        c = cam.constraints.new('TRACK_TO'); c.target = t; c.track_axis = 'TRACK_NEGATIVE_Z'; c.up_axis = 'UP_Y'
        l = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); l.data.energy = 4; l.rotation_euler = (math.radians(50), 0, math.radians(150)); sc.collection.objects.link(l)
        w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (0.5, 0.55, 0.6, 1)
        sc.render.filepath = preview.replace('.png', '_' + name + '.png'); bpy.ops.render.render(write_still=True)
        return
    bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); mesh.select_set(True)
    path = os.path.join(out, name + '.fbx')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=False,
        path_mode='STRIP', embed_textures=False, apply_scale_options='FBX_SCALE_UNITS', mesh_smooth_type='FACE', use_armature_deform_only=True)
    print('LOWHUMAN', name, len(mesh.data.polygons), 'faces')

os.makedirs(out, exist_ok=True)
for n in os.environ.get('CW_HUMANS', ','.join(OUTFITS)).split(','):
    build(n)
if not preview:
    json.dump({'items': [dict(name=k, **v) for k, v in MANIFEST.items()]}, open(os.path.join(out, 'materials.json'), 'w'), indent=1)
    print('MANIFEST', len(MANIFEST))
