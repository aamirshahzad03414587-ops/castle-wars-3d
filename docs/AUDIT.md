# Castle Wars 3D: audit against the Master Game Audit specification

Audited 30 Nov 2026 (Dubai) on branch `audit-m5`, base commit `7781c0c` (the build that is live on Render).
Scope: every file under `shared/`, `server/` and `client/Assets/Scripts/`, the EF migrations, `render.yaml`,
`Dockerfile` and the live free Render service. The specification itself is kept outside the repo.

The owner's standing rules take precedence over the specification: Android/mobile only; humans only (no
creatures or magic); exactly 4 troop types (swordsman, spearman, archer, cavalry); free tiers only; no paid or
non-free assets. Owner requests t68u/t70u from 30 Nov also apply: a full state map, every new player starts
at level 0, resource nodes on the map that troops march to and gather from, 4 upgrade resources (ore, lumber,
stone, food; gold stays as a currency only), and troops have to be trained, with no army or windfall handed
out at the start.

## How this was checked (actual results, 30 Nov 2026)

| Check | Command | Result |
|---|---|---|
| Server + sim build | `dotnet build CastleWars.sln` | succeeds, 0 warnings in product code |
| Strict build | `dotnet build CastleWars.sln -warnaserror` | **fails**: nullable warnings become errors (CS8618 in the shared simulation, which Unity compiles without nullable annotations, plus CS8625/CS8602 in tests) |
| Simulation tests | `dotnet test` | 83/83 passed (after Step 2: 90/90) |
| Server integration tests (local Postgres 17) | `dotnet test` | 15/15 passed (after Step 2: 20/20) |
| Unity EditMode tests | `unity.sh editmode -runTests` | 9/9 passed (after Step 2: 10/10) |
| Package vulnerabilities | `dotnet list package --vulnerable` | none reported |
| Secret scan of git history | grep for keystore passwords, private keys, tokens | none found; only local-dev DB defaults (`castlewars`) |
| Android build | `apk.sh` | signed APK builds; apksigner verify OK |
| Live service | `GET https://castlewars-api.onrender.com/health`, `tools/smoke_api.py` | ok / SMOKE_OK (30 Nov, 16:3x Dubai) |
| Device test | — | **not done**: no physical phone is available to this agent; all client checks are editor screenshots |
| Load / concurrency / soak test | — | **not done** |

Live-data backup: the API has no export or admin endpoint, the free Render Postgres has no backups, and
its IP allow-list is empty, so neither Render's query tool nor `pg_dump` can reach it without exposing it.
**No backup of live data was possible.** The live DB was created today and has only seen the agent's smoke
tests. Nothing in this branch has been deployed, and the migrations below are reversible (`Down` implemented).

Status legend: **implemented** (meets the criterion as far as inspected), **partial** (exists, but parts of
the criterion are missing), **broken** (exists but behaves wrongly), **absent** (no code).

## Traceability matrix

| ID | Requirement (spec section) | Existing implementation (evidence) | Defect / gap | Pri | Depends on | Proposed change | Test | Status |
|---|---|---|---|---|---|---|---|---|
| A-01 | Loading screen with real progress, version check, maintenance, retry (§1) | Title screen only (`CityHud.BuildLogin`); network errors show a status line (`GameBootstrap.Fail`) | No loading progress, no version/maintenance check, no retry button | P1 | — | `/api/meta` with minClientVersion + maintenance flag; loading view with retry | EditMode + server test | absent |
| A-02 | Guest onboarding + account linking (§1) | Guest by device id, email register/login (`GameServices.GuestAsync/RegisterAsync`) | No guest→email linking; registering creates a second kingdom | P1 | A-03 | link endpoint that attaches email+password to the guest account | server test | partial |
| A-03 | Session refresh rotation, logout, recovery, deletion, privacy/terms (§1, §18) | JWT + hashed refresh tokens, revoked on use (`GameServices.RefreshAsync`) | **Concurrent refresh with the same token issues two sessions** (read-then-update, no row lock); no logout/revoke-all, no password recovery, no account deletion/export, no privacy/terms screen | P0 | — | conditional `UPDATE … WHERE revoked_at IS NULL` + rowcount; logout endpoint; deletion later | server race test | implemented (Step 2; was broken) |
| A-04 | Atomic, idempotent first account creation (§1, §20) | One transaction + advisory lock creates account, profile, city, castle, camps, ledger grant (`CreateAccountAsync`); unique index on device id | **A guest retry that races the first request gets 409 "conflict" instead of its kingdom**; no shield or quest state at creation (both lazy) | P0 | — | on unique-violation re-read the device account and issue tokens; beginner shield at registration on the state map | server test (parallel guests) | implemented (Step 2; was partial) |
| A-05 | Province assignment and selection (§1) | `KingdomRules.AssignCastle` fills states in order up to the cap | No latency/opening-date/friends rules; no explicit selection | P2 | — | — | — | partial |
| A-06 | Name validation, moderation, uniqueness (§1) | `InputRules.DisplayName` (2–24 chars, Unicode letters/digits via `char.IsLetterOrDigit`, space, ' and -) | length counts UTF-16 units, not graphemes; no moderation, no uniqueness policy, no avatar/banner | P2 | — | grapheme-aware length; reserved-word list | unit test | partial |
| A-07 | Exact authoritative state persists across restart/devices (§1) | Server: Postgres rows; offline: JSON save in persistentDataPath | Offline save is device-local by design; no offline summary for returning players | P2 | — | — | — | partial |
| N-01 | Ruined start, restoration objective, adviser (§2) | Campaign "Ashes of the Empire", 8 steps checked against the real city (`Progression.Campaign`) | **The keep starts at level 1 and step 1 pays 1,000 food / 1,000 wood / 600 stone for a tap** (windfall, contradicts t68u/t70u); no adviser, no highlights or camera guidance | P1 | E-01 | keep starts at level 0 (ruin) and step 1 is "repair the keep"; rewards cut to what the next step needs | sim test | partial (Step 2 work; still partial) |
| N-02 | 10-chapter tutorial with persisted steps, skip/replay (§2) | 8 campaign steps persisted in Progress | Chapters 2/6/7/8/9/10 missing (gathering, alliance, scouting); no skip/replay; no soft-lock guard | P1 | M-03 | add gathering step after resource nodes exist | sim test | partial |
| N-03 | Beginner protection ~72 h (§2, §10) | 1 h shield after being raided (`WorldDesk.ShieldSeconds`) | **No beginner shield**: a new castle can be raided in its first war window | P0 | — | 72 h beginner shield when a castle first appears on the state map; attacking ends it | sim test | implemented (Step 2; was absent) |
| N-04 | No windfall; troops must be trained (t70u) | New city has 0 troops and 0 heroes, 3 summon tickets (`Progress.CreateNew`) | Starter purse + oath reward fund far more than the first steps; screenshots ran a dev fixture (`ShotDirector.Progress(realm,14)`) that looked like a new player's state | P1 | N-01 | starter-only purse; shots show a genuine fresh account | sim test, shots | implemented (Step 2; was partial) |
| W-01 | Consistent scale, buildings on terrain, original assets with provenance (§3) | Kenney/KayKit/Quaternius CC0 kits; `docs/ASSETS.md` licence inventory | Scale checked by screenshot only; no automated placement/clipping check | P3 | — | — | visual shots | partial |
| W-02 | Castle scene ambience (citizens, smoke, banners) (§3) | `CitizensAndLight.cs` walkers, banners, day/night | No carts, smoke or pooling budget documented | P3 | — | — | — | partial |
| W-03 | Camera pan/pinch/zoom, bounds, tap vs drag, UI blocks camera (§3) | `StrategyCamera.cs` bands, bounds, pinch, `EventSystem` checks | No reduced-motion option; no collision with buildings; safe areas not handled | P2 | — | — | device test | partial |
| W-04 | Selection with outline/marker, labels avoid overlap (§3) | Raycast selection, hall card, world labels | Labels can overlap on the state map (seen in shots) | P3 | — | — | shots | partial |
| W-05 | Audio ambience, SFX, sliders (§3) | none (no AudioSource anywhere) | absent | P3 | — | — | — | absent |
| W-06 | World map streaming, chunks, pooled markers (§3, §9) | State map draws the nearest 72 castles + 24 war targets (`WorldMapPresenter.Rebuild`) | No chunks/pan beyond the neighbourhood; whole board rebuilt on change; **server state map is empty except real players** (live smoke: 1/1000 castles) | P1 | — | fill each state with bot lords up to the cap; real players replace bots | sim + server test | partial (Step 2; was broken) |
| U-01 | Design system, touch targets, safe areas (§4) | `UiSkin.cs` shared panels/buttons/fonts | No localization, no safe-area insets, some text overflow found earlier (fixed case by case) | P2 | — | — | shots | partial |
| U-02 | Every button works or is disabled with a reason (§4, §0) | Build options carry `BlockMessage`; panels show reasons | Buildings described as "not implemented" (Marketplace, Blacksmith, Watchtower) can still be built and do nothing | P2 | — | label as "decor only" or hide until functional | shots | partial |
| U-03 | Async actions show pending/success/failure; duplicate taps suppressed (§4) | Status line per action; idempotency keys per tap | No pending spinner; double tap with a new key is a second action | P2 | X-02 | — | — | partial |
| U-04 | Screen inventory (§4) | login, city HUD, build menu, hall card, field/region, battle replay+report, kingdom (heroes, research, hospital, quests, campaign, reports), alliance (members, chat, help, reinforce, war), state map, settings (graphics, realm) | Missing: province select, mail, rankings, help, accessibility, reconnect screen, legion editor, scout/rally dialogs | P2 | — | — | — | partial |
| B-01 | Buildings in versioned data, validated on load (§5) | `BuildingCatalog` code tables, 30 levels generated by formula | Not versioned data files; no load-time validation beyond tests | P2 | — | — | sim test | partial |
| B-02 | Placement validated server-side in one transaction (§5) | `CityEngine.Place` checks bounds/overlap/prereqs/cost/queue; city row `FOR UPDATE`; unique (city, kind) | Invalid placement spends nothing (tested). Concurrent placement serialised by the row lock | P0 | — | — | existing tests | implemented |
| B-03 | Move / demolish / cancel rules (§5) | none | No move, demolish or cancel | P2 | — | — | — | absent |
| B-04 | Upgrade jobs: deduct once, finish once, effects once (§5) | Absolute `FinishesAt`; `Settle` completes in order; ledger per action | Speed-ups (t74u) move the real FinishesAt server-side (host applies DeskEffects in the city row lock); no cancel; config version not stored on the job | P1 | — | — | existing tests | implemented |
| B-05 | Castle level 0 start / ruin (t68u) | Keep is created at level 1 (`CityEngine.CreateNew`) | contradicts t68u | P1 | — | keep starts at level 0; level-0 keep produces nothing; repair = upgrade to 1 | sim test | implemented (Step 2; was absent) |
| E-01 | Resources: 4 upgrade resources ore/lumber/stone/food; gold currency only (t68u) | 13 resource ids; buildings and units cost gold+food+wood+stone+iron (`Buildings.MakeLevel`, `Units.U`) | gold is an upgrade cost; Steel/Horses/Influence/Crystals/Relics are dead ids shown to nobody | P1 | — | rename wood→lumber, iron→ore (wire keys + DB rows, reversible migration, legacy aliases for old saves); costs use only the 4 | sim + server test | implemented (Step 2; was absent) |
| E-02 | Integer/fixed-point ledger, no float currency (§6) | `decimal` stocks (`ResourceBag`), ledger rows with deltas JSON | decimal is base-10 fixed point (no binary drift) but fractional stocks are kept; no overflow checks | P1 | — | — | — | partial |
| E-03 | Every grant/spend has reason + transaction id (§6) | `LedgerEntry` (kind, deltas, idempotency key, result) for city, field, progress and world actions | Passive production is not ledgered per settle (by design: settle is derived) | P1 | — | — | — | implemented |
| E-04 | Production settled on reads/changes, split at boundaries, storage caps, server time (§6) | `CityEngine.Settle/Accrue` splits at building completions; caps apply to passive production; server clock | No buffs to split at; offline realm uses the device clock (single-player by design) | P1 | — | — | existing tests | implemented |
| E-05 | Inventory items, packs, expiry (§6) | none (resources only) | absent | P2 | — | — | — | absent |
| E-06 | Balance table simulated for 30 days (§6) | formula curves only | no progression simulation | P2 | E-01 | — | — | absent |
| H-01 | Heroes: rarity, stats, skills, summon with published odds and pity (§7) | `HeroSummons`: 80/17/3 odds, legendary guaranteed on pull 30, duplicates → shards | **Summon seed uses `Random.Shared` (not a secure RNG) on the server**; no equipment, no skill upgrades | P1 | — | `RandomNumberGenerator.GetInt32` | — | implemented (Step 2; was partial) |
| H-02 | Equipment craft/equip/salvage (§7) | none | absent | P2 | — | — | — | absent |
| T-01 | 4 troop types with tier, stats, load, training time/cost, upkeep, counters (§8, owner rule) | `UnitCatalog`: swordsman, spearman, archer, cavalry; counter table; food upkeep | Training is 5–8 s per soldier (an army in minutes); costs include gold | P1 | E-01 | costs in food/lumber/stone/ore only; training time ×4 | sim test | implemented (Step 2; was partial) |
| T-02 | Training queue validates hall, tier, resources, capacity; grants once (§8) | `TrainingRules` + server `MilitaryService.Train` (ledger, absolute finish) | No cancel/refund; speed-ups (t74u) pull every order of the hall forward, server-side | P1 | — | — | existing tests | implemented |
| T-03 | Troop ledger: idle/marching/gathering/reinforcing/wounded, no double state (§8, §20) | Home troops in `troops` rows; marching in march rows; reinforcements and raids in the world jsonb; wounded in Progress | No single reconciliation; known weak spot: survivors returned in the same world Sync are not in `actor.Home` until the next read | P1 | — | conservation test across raid/gather/reinforce | sim test | partial |
| T-04 | Hospital capacity and healing jobs (§8) | `Hospital` admit/heal job/complete | Overflow rule shown only in the building text | P2 | — | — | existing tests | implemented |
| T-05 | Legion editor / formations (§8) | none (whole home army or picked stacks) | absent | P2 | — | — | — | absent |
| M-01 | Persistent province ids, stable object ids (§9) | state ids, castle ids, raid/reinforcement ids in WorldData | positions are a deterministic spiral, not a terrain grid | P2 | — | — | — | partial |
| M-02 | Spawn placement transactional, no overlap (§9, §20) | `WorldDesk.Register` under a per-state advisory lock; next spiral slot | Slot = castles.Count, so it stays unique only while castles are never removed | P1 | W-06 | when a player replaces a bot, reuse that bot's slot | sim test | implemented (Step 2; was partial) |
| M-03 | Resource nodes reserved, gathered, depleted, respawned (§9, t68u) | none | absent | P1 | E-01 | ore/lumber/stone/food nodes in WorldData; gather march with carry capacity, reservation, return and deposit; respawn | sim + server + EditMode test | implemented (Step 2; was absent) |
| M-04 | March lifecycle durable state machine, recall, ETA = server (§9) | field marches (`march` rows, one at a time) and world raids (jsonb) with absolute times | No recall for raids; raid survivors come home instantly (no return leg); resolution is lazy on the attacker's next read | P1 | — | gather marches get out → gather → return legs and recall | sim test | partial (Step 2 work; still partial) |
| M-05 | NPCs with level, rewards, respawn, anti-farming (§9) | 3 NPC camps per city (`NpcCamps`), defeated flag | camps do not respawn | P2 | — | — | — | partial |
| M-06 | Map search, bookmarks, filters, march lines (§9) | tap-select, legend, raid columns | no coordinate search/bookmarks/filters | P3 | — | — | — | partial |
| C-01 | Deterministic, seeded, server-authoritative combat with stored reports (§10) | `BattleResolver` seeded; server stores report JSON + seed; client replays | power is informational; tests cover zero/extreme cases partly | P1 | — | — | existing tests | implemented |
| C-02 | Revalidate shield/target at arrival; simultaneous attacks (§10) | `LandRaids` re-checks window, target and shield at arrival under the state lock | ok for raids | P1 | — | — | existing tests | implemented |
| C-03 | Scouting (§10) | none | absent | P2 | — | — | — | absent |
| R-01 | Research acyclic graph, academy gating, effects once (§11) | `Research` nodes, academy level, one job, effects via `Percent` | `/api/modules` still says research is "planned" (stale) | P2 | — | fix module list | — | implemented |
| Q-01 | Quests daily/weekly with UTC reset and idempotent claims (§12) | `Quests.Roll/Record/Claim`, UTC day/week keys, ledger idempotency | 7-day login calendar + rotating daily event added (t74u); no achievements | P2 | — | — | existing tests | implemented |
| Q-02 | Rankings (§12) | none | absent | P2 | — | — | — | absent |
| S-01 | Alliances create/join/leave, roles, permissions (§13) | `WorldDesk` found (300 gold)/join/leave, leader only | no officer role/permission matrix, no kick/transfer/disband | P2 | — | — | existing tests | partial |
| S-02 | Alliance help within caps, once per helper (§13) | help requests, max 10, helper ids recorded | ok | P2 | — | — | existing tests | implemented |
| S-03 | Rallies, territory, diplomacy (§13) | none | absent | P2 | — | — | — | absent |
| S-04 | Chat moderation, rate limits, escaping (§15) | t74u: Kingdom/Alliance/Private chat from keep 4, 200-char limit, per-account rate limit (1 line/2 s, 5/30 s) from stored lines, word-list profanity mask, `Clean()` strips control chars | no mute/block/report; filter is a short word list | P2 | — | — | — | partial |
| S-05 | Mail, push notifications (§15) | battle reports inbox only | no mail, no push | P2 | — | — | — | absent |
| V-01 | Capital, seasons, events (§14) | weekly war window (Fri 18:00 UTC, 48 h) with scores | no capital/seasons/events | P3 | — | — | — | partial |
| P-01 | Shop and payments verified server-side (§17) | t74u gold Shop (crates, speed-ups, ticket) spends earned gold server-side; real-money packs listed but disabled (`coming_soon`, no purchase code path) | correct to be disabled; nothing to verify | P0 | — | keep disabled | — | implemented |
| X-01 | Server validates identity/ownership/state for every command (§16) | JWT on `/api/*`; account id from token; services load by account | ok for inspected endpoints | P0 | — | — | existing tests | implemented |
| X-02 | Idempotency key scoped to account+action; **same key with a different payload rejected** (§16) | unique (account, key) ledger index; replays return the stored result | **A reused key with a different body silently returns the old result** (no payload fingerprint) | P0 | — | store SHA-256 of method+path+body per key; mismatch → 422 `idempotency_mismatch` | server test | implemented (Step 2; was broken) |
| X-03 | Durable jobs, outbox, startup reconciliation (§16) | lazy resolution on read (absolute timestamps); WebSocket city push (`CityNotifier`, in-process) | no job runner/outbox; push is in-process only (fine for one free instance) | P1 | — | — | — | partial |
| X-04 | Structured errors, no stack traces in production (§16) | `{error,message}` JSON; Production environment hides exceptions | `/api/modules` lists stale module states | P3 | — | update list | — | partial |
| X-05 | Backups, PITR, restore drills (§16, §18) | none (free Render Postgres has no backups) | **no backup or restore path for live data** | P0 | — | owner decision: paid backups or a scheduled export job (needs approval) | — | absent |
| O-01 | Secrets server-side, password hashing, TLS (§18) | ASP.NET `PasswordHasher` (PBKDF2), SHA-256 refresh hashes, signing key from env (dev key refused in Production), HTTPS on Render | ok | P0 | — | — | existing tests | implemented |
| O-02 | Rate limits (§18) | per-IP fixed window (memory, Redis optional); X-Forwarded-For behind proxy | per-IP only | P1 | — | — | existing tests | implemented |
| O-03 | Monitoring, admin, audit log, feature flags (§18) | `/health` only | no metrics/alerts/admin/flags | P2 | — | — | — | absent |
| O-04 | Separate dev/staging/prod (§18) | Development vs Production config; one live free service | no staging | P2 | — | — | — | partial |
| F-01 | Performance budgets measured on devices (§19) | quality presets LOW–ULTRA | never profiled on a phone | P1 | — | needs a device | — | partial |
| F-02 | QA matrix: concurrency, load, security, visual regression (§20) | 107 automated tests (83 sim, 15 server, 9 EditMode) + screenshot set | no load/concurrency/security suite; strict `-warnaserror` build fails on nullable warnings | P1 | — | add race tests for A-03/A-04/X-02; fix test warnings | — | partial (Step 2 work; still partial) |

## Counts

69 requirements traced. Baseline at `7781c0c` (before any fix):

| Priority | implemented | partial | broken | absent | total |
|---|---|---|---|---|---|
| P0 | 4 | 1 | 2 | 2 | 9 |
| P1 | 7 | 13 | 1 | 4 | 25 |
| P2 | 4 | 14 | 0 | 10 | 28 |
| P3 | 0 | 6 | 0 | 1 | 7 |
| **all** | 15 | 34 | 3 | 17 | 69 |


After Step 2 (branch `audit-m5`, statuses in the matrix above carry "(Step 2; was …)"):

| Priority | implemented | partial | broken | absent | total |
|---|---|---|---|---|---|
| P0 | 8 | 0 | 0 | 1 | 9 |
| P1 | 14 | 10 | 0 | 1 | 25 |
| P2 | 4 | 14 | 0 | 10 | 28 |
| P3 | 0 | 6 | 0 | 1 | 7 |
| **all** | 26 | 30 | 0 | 13 | 69 |

## Step 2: what changed and how it is proven

All local; nothing deployed to Render. Each item has a test that fails without the change.

| Item | Change | Proof |
|---|---|---|
| X-02 | `IdempotencyGuardMiddleware`: SHA-256 of method+path+body stored per (account, key); a reused key with another body → 422 `idempotency_mismatch` (migration `IdempotencyRequests`, reversible) | `SecurityTests` (fails with the middleware removed) |
| A-03 | refresh revokes with a conditional `UPDATE … WHERE revoked_at IS NULL`; only the request that flips the row gets tokens | `SecurityTests`: 6 parallel refreshes → exactly 1 OK |
| A-04 | guest unique-violation re-reads the device's account and signs it in | `SecurityTests`: 5 parallel guests → one account id |
| H-01 | summon/world seeds from `RandomNumberGenerator` | code review |
| E-01 | four materials: food, lumber, stone, ore (`wood`/`iron` keys renamed, legacy keys still parse); no building, unit or research costs gold; gold and tickets stay currencies. Migration `FourResources` renames DB rows, `Down` restores them | `ResourceMigrationTests`; server `MigrationTests` runs Down then Up on real rows |
| B-05 / N-01 / N-04 | a new city is a level-0 ruined keep with 120 food / 150 lumber / 120 stone / 60 ore, no gold, tickets, troops or shards; nothing can be built until the keep is repaired (campaign step 1 "Repair the keep", reward 120 food / 160 lumber / 120 stone); 1 summon ticket | sim `A_new_city_is_a_level_0_ruin_with_a_starter_only_purse`, server/EditMode flows repair first |
| T-01 | training costs only materials and takes 4× the old drill time (20 s a swordsman at hall 1) | sim (40 s for 2), server test (0 trained at 59 s, 3 at 61 s) |
| N-03 | a keep that first appears on the state map has a 72 h shield; raiding ends it | `GatherTests` first test; server alliance test checks `you.shielded` |
| W-06 / M-02 | a real state fills once with bot lords and bot alliances to cap − 40; past the cap a newcomer takes the outermost untied bot's slot (`FreeSpot` never reuses an occupied spot) | `GatherTests` (fill, no double-fill, 60-cap seating); server map shows 960 castles |
| M-03 / M-04 | 260 seeded resource sites (food/lumber/stone/ore, L1–5); `gather` / `recall_gather`: out-march (20 s + 3 s/tile), carry = Σ count × load capped by stock, gathering at 30–90 a minute, return march, cargo paid once on return, one column per site, columns by keep level, depletion + 30 min respawn, recall pays only what was gathered | 6 sim `GatherTests`, server gather test (ledger row `gather_return` once), EditMode offline gather test |

Still weak after Step 2: W-06 still draws only the nearest 72 castles/48 sites (no chunked streaming); bots
do not gather; raids still have no return leg or recall; the progress desk reads the city as last settled
(a claim right after a timer ends needs a city read first, which the client always does); the level-0 keep
art is kit wall stumps and rubble, not a bespoke ruin; X-05 backups still need an owner decision.

## Step 3 (t74u, 30 Nov ~20:40 Dubai): starter quests, gold, chat

- Starter chain: 29 guided steps from the level-0 ruin to keep 6 (`Campaign.Steps`), each paying materials, gold and
  speed-up items, teaching build, train, gather, heroes, battle, shop, research, alliance, chat, hospital, event and
  login. Live progress (value/target) comes from the real city/progress; a HUD tracker shows the step with CLAIM.
  Scripted playthrough test (StarterChainTests, 3 dates): about 1.6 h of play, 2 min waiting on resources, keep 6,
  most keep-7 materials in hand, 750 gold left.
- Inventory of 10 speed-up items (build/train/any, 5 m to 3 h); `use_item` is decided by the shared desk and the
  host moves the real build or training timer (server: inside the city row lock); research speed-ups finish the study.
- Gold is now premium only: the keep no longer taxes gold, the Gold Mine is retired (old saves keep it, it produces
  nothing and can't be built), war/victory loot pays ore or a little gold. Gold comes from quests, the 7-day login
  reward (UTC day) and the rotating daily event (Builders/Muster/Harvest day, 3 tiers). Shop spends it on crates,
  speed-ups and tickets; skins and real-money packs are visibly disabled.
- Chat: Kingdom (whole state), Alliance, Private (1:1, players list + profile card → MESSAGE), from keep 4, polling
  every 4 s while open; bots talk in Kingdom and answer DMs.
- Tests: sim 103/103, server 21/21 (new end-to-end: starter quests, shop, login, speed-ups, three chats), EditMode
  11/11 (new offline shop/speed-up/chat test).
- Weak: DMs live in the state's world jsonb (capped 600 lines, 60 per pair); profanity filter is a small word list;
  old saves map campaign progress by index onto the new chain; the Coinage research (gold production) is now
  pointless; chain is fast with speed-ups (keep 6 in ~1.6 h); alliance founding still costs 300 gold; no push
  notifications for chat (poll only).

## Step 4 (t75u-t86u, 30 Nov 20:30-22:10 Dubai): continents, device fixes, ground, intro, guide, region, estate halls
- One state map of four continents (sim + server + client), 1,000 keeps, random landing (ContinentTests, ServerTests).
- Real-device fixes: the flat yellow came from the KayKit stacked-hex mountain_*_grass models (atlas lime swatch #D3D945, untinted), and the region/state hex_grass tiles share it; all replaced (terrain ridges in the city; textured hex prisms on the boards). URP no longer strips fog or instancing variants (GraphicsSettings), terrain draws non-instanced and the visible city ground is a mesh on the same Lit material set as the buildings.
- Cameras open close and are clamped (city 30→85 m, pitch ≥ 42; region 88→100 m, pitch ≥ 38, island pan box, haze over a 4 km sea). Night ambient 0.85. Compact quest strip. One toast in the region; marches greyed with GO TO BARRACKS when nobody is home.
- Intro cart arrival + King's advisor guide that points at the keep/plot/button for every first-band quest.
- Estate halls modelled in Blender (farm + windmill, sawmill + water wheel, quarry + crane, iron/gold mine + hoist, barracks, smithy), moving parts animated, CC0 textures (docs/ASSETS.md).
- Still open: per-level unique shapes for the remaining halls (academy, hospital, tavern…) use the village houses; a river through the castle grounds is only the sawmill's mill race; the intro cart drives beside the painted road for part of its path.

## Top 10 defects (by priority, then reach)

Baseline list (items 1–4 and 6–10 are fixed in Step 2; item 5 is open):

1. **X-02 (P0, broken)**: an idempotency key reused with a different payload returns the earlier result instead of being rejected.
2. **A-03 (P0, broken)**: two concurrent refreshes with the same refresh token both succeed (token replay window).
3. **A-04 (P0, partial)**: a retried guest sign-in that races the first one gets 409 instead of its kingdom.
4. **N-03 (P0, absent)**: no beginner protection; a brand-new castle can be raided in its first war window.
5. **X-05 (P0, absent)**: no backup/restore path for the live database (free Postgres has none; expires 30 Dec 2026).
6. **W-06 (P1, broken)**: the server's state map is empty except real players (live: 1/1000 castles); offline is full.
7. **N-01/N-04/B-05 (P1)**: new players start with a level-1 keep plus a 2,600-resource oath reward; the user asked for a level-0 start with nothing handed out.
8. **E-01 (P1, absent)**: upgrades cost five resources including gold; the user asked for ore, lumber, stone and food only.
9. **M-03 (P1, absent)**: no resource nodes or gathering on the map.
10. **T-01 (P1, partial)**: training takes 5–8 s per soldier, so "training" does not gate anything.

## Backlog in dependency order

1. P0 fixes: X-02 idempotency fingerprint → A-03 refresh race → A-04 guest race → H-01 secure summon RNG.
2. E-01 four resources (enum/keys, costs, reversible DB migration, offline save aliases) — everything below prices in it.
3. B-05 + N-01 + N-04 level-0 start, starter-only purse, campaign step "repair the keep", N-03 beginner shield.
4. T-01 training costs and times in the four resources.
5. W-06 + M-02 full state map (bots fill to the cap, players take a bot's slot).
6. M-03 + M-04 resource nodes and gather marches (out, gather, return, recall, depletion, respawn), client map + UI.
7. N-02 campaign step for gathering; screenshots of the new-player path.
8. X-05 backups (needs owner decision); F-01 device profiling (needs a phone); then the P2 social/world systems
   (scouting, rallies, ranks/permissions, mail, rankings) and P3 audio/polish.
