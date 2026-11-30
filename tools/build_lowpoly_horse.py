# M10 (t100u): the low-poly horse in the art bible style. Keeps the Quaternius CC0 horse's skeleton and animation clips
# (Walk, Gallop, Idle, Attack, Death...) and replaces its mesh with faceted solids, each bound to one bone.
# Run: blender -b --python tools/build_lowpoly_horse.py -- <source Horse.fbx> <out Horse.fbx> [preview.png]
import bpy, bmesh, sys, math
from mathutils import Vector, Matrix
args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[0], args[1]; preview = args[2] if len(args) > 2 else None
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
old = [o for o in bpy.data.objects if o.type == 'MESH']
mats = {}
for o in old:
    for m in o.data.materials: mats[m.name] = m
def col(name, rgb, rough=0.85):
    m = mats.get(name) or bpy.data.materials.new(name); mats[name] = m
    m.use_nodes = True; b = m.node_tree.nodes.get('Principled BSDF')
    if b: b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Roughness'].default_value = rough
    m.diffuse_color = (*rgb, 1)
    return m
MAIN = col('Main', (0.30, 0.14, 0.06)); DARK = col('Main_Dark', (0.20, 0.09, 0.04)); LIGHT = col('Main_Light', (0.42, 0.24, 0.12))
HAIR = col('Hair', (0.05, 0.035, 0.025)); MUZ = col('Muzzle', (0.16, 0.08, 0.04)); HOOF = col('Hooves', (0.06, 0.05, 0.05))
EYE = col('Eye_Black', (0.01, 0.01, 0.01), 0.3); SADDLE = col('Saddle', (0.22, 0.12, 0.05), 0.7); CLOTH = col('Blanket', (0.55, 0.45, 0.30))
for o in old: bpy.data.objects.remove(o, do_unlink=True)
J = {b.name: arm.matrix_world @ b.head_local for b in arm.data.bones}
T = {b.name: arm.matrix_world @ b.tail_local for b in arm.data.bones}
PARTS = []
def add(bm, m, bone):
    me = bpy.data.meshes.new(bone); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(bone, me); bpy.context.scene.collection.objects.link(o); me.materials.append(m); PARTS.append((o, bone)); return o
def seg(a, b, r1, r2, m, bone, sides=8, squash=1.0):
    a, b = Vector(a), Vector(b); d = b - a; L = d.length
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=r1, radius2=r2, depth=L)
    for v in bm.verts: v.co = Vector((v.co.x, v.co.y * squash, v.co.z + L / 2))
    rot = d.normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
    for v in bm.verts: v.co = a + (rot @ v.co)
    return add(bm, m, bone)
def ball(c, r, m, bone, s=(1, 1, 1), sub=2):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    for v in bm.verts: v.co = Vector((v.co.x * s[0] + c[0], v.co.y * s[1] + c[1], v.co.z * s[2] + c[2]))
    return add(bm, m, bone)
def blk(c, s, m, bone):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * s[0] + c[0], v.co.y * s[1] + c[1], v.co.z * s[2] + c[2]))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(s) * 0.15, segments=1, affect='EDGES', profile=0.5)
    return add(bm, m, bone)
V = lambda x, y, z: Vector((x, y, z))
# barrel body in three bound pieces (front is -y)
ball(V(0, 1.05, 2.85), 0.72, MAIN, 'Back', (0.85, 1.05, 0.95))
seg(V(0, 0.9, 2.85), V(0, -0.3, 2.8), 0.72, 0.76, MAIN, 'Torso', 10, 1.0)
seg(V(0, -0.3, 2.8), V(0, -1.35, 2.85), 0.76, 0.64, MAIN, 'Torso2', 10, 1.0)
ball(V(0, -1.35, 2.85), 0.6, MAIN, 'Torso3', (0.95, 0.9, 1.0))
# neck, mane, head
seg(J['Neck1'] + V(0, 0.1, -0.1), J['Neck3'], 0.42, 0.3, MAIN, 'Neck1', 8)
seg(J['Neck3'], J['Head'] + V(0, 0.08, 0.05), 0.3, 0.27, MAIN, 'Neck3', 8)
seg(J['Neck1'] + V(0, 0.28, 0.32), J['Head'] + V(0, 0.2, 0.22), 0.09, 0.07, HAIR, 'Neck2', 4, 2.5)
hd = (T['Head'] - J['Head']).normalized()
seg(J['Head'] + V(0, 0.1, 0.05), J['Head'] + hd * 0.95, 0.3, 0.2, MAIN, 'Head', 8)
ball(J['Head'] + hd * 0.95, 0.21, MUZ, 'Head', (0.95, 1.1, 0.95))
for sx in (-1, 1):
    ball(J['Head'] + hd * 0.25 + V(sx * 0.25, -0.02, 0.12), 0.06, EYE, 'Head', (0.5, 1, 1), 1)
    e = 'Ear1.' + ('L' if sx > 0 else 'R')
    seg(J[e], J[e] + V(sx * 0.05, -0.05, 0.38), 0.09, 0.01, DARK, e, 5)
    side = 'L' if sx > 0 else 'R'
    # front legs
    seg(J['FrontUpperLeg.' + side] + V(0, 0, 0.3), J['FrontLowerLeg.' + side], 0.27, 0.16, MAIN, 'FrontUpperLeg.' + side, 8)
    seg(J['FrontLowerLeg.' + side], T['FrontLowerLeg.' + side] + V(0, 0, 0.14), 0.13, 0.11, DARK, 'FrontLowerLeg.' + side, 8)
    ball(J['FrontLowerLeg.' + side], 0.13, MAIN, 'FrontLowerLeg.' + side)
    seg(T['FrontLowerLeg.' + side] + V(0, 0, 0.0), T['FrontLowerLeg.' + side] + V(0, 0, 0.16), 0.15, 0.13, HOOF, 'FrontLowerLeg.' + side, 8)
    # hind legs: thigh, gaskin, cannon
    seg(J['BackLeg.' + side] + V(0, 0, 0.1), J['BackUpperLeg.' + side], 0.36, 0.2, MAIN, 'BackLeg.' + side, 8, 0.8)
    seg(J['BackUpperLeg.' + side], J['BackLowerLeg.' + side], 0.21, 0.15, MAIN, 'BackUpperLeg.' + side, 8)
    ball(J['BackLowerLeg.' + side], 0.13, MAIN, 'BackLowerLeg.' + side)
    seg(J['BackLowerLeg.' + side], T['BackLowerLeg.' + side] + V(0, 0, 0.14), 0.13, 0.11, DARK, 'BackLowerLeg.' + side, 8)
    seg(T['BackLowerLeg.' + side], T['BackLowerLeg.' + side] + V(0, 0, 0.16), 0.15, 0.13, HOOF, 'BackLowerLeg.' + side, 8)
# tail
for a, b, r in (('Tail1', 'Tail2', 0.14), ('Tail2', 'Tail3', 0.15), ('Tail3', 'Tail4', 0.14), ('Tail4', 'Tail5', 0.12), ('Tail5', 'Tail6', 0.1)):
    seg(J[a], J[b], r, r * 0.9, HAIR, a, 6)
# saddle and blanket
blk(V(0, 0.15, 3.42), (1.5, 1.3, 0.12), CLOTH, 'Torso')
blk(V(0, 0.15, 3.5), (0.95, 0.95, 0.2), SADDLE, 'Torso')
for b, bone in PARTS:
    g = b.vertex_groups.new(name=bone); g.add([v.index for v in b.data.vertices], 1.0, 'REPLACE')
bpy.ops.object.select_all(action='DESELECT')
for o, _ in PARTS: o.select_set(True)
bpy.context.view_layer.objects.active = PARTS[0][0]
bpy.ops.object.join()
mesh = bpy.context.view_layer.objects.active; mesh.name = 'Horse'
mesh.parent = arm; mesh.matrix_parent_inverse = arm.matrix_world.inverted()
mod = mesh.modifiers.new('Armature', 'ARMATURE'); mod.object = arm
print('HORSE faces', len(mesh.data.polygons), 'dims', [round(v, 2) for v in mesh.dimensions], 'actions', len(bpy.data.actions))
if preview:
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 16; sc.cycles.use_denoising = False
    sc.render.resolution_x = 640; sc.render.resolution_y = 480
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
    cam.location = (8, -6, 5)
    t = bpy.data.objects.new('t', None); sc.collection.objects.link(t); t.location = (0, 0, 2.5)
    c = cam.constraints.new('TRACK_TO'); c.target = t; c.track_axis = 'TRACK_NEGATIVE_Z'; c.up_axis = 'UP_Y'
    l = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); l.data.energy = 4; l.rotation_euler = (math.radians(50), 0, math.radians(30)); sc.collection.objects.link(l)
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (0.5, 0.55, 0.6, 1)
    sc.render.filepath = preview; bpy.ops.render.render(write_still=True)
else:
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=True,
        bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, mesh_smooth_type='FACE', path_mode='STRIP')
    print('EXPORTED', dst)
