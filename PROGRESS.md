# Castle Wars 3D — progress log (times Asia/Dubai)

## Tooling
- Unity 6000.3.29f1 at /home/box/Unity/Hub/Editor/6000.3.29f1/Editor/Unity (Personal license)
- Wrapper: ./unity.sh <log> [args]  (logs in logs/<log>.log); ./shots.sh <outdir> (CW_SHOTS_QUICK=1 for lineup only); ./apk.sh [out.apk]
- .NET 8: export PATH=/home/box/.dotnet:$PATH. Local Postgres 17 cluster in /workspace/castlewars3d/pgdata (start with /usr/lib/postgresql/17/bin/pg_ctl -D pgdata -o "-p 5432 -k /tmp -c listen_addresses=127.0.0.1" start), redis-server --daemonize yes
- Keystore: keys/castlewars-release.keystore, secrets in keys/keystore.env (mode 600, never print)
- Known: Unity sometimes hangs after a successful APK build ("Killing ADB server"); APK is already written, kill the process.

## Done (commits)
- 45e2625 CC0 art + URP setup; 61030ee OfflineRealm + 3D field; 816505e one human civ + 4 troop types + horse/bow/spear;
  7f25307 weapon attach fix, MSAA fix, title backdrop, keep trickle; 5f8a368 app icon, icon lighting fix
- Tests at 5f8a368: EditMode 6/6, Simulation 52/52, Server 11/11 (local PG+Redis)
- APK 01:51: apk/CastleWars.apk 41.2 MB, signed (CN=Aamir Shahzad), arm64, offline mode
- Shots 01:48–01:49 in shots/ (13 frames 2400x1080 + app_icon.png)

## 05:51 resume — owner asks
1 verify mobile-only / one civ / 4 troops; 2 polish visuals (bigger buildings, roads, city walls; region less saturated + variety; clear battle attacks);
3 playable offline APK (recommend hosting later); 4 signed APK -> apk/castle-wars-3d.apk; 5 reshoot + iterate
- 06:0x commit: 3m cells, streets, CityRampart, region tints/terraces, battle Exchange(); compiled OK

- 30 Nov 06:06 Dubai: sea plane replaces striped water tiles, rocks cleared off south road, DEV_TRACKER rewritten. Tests: sim 52/52, server 11/11, EditMode 6/6. Signed APK rebuilt -> apk/castle-wars-3d.apk (41,163,875 bytes, sha256 7c3cb050...). Shots reshot in shots/.

## 30 Nov 06:12 Dubai — "keep going" (full spec), milestones
M1 art upgrade (realistic humans: vinish.dev knights CC BY 4.0 + Quaternius UBC/outfits/UAL CC0; bow visibility; march spread; narrower cobbles)
M2 gameplay depth in shared sim (summons 80/17/3 pity 30 + forge, research tree, hospital/wounded, daily/weekly quests + campaign intro, reports inbox, reinforcements) offline + server
M3 alliances + world map states (1,000 cap) + weekly war window, server-side
M4 hosting prep only: Dockerfile + render.yaml + in-game server switch (NO cloud resources)
- 06:15 downloaded free packs to assets-src/quat (itch "no thanks" free path, $0) and assets-src/vinish/knights
- 02:46 UTC (06:46 Dubai): box was replaced (reboot); /workspace kept but apt packages (blender, redis, postgres binaries path) lost and ~20 min of edits rolled back. Reinstalling via apt. COMMIT OFTEN.
- 30 Nov ~07:10 Dubai: 1db1701 shared Progression engine + 14 tests (sim 66/66). Village houses were lying on their side in game (Blender FBX root rotation overwritten by Spawn) -> fixed: export Y-up baked + bakeAxisConversion; VillageProbe renders logs/village_*.png. ASSETS.md updated (vinish CC BY 4.0 credits, Quaternius UAL/UBC/Outfits/Village CC0). Full shots running (logs/full.out).
- 30 Nov ~07:25 Dubai — **M1 ART UPGRADE done**. Tests: sim 66/66, server 11/11 (PG 17 server package reinstalled; pgdata empty dirs recreated after box replacement), EditMode 7/7. Signed APK apk/castle-wars-3d.apk 55048515 bytes (sha256 cc2cf646bd68900d…, CN=Aamir Shahzad, apksigner verify OK). Shots in shots/ (14 frames 2400x1080, previews shots-preview/new/).
- Next: M2 wiring — Progress persisted in OfflineRealm save + server jsonb column; routes; client panels (Heroes, Research, Hospital, Quests/Campaign, Reports).
- 30 Nov ~07:50 Dubai — M2 wiring committed: shared ProgressionDesk; GET/POST /api/progress on server (account_progress jsonb, migration 20261130032837_Progression) and in OfflineRealm. Sim 71/71, server 12/12. Next: client screens.
- 30 Nov ~08:10 Dubai — Kingdom screens + offline/server commander from hero; tests sim 71, server 12, EditMode 8 green. Next: enemy colour, realistic castle search, shots.
- 30 Nov ~08:30 Dubai — **M2 done**. Stone castle pieces (tools/build_castle.py, Poly Haven CC0 castle_wall_slates + medieval_blocks_02, MegaKit roof tiles/doors) replace KayKit keep/towers/walls/rampart; enemy team colours (crimson cloth/ranger/shields, rust mail, black rider; kingdom blue brigandine/plumes); summoned heroes get role abilities (no stacked epithets). Tests: sim 72/72, server 12/12, EditMode 8/8. Signed APK apk/castle-wars-3d.apk 59,357,939 bytes (sha256 6225dfbf57d173e3…, CN=Aamir Shahzad, apksigner verify OK). Shots in shots/ (20 frames incl. 10–15 kingdom screens).
- Next: M3 alliances + world map states + weekly war window (server-side).
- 30 Nov ~08:55 Dubai — M3 step 1: shared WorldDesk + 8 tests (sim 80/80).
- 30 Nov ~08:44 Dubai — M3 step 2: server GET/POST /api/world (state_worlds jsonb, migration StateWorlds, advisory locks per state, idempotent). Alliance create/join/chat/help (help finishes real build timers), reinforce + send-home, war raids open only in the Fri 18:00 UTC 48h window, partner state or 1,000-bot border state. Sim 80/80, server 13/13. Next: offline /api/world + in-game screens.
- 30 Nov ~08:48 Dubai — M3 step 3: offline /api/world in OfflineRealm (state-1 with ~960 seeded bot lords + 1,000-bot border state-2 in the save, same WorldDesk). EditMode 9/9 (new: join, chat, help, reinforce/recall, war closed Monday / raid Friday 19:00 UTC, war report).
- 30 Nov ~08:53 Dubai — M3 step 4: in-game AlliancePanel (ALLIANCE found/join/members, CHAT, HELP, REINFORCE, WAR scoreboard/targets/log) + 3D state map (WorldMapPresenter: nearest 72 castles as stone Castle_Keep/GreatKeep + towers by keep level, flags by relation, border river with the paired state's war targets, tap to select, REINFORCE/ATTACK card). HUD buttons ALLIANCE and STATE. Compiles; EditMode 9/9.
- 30 Nov ~09:16 Dubai — **M3 done**. Tests: sim 80/80, server 13/13, EditMode 9/9. Signed APK apk/castle-wars-3d.apk 59,481,787 bytes (sha256 13a7419b98afd381…, CN=Aamir Shahzad, apksigner verify OK). Shots in shots/ (27 frames; new 16–21, 23–24 alliance/chat/help/reinforce/war/3D state map; 06b line-up now faces the camera). Barracks, Training Grounds and the Gold Mine annex now use the stone castle kit. Weak: raids instant (no march), bot keeps don't regrow, chat poll-only, no nearby ally in the offline map shot (22 skipped), bot chat says 'swordsmans'.
- 30 Nov ~09:22 Dubai — M4 step 1: Dockerfile (sdk 8 → aspnet 8, non-root, PORT), .dockerignore, render.yaml (free web docker + free Postgres 16 + optional free Key Value, frankfurt, schema-valid), Render URL connection strings converted (ConnectionStrings helper + 2 tests), Redis errors fall back to the in-process limiter, X-Forwarded-For behind the proxy. Image castlewars-api:m4 (228 MB) built and ran locally against local Postgres + Redis: /health ok, migrations applied, tools/smoke_api.py passed. Server tests 15/15.
- 30 Nov ~10:17 Dubai — **M4 done (local only, nothing hosted, nothing pushed)**. Raids march 3 min (WorldDesk.RaidMarchSeconds) and resolve on the next world read after arrival; columns turn back if the window closed or the keep is shielded. Raided bot keeps regrow 1% of their garrison per 15 min. Bot chat plurals fixed ("14 archers", "swordsmen"). WAR tab lists columns on the march with countdowns and auto-refreshes on arrival; the state map draws each column walking between the keeps. Title screen REALM switch: THIS PHONE / ONLINE (server address, TEST → /health, guest/sign-in/register, remembered); SWITCH REALM in the in-game settings; 75 s request timeout for a waking free server. Login title was invisible (TMP Ellipsis on a 150 pt line) — fixed. Docker image castlewars-api:m4 rebuilt and smoke-tested against local Postgres (also with Redis unreachable → in-process limiter). docs/HOSTING.md has the approval checklist. Tests: sim 83/83, server 15/15, EditMode 9/9. Signed APK 59,510,203 bytes (sha256 cbce1cf217bda94d…, apksigner OK). Shots: 32 frames, new 00b realm panel, 23 march list, 24 column on the map, 25/26 after the fight. Weak: no return march (survivors are home at resolution), column walks across the river (no bridge), fight resolves only when the attacker reads the world, chat still poll-only.
- 30 Nov ~16:53 Dubai — **Online (free tier only)**. Source pushed to github.com/aamirshahzad03414587-ops/castle-wars-3d (public; history scanned: no keystore, keystore passwords, private keys or tokens; only local-dev DB defaults). Render workspace tea-dbt5hvbbc2fs73d674p0: free Postgres 16 castlewars-db dpg-dc6mpc7lk1mc73f9kggg-a (frankfurt, created 16:31 Dubai, **expires 30 Dec 2026 16:31 Dubai**), Blueprint exs-dc6mpsflk1mc73f9lufg (adopted the DB, autoSync off) created free Docker web service castlewars-api srv-dc6mpudg1s2s73d3g1s0 (frankfurt) → https://castlewars-api.onrender.com; first deploy live in ~1 min, /health database ok, tools/smoke_api.py SMOKE_OK against the live URL. No Key Value. APK default ONLINE address is now the live URL (old 127.0.0.1 saves migrate); shot 00b shows a real TEST against it. Tests: sim 83/83, server 15/15, EditMode 9/9. Signed APK 59,508,335 bytes (sha256 e9ee2a351a90ff1e…, apksigner OK).
- 30 Nov ~18:49 Dubai — **Audit + Step 2 (local only, no Render redeploy)**. docs/AUDIT.md: 69 requirements traced (baseline 15 implemented / 34 partial / 3 broken / 17 absent; P0 9, P1 25, P2 28, P3 7), top-10 defects, backlog; after Step 2: 26 / 30 / 0 / 13. P0 fixes: idempotency payload fingerprint (422 on mismatch), refresh-token race, guest sign-in race, CSPRNG summon seeds. t68u/t70u slice: four materials food/lumber/stone/ore (gold/tickets currency only; reversible FourResources migration, legacy save keys still load); new lord = level-0 ruined keep, starter-only purse (120/150/120/60, no gold/tickets/troops), campaign step 1 = repair the keep; training costs materials only and takes 4× (20 s a swordsman); real states fill with bots to cap−40 and newcomers take a bot's slot when full; 72 h beginner shield; 260 resource sites + gather march (out, gather, home, recall, carry by load, depletion + 30 min respawn, ledgered once on the server); map sites/GATHER card/columns in the client. Live backup impossible via the API (no export endpoint, free PG has no backups, IP allow-list empty). Tests: sim 90/90, server 20/20, EditMode 10/10. Signed APK apk/castle-wars-3d.apk 59,560,619 bytes (sha256 dc54284c2faddc6d…, CN=Aamir Shahzad, apksigner v2 OK). Shots: 38 frames in shots/, new 00c/00d new player, 05a training queue, 21b sites, 21c gather march, 21d gathering. Weak: map shows nearest 72 keeps/48 sites only, bots don't gather, raids have no return leg, ruin art is kit stumps, no device test.

## 2026-11-30 19:13 Dubai (UTC+4) — Live deploy of fde7cf8
- master fast-forwarded 7781c0c..fde7cf8 and pushed (secret scan clean).
- Render manual deploy dep-dc6p26eq1p3s73dhcm20 (commit fde7cf8) live at 19:07 Dubai; previous dep-dc6mpv5g1s2s73d3g2rg (fe730d8) is the rollback target.
- Verified live: /health database ok; smoke_api.py SMOKE_OK; tools/live_gather.py LIVE_GATHER_OK (guest keep 0, food 120/lumber 150/stone 120/ore 60/gold 0, 0 troops, 961/1000 castles, idempotency 422 mismatch, keep repair → oath → barracks → 3 swordsmen → ore gather 54 home, site 1200→1146).

## 2026-11-30 ~20:30 Dubai (UTC+4) — t74u slice done: starter quests, speed-ups, gold shop, 3 chats (branch quests-m6, local only, no Render redeploy)
- Starter chain: 29 steps from the level-0 ruin to keep 6, paying materials + gold + speed-up items; HUD quest tracker (step k/29, live value/target bar, reward, CLAIM / DETAILS). Scripted playthrough test: ~1.6 h, 2 min waiting, keep 6, 750 gold left.
- Inventory of 10 speed-ups (build/train/any, 5 m–3 h); use_item moves the real build/training timer (server inside the city row lock, offline realm the same desk effects); research speed-ups finish studies.
- Gold is premium only (no keep tax, Gold Mine retired but kept for old saves). Earned from quests, 7-day login calendar (UTC day = 04:00 Dubai), rotating daily event (Builders/Muster/Harvest day, 3 tiers). SHOP screen: SHOP (crates, speed-ups, ticket, skins "coming soon"), ITEMS (use on build/train/study), DAILY, GOLD (real-money packs visibly disabled; server returns coming_soon; no purchase path).
- CHAT screen from keep 4: KINGDOM (state), ALLIANCE, PRIVATE (conversation list + thread), PLAYERS (list + profile card → MESSAGE); 200 chars, 1 line/2 s and 5/30 s per account, word-list profanity mask, poll every 4 s while open; bot lords talk in Kingdom and answer DMs.
- Tests: sim 103/103, server 21/21, EditMode 11/11. Signed APK apk/castle-wars-3d.apk 59,678,823 bytes (sha256 02c282adaf88d8e4…, CN=Aamir Shahzad, apksigner v2 OK, built ~20:21 Dubai). Shots: 52 frames in shots/ (new 30–43: tracker claim, items, speed-up used, daily before/after, shop, shop bought, gold packs, tracker after farm, chat locked, kingdom, alliance, private list, private thread, players/profile).
- Test/capture hook OfflineRealm.Lift(keep, gold, materials) (mirrors the server tests' Lift helper; never used by the game).
- Weak: DMs stored in the state world jsonb (cap 600 / 60 per pair); small profanity list; old saves map campaign progress by index; Coinage research now pointless; chain fast with speed-ups; HUD status toast hidden behind open panels; HUD resource numbers clip at 4+ digits with cap ("1,216/2,84"); chat is poll-only.

## 2026-11-30 20:36 Dubai (UTC+4) — t75u step 1: upgrade rules (branch continents-m7 off quests-m6, local only)
- No hall may rise above the Royal Castle (rule `above_castle`); the castle needs named halls per level (`castle_needs`): 2 Farm 1 + Lumber Mill 1; 3 Farm 2, Quarry 1, Barracks 1; 4 Iron Mine 1, Academy 1, Warehouse 1; 5 Mill 3, Hospital 1, Barracks 2; 6 Farm 4, Warehouse 3, Barracks 3; 7+ Warehouse/Walls/Farm/Mill/Quarry at L-2, Barracks/Mine at L-3, +Academy/Hospital L-4 from 10, Watchtower/Blacksmith L-6 from 15, Towers/Training Grounds L-8 from 20 (`UpgradeRules.CastleNeeds`).
- Costs: levels 1-6 unchanged (starter chain still tuned); past 6 every level costs +16 % compounding (castle +22 %), build time +8 % compounding. Storage caps grow 20 % per castle level past 6 so every level stays affordable (test proves every level of every hall fits the storage a lord can have when it unlocks).
- Production by level and time: resource halls' hourly output grows every level (tested 1-30) and accrues by the hour; the building card shows "Makes N/h → next N/h". Server and offline city payloads carry needs / perHour / nextPerHour.
- Starter quest "Full granaries" is now Farm level 2 (a keep-2 farm can't reach 3). Playthrough: keep 6 in ~1.1 h, 0 min waiting.
- HUD resource chips auto-size and caps use short form (2.8K, 41K) — the "1,216/2,84" clipping is fixed.
- Tests: sim 109/109 (new UpgradeRulesTests ×6), server 21/21 (rank rules over the API), EditMode 11/11.

## 2026-11-30 20:40 Dubai (UTC+4) — t75u step 2: the castle grows every level
- Shared rule `CastleExterior.Form(level)` (sim test: every level looks bigger than the one before): L1-2 a small house behind a low fence with a wheelbarrow; L3-4 a townhouse, timber palisade, wooden watchtowers; L5-7 a manor with cottages and banners; L8-10 the stone keep in its palisade with stone towers; L11-15 stone curtain wall and 2→4 round towers; L19+ gatehouse; L26+ the great keep. All existing CC0 models (Quaternius village houses, KayKit towers/fences, the Blender-built castle kit).
- Title screen shows a level-13 keep. New capture frames 02b/02c (castle at levels 1,2,4,6,9,13,19,27 side by side).
- Tests: sim 110/110, EditMode 11/11.

## 2026-11-30 20:56 Dubai (UTC+4) — t75u step 3: one state map = four continents (commits e643d5f, d308fca)
- Shared sim: `Continents` (Frostmark snow NW-quadrant, Sunscorch desert, Mirelands marsh, Verdant Wilds jungle), map 400×400 tiles (was 210), water straits with bridges between the quadrants. Keeps are laid out per continent (slot % 4), so a full state of 1,000 keeps holds ~250 per continent; 520 resource sites spread over all four. Newcomers land on a random continent (hash of the account id) by taking a bot's seat there. Raids fight on the target continent's terrain (snow=mountains, desert=hills, marsh=swamp, jungle=forest).
- Old worlds (layout 0) are relaid out once on read: positions only, no player data touched; sites regenerated only if no gather column is out. jsonb rows, no DB migration.
- Views: CastleView/NodeView.continent, WorldView.mapSize + continents (keeps, lords, yours).
- Client: board tiles coloured per continent (snow/sand plain ground, marsh/jungle tinted grass), marsh pools with lilies, bridge tiles in the straits, procedural low-poly props built in code (snow pines, cacti, palms, reeds; cached meshes, shadows off), snowfall over Frostmark and rain over the Mirelands (≤700 mesh particles), and a minimap of the whole state with your dot and the drawn area. Draw limits unchanged: 72 nearest keeps + 48 sites.
- Tests: sim 114 (4 new ContinentTests: 1,000 keeps 240–260 per continent on land, random landing 80 newcomers on all 4, relayout keeps everyone, view summary + draw limits), server 21 (world view asserts mapSize 400, 4 continents, your continent), EditMode 12 (props are real meshes, minimap shows 4 continents).
- Shots: scratch/cont/21b_continent_{snow,desert,marsh,jungle}.png (CW_SHOTS_ONLY=continents). Landscape frames (the game stays landscape, t85u).

## 2026-11-30 20:56 → 21:15 Dubai (UTC+4) — t78u / t80u / t85u owner decisions
- t78u asked for PORTRAIT 9:16; **t85u (21:15) revoked it: the game stays LANDSCAPE.** The portrait work was reverted before it was committed (kept only as `git stash` "portrait t78u (reverted per t85u)" and /workspace/castlewars3d/patches/portrait-t78u-reverted.patch). Useful fixes are kept in landscape: HUD caps autosize/short form, compact quest strip.
- Story/tutorial addendum saved at /workspace/castlewars3d/spec/ADDENDUM_LAST_BANNER.md for later; the owner's level-0 keep and 4-resource starter purse override its starter numbers.
- t80u: KEEP the current art style. No restyle, no AI image-to-3D. Only swap obvious clashing cartoon KayKit leftovers for the existing realistic/stone assets.

## 2026-11-30 21:24 Dubai (UTC+4) — t83u real-device fixes (commit df0c9f3)
- **Cause of the flat yellow tops:** the KayKit stacked-hex mountain_*_grass models around the valley sample UV (0.043, 0.418) of hexagons_medieval.png = the lime swatch #D3D945, untinted; they only show when zoomed out, which phones did at start. Removed; the valley is closed by terrain ridges.
- Device safety: URP was stripping fog variants (fog is enabled only at runtime; m_FogStripping auto) and instancing variants while the terrain drew instanced. Now m_FogStripping=1 (custom, keep), m_InstancingStripping=2 (keep all), terrain drawInstanced=false.
- City camera opens at 30 m / pitch 50 on the keep, clamped to 85 m and pitch ≥ 42, focus clamped every frame to the valley box: no void at any zoom or pan (shots 50/51/51b).
- Night: moon 1.05, ambient 0.85 (was ~0.3). Quest card → compact foldable strip (680×118, + to expand, remembered).
- Caps clipping ("/2,8") came from the older v0.8 APK; current HUD shows 120/2.8K with autosize.

## 2026-11-30 21:35 Dubai (UTC+4) — t84u ground + intro + King's guide (commits 33f9ef2, 7934829)
- Ground: the city valley is now a textured mesh (Poly Haven CC0 aerial_grass_rock / rocky_trail / cobblestone_floor_08) on device-safe copies of the KayKit Lit material, with marching-squares dirt paths and cobbled streets that follow the halls; the Unity terrain renderer only keeps the heights. Rocky crowns only on high ridges.
- Intro (~16 s, skippable, once per device): a hay cart with a mounted escort and four survivors rolls up the road to the ruined keep, letterbox + subtitles (narrator, then Maerith, the King's advisor), camera behind → alongside → crane to the keep. Presentation only, no state change.
- King's guide: Maerith's card says what to do for the current starter quest; a gold arrow bobs over the thing to tap (the keep, the best free plot for the next hall) and a halo pulses on the button (UPGRADE, the hall in the build list, SHOP, FIELD, CLAIM). HIDE turns it off. Shots 54–58.

## 2026-11-30 21:50 Dubai (UTC+4) — t86u region screen polish (commit 9db13be)
- Hex boards (region and state map) are textured prisms (grass/trail/rock/sand tops, bevel, earth sides, batched per material) instead of KayKit hex_grass: same lime-top cause as the city. Rim crags replace the KayKit grass mountains.
- Region camera opens framed on the island (88 m, left of the panel), max 100 m, pitch ≥ 38, pan clamped to the island; the sea is 4 km wide with fog 120–320 m, so it melts into haze instead of ending at an edge; clouds sit far over the sea.
- Messages: one toast over the board (replaces, never stacks); the log keeps 3 lines and never repeats a line. With nobody at home the marches are greyed out with a hint and GO TO BARRACKS (back to the city on the barracks, or a hint to build one).
- Panel tightened: 2×2 large troop buttons with unit portraits, commander row, march section, log below everything. Shots 60–63.

## 2026-11-30 22:05 Dubai (UTC+4) — t84u building models (commit 365a50e)
- tools/build_estate.py (Blender 4.3, run tools/estate_refresh.sh) models the estate halls in the castle kit's stone/timber style: farmstead with wheat and greens fields, fences, haystack and scarecrow; stone windmill with lattice sails; sawmill with a stone-lined mill race, water and an undershot wheel, log piles and saw bench; quarry with a cut rock face, ledges, block stacks, cart and a timber crane; iron mine and gold mine (rocky hill, timbered adit, rails, ore cart, spoil heap, hoist wheel; gold veins on the gold mine); barracks (stone hall, flag tower, drill yard with dummies and a spear rack); smithy (plaster house, big chimney, open forge with coals, anvil, quench tub).
- Textures are Poly Haven CC0 photos and the MegaKit CC0 roof/wood/plaster; the FBX importer rebuilds every material as URP Lit from Assets/Art/EstateMaterials.json (same path as the castle and village kits, already proven on device). Moving parts are Spin_* children turned by Spinner.cs (sails, water wheel, hoist; the crane boom swings).
- Farm, Lumber Mill, Stone Quarry, Iron Mine, Gold Mine, Barracks and Blacksmith use them; the windmill joins the farm from stage 2. The remaining cartoon KayKit halls (archery range, market, church annex, trade centre) now use the stone village houses. Keep stages house → castle were done in t75u step 2.
- Shots 70/71 (CW_SHOTS_ONLY=estate). Credits in docs/ASSETS.md.
- APK rebuilt 22:04 Dubai: apk/castle-wars-3d.apk, 73.5 MB, apksigner v2 verified (CN=Aamir Shahzad). Not published, not pushed, Render not redeployed.
- Tests: sim 114/114, server 21/21, EditMode 12/12.

## 2026-11-30 23:30 Dubai (UTC+4) — t87u Rise of Castles slice, part 1 (branch feel-m8: 0fa7d6f, 095646c, 43fe8aa, 337b7b4)
- Feel: timber scaffolding with a hoist and a gold "BUILDING m:ss" bar over every hall under work; on completion a golden light beam, a burst of gold flecks and "POWER +X" (or LEVEL n) beside it; COLLECT pops resource icons out of the producing halls and flies them to their purse chips (chip pulses, "+N" floats up); a keep level-up opens a light-burst splash with the halls it unlocks; claiming a quest opens a REWARDS splash with the granted resources/items. All triggered by real routes (CityFx.cs). Building cards/icons now use the estate/village/castle models. Shots 80–86 (CW_SHOTS_ONLY=feel).
- Golden hour: the sun stays at a late-afternoon angle (≤38°), warmer sun and ambient, softer shadows (0.72), warm haze fog 95–340 m that swallows the land edges, greener grass, warmer grade (WB 9 / tint −5, saturation 14).
- Living city (CityLife.cs): carriers haul logs, stone, ore, gold and grain sacks from each producing hall to the keep (or warehouse) and walk back empty; two farmers work every farm; a Blender sheep (Estate_Sheep) grazes in threes by the farms; forge smoke at the smithy, chimney smoke at the keep/tavern/barracks/hospital/academy (mesh puffs, device-safe); a hand cart is drawn up the south road outside the walls. Shots 90–94 (CW_SHOTS_ONLY=life).
- Tutorial: the advisor card is now a visual-novel strip at the bottom with a head-and-shoulders bust of the speaker (Maerith Senn, quartermaster / the Lord, who speaks first when key steps open), name plate, NEXT and HIDE, sliding up on each new line; the gold arrow is replaced by a big Blender golden gauntlet (Estate_Gauntlet) tapping the target over a pulsing gold ring; chapter title cards (Last Banner names, quest bands → chapters: bands 0–1 = I "A Roof Before a Crown", 2 = II "The Broken Road", ...) play once per chapter. Level-0 keep and 4-resource start unchanged. Shots 95–97 (CW_SHOTS_ONLY=guide).

## 2026-11-30 23:52 Dubai (UTC+4) — t87u part 1 screens + part 2 (a)(b)(c)(e) (feel-m8: 1952102, 6c992c3, f322a84, a700f20, fd600c1, 29cad6c)
- Build menu: bottom half of the screen, tabs Resources / Military / Other, scrolling hall cards, an info pane with a turning 3D preview, cost lines with ticks/crosses, build time and BUILD. Shots 102–104 (CW_SHOTS_ONLY=menus).
- Chapter widget (part 2 e): bottom left, "CHAPTER I · n/9", bar and a Blender chest; tap → task list with ticks, CLAIM / GO on the current step; the chest opens when the chapter is claimed (it grants only the real step rewards). Shots 100–101.
- Loading screen: splash art = a clean 1920×1080 render of the game's own living city (Resources/Splash/Splash.jpg, made by the life shots), title, real progress (art warm-up, sign-in, first city), tips, RETRY / BACK when the trip fails. Shots 105–106.
- Castle upgrade screen (part 2 a): turning keep, unlocks for the next level, every UpgradeRules.CastleNeeds row ticked or crossed with GO (flies the camera to the hall, or to the nearest free plot with the build menu on that hall), cost with ticks, build time, UPGRADE only when the shared rules allow. Shots 107–108.
- Training screen (part 2 b): the real animated soldier on a spotlit stone pedestal (an off-screen stage rendered live), troop tabs per drill hall, stats, quantity slider with − / + / MAX, cost with ticks, drill time from TrainingRules, TRAIN sends /api/field/train; TRAIN on drill hall cards. Shots 110–113 (CW_SHOTS_ONLY=life).
- Speed-ups (part 2 c): sim adds a 1-minute speed-up (shop 2 gold) and the desk action finish_now (2 gold per started minute; build/train/research) — additive, no migration; picker with live countdown, 1m/5m/1h rows (USE or BUY & USE) and FINISH NOW; SPEED UP on busy hall cards and in the training screen. Shots 109a–109b.
- Tests: sim 115/115, server 21/21, EditMode 12/12. APK /workspace/castlewars3d/apk/castle-wars-3d.apk built 23:49 Dubai from 29cad6c, apksigner v2 verified (CN=Aamir Shahzad). Not pushed, not released, Render not redeployed.
- Skipped: the chapter-II title card shot (the shot fixture stalls at s_speed).

## 2026-12-01 00:25 Dubai (UTC+4) — t87u part 2 (d) state map + (f) battle (feel-m8: aa5666f, 244127b, e4e5464)
- (d) State map: pulsing shield domes on protected keeps, nameplates with level badges, the field's bandit camps (humans only) with an ATTACK card through the real Field.March, dashed march lines plus a walking column.
- (f) Battle: archers loose arcing arrows that stick for 2.5 s and make their target flinch, charge dust at runners' feet, a dust burst where each soldier falls. Primitives only; the outcome still comes from the server/offline battle report.
- Shots: shots_map/120–122 (map), 130–133 (battle charge, arrows, falls, result).
- Tests: sim 115/115, server 21/21, EditMode 12/12. APK /workspace/castlewars3d/apk/castle-wars-3d.apk (74.8 MB) built 00:24 Dubai from e4e5464, apksigner v2 verified (CN=Aamir Shahzad). Not pushed, not released, Render not redeployed.
- Still open: unique models for academy, hospital, tavern and the remaining generic buildings; a river through the castle grounds; 4 continents on a bigger state map; chapter-II card shot (fixture stalls at s_speed).

## Backlog t75u (noted 30 Nov 19:20 Dubai, after the t74u quests/gold/chat slice)
- 4 continents with their own terrain: desert, jungle, snowy winter, rainy/watery marsh. Clarified (t76u): one state = one world/server = all 4 continents together on ONE map; 900-1,000 players TOTAL per state (e.g. state 001), not per continent. Much larger map; new players land on a random continent of their state.
- Castle exterior changes shape per level: small house at level 1 growing into a big castle.
- Every inner building gets a unique shape and working animations where sensible (farms, mills, mines, a river through the grounds). Resource buildings produce by level and time.
- Upgrade costs rise steeply with level; no building above the castle level; the castle needs specific buildings at set levels before it can upgrade.
- Intro story cinematic for new lords: a small cart arrives with a few people, then the King/advisor guide helps set up the first buildings.

## 1 Dec 01:05–01:52 Dubai — t89u weapons, t91u/t92u layout, t94u one low-poly style (branch world-m9)
- aa6a789 weapons: blade/spear head found from the mesh shape (`ArtLibrary.WideEnd`, weapon FBX readable) so it points away
  from the fist; the training-screen sword no longer runs through the back. Troop close-up shot section `troops` (160_*).
- d6c0675 layout: wall ring always closed (no ruined gaps), equal segments, tower on every corner, mid towers from stage 2,
  one gatehouse; halls square to the grid facing their street (`BuildingVisuals.YawFor/DoorCell`); straight cobbled side streets.
- ecd732d low-poly style: docs/ART.md; flat palette + 6 cm bevels + fewer facets in build_castle/build_estate; tools/lowpoly_kit.py
  (68 Low_* models replacing KayKit nature/props/neutral/buildings and the Quaternius village houses); flat ground colours.
- 93cb9b8 `ArtLibrary.Alias`: old kit paths spawn their low-poly remake at the old size; Paint skips atlas tints on remakes.
- df77901 one low-poly character set on one skeleton (tools/build_lowpoly_humans.py): 10 outfits; all spearmen hold the spear.
- next commit: villagers walk orthogonal street routes (`StreetRoutes`); top-down/angled city shots 157/158.
- Texture audit (troops run): the only textured material left in the city is the animated river ripple.
- Tests: EditMode 12/12, Simulation 115/115, Server 21/21.
- APK 01:50 Dubai: apk/castle-wars-3d.apk 63,928,321 bytes, sha256 d767c8aa1dc81747…, v2-signed CN=Aamir Shahzad.
- Shots: shots_troops3 (all troop types idle/walk/attack, front+side), shots_low3 (150–158 city), shots_map_low (21b/c/d),
  shots_life_low (111–113 training), shots_beforeafter (side-by-sides).
- Open: map label plates still overlap on the state board; carriers in CityLife still walk door to door in straight lines;
  old KayKit/Quaternius/Poly Haven files still ship in Resources (unused in low-poly mode, ~APK size); the horse is the
  Quaternius CC0 low-poly horse (fits the style, not remade); cargo bits carried by workers are small primitives in flat colours.

## 1 Dec 03:45 Dubai (UTC+4) — M10 polish + M10b water/population + M10c world grid (branch polish-m10)
- M10 (c5e502e, 1f899a7, ba84dac, a561bec, 8d1dc6e): carriers walk street routes; smoother low-poly people; state-map labels
  declutter by priority/LOD; remade low-poly horse; 14 unique hall annexes; unused KayKit/Quaternius/Poly Haven files retired
  from Resources (183 MB -> 58 MB, copies in assets-src/retired-m10).
- M10b (a6eabf5, 07cb8aa, fa58c70, 91940d7): water is the 5th material; houses, wells, water tower; citizens and troops eat and
  drink per hour; thirst/hunger penalty; desertion only when both stores are empty past 2 h; reversible migration (300 water
  grant, starved_since); HUD water chip, population/mood on the lord panel and keep card, mood bubbles; springs/oases on the map.
- M10c world (0c7eaff, ec9eef9, 33230d2): shared WorldGrid 1200x1200 tiles of 20 m, 32-tile chunks, spec footprints (keep 2x2,
  resource 1x1, ..., capital 10x10), capital island, chunk-indexed occupancy; footprint-checked teleport (1 h cooldown);
  GET /world?x=&y= streams 3x3 chunks round a tile with logical footprints; layout v3 scales old worlds x3 with exact rollback.
- M10c interior (5492d0d, ad55cfb): 128-tile frame of 4 m tiles, land 32 -> 128 by unlocks (+16 per ring, keep 5/10/...),
  footprint classes road/decoration/small 1x1, standard 2x2, large 3x3, main castle 6x6; rotation 0/90/180/270; river terrain
  rule; server-authoritative placement (offline realm runs the same shared rules); reversible DB migration 20261130230329_InteriorGrid
  (Down parks road tiles in m10c_tile_backup and restores legacy 24-grid coordinates); rotate and land-unlock endpoints.
- M10c client (c0f08a0, 4a44d20, d89961c, 8a78273, 88fa499, 0f6a3fb, 3515b9c, 7390d00, c8df4d8): every building model is shrunk so
  its ground-plane bounds sit inside its tiles (scaffolding included); placement mode = ghost + green/red footprint with corner
  arrows + red X / green check / turn buttons; EXPAND LAND on the keep card; valley, walls and decor follow the land size;
  state map streams 3x3 chunks round a focus tile, pooled markers fitted to world footprints (keeps 2x2, sites 1x1, capital
  10x10), X:Y tile search with GO/HOME, TELEPORT card on free tiles; road tile and planter models.
  Fix: offline write-back no longer drops recalled troops (only deserters leave).
- Tests: Simulation 136/136, Server 25/25 (real Postgres; migration both ways, overlap, bounds, rotation, race), EditMode 15/15
  (EveryBuildingModelFitsItsFootprint: 30 buildings x 8 levels x idle/busy x 4 rotations; StateMapMarkersFitTheirWorldFootprints).
- APK: /workspace/castlewars3d/apk/castle-wars-3d.apk (41 MB, sha256 267dbd7d458d2ed0…) built 03:39 Dubai from c8df4d8,
  apksigner v2 verified (CN=Aamir Shahzad). Not pushed, not released, Render not redeployed.
- Shots: shots/m10c-grid (180 placement green, 181 red, 182 turned hall, 183 roads/planters, 184 land 48, 185 keep card land,
  186 map home, 187 jump to capital 600:600), shots/m10c-water (170–173 well/HUD water, water tower, population card, thirst).
- Open: the X/check/turn buttons render top-right in the offscreen shot harness (should follow the plot on a device; to verify);
  most map name plates are hidden by the declutter (1 of ~57 drawn, the YOU plate included); ghost material asset gets touched
  when shots run in the editor (reverted each time); M11 story next (Last Banner T01–T20, reconcile level-0 start with 5 resources).

## 1 Dec 04:25 Dubai (UTC+4) — open items + M11 Last Banner story (branch story-m11 from polish-m10; v0.12 = c8df4d8)
- Fixes: castle card text auto-sizes (1340944); placement X/check/turn discs anchored next to the plot in screen space via the
  UI camera (83b2e89); map plates: YOU, allies, your alliance and landmarks pinned, the rest decluttered by distance to the view
  centre with one lift before hiding, budget from screen width (010f1d5); the "pale hill" at the land edge was a low cloud: clouds
  now orbit beyond the land and hide near the camera, gentler rim, dirt crowns and rocks kept off the edge (0dbf8f2); keep card
  grows to 1060x560 for EXPAND LAND (6c88f6a).
- M11 story: new lords start at keep 0 with all 5 resources and a damaged Farm + 2 damaged Houses (5 s repairs, sagging/sooted
  models with a DAMAGED badge) (766d36d, 8e51722); campaign rewritten as "The Last Banner": T01–T20 inside chapters 1–3 and
  chapters 1–10 overall (51 steps), speakers Maerith (quartermaster), Tareth Ruun (captain, guaranteed first summon), Ilyen
  (scout); look-here steps marked by the real UI actions; reversible migration rev 1 -> 2 (legacy step parked in a counter,
  reconcile skips already-done steps without paying twice, Downgrade restores) (1ee1ad6, 86689a1, 1da5048, 9f52415);
  Ash Standard camp names. No DB schema change (progress is JSON).
- Shots section "story" (42c9cc3): shots/m11-story 200–209.
- Tests: Simulation 138/138, Server 25/25 (real Postgres), EditMode 15/15.
- APK: /workspace/castlewars3d/apk/castle-wars-3d.apk (41 MB, sha256 38b1e090def3d400…) built 04:24 Dubai from 42c9cc3,
  apksigner v2 verified (CN=Aamir Shahzad). Not pushed, not released, Render not redeployed.
- Open: guide dialog overlaps the castle card title when both show; zoomed-in map home draws few plates (YOU always shown);
  Tareth speaks the T09 barracks step one step before he is summoned at T10; chapters 4–10 use the text tracker only (no portrait cards).

## 1 Dec 04:25–05:20 Dubai — war-m12 (from story-m11, after v0.13 was published from 42c9cc3)
- Story polish: Tareth speaks only after he answers the summons (Maerith speaks T09, T10 and the oath) (5b68544); chapters 4–10
  get the speaker's own lines with portraits; the guide stands beside an open hall card instead of over its title (shot 301:
  overlaps=False) (cdb4918).
- M12 sim, server-authoritative and offline through WorldDesk (1d1c2a8, 2fdcd08, dee25d8, 812fa35):
  - Scouting: needs a Watchtower and 60 food, two scouts at a time. Precision is ~10 at levels 1–4 and exact from level 5.
  - Rallies: muster 1, 5 or 10 min; cap 150+50·keep; bot alliance members join after 15 s.
  - Return marches: raids, rallies and scouts walk home with their loot, and any column can be recalled.
  - Alliance towers (2x2, claim 8) and fortresses (4x4, claim 14) on the world-grid footprints. Their territory gives a +25%
    gather bonus and is closed to rival keeps, and bot alliances are seeded with towers.
  - The world is JSON, so there is no DB schema change. RollbackM12 sends troops home and is reversible.
- M12 map UI (6c41065):
  - Structures are drawn at their footprints, with scaffolding while they go up, and territory is tinted blue (yours) or red
    (rivals').
  - Cards: SCOUT and RALLY on rival towers and keeps, BUILD TOWER and FORTRESS on tiles.
  - The columns panel has RECALL, JOIN, CALL OFF and TURN BACK.
  - Scout riders, mustering rallies (with bot seats), marching rallies and homeward columns with loot are drawn on the map.
- Shots section "war" (c52c59e): shots/m12-war 300–320; story re-shot in shots/m12-story (T09 is Maerith).
- Tests: Simulation 148/148, Server 26/26 (real Postgres), EditMode 15/15.
- APK: /workspace/castlewars3d/apk/castle-wars-3d.apk (42.7 MB, sha256 3d035d9c3a965861…) built 05:19 Dubai from c52c59e,
  apksigner v2 verified (CN=Aamir Shahzad). Not pushed, not released, Render not redeployed.
- Open: the war shots reach story step T14 (chapter II), so chapter 4+ guide lines are covered by tests but not by a shot.
  Rally loot still on the road is lost on rollback. Bot lord names can repeat across alliances. The scout rider is small
  at map zoom.

## 2026-12-01 05:20 → 05:58 Dubai (UTC+4) — branch social-m13 (from war-m12 after v0.14 at c52c59e), local only
Small fixes
- 71216b1 unique bot lord names (WorldDesk.UniqueLord, Roman suffixes; old saves renamed once, reversible via lordWas)
- scout rider: larger rig, running, yellow flag and gold ring, visible at normal map zoom (shots/m13-war/315_scout_riding.png)
- 1abed09 + 712f78f shots play the story on through chapters 2–3 to a chapter 4 guide line (shots/m13-war/300_guide_c4_chat.png)
M13 (all rules in the shared WorldDesk, so the server and the offline realm run the same code)
- efe320b sim: mail (battle/scout reports, system letters with gold, alliance mail with filter + 10 min gap), rankings
  (power, kills, alliances; you always listed), 3-day timed events (Harvest Rush / Blood on the Border / The Long Watch)
  with 50/150/400 gold tiers and top-10 gold letters at the end (in-game gold only, no real money), chat moderation
  (mute/unmute, report; 3 reporters in 24 h silence a lord for 1 h; chat still opens at keep 4; profanity filter as before).
  Reversible: WorldDesk.RollbackM13. Tests: SocialTests (8).
- 4654900 server test over the API (welcome gold lands once on the server purse, rankings, event, mute/report)
- 9d3e5ba client SocialPanel (MAIL / RANKINGS / EVENTS) + MAIL button with unread badge; d8bfd6b chat MUTE/REPORT/UNMUTE; 4094df6 social shots
Verification
- Tests: Simulation 156/156, Server 27/27 (local PG), EditMode 15/15
- APK 05:57 Dubai: apk/castle-wars-3d.apk 42,767,865 bytes, sha256 d5fb4954…04f2, v2-signed CN=Aamir Shahzad
- Shots: shots/m13-social (400 badge, 410–413 mail, 420–422 rankings, 430 event, 440–442 chat moderation), shots/m13-war
- Not pushed, not released, not redeployed.

## 2026-12-01 05:58 → 06:30 Dubai (UTC+4) — branch build-m14 (from social-m13 after v0.15), local only
M14 sound (all self-made, CC0; docs/ASSETS.md)
- 9c7fa04 tools/make_audio.py synthesises every clip (oscillators, filtered noise, Karplus-Strong strings): UI click, build,
  build complete, collect, march, battle, demolish, error, a 24 s city ambience loop and a 76 s calm D-dorian music loop
  (seamless loops). 10 mono Ogg files, 460 KB; Editor/AudioImport.cs imports them mono Vorbis 22 kHz without normalising.
- GameAudio: music + ambience loops (ambience hushed on the field and state map), 6 pooled one-shots; hooks on every
  UiSkin/HUD button, place/upgrade/move, hall completion, collect, error, field march, battle rounds, world columns.
- SOUND rows in the settings popup (GFX): music and effects ON/OFF and volume in 10 % steps, saved in PlayerPrefs.
M15 build tools (shared CityEngine rules → server and offline realm)
- ee27edf sim CityWorks: CANCEL WORK returns half the level's cost (upgrade stops at its level, a new hall is taken down,
  the keep's repair leaves the ruin); DEMOLISH (no refund) refuses the Royal Castle and any hall the keep's level stands
  on, and busy halls; MOVE (free) checks grid, footprint, rotation and overlap ignoring itself, keeps level and timer.
- 63395a5 server: POST /api/city/buildings/{id}/cancel | demolish | move, removed halls' rows deleted, refund logged as
  a ledger gain; payload adds canMove, demolishBlock, cancelRefund. No schema change, nothing to migrate.
- a34a55e client: MOVE / DEMOLISH / CANCEL WORK row on the hall card, confirm dialog, move through the placement overlay.
Verification
- Tests: Simulation 163/163 (+7 CityWorksTests), Server 28/28 (+1 API test), EditMode 17/17 (+2 sound tests)
- APK 06:29 Dubai: apk/castle-wars-3d.apk 43,181,787 bytes (+0.41 MB for sound), sha256 6a0edfaa…6106, v2 CN=Aamir Shahzad
- Shots: shots/m14-build (500 sound settings, 510–513 demolish, 520–522 move, 530–532 cancel)
- Not pushed, not released, not redeployed.

## 2026-12-01 06:41 Dubai — live deploy of build-m14: STOPPED before step 1
- Render service srv-dc6mpudg1s2s73d3g1s0 tracks master (autoDeploy off, free plan); live deploy dep-dc6qioq9lscs73d720h0 = 3db99e0. origin/master can fast-forward to build-m14 (108 commits, no force needed).
- Backup impossible: live Postgres dpg-dc6mpc7lk1mc73f9kggg-a has an empty IP allowlist (blocks all external connections, incl. Render MCP queries), and the MCP does not expose credentials. Nothing pushed, nothing deployed.
- build-m14 brings 2 pending migrations (WaterPopulation, InteriorGrid) that change live data, so a backup comes first.
