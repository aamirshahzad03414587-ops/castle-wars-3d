# Castle Wars — architecture

Castle Wars is the 3D rebuild of the live 2D game. The campaign is called Thrones of the Eternal War. The studio is Daily Trend Co. The bundle id is `co.dailytrend.castlewars`.

The live game is the public repository [aamirshahzad03414587-ops/castle-wars](https://github.com/aamirshahzad03414587-ops/castle-wars): a Vite and PixiJS client, a Node API on Render, and Firebase project `castle-wars-dtc`. This document says what that game already decided, where the 3D spec replaces it, and how a player can move across later.

## What is trusted

The client is never trusted for resources, timers, battles, troops, purchases, or rewards. It sends an intent and an idempotency key. The server loads the city, locks the row, applies `CastleWars.Simulation`, and writes the result. Every change in stock is an append-only row in `ledger_entries`. PostgreSQL rejects updates and deletes on that table.

Offline progress is not a running simulation. On the next read, the server walks the real timestamps between `last_resource_at` and its own clock, splits production at each construction completion, and caps the result. Empty cities do no work.

## Layout

```
shared/CastleWars.Simulation   netstandard2.1 rules. No UnityEngine types.
client/                        Unity 6 URP project. Compiles the simulation as a local package.
server/CastleWars.Server       ASP.NET Core 8 modular monolith.
server/CastleWars.Server.Tests Integration tests against PostgreSQL and Redis.
```

The simulation is the only copy of costs, durations, tier gates, summon odds, the war window, and the hero budget. The Unity package manifest points at `shared/CastleWars.Simulation`. The server project-references the same csproj. A designer-facing JSON dump is not a second source of truth.

## Module boundaries

One database, one process. Modules do not call each other's tables except through the city aggregate, because a building is an economic transaction.

| Module | This build | Owns |
| --- | --- | --- |
| Auth | Active | Guest device id, email and password, JWT, rotating refresh tokens |
| Profiles | Active | Display name, pity, summons, cosmetic ids |
| Kingdom | Active | State assignment, 1,000-castle cap, Friday war-window read |
| City | Active | The city document the client renders |
| Economy | Active | Accrual, storage caps, protected stock, collect, ledger |
| Construction | Active | Place and upgrade, server finish timestamps, mason queue |
| Research | Named only | Eleven branches, no effects |
| Military | Active | Infantry and archer training queues, one commander, troop rows |
| Combat | Active | NPC battles, reports, ledger rewards. No player-versus-player |
| WorldMap | Active | Three NPC camps per city. No other players' castles are loaded |
| Alliance | Not built | |
| Chat | Not built | |
| Events | Not built | |
| Notifications | Not built | The socket pushes the caller's own city only |
| Purchases | Not built | Nothing is sold. Tickets are not a product |
| Admin | Not built | |

`GET /api/modules` returns this table. Planned modules have no routes.

## Data flow

1. The client signs in (`/api/auth/guest`, `/register`, `/login`) and stores the access token.
2. `GET /api/city` locks the city, settles timestamps, writes an accrual ledger row when stock changed, and returns the city.
3. `POST /api/city/buildings` and `POST /api/city/buildings/{id}/upgrade` require `Idempotency-Key`. A repeated key returns the original body and `X-Idempotent-Replay: true` without spending twice.
4. A failed order still saves accrual that was already due, and does not consume the key, so the player can retry.
5. `/ws/city` authenticates with `access_token`, sends the settled city, and sends again when a REST call pokes that account or twenty seconds pass. The socket does not simulate the city. It asks the database.

Auth tokens use the wall clock. Construction uses `IClock`, so tests can move game time without expiring JWTs.

## Persistence

PostgreSQL 16 through EF Core. The initial migration is `Infrastructure/Migrations`. Snake case names. Redis is optional: set `ConnectionStrings:Redis` and the fixed window is shared across processes. An empty Redis string uses an in-process window, which is correct for one API instance and wrong for two.

Rate limits: 20 auth requests and 120 API requests per minute per account, or per IP when the caller is anonymous. `/health` is not limited.

## Scaling path

The monolith is the right shape until a module has a different release cadence or a different load shape.

- More API instances: put the rate limit on Redis, keep PostgreSQL as the source of truth, and keep the row lock. Do not give each instance its own copy of a city.
- The WebSocket fanout is in-process. A second instance will not see another instance's poke. The twenty-second resettle still corrects the connected client. A later notifier can publish on Redis.
- Kingdoms are already a shard key. `kingdom_states` is the directory. A full kingdom can move to another database later without mixing castles, which is the same split the live game used between `states/{id}` and the realm directory.
- NPC battles are a synchronous call inside the monolith. Split them out only when a battle's CPU budget contends with city requests.
- Addressables are referenced for later art. There is no content catalog, because the city meshes are procedural.

## Rules carried from the live game

These match the published 2D code and are covered by tests.

- Summon odds 80 / 17 / 3. A legendary is forced on pull 30 and the pity counter resets. There is no public summon endpoint. Appointing the one commander calls `HeroForge.FromDescription` once and spends one ticket. `HeroForge.ModelCallWired` is false. The rule-based balancer stays inside the published budgets: rare 92–110, epic 132–154, legendary 186–210. No model is called.
- A state holds 1,000 castles. The next signup opens the next state. Names continue Ember March, River Crown, and the rest of that list.
- Cross-state marches are allowed only from Friday 18:00 UTC for 48 hours. Same-state marches are not gated by that window. The only march in this build is `POST /api/field/march`, and it only targets that city's NPC camps, so the war window does not apply to it. There is no march toward another player. `GET /api/kingdom/war` reports the window from the server clock.
- Reinforcement housing is `max(15, castleLevel × 20)`. Dispatch is not implemented.
- Cosmetic `castleSkinId` and `legionSkinId` are stored and never enter a power function.
- The first five tier multipliers are 1, 1.6, 2.35, 3.3, 4.5. Farm, lumber, quarry, gold mine, and the shrine's ticket, hero XP, and shard rates use the live curves. The shrine is now the Hero Hall.

## Where the 3D spec wins

- Every building has 30 levels. The live cap of 25 is retired. Levels 26–30 are visual stage 6.
- Troop tiers are six. They still unlock every five castle levels: tier 1 at 1, tier 2 at 5, tier 3 at 10, tier 4 at 15, tier 5 at 20, tier 6 at 25. Castle levels 26–30 do not add a seventh tier. The matching hall must be at least the tier number, so tier 6 needs the hall at 6. The live game stopped that gate at 5.
- Exactly four troop types: archer, swordsman, cavalry, spearman with shield. Each trains at tiers 1–6. There are no siege engines, ships, militia, crossbows or scouts, and no Siege Workshop or Harbor. Counters: spear beats cavalry, cavalry beats archers, archers beat spears; the swordsman is all-round (small edges, no big weakness).
- There is no blanket rule that a hall cannot rise above the keep. Each building has its own castle prerequisite. Cavalry Stables wait for the castle. A farm does not.
- Resources add iron, and the defined-but-not-produced stocks steel, horses, influence, rare crystals, and relics. Tickets, hero XP, and shards stay.
- The settlement starts in ruins: only the Royal Castle stands. The live game started every hall at level 1, so its starter purse was larger. Here the purse covers one basic hall, not two. The castle collects a small gold tax plus a trickle of wood and stone, so a bad first build (for example a gold mine) cannot deadlock the city. Both are new. A test covers the gold-mine-first case.
- Mason queues: 1, then 2 at castle 10, then 3 at castle 20. The live game had one mason.
- One of each building. Decorations that stack can wait.

Numbers produced by the curves are marked `temporary` on `GET /api/catalog`. They are real rules the server enforces. They are not finished balance.

## Civilization, research, formations

There is one civilization: a single human medieval kingdom (`Civilizations.Human`). Every city, soldier and townsperson is human: knights, archers, riders, townsfolk and human bandits in the enemy camps. There are no skeletons, orcs or fantasy creatures. The civilization applies no modifiers. Eleven research branches are named and do nothing. Six formations are named and do nothing.

`BattleResolver` reads class counters, terrain attack and defense, morale, and one attacker's commander. The same stacks, terrain, commander, and seed always produce the same report. The winner is `attacker` or `defender`. The client is given the rounds so it can play them back. It is not given a way to file a different winner.

Commanders are seven roles: striker, warden, marshal, breaker (wall-breaker, formerly siege), mender, tracker and castellan. These are commander specialties, not troop types. This build stores one per account, paid with one ticket through the rule-based forge. Skill trees and equipment are not implemented. `HeroForge.ModelCallWired` is false.

## Client

Unity 6, URP, the new Input System. `GameBootstrap` builds the scene in code from the server payload. Before sign-in the title screen shows a ruined level-1 keep on the valley. After sign-in it places only the buildings in the response. With no hosted server, PLAY uses `OfflineRealm`, which answers the same routes on the device with the shared rules and saves to the app's private storage.

The camera pans, zooms, rotates, and tilts, eases toward the target, shortens itself when a terrain ray hits, and focuses a building. Four distances come from `ZoomBands`. The farthest band does not load other players.

The Field button opens a region at a fixed offset from the city. NPC pins use the coordinates the server stored. A column of up to 12 animated soldiers of the marching troop types walks from home to the camp across the depart and arrive timestamps. The battle stage lines up both sides with their real troop types, plays strikes, hits and deaths in proportion to each round's damage, then the winner cheers and the rewards show. Those numbers are copied from the report. The stage does not call `BattleResolver`.

Buildings are assembled by `BuildingVisuals` from CC0 KayKit models, with six visual stages per hall (see `docs/ASSETS.md`). Troops and townspeople are rigged, animated KayKit humans driven by Playables (`CharacterRig`); cavalry ride an animated Quaternius horse. Citizens walk straight paths between doors. There is no NavMesh. The day and night cycle samples `DayNightMath`. Graphics presets set frame rate, shadows, LOD bias, and texture limits from `GraphicsPresets`.

Addressables are in the package manifest and have no groups.

## Moving a player off the 2D game

Do not run this against the live Firebase project. The rebuild has its own accounts.

When a migration is actually built, it should be a one-shot importer, not a second writer inside the client:

1. Export `privatePlayers/{uid}` and `privatePlayers/{uid}/heroes` from `castle-wars-dtc`. The security rules already deny client writes. The export uses an admin credential that never lands in this repository.
2. Create an account with `legacy_firebase_uid` set to that uid. That column is not in the schema yet. Add it in the migration that introduces the importer, unique where not null, and refuse a second import of the same uid.
3. Map halls: `keep` to Royal Castle, `walls` to City Walls, `barracks` to Barracks, `archeryRange` to Archery Range, `stables` to Cavalry Stables, `goldMine` to Gold Mine, `farm` to Farm, `lumberMill` to Lumber Mill, `quarry` to Stone Quarry, `shrine` to Hero Hall. Levels copy across. They are already inside 1–25, which fits inside 1–30. Iron starts at 0. Gold, food, wood, stone, tickets, hero XP, and shards copy. Pity, summons, cosmetic ids, and the display name copy.
4. Place the imported halls on the city grid without overlaps. The 2D game had no coordinates.
5. Keep the player in their old `stateId` when that state exists and is under the cap. Do not silently merge two Firebase states.
6. Heroes import into a table this build does not have. Until that table exists, store the export beside the account and do not pretend the hero is playable.
7. Troop rows exist now for infantry and archers raised in this game. A 2D import still must not invent troops the export did not list. Record the counts in the import report and write them only when that importer is built.
8. Tell the player the 2D city is frozen at the import timestamp. Do not keep dual writes.

The 2D API stays the authority for anyone who has not imported. This server does not read Firestore.
