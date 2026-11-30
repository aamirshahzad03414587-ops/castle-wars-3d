# Castle Wars estate buildings (t84u): farm, windmill, sawmill with a water wheel, quarry with a crane, mine, gold mine,
# barracks and smithy, modelled here in Blender in the same stone/timber style as the castle kit (tools/build_castle.py):
# Poly Haven CC0 photo textures (castle_wall_slates, medieval_blocks_02, rocky_trail, aerial_grass_rock) and the
# Quaternius Medieval Village MegaKit CC0 roof tiles, wood and plaster. Moving parts (sails, wheels, the crane boom)
# are kept as separate child meshes named Spin_* with their pivot at the origin, so Unity can turn them.
# Run: blender -b --python tools/build_estate.py -- <outdir> [preview.png]
import bpy, bmesh, sys, os, math, json, random
from mathutils import Vector, Matrix
_src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build_castle.py')).read()
exec(_src[:_src.index('BUILDS = {')])  # the castle kit's helpers: materials, box/cyl/cone, uv, record, MANIFEST

def Plaster(): return kit_mat('Wall_Plaster_Straight', 'MI_Plaster')
def Straw(): return flat_mat('MI_Straw', (0.60, 0.46, 0.22), 0.95)
def Wheat(): return flat_mat('MI_Wheat', (0.74, 0.58, 0.24), 0.9)
def Greens(): return flat_mat('MI_Greens', (0.22, 0.38, 0.14), 0.9)
def Cloth(): return flat_mat('MI_SailCloth', (0.80, 0.74, 0.62), 0.9)
def Iron(): return flat_mat('MI_Iron', (0.16, 0.16, 0.17), 0.5)
def Water(): return flat_mat('MI_MillWater', (0.16, 0.32, 0.40), 0.1)
def Gold(): return flat_mat('MI_GoldOre', (0.86, 0.66, 0.18), 0.35)
def Ember(): return flat_mat('MI_Ember', (0.95, 0.38, 0.08), 0.6)
def Rock(): return stone_mat('MI_RockFace', 'rocky_trail_diff_1k.jpg', 'rocky_trail_nor_gl_1k.jpg', 0.95)
def Soil(): return stone_mat('MI_Soil', 'rocky_trail_diff_1k.jpg', 'rocky_trail_nor_gl_1k.jpg', 1.0)
def Turf(): return stone_mat('MI_Turf', 'aerial_grass_rock_diff_1k.jpg', 'aerial_grass_rock_nor_gl_1k.jpg', 1.0)

SPIN = {}  # name -> (pivot, [objects])
def spin(name, pivot, objs):
    g = SPIN.setdefault(name, (Vector(pivot), []))
    for o in objs:
        if o in PARTS: PARTS.remove(o)
        g[1].append(o)

def transform(o, m):
    o.data.transform(m); o.data.update()
    uv(o, 'box')

def beam(a, b, t, mat, name='beam', tz=None):
    """A square timber from point a to point b, t thick."""
    a, b = Vector(a), Vector(b)
    d = b - a; L = d.length
    o = box(t, t if tz is None else tz, L, 0, 0, 0, mat, name)
    rot = d.normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
    o.data.transform(rot); o.data.transform(Matrix.Translation(a)); o.data.update(); uv(o, 'box')
    return o

def hcyl(r, length, centre, axis, mat, seg=16, name='hcyl'):
    """A cylinder lying along 'x' or 'y' through centre."""
    o = cyl(r, length, 0, 0, -length / 2, mat, seg, name)
    m = Matrix.Rotation(math.radians(90), 4, 'Y' if axis == 'x' else 'X')
    o.data.transform(m); o.data.transform(Matrix.Translation(Vector(centre))); o.data.update(); uv(o, 'box')
    return o

def gable(w, d, h, x, y, z, mat=None, over=0.45, name='roof'):
    """A pitched roof over a w (x) by d (y) box, ridge along y, eaves overhanging."""
    mat = mat or Tiles()
    bm = bmesh.new()
    W, D = w / 2 + over, d / 2 + over
    v = [bm.verts.new(p) for p in [(-W, -D, 0), (W, -D, 0), (0, -D, h), (-W, D, 0), (W, D, 0), (0, D, h)]]
    for f in [(0, 1, 2), (5, 4, 3), (0, 2, 5, 3), (1, 4, 5, 2), (0, 3, 4, 1)]: bm.faces.new([v[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for vv in bm.verts: vv.co += Vector((x, y, z))
    o = obj_from_bm(bm, name, mat)
    for dd in o.data.uv_layers.active.data: dd.uv = (dd.uv[0] * 2.0, dd.uv[1] * 2.0)
    # gable ends in plaster-and-timber
    return o

def timber_house(w, d, h, x=0, y=0, wall=None, roof_h=None, door=True):
    wall = wall or Plaster()
    box(w + 0.6, d + 0.6, 0.6, x, y, 0, Blocks(), 'plinth')
    box(w, d, h, x, y, 0.6, wall, 'walls')
    for cx in (-w / 2, w / 2):
        for cy in (-d / 2, d / 2): box(0.3, 0.3, h, x + cx, y + cy, 0.6, Wood(), 'post')
    box(w + 0.1, 0.25, 0.25, x, y - d / 2, 0.6 + h - 0.25, Wood(), 'plate'); box(w + 0.1, 0.25, 0.25, x, y + d / 2, 0.6 + h - 0.25, Wood(), 'plate')
    box(w + 0.1, 0.25, 0.25, x, y - d / 2, 0.6 + h * 0.5, Wood(), 'rail')
    # gable triangles closing the roof ends
    rh = roof_h or w * 0.55
    bm = bmesh.new()
    for sy in (-1, 1):
        a = bm.verts.new((x - w / 2, y + sy * d / 2, 0.6 + h)); b = bm.verts.new((x + w / 2, y + sy * d / 2, 0.6 + h)); c = bm.verts.new((x, y + sy * d / 2, 0.6 + h + rh))
        bm.faces.new((a, b, c) if sy < 0 else (c, b, a))
    obj_from_bm(bm, 'gable ends', wall)
    gable(w, d, rh, x, y, 0.6 + h)
    if door:
        box(1.3, 0.14, 2.1, x, y - d / 2 - 0.05, 0.6, Dark(), 'doorway'); box(1.15, 0.1, 2.0, x, y - d / 2 - 0.1, 0.6, Wood(), 'door')
        for t in (-w / 3, w / 3):
            box(0.8, 0.12, 0.8, x + t, y - d / 2 - 0.05, 0.6 + h * 0.45, Dark(), 'window')
            box(0.95, 0.14, 0.12, x + t, y - d / 2 - 0.07, 0.6 + h * 0.45 - 0.1, Wood(), 'sill')

def fence(points, h=1.0, mat=None):
    mat = mat or Wood()
    for a, b in zip(points, points[1:]):
        a, b = Vector(a), Vector(b)
        n = max(1, int((b - a).length / 1.6))
        for i in range(n + 1):
            p = a + (b - a) * (i / n)
            box(0.16, 0.16, h, p.x, p.y, 0, mat, 'fencepost')
        for z in (h * 0.45, h * 0.85):
            beam((a.x, a.y, z), (b.x, b.y, z), 0.1, mat, 'fencerail')

# ---------------- buildings ----------------

def farm():
    random.seed(3)
    timber_house(5.0, 4.0, 2.8, -3.4, 3.2)
    box(1.0, 1.0, 5.6, -5.0, 4.6, 0, Blocks(), 'chimney')
    # three fields: wheat, wheat, greens; soil beds with crop rows
    fields = [(-3.0, -3.2, Wheat(), 'wheat'), (3.2, -3.2, Wheat(), 'wheat'), (3.2, 3.0, Greens(), 'greens')]
    for fx, fy, mat, kind in fields:
        box(5.2, 4.6, 0.18, fx, fy, 0, Soil(), 'bed')
        for r in range(6):
            yy = fy - 1.9 + r * 0.76
            if kind == 'wheat':
                box(4.8, 0.42, 0.75 + random.random() * 0.1, fx, yy, 0.18, mat, 'wheat row')
            else:
                for c in range(7): box(0.45, 0.45, 0.35, fx - 2.1 + c * 0.7, yy, 0.18, mat, 'cabbage')
    fence([(-6, -6), (6, -6), (6, 6), (0.4, 6)], 0.9)
    fence([(-6, -6), (-6, 0.2)], 0.9)
    # haystack and a scarecrow
    cyl(0.9, 1.2, 0.2, 0.9, 0, Straw(), 14, 'hay'); cone_m = cyl(0.95, 0.9, 0.2, 0.9, 1.2, Straw(), 14, 'haytop', r2=0.1)
    beam((3.2, -3.2, 0), (3.2, -3.2, 2.0), 0.12, Wood(), 'scarecrow'); beam((2.5, -3.2, 1.55), (3.9, -3.2, 1.55), 0.1, Wood(), 'arms')
    box(0.5, 0.35, 0.6, 3.2, -3.2, 1.2, Straw(), 'coat')

def windmill():
    cyl(2.5, 0.8, 0, 0, 0, Blocks(), 20, 'plinth')
    cyl(2.2, 8.2, 0, 0, 0.8, Slate(), 20, 'tower', r2=1.6)
    cyl(1.95, 0.4, 0, 0, 9.0, Wood(), 20, 'cap ring')
    cyl(2.05, 2.4, 0, 0, 9.4, Tiles(), 20, 'cap', r2=0.15)
    arch_door(0, -2.15, 0.8, 1.2, 2.3, 'y-')
    for z in (4.0, 6.6): box(0.5, 0.12, 0.7, 0, -2.0 + (z - 0.8) * 0.06, z, Dark(), 'window')
    # sails: four lattice arms with cloth, pivot on the hub at the cap's front
    hub = Vector((0, -2.3, 9.6))
    parts = [hcyl(0.35, 0.8, hub, 'y', Wood(), 12, 'hub'), hcyl(0.14, 1.4, hub + Vector((0, 0.6, 0)), 'y', Wood(), 8, 'axle')]
    for k in range(4):
        a = math.radians(45 + 90 * k)
        d = Vector((math.cos(a), 0, math.sin(a)))
        side = Vector((-math.sin(a), 0, math.cos(a)))
        parts.append(beam(hub, hub + d * 5.6, 0.2, Wood(), 'arm'))
        # cloth panel beside the arm
        bm = bmesh.new()
        p = [hub + d * 1.2 + side * 0.15, hub + d * 5.4 + side * 0.15, hub + d * 5.4 + side * 1.25, hub + d * 1.2 + side * 1.0]
        vs = [bm.verts.new(q + Vector((0, -0.05, 0))) for q in p]; bm.faces.new(vs)
        vs2 = [bm.verts.new(q + Vector((0, 0.02, 0))) for q in reversed(p)]; bm.faces.new(vs2)
        parts.append(obj_from_bm(bm, 'sail', Cloth()))
        for t in (2.2, 3.4, 4.6): parts.append(beam(hub + d * t, hub + d * t + side * 1.2, 0.07, Wood(), 'lath'))
    spin('Spin_Disc_Sails', hub, parts)

def sawmill():
    timber_house(7.0, 5.0, 3.0, -0.8, 0.6, wall=Wood())
    # the mill race: a stone-lined channel running past the east wall, with water
    box(2.4, 13.0, 0.5, 4.6, 0, 0, Blocks(), 'race bed')
    box(0.4, 13.0, 0.9, 3.4, 0, 0, Blocks(), 'race wall'); box(0.4, 13.0, 0.9, 5.8, 0, 0, Blocks(), 'race wall')
    box(2.0, 13.0, 0.1, 4.6, 0, 0.55, Water(), 'water')
    # undershot wheel turning in the race (axle along x)
    c = Vector((4.6, 0.6, 2.1))
    parts = [hcyl(0.3, 1.6, c, 'x', Wood(), 12, 'hub')]
    for side in (-0.5, 0.5):
        for k in range(12):
            a0 = 2 * math.pi * k / 12; a1 = 2 * math.pi * (k + 1) / 12
            p0 = c + Vector((side, math.cos(a0) * 1.9, math.sin(a0) * 1.9)); p1 = c + Vector((side, math.cos(a1) * 1.9, math.sin(a1) * 1.9))
            parts.append(beam(p0, p1, 0.16, Wood(), 'rim'))
    for k in range(12):
        a = 2 * math.pi * k / 12
        r = Vector((0, math.cos(a), math.sin(a)))
        parts.append(beam(c + r * 0.3, c + r * 1.9, 0.12, Wood(), 'spoke'))
        o = box(1.2, 0.08, 0.6, 0, 0, -0.3, Wood(), 'paddle')
        m = Matrix.Translation(c + r * 1.95) @ Matrix.Rotation(a + math.pi / 2, 4, 'X')
        o.data.transform(m); o.data.update(); uv(o, 'box'); parts.append(o)
    spin('Spin_Disc_Wheel', c, parts)
    beam((3.3, 0.6, 2.1), (2.7, 0.6, 2.1), 0.25, Wood(), 'shaft')
    # log piles and a saw bench in the yard
    for i in range(5): hcyl(0.32, 4.0, (-1.2 + (i % 3) * 0.66 + (0.33 if i >= 3 else 0), -4.6, 0.32 + (0.56 if i >= 3 else 0)), 'x', Wood(), 10, 'log')
    for i in range(3): hcyl(0.28, 3.2, (-4.8, -1.5 + i * 0.6, 0.28), 'y', Wood(), 10, 'log')
    box(3.0, 0.8, 0.8, 0.2, -2.6, 0, Wood(), 'bench'); box(0.04, 0.9, 0.5, 0.2, -2.6, 0.8, Iron(), 'saw')

def quarry():
    random.seed(7)
    # a cut rock face at the back with stepped ledges down to the floor
    box(12.0, 3.5, 6.0, 0, 4.2, 0, Rock(), 'rock face')
    box(11.0, 2.4, 4.0, 0, 1.8, 0, Rock(), 'ledge 1')
    box(9.0, 2.0, 2.0, 0.3, -0.2, 0, Rock(), 'ledge 2')
    for i in range(10):
        s = 0.6 + random.random() * 0.9
        o = box(s, s * 0.9, s * 0.8, -5.5 + random.random() * 11, 5.8 + random.random() * 0.6, 6.0 - 0.2, Rock(), 'crag')
    box(12.0, 9.0, 0.08, 0, -1.0, 0, Soil(), 'floor')
    # stacks of cut blocks
    for i in range(6):
        x = -4.6 + (i % 3) * 1.05; z = 0 if i < 3 else 0.75
        box(0.95, 0.95, 0.72, x + (0.5 if i >= 3 else 0), -3.6, z, Blocks(), 'block')
    for i in range(3): box(1.4, 0.9, 0.7, 3.8, -3.2 + i * 1.0, 0, Blocks(), 'slab')
    # a timber crane: mast and a boom that swings
    box(1.6, 1.6, 0.4, 2.2, -1.0, 0, Blocks(), 'crane base')
    beam((2.2, -1.0, 0.4), (2.2, -1.0, 6.5), 0.3, Wood(), 'mast')
    for a in (0, 2.1, 4.2): beam((2.2 + math.cos(a) * 1.2, -1.0 + math.sin(a) * 1.2, 0.4), (2.2, -1.0, 3.6), 0.14, Wood(), 'brace')
    piv = Vector((2.2, -1.0, 6.2))
    parts = [beam(piv + Vector((-1.8, 0, 0)), piv + Vector((4.2, 0, 0.6)), 0.24, Wood(), 'boom'),
             beam(piv + Vector((4.0, 0, 0.55)), piv + Vector((4.0, 0, -3.2)), 0.03, Iron(), 'rope'),
             box(0.7, 0.7, 0.55, piv.x + 4.0, piv.y, piv.z - 3.75, Blocks(), 'load'),
             box(0.9, 0.9, 0.7, piv.x - 1.8, piv.y, piv.z - 0.5, Blocks(), 'counterweight')]
    spin('Spin_Up_Boom', piv, parts)
    # a cart
    box(1.6, 1.0, 0.6, -1.8, -4.9, 0.45, Wood(), 'cart')
    for dx in (-0.55, 0.55):
        for dy in (-0.55, 0.55): hcyl(0.32, 0.12, (-1.8 + dx, -4.9 + dy, 0.32), 'y', Wood(), 12, 'wheel')

def mine(gold=False):
    random.seed(11 if gold else 5)
    # a rocky hill with a timbered adit in its face
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    for v in bm.verts:
        n = math.sin(v.co.x * 3.1 + 1.3) * math.cos(v.co.y * 2.7) * 0.12 + random.uniform(-0.05, 0.05)
        v.co = Vector((v.co.x * 6.0 * (1 + n), v.co.y * 4.6 * (1 + n) + 1.6, max(-0.1, v.co.z) * 4.6 * (1 + n)))
    hill = obj_from_bm(bm, 'hill', Rock())
    # grassy shoulders
    for (x, y, s) in [(-4.5, 3.0, 2.6), (4.2, 3.6, 2.2), (0.5, 5.2, 2.8)]:
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=s)
        for v in bm.verts: v.co = Vector((v.co.x + x, v.co.y + y, max(0, v.co.z) * 0.7 + 1.2))
        obj_from_bm(bm, 'turf', Turf())
    # the adit: dark mouth, timber frame
    box(2.4, 2.0, 2.6, 0, -2.4, 0, Dark(), 'adit')
    for x in (-1.35, 1.35): beam((x, -3.3, 0), (x, -3.3, 2.9), 0.32, Wood(), 'post')
    beam((-1.7, -3.3, 2.9), (1.7, -3.3, 2.9), 0.36, Wood(), 'lintel')
    for x in (-1.35, 1.35): beam((x, -3.3, 2.6), (x * 0.4, -3.3, 2.9), 0.16, Wood(), 'knee')
    # rails out of the mine and an ore cart
    for x in (-0.45, 0.45): box(0.08, 6.0, 0.1, x, -5.6, 0.12, Iron(), 'rail')
    for i in range(8): box(1.3, 0.22, 0.12, 0, -2.9 - i * 0.75, 0, Wood(), 'sleeper')
    box(1.2, 1.5, 0.7, 0, -6.4, 0.35, Wood(), 'ore cart')
    box(1.0, 1.3, 0.25, 0, -6.4, 1.0, Gold() if gold else Rock(), 'ore')
    for dx in (-0.5, 0.5):
        for dy in (-0.5, 0.5): hcyl(0.22, 0.1, (dx * 1.15, -6.4 + dy, 0.24), 'x', Iron(), 10, 'wheel')
    # spoil heap and ore pile
    cyl(1.6, 1.0, -3.8, -4.2, 0, Rock(), 12, 'spoil', r2=0.3)
    cyl(1.1, 0.8, 3.4, -4.6, 0, Gold() if gold else Iron(), 10, 'ore pile', r2=0.2)
    # a hoist wheel over the adit that turns
    c = Vector((0, -3.3, 3.9))
    beam((-0.6, -3.3, 2.9), (0, -3.3, 4.1), 0.14, Wood(), 'hoist leg'); beam((0.6, -3.3, 2.9), (0, -3.3, 4.1), 0.14, Wood(), 'hoist leg')
    parts = []
    for k in range(10):
        a0 = 2 * math.pi * k / 10; a1 = 2 * math.pi * (k + 1) / 10
        parts.append(beam(c + Vector((math.cos(a0) * 0.8, -0.2, math.sin(a0) * 0.8)), c + Vector((math.cos(a1) * 0.8, -0.2, math.sin(a1) * 0.8)), 0.1, Wood(), 'rim'))
    for k in range(4):
        a = math.pi * k / 4
        parts.append(beam(c + Vector((-math.cos(a) * 0.8, -0.2, -math.sin(a) * 0.8)), c + Vector((math.cos(a) * 0.8, -0.2, math.sin(a) * 0.8)), 0.07, Wood(), 'spoke'))
    spin('Spin_Disc_Hoist', c + Vector((0, -0.2, 0)), parts)
    if gold:
        for i in range(14):
            a = random.uniform(-2.6, 2.6); z = random.uniform(1.0, 3.6)
            box(0.25, 0.25, 0.25, math.sin(a) * 5.2, 1.6 - math.cos(a) * 3.9 + 0.2, z, Gold(), 'gold vein')

def barracks():
    w, d, h = 10.0, 6.0, 3.8
    box(w + 0.8, d + 0.8, 0.8, 0, 1.0, 0, Blocks(), 'plinth')
    box(w, d, h, 0, 1.0, 0.8, Slate(), 'hall')
    box(w + 0.3, d + 0.3, 0.3, 0, 1.0, 0.8 + h - 0.3, Blocks(), 'course')
    bm = bmesh.new()
    for sx in (-1, 1):
        a = bm.verts.new((sx * w / 2, 1.0 - d / 2, 0.8 + h)); b = bm.verts.new((sx * w / 2, 1.0 + d / 2, 0.8 + h)); c = bm.verts.new((sx * w / 2, 1.0, 0.8 + h + 2.8))
        bm.faces.new((a, c, b) if sx < 0 else (b, c, a))
    obj_from_bm(bm, 'gable ends', Slate())
    # ridge along x
    bm = bmesh.new(); W, D, H = w / 2 + 0.5, d / 2 + 0.5, 2.8
    v = [bm.verts.new(p) for p in [(-W, -D, 0), (-W, D, 0), (-W, 0, H), (W, -D, 0), (W, D, 0), (W, 0, H)]]
    for f in [(0, 2, 1), (3, 4, 5), (0, 3, 5, 2), (1, 2, 5, 4), (0, 1, 4, 3)]: bm.faces.new([v[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for vv in bm.verts: vv.co += Vector((0, 1.0, 0.8 + h))
    o = obj_from_bm(bm, 'roof', Tiles())
    for dd in o.data.uv_layers.active.data: dd.uv = (dd.uv[0] * 2.0, dd.uv[1] * 2.0)
    arch_door(0, 1.0 - d / 2, 0.8, 1.8, 2.9, 'y-')
    for t in (-3.6, -2.0, 2.0, 3.6): slit(t, 1.0 - d / 2, 2.0, 'y-')
    box(1.4, 1.4, 7.0, w / 2 - 0.4, 1.0 - d / 2 + 0.4, 0, Slate(), 'flag tower')
    merlons_rect(1.6, 1.6, 7.0, w / 2 - 0.4, 1.0 - d / 2 + 0.4, mw=0.4, mh=0.5, thick=0.3, gap=0.4)
    # the drill yard in front: packed earth, a rack of spears, straw dummies
    box(w, 4.2, 0.06, 0, -4.2, 0, Soil(), 'yard')
    for i in range(3):
        x = -3 + i * 3
        beam((x, -4.8, 0), (x, -4.8, 1.7), 0.12, Wood(), 'dummy post'); box(0.55, 0.4, 0.8, x, -4.8, 0.9, Straw(), 'dummy')
        beam((x - 0.5, -4.8, 1.35), (x + 0.5, -4.8, 1.35), 0.08, Wood(), 'dummy arms')
    for i in range(6): beam((-4.6 + i * 0.25, -2.6, 0), (-4.6 + i * 0.25, -2.9, 2.4), 0.06, Wood(), 'spear')
    beam((-4.8, -2.7, 1.2), (-3.2, -2.7, 1.2), 0.1, Wood(), 'rack')

def smithy():
    timber_house(5.0, 4.0, 2.8, -1.0, 1.6, wall=Plaster())
    box(1.3, 1.3, 6.2, 1.2, 3.0, 0, Blocks(), 'chimney'); box(1.5, 1.5, 0.3, 1.2, 3.0, 6.2, Blocks(), 'chimney cap')
    # open forge under a lean-to
    for x in (2.2, 4.6):
        for y in (-2.0, 0.8): beam((x, y, 0), (x, y, 2.6), 0.2, Wood(), 'post')
    bm = bmesh.new()
    v = [bm.verts.new(p) for p in [(1.9, -2.5, 2.6), (5.0, -2.5, 2.3), (5.0, 1.2, 2.3), (1.9, 1.2, 2.9)]]
    bm.faces.new(v); bm.faces.new(list(reversed([bm.verts.new(p.co + Vector((0, 0, 0.12))) for p in v])))
    o = obj_from_bm(bm, 'lean-to', Tiles())
    box(1.6, 1.2, 0.9, 3.4, -0.2, 0, Blocks(), 'forge'); box(1.1, 0.8, 0.08, 3.4, -0.2, 0.9, Ember(), 'coals')
    box(0.5, 0.3, 0.5, 3.4, -1.6, 0, Wood(), 'block'); box(0.7, 0.25, 0.25, 3.4, -1.6, 0.5, Iron(), 'anvil')
    cyl(0.45, 0.7, 4.4, -1.4, 0, Wood(), 12, 'quench tub'); cyl(0.4, 0.05, 4.4, -1.4, 0.66, Water(), 12, 'quench water')

def ico(r, x, y, z, mat, sx=1.0, sy=1.0, sz=1.0, sub=2, name='ico', jitter=0.0, seed=0):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    rnd = random.Random(seed)
    for v in bm.verts:
        k = 1.0 + (rnd.uniform(-jitter, jitter) if jitter else 0.0)
        v.co = Vector((v.co.x * sx * k + x, v.co.y * sy * k + y, v.co.z * sz * k + z))
    return obj_from_bm(bm, name, mat, 'box')

def sheep():
    """t87u: a woolly sheep for the farm pens (about 1.1 m long), lumpy fleece, dark face and legs; faces -Y."""
    wool = flat_mat('MI_Wool', (0.86, 0.82, 0.72), 0.95)
    face = flat_mat('MI_SheepFace', (0.12, 0.10, 0.09), 0.8)
    ico(0.42, 0, 0.05, 0.62, wool, 1.0, 1.35, 0.85, 2, 'fleece', 0.07, 3)
    for i, (dx, dy, dz) in enumerate([(0.18, -0.25, 0.78), (-0.2, -0.05, 0.82), (0.15, 0.3, 0.8), (-0.12, 0.42, 0.72), (0.0, 0.1, 0.9)]):
        ico(0.2, dx, dy, dz, wool, 1, 1, 1, 1, 'tuft', 0.1, 10 + i)
    ico(0.15, 0, -0.62, 0.78, face, 0.8, 1.25, 0.95, 2, 'head')
    ico(0.13, 0, -0.5, 0.88, wool, 1.1, 0.9, 0.8, 1, 'cap', 0.05, 7)
    box(0.16, 0.05, 0.07, 0.16, -0.55, 0.86, face, 'ear'); box(0.16, 0.05, 0.07, -0.16, -0.55, 0.86, face, 'ear')
    for x in (-0.18, 0.18):
        for y in (-0.32, 0.36):
            cyl(0.055, 0.42, x, y, 0.0, face, 8, 'leg')
    ico(0.09, 0, 0.62, 0.66, wool, 1, 1, 1, 1, 'tail')

def gauntlet():
    """t87u: the tutorial's golden gauntlet, index finger pointing straight down at the origin (about 1.6 m tall)."""
    g = flat_mat('MI_GuideGold', (0.98, 0.70, 0.20), 0.35)
    g.node_tree.nodes['Principled BSDF'].inputs['Metallic'].default_value = 0.35
    trim = flat_mat('MI_GuideTrim', (0.62, 0.34, 0.08), 0.5)
    # the pointing finger: three segments down to a rounded tip at z=0
    cyl(0.085, 0.30, 0, 0, 0.05, g, 12, 'tip', r2=0.095); ico(0.085, 0, 0, 0.07, g, 1, 1, 1, 1, 'tip round')
    cyl(0.1, 0.28, 0, 0, 0.36, g, 12, 'mid'); ico(0.1, 0, 0, 0.36, trim, 1, 1, 0.6, 1, 'knuckle')
    cyl(0.11, 0.26, 0, 0, 0.64, g, 12, 'base'); ico(0.11, 0, 0, 0.64, trim, 1, 1, 0.6, 1, 'knuckle')
    # the back of the hand and the curled fingers
    ico(0.32, 0.18, 0.02, 1.02, g, 1.0, 0.62, 0.85, 2, 'hand')
    for i in range(3):
        x = 0.22 + i * 0.13
        ico(0.1, x, -0.05, 0.78, g, 1, 1.15, 1, 1, 'curl'); ico(0.08, x, -0.12, 0.88, trim, 1, 1, 1, 1, 'curl nail')
    beam((0.0, -0.05, 1.0), (-0.12, -0.22, 0.86), 0.12, g, 'thumb'); ico(0.08, -0.12, -0.22, 0.86, g, 1, 1, 1, 1, 'thumb tip')
    # a flared cuff with a rolled rim
    cyl(0.27, 0.42, 0.2, 0.03, 1.22, g, 16, 'cuff', r2=0.36)
    cyl(0.38, 0.08, 0.2, 0.03, 1.62, trim, 16, 'cuff rim')
    cyl(0.29, 0.06, 0.2, 0.03, 1.2, trim, 16, 'wrist band')

def chest(open_=False):
    """t87u: the chapter reward chest, timber with iron bands and gold corners (about 1.2 m wide); faces -Y."""
    w, d, h = 1.2, 0.8, 0.62
    gold = flat_mat('MI_GuideGold', (0.98, 0.70, 0.20), 0.35)
    box(w, d, h, 0, 0, 0, Wood(), 'chest body')
    for x in (-0.38, 0.38):
        box(0.08, d + 0.04, h + 0.02, x, 0, -0.01, Iron(), 'band')
    for x in (-w / 2, w / 2):
        for y in (-d / 2, d / 2): box(0.12, 0.12, h + 0.04, x, y, -0.02, gold, 'corner')
    box(0.18, 0.06, 0.2, 0, -d / 2 - 0.03, h - 0.24, gold, 'lock')
    if not open_:
        hcyl(d / 2, w, (0, 0, h), 'x', Wood(), 16, 'lid')
        for x in (-0.38, 0.38): hcyl(d / 2 + 0.03, 0.08, (x, 0, h), 'x', Iron(), 16, 'lid band')
    else:
        # the lid thrown back, a heap of coin and a jewel inside
        lid = hcyl(d / 2, w, (0, 0, 0), 'x', Wood(), 16, 'lid')
        transform(lid, Matrix.Translation((0, d / 2 + 0.05, h + 0.3)) @ Matrix.Rotation(math.radians(-70), 4, 'X'))
        ico(0.5, 0, 0, h - 0.05, gold, 1.0, 0.6, 0.45, 2, 'coins', 0.06, 5)
        for k in range(9):
            a = k * 0.7
            cyl(0.07, 0.02, math.cos(a) * 0.35, math.sin(a) * 0.22, h + 0.08 + (k % 3) * 0.04, gold, 10, 'coin')
        ico(0.09, 0.12, -0.05, h + 0.2, flat_mat('MI_Jewel', (0.75, 0.08, 0.12), 0.2), 1, 1, 1, 1, 'jewel')

BUILDS = {
    'Estate_Sheep': sheep, 'Estate_Gauntlet': gauntlet, 'Estate_Chest': chest, 'Estate_ChestOpen': lambda: chest(True), 'Estate_Farm': farm, 'Estate_Windmill': windmill, 'Estate_Sawmill': sawmill, 'Estate_Quarry': quarry,
    'Estate_Mine': lambda: mine(False), 'Estate_GoldMine': lambda: mine(True), 'Estate_Barracks': barracks, 'Estate_Smithy': smithy,
}

def finish_estate(name):
    objs = list(PARTS)
    for o in objs + [o for g in SPIN.values() for o in g[1]]:
        for m in o.data.materials: record(m)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    texdir = os.path.join(out, 'Textures'); os.makedirs(texdir, exist_ok=True)
    for img in bpy.data.images:
        if img.size[0] == 0: continue
        if img.size[0] > 1024: img.scale(1024, max(1, int(img.size[1] * 1024 / img.size[0])))
        img.filepath_raw = os.path.join(texdir, bpy.path.clean_name(os.path.splitext(img.name)[0]) + '.png'); img.file_format = 'PNG'; img.save()
    kids = []
    for sname, (pivot, parts) in SPIN.items():
        bpy.ops.object.select_all(action='DESELECT')
        for o in parts: o.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        k = bpy.context.view_layer.objects.active; k.name = sname
        k.data.transform(Matrix.Translation(-pivot)); k.location = pivot
        k.parent = obj
        kids.append(k)
    if not preview:
        bpy.ops.object.select_all(action='DESELECT'); obj.select_set(True)
        for k in kids: k.select_set(True)
        path = os.path.join(out, name + '.fbx')
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, path_mode='STRIP', apply_scale_options='FBX_SCALE_UNITS',
            bake_anim=False, mesh_smooth_type='FACE', axis_forward='-Z', axis_up='Y', bake_space_transform=True)
    print('ESTATE', name, sum(len(o.data.polygons) for o in [obj] + kids), 'faces', [round(v, 2) for v in obj.dimensions], [k.name for k in kids])
    return obj

os.makedirs(out, exist_ok=True)
names = os.environ.get('CW_ESTATE', ','.join(BUILDS)).split(',')
for n in names:
    reset(); PARTS.clear(); SPIN.clear()
    BUILDS[n]()
    o = finish_estate(n)
    if preview:
        sc = bpy.context.scene
        sc.render.engine = 'CYCLES'; sc.cycles.samples = 16; sc.cycles.use_denoising = False
        sc.render.resolution_x = 640; sc.render.resolution_y = 480
        cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
        dist = max(o.dimensions) * 1.7
        cam.location = (dist * 0.55, -dist * 0.85, dist * 0.6)
        tgt = bpy.data.objects.new('tgt', None); sc.collection.objects.link(tgt); tgt.location = (0, 0, o.dimensions.z * 0.3)
        c = cam.constraints.new('TRACK_TO'); c.target = tgt; c.track_axis = 'TRACK_NEGATIVE_Z'; c.up_axis = 'UP_Y'
        l = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); l.data.energy = 4; l.rotation_euler = (math.radians(50), 0, math.radians(30)); sc.collection.objects.link(l)
        w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (0.5, 0.55, 0.6, 1)
        sc.render.filepath = preview.replace('.png', '_' + n + '.png'); bpy.ops.render.render(write_still=True)
if not preview:
    json.dump({'items': [dict(name=k, **v) for k, v in MANIFEST.items()]}, open(os.path.join(out, 'materials.json'), 'w'), indent=1)
    print('MANIFEST', len(MANIFEST))
