# Castle Wars

Castle Wars is a 3D medieval city strategy game for phones, from Daily Trend Co. The campaign is
*Thrones of the Eternal War*. This repository is the rebuild of the live 2D game at
[github.com/aamirshahzad03414587-ops/castle-wars](https://github.com/aamirshahzad03414587-ops/castle-wars).
The bundle id is `co.dailytrend.castlewars`. **Android first; iOS later.** There is no WebGL or browser build.

## The game today

- One civilization: a single human medieval kingdom. Bandit camps are human too.
- A city of 25 buildings on a 3D valley terrain. Each building has a real 3D model with six visual stages across levels 1–30, plus a scaffold while it is being built.
- Exactly four troop types, each trainable at tiers T1–T6:
  - **Archer**, trained at the Archery Range
  - **Swordsman** (footman with a sword), trained at the Barracks; all-round
  - **Spearman** with shield, trained at the Barracks
  - **Cavalry** (mounted), trained at the Cavalry Stables
- Counter triangle: spear beats cavalry, cavalry beats archers, archers beat spears. The swordsman has no big edge and no big weakness.
- Region map: a hex board with your keep and three bandit camps. Train, appoint a commander, march, and watch the battle replay. Troops are animated knights, archers and riders on animated horses.
- Lighting: URP sun with soft shadows, SSAO, fog, ACES tonemapping, an HDR sky and a day/night cycle.
- Phone UI: landscape, touch (one finger pans, pinch zooms, two fingers rotate and tilt), safe-area aware, Low/Med/High/Ultra graphics presets (mid-range phones default to Med at 30 fps).

### Offline mode, and why it exists

There is **no hosted server** yet. So the client contains an *offline realm* (`client/Assets/Scripts/Runtime/OfflineRealm.cs`):
it answers the same API routes on the phone, using the same shared rules as the server
(`shared/CastleWars.Simulation`: CityEngine, training, marches, BattleResolver), and saves the kingdom in the app's
private storage. Press **PLAY** on the title screen to use it. **ONLINE SERVER** connects to a real server when one exists
(`server/`, .NET 8 + PostgreSQL + Redis). Offline progress is single-player and stays on the device.

Read [docs/DEV_TRACKER.md](docs/DEV_TRACKER.md) for what was actually run, [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the module map,
and [docs/ASSETS.md](docs/ASSETS.md) for every art source and license (all CC0 or OFL; nothing bought).

## Build and test

- Unity **6000.3.29f1** (Unity 6.3) with Android Build Support. A Personal license is enough.
- .NET 8 SDK for the shared rules and the server.

```bash
# shared rules
cd shared/CastleWars.Simulation.Tests && dotnet test
# Unity EditMode tests (batchmode)
Unity -batchmode -projectPath client -runTests -testPlatform EditMode -testResults results.xml
# server (needs PostgreSQL and Redis, see docker-compose.yml)
docker compose up -d && cd server/CastleWars.Server && dotnet run
```

### Android APK

`client/Assets/Editor/AndroidBuild.cs` builds a signed IL2CPP ARM64 APK in batchmode:

```bash
export CW_KEYSTORE=/path/outside/repo/castlewars-release.keystore CW_KEYSTORE_PASS=... CW_KEY_ALIAS=castlewars CW_KEY_PASS=...
export CW_APK_OUT=/path/CastleWars.apk
Unity -batchmode -projectPath client -executeMethod CastleWars.Client.EditorTools.AndroidBuild.Run
```

The keystore and its passwords never go in this repository; the build script clears them from the project settings afterwards.
Back up your keystore: Google Play updates must be signed with the same key.

### In-engine screenshots

`client/Assets/Scripts/Runtime/ShotDirector.cs` runs only in the editor when the `CW_SHOTS` environment variable names an
output folder. It plays a scripted offline session with the device clock fast-forwarded (a scripted lord builds the city,
trains the four troop types, marches on a camp and replays the battle) and renders each frame with `Camera.Render`
into a 2400×1080 RenderTexture. Run it with `-executeMethod CastleWars.Client.EditorTools.ShotRunner.Run`.

## Layout

| Path | What it is |
| --- | --- |
| `shared/CastleWars.Simulation` | Rules shared by the server and the client (also a Unity package) |
| `server/CastleWars.Server` | The API |
| `client/` | The Unity project |
| `docs/ARCHITECTURE.md` | Boundaries, and how a 2D player moves over |
| `docs/DEV_TRACKER.md` | What was run, and what was not |
| `docs/ASSETS.md` | Art sources and licenses |
