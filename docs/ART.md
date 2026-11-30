# Castle Wars 3D art bible (t94u)

One clean, consistent **low-poly** style, made by us in Blender. No bought assets, no photo textures, no mixed kits.

## Look
- Flat-shaded facets (FBX exported with face smoothing), solid colours from the palette below, URP Lit with low smoothness.
- Clean bevels: every box gets one 6 cm chamfer (smaller on thin boards) in `tools/build_castle.py` `box()`.
- Low facet counts: cylinders and cones use about half the old segment count (min 6), icospheres subdivision 1.
- Shapes read at phone distance: chunky roofs with overhangs, visible chimneys, framed doors and windows.
- Landscape camera, warm daylight, soft shadows. No outlines, no gradients, no normal maps.

## Palette (Blender linear values; Unity converts them with `.gamma`)
| Use | Material | Linear RGB |
|---|---|---|
| Wall stone | MI_CastleSlates | 0.58 0.56 0.52 |
| Plinth/trim stone | MI_CastleBlocks | 0.44 0.42 0.39 |
| Roof tiles | MI_RoundTiles | 0.62 0.22 0.12 |
| Timber | MI_WoodTrim | 0.36 0.22 0.12 |
| Plaster | MI_Plaster | 0.86 0.79 0.63 |
| Rock | MI_RockFace / MI_GreyRock | 0.46 0.43 0.39 |
| Soil | MI_Soil | 0.40 0.29 0.18 |
| Grass mounds | MI_LowGrass | 0.30 0.48 0.17 |
| Pine / dark pine | MI_Pine / MI_PineDark | 0.10 0.30 0.12 / 0.07 0.22 0.09 |
| Broadleaf canopy | MI_Canopy | 0.20 0.42 0.12 |
| Bark | MI_Bark | 0.30 0.20 0.12 |
| Iron | MI_Iron | 0.16 0.16 0.17 |
| Gold trim | MI_GoldOre | 0.86 0.66 0.18 |
| Team blue / red cloth | MI_ClothBlue / MI_ClothRed | 0.12 0.22 0.52 / 0.55 0.10 0.08 |
| Snow / ice | MI_Snow / MI_Ice | 0.90 0.93 0.98 / 0.55 0.78 0.92 |
| Sand / sandstone | MI_Sand / MI_Sandstone | 0.88 0.74 0.50 / 0.78 0.52 0.32 |
| Mud / murky water | MI_Mud / MI_Murk | 0.20 0.15 0.10 / 0.16 0.22 0.16 |

Ground (sRGB, `GroundMesh.Flat`): grass 0.42 0.62 0.26, packed earth 0.66 0.52 0.36, cobbles 0.70 0.67 0.60,
snow 0.93 0.96 1.00, sand 0.91 0.78 0.54, mud 0.45 0.35 0.24. River water stays the animated blue shader.

## Scale (metres, 1 Unity unit = 1 m)
- City cell 3 m; halls fill about 86% of their plot; the keep plot is 4x4 cells.
- People about 1.9 m in the city; doors 2.0-2.2 m; one storey about 3 m; wall segment 4.4 m; corner towers on every corner.
- Old kit props keep their on-screen sizes through `ArtLibrary.Alias`, which records the old model's bounds and fits the remake to them.

## Layout discipline
- Every hall is square to the grid (0/90/180/270) and faces its street (`BuildingVisuals.YawFor`).
- Straight streets: the high street from the south gate over the bridge to the keep plaza, the cross street through the plaza,
  and a straight cobbled side street from every door to the street it faces.
- The curtain wall is one closed ring of equal segments, a tower on every corner, one gatehouse on the south side,
  water gates where the river passes; no ruined gaps.

## Sources
- All buildings, walls, props, trees, rocks, hills, clouds and map props: modelled in Blender by us
  (`tools/build_castle.py`, `tools/build_estate.py`, `tools/lowpoly_kit.py`), CC0 by us.
- The old KayKit (CC0), Quaternius village (CC0) and Poly Haven (CC0) assets are no longer drawn in low-poly mode;
  their files stay in the repo only until every reference is gone (tracked in PROGRESS.md).
- Characters: one low-poly set built by `tools/build_lowpoly_humans.py` (swordsman, spearman, archer, rider, commander,
  bandit variants, townsman, peasant). Only the skeleton is reused from the vinish.dev knight rig (CC BY 4.0, credited in
  Resources/Art/LICENSE-vinish-knights-CC-BY-4.0.txt); every mesh is ours. Animations: Quaternius Universal Animation
  Library (CC0) through Unity Humanoid retargeting. Weapons (sword, spear, bow): Quaternius CC0 meshes in flat colours,
  held in the hand bone with the blade pointing away from the fist (`ArtLibrary.Hold`, `WideEnd`).
- Body plan: 1.85 m, every part a faceted solid bound 100% to one bone, so nothing stretches or clips at the joints;
  outfits differ only by palette colours and a few pieces (helm, hood, shield, cape, quiver, plume).
