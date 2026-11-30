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
| Title and heading font | `Assets/Art/Fonts/Cinzel.ttf` → `Resources/Fonts/Cinzel SDF.asset` | Google Fonts, Cinzel by Natanael Gama | SIL Open Font License 1.1 (`OFL-Cinzel.txt`) |
| Body font | `Assets/Art/Fonts/FiraSans-SemiBold.ttf` → `Resources/Fonts/Fira SDF.asset` | Google Fonts, Fira Sans by Carrois / Mozilla | SIL Open Font License 1.1 (`OFL-FiraSans.txt`) |
| TextMesh Pro essentials (LiberationSans fallback) | `Assets/TextMesh Pro` | Unity TextMesh Pro package | Unity Companion License / OFL for LiberationSans |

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
- **Troops**: exactly four types, each trained at tiers T1–T6.
  - Swordsman: Knight with sword and badge shield (bandit: Barbarian with axe and round shield).
  - Spearman: Knight with rectangle shield and spear (bandit: Barbarian with round shield and spear).
  - Archer: Rogue with bow (bandit: Barbarian with bow).
  - Cavalry: Knight (or Barbarian) seated on the animated horse. The rider keeps a saddle pose and swings through an upper-body animation mask.
  `WeaponHold` keeps the bow upright and the spear upright on the march, levelling it for a stab.
- **Lighting**: URP with a sun that casts soft shadows, a moon, a day/night cycle, SSAO, fog, ACES tonemapping and mild bloom in one global volume.

## Known art limits

- KayKit characters are stylised, big-headed "chibi" figures. They are real rigged and animated humans but they are not realistic.
- The horse is from a different artist (Quaternius) and is lower-poly than the riders.
- There is no audio yet.
