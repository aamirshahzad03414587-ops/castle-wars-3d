# Castle Wars — development tracker

Updated 30 Nov 2026 for the mobile-only, one-civilization build with four troop types. This file is a status, not a pitch. If a row says something was not run, it was not run.

## Completed

- Product identity: Castle Wars. Bundle `co.dailytrend.castlewars`. Target is Android only. The WebGL and browser build was dropped at the owner's request.
- One human medieval civilization. There are no skeletons, orcs or other fantasy factions in the catalog, the client or the art.
- Four troop types, each with tiers T1–T6: swordsman, spearman with shield, archer and cavalry. The counter triangle is spear > cavalry > archer > spear, and the swordsman is all-round. Siege, naval, militia, crossbow and scout troops are gone, along with the Siege Workshop and the Harbor.
- `shared/CastleWars.Simulation` is the rule library. It targets netstandard2.1 and is compiled by both the server and the Unity client.
- The Unity 6 (6000.3.29f1) URP client compiles in batchmode. All buildings, troops, horses, weapons and terrain are real 3D models from CC0 kits (KayKit, Quaternius, Poly Haven). See `docs/ASSETS.md`. No building is a flat image.
- City: a bigger 3 m grid with cobbled streets (a high street from the south gate, a cross street, an inner ring street, and a lane to each hall's door). A curtain wall ring with a gate grows with the City Walls level. Larger building models.
- Region: a hex board with calmer meadow, grass, heath and forest tints, raised highland terraces, and a sea plane.
- Battles: both melee lines advance and meet. Each soldier plays repeated attack clips (sword, spear thrust, bow aim and shoot, mounted strike). Foes flinch or block, and losses fall during the round. The round order and the winner come from the shared battle resolver. The playback only draws them.
- OFFLINE mode: the APK runs the shared simulation on the phone (`OfflineRealm`) and saves locally. No server is needed. The HUD says "(this phone)". There is no multiplayer in offline mode.
- ASP.NET Core 8 server with PostgreSQL and Redis is kept for later online play. It is not hosted anywhere.
- M1 art upgrade (30 Nov): the four troop types are realistic, textured Humanoid knights and rangers (vinish.dev Knights, CC BY 4.0; Quaternius outfits, CC0) animated by the CC0 Universal Animation Library. Swordsmen, riders and the commander hold a real longsword; archers hold a thicker 1.45 m bow. Marching columns open into 4 files with 2 m spacing and jitter. Streets are narrower (1 cell, dirt lanes). Fourteen city halls now use timber-frame houses assembled from the CC0 Medieval Village MegaKit.
- M2 rules (shared library only so far): hero summons with 80/17/3 odds and a legendary guaranteed by the 30th pull, forge charters for a custom legendary through the balancer, a 15-node research tree (economy, military, defense) that feeds battle and production bonuses, hospital and wounded, 7 daily and 5 weekly quests, campaign Chapter I "Ashes of the Empire", a 50-entry report inbox, and garrisons for reinforcements. Not yet wired into OfflineRealm, the server or any UI.
- Signed release APK: IL2CPP, ARM64, landscape, touch camera (drag, pinch, tap). The keystore is kept outside the repo.

## Verified

Ran on this machine (Linux, 15 GB RAM, Unity in xvfb on a software GPU), 30 Nov 2026.

| Suite | Result |
| --- | --- |
| `shared/CastleWars.Simulation.Tests` | 66 passed, 0 failed (14 progression tests added) |
| `server/CastleWars.Server.Tests` (local PostgreSQL 17 + Redis) | 11 passed, 0 failed |
| Unity EditMode (`-runTests -testPlatform EditMode`) | 7 passed, 0 failed (includes the human-model and upright-village checks) |
| Unity batchmode compile | 0 errors |
| Android release build | APK written, signed (apksigner verify) |

The screenshots in `/workspace/castlewars3d/shots/` (2400x1080) are real in-engine Play Mode frames. They come from a scripted session (`ShotDirector`) that fast-forwards the simulation clock to reach a level-14 castle, then trains, marches and fights through the same code paths a player would use.

## Not verified

- The APK has not been installed on a physical phone. Touch controls, performance and thermals on real hardware are unmeasured.
- Online play: no public server is deployed. The recommended free host is Render (free Docker web service plus free Postgres), pending the owner's approval.
- iOS is not built.
- Docker Compose was not executed on this machine.

## Current

A player installs the APK and plays offline on the phone: rebuild the ruined city, upgrade 27 halls, train the four troop types, appoint a commander, march on the three bandit camps, and watch the battle.

## Issues

- Balance curves are temporary. `GET /api/catalog` says so.
- A connected WebSocket re-settles about every 20 seconds and writes a ledger row whenever the castle tax rounds to a non-zero amount. That is correct and noisy. Batch it before a public host.
- The WebSocket poke is in-process. A second API instance will not wake sockets connected to the first. The 20-second resettle still fixes the view.
- CORS allows any origin. The game client does not need CORS. An admin site will. Tighten it before that site exists.
- The development signing key is in `appsettings.Development.json` on purpose so a local restart does not log everyone out. The process refuses to boot outside Development and Test with that key. Do not deploy it.
- Email accounts are active on register. No mail is sent. There is no mailbox to verify against.
- `legacy_firebase_uid` is not a column yet. The import described in `docs/ARCHITECTURE.md` is a design, not a tool.

## Tech debt

- Guid primary keys are `ValueGeneratedNever` in the model. The initial migration snapshot was generated before that annotation. The next migration will record it. It does not change the PostgreSQL column type.
- Citizen paths are straight lines. A NavMesh bake needs the editor and a real terrain mesh.
- The castle, towers and walls are still stylised KayKit models next to realistic troops. The horse is low-poly Quaternius. The bow draw borrows the pistol aim clip. Enemy archers wear the same green ranger outfit as ours.
- Barracks level 1 costs 90 gold, 55 food, 60 wood, and 40 stone. Archery range level 1 costs 85 gold, 30 food, 55 wood, and 25 stone. That is a temporary change so a ruined purse can afford one drill hall. It cannot afford both.
- Food upkeep is still calculated from `CityState.Troops`. The city mapper builds that state without the troop rows, so companies do not eat. Battle rewards land in the bag before the next city snapshot. Charging upkeep is a later change, and it needs a test that a company actually reduces food.
- Market quotes are a pure function with no trade route.
- One commander per account. Appoint spends one ticket and calls `HeroForge.FromDescription`. `ModelCallWired` is still false.
- A march escrows the soldiers. Survivors return when the server clock passes `arrives_at` and something reads the city or the field. The client asks again two seconds after it thinks a timer is due. It does not finish the order itself.
- The same battle seed is deterministic, including the ±3% jitter. A different seed can change the numbers.

## Next milestone

Alliances and the weekend war as a real march between players, still resolved on the server. Do not draw a battle the server did not calculate. A second commander waits until that fight has a test. After alliances are actually playing: campaign chapters for Thrones of the Eternal War, daily and weekly quests, then the commercial slice (cosmetic skins only, still no stat sales), then a release candidate.

## Phase map

| Phase | Meaning | State |
| --- | --- | --- |
| P1 Foundation | Solution layout, rules library, auth, database, ledger | Done for the city aggregate. Other modules are boundaries |
| P2 First playable city | 3D city, build, upgrade, collect, persist | Playable offline in the APK; server tested |
| P3 Military | Train, commander, NPC battle | Four troops T1–T6, playable offline; server loop tested |
| P4 Persistent multiplayer | Many players on the map, sockets at scale | State cap and war window only |
| P5 Alliance warfare | Rallies, territory, weekend war marches | Not started |
| P6 Content | Campaign, quests, events, the rest of the roster's use | Catalog data only |
| P7 Commercial | Cosmetic shop, admin, anti-cheat beyond authority | Not started |
| P8 Release | Store builds, privacy, account deletion | Not started |
