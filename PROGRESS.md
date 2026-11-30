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
