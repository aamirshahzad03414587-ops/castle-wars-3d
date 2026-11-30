# Builds the realistic-proportion human FBX files for Unity from the free sources in assets-src.
# Run: blender -b --python tools/build_humans.py -- <outdir>
import bpy, sys, os, math, json
out = sys.argv[sys.argv.index('--')+1]
S = '/workspace/castlewars3d/assets-src/'
V = S + 'vinish/knights/'
Q = S + 'quat/outfits/Modular Character Outfits - Fantasy[Standard]/Exports/glTF (Godot-Unreal)/Outfits/'
UBC = S + 'quat/ubc/Universal Base Characters[Standard]/'
HAIR = UBC + 'Hairstyles/Rigged to Head Bone/glTF (Godot -Unreal)/'

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def imp(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in list(new):
        if o.type == 'MESH' and o.name.startswith('Icosphere'):
            bpy.data.objects.remove(o, do_unlink=True); new.remove(o)
    arm = next((o for o in new if o.type == 'ARMATURE'), None)
    meshes = [o for o in new if o.type == 'MESH']
    return arm, meshes

def rebind(mesh, arm):
    mesh.parent = arm
    for m in mesh.modifiers:
        if m.type == 'ARMATURE': m.object = arm

def keep_materials(mesh, prefixes, keep=True):
    """Delete faces whose material name does (keep=False) or does not (keep=True) start with a prefix."""
    bpy.context.view_layer.objects.active = mesh
    import bmesh
    bm = bmesh.new(); bm.from_mesh(mesh.data)
    names = [m.name if m else '' for m in mesh.data.materials]
    kill = [f for f in bm.faces if (any(names[f.material_index].startswith(p) for p in prefixes)) != keep]
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    bm.to_mesh(mesh.data); bm.free()

def head_only(mesh, bones=('Head', 'neck_01')):
    import bmesh
    idx = [mesh.vertex_groups[b].index for b in bones if b in mesh.vertex_groups]
    bm = bmesh.new(); bm.from_mesh(mesh.data)
    dl = bm.verts.layers.deform.verify()
    kill = [v for v in bm.verts if sum(v[dl].get(i, 0.0) for i in idx) < 0.5]
    bmesh.ops.delete(bm, geom=kill, context='VERTS')
    bm.to_mesh(mesh.data); bm.free()

def decimate(meshes, ratio):
    for m in meshes:
        if len(m.data.polygons) < 1500: continue
        d = m.modifiers.new('dec', 'DECIMATE'); d.ratio = ratio
        bpy.context.view_layer.objects.active = m
        # decimate must come before the armature modifier
        while m.modifiers[0].name != 'dec': bpy.ops.object.modifier_move_up(modifier='dec')
        bpy.ops.object.modifier_apply(modifier='dec')

MANIFEST = {}

def upstream(sock, kind):
    if not sock.is_linked: return None
    n = sock.links[0].from_node
    if n.type == kind: return n
    for i in n.inputs:
        r = upstream(i, kind)
        if r: return r
    return None

def const_tint(sock):
    # a constant colour multiplied into the base colour (glTF baseColorFactor through a mix node)
    if not sock.is_linked: return list(sock.default_value)
    n = sock.links[0].from_node
    for i in n.inputs:
        if i.type == 'RGBA' and not i.is_linked:
            v = list(i.default_value)
            if v[:3] != [1.0, 1.0, 1.0] and n.type in ('MIX', 'MIX_RGB'): return v
        if i.is_linked and i.links[0].from_node.type != 'TEX_IMAGE':
            t = const_tint(i)
            if t: return t
    return None

def record(mat):
    if mat is None or not mat.use_nodes or mat.name in MANIFEST: return
    b = next((n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if b is None: return
    tex = upstream(b.inputs['Base Color'], 'TEX_IMAGE')
    nrm = upstream(b.inputs['Normal'], 'TEX_IMAGE')
    tint = const_tint(b.inputs['Base Color']) if b.inputs['Base Color'].is_linked else list(b.inputs['Base Color'].default_value)
    name = lambda t: bpy.path.clean_name(os.path.splitext(t.image.name)[0]) if t and t.image else ''
    MANIFEST[mat.name] = {'base': name(tex), 'normal': name(nrm), 'tint': [round(x, 4) for x in (tint or [1, 1, 1, 1])],
        'metallic': round(b.inputs['Metallic'].default_value, 3), 'roughness': round(b.inputs['Roughness'].default_value, 3)}

def export(name, arm):
    for c in arm.children:
        if c.type == 'MESH':
            for m in c.data.materials: record(m)
    texdir = os.path.join(out, 'Textures'); os.makedirs(texdir, exist_ok=True)
    for img in bpy.data.images:
        if img.size[0] == 0: continue
        if img.size[0] > 1024:
            img.scale(1024, max(1, int(img.size[1] * 1024 / img.size[0])))
        base = bpy.path.clean_name(os.path.splitext(img.name)[0])
        path = os.path.join(texdir, base + '.png')
        img.filepath_raw = path; img.file_format = 'PNG'
        img.save()
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    # glTF characters face -Y in Blender after import; turn them so Unity's +Z is their front
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    for c in arm.children: c.select_set(True)
    bpy.context.view_layer.objects.active = arm
    arm.rotation_mode = 'XYZ'
    arm.rotation_euler.z += math.pi * FLIP
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    for c in arm.children: c.select_set(True)
    path = os.path.join(out, name + '.fbx')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'},
        add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False,
        apply_scale_options='FBX_SCALE_UNITS', mesh_smooth_type='FACE', use_armature_deform_only=True)
    tris = sum(len(c.data.polygons) for c in arm.children if c.type == 'MESH')
    print('BUILT', name, tris, 'faces', os.path.getsize(path) // 1024, 'KB')

def knight(name, glb, shield_from=None, drop=(), ratio=0.45):
    reset()
    arm, meshes = imp(V + glb)
    for m in meshes:
        if drop: keep_materials(m, drop, keep=False)
    if shield_from:
        a2, m2 = imp(V + shield_from)
        for m in m2:
            keep_materials(m, ('Shield',), keep=True)
            rebind(m, arm)
        bpy.data.objects.remove(a2, do_unlink=True)
        meshes += m2
    decimate(meshes, ratio)
    export(name, arm)

def outfit(name, gltf, beard=True, hair='Hair_SimpleParted', ratio=0.6):
    reset()
    arm, meshes = imp(Q + gltf)
    a2, body = imp(UBC + 'Base Characters/Godot - UE/Superhero_Male_FullBody.gltf')
    for m in body:
        if m.name.startswith('SuperHero'): head_only(m)
        rebind(m, arm)
    bpy.data.objects.remove(a2, do_unlink=True)
    extra = []
    for h in ([hair] if hair else []) + (['Hair_Beard'] if beard else []):
        a3, hm = imp(HAIR + h + '.gltf')
        for m in hm: rebind(m, arm)
        if a3: bpy.data.objects.remove(a3, do_unlink=True)
        extra += hm
    decimate(meshes + body + extra, ratio)
    export(name, arm)

FLIP = float(os.environ.get('CW_FLIP', '1'))
os.makedirs(out, exist_ok=True)
knight('Swordsman', 'great-helm-knight.glb')
knight('Spearman', 'man-at-arms.glb', shield_from='great-helm-knight.glb')
knight('Rider', 'plate-armour-knight.glb')
knight('Commander', 'knight-commander.glb')
knight('BanditSwordsman', 'chain-mail-knight.glb')
knight('BanditSpearman', 'knight-errant.glb', shield_from='chain-mail-knight.glb')
knight('BanditRider', 'black-knight.glb')
knight('Townsman', 'squire.glb')
outfit('Archer', 'Male_Ranger.gltf', beard=False, hair=None)
outfit('Peasant', 'Male_Peasant.gltf', beard=True)
json.dump({'items': [dict(name=k, **v) for k, v in MANIFEST.items()]}, open(os.path.join(out, 'materials.json'), 'w'), indent=1)
print('MANIFEST', len(MANIFEST))
