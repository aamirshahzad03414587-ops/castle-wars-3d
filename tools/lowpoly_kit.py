# t94u: the one low-poly kit (docs/ART.md). Every piece that used to come from KayKit, the Quaternius village or a Unity
# primitive is remodelled here with the shared helpers and palette, then swapped in through ArtLibrary.Alias.
# Executed inside tools/build_estate.py after its BUILDS table; adds 'Low_*' builds.

def GrassM(): return flat_mat('MI_LowGrass', (0.30, 0.48, 0.17), 0.95)
def PineM(): return flat_mat('MI_Pine', (0.10, 0.30, 0.12), 0.9)
def PineDarkM(): return flat_mat('MI_PineDark', (0.07, 0.22, 0.09), 0.9)
def CanopyM(): return flat_mat('MI_Canopy', (0.20, 0.42, 0.12), 0.9)
def CloudM(): return flat_mat('MI_Cloud', (0.96, 0.97, 1.0), 1.0)
def LilyM(): return flat_mat('MI_Lily', (0.16, 0.40, 0.14), 0.8)
def ReedM(): return flat_mat('MI_Reed', (0.36, 0.48, 0.16), 0.9)
def CanvasM(): return flat_mat('MI_Canvas', (0.86, 0.80, 0.66), 0.9)
def StumpM(): return flat_mat('MI_StumpTop', (0.70, 0.55, 0.34), 0.9)

def lp_pine(x, y, h, s=1.0, mat=None):
    cyl(0.16 * s, h * 0.3, x, y, 0, BarkM(), 6, 'pine trunk')
    m = mat or PineM()
    for k, (r, z, hh) in enumerate([(1.0, 0.22, 0.45), (0.78, 0.45, 0.4), (0.52, 0.66, 0.34)]):
        cyl(r * s * h * 0.28, hh * h, x, y, z * h, m, 7, 'pine tier', r2=0.02)

def lp_round_tree(x, y, h, seed=1):
    cyl(0.18, h * 0.45, x, y, 0, BarkM(), 6, 'tree trunk', r2=0.13)
    ico(h * 0.3, x, y, h * 0.62, CanopyM(), 1, 1, 0.9, 1, 'canopy', 0.15, seed)
    ico(h * 0.2, x + h * 0.18, y + h * 0.05, h * 0.5, CanopyM(), 1, 1, 0.9, 1, 'canopy', 0.15, seed + 1)

def low_tree_single(kind):
    if kind == 'A': lp_pine(0, 0, 4.6)
    else: lp_round_tree(0, 0, 4.4, 3)

def low_trees(kind, size):
    rnd = random.Random(hash((kind, size)) & 0xffff)
    n = {'small': 3, 'medium': 4, 'large': 6}[size]
    for i in range(n):
        a = i * 2.39996 + rnd.uniform(-0.3, 0.3); r = 0.0 if i == 0 else 1.2 + 0.55 * math.sqrt(i)
        x, y = math.cos(a) * r, math.sin(a) * r
        h = rnd.uniform(3.4, 5.0) * (1.15 if size == 'large' else 1.0)
        if kind == 'A': lp_pine(x, y, h, 1.0, PineDarkM() if i % 3 == 2 else PineM())
        else: lp_round_tree(x, y, h * 0.9, i + 7)

def low_stumps():
    rnd = random.Random(5)
    for i in range(4):
        a = i * 1.7; r = 0.4 + i * 0.5
        x, y = math.cos(a) * r, math.sin(a) * r
        cyl(0.28, 0.35, x, y, 0, BarkM(), 7, 'stump'); cyl(0.24, 0.03, x, y, 0.35, StumpM(), 7, 'stump top')
    hcyl(0.2, 2.0, (0.6, -0.8, 0.2), 'x', BarkM(), 7, 'log')

def low_rock(seed, w, h):
    ico(1.0, 0, 0, h * 0.35, RockM(), w, w * 0.85, h, 1, 'rock', 0.22, seed)

def low_hill(seed, n, h):
    rnd = random.Random(seed)
    for i in range(n):
        x, y = (rnd.uniform(-1.6, 1.6), rnd.uniform(-1.6, 1.6)) if i > 0 else (0, 0)
        r = 2.3 if i == 0 else rnd.uniform(1.3, 1.8)
        hh = h * 3.0 * (1.0 if i == 0 else 0.7)
        cyl(r, hh * 0.55, x, y, 0, GrassM(), 8, 'hill', r2=r * 0.75)
        cyl(r * 0.75, hh * 0.45, x, y, hh * 0.55, GrassM(), 8, 'hill top', r2=r * 0.25)

def low_mountain(seed, h):
    rnd = random.Random(seed)
    cyl(4.0, h, 0, 0, 0, RockM(), 7, 'mountain', r2=0.3)
    cyl(1.55, h * 0.3, 0, 0, h * 0.7, SnowM(), 7, 'snow cap', r2=0.25)
    cyl(2.4, h * 0.5, 2.2, 1.0, 0, RockM(), 6, 'shoulder', r2=0.2)
    cyl(2.0, h * 0.42, -2.0, -1.3, 0, BarkM() if False else RockM(), 6, 'shoulder', r2=0.2)

def low_cloud(big):
    parts = [(0, 0, 0, 1.6), (1.4, 0.2, -0.2, 1.1), (-1.4, -0.1, -0.25, 1.15)] + ([(0.6, 0.6, 0.5, 1.0), (2.4, 0, -0.5, 0.75)] if big else [])
    for i, (x, y, z, r) in enumerate(parts): ico(r, x, y, z, CloudM(), 1, 0.8, 0.7, 1, 'cloud', 0.1, i)

def low_waterlily(big):
    s = 1.3 if big else 1.0
    for i, (x, y) in enumerate([(0, 0), (0.5, 0.3), (-0.4, 0.35)]):
        cyl(0.32 * s, 0.03, x * s, y * s, 0, LilyM(), 8, 'lily pad')
    ico(0.1 * s, 0.05, 0, 0.06, ClothCream(), 1, 1, 0.7, 1, 'lily bloom')

def low_reeds(n, h):
    rnd = random.Random(n)
    for i in range(n):
        x, y = rnd.uniform(-0.5, 0.5), rnd.uniform(-0.5, 0.5)
        beam((x, y, 0), (x + rnd.uniform(-0.1, 0.1), y, h * rnd.uniform(0.7, 1.0)), 0.05, ReedM(), 'reed')
        if i % 2 == 0: box(0.09, 0.09, 0.3, x, y, h * 0.75, Wood(), 'cattail')

def low_crate(w, d, h, open_=False):
    box(w, d, h, 0, 0, 0, Wood(), 'crate')
    for sx in (-1, 1): box(0.06, d + 0.03, h + 0.02, sx * (w / 2 - 0.03), 0, 0, Blocks() if False else Wood(), 'crate edge')
    box(w + 0.02, d + 0.02, 0.06, 0, 0, h * 0.5, Iron(), 'crate band')
    if open_: box(w * 0.9, d * 0.9, 0.04, 0, 0, h - 0.04, Sack(), 'crate fill')

def low_flag(mat):
    beam((0, 0, 0), (0, 0, 2.8), 0.08, Wood(), 'flag pole')
    ico(0.08, 0, 0, 2.85, Gold(), 1, 1, 1, 1, 'finial')
    c = box(0.05, 1.4, 0.9, 0, 0, 0, mat, 'flag')
    transform(c, Matrix.Translation((0, 0.72, 1.75)))
    spin('Spin_Flag_1', (0, 0, 2.6), [c])

def low_ladder():
    for x in (-0.3, 0.3): box(0.08, 0.08, 3.0, x, 0, 0, Wood(), 'ladder rail')
    for k in range(7): box(0.6, 0.06, 0.06, 0, 0, 0.3 + k * 0.4, Wood(), 'rung')

def low_pallet():
    for k in range(5): box(1.2, 0.18, 0.05, 0, -0.5 + k * 0.25, 0.25, Wood(), 'slat')
    for y in (-0.5, 0, 0.5): box(1.2, 0.12, 0.22, 0, y, 0, Wood(), 'runner')

def low_lumber():
    for i in range(3):
        for j in range(3 - i):
            hcyl(0.22, 2.6, (0, (j - (2 - i) / 2) * 0.46, 0.22 + i * 0.4), 'x', BarkM(), 7, 'log')

def low_stones():
    rnd = random.Random(11)
    for i in range(6):
        box(rnd.uniform(0.5, 0.75), rnd.uniform(0.4, 0.6), 0.4, (i % 3 - 1) * 0.7, (i // 3) * 0.6 - 0.3, (0.4 if i == 4 else 0), Slate(), 'cut stone')

def low_sack(): ico(0.4, 0, 0, 0.3, Sack(), 1, 0.8, 0.8, 1, 'sack', 0.08, 3)

def low_tent():
    gable(2.6, 3.0, 2.2, 0, 0, 0, CanvasM(), 0.05, 'tent')
    beam((0, -1.6, 0), (0, -1.6, 2.4), 0.08, Wood(), 'tent pole'); beam((0, 1.6, 0), (0, 1.6, 2.4), 0.08, Wood(), 'tent pole')
    box(0.9, 0.06, 1.4, 0, -1.53, 0, Dark(), 'tent door')

def low_weaponrack():
    box(1.6, 0.12, 0.12, 0, 0, 0.9, Wood(), 'rack bar'); box(1.6, 0.4, 0.1, 0, 0, 0, Wood(), 'rack foot')
    for x in (-0.75, 0.75): box(0.1, 0.1, 1.2, x, 0, 0, Wood(), 'rack post')
    for k in range(4):
        beam((-0.5 + k * 0.33, 0.1, 0.05), (-0.5 + k * 0.33, 0.12, 1.7), 0.04, Wood(), 'spear shaft')
        cyl(0.05, 0.22, -0.5 + k * 0.33, 0.12, 1.7, Iron(), 6, 'spear head', r2=0.0)

def low_wheelbarrow():
    box(0.8, 1.0, 0.4, 0, 0.1, 0.35, Wood(), 'barrow tub')
    hcyl(0.25, 0.08, (0, -0.55, 0.25), 'x', Wood(), 8, 'barrow wheel')
    for x in (-0.3, 0.3): beam((x, 0.5, 0.5), (x, 1.2, 0.55), 0.06, Wood(), 'handle'); box(0.06, 0.06, 0.4, x, 0.5, 0, Wood(), 'barrow leg')

def low_bucket(arrows):
    cyl(0.25, 0.4, 0, 0, 0, Wood(), 8, 'bucket', r2=0.28); cyl(0.29, 0.05, 0, 0, 0.32, Iron(), 8, 'bucket hoop')
    if arrows:
        for k in range(6):
            a = k * 1.05; beam((math.cos(a) * 0.1, math.sin(a) * 0.1, 0.1), (math.cos(a) * 0.16, math.sin(a) * 0.16, 0.9), 0.025, Wood(), 'arrow')
            box(0.03, 0.1, 0.12, math.cos(a) * 0.16, math.sin(a) * 0.16, 0.82, ClothCream(), 'fletch')
    else: cyl(0.23, 0.02, 0, 0, 0.3, Water(), 8, 'bucket water')

def low_target(): target(0, 0, 0.0, 0.6)

def low_haycart():
    box(1.6, 2.6, 0.2, 0, 0, 0.7, Wood(), 'cart bed')
    for sx in (-1, 1): box(0.1, 2.6, 0.4, sx * 0.8, 0, 0.9, Wood(), 'cart side')
    ico(1.0, 0, 0, 1.15, Straw(), 0.8, 1.25, 0.6, 1, 'hay', 0.1, 4)
    for sx in (-1, 1): hcyl(0.45, 0.1, (sx * 0.9, -0.4, 0.45), 'x', Wood(), 10, 'cart wheel')
    beam((0, 1.3, 0.75), (0, 2.6, 0.5), 0.1, Wood(), 'cart shaft')

def low_ruin():
    box(5.0, 4.0, 0.5, 0, 0, 0, Blocks(), 'ruin base')
    box(5.0, 0.5, 2.2, 0, -1.75, 0.5, Slate(), 'ruin wall'); box(0.5, 2.5, 1.4, -2.25, -0.25, 0.5, Slate(), 'ruin wall')
    box(1.8, 0.5, 1.2, 1.6, 1.75, 0.5, Slate(), 'ruin wall')
    for i in range(5): box(0.5, 0.4, 0.35, -1 + i * 0.6, 0.6 + (i % 2) * 0.4, 0.5, Blocks(), 'rubble')
    beam((-1.5, -1.5, 2.6), (1.2, 1.2, 0.5), 0.2, Wood(), 'fallen beam')

def low_field():
    box(6.0, 6.0, 0.15, 0, 0, 0, Soil(), 'field soil')
    for k in range(6): box(5.6, 0.45, 0.45, 0, -2.5 + k, 0.15, Wheat(), 'wheat row')

def low_stage(level):
    """A building plot: a staked timber outline (A), plus walls going up (B) and scaffolding (C)."""
    box(6.0, 6.0, 0.25, 0, 0, 0, Soil(), 'plot soil')
    for x, y in [(-2.8, -2.8), (2.8, -2.8), (2.8, 2.8), (-2.8, 2.8)]: box(0.2, 0.2, 0.9, x, y, 0, Wood(), 'stake')
    fence([(-2.8, -2.8), (2.8, -2.8), (2.8, 2.8), (-2.8, 2.8), (-2.8, -2.8)], 0.6)
    if level >= 1:
        box(4.6, 0.5, 1.6, 0, -2.0, 0.25, Slate(), 'rising wall'); box(0.5, 4.0, 1.1, -2.05, 0.2, 0.25, Slate(), 'rising wall')
        crates(1.0, 1.2, 3, 4, 0.6)
    if level >= 2:
        for x in (-2.4, 0, 2.4):
            for y in (-2.4, 2.4): beam((x, y, 0.25), (x, y, 4.0), 0.14, Wood(), 'scaffold pole')
        for z in (1.6, 3.2): box(5.2, 0.8, 0.08, 0, -2.4, z, Wood(), 'scaffold deck'); box(5.2, 0.8, 0.08, 0, 2.4, z, Wood(), 'scaffold deck')
        low_ladder_at = box(0.5, 0.06, 0.06, 2.6, -2.4, 0.3, Wood(), 'rung')

def low_scaffold(): low_stage(2)

def low_fence_wood(): fence([(0, -1.5), (0, 1.5)], 1.1)

def low_fence_stone():
    box(0.5, 3.0, 0.8, 0, 0, 0, Slate(), 'drystone wall')
    box(0.6, 3.0, 0.15, 0, 0, 0.8, Blocks(), 'wall cap')

def low_cannonball(): ico(0.4, 0, 0, 0.4, RockM(), 1, 1, 1, 1, 'shot', 0.05, 2)

def low_home(kind):
    if kind == 'A': timber_house(4.0, 4.0, 2.6)
    else:
        timber_house(4.4, 5.0, 3.2)
        box(0.7, 0.7, 2.2, 1.2, 1.4, 4.6, Blocks(), 'chimney')

def low_cottage():
    timber_house(4.6, 4.4, 2.8)
    box(0.7, 0.7, 2.0, -1.2, 1.2, 4.2, Blocks(), 'chimney')

def low_house():
    timber_house(6.0, 6.0, 4.6)
    box(0.8, 0.8, 2.6, 1.8, 1.6, 6.6, Blocks(), 'chimney')
    for t in (-2.0, 0, 2.0): window(t, -3.05, 3.6, 'y-', 0.7, 1.0)

def low_townhouse():
    timber_house(6.0, 7.0, 6.0)
    box(6.6, 7.6, 0.25, 0, 0, 3.6, Wood(), 'jetty floor')
    box(0.8, 0.8, 2.6, -1.8, 2.0, 8.4, Blocks(), 'chimney')
    for t in (-2.0, 0, 2.0): window(t, -3.55, 4.6, 'y-', 0.7, 1.1)

def low_longhouse():
    timber_house(6.0, 11.0, 3.6)
    box(0.8, 0.8, 2.4, 0, 3.5, 6.2, Blocks(), 'chimney')

def low_hall():
    timber_house(8.0, 9.0, 6.0)
    box(1.0, 1.0, 3.0, 2.6, 2.4, 9.0, Blocks(), 'chimney')
    for t in (-2.6, 0, 2.6): window(t, -4.55, 4.4, 'y-', 0.8, 1.3)

def low_tower():
    box(4.0, 4.0, 0.6, 0, 0, 0, Blocks(), 'tower plinth'); box(3.4, 3.4, 9.0, 0, 0, 0.6, Slate(), 'tower')
    merlons_rect(3.6, 3.6, 9.6)
    for f in ('y-', 'x+'): slit(0, -1.75, 5.0, f) if f == 'y-' else slit(1.75, 0, 5.0, f)
    arch_door(0, -1.75, 0.6, 1.2, 2.2)

BUILDS.update({
    'Low_TreeSingleA': lambda: low_tree_single('A'), 'Low_TreeSingleB': lambda: low_tree_single('B'),
    'Low_TreesA_small': lambda: low_trees('A', 'small'), 'Low_TreesA_medium': lambda: low_trees('A', 'medium'), 'Low_TreesA_large': lambda: low_trees('A', 'large'),
    'Low_TreesB_small': lambda: low_trees('B', 'small'), 'Low_TreesB_medium': lambda: low_trees('B', 'medium'), 'Low_TreesB_large': lambda: low_trees('B', 'large'),
    'Low_Stumps': low_stumps,
    'Low_RockA': lambda: low_rock(1, 1.0, 0.45), 'Low_RockB': lambda: low_rock(2, 0.9, 0.8), 'Low_RockC': lambda: low_rock(3, 1.1, 1.0),
    'Low_RockD': lambda: low_rock(4, 0.9, 0.9), 'Low_RockE': lambda: low_rock(5, 1.4, 0.8),
    'Low_HillA': lambda: low_hill(1, 1, 0.45), 'Low_HillB': lambda: low_hill(2, 1, 0.6), 'Low_HillC': lambda: low_hill(3, 1, 0.8),
    'Low_HillsA': lambda: low_hill(4, 3, 0.75), 'Low_HillsB': lambda: low_hill(5, 3, 0.45), 'Low_HillsC': lambda: low_hill(6, 3, 0.6),
    'Low_MountainA': lambda: low_mountain(1, 7.0), 'Low_MountainB': lambda: low_mountain(2, 9.0), 'Low_MountainC': lambda: low_mountain(3, 8.0),
    'Low_CloudBig': lambda: low_cloud(True), 'Low_CloudSmall': lambda: low_cloud(False),
    'Low_LilyA': lambda: low_waterlily(False), 'Low_LilyB': lambda: low_waterlily(True),
    'Low_ReedsA': lambda: low_reeds(5, 1.2), 'Low_ReedsB': lambda: low_reeds(4, 1.6), 'Low_ReedsC': lambda: low_reeds(7, 1.5),
    'Low_Barrel': lambda: barrel(0, 0, 0, 0.42, 1.0), 'Low_BucketArrows': lambda: low_bucket(True), 'Low_BucketWater': lambda: low_bucket(False),
    'Low_Crate': lambda: low_crate(0.9, 0.9, 0.9), 'Low_CrateSmall': lambda: low_crate(0.6, 0.6, 0.6), 'Low_CrateLong': lambda: low_crate(1.8, 0.9, 0.7),
    'Low_CrateOpen': lambda: low_crate(1.5, 0.9, 0.9, True),
    'Low_FlagBlue': lambda: low_flag(ClothBlue()), 'Low_FlagRed': lambda: low_flag(ClothRed()), 'Low_FlagGreen': lambda: low_flag(ClothGreen()), 'Low_FlagYellow': lambda: low_flag(Bloom()),
    'Low_Ladder': low_ladder, 'Low_Pallet': low_pallet, 'Low_Lumber': low_lumber, 'Low_Stones': low_stones, 'Low_Sack': low_sack, 'Low_Tent': low_tent,
    'Low_WeaponRack': low_weaponrack, 'Low_Wheelbarrow': low_wheelbarrow, 'Low_Target': low_target, 'Low_HayCart': low_haycart,
    'Low_Ruin': low_ruin, 'Low_Field': low_field, 'Low_StageA': lambda: low_stage(0), 'Low_StageB': lambda: low_stage(1), 'Low_StageC': lambda: low_stage(2),
    'Low_Scaffold': low_scaffold, 'Low_FenceWood': low_fence_wood, 'Low_FenceStone': low_fence_stone, 'Low_Shot': low_cannonball,
    'Low_HomeA': lambda: low_home('A'), 'Low_HomeB': lambda: low_home('B'), 'Low_Tower': low_tower,
    'Low_Cottage': low_cottage, 'Low_House': low_house, 'Low_Townhouse': low_townhouse, 'Low_LongHouse': low_longhouse, 'Low_Hall': low_hall,
})

# ---- M10: unique annexes, one per hall, replacing the shared cottage ----
def lean_to(w, d, h, x=0, y=0, roof=None):
    for px in (-w / 2, w / 2):
        for py in (-d / 2, d / 2): beam((x + px, y + py, 0), (x + px, y + py, h + (0.5 if py > 0 else 0)), 0.2, Wood(), 'lean post')
    r = box(w + 0.5, d + 0.6, 0.15, 0, 0, 0, roof or Tiles(), 'lean roof')
    transform(r, Matrix.Translation((x, y, h + 0.25)) @ Matrix.Rotation(math.atan2(0.5, d), 4, 'X'))
    box(w, 0.15, h, x, y + d / 2, 0, Wood(), 'lean back')

def annex_fletcher():
    timber_house(3.6, 3.2, 2.4)
    for k in range(3): low_bucket_at = cyl(0.25, 0.4, -2.4, -1.0 + k * 0.7, 0, Wood(), 8, 'arrow bucket')
    target(2.6, -0.6, 0.0, 0.5)

def annex_haybarn():
    lean_to(4.4, 3.4, 2.6)
    for k in range(4): box(1.0, 0.7, 0.6, -1.4 + (k % 2) * 1.1, -0.4 + (k // 2) * 0.8, (k // 2) * 0.6, Straw(), 'hay bale')
    fence([(-2.6, -2.4), (2.6, -2.4)], 1.0)

def annex_library():
    box(4.0, 3.6, 0.5, 0, 0, 0, Blocks(), 'plinth'); box(3.6, 3.2, 3.4, 0, 0, 0.5, Slate(), 'library')
    gable(3.6, 3.2, 1.6, 0, 0, 3.9, Slate(), 0.35, 'slate roof')
    for t in (-1.0, 1.0): window(t, -1.65, 1.6, 'y-', 0.6, 1.6)
    arch_door(0, -1.65, 0.5, 0.9, 1.8)

def annex_herbshed():
    timber_house(3.2, 2.8, 2.2)
    box(2.8, 1.4, 0.25, 0, -2.6, 0, Soil(), 'herb bed')
    for k in range(6): ico(0.22, -1.1 + k * 0.45, -2.6, 0.38, Herb() if k % 2 else Greens(), 1, 1, 0.8, 1, 'herb', 0.15, k)

def annex_coalstore():
    lean_to(3.8, 3.0, 2.4)
    ico(1.0, -0.6, 0, 0.2, Dark(), 1.2, 1.0, 0.6, 1, 'coal heap', 0.2, 3)
    for k in range(3): barrel(1.2, -0.8 + k * 0.8, 0, 0.35, 0.8)

def annex_granary():
    box(3.6, 3.6, 0.6, 0, 0, 0, Blocks(), 'granary base')
    cyl(1.6, 3.6, 0, 0, 0.6, Plaster(), 12, 'granary')
    cyl(1.9, 1.6, 0, 0, 4.2, Tiles(), 12, 'granary roof', r2=0.1)
    box(0.9, 0.12, 1.8, 0, -1.62, 0.6, Wood(), 'granary door')

def annex_logstore():
    lean_to(4.4, 2.8, 2.4)
    for i in range(3):
        for j in range(4 - i): hcyl(0.25, 3.6, (0, -0.6 + (j - (3 - i) / 2) * 0.5, 0.25 + i * 0.44), 'x', BarkM(), 8, 'log')

def annex_stoneshed():
    box(3.6, 3.0, 2.2, 0, 0, 0, Slate(), 'stone shed'); gable(3.6, 3.0, 1.3, 0, 0, 2.2, Slate(), 0.3, 'shed roof')
    box(1.0, 0.12, 1.7, 0, -1.55, 0, Wood(), 'shed door')
    for i in range(5): box(0.7, 0.5, 0.45, 2.4, -1.0 + i * 0.5, (i % 2) * 0.45, Blocks(), 'cut block')

def annex_brewhouse():
    timber_house(3.6, 3.4, 2.4)
    box(0.7, 0.7, 2.2, 1.0, 0.9, 3.6, Blocks(), 'chimney')
    for k in range(4): barrel(-2.5, -1.2 + k * 0.8, 0, 0.38, 0.9)

def annex_vault():
    box(3.4, 3.4, 0.4, 0, 0, 0, Blocks(), 'vault plinth'); box(3.0, 3.0, 2.6, 0, 0, 0.4, Blocks(), 'vault')
    merlons_rect(3.0, 3.0, 3.0, 0, 0, 0.5, 0.5, 0.4, 0.5)
    box(1.0, 0.15, 1.8, 0, -1.55, 0.4, Iron(), 'iron door')
    for t in (-0.3, 0.3): box(0.08, 0.17, 1.6, t, -1.6, 0.5, Gold(), 'door band')

def annex_stalls():
    cols = [ClothRed(), ClothBlue(), ClothCream()]
    for k in range(3):
        x = -3.0 + k * 3.0
        box(2.2, 1.2, 0.9, x, 0, 0, Wood(), 'stall counter')
        for px in (-1.0, 1.0): beam((x + px, 0.5, 0), (x + px, 0.5, 2.3), 0.1, Wood(), 'stall post'); beam((x + px, -0.6, 0), (x + px, -0.6, 2.0), 0.1, Wood(), 'stall post')
        r = box(2.5, 1.8, 0.08, 0, 0, 0, cols[k], 'awning'); transform(r, Matrix.Translation((x, -0.05, 2.15)) @ Matrix.Rotation(0.25, 4, 'X'))
        crates(x - 0.8, 0.0, 2, k + 1, 0.4)

def annex_bunkhouse():
    timber_house(3.6, 7.0, 2.6)
    low_weaponrack_at = None
    box(1.6, 0.12, 0.12, 2.4, -2.0, 0.9, Wood(), 'rack bar')
    for k in range(4): beam((1.8 + k * 0.4, -2.0, 0.05), (1.8 + k * 0.4, -1.98, 1.7), 0.04, Wood(), 'spear shaft')

def annex_caravan():
    low_haycart()
    gable(2.2, 2.6, 1.8, -3.0, 0, 0, CanvasM(), 0.05, 'trade tent')
    crates(1.6, 1.2, 3, 9, 0.55)

def annex_bannerhall():
    timber_house(5.0, 4.4, 3.2)
    for k, m in enumerate((ClothBlue(), ClothRed(), ClothGreen())):
        beam((-1.8 + k * 1.8, -3.0, 0), (-1.8 + k * 1.8, -3.0, 4.4), 0.1, Wood(), 'banner pole')
        box(0.9, 0.05, 1.6, -1.8 + k * 1.8 + 0.5, -3.0, 2.6, m, 'banner')

BUILDS.update({
    'Low_AnnexFletcher': annex_fletcher, 'Low_AnnexHayBarn': annex_haybarn, 'Low_AnnexLibrary': annex_library, 'Low_AnnexHerbShed': annex_herbshed,
    'Low_AnnexCoalStore': annex_coalstore, 'Low_AnnexGranary': annex_granary, 'Low_AnnexLogStore': annex_logstore, 'Low_AnnexStoneShed': annex_stoneshed,
    'Low_AnnexBrewHouse': annex_brewhouse, 'Low_AnnexVault': annex_vault, 'Low_AnnexStalls': annex_stalls, 'Low_AnnexBunkhouse': annex_bunkhouse,
    'Low_AnnexCaravan': annex_caravan, 'Low_AnnexBannerHall': annex_bannerhall,
})

# ---- M10b: water and people (t101u) ----
def low_well():
    # round stone well with a timber windlass; the crank wheel turns (Spin_Disc_Wheel)
    cyl(1.15, 0.9, 0, 0, 0, Blocks(), 10, 'well ring')
    cyl(0.95, 0.06, 0, 0, 0.82, Water(), 10, 'well water')
    for x in (-1.0, 1.0): beam((x, 0, 0.8), (x, 0, 2.6), 0.18, Wood(), 'well post')
    gable(2.6, 1.6, 0.8, 0, 0, 2.6, Tiles(), 0.2, 'well roof')
    hcyl(0.12, 2.1, (0, 0, 2.15), 'x', Wood(), 8, 'windlass')
    c = Vector((1.18, 0, 2.15))
    parts = [hcyl(0.42, 0.08, c, 'x', Wood(), 10, 'crank wheel')]
    for k in range(4):
        a = math.pi * k / 2
        parts.append(beam(c + Vector((0, math.cos(a) * 0.1, math.sin(a) * 0.1)), c + Vector((0, math.cos(a) * 0.42, math.sin(a) * 0.42)), 0.06, Wood(), 'crank spoke'))
    spin('Spin_Disc_Wheel_Well', c, parts)
    beam((0, 0, 2.05), (0, 0, 1.2), 0.03, Iron(), 'rope')
    cyl(0.18, 0.3, 0, 0, 0.95, Wood(), 8, 'bucket')
    cyl(0.2, 0.35, 1.4, -0.8, 0, Wood(), 8, 'spare bucket')

def low_watertower():
    # stone tower carrying a timber tank; a pump wheel turns at its foot and a pennant swings on top
    box(3.2, 3.2, 4.2, 0, 0, 0, Blocks(), 'tower')
    for x in (-1.3, 1.3):
        for y in (-1.3, 1.3): beam((x, y, 4.2), (x, y, 5.0), 0.25, Wood(), 'tank leg')
    cyl(1.9, 2.0, 0, 0, 5.0, Wood(), 12, 'tank')
    for z in (5.3, 6.5): cyl(1.95, 0.12, 0, 0, z, Iron(), 12, 'tank hoop')
    cyl(2.1, 1.0, 0, 0, 7.0, Tiles(), 12, 'tank roof', r2=0.15)
    box(0.9, 0.12, 1.8, 0, -1.62, 0, Wood(), 'tower door')
    beam((1.7, 0, 0.4), (1.7, 0, 6.0), 0.18, Iron(), 'pipe')
    c = Vector((2.25, 0.0, 1.5))
    parts = [hcyl(0.22, 0.5, c, 'x', Wood(), 10, 'pump hub')]
    for k in range(8):
        a = 2 * math.pi * k / 8
        r = Vector((0, math.cos(a), math.sin(a)))
        parts.append(beam(c + r * 0.2, c + r * 1.3, 0.1, Wood(), 'pump spoke'))
        o = box(0.45, 0.06, 0.4, 0, 0, -0.2, Wood(), 'pump paddle')
        transform(o, Matrix.Translation(c + r * 1.3) @ Matrix.Rotation(a + math.pi / 2, 4, 'X')); parts.append(o)
    spin('Spin_Disc_Wheel_Pump', c, parts)
    box(1.4, 3.4, 0.5, 2.25, 0, 0, Blocks(), 'pump trough'); box(1.1, 3.1, 0.06, 2.25, 0, 0.45, Water(), 'trough water')
    beam((0, 0, 7.9), (0, 0, 9.2), 0.06, Wood(), 'pennant pole')
    flag = box(0.9, 0.04, 0.5, 0.45, 0, 8.6, ClothBlue(), 'pennant')
    spin('Spin_Flag_Pennant', (0, 0, 8.6), [flag])

def low_spring():
    # a spring: a ring of boulders round a clear pool, reeds at the edge
    cyl(2.4, 0.08, 0, 0, 0.02, Water(), 12, 'spring pool')
    for k in range(9):
        a = 2 * math.pi * k / 9
        ico(0.5 + (k % 3) * 0.12, math.cos(a) * 2.5, math.sin(a) * 2.5, 0.2, RockM(), 1.2, 1.0, 0.7, 1, 'spring rock', 0.15, k)
    for k in range(6):
        a = 2 * math.pi * k / 6 + 0.3
        beam((math.cos(a) * 2.0, math.sin(a) * 2.0, 0), (math.cos(a) * 2.1, math.sin(a) * 2.0, 1.1 + (k % 2) * 0.3), 0.06, ReedM(), 'reed')

def low_oasis():
    # an oasis: a sandy-rimmed pool under leaning palms
    cyl(3.0, 0.12, 0, 0, 0, SandM(), 14, 'oasis rim')
    cyl(2.5, 0.08, 0, 0, 0.08, Water(), 14, 'oasis pool')
    for k, (px, py, lean) in enumerate(((2.6, 1.4, 0.35), (-2.4, 1.8, -0.3), (0.4, -3.0, 0.25))):
        top = Vector((px + lean * 2.0, py, 4.2 + k * 0.4))
        for s in range(4):
            a = Vector((px, py, 0)).lerp(top, s / 4); b = Vector((px, py, 0)).lerp(top, (s + 1) / 4)
            beam(a, b, 0.32 - s * 0.04, BarkM(), 'palm trunk')
        for f in range(6):
            ang = 2 * math.pi * f / 6
            tip = top + Vector((math.cos(ang) * 1.8, math.sin(ang) * 1.8, -0.7))
            beam(top, tip, 0.22, JungleLeafM(), 'palm frond')
    for k in range(4): ico(0.35, -1.0 + k * 0.7, 2.7, 0.1, Greens(), 1, 1, 0.6, 1, 'oasis shrub', 0.1, k)

BUILDS.update({'Low_Well': low_well, 'Low_WaterTower': low_watertower, 'Low_Spring': low_spring, 'Low_Oasis': low_oasis})

# ---- M10c: 1x1 interior tiles (4 m) ----
def low_roadtile():
    # a 4 m cobbled road tile: a flat bed with a few raised setts and kerb strips; fits its 1x1 tile exactly
    box(3.96, 3.96, 0.1, 0, 0, 0, Blocks(), 'road bed')
    for i in range(4):
        for j in range(4):
            if (i + j) % 2: continue
            box(0.82, 0.82, 0.05, -1.48 + i * 0.99, -1.48 + j * 0.99, 0.1, RockM(), 'road sett')
    for y in (-1.9, 1.9): box(3.96, 0.16, 0.16, 0, y, 0, Blocks(), 'road kerb')

def low_planter():
    # a stone planter with a little round tree and two shrubs
    box(1.8, 1.8, 0.6, 0, 0, 0, Blocks(), 'planter box')
    box(1.6, 1.6, 0.08, 0, 0, 0.55, BarkM(), 'planter soil')
    beam((0, 0, 0.6), (0, 0, 2.0), 0.16, BarkM(), 'planter trunk')
    ico(0.85, 0, 0, 2.4, Greens(), 1, 1, 0.9, 1, 'planter crown', 0.12, 3)
    for k, (x, y) in enumerate(((0.5, 0.45), (-0.5, -0.4))): ico(0.3, x, y, 0.75, Greens(), 1, 1, 0.8, 1, 'planter shrub', 0.1, k)

BUILDS.update({'Low_RoadTile': low_roadtile, 'Low_Planter': low_planter})
