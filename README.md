# Castle Wars

Castle Wars is a 3D medieval city strategy game for Android, iOS, and Windows, from Daily Trend Co. The campaign is Thrones of the Eternal War. This repository is the rebuild of the live 2D game at [github.com/aamirshahzad03414587-ops/castle-wars](https://github.com/aamirshahzad03414587-ops/castle-wars). The bundle id is `co.dailytrend.castlewars`.

What works today, on the server and in tests, is the city plus the first military loop. You can create an account, receive a ruined keep, place and upgrade halls, collect food, wood, stone, iron, and gold, train militia or bowmen, appoint one commander, march them at an NPC camp, and read the battle report and the reward the server wrote. The Unity project draws that loop and has not been run in an editor here. Read [docs/DEV_TRACKER.md](docs/DEV_TRACKER.md) before believing a feature exists. Read [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the module map and the path off the 2D game.

`docs/previews/city-boxes.png` is a preview render of the temporary box recipes. It is not a Unity screenshot and it is not gameplay.

Meshes and the HUD are temporary and labeled. [docs/ASSETS.md](docs/ASSETS.md) says how to replace them.

## What you need

- Windows 10 or 11. This was not built on a Mac, and an iOS build needs a Mac with Xcode. Android and Windows players are built from the Windows editor.
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/), for PostgreSQL and Redis
- Unity 6 (any 6000.x editor) with the Android Build Support module if you want an APK. The project file says 6000.0.58f2. A newer 6000 editor can upgrade it. No paid Unity license is required for a Personal seat. This environment did not have Unity installed, so that upgrade step is yours.

## Run the server

From the repository root:

```bash
docker compose up -d
dotnet test
cd server/CastleWars.Server
dotnet run
```

`dotnet test` runs the simulation tests and the API tests. The API tests need PostgreSQL on `127.0.0.1:5432` with database `castlewars_test`, user `castlewars`, password `castlewars`. Create that database once if the test host is not the compose project:

```sql
CREATE ROLE castlewars LOGIN PASSWORD 'castlewars';
CREATE DATABASE castlewars OWNER castlewars;
CREATE DATABASE castlewars_test OWNER castlewars;
```

Compose publishes Postgres on 5432 and Redis on 6379, which matches `server/CastleWars.Server/appsettings.json`. If those ports are already taken, change the compose ports and the connection string together.

The API listens on `http://0.0.0.0:5088`. On Render, leave `PORT` alone. The process binds `0.0.0.0:$PORT`.

`appsettings.Development.json` contains a development signing key so a restart does not log you out. It is not a secret worth anything, and the process will not boot with it outside Development. Set `Auth:SigningKey` before any shared host. Leave `ConnectionStrings:Redis` empty for a single instance. Set it to `127.0.0.1:6379` when you run more than one.

Useful checks:

- `GET http://127.0.0.1:5088/health`
- `GET http://127.0.0.1:5088/api/modules` shows which modules have routes
- `POST http://127.0.0.1:5088/api/auth/guest` with `{ "deviceId": "device-test-0001", "displayName": "Aamir" }`

## Open the city in Unity

1. Install Unity 6 and add the project folder `client/` in Unity Hub.
2. Let it import. If a package version is missing, accept the version Unity offers for that major. The first editor load runs `Assets/Editor/EnsureUrp.cs`, which writes a URP asset under `Assets/Settings/` when none is assigned.
3. Open `Assets/Scenes/Bootstrap.unity` and press Play.
4. The login panel is already pointed at `http://127.0.0.1:5088`. The server must be running. Enter as guest. The castle appears only after the server responds. Place a farm on an empty plot. The gold count drops. Wait out the timer, or call collect. Stop Play, press Play, enter as guest again. The farm is still there, because the device id is remembered.

The camera: left drag or one finger pans, the wheel or a pinch zooms, right drag or two fingers rotate, two-finger vertical drag tilts, WASD pans, Q and E rotate, R and F tilt. Click a hall to focus it. The four zoom bands are labeled in the corner. The farthest one does not load other players.

Field, on the city HUD, opens the region. Train militia or train archers, appoint a commander, then march. The squad on the road is four capsules standing in for the company the server is counting. Watch report plays the rounds the server already stored. Back to city returns to the keep. None of this screen has been opened in Unity on the machine that wrote it.

Low, Med, High, and Ultra are the graphics presets. High and Ultra ask for 60 frames. Low and Med ask for 30.

## Android

On the phone, `127.0.0.1` is the phone. In the login panel, type `http://<your PC's LAN address>:5088`. The PC firewall has to allow port 5088. The phone and the PC have to be on the same network.

In Unity: File, Build Settings, Android. Confirm the package name is `co.dailytrend.castlewars`. Build the APK and sideload it. This repository does not contain a keystore. Create your own before a Play upload. Player Settings already allow cleartext HTTP so the local server works. A public server should be HTTPS, and that setting should go back to development-only.

## iOS

A Windows PC cannot produce a signed iOS build. On a Mac, open `client/` in Unity 6, set the signing team, and build to Xcode. The bundle id is `co.dailytrend.castlewars`. There is no Xcode project in this repository yet. Unity creates it on the Mac.

## Layout

| Path | What it is |
| --- | --- |
| `shared/CastleWars.Simulation` | Rules shared by the server and the client |
| `server/CastleWars.Server` | The API |
| `client/` | The Unity project |
| `docs/ARCHITECTURE.md` | Boundaries, and how a 2D player moves over |
| `docs/DEV_TRACKER.md` | What was run, and what was not |
| `docs/ASSETS.md` | How to replace the placeholders |
| `docs/previews/city-boxes.png` | Preview render of the box recipes, not gameplay |
| `tools/MeshPreview` | Throwaway rasterizer that wrote that preview |
