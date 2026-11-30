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
    if LOWPOLY: sub = min(sub, 1)  # faceted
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

# ---------------- t88u: unique halls (academy, hospital, tavern, warehouse, market, embassy, watchtower, gatehouse) ----------------
# Same kit and textures as the estate halls. Idle parts: Spin_Flag_* (cloth swinging about its pole),
# Spin_Sway_* (hanging signs and linen rocking about their hinge), Spin_Turn_* (turning steadily about the vertical),
# Spin_Up_* (slow swing about the vertical, like the quarry crane).
def ClothRed(): return flat_mat('MI_ClothRed', (0.55, 0.10, 0.08), 0.9)
def ClothBlue(): return flat_mat('MI_ClothBlue', (0.12, 0.22, 0.52), 0.9)
def ClothGreen(): return flat_mat('MI_ClothGreen', (0.18, 0.40, 0.18), 0.9)
def ClothCream(): return flat_mat('MI_ClothCream', (0.86, 0.80, 0.66), 0.9)
def Copper(): return flat_mat('MI_Copper', (0.30, 0.55, 0.47), 0.45)
def Marble(): return flat_mat('MI_Marble', (0.86, 0.84, 0.79), 0.55)
def Herb(): return flat_mat('MI_Herb', (0.50, 0.32, 0.62), 0.9)
def Bloom(): return flat_mat('MI_Bloom', (0.92, 0.80, 0.25), 0.9)
def Sack(): return flat_mat('MI_Sack', (0.62, 0.50, 0.34), 0.95)

_FLAGS = [0]
def flag(x, y, z0, h, mat, w=1.3, fh=0.85, dx=1.0, dy=0.0, pole=0.12):
    """A pole with a cloth flag that swings about the pole (Spin_Flag_n)."""
    beam((x, y, z0), (x, y, z0 + h), pole, Wood(), 'pole')
    ico(pole * 0.9, x, y, z0 + h + 0.05, Gold(), 1, 1, 1, 1, 'finial')
    c = box(w, 0.05, fh, 0, 0, 0, mat, 'flag')
    yaw = math.atan2(dy, dx)
    transform(c, Matrix.Translation((x, y, z0 + h - fh - 0.12)) @ Matrix.Rotation(yaw, 4, 'Z') @ Matrix.Translation((w / 2, 0, 0)))
    _FLAGS[0] += 1
    spin('Spin_Flag_%d' % _FLAGS[0], (x, y, z0 + h), [c])

def banner(x, y, z_top, mat, w=0.9, h=2.4, face='y-'):
    """A long cloth banner hanging from a short rod, swaying about the rod (Spin_Sway_n)."""
    _FLAGS[0] += 1
    sgn = -1 if face[1] == '-' else 1
    if face[0] == 'y':
        rod = beam((x - w / 2 - 0.1, y + sgn * 0.12, z_top), (x + w / 2 + 0.1, y + sgn * 0.12, z_top), 0.07, Wood(), 'rod')
        c = box(w, 0.05, h, x, y + sgn * 0.15, z_top - h, mat, 'banner')
        t = box(w * 0.5, 0.06, 0.5, x, y + sgn * 0.15, z_top - h - 0.35, mat, 'banner tail')
    else:
        rod = beam((x + sgn * 0.12, y - w / 2 - 0.1, z_top), (x + sgn * 0.12, y + w / 2 + 0.1, z_top), 0.07, Wood(), 'rod')
        c = box(0.05, w, h, x + sgn * 0.15, y, z_top - h, mat, 'banner')
        t = box(0.06, w * 0.5, 0.5, x + sgn * 0.15, y, z_top - h - 0.35, mat, 'banner tail')
    spin('Spin_Sway_%d' % _FLAGS[0], (x, y + sgn * 0.15, z_top) if face[0] == 'y' else (x + sgn * 0.15, y, z_top), [c, t])

def roof_x(w, d, h, x, y, z, mat=None, over=0.5, ends=None):
    """Pitched roof over a w x d box with the ridge along x."""
    bm = bmesh.new(); W, D = w / 2 + over, d / 2 + over
    v = [bm.verts.new(p) for p in [(-W, -D, 0), (-W, D, 0), (-W, 0, h), (W, -D, 0), (W, D, 0), (W, 0, h)]]
    for f in [(0, 2, 1), (3, 4, 5), (0, 3, 5, 2), (1, 2, 5, 4), (0, 1, 4, 3)]: bm.faces.new([v[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for vv in bm.verts: vv.co += Vector((x, y, z))
    o = obj_from_bm(bm, 'roof', mat or Tiles())
    for dd in o.data.uv_layers.active.data: dd.uv = (dd.uv[0] * 2.0, dd.uv[1] * 2.0)
    bm = bmesh.new()
    for sx in (-1, 1):
        a = bm.verts.new((x + sx * w / 2, y - d / 2, z)); b = bm.verts.new((x + sx * w / 2, y + d / 2, z)); c = bm.verts.new((x + sx * w / 2, y, z + h))
        bm.faces.new((a, c, b) if sx < 0 else (b, c, a))
    obj_from_bm(bm, 'gable ends', ends or Slate())
    return o

def pyramid(s, h, x, y, z, mat=None, over=0.4):
    bm = bmesh.new(); S = s / 2 + over
    base = [bm.verts.new((x + a * S, y + b * S, z)) for a, b in [(-1, -1), (1, -1), (1, 1), (-1, 1)]]
    top = bm.verts.new((x, y, z + h))
    for i in range(4): bm.faces.new((base[i], base[(i + 1) % 4], top))
    bm.faces.new(list(reversed(base)))
    o = obj_from_bm(bm, 'roof', mat or Tiles())
    for dd in o.data.uv_layers.active.data: dd.uv = (dd.uv[0] * 2.0, dd.uv[1] * 2.0)
    return o

def window(x, y, z, facing='y-', w=0.8, h=1.2):
    sgn = -1 if facing[1] == '-' else 1
    if facing[0] == 'y':
        box(w, 0.12, h, x, y + sgn * 0.04, z, Dark(), 'window'); box(w + 0.25, 0.18, 0.15, x, y + sgn * 0.06, z - 0.12, Blocks(), 'sill')
        box(w + 0.25, 0.18, 0.18, x, y + sgn * 0.06, z + h, Blocks(), 'head')
    else:
        box(0.12, w, h, x + sgn * 0.04, y, z, Dark(), 'window'); box(0.18, w + 0.25, 0.15, x + sgn * 0.06, y, z - 0.12, Blocks(), 'sill')
        box(0.18, w + 0.25, 0.18, x + sgn * 0.06, y, z + h, Blocks(), 'head')

def ring(c, r, axis_m, t, mat, n=20, name='ring'):
    """A ring of beams of radius r round point c, in the plane given by rotation matrix axis_m (default XZ plane)."""
    out = []
    for k in range(n):
        a0 = 2 * math.pi * k / n; a1 = 2 * math.pi * (k + 1) / n
        p0 = Vector((math.cos(a0) * r, 0, math.sin(a0) * r)); p1 = Vector((math.cos(a1) * r, 0, math.sin(a1) * r))
        out.append(beam(c + axis_m @ p0, c + axis_m @ p1, t, mat, name))
    return out

def crates(x, y, n, seed=1, s=0.8):
    rnd = random.Random(seed)
    for i in range(n):
        dx = (i % 3) * (s + 0.05); dz = (i // 3) * s
        box(s, s, s, x + dx + (s * 0.5 if i >= 3 else 0), y + rnd.uniform(-0.08, 0.08), dz, Wood(), 'crate')
        box(s + 0.04, 0.06, 0.1, x + dx + (s * 0.5 if i >= 3 else 0), y - s / 2, dz + s * 0.45, Iron(), 'crate band')

def barrel(x, y, z=0.0, r=0.42, h=1.0):
    cyl(r, h, x, y, z, Wood(), 14, 'barrel', r2=r * 0.9)
    for t in (0.18, 0.82): cyl(r + 0.03, 0.07, x, y, z + h * t, Iron(), 14, 'hoop')

def sacks(x, y, n, seed=2):
    rnd = random.Random(seed)
    for i in range(n):
        ico(0.38, x + (i % 3) * 0.6 + rnd.uniform(-0.1, 0.1), y + (i // 3) * 0.5, 0.3 + (0.45 if i >= 3 else 0), Sack(), 1, 0.85, 0.8, 1, 'sack', 0.08, seed + i)

def academy():
    random.seed(21)
    w, d, h = 8.0, 6.0, 4.8
    box(w + 0.8, d + 0.8, 0.7, -0.8, 0.8, 0, Blocks(), 'plinth')
    box(w, d, h, -0.8, 0.8, 0.7, Slate(), 'hall')
    box(w + 0.3, d + 0.3, 0.3, -0.8, 0.8, 0.7 + h - 0.3, Blocks(), 'course')
    roof_x(w, d, 2.6, -0.8, 0.8, 0.7 + h)
    arch_door(-0.8, 0.8 - d / 2, 0.7, 1.6, 2.9, 'y-')
    for t in (-3.4, 1.8): window(t, 0.8 - d / 2, 1.8, 'y-', 0.7, 2.0)
    for z in range(3): box(3.0 - z * 0.5, 0.6, 0.23, -0.8, 0.8 - d / 2 - 0.6 - (2 - z) * 0.5 + 0.5, z * 0.23, Blocks(), 'step')
    # the observatory tower with a copper dome and a turning armillary sphere
    tx, ty = 3.9, 2.6
    cyl(2.0, 0.8, tx, ty, 0, Blocks(), 20, 'tower plinth')
    cyl(1.7, 9.2, tx, ty, 0.8, Slate(), 20, 'tower')
    cyl(1.95, 0.4, tx, ty, 10.0, Blocks(), 20, 'tower course')
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=10, radius=1.8)
    for v in bm.verts: v.co = Vector((v.co.x + tx, v.co.y + ty, max(0.0, v.co.z) + 10.4))
    obj_from_bm(bm, 'dome', Copper(), 'cyl')
    for k in range(3): window(tx + math.cos(-1.9) * 1.66, ty + math.sin(-1.9) * 1.66, 3.0 + k * 2.4, 'y-', 0.4, 1.1)
    c = Vector((tx, ty, 13.4))
    beam((tx, ty, 12.0), c + Vector((0, 0, -0.9)), 0.12, Iron(), 'orrery stand')
    parts = ring(c, 0.9, Matrix.Identity(3), 0.08, Gold(), 20, 'meridian')
    parts += ring(c, 0.9, Matrix.Rotation(math.radians(90), 3, 'X') @ Matrix.Rotation(math.radians(23), 3, 'Y'), 0.07, Gold(), 20, 'ecliptic')
    parts += ring(c, 0.75, Matrix.Rotation(math.radians(90), 3, 'Z'), 0.06, Gold(), 18, 'colure')
    parts.append(ico(0.22, c.x, c.y, c.z, Ember(), 1, 1, 1, 1, 'sun'))
    spin('Spin_Turn_Orrery', c, parts)
    # a lectern, a bookshelf cart and two scholars' benches in the court
    box(0.5, 0.4, 1.1, -3.6, -4.0, 0, Wood(), 'lectern'); box(0.7, 0.5, 0.08, -3.6, -4.0, 1.1, ClothRed(), 'book')
    box(1.6, 0.6, 1.4, 1.6, -3.6, 0, Wood(), 'shelf')
    for i in range(4): box(0.18, 0.4, 0.5, 1.0 + i * 0.35, -3.8, 0.75, [ClothRed(), ClothBlue(), ClothGreen(), Sack()][i], 'tome')
    for x in (-1.6, 0.4): box(1.4, 0.4, 0.45, x, -5.2, 0, Wood(), 'bench')
    banner(-3.6, 0.8 - d / 2, 4.9, ClothBlue(), 0.8, 2.2)
    banner(1.8, 0.8 - d / 2, 4.9, ClothBlue(), 0.8, 2.2)

def hospital():
    random.seed(22)
    timber_house(7.0, 5.0, 3.2, -0.6, 1.6, wall=Plaster())
    box(0.9, 0.9, 6.2, -3.4, 3.4, 0, Blocks(), 'chimney')
    # the open ward: a cloth roof on posts with three cots
    for x in (-4.4, -0.2):
        for y in (-1.6, -4.6): beam((x, y, 0), (x, y, 2.4), 0.16, Wood(), 'post')
    bm = bmesh.new()
    v = [bm.verts.new(p) for p in [(-4.8, -5.0, 2.2), (0.2, -5.0, 2.2), (0.2, -1.2, 2.7), (-4.8, -1.2, 2.7)]]
    bm.faces.new(v); bm.faces.new(list(reversed([bm.verts.new(p.co + Vector((0, 0, 0.06))) for p in v])))
    obj_from_bm(bm, 'ward awning', ClothCream())
    for i in range(3):
        x = -3.8 + i * 1.5
        box(0.9, 2.0, 0.45, x, -3.2, 0, Wood(), 'cot'); box(0.8, 1.9, 0.14, x, -3.2, 0.45, ClothCream(), 'mattress'); box(0.6, 0.35, 0.12, x, -2.4, 0.59, ClothCream(), 'pillow')
        box(0.82, 1.1, 0.06, x, -3.6, 0.6, ClothRed(), 'blanket')
    # the herb garden
    for i, m in enumerate([Herb(), Greens(), Bloom(), Herb()]):
        box(1.2, 2.6, 0.25, 2.0 + (i % 2) * 1.6, -2.2 - (i // 2) * 2.8 + 1.2, 0, Soil(), 'herb bed')
        for k in range(5): ico(0.2, 2.0 + (i % 2) * 1.6 + random.uniform(-0.35, 0.35), -2.2 - (i // 2) * 2.8 + 1.2 + (k - 2) * 0.45, 0.3, m, 1, 1, 0.8, 1, 'herb', 0.15, i * 10 + k)
    # well and a washing line with linen drying
    cyl(0.8, 0.8, 4.4, 3.4, 0, Blocks(), 14, 'well'); cyl(0.65, 0.05, 4.4, 3.4, 0.76, Water(), 14, 'well water')
    for x in (3.7, 5.1): beam((x, 3.4, 0.8), (x, 3.4, 2.4), 0.12, Wood(), 'well post')
    beam((3.6, 3.4, 2.4), (5.2, 3.4, 2.4), 0.12, Wood(), 'well beam'); pyramid(1.6, 0.8, 4.4, 3.4, 2.4, None, 0.15)
    for x in (2.2, 5.6): beam((x, 0.6, 0), (x, 0.6, 2.2), 0.1, Wood(), 'line post')
    beam((2.2, 0.6, 2.1), (5.6, 0.6, 2.1), 0.03, Cloth(), 'line')
    sheets = [box(0.9, 0.04, 1.0, 2.9 + i * 1.1, 0.6, 1.1, ClothCream() if i != 1 else Cloth(), 'linen') for i in range(3)]
    spin('Spin_Sway_Linen', (3.9, 0.6, 2.1), sheets)
    barrel(-4.6, 4.0)

def tavern():
    random.seed(23)
    timber_house(6.4, 5.0, 5.2, -0.4, 1.2, wall=Plaster(), roof_h=3.2)
    box(6.6, 0.25, 0.25, -0.4, 1.2 - 2.5 - 0.02, 3.1, Wood(), 'floor beam')
    for t in (-2.2, 0.0, 1.4): box(0.18, 0.2, 2.6, -0.4 + t, 1.2 - 2.56, 3.2, Wood(), 'brace')
    for t in (-1.6, 0.8): window(-0.4 + t, 1.2 - 2.5, 3.8, 'y-', 0.8, 1.0)
    box(1.1, 1.1, 9.4, 2.2, 3.2, 0, Blocks(), 'chimney'); box(1.3, 1.3, 0.3, 2.2, 3.2, 9.4, Blocks(), 'chimney cap')
    box(0.3, 0.3, 0.3, -1.4, 1.2 - 2.6, 2.4, Ember(), 'lantern')
    # the swinging sign on an iron bracket off the front corner
    bx, by, bz = 2.8, 1.2 - 2.5, 4.6
    beam((bx, by, bz), (bx + 1.5, by, bz), 0.1, Iron(), 'bracket'); beam((bx, by, bz - 0.7), (bx + 1.0, by, bz), 0.06, Iron(), 'strut')
    sign = [box(1.0, 0.08, 0.75, bx + 1.0, by, bz - 0.95, Wood(), 'sign'),
            cyl(0.18, 0.4, bx + 1.0, by - 0.06, bz - 0.8, Gold(), 12, 'tankard'), cyl(0.18, 0.4, bx + 1.0, by + 0.06, bz - 0.8, Gold(), 12, 'tankard'),
            beam((bx + 0.6, by, bz), (bx + 0.6, by, bz - 0.2), 0.03, Iron(), 'chain'), beam((bx + 1.4, by, bz), (bx + 1.4, by, bz - 0.2), 0.03, Iron(), 'chain')]
    spin('Spin_Sway_Sign', (bx + 1.0, by, bz), sign)
    # the beer garden: tables, benches, barrels and a keg rack
    for (x, y) in [(-3.2, -3.6), (0.6, -4.4)]:
        box(1.8, 0.8, 0.1, x, y, 0.75, Wood(), 'table')
        for dx in (-0.7, 0.7): box(0.12, 0.6, 0.75, x + dx, y, 0, Wood(), 'trestle')
        for dy in (-0.75, 0.75): box(1.8, 0.35, 0.45, x, y + dy, 0, Wood(), 'bench')
        cyl(0.1, 0.22, x - 0.3, y, 0.85, Gold(), 10, 'mug'); cyl(0.1, 0.22, x + 0.4, y + 0.1, 0.85, Gold(), 10, 'mug')
    for i in range(3): barrel(3.6, -1.6 - i * 0.95)
    for i in range(3): hcyl(0.4, 1.0, (4.6, -1.6 - i * 0.9, 0.4), 'x', Wood(), 14, 'keg')
    hcyl(0.4, 1.0, (4.6, -2.05, 1.15), 'x', Wood(), 14, 'keg')

def warehouse():
    random.seed(24)
    w, d, h = 9.0, 6.4, 4.4
    box(w + 0.6, d + 0.6, 0.5, 0, 1.4, 0, Blocks(), 'plinth')
    box(w, d, h, 0, 1.4, 0.5, Wood(), 'barn')
    for x in (-w / 2, -w / 6, w / 6, w / 2):
        for y in (1.4 - d / 2, 1.4 + d / 2): box(0.35, 0.35, h, x, y, 0.5, Wood(), 'post')
    roof_x(w, d, 3.0, 0, 1.4, 0.5 + h, ends=Wood())
    box(3.0, 0.14, 3.2, 0, 1.4 - d / 2 - 0.05, 0.5, Dark(), 'barn door')
    for sx in (-1, 1):
        box(1.45, 0.12, 3.1, sx * 0.76, 1.4 - d / 2 - 0.1, 0.5, Wood(), 'door leaf')
        beam((sx * 1.4, 1.4 - d / 2 - 0.18, 0.6), (sx * 0.1, 1.4 - d / 2 - 0.18, 3.5), 0.12, Wood(), 'door brace')
    # the loft hatch on the gable end and a hoist arm with a crate on its rope
    box(0.14, 1.4, 1.4, w / 2 + 0.04, 1.4, 5.2, Dark(), 'loft hatch')
    piv = Vector((w / 2 + 0.2, 1.4, 6.9))
    parts = [beam(piv, piv + Vector((2.2, 0, 0)), 0.22, Wood(), 'hoist arm'),
             beam(piv + Vector((2.0, 0, 0)), piv + Vector((2.0, 0, -3.6)), 0.03, Cloth(), 'rope'),
             box(0.9, 0.9, 0.8, piv.x + 2.0, piv.y, piv.z - 4.4, Wood(), 'hoisted crate')]
    spin('Spin_Up_Hoist', piv, parts)
    crates(-4.2, -3.6, 6, 3)
    crates(2.2, -4.2, 4, 4, 0.7)
    sacks(-1.0, -3.4, 5, 5)
    for i in range(2): box(1.2, 1.2, 0.15, 3.6 + i * 0.1, -1.2, i * 0.15, Wood(), 'pallet')
    for i in range(3): barrel(-5.4, 0.8 + i * 1.0)

def marketplace():
    random.seed(25)
    box(12.0, 12.0, 0.12, 0, 0, 0, Blocks(), 'paving')
    stripes = [(ClothRed(), ClothCream()), (ClothBlue(), ClothCream()), (ClothGreen(), ClothCream()), (ClothRed(), Bloom())]
    goods = [Wheat(), Greens(), Gold(), Herb()]
    for i, (sx, sy) in enumerate([(-3.4, -3.0), (3.4, -3.0), (-3.4, 3.2), (3.4, 3.2)]):
        for dx in (-1.3, 1.3):
            for dy in (-0.9, 0.9): beam((sx + dx, sy + dy, 0.12), (sx + dx, sy + dy, 2.5 if dy > 0 else 2.0), 0.12, Wood(), 'stall post')
        box(2.8, 1.0, 0.9, sx, sy - 0.4, 0.12, Wood(), 'counter')
        for k in range(6):
            m = stripes[i][k % 2]
            o = box(0.5, 2.4, 0.06, 0, 0, 0, m, 'awning')
            transform(o, Matrix.Translation((sx - 1.25 + k * 0.5, sy, 2.25)) @ Matrix.Rotation(math.radians(-12), 4, 'X'))
        for k in range(4): ico(0.3, sx - 0.9 + k * 0.6, sy - 0.4, 1.12, goods[i], 1, 0.9, 0.6, 1, 'goods', 0.12, i * 7 + k)
        crates(sx - 1.2, sy + 1.6, 2, i, 0.6)
        flag(sx + 1.3, sy + 0.9, 2.5, 1.1, stripes[i][0], 0.7, 0.4)
    # the market cross with a pennant and a carter's wagon
    cyl(1.0, 0.4, 0, 0.1, 0.12, Blocks(), 12, 'cross step'); cyl(0.6, 0.4, 0, 0.1, 0.52, Blocks(), 12, 'cross step')
    box(0.4, 0.4, 3.2, 0, 0.1, 0.9, Blocks(), 'cross shaft'); box(1.2, 0.3, 0.3, 0, 0.1, 3.4, Blocks(), 'cross arm')
    flag(0, 0.1, 4.1, 1.4, ClothBlue(), 1.0, 0.5, pole=0.08)
    box(1.6, 2.6, 0.7, -5.1, 0.2, 0.7, Wood(), 'wagon bed')
    for dy in (-0.8, 0.8):
        for dx in (-0.85, 0.85): hcyl(0.5, 0.12, (-5.1 + dx, 0.2 + dy, 0.5), 'x', Wood(), 14, 'wagon wheel')
    sacks(-5.6, -0.3, 4, 9)

def embassy():
    random.seed(26)
    w, d, h = 9.0, 5.6, 5.6
    box(w + 1.2, d + 3.6, 0.6, 0, 0.0, 0, Blocks(), 'podium')
    for z in range(3): box(5.0, 0.6, 0.2, 0, -(d + 3.6) / 2 - 0.3 - (2 - z) * 0.5 + 0.3, z * 0.2, Blocks(), 'step')
    box(w, d, h, 0, 1.4, 0.6, Marble(), 'hall')
    box(w + 0.4, d + 0.4, 0.4, 0, 1.4, 0.6 + h, Blocks(), 'entablature')
    gable(w + 0.4, 8.4, 2.0, 0, 0.1, 1.0 + h, None, 0.3)
    bm = bmesh.new()
    for yy, flip in ((-4.1, False), (4.3, True)):
        a = bm.verts.new((-(w + 0.4) / 2, yy, 1.0 + h)); b = bm.verts.new(((w + 0.4) / 2, yy, 1.0 + h)); c = bm.verts.new((0, yy, 3.0 + h))
        bm.faces.new((c, b, a) if flip else (a, b, c))
    obj_from_bm(bm, 'pediment', Marble())
    box(w + 0.4, 2.9, 0.4, 0, -2.65, 0.6 + h, Blocks(), 'portico beam')
    for i in range(6):
        x = -w / 2 + 0.5 + i * (w - 1.0) / 5
        cyl(0.36, h, x, -3.7, 0.6, Marble(), 14, 'column'); box(0.9, 0.9, 0.25, x, -3.7, 0.6 + h - 0.25, Marble(), 'capital'); box(0.9, 0.9, 0.2, x, -3.7, 0.6, Marble(), 'base')
    arch_door(0, 1.4 - d / 2, 0.6, 1.8, 3.4, 'y-')
    for t in (-3.0, 3.0): window(t, 1.4 - d / 2, 2.0, 'y-', 0.8, 2.0)
    for t in (-2.0, 2.0): banner(t, 1.4 - d / 2, 5.6, ClothRed(), 0.9, 2.6)
    for x in (-5.8, 5.8): flag(x, -4.6, 0, 8.0, ClothBlue() if x < 0 else ClothRed(), 1.8, 1.1, 1.0 if x < 0 else -1.0)
    for x in (-2.8, 2.8): box(1.0, 1.0, 0.8, x, -4.6, 0, Blocks(), 'planter'); ico(0.6, x, -4.6, 1.2, Greens(), 1, 1, 1.1, 2, 'topiary', 0.1, int(x * 10))

def watchtower():
    random.seed(27)
    s = 3.4
    box(s + 0.8, s + 0.8, 0.6, 0, 0, 0, Blocks(), 'plinth')
    box(s, s, 4.6, 0, 0, 0.6, Slate(), 'stone base')
    arch_door(0, -s / 2, 0.6, 1.1, 2.2, 'y-')
    for x in (-s / 2 + 0.2, s / 2 - 0.2):
        for y in (-s / 2 + 0.2, s / 2 - 0.2): beam((x, y, 5.2), (x * 0.85, y * 0.85, 10.4), 0.3, Wood(), 'leg')
    for z in (6.8, 8.6):
        for a, b in [((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))]:
            k = (s / 2 - 0.2) * (1 - (z - 5.2) / 5.2 * 0.15)
            beam((a[0] * k, a[1] * k, z), (b[0] * k, b[1] * k, z), 0.16, Wood(), 'girt')
    box(s + 1.6, s + 1.6, 0.3, 0, 0, 10.4, Wood(), 'platform')
    for a, b in [((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))]:
        k = s / 2 + 0.7
        beam((a[0] * k, a[1] * k, 11.5), (b[0] * k, b[1] * k, 11.5), 0.14, Wood(), 'rail')
        beam((a[0] * k, a[1] * k, 10.7), (a[0] * k, a[1] * k, 12.9), 0.18, Wood(), 'roof post')
    pyramid(s + 1.4, 2.6, 0, 0, 12.9)
    # a brazier on the platform and a ladder up the stone base
    cyl(0.55, 0.5, 0.9, -0.9, 10.7, Iron(), 12, 'brazier', r2=0.75); ico(0.45, 0.9, -0.9, 11.25, Ember(), 1, 1, 0.6, 1, 'fire')
    for x in (-0.45, 0.45): beam((x - 1.4, -s / 2 - 0.4, 0.6), (x - 1.4, -s / 2 - 0.15, 10.4), 0.1, Wood(), 'ladder rail')
    for i in range(16): beam((-1.85, -s / 2 - 0.38 + i * 0.016, 1.2 + i * 0.6), (-0.95, -s / 2 - 0.38 + i * 0.016, 1.2 + i * 0.6), 0.06, Wood(), 'rung')
    flag(0, 0, 15.5, 2.0, ClothBlue(), 1.4, 0.8)
    barrel(2.6, -2.2); crates(-3.4, 1.6, 2, 7, 0.7)

def gatehouse():
    random.seed(28)
    # two round drum towers with conical roofs either side of an arched gate passage, a portcullis half raised
    gw, gd, gh = 5.2, 5.0, 7.0
    box(gw + 0.6, gd + 0.6, 0.8, 0, 0, 0, Blocks(), 'plinth')
    box(gw, gd, gh, 0, 0, 0.8, Slate(), 'gate block')
    merlons_rect(gw, gd, 0.8 + gh)
    arch_door(0, -gd / 2, 0.8, 2.0, 3.8, 'y-', wood=False)
    for i in range(5): box(0.08, 0.1, 1.9, -0.8 + i * 0.4, -gd / 2 - 0.12, 2.0, Iron(), 'portcullis bar')
    for z in (2.3, 2.9, 3.5): box(2.0, 0.1, 0.08, 0, -gd / 2 - 0.12, z, Iron(), 'portcullis rail')
    for i in range(5): box(0.1, 0.12, 0.3, -0.8 + i * 0.4, -gd / 2 - 0.12, 1.75, Iron(), 'portcullis spike')
    for sx in (-1, 1):
        x = sx * (gw / 2 + 1.3)
        cyl(2.3, 1.0, x, 0.2, 0, Blocks(), 20, 'drum plinth')
        cyl(2.0, gh + 2.6, x, 0.2, 1.0, Slate(), 20, 'drum tower')
        cyl(2.3, 0.5, x, 0.2, gh + 3.1, Blocks(), 20, 'drum corbel')
        cone(2.4, 4.4, x, 0.2, gh + 3.6)
        for k in range(3): slit(x, 0.2 - 2.0, 2.6 + k * 2.4, 'y-')
        flag(x, 0.2, gh + 7.8, 1.6, ClothBlue(), 1.3, 0.8, -sx * 1.0)
    banner(0, -gd / 2, 0.8 + gh - 0.2, ClothBlue(), 1.2, 1.6)
    # torches by the passage
    for sx in (-1, 1): box(0.2, 0.2, 0.35, sx * 1.6, -gd / 2 - 0.2, 3.3, Ember(), 'torch')
    # wall stubs that the city wall runs into
    for sx in (-1, 1):
        box(3.0, 2.0, 0.9, sx * (gw / 2 + 4.6), 0.4, 0, Blocks(), 'wall footing'); box(3.0, 1.6, 5.4, sx * (gw / 2 + 4.6), 0.4, 0.9, Slate(), 'wall stub')
        for i in range(2): box(0.8, 0.45, 0.8, sx * (gw / 2 + 3.8 + i * 1.6), -0.25, 6.3, Slate(), 'merlon')


def target(x, y, yaw=0.0, r=0.6):
    """A straw butt on a timber A-frame, face towards -Y rotated by yaw."""
    o = []
    m = Matrix.Translation((x, y, 0)) @ Matrix.Rotation(yaw, 4, 'Z')
    for p in [hcyl(r, 0.3, (0, 0, 1.25), 'y', Straw(), 18, 'butt'), hcyl(r * 0.66, 0.32, (0, 0, 1.25), 'y', Cloth(), 18, 'ring'),
              hcyl(r * 0.4, 0.34, (0, 0, 1.25), 'y', ClothRed(), 18, 'ring'), hcyl(r * 0.16, 0.36, (0, 0, 1.25), 'y', Bloom(), 12, 'gold'),
              beam((-0.5, 0.45, 0), (0, 0.2, 2.0), 0.1, Wood(), 'leg'), beam((0.5, 0.45, 0), (0, 0.2, 2.0), 0.1, Wood(), 'leg'), beam((0, 0.9, 0), (0, 0.2, 1.8), 0.1, Wood(), 'leg')]:
        transform(p, m); o.append(p)
    return o

def archery():
    random.seed(31)
    # a timber shooting shed at the back, the lanes running out in front to the butts
    for x in (-4.6, -1.6, 1.6, 4.6):
        for y in (2.6, 5.0): beam((x, y, 0), (x, y, 2.8), 0.22, Wood(), 'shed post')
    bm = bmesh.new(); v = [bm.verts.new(p) for p in [(-5.2, 2.0, 2.7), (5.2, 2.0, 2.7), (5.2, 5.6, 3.6), (-5.2, 5.6, 3.6)]]
    bm.faces.new(v); bm.faces.new(list(reversed([bm.verts.new(p.co + Vector((0, 0, 0.14))) for p in v])))
    obj_from_bm(bm, 'shed roof', Tiles())
    box(10.0, 0.3, 2.8, 0, 5.4, 0, Wood(), 'shed back')
    box(10.6, 0.3, 0.35, 0, 2.2, 0, Wood(), 'shooting line')
    for x in (-3.0, 0.0, 3.0): box(0.2, 0.6, 1.0, x, 4.6, 0.6, Wood(), 'bow rack')
    for i in range(8): beam((-4.0 + i * 0.2, 4.4, 0.2), (-4.0 + i * 0.22, 4.7, 2.0), 0.05, Wood(), 'bow')
    for x in (2.6, 4.0): barrel(x, 3.8, 0, 0.3, 0.8)
    for x in (2.6, 4.0):
        for k in range(6): beam((x - 0.15 + k * 0.06, 3.8, 0.6), (x - 0.2 + k * 0.08, 3.8, 1.3), 0.025, Wood(), 'arrow')
    # three lanes of packed earth with butts at the far end; the middle butt swings on its chains
    for x in (-3.4, 0.0, 3.4): box(1.6, 7.0, 0.05, x, -1.6, 0, Soil(), 'lane')
    target(-3.4, -4.8); target(3.4, -4.8)
    beam((-1.0, -5.0, 0), (-1.0, -5.0, 3.0), 0.16, Wood(), 'gallows post'); beam((1.0, -5.0, 0), (1.0, -5.0, 3.0), 0.16, Wood(), 'gallows post')
    beam((-1.2, -5.0, 3.0), (1.2, -5.0, 3.0), 0.18, Wood(), 'gallows beam')
    sw = [hcyl(0.55, 0.22, (0, -5.0, 1.7), 'y', Straw(), 18, 'hanging butt'), hcyl(0.36, 0.24, (0, -5.0, 1.7), 'y', ClothRed(), 18, 'ring'),
          hcyl(0.14, 0.26, (0, -5.0, 1.7), 'y', Bloom(), 12, 'gold'),
          beam((-0.3, -5.0, 2.2), (-0.5, -5.0, 3.0), 0.03, Iron(), 'chain'), beam((0.3, -5.0, 2.2), (0.5, -5.0, 3.0), 0.03, Iron(), 'chain')]
    spin('Spin_Sway_Butt', (0, -5.0, 3.0), sw)
    for k in range(5): beam((-3.5 + k * 0.05, -4.65, 1.3 + k * 0.05), (-3.5 + k * 0.05, -4.2, 1.32 + k * 0.05), 0.03, Wood(), 'stuck arrow')
    flag(5.2, 2.0, 0, 5.0, ClothRed(), 1.1, 0.7, -1.0)

def stables():
    random.seed(32)
    w, d, h = 10.0, 4.6, 3.0
    box(w + 0.6, d + 0.6, 0.4, 0, 2.6, 0, Blocks(), 'plinth')
    box(w, 0.3, h, 0, 2.6 + d / 2, 0.4, Wood(), 'back wall')
    for sx in (-1, 1): box(0.3, d, h, sx * w / 2, 2.6, 0.4, Wood(), 'end wall')
    roof_x(w, d, 2.0, 0, 2.6, 0.4 + h, ends=Wood())
    # five stalls with half doors, a horse's head looking out of three
    horse = flat_mat('MI_HorseBay', (0.36, 0.22, 0.12), 0.8); mane = flat_mat('MI_HorseMane', (0.12, 0.08, 0.06), 0.9)
    for i in range(6): box(0.2, d, h, -w / 2 + i * w / 5, 2.6, 0.4, Wood(), 'stall wall')
    for i in range(5):
        x = -w / 2 + w / 10 + i * w / 5
        box(w / 5 - 0.3, 0.15, 1.3, x, 2.6 - d / 2, 0.4, Wood(), 'half door')
        box(w / 5 - 0.3, 0.1, h - 1.3, x, 2.6 - d / 2 + 0.4, 1.7, Dark(), 'stall dark')
        if i in (0, 2, 3):
            hd = [ico(0.32, x, 2.6 - d / 2 - 0.35, 2.15, horse, 0.55, 1.4, 0.6, 2, 'horse head'),
                  ico(0.25, x, 2.6 - d / 2 + 0.05, 1.95, horse, 0.7, 0.9, 1.2, 1, 'horse neck'),
                  box(0.1, 0.5, 0.25, x, 2.6 - d / 2 - 0.05, 2.35, mane, 'mane'),
                  box(0.08, 0.1, 0.22, x - 0.1, 2.6 - d / 2 - 0.15, 2.45, horse, 'ear'), box(0.08, 0.1, 0.22, x + 0.1, 2.6 - d / 2 - 0.15, 2.45, horse, 'ear')]
            spin('Spin_Sway_Horse%d' % i, (x, 2.6 - d / 2 + 0.2, 1.9), hd)
    # a weathervane horse turning on the ridge
    beam((0, 2.6, 0.4 + h + 2.0), (0, 2.6, 0.4 + h + 3.2), 0.07, Iron(), 'vane rod')
    vane = [box(0.9, 0.04, 0.4, 0.2, 2.6, 0.4 + h + 3.0, Iron(), 'vane horse'), box(0.04, 0.04, 0.4, -0.5, 2.6, 0.4 + h + 3.0, Iron(), 'vane tail'),
            beam((-0.6, 2.6, 0.4 + h + 2.85), (0.8, 2.6, 0.4 + h + 2.85), 0.05, Iron(), 'vane arrow')]
    spin('Spin_Up_Vane', (0, 2.6, 0.4 + h + 3.0), vane)
    # the paddock: rail fence, water trough, hay bales
    fence([(-5.6, -0.2), (-5.6, -5.6), (5.6, -5.6), (5.6, -0.2)], 1.1)
    box(2.4, 0.7, 0.6, -2.8, -1.2, 0, Wood(), 'trough'); box(2.2, 0.5, 0.05, -2.8, -1.2, 0.55, Water(), 'trough water')
    for i in range(4): box(1.1, 0.7, 0.6, 2.4 + (i % 2) * 1.15, -1.4, (i // 2) * 0.6, Straw(), 'hay bale')
    hcyl(0.5, 1.0, (3.4, -3.4, 0.5), 'x', Straw(), 14, 'hay roll')

def drill_ground():
    random.seed(33)
    box(11.0, 11.0, 0.06, 0, 0, 0, Soil(), 'drill earth')
    # a sparring ring of posts and rope
    for k in range(12):
        a = 2 * math.pi * k / 12
        beam((math.cos(a) * 3.6, math.sin(a) * 3.6 - 0.6, 0), (math.cos(a) * 3.6, math.sin(a) * 3.6 - 0.6, 1.2), 0.16, Wood(), 'ring post')
        a1 = 2 * math.pi * (k + 1) / 12
        beam((math.cos(a) * 3.6, math.sin(a) * 3.6 - 0.6, 1.05), (math.cos(a1) * 3.6, math.sin(a1) * 3.6 - 0.6, 1.05), 0.05, Cloth(), 'rope')
    # the quintain in the ring: a turning arm with a shield and a sandbag
    beam((0, -0.6, 0), (0, -0.6, 2.2), 0.22, Wood(), 'quintain post')
    q = Vector((0, -0.6, 2.1))
    arm = [beam(q + Vector((-1.4, 0, 0)), q + Vector((1.2, 0, 0)), 0.14, Wood(), 'quintain arm'),
           box(0.08, 0.8, 1.0, 1.2, -0.6, 1.5, ClothRed(), 'quintain shield'), box(0.1, 0.6, 0.1, 1.2, -0.6, 2.0, Gold(), 'shield boss'),
           beam(q + Vector((-1.3, 0, 0)), q + Vector((-1.3, 0, -0.6)), 0.03, Cloth(), 'bag rope'), ico(0.3, -1.3, -0.6, 1.25, Sack(), 1, 1, 1.3, 1, 'sandbag')]
    spin('Spin_Turn_Quintain', q, arm)
    # pells, a weapons rack, a tent and a captain's stand with a banner
    for (x, y) in [(-4.2, 3.6), (-2.6, 4.4), (4.4, 2.0)]:
        cyl(0.22, 1.9, x, y, 0, Wood(), 10, 'pell'); box(0.5, 0.4, 0.75, x, y, 1.0, Straw(), 'pell straw')
    for i in range(6): beam((2.4 + i * 0.25, 4.4, 0), (2.4 + i * 0.25, 4.7, 2.4), 0.06, Wood(), 'spear')
    beam((2.2, 4.5, 1.2), (4.0, 4.5, 1.2), 0.1, Wood(), 'rack')
    cyl(1.6, 2.4, -3.8, -3.8, 0, ClothCream(), 8, 'tent', r2=0.06)
    box(0.8, 0.1, 1.4, -3.8, -5.3, 0, Dark(), 'tent flap')
    flag(-3.8, -3.8, 2.3, 1.2, ClothBlue(), 0.8, 0.45, pole=0.07)
    box(1.6, 1.2, 0.8, 4.2, -4.2, 0, Wood(), 'stand'); flag(4.8, -4.6, 0.8, 3.4, ClothRed(), 1.2, 0.8, -1.0)

def hero_hall():
    random.seed(34)
    w, d, h = 9.0, 6.4, 5.2
    box(w + 1.0, d + 1.0, 0.7, 0, 1.6, 0, Blocks(), 'plinth')
    box(w, d, h, 0, 1.6, 0.7, Slate(), 'hall')
    roof_x(w, d, 3.6, 0, 1.6, 0.7 + h)
    for sx in (-1, 1): ico(0.4, sx * (w / 2 + 0.5), 1.6, 0.7 + h + 3.3, Gold(), 1, 1, 1, 1, 'ridge ball')
    for t in range(4): box(0.6, 0.6, h + 0.2, -w / 2 + 0.6 + t * (w - 1.2) / 3, 1.6 - d / 2 - 0.15, 0.7, Blocks(), 'buttress')
    arch_door(0, 1.6 - d / 2 - 0.2, 0.7, 2.0, 3.6, 'y-')
    for t in (-2.4, 2.4): window(t, 1.6 - d / 2 - 0.1, 2.4, 'y-', 0.7, 2.2)
    for t in (-3.6, 3.6): banner(t, 1.6 - d / 2 - 0.45, 5.4, ClothRed(), 0.7, 2.4)
    # the hero statue on a plinth in the forecourt: a knight resting on his sword
    st = Blocks()
    box(1.8, 1.8, 1.4, 0, -3.8, 0, st, 'statue plinth'); box(2.1, 2.1, 0.2, 0, -3.8, 1.4, st, 'plinth cap')
    bronze = flat_mat('MI_Bronze', (0.42, 0.30, 0.16), 0.4)
    cyl(0.26, 1.0, -0.15, -3.8, 1.6, bronze, 10, 'leg'); cyl(0.26, 1.0, 0.15, -3.8, 1.6, bronze, 10, 'leg')
    cyl(0.42, 1.2, 0, -3.8, 2.6, bronze, 12, 'torso', r2=0.5); ico(0.28, 0, -3.8, 4.1, bronze, 1, 1, 1.1, 2, 'helm')
    ico(0.2, -0.55, -3.8, 3.6, bronze, 1, 1, 1, 1, 'pauldron'); ico(0.2, 0.55, -3.8, 3.6, bronze, 1, 1, 1, 1, 'pauldron')
    beam((0, -4.25, 1.6), (0, -4.25, 3.2), 0.1, bronze, 'sword'); box(0.7, 0.1, 0.1, 0, -4.25, 3.1, bronze, 'crossguard')
    beam((-0.5, -3.95, 3.5), (-0.05, -4.2, 3.15), 0.14, bronze, 'arm'); beam((0.5, -3.95, 3.5), (0.05, -4.2, 3.15), 0.14, bronze, 'arm')
    for x in (-3.6, 3.6):
        cyl(0.3, 1.4, x, -3.8, 0, Blocks(), 10, 'brazier stand'); cyl(0.45, 0.35, x, -3.8, 1.4, Iron(), 12, 'brazier', r2=0.6)
        ico(0.4, x, -3.8, 1.8, Ember(), 1, 1, 0.7, 1, 'fire')
    flag(w / 2 + 0.2, 1.6 + d / 2, 0, 11.0, ClothRed(), 1.6, 1.0)

def alliance_hall():
    random.seed(35)
    # a round pavilion hall under a tall tiled cone, ringed by the banners of the allied houses
    cyl(5.0, 0.6, 0, 0.6, 0, Blocks(), 24, 'plinth')
    cyl(3.8, 4.6, 0, 0.6, 0.6, Slate(), 24, 'rotunda')
    cyl(4.1, 0.4, 0, 0.6, 5.2, Blocks(), 24, 'course')
    cone(4.6, 5.0, 0, 0.6, 5.6)
    cyl(0.9, 1.4, 0, 0.6, 9.6, Blocks(), 12, 'lantern'); cone(1.1, 1.6, 0, 0.6, 11.0)
    arch_door(0, 0.6 - 3.75, 0.6, 1.8, 3.2, 'y-')
    for a in (-1.0, -2.1):
        window(math.cos(a) * 3.75, 0.6 + math.sin(a) * 3.75 + 0.05, 2.0, 'y-', 0.6, 1.8)
    cols = [ClothBlue(), ClothRed(), ClothGreen(), Bloom(), ClothCream(), Herb()]
    for k in range(6):
        a = math.radians(200 + k * 28)
        x, y = math.cos(a) * 5.6, 0.6 + math.sin(a) * 5.6
        flag(x, y, 0, 6.0 - (k % 2) * 0.8, cols[k], 1.2, 0.8, math.cos(a + 1.5), math.sin(a + 1.5))
    # a round table under an awning in front: where the houses sign their pacts
    cyl(1.0, 0.1, 0, -4.6, 0.85, Wood(), 16, 'pact table'); cyl(0.2, 0.85, 0, -4.6, 0, Wood(), 8, 'table foot')
    box(0.6, 0.4, 0.04, 0, -4.6, 0.95, ClothCream(), 'pact')
    for k in range(4):
        a = k * math.pi / 2 + 0.4
        box(0.5, 0.5, 0.5, math.cos(a) * 1.5, -4.6 + math.sin(a) * 1.5, 0, Wood(), 'stool')

def trade_post():
    random.seed(36)
    timber_house(7.0, 5.0, 3.4, -1.2, 2.0, wall=Plaster(), roof_h=2.8)
    # a covered loading dock on the side and a caravan wagon with a cloth tilt
    for y in (0.2, 3.8): beam((2.6, y, 0), (2.6, y, 2.8), 0.2, Wood(), 'dock post')
    bm = bmesh.new(); v = [bm.verts.new(p) for p in [(2.3, -0.2, 3.6), (4.6, -0.2, 2.8), (4.6, 4.2, 2.8), (2.3, 4.2, 3.6)]]
    bm.faces.new(v); bm.faces.new(list(reversed([bm.verts.new(p.co + Vector((0, 0, 0.12))) for p in v])))
    obj_from_bm(bm, 'dock roof', Tiles())
    box(2.2, 4.0, 0.8, 3.5, 2.0, 0, Wood(), 'dock')
    crates(2.7, 2.6, 3, 11, 0.7)
    wx, wy = 1.0, -3.6
    box(3.2, 1.6, 0.6, wx, wy, 0.8, Wood(), 'wagon bed')
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=False, segments=12, radius1=0.85, radius2=0.85, depth=3.0)
    for v in bm.verts:
        v.co = Matrix.Rotation(math.radians(90), 3, 'Y') @ v.co
        v.co = Vector((v.co.x + wx, v.co.y + wy, max(v.co.z, 0) + 1.4))
    obj_from_bm(bm, 'wagon tilt', ClothCream(), 'cyl')
    for dx in (-1.1, 1.1):
        for dy in (-0.85, 0.85): hcyl(0.6, 0.12, (wx + dx, wy + dy, 0.6), 'y', Wood(), 14, 'wagon wheel')
    beam((wx - 1.6, wy, 0.9), (wx - 3.4, wy, 0.4), 0.1, Wood(), 'shaft')
    # the merchant's scale on the counter by the door
    box(2.0, 0.7, 1.0, -3.6, -1.2, 0, Wood(), 'counter')
    sc = Vector((-3.6, -1.2, 1.9))
    beam((-3.6, -1.2, 1.0), sc, 0.06, Iron(), 'scale post')
    arm = [beam(sc + Vector((-0.6, 0, 0)), sc + Vector((0.6, 0, 0)), 0.05, Gold(), 'scale beam'),
           cyl(0.25, 0.05, -4.2, -1.2, 1.45, Gold(), 12, 'pan'), cyl(0.25, 0.05, -3.0, -1.2, 1.45, Gold(), 12, 'pan'),
           beam((-4.2, -1.2, 1.5), sc + Vector((-0.6, 0, 0)), 0.02, Iron(), 'chain'), beam((-3.0, -1.2, 1.5), sc + Vector((0.6, 0, 0)), 0.02, Iron(), 'chain')]
    spin('Spin_Sway_Scale', sc, arm)
    sacks(-5.0, 0.4, 3, 12)
    flag(-4.6, -2.6, 0, 5.0, ClothGreen(), 1.1, 0.7)

def prison():
    random.seed(37)
    w, d, h = 7.0, 5.6, 4.6
    box(w + 0.6, d + 0.6, 0.6, 0, 1.6, 0, Blocks(), 'plinth')
    box(w, d, h, 0, 1.6, 0.6, Blocks(), 'gaol')
    merlons_rect(w, d, 0.6 + h, 0, 1.6, mw=0.6, mh=0.6, thick=0.4, gap=0.6)
    box(2.2, 2.2, 3.0, w / 2 - 1.1, 1.6 + d / 2 - 1.1, 0.6 + h, Slate(), 'turret'); merlons_rect(2.2, 2.2, 3.6 + h, w / 2 - 1.1, 1.6 + d / 2 - 1.1, mw=0.4, mh=0.5, thick=0.3, gap=0.4)
    arch_door(-1.6, 1.6 - d / 2, 0.6, 1.3, 2.5, 'y-')
    for x in (0.6, 2.4):
        box(0.8, 0.12, 0.7, x, 1.6 - d / 2 - 0.02, 2.4, Dark(), 'cell window')
        for k in range(3): box(0.06, 0.14, 0.72, x - 0.25 + k * 0.25, 1.6 - d / 2 - 0.06, 2.4, Iron(), 'bar')
    # the stocks and a barred cage cart in the yard
    box(1.8, 0.3, 0.8, -3.0, -3.0, 0, Wood(), 'stocks base'); box(1.8, 0.25, 0.5, -3.0, -3.0, 0.8, Wood(), 'stocks board')
    for x in (-3.9, -2.1): beam((x, -3.0, 0), (x, -3.0, 1.5), 0.14, Wood(), 'stocks post')
    box(2.6, 1.6, 0.4, 2.4, -3.4, 0.6, Wood(), 'cage floor'); box(2.6, 1.6, 0.15, 2.4, -3.4, 2.4, Wood(), 'cage roof')
    for k in range(8): beam((1.2 + k * 0.34, -4.2, 1.0), (1.2 + k * 0.34, -4.2, 2.4), 0.06, Iron(), 'cage bar')
    for k in range(5): beam((1.2 + k * 0.6, -2.6, 1.0), (1.2 + k * 0.6, -2.6, 2.4), 0.06, Iron(), 'cage bar')
    for dx in (-0.9, 0.9): hcyl(0.5, 0.12, (2.4 + dx, -4.25, 0.5), 'y', Wood(), 14, 'cage wheel')
    # a hanging lantern on a bracket that sways
    lx, ly = -0.2, 1.6 - d / 2 - 0.1
    beam((lx, ly, 3.6), (lx, ly - 0.9, 3.6), 0.08, Iron(), 'lantern arm')
    ln = [beam((lx, ly - 0.85, 3.6), (lx, ly - 0.85, 3.2), 0.03, Iron(), 'lantern chain'), box(0.3, 0.3, 0.4, lx, ly - 0.85, 2.8, Ember(), 'lantern'),
          box(0.36, 0.36, 0.06, lx, ly - 0.85, 3.2, Iron(), 'lantern cap')]
    spin('Spin_Sway_Lantern', (lx, ly - 0.85, 3.6), ln)
    flag(w / 2 - 1.1, 1.6 + d / 2 - 1.1, 4.2 + h, 1.6, Dark(), 1.0, 0.6)

def tower_battery():
    random.seed(38)
    # a squat round artillery tower with a ballista that traverses on its roof
    cyl(3.6, 1.0, 0, 0, 0, Blocks(), 24, 'plinth')
    cyl(3.2, 7.0, 0, 0, 1.0, Slate(), 24, 'battery', r2=2.9)
    cyl(3.3, 0.5, 0, 0, 8.0, Blocks(), 24, 'corbel')
    merlons_ring(3.3, 8.5)
    arch_door(0, -3.1, 1.0, 1.4, 2.6, 'y-')
    for k in range(4):
        a = -math.pi / 2 + (k - 1.5) * 0.7
        slit(math.cos(a) * 3.05, math.sin(a) * 3.05, 4.6, 'y-')
    c = Vector((0, 0, 9.0))
    b = [cyl(0.5, 0.5, 0, 0, 9.0, Wood(), 12, 'ballista mount'),
         beam(c + Vector((0, 1.4, 0.8)), c + Vector((0, -2.0, 0.8)), 0.22, Wood(), 'stock'),
         beam(c + Vector((-1.4, -1.4, 0.8)), c + Vector((0, -1.7, 0.8)), 0.14, Wood(), 'bow arm'),
         beam(c + Vector((1.4, -1.4, 0.8)), c + Vector((0, -1.7, 0.8)), 0.14, Wood(), 'bow arm'),
         beam(c + Vector((-1.4, -1.4, 0.8)), c + Vector((0, 0.6, 0.85)), 0.03, Cloth(), 'string'),
         beam(c + Vector((1.4, -1.4, 0.8)), c + Vector((0, 0.6, 0.85)), 0.03, Cloth(), 'string'),
         beam(c + Vector((0, 0.5, 0.95)), c + Vector((0, -2.4, 0.95)), 0.07, Iron(), 'bolt'),
         beam(c + Vector((0, 0, 0.5)), c + Vector((0, 0, 0.8)), 0.3, Wood(), 'pivot')]
    spin('Spin_Up_Ballista', c, b)
    for k in range(5): beam((-4.0, -2.4 + k * 0.2, 0.2), (-4.0, 0.0 + k * 0.2, 0.25), 0.07, Wood(), 'spare bolt')
    for k in range(3): ico(0.4, 3.8 + (k % 2) * 0.6, -1.6 + k * 0.5, 0.4, Rock(), 1, 1, 1, 1, 'shot', 0.1, k)
    flag(1.8, 1.8, 9.0, 3.0, ClothBlue(), 1.2, 0.7)

def treasury():
    random.seed(39)
    w, d, h = 7.0, 7.0, 4.6
    box(w + 1.0, d + 1.0, 0.8, 0, 0.8, 0, Blocks(), 'plinth')
    box(w, d, h, 0, 0.8, 0.8, Marble(), 'vault')
    for sx in (-1, 1):
        for sy in (-1, 1): box(0.9, 0.9, h + 0.6, sx * w / 2, 0.8 + sy * d / 2, 0.8, Blocks(), 'pier')
    box(w + 0.4, d + 0.4, 0.5, 0, 0.8, 0.8 + h, Blocks(), 'cornice')
    cyl(2.6, 0.8, 0, 0.8, 1.3 + h, Marble(), 20, 'drum')
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=10, radius=2.6)
    for v in bm.verts: v.co = Vector((v.co.x, v.co.y + 0.8, max(0.0, v.co.z) * 0.95 + 2.1 + h))
    obj_from_bm(bm, 'gold dome', Gold(), 'cyl')
    cyl(0.25, 1.2, 0, 0.8, 4.5 + h, Gold(), 10, 'spire', r2=0.04)
    arch_door(0, 0.8 - d / 2, 0.8, 1.8, 3.0, 'y-')
    box(1.7, 0.12, 2.0, 0, 0.8 - d / 2 - 0.12, 0.8, Iron(), 'vault door')
    for k in range(5): box(1.7, 0.16, 0.1, 0, 0.8 - d / 2 - 0.16, 1.1 + k * 0.4, Gold(), 'door band')
    # guards' lanterns, coin chests and a gold pile being counted
    for x in (-2.4, 2.4): banner(x, 0.8 - d / 2, 4.8, Bloom(), 0.8, 2.2)
    for x in (-3.4, 3.4):
        box(1.0, 0.7, 0.6, x, -4.0, 0, Wood(), 'coin chest'); box(1.02, 0.72, 0.1, x, -4.0, 0.3, Gold(), 'chest band')
    ico(0.6, 1.6, -4.4, 0.0, Gold(), 1.2, 1.0, 0.5, 2, 'coin pile', 0.1, 3)
    for k in range(6): cyl(0.12, 0.04 * (k + 1), -1.2 + k * 0.3, -4.6, 0, Gold(), 10, 'coin stack')
    box(1.2, 0.6, 0.8, -0.2, -4.0, 0, Wood(), 'counting desk')

# ---------------- t88u: city decor and the river crossing ----------------
def lamp_post():
    """A timber lamp post with an iron lantern (about 3.4 m), lantern glass glowing."""
    box(0.5, 0.5, 0.3, 0, 0, 0, Blocks(), 'lamp foot')
    beam((0, 0, 0.3), (0, 0, 3.0), 0.16, Wood(), 'lamp post')
    beam((0, 0, 2.9), (0.6, 0, 2.9), 0.08, Iron(), 'lamp arm'); beam((0, 0, 2.5), (0.45, 0, 2.9), 0.05, Iron(), 'lamp strut')
    lan = [box(0.32, 0.32, 0.42, 0.6, 0, 2.3, Ember(), 'lantern glass'), pyramid(0.36, 0.22, 0.6, 0, 2.72, Iron(), 0.04),
           box(0.38, 0.38, 0.05, 0.6, 0, 2.28, Iron(), 'lantern base'), beam((0.6, 0, 2.94), (0.6, 0, 2.72), 0.03, Iron(), 'lantern hook')]
    spin('Spin_Sway_Lantern', (0.6, 0, 2.9), lan)

def flower_bed(seed=1):
    """A timber-edged bed of flowers (2.4 x 1.2 m)."""
    rnd = random.Random(seed)
    box(2.4, 1.2, 0.22, 0, 0, 0, Soil(), 'bed soil')
    for sx in (-1, 1): box(2.5, 0.12, 0.3, 0, sx * 0.62, 0, Wood(), 'bed edge')
    for sx in (-1, 1): box(0.12, 1.3, 0.3, sx * 1.22, 0, 0, Wood(), 'bed edge')
    cols = [Bloom(), Herb(), ClothRed(), ClothCream()]
    for k in range(14):
        x = rnd.uniform(-1.0, 1.0); y = rnd.uniform(-0.42, 0.42)
        ico(0.16, x, y, 0.32, Leaf(), 1, 1, 0.8, 1, 'leaves', 0.2, seed * 50 + k)
        ico(0.09, x + 0.03, y, 0.46, cols[(k + seed) % 4], 1, 1, 0.8, 1, 'bloom', 0.1, seed * 70 + k)

def Leaf(): return flat_mat('MI_Leaf', (0.07, 0.20, 0.05), 0.9)

def bush(seed=1):
    ico(0.8, 0, 0, 0.55, Leaf(), 1.15, 1.0, 0.8, 2, 'bush', 0.12, seed)
    ico(0.55, 0.55, 0.25, 0.5, Leaf(), 1, 1, 0.85, 2, 'bush', 0.12, seed + 1)
    for k in range(5): ico(0.08, math.cos(k) * 0.7, math.sin(k) * 0.6, 0.9, Bloom() if seed % 2 else ClothRed(), 1, 1, 1, 1, 'berry')

def fence_run():
    """A 3 m timber rail fence segment along x, centred."""
    fence([(-1.5, 0), (1.5, 0)], 1.0)

def bench():
    box(1.6, 0.45, 0.08, 0, 0, 0.45, Wood(), 'seat'); box(1.6, 0.08, 0.45, 0, 0.2, 0.55, Wood(), 'back')
    for x in (-0.65, 0.65): box(0.1, 0.4, 0.45, x, 0, 0, Wood(), 'bench leg')

def yard_goods(seed=1):
    """A small cluster of crates, a barrel and sacks, for the corners of the halls."""
    crates(-0.9, 0, 3 + seed % 3, seed, 0.7)
    barrel(1.3, 0.3, 0, 0.36, 0.85)
    sacks(-0.6, 0.85, 2, seed + 3)

def stone_bridge():
    """A stone arch bridge (deck 4.4 m wide) spanning 18 m along y; the deck meets the banks at z=0."""
    L, W = 18.0, 4.4
    bm = bmesh.new()
    n = 16
    top = []
    for i in range(n + 1):
        y = -L / 2 + L * i / n
        t = y / (L / 2)
        top.append((y, 0.25 + 1.2 * (1 - t * t)))
    # the deck: a thick slab following the hump
    for (y0, z0), (y1, z1) in zip(top, top[1:]):
        o = box(W, (y1 - y0) + 0.02, 0.5, 0, (y0 + y1) / 2, (z0 + z1) / 2 - 0.5, Blocks(), 'deck')
        for sx in (-1, 1):
            box(0.4, (y1 - y0) + 0.02, 0.85, sx * (W / 2 - 0.2), (y0 + y1) / 2, (z0 + z1) / 2, Slate(), 'parapet')
    # the arch spandrels: walls down to the water with a round opening
    for sx in (-1, 1):
        bm = bmesh.new()
        R = 5.2; zc = -3.6
        segs = 18
        for i in range(segs):
            a0 = math.pi * i / segs; a1 = math.pi * (i + 1) / segs
            y0, y1 = -math.cos(a0) * R, -math.cos(a1) * R
            za, zb = zc + math.sin(a0) * R, zc + math.sin(a1) * R
            ta = 0.25 + 1.2 * (1 - (y0 / (L / 2)) ** 2) - 0.5; tb = 0.25 + 1.2 * (1 - (y1 / (L / 2)) ** 2) - 0.5
            x = sx * W / 2
            v = [bm.verts.new((x, y0, za)), bm.verts.new((x, y1, zb)), bm.verts.new((x, y1, tb)), bm.verts.new((x, y0, ta))]
            bm.faces.new(v if sx > 0 else list(reversed(v)))
        obj_from_bm(bm, 'spandrel', Slate())
    # the barrel vault under the arch
    bm = bmesh.new()
    R = 5.2; zc = -3.6
    for i in range(18):
        a0 = math.pi * i / 18; a1 = math.pi * (i + 1) / 18
        p = [(-W / 2, -math.cos(a0) * R, zc + math.sin(a0) * R), (W / 2, -math.cos(a0) * R, zc + math.sin(a0) * R),
             (W / 2, -math.cos(a1) * R, zc + math.sin(a1) * R), (-W / 2, -math.cos(a1) * R, zc + math.sin(a1) * R)]
        bm.faces.new([bm.verts.new(q) for q in p])
    obj_from_bm(bm, 'vault', Blocks())
    # abutments on the banks and the voussoir ring
    for sy in (-1, 1):
        box(W + 0.8, 3.4, 4.2, 0, sy * (L / 2 - 1.2), -4.0, Blocks(), 'abutment')
        for sx in (-1, 1): box(0.6, 0.6, 1.4, sx * (W / 2 - 0.1), sy * (L / 2 - 0.3), 0.2, Blocks(), 'newel')
    for sx in (-1, 1):
        for i in range(9):
            a = math.pi * (i + 0.5) / 9
            box(0.12, 0.6, 0.6, sx * (W / 2 + 0.05), -math.cos(a) * 5.4, -3.6 + math.sin(a) * 5.4 - 0.3, Blocks(), 'voussoir')

def foot_bridge():
    """A timber footbridge (1.8 m wide) spanning 12 m along y on two trestles."""
    L, W = 12.0, 1.8
    for i in range(24):
        y = -L / 2 + (i + 0.5) * L / 24
        t = y / (L / 2)
        z = 0.2 + 0.7 * (1 - t * t)
        box(W, L / 24 - 0.04, 0.12, 0, y, z, Wood(), 'plank')
    for sy in (-0.28, 0.28):
        y = sy * L
        for sx in (-1, 1): beam((sx * 0.8, y, -2.8), (sx * 0.8, y, 0.85), 0.22, Wood(), 'trestle')
        beam((-1.0, y, 0.6), (1.0, y, 0.6), 0.18, Wood(), 'cap')
    for sx in (-1, 1):
        pts = [(sx * 0.85, -L / 2 + i * L / 6, 0.2 + 0.7 * (1 - ((-L / 2 + i * L / 6) / (L / 2)) ** 2)) for i in range(7)]
        for p in pts: beam(p, (p[0], p[1], p[2] + 1.0), 0.1, Wood(), 'baluster')
        for a, b in zip(pts, pts[1:]): beam((a[0], a[1], a[2] + 0.95), (b[0], b[1], b[2] + 0.95), 0.09, Wood(), 'handrail')

def water_gate():
    """A 6 m curtain-wall piece (same as Castle_Wall) with an arch over the river and an iron grille; base well below ground."""
    length, h, thick = 6.0, 5.5, 1.8
    top = 0.9 + h
    for sx in (-1, 1):
        box(1.0, thick + 0.6, top + 6.0, sx * (length / 2 - 0.5), 0, -6.0, Slate(), 'gate pier')
    box(length - 2.0, thick, top - 2.6, 0, 0, 2.6, Slate(), 'over arch')
    bm = bmesh.new()
    for i in range(12):
        a0 = math.pi * i / 12; a1 = math.pi * (i + 1) / 12
        p = [(-math.cos(a0) * 2.0, -thick / 2, 0.6 + math.sin(a0) * 2.0), (-math.cos(a1) * 2.0, -thick / 2, 0.6 + math.sin(a1) * 2.0),
             (-math.cos(a1) * 2.0, thick / 2, 0.6 + math.sin(a1) * 2.0), (-math.cos(a0) * 2.0, thick / 2, 0.6 + math.sin(a0) * 2.0)]
        bm.faces.new([bm.verts.new(q) for q in p])
    obj_from_bm(bm, 'arch soffit', Blocks())
    for i in range(7):
        a = math.pi * (i + 0.5) / 7
        box(0.5, 0.2, 0.5, -math.cos(a) * 2.2, -thick / 2 - 0.05, 0.6 + math.sin(a) * 2.2 - 0.25, Blocks(), 'voussoir')
    for i in range(7): box(0.08, 0.1, 6.0, -1.5 + i * 0.5, -thick / 2 + 0.25, -3.8, Iron(), 'grille bar')
    for z in (-1.0, 0.4, 1.6): box(3.6, 0.1, 0.08, 0, -thick / 2 + 0.25, z, Iron(), 'grille rail')
    box(length, 0.45, 0.5, 0, -thick / 2 + 0.22, top, Slate(), 'parapet')
    box(length, 0.35, 0.6, 0, thick / 2 - 0.17, top, Slate(), 'inner parapet')
    for i in range(4): box(0.8, 0.45, 0.9, -length / 2 + 0.75 + i * length / 4, -thick / 2 + 0.22, top + 0.5, Slate(), 'merlon')

def jetty():
    """A small timber jetty (6 m long, along y) with a moored rowing boat that rocks."""
    for i in range(10): box(1.8, 0.55, 0.1, 0, -i * 0.6, 0.15, Wood(), 'jetty plank')
    for i in range(3):
        for sx in (-1, 1): beam((sx * 0.85, -i * 2.6, -2.8), (sx * 0.85, -i * 2.6, 0.6), 0.2, Wood(), 'jetty pile')
    bx, by = 1.9, -3.6
    hull = [box(1.0, 3.0, 0.5, bx, by, -1.5, Wood(), 'hull')]
    for sy in (-1, 1):
        o = box(1.0, 0.8, 0.5, 0, 0, 0, Wood(), 'bow'); transform(o, Matrix.Translation((bx, by + sy * 1.7, -1.5)) @ Matrix.Scale(0.6, 4, (1, 0, 0)))
        hull.append(o)
    hull += [box(0.9, 0.2, 0.06, bx, by + k * 0.8, -1.07, Wood(), 'thwart') for k in (-1, 0, 1)]
    hull.append(beam((bx - 0.3, by - 0.4, -1.0), (bx + 0.9, by + 1.4, -0.85), 0.06, Wood(), 'oar'))
    spin('Spin_Sway_Boat', (bx, by, -1.6), hull)
    beam((0.85, -3.6, 0.6), (bx, by + 1.6, -1.05), 0.03, Cloth(), 'mooring rope')
    barrel(0.2, -0.4, 0.25, 0.32, 0.7)

# ---------------- t88u: state-map props for the four continents (metres; a map hex is about 8.5 m across) ----------------
def SnowM(): return flat_mat('MI_Snow', (0.90, 0.93, 0.98), 0.6)
def IceM(): return flat_mat('MI_Ice', (0.55, 0.78, 0.92), 0.15)
def SandstoneM(): return flat_mat('MI_Sandstone', (0.78, 0.52, 0.32), 0.9)
def SandstoneBandM(): return flat_mat('MI_SandstoneBand', (0.66, 0.40, 0.25), 0.9)
def SandM(): return flat_mat('MI_Sand', (0.88, 0.74, 0.50), 0.95)
def MudM(): return flat_mat('MI_Mud', (0.20, 0.15, 0.10), 0.5)
def MurkM(): return flat_mat('MI_Murk', (0.16, 0.22, 0.16), 0.08)
def DeadWoodM(): return flat_mat('MI_DeadWood', (0.34, 0.29, 0.24), 0.95)
def JungleLeafM(): return flat_mat('MI_JungleLeaf', (0.08, 0.30, 0.07), 0.8)
def FernM(): return flat_mat('MI_Fern', (0.14, 0.42, 0.10), 0.8)
def MossM(): return flat_mat('MI_Moss', (0.20, 0.34, 0.10), 0.95)
def BarkM(): return flat_mat('MI_Bark', (0.30, 0.20, 0.12), 0.9)
def RockM(): return flat_mat('MI_GreyRock', (0.46, 0.46, 0.48), 0.9)

def map_snow_rock(seed=1):
    ico(1.6, 0, 0, 0.6, RockM(), 1.2, 1.0, 0.9, 2, 'rock', 0.2, seed)
    ico(1.3, 0.1, 0, 1.55, SnowM(), 1.2, 1.0, 0.38, 2, 'snow cap', 0.15, seed + 1)
    ico(0.9, 1.5, 0.6, 0.3, RockM(), 1, 1, 0.8, 1, 'rock', 0.2, seed + 2)
    ico(0.7, 1.5, 0.6, 0.85, SnowM(), 1, 1, 0.35, 1, 'snow cap', 0.15, seed + 3)

def map_ice_shards():
    rnd = random.Random(4)
    for k in range(7):
        a = k * 0.9; r = 0.3 + (k % 3) * 0.5
        h = 1.4 + rnd.random() * 2.6
        o = cyl(0.35 + rnd.random() * 0.25, h, 0, 0, 0, IceM(), 6, 'ice shard', r2=0.02)
        transform(o, Matrix.Translation((math.cos(a) * r, math.sin(a) * r, 0)) @ Matrix.Rotation(rnd.uniform(-0.35, 0.35), 4, 'X') @ Matrix.Rotation(rnd.uniform(-0.35, 0.35), 4, 'Y'))
    ico(1.3, 0, 0, 0.0, SnowM(), 1.3, 1.1, 0.35, 2, 'drift', 0.1, 5)

def map_snowdrift():
    for k, (x, y, s) in enumerate([(0, 0, 1.8), (1.6, 0.8, 1.2), (-1.4, 0.6, 1.0), (0.4, -1.3, 0.9)]):
        ico(s, x, y, 0, SnowM(), 1.3, 1.0, 0.45, 2, 'drift', 0.08, k)
    for k in range(3): cyl(0.12, 0.9, -0.8 + k * 0.5, 1.6, 0.0, DeadWoodM(), 6, 'twig', r2=0.02)

def map_frozen_pond():
    cyl(3.2, 0.25, 0, 0, 0, SnowM(), 24, 'pond rim', r2=3.0)
    cyl(2.7, 0.08, 0, 0, 0.22, IceM(), 24, 'pond ice')
    for k in range(6):
        a = k * 1.05
        ico(0.5, math.cos(a) * 3.0, math.sin(a) * 3.0, 0.1, SnowM(), 1.2, 1, 0.5, 1, 'rim drift', 0.1, k)

def map_mesa(seed=1):
    rnd = random.Random(seed)
    z = 0.0
    r = 3.6
    for k in range(4):
        h = 0.7 + rnd.random() * 0.4
        cyl(r, h, 0, 0, z, SandstoneM() if k % 2 == 0 else SandstoneBandM(), 9, 'mesa layer', r2=r * 0.96)
        z += h; r *= 0.95
    cyl(r * 1.05, 0.25, 0, 0, z, SandstoneBandM(), 9, 'mesa top')
    for k in range(5):
        a = k * 1.3
        ico(0.6, math.cos(a) * 3.2, math.sin(a) * 3.2, 0, SandstoneM(), 1, 1, 0.7, 1, 'scree', 0.2, seed * 10 + k)

def map_dune():
    bm = bmesh.new()
    nx, ny = 14, 8
    vs = {}
    for i in range(nx + 1):
        for j in range(ny + 1):
            x = -4.0 + 8.0 * i / nx; y = -2.5 + 5.0 * j / ny
            ridge = 0.6 * math.sin(x * 0.8)
            t = (y - ridge)
            h = max(0.0, 1.6 * math.exp(-(t * t) / (1.2 if t > 0 else 3.0))) * (1 - (x / 4.0) ** 2)
            vs[i, j] = bm.verts.new((x, y, h))
    for i in range(nx):
        for j in range(ny): bm.faces.new((vs[i, j], vs[i + 1, j], vs[i + 1, j + 1], vs[i, j + 1]))
    obj_from_bm(bm, 'dune', SandM())

def map_desert_arch():
    for sx in (-1, 1): cyl(1.0, 3.6, sx * 2.0, 0, 0, SandstoneM(), 8, 'arch leg', r2=0.8)
    bm = bmesh.new()
    for i in range(10):
        a0 = math.pi * i / 10; a1 = math.pi * (i + 1) / 10
        for (a, b) in ((a0, a1),):
            p = [(-math.cos(a) * 2.6, -0.8, 3.2 + math.sin(a) * 1.4), (-math.cos(b) * 2.6, -0.8, 3.2 + math.sin(b) * 1.4),
                 (-math.cos(b) * 2.6, 0.8, 3.2 + math.sin(b) * 1.4), (-math.cos(a) * 2.6, 0.8, 3.2 + math.sin(a) * 1.4)]
            bm.faces.new([bm.verts.new(q) for q in p])
    obj_from_bm(bm, 'arch soffit', SandstoneBandM())
    box(6.0, 1.6, 1.2, 0, 0, 3.8, SandstoneM(), 'arch top')
    ico(1.2, 2.8, 1.0, 0, SandstoneM(), 1, 1, 0.6, 1, 'boulder', 0.2, 3)

def map_oasis():
    cyl(2.6, 0.2, 0, 0, 0, SandM(), 18, 'oasis bank', r2=2.4)
    cyl(2.1, 0.06, 0, 0, 0.17, Water(), 18, 'oasis water')
    for k in range(7):
        a = k * 0.9
        ico(0.3, math.cos(a) * 2.3, math.sin(a) * 2.3, 0.15, FernM(), 1, 1, 1.4, 1, 'oasis grass', 0.2, k)

def map_dead_tree(seed=1):
    rnd = random.Random(seed)
    beam((0, 0, 0), (0.2, 0.1, 3.2), 0.4, DeadWoodM(), 'dead trunk')
    for k in range(5):
        z = 1.6 + k * 0.35; a = k * 1.7 + rnd.random()
        beam((0.1, 0.05, z), (math.cos(a) * 1.4, math.sin(a) * 1.4, z + 0.8 + rnd.random() * 0.6), 0.14, DeadWoodM(), 'dead branch')
    for k in range(4):
        a = k * 1.57 + 0.4
        beam((0, 0, 0.4), (math.cos(a) * 0.9, math.sin(a) * 0.9, 0), 0.22, DeadWoodM(), 'root')
    cyl(1.4, 0.06, 0, 0, 0, MurkM(), 14, 'murk')

def map_mud_pool():
    cyl(3.0, 0.15, 0, 0, 0, MudM(), 16, 'mud rim', r2=2.8)
    cyl(2.3, 0.05, 0.2, 0.1, 0.13, MurkM(), 16, 'murk water')
    for k in range(5):
        a = k * 1.25
        for i in range(4): beam((math.cos(a) * 2.6 + i * 0.1, math.sin(a) * 2.6, 0.1), (math.cos(a) * 2.7 + i * 0.15, math.sin(a) * 2.6 + 0.1, 1.2 + i * 0.15), 0.05, flat_mat('MI_Reed', (0.50, 0.52, 0.28), 0.9), 'reed')
        ico(0.1, math.cos(a) * 2.75, math.sin(a) * 2.6, 1.3, flat_mat('MI_Cattail', (0.32, 0.20, 0.10), 0.9), 0.8, 0.8, 2.2, 1, 'cattail')

def map_stilt_hut():
    for x in (-1.2, 1.2):
        for y in (-1.0, 1.0): beam((x, y, -0.5), (x, y, 1.6), 0.18, DeadWoodM(), 'stilt')
    box(3.0, 2.6, 0.2, 0, 0, 1.6, Wood(), 'hut floor')
    box(2.4, 2.0, 1.6, 0, 0, 1.8, Wood(), 'hut walls')
    roof_x(2.4, 2.0, 1.4, 0, 0, 3.4, Straw(), 0.35, ends=Wood())
    box(0.7, 0.1, 1.2, 0, -1.02, 1.8, Dark(), 'hut door')
    beam((-0.3, -1.3, 1.6), (-0.3, -3.0, 0.0), 0.08, Wood(), 'ladder'); beam((0.3, -1.3, 1.6), (0.3, -3.0, 0.0), 0.08, Wood(), 'ladder')
    cyl(2.6, 0.05, 0, 0, 0, MurkM(), 16, 'murk')

def map_jungle_tree(seed=1):
    rnd = random.Random(seed)
    h = 6.0 + rnd.random() * 1.5
    cyl(0.45, h, 0, 0, 0, BarkM(), 8, 'jungle trunk', r2=0.3)
    for k in range(4):
        a = k * 1.57 + 0.3
        beam((0, 0, 1.4), (math.cos(a) * 1.3, math.sin(a) * 1.3, 0), 0.3, BarkM(), 'buttress root')
    for k, (x, y, z, s) in enumerate([(0, 0, h + 0.4, 2.4), (1.4, 0.6, h - 0.3, 1.8), (-1.3, -0.5, h - 0.2, 1.9), (0.3, -1.4, h, 1.7), (-0.4, 1.3, h + 0.1, 1.6)]):
        ico(s, x, y, z, JungleLeafM(), 1.1, 1.1, 0.72, 2, 'canopy', 0.22, seed * 20 + k)
    for k in range(3):
        a = k * 2.1
        beam((math.cos(a) * 1.4, math.sin(a) * 1.4, h - 0.6), (math.cos(a) * 1.5, math.sin(a) * 1.5, h - 3.0), 0.05, FernM(), 'vine')

def map_ferns(seed=1):
    rnd = random.Random(seed)
    for c in range(3):
        cx, cy = [(0, 0), (1.3, 0.7), (-1.1, 0.8)][c]
        for k in range(7):
            a = k * 0.9 + c
            o = box(0.35, 1.5, 0.05, 0, 0.75, 0, FernM(), 'frond')
            transform(o, Matrix.Translation((cx, cy, 0.1)) @ Matrix.Rotation(a, 4, 'Z') @ Matrix.Rotation(math.radians(35 + rnd.random() * 20), 4, 'X'))
    ico(0.6, 0.4, -0.9, 0.2, JungleLeafM(), 1.2, 1, 0.6, 1, 'undergrowth', 0.2, seed)

def map_jungle_ruin():
    box(5.0, 4.0, 0.6, 0, 0, 0, Blocks(), 'ruin base')
    box(3.8, 3.0, 0.6, 0, 0, 0.6, Blocks(), 'ruin step')
    box(2.6, 2.0, 1.8, 0, 0, 1.2, Blocks(), 'ruin shrine')
    box(1.0, 0.2, 1.2, 0, -1.0, 1.2, Dark(), 'ruin door')
    pyramid(2.6, 1.4, 0, 0, 3.0, Blocks(), 0.1)
    for (x, y) in [(-2.2, -1.6), (2.2, -1.6)]:
        box(0.6, 0.6, 2.4, x, y, 0.6, Blocks(), 'ruin pillar'); ico(0.5, x, y, 3.0, MossM(), 1, 1, 0.6, 1, 'moss', 0.2, int(x * 10))
    for k in range(6): ico(0.6, -2.0 + k * 0.8, 1.9, 0.6, MossM(), 1, 0.7, 0.6, 1, 'overgrowth', 0.25, k)
    ico(0.9, 0.0, 0.0, 3.6, JungleLeafM(), 1.4, 1.2, 0.5, 1, 'roof growth', 0.2, 9)
    for k in range(4): beam((-1.3 + k * 0.8, -1.05, 3.0), (-1.2 + k * 0.8, -1.08, 1.3 + (k % 2) * 0.4), 0.05, FernM(), 'vine')

BUILDS = {
    'Estate_Sheep': sheep, 'Estate_Gauntlet': gauntlet, 'Estate_Chest': chest, 'Estate_ChestOpen': lambda: chest(True), 'Estate_Farm': farm, 'Estate_Windmill': windmill, 'Estate_Sawmill': sawmill, 'Estate_Quarry': quarry,
    'Estate_Mine': lambda: mine(False), 'Estate_GoldMine': lambda: mine(True), 'Estate_Barracks': barracks, 'Estate_Smithy': smithy,
    'Estate_Academy': academy, 'Estate_Hospital': hospital, 'Estate_Tavern': tavern, 'Estate_Warehouse': warehouse,
    'Estate_Market': marketplace, 'Estate_Embassy': embassy, 'Estate_Watchtower': watchtower, 'Estate_Gatehouse': gatehouse,
    'Estate_Archery': archery, 'Estate_Stables': stables, 'Estate_DrillGround': drill_ground, 'Estate_HeroHall': hero_hall,
    'Estate_AllianceHall': alliance_hall, 'Estate_TradePost': trade_post, 'Estate_Prison': prison, 'Estate_Battery': tower_battery, 'Estate_Treasury': treasury,
    'Estate_LampPost': lamp_post, 'Estate_FlowerBed': lambda: flower_bed(1), 'Estate_FlowerBed2': lambda: flower_bed(2), 'Estate_Bush': lambda: bush(1), 'Estate_Bush2': lambda: bush(2),
    'Estate_Fence': fence_run, 'Estate_Bench': bench, 'Estate_Goods': lambda: yard_goods(1), 'Estate_Goods2': lambda: yard_goods(2),
    'Estate_Bridge': stone_bridge, 'Estate_FootBridge': foot_bridge, 'Estate_WaterGate': water_gate, 'Estate_Jetty': jetty,
    'Map_SnowRock': map_snow_rock, 'Map_IceShards': map_ice_shards, 'Map_Snowdrift': map_snowdrift, 'Map_FrozenPond': map_frozen_pond,
    'Map_Mesa': map_mesa, 'Map_Dune': map_dune, 'Map_DesertArch': map_desert_arch, 'Map_Oasis': map_oasis,
    'Map_DeadTree': map_dead_tree, 'Map_MudPool': map_mud_pool, 'Map_StiltHut': map_stilt_hut,
    'Map_JungleTree': map_jungle_tree, 'Map_JungleTree2': lambda: map_jungle_tree(2), 'Map_Ferns': map_ferns, 'Map_JungleRuin': map_jungle_ruin,
}

exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'lowpoly_kit.py')).read())  # t94u low-poly kit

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
    reset(); PARTS.clear(); SPIN.clear(); _FLAGS[0] = 0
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
