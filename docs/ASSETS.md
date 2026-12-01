# Art and asset sources

All art in `client/` is free to use. Nothing was bought, and nothing comes from a commercial pack.
There are no flat images used as buildings. Every building, character, horse, weapon, tree, rock and
tile is a 3D mesh rendered with lights and shadows.

| What | Where in the project | Source | License |
|---|---|---|---|
| Buildings (blue kingdom set, red bandit set, neutral walls, fences, bridge), hex tiles, trees, rocks, props, flags | `Assets/Resources/Art/Buildings`, `BuildingsRed`, `Neutral`, `Nature`, `Props`, `Tiles`, `Textures/hexagons_medieval.png` | KayKit **Medieval Hexagon Pack** by Kay Lousberg, https://kaylousberg.itch.io/kaykit-medieval-hexagon | CC0 1.0 (see `Art/LICENSE-KayKit-MedievalHexagon.txt`) |
| Knights, rogues (archers, townspeople) and barbarians (human bandits), with their animation sets and the sword, axe and shields they carry | `Assets/Resources/Art/Characters`, `Textures/*_texture.png` | KayKit **Adventurers** by Kay Lousberg, https://kaylousberg.itch.io/kaykit-adventurers | CC0 1.0 (see `Art/LICENSE-KayKit-Adventurers.txt`) |
| Animated horse (Walk, Gallop, Idle, Attack_Kick, Death, hit reacts) for cavalry | `Assets/Resources/Art/Animals/Horse.fbx` | Quaternius "Horse" (Animated Animal Pack), https://poly.pizza/m/qvTrSG9pZF | CC0 1.0 (see `Art/LICENSE-Quaternius.txt`) |
| Bow (archers) | `Assets/Resources/Art/Weapons/Bow.fbx` | Quaternius "Bow", https://poly.pizza/m/H6vbuPvWtg | CC0 1.0 |
| Spear (spearmen) | `Assets/Resources/Art/Weapons/Spear.fbx` | Quaternius "Spear", https://poly.pizza/m/fH1zmvjPNx | CC0 1.0 |
| Ground textures: grass/rock, dirt trail, cobblestone (diffuse + normal) | `Assets/Resources/Art/Terrain` | Poly Haven: `aerial_grass_rock`, `rocky_trail`, `cobblestone_floor_08`, https://polyhaven.com/textures | CC0 1.0 |
| Sky (HDR panorama) | `Assets/Art/Sky/kloofendal_48d_partly_cloudy_puresky_2k.hdr` | Poly Haven "Kloofendal 48d Partly Cloudy (Pure Sky)", https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky | CC0 1.0 |
| Realistic troops: Swordsman (Great Helm Knight), Spearman (Man-at-Arms, Great Helm shield grafted on), Cavalry rider (Plate Armour Knight), Commander (Knight Commander), bandits (Chain Mail Knight, Knight Errant, Black Knight), Townsman (Squire) | `Assets/Resources/Art/Humans/*.fbx` + `Humans/Textures` | **Knights** pack by vinish.dev, https://vinish.dev/free-3d-models/knights/ | **CC BY 4.0** — credit: "Knights" by vinish.dev (https://vinish.dev/free-3d-models/knights/), CC BY 4.0 (`Art/LICENSE-vinish-knights-CC-BY-4.0.txt`, `CREDITS-vinish-knights.txt`) |
| Longsword (swordsmen, commander, riders); anvil, hay cart, market stall, stone well, wall torch, weapon rack (imported, not placed yet) | `Assets/Resources/Art/Weapons/Longsword.fbx`, `Art/Props2` | **Medieval** pack by vinish.dev, https://vinish.dev/free-3d-models/ | **CC BY 4.0** — credit lines in `Art/CREDITS-vinish-medieval.txt` |
| Archer (Male Ranger outfit) and Peasant outfit, with the Superhero Male head and hair | `Assets/Resources/Art/Humans/Archer.fbx`, `Peasant.fbx` | Quaternius **Modular Character Outfits – Fantasy** (free Standard) and **Universal Base Characters** (Standard), https://quaternius.com | CC0 1.0 (`Art/LICENSE-Quaternius-ModularOutfits.txt`, `LICENSE-Quaternius-UniversalBaseCharacters.txt`) |
| Humanoid animations (idle, walk, jog, sword combos, block, hit, death, aim/shoot, sit, cheer) retargeted onto every human | `Assets/Resources/Art/Anim/UAL1.fbx`, `UAL2.fbx` | Quaternius **Universal Animation Library** 1 and 2 (Standard), https://quaternius.com | CC0 1.0 (`Art/LICENSE-Quaternius-UAL.txt`) |
| Stone castle: keep, great keep, round tower, square watch tower, curtain wall, gatehouse (Royal Castle, City Walls, the city rampart, Watchtower, Defensive Towers, tower annexes, world-map keep) | `Assets/Resources/Art/Castle/*.fbx` + `Castle/Textures` | Geometry modelled for this game in Blender by `tools/build_castle.py` (no third-party mesh). Stone photo textures: Poly Haven **castle_wall_slates** and **medieval_blocks_02** by Rob Tuytel, https://polyhaven.com/a/castle_wall_slates, https://polyhaven.com/a/medieval_blocks_02. Roof tiles and door wood: Quaternius **Medieval Village MegaKit** textures | CC0 1.0 (Poly Haven; `Art/LICENSE-Quaternius-MedievalVillage.txt`) |
| Estate halls: farmstead with crop fields, windmill (turning sails), sawmill with a mill race and water wheel, stone quarry with a swinging crane, iron mine and gold mine (turning hoist), barracks with a drill yard, smithy (Farm, Lumber Mill, Stone Quarry, Iron/Gold Mine, Barracks, Blacksmith) | `Assets/Resources/Art/Estate/*.fbx` + `Estate/Textures` | Geometry modelled for this game in Blender by `tools/build_estate.py` (no third-party mesh; moving parts are `Spin_*` child meshes turned by `Spinner.cs`). Photo textures: Poly Haven **castle_wall_slates**, **medieval_blocks_02**, **rocky_trail**, **aerial_grass_rock**. Roof tiles, wood and plaster: Quaternius **Medieval Village MegaKit** textures | CC0 1.0 (Poly Haven; `Art/LICENSE-Quaternius-MedievalVillage.txt`) |
| Region and state-map hex tiles (textured prisms), city ground mesh | built in code (`HexBoardMesh.cs`, `GroundMesh.cs`) | Poly Haven **aerial_grass_rock**, **rocky_trail**, **cobblestone_floor_08** textures | CC0 1.0 |
| Team colours: blue kingdom brigandine (`Humans/TeamTextures/brigB.png`) and crimson bandit ranger (`T_Ranger_Bandit.png`) | `Assets/Resources/Art/Humans/TeamTextures` | Hue-shifted copies of the vinish.dev Knights brigandine (CC BY 4.0, credited above) and the Quaternius Ranger texture (CC0), made by `tools/team_textures.py` | same as the originals |
| Timber-frame houses (Cottage, House, Townhouse, Hall, LongHouse, Manor) used for 14 city halls | `Assets/Resources/Art/Village/*.fbx` + `Village/Textures` | Built in Blender by `tools/build_village.py` from the Quaternius **Medieval Village MegaKit** (Standard), https://quaternius.com | CC0 1.0 (`Art/LICENSE-Quaternius-MedievalVillage.txt`) |
| Title and heading font | `Assets/Art/Fonts/Cinzel.ttf` → `Resources/Fonts/Cinzel SDF.asset` | Google Fonts, Cinzel by Natanael Gama | SIL Open Font License 1.1 (`OFL-Cinzel.txt`) |
| Body font | `Assets/Art/Fonts/FiraSans-SemiBold.ttf` → `Resources/Fonts/Fira SDF.asset` | Google Fonts, Fira Sans by Carrois / Mozilla | SIL Open Font License 1.1 (`OFL-FiraSans.txt`) |
| TextMesh Pro essentials (LiberationSans fallback) | `Assets/TextMesh Pro` | Unity TextMesh Pro package | Unity Companion License / OFL for LiberationSans |

| Sound (M14): UI click, build hammering, build-complete fanfare, coin collect, march drums, battle clash, demolish rumble, error buzz, city ambience loop (wind, birds, a far-off smith, a cart), calm medieval music loop (D dorian waltz: drone, harp, lute and recorder, 76 s) | `Assets/Resources/Audio/*.ogg` | **Self-made**: synthesised from oscillators, filtered noise and Karplus-Strong plucked strings by `tools/make_audio.py` (no samples, recordings or third-party audio; reproducible with `python3 tools/make_audio.py client/Assets/Resources/Audio`, needs numpy, scipy optional, ffmpeg with libvorbis) | **CC0 1.0** (dedicated by this project) |

The original downloads (GLB files from Poly Pizza, the KayKit archives, the Poly Haven files) are kept
outside the repository in `/workspace/castlewars3d/assets-src/`. Poly Pizza serves GLB only, so the horse,
bow and spear were converted to FBX with Blender 4.3 (the stray icosphere and duplicate actions were dropped
from the horse). An arrow model found next to the bow was CC-BY, not CC0, and is **not** used.

Removed on the owner's request: the KayKit Mage (fantasy caster). The game has one civilization, a human
medieval kingdom, so only human characters remain. Bandit camps use the human Barbarian model.

## How the art is used

- **Buildings**: `BuildingVisuals` assembles each hall from kit pieces. Each building has six visual stages
  (levels 1–5, 6–10, …, 26–30): the main model grows, then annexes, towers, walls, banners and props are added.
  A hall under construction shows a scaffold and a `BUILDING` badge.
- **Troops** (realistic since M1): exactly four types, each trained at tiers T1–T6. All are Unity Humanoid rigs driven by the CC0 Universal Animation Library through Playables.
  - Swordsman: Great Helm Knight with longsword and heater shield (bandit: Chain Mail Knight).
  - Spearman: Man-at-Arms with his pole weapon and a grafted shield (bandit: Knight Errant with a 2.5 m spear).
  - Archer: Quaternius Ranger with a thickened 1.45 m bow in the left hand.
  - Cavalry: Plate Armour Knight (bandit: Black Knight) with longsword on the animated horse; the rider swings through a humanoid upper-body mask.
  Materials are rebuilt at import as URP Lit from a Blender-written manifest (`Art/HumanMaterials.json`, `Art/VillageMaterials.json`), because FBX drops the glTF texture links.
  `WeaponHold` keeps the bow upright and the spear upright on the march, levelling it for a stab.
- **Lighting**: URP with a sun that casts soft shadows, a moon, a day/night cycle, SSAO, fog, ACES tonemapping and mild bloom in one global volume.

## Known art limits

- The castle, towers and walls are realistic stone since M2, but they are simple modelled shapes (boxes, cylinders, cones) with photo textures and dark-inset arrow slits, not sculpted or hand-painted. The other halls (barracks, market, mine, mill, blacksmith, archery range, farm) are still the stylised KayKit set.
- No free realistic castle mesh with a clear CC0/CC-BY licence was found without an account (Sketchfab needs a login; vinish.dev has no castle category), so the castle geometry is our own.
- The bow pose uses the UAL pistol aim/shoot clips (there is no free CC0 bow-draw clip), so the draw is approximate.
- The horse is from a different artist (Quaternius) and is lower-poly than the riders.
- There is no audio yet.

## Sound

All sound is generated by `tools/make_audio.py`: mono Ogg Vorbis at 22 kHz, about 0.46 MB in total in the
project. `Editor/AudioImport.cs` imports the clips as mono Vorbis (loops compressed in memory, one-shots
decompressed on load, no normalising, so the mix stays as made). `GameAudio` plays the music and the city
ambience as loops and the one-shots from a pool of six sources; the SOUND rows in the settings popup (GFX)
turn music and effects on or off and set their volume in 10 % steps, saved on the phone (PlayerPrefs).
