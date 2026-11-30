# Castle Wars — development tracker

Updated for the first military loop. This file is a status, not a pitch. If a row says a thing was not run, it was not run.

## Completed

- Product identity is Castle Wars, campaign Thrones of the Eternal War, bundle `co.dailytrend.castlewars`.
- `shared/CastleWars.Simulation` is the rule library. It targets netstandard2.1 and does not reference Unity. The server and the Unity package compile the same source.
- 27 buildings, 30 levels each, with costs, durations, production, prerequisites, footprints, and six visual stages. Seven core halls are flagged for a bespoke mesh.
- City engine: ruined start, placement, upgrade, one-of-each, queue slots, offline accrual split at completion timestamps, storage caps, warehouse protection math, food upkeep when troop stacks are supplied.
- Live-game rules kept and tested: summon 80/17/3 and pity 30, state cap 1,000, Friday 18:00 UTC war window for 48 hours, reinforcement cap, cosmetic ids that do not change power, legendary budget 186–210, the rule-based forge. No model is called.
- Troop catalog: six tiers unlocked at castle levels 1, 5, 10, 15, 20, 25. Four naval types. Terrain and counter tables are read by the battle resolver.
- Training, one commander, three NPC camps, server marches, and a deterministic battle report. Infantry and archers only. Rewards are ledger rows.
- ASP.NET Core 8 API: guest and email auth, JWT, refresh rotation, profiles, kingdom assignment, city, construction, collect, field, ledger, rate limit, WebSocket city push, module list.
- EF Core migrations `Initial` and `Military` for PostgreSQL. A trigger rejects updates and deletes of ledger rows.
- `docker-compose.yml` for Postgres 16 and Redis 7.
- Unity 6 project under `client/` with the simulation package, Input System, URP, and Addressables referenced. Bootstrap scene, strategy camera, procedural terrain, placement grid, procedural buildings from `MeshRecipes`, HUD, citizen pool, day/night cycle, graphics presets, and an API client that renders only the server payload.
- Unity field screen: train militia, train archers, appoint one commander, march the first infantry or archer stack at home, watch a four-capsule squad move by the server depart and arrive times, and play the report round by round. The playback states that it does not decide the winner. The field panel stays hidden until Field is pressed.
- Editor script `EnsureUrp` creates a URP asset on first open because a hand-written pipeline asset is fragile.

## Verified

Ran on this machine with .NET SDK 8.0.428, PostgreSQL 16, and Redis.

| Suite | Result |
| --- | --- |
| `shared/CastleWars.Simulation.Tests` | 50 passed, 0 failed |
| `server/CastleWars.Server.Tests` | 11 passed, 0 failed |

The simulation suite includes the earlier city rules plus training order times, march travel, counter damage, commander damage, identical reports from the same seed, and the mesh recipe counts. The server suite includes the earlier city, auth, kingdom, WebSocket, and rate-limit checks, plus one military test: place a barracks, train 3 militia, reject a cavalry order, appoint one commander, march them at Broken Toll, advance the clock past arrival, read a report with rounds and a winner, see the camp defeated, and read a `battle_reward` ledger row of 50 gold.

`dotnet test CastleWars.sln` on this machine reported both of those totals with 0 failed. .NET SDK 8.0.428, PostgreSQL 16, Redis.

## Not verified

- The Unity project was not opened in an editor. No EditMode tests were run. No Play Mode session was run. No Windows player and no Android player were built. The field screen, the squad march, and the battle playback are source only.
- Unity 6 headless was not run. `unity-editor` is not installed. Docker is not installed, so a game-ci image was not started. No `UNITY_LICENSE`, ULF, or serial was available. A Personal seat cannot be activated from this machine. Installing an unlicensed editor would not have produced a trustworthy play or build.
- The picture in `docs/previews/city-boxes.png` is a preview render of `MeshRecipes`, the same box list `BuildingVisuals` instantiates. It was drawn by `tools/MeshPreview`, a throwaway software rasterizer, then captioned. It is not a Unity frame, not a screenshot of Play Mode, and not gameplay. The caption on the image says so.
- `client/Assets/Scripts/Tests/CatalogEditModeTests.cs` duplicates two simulation assertions for the Unity test runner. Those assertions passed in the .NET suite. The Unity copies were not executed.
- Addressables groups were not built. There is no content catalog.
- Docker Compose was not executed here. Tests used the machine's PostgreSQL on port 5432 and Redis on port 6379. The compose file is unproven on this machine.
- iOS was not built. Aamir has no Mac, and a Windows Unity install cannot sign an iOS app.

## Current

On the server, a lord can raise a ruined city, place one drill hall, train infantry or archers on a queue the server times, appoint one commander for one ticket, march that company at one of three NPC camps, and receive a battle report plus loot the server wrote into the ledger. The Unity client is written to show each of those steps, including a representative squad and a report playback, and has not been compiled.

The loop that was executed here is the server test, not a person clicking through Unity. Three camps are seeded: Broken Toll, Ash Camp, and River Watch. Only infantry and archers can be trained or marched. Cavalry, siege, and ships stay in the catalog.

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
- The HUD uses Unity's built-in font and flat colors.
- Procedural meshes are stand-ins. See `docs/ASSETS.md`. The preview PNG uses those recipes and is not a substitute for an editor shot.
- Barracks level 1 costs 90 gold, 55 food, 60 wood, and 40 stone. Archery range level 1 costs 85 gold, 30 food, 55 wood, and 25 stone. That is a temporary change so a ruined purse can afford one drill hall. It cannot afford both.
- Food upkeep is still calculated from `CityState.Troops`. The city mapper builds that state without the troop rows, so companies do not eat. Battle rewards land in the bag before the next city snapshot. Charging upkeep is a later change, and it needs a test that a company actually reduces food.
- Market quotes are a pure function with no trade route.
- One commander per account. Appoint spends one ticket and calls `HeroForge.FromDescription`. `ModelCallWired` is still false.
- A march escrows the soldiers. Survivors return when the server clock passes `arrives_at` and something reads the city or the field. The client asks again two seconds after it thinks a timer is due. It does not finish the order itself.
- The same battle seed is deterministic, including the ±3% jitter. A different seed can change the numbers.

## Next milestone

Alliances and the weekend war as a real march between players, still resolved on the server. Do not draw a battle the server did not calculate. Cavalry, siege, ships, and a second commander wait until that fight has a test. After alliances are actually playing: campaign chapters for Thrones of the Eternal War, daily and weekly quests, then the commercial slice (cosmetic skins only, still no stat sales), then a release candidate.

## Phase map

| Phase | Meaning | State |
| --- | --- | --- |
| P1 Foundation | Solution layout, rules library, auth, database, ledger | Done for the city aggregate. Other modules are boundaries |
| P2 First playable city | 3D city, build, upgrade, collect, persist | Server done and tested. Unity written, not run |
| P3 Military | Train, commander, NPC battle | Server loop tested. Unity screens written, not run |
| P4 Persistent multiplayer | Many players on the map, sockets at scale | State cap and war window only |
| P5 Alliance warfare | Rallies, territory, weekend war marches | Not started |
| P6 Content | Campaign, quests, events, the rest of the roster's use | Catalog data only |
| P7 Commercial | Cosmetic shop, admin, anti-cheat beyond authority | Not started |
| P8 Release | Store builds, privacy, account deletion | Not started |
