using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using CastleWars.Simulation;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// Capture mode (only when the CW_SHOTS environment variable is set; never in a player build).
    /// It plays a real offline session through the same routes the HUD uses: a scripted lord builds and
    /// upgrades with the shared CityEngine while the device clock is fast-forwarded, trains soldiers,
    /// appoints a commander, marches on a camp and replays the resolved battle. Each frame is rendered
    /// in-engine with Camera.Render into a RenderTexture and saved as PNG at phone resolution.
    /// </summary>
    public sealed class ShotDirector : MonoBehaviour
    {
        public static int Width = 2400;
        public static int Height = 1080;
        public static bool Enabled;
        private string _dir;
        private RenderTexture _rt;
        private Camera _cam;
        private readonly List<string> _notes = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!Application.isEditor) return;
            var dir = Environment.GetEnvironmentVariable("CW_SHOTS");
            if (string.IsNullOrEmpty(dir)) return;
            CharacterRig.AlwaysAnimate = true;
            Enabled = true;
            var go = new GameObject("Shot director");
            Debug.Log("[shots] director booted, writing to " + dir);
            var d = go.AddComponent<ShotDirector>();
            d._dir = dir;
        }

        private void Start()
        {
            StartCoroutine(Run());
        }

        private void Note(string s)
        {
            Debug.Log("[shots] " + s);
            _notes.Add(DateTime.Now.ToString("HH:mm:ss") + " " + s);
        }

        private IEnumerator Run()
        {
            Directory.CreateDirectory(_dir);
            float started = Time.realtimeSinceStartup;
            while (GameBootstrap.Instance == null || GameBootstrap.Instance.Hud == null) yield return null;
            var game = GameBootstrap.Instance;
            Note("bootstrap ready");
            yield return null;
            _cam = Camera.main;
            _rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1, name = "Shot target" };
            _rt.Create();
            _cam.targetTexture = _rt;
            var canvas = game.Hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _cam;
            canvas.planeDistance = 1f;
            GraphicsPresetApplier.Apply(GraphicsPreset.High);

            KingGuide.SuppressChapterCards = true;
            Exception failure = null;
            IEnumerator body = Session(game);
            while (true)
            {
                object current;
                try
                {
                    if (!body.MoveNext()) break;
                    current = body.Current;
                }
                catch (Exception ex)
                {
                    failure = ex;
                    break;
                }
                yield return current;
            }
            if (failure != null) Note("FAILED: " + failure);
            Note("finished in " + (Time.realtimeSinceStartup - started).ToString("0") + "s");
            File.WriteAllLines(Path.Combine(_dir, "capture-log.txt"), _notes);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(failure == null ? 0 : 3);
#endif
        }

        private IEnumerator Session(GameBootstrap game)
        {
            // login screen first
            yield return Settle(20);
            yield return Capture("00_login");
            // the realm switch: ONLINE opens the server panel (address, TEST, guest / sign in / register)
            game.Hud.SetRealm("online", true);
            game.Hud.OnTestServer?.Invoke(); // real GET /health on the live server
            yield return Wait(() => game.Hud.ServerNote.text.Contains("Online:") || game.Hud.ServerNote.text.Contains("No answer:"), 90f);
            Note("server test: " + game.Hud.ServerNote.text);
            yield return Settle(10);
            yield return Capture("00b_realm_online");
            game.Hud.SetRealm("offline", true);
            yield return Settle(5);

            var realm = new OfflineRealm();
            realm.Reset();
            game.Api.Offline = realm;
            Call(realm, "POST", "/api/auth/guest", "{\"deviceId\":\"shots\",\"displayName\":\"Aamir\"}");
            game.PlayOffline();
            while (game.City == null) yield return null;
            game.Day.Phase = 0.34f;
            game.Day.Frozen = true;
            yield return Settle(120);
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "growth") { yield return CastleGrowth(game); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "device") { yield return DeviceShots(game); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "estate") { yield return EstateShots(game); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "halls") { yield return HallShots(game); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "grounds") { yield return GroundsShots(game, realm); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "water") { yield return WaterShots(game, realm); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "grid") { yield return GridShots(game, realm); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "dumpkit")
            {
                foreach (var folder in new[] { "Nature", "Props", "Props2", "Neutral", "Buildings", "Village", "Tiles" })
                    foreach (var p in Resources.LoadAll<GameObject>("Art/" + folder))
                    {
                        var go = ArtLibrary.Spawn(folder + "/" + p.name, null, Vector3.zero, 1f, 0f, null);
                        var b = ArtLibrary.LocalBounds(go);
                        Note("KIT " + folder + "/" + p.name + " size " + b.size.x.ToString("0.###") + " " + b.size.y.ToString("0.###") + " " + b.size.z.ToString("0.###") + " min " + b.min.y.ToString("0.###"));
                        Destroy(go);
                    }
                yield break;
            }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "troops") { yield return TroopCloseups(game); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "feel") { yield return FeelShots(game, realm); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "life") { yield return LifeShots(game, realm); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "guide") { yield return GuideShots(game, realm); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "story") { yield return StoryShots(game, realm); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "war") { yield return WarShots(game, realm); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "social") { yield return SocialShots(game, realm); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "build") { yield return BuildShots(game, realm); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "menus") { yield return MenuShots(game, realm); yield break; }
            // a brand-new lord: the ruined keep at level 0, the starter purse, no troops, no gold
            var fresh = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            Note("new player: castle " + fresh.castleLevel + ", " + fresh.buildings.Length + " building(s), purse " + string.Join(" ", Array.ConvertAll(fresh.resources, r => r.id + "=" + r.amount)));
            var keep0 = CityTerrain.KeepCenter;
            View(game, keep0 + new Vector3(1f, 0f, 3f), ZoomBands.CityDefault - 8f, 35f, 50f);
            yield return Settle(40);
            yield return Capture("00c_new_player_start");
            game.Select("RoyalCastle");
            yield return Settle(20);
            yield return Capture("00d_new_player_repair_keep");
            game.Deselect();
            yield return StarterShots(game, realm);

            // the shots below show a lord some days in; the fixture plays those days through the real routes
            Progress(realm, 14);
            bool reloaded = false;
            game.Api.GetCity(c => reloaded = true, m => reloaded = true);
            yield return Wait(() => reloaded, 10f);
            game.Refresh();
            yield return Settle(120);
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "continents") { yield return ContinentShots(game, realm); yield break; }
            if (Environment.GetEnvironmentVariable("CW_SHOTS_ONLY") == "map") { yield return MapShots(game, realm); yield break; }
            yield return IconShot(game);
            yield return ChatShots(game, realm);
            yield return CastleGrowth(game);
            if (Environment.GetEnvironmentVariable("CW_SHOTS_QUICK") == "1")
            {
                yield return Lineup(game);
                yield break;
            }

            var castle = CityTerrain.KeepCenter;
            View(game, castle + new Vector3(1f, 0f, 3f), ZoomBands.CityDefault, 35f, 50f);
            yield return Settle(30);
            yield return Capture("01_city_standard");

            game.Select("RoyalCastle");
            View(game, castle + new Vector3(0.5f, 1.2f, 0.5f), 17f, 28f, 30f);
            yield return Settle(30);
            yield return Capture("02_castle_closeup");
            game.Deselect();

            View(game, castle + new Vector3(0f, 0f, -12f), 190f, 35f, 42f);
            yield return Settle(40);
            yield return Capture("03_region_valley");

            // build strip on an empty plot
            View(game, castle + new Vector3(-6f, 0f, -4f), ZoomBands.CityDefault - 6f, 35f, 52f);
            yield return Settle(10);
            yield return Capture("04_city_build_menu", () => OpenBuildMenu(game));
            game.Deselect();

            yield return Lineup(game);

            // the kingdom ledger: swear the oath, buy tickets with gold, summon, start a study
            Note("campaign: " + Desk(realm, "{\"action\":\"claim_campaign\"}"));
            for (int i = 0; i < 9; i++) Desk(realm, "{\"action\":\"buy_ticket\"}"); // a new lord has one ticket; nine more are bought with gold
            Note("summon x10: " + Desk(realm, "{\"action\":\"summon\",\"pulls\":10}"));
            var ledger = JsonUtility.FromJson<DeskReply>(Call(realm, "GET", "/api/progress", null)).progress;
            if (ledger.forgeCharters > 0) Note("forge: " + Desk(realm, "{\"action\":\"forge\",\"description\":\"A grey-bearded castellan who holds the walls through any siege\"}"));
            Note("research: " + Desk(realm, "{\"action\":\"research\",\"nodeId\":\"swordcraft\"}"));
            realm.FastForward(TimeSpan.FromHours(2));
            Note("research 2: " + Desk(realm, "{\"action\":\"research\",\"nodeId\":\"horsemanship\"}"));

            // the army
            foreach (var order in new[] { ("swordsman", 10), ("archer", 8), ("cavalry", 6), ("spearman", 6) })
            {
                var trained = JsonUtility.FromJson<FieldDto>(Call(realm, "POST", "/api/field/train", "{\"unitId\":\"" + order.Item1 + "\",\"count\":" + order.Item2 + ",\"tier\":1}"));
                Note("train " + order.Item2 + " " + order.Item1 + ": " + (string.IsNullOrEmpty(trained.error) ? "ok" : trained.message));
                realm.FastForward(TimeSpan.FromHours(3));
            }
            // a company in the drill yard: troops are trained, never handed out (t70u)
            var drill = JsonUtility.FromJson<FieldDto>(Call(realm, "POST", "/api/field/train", "{\"unitId\":\"spearman\",\"count\":12,\"tier\":1}"));
            Note("train 12 spearman (queued): " + (string.IsNullOrEmpty(drill.error) ? "ok, " + drill.training.Length + " order(s) in the yard" : drill.message));
            game.Field.Open();
            yield return Wait(() => game.Field.Data != null, 10f);
            yield return Settle(40);
            yield return Capture("05a_training_queue");
            game.Field.Close();
            yield return Settle(10);
            realm.FastForward(TimeSpan.FromHours(1));
            Call(realm, "POST", "/api/field/commander", "{\"description\":\"a stern warden of the ruined gate who fights at the front\"}");
            var field = JsonUtility.FromJson<FieldDto>(Call(realm, "GET", "/api/field", null));
            NpcDto target = null;
            foreach (var n in field.npcs) if (n.campId == "ash-camp") target = n;
            if (target == null) target = field.npcs[0];
            var stacks = "";
            foreach (var t in field.troops) stacks += (stacks.Length > 0 ? "," : "") + "{\"unitId\":\"" + t.unitId + "\",\"tier\":" + t.tier + ",\"count\":" + t.count + "}";
            var marched = JsonUtility.FromJson<FieldDto>(Call(realm, "POST", "/api/field/march", "{\"npcId\":\"" + target.id + "\",\"stacks\":[" + stacks + "]}"));
            if (!marched.hasMarch) throw new Exception("march refused: " + marched.message);
            var depart = DateTime.Parse(marched.march.departsAt).ToUniversalTime();
            var arrive = DateTime.Parse(marched.march.arrivesAt).ToUniversalTime();
            double travel = (arrive - depart).TotalSeconds;
            Note("march to " + target.name + " takes " + travel + "s");
            realm.FastForward(TimeSpan.FromSeconds(travel * 0.42));

            game.Field.Open();
            yield return Wait(() => game.Field.Data != null && game.Field.Data.hasMarch, 10f);
            yield return Settle(60);
            yield return Capture("05_region_board");

            var squad = GameObject.Find("Marching column");
            if (squad != null)
            {
                game.Cam.FocusOn(squad.transform.position + Vector3.up * 0.8f, 24f);
                game.Cam.Yaw = squad.transform.eulerAngles.y + 125f;
                game.Cam.Pitch = 30f;
                game.Cam.Snap();
            }
            yield return Settle(20);
            if (squad != null)
            {
                game.Cam.Focus = squad.transform.position + Vector3.up * 0.8f;
                game.Cam.Snap();
            }
            yield return Settle(2);
            yield return Capture("06_troop_march");

            realm.FastForward(TimeSpan.FromSeconds(travel));
            bool refreshed = false;
            game.Field.Refresh(() => refreshed = true);
            yield return Wait(() => refreshed, 10f);
            if (!game.Field.Data.hasReport) throw new Exception("no battle report after arrival");
            var env = JsonUtility.FromJson<ReportEnvelope>(game.Field.Data.reportJson);
            Note("battle: " + env.report.winner + " in " + env.report.rounds.Length + " rounds — " + env.report.summary);
            bool done = false;
            game.Field.WatchReport(() => done = true);
            yield return new WaitForSeconds(1.3f + 0.9f);
            yield return Capture("07_battle_replay");
            yield return new WaitForSeconds(1.1f);
            yield return Capture("07b_battle_replay");
            yield return Wait(() => done, 60f);
            yield return Capture("08_battle_result");
            game.Field.ClearBattle();
            game.Field.Close();
            yield return Settle(20);

            // the kingdom screens, filled by the same /api/progress route the player uses
            var after = JsonUtility.FromJson<DeskReply>(Call(realm, "GET", "/api/progress", null)).progress;
            Note("after battle: reports " + after.reports.Count + ", wounded " + after.woundedCount + ", heroes " + after.heroes.Count + ", commander " + after.activeHeroId);
            foreach (var tab in new[] { ("HEROES", "10_kingdom_heroes"), ("RESEARCH", "11_kingdom_research"), ("HOSPITAL", "12_kingdom_hospital"), ("QUESTS", "13_kingdom_quests"), ("CAMPAIGN", "14_kingdom_campaign"), ("REPORTS", "15_kingdom_reports") })
            {
                game.Kingdom.ResearchTreeShown = "Military";
                game.Kingdom.OpenReportId = after.reports.Count > 0 ? after.reports[0].id : "";
                game.Kingdom.Open(tab.Item1);
                yield return Settle(12);
                yield return Capture(tab.Item2);
            }
            game.Kingdom.Close();

            yield return WorldShots(game, realm);

            game.Day.Phase = 0.86f;
            View(game, castle + new Vector3(1f, 0f, 3f), ZoomBands.CityDefault + 6f, 35f, 46f);
            yield return Settle(30);
            yield return Capture("09_city_dusk");
        }

        /// <summary>The four troop types of the kingdom (front) and of the bandit camps (back), side by side.</summary>
        /// <summary>t75u: the Royal Castle at eight levels side by side on the road south of the city, small house to great keep.</summary>
        private IEnumerator CastleGrowth(GameBootstrap game)
        {
            var root = new GameObject("Castle growth").transform;
            var levels = new[] { 1, 2, 4, 6, 9, 13, 19, 27 };
            float spacing = 3f * CityTerrain.Cell * 1.05f;
            var centre = CityTerrain.Center + new Vector3(0f, 0f, -(CityTerrain.Half + 14f));
            for (int i = 0; i < levels.Length; i++)
            {
                var view = BuildingVisuals.Create(root, "growth-" + levels[i], "RoyalCastle", levels[i], 0, 0, 3, 3, true);
                var pos = centre + new Vector3((i - (levels.Length - 1) * 0.5f) * spacing, 0f, 0f);
                pos.y = CityTerrain.Instance != null ? CityTerrain.Instance.HeightAt(pos) : 0f;
                view.transform.position = pos;
            }
            game.Cam.FocusOn(centre + Vector3.up * 2f, spacing * levels.Length * 0.62f);
            game.Cam.Yaw = 0f;
            game.Cam.Pitch = 26f;
            game.Cam.Snap();
            yield return Settle(40);
            Note("castle growth levels " + string.Join(",", Array.ConvertAll(levels, l => l + "=" + CastleExterior.Form(l).Hall)));
            yield return Capture("02b_castle_growth");
            game.Cam.FocusOn(centre + new Vector3(-spacing * 2.5f, 1.5f, 0f), spacing * 3.2f);
            game.Cam.Snap();
            yield return Settle(20);
            yield return Capture("02c_castle_growth_early");
            Destroy(root.gameObject);
            yield return Settle(5);
        }

        private IEnumerator Lineup(GameBootstrap game)
        {
            var root = new GameObject("Troop lineup").transform;
            // on the dirt road south of the city, outside the building grid
            var centre = CityTerrain.Center + new Vector3(0f, 0f, -(CityTerrain.Half + 8f));
            var roles = new[] { CharacterRole.Swordsman, CharacterRole.Spearman, CharacterRole.Archer, CharacterRole.Cavalry };
            var names = new[] { "SWORDSMAN", "SPEARMAN", "ARCHER", "CAVALRY" };
            for (int side = 0; side < 2; side++)
            {
                for (int i = 0; i < roles.Length; i++)
                {
                    var pos = centre + new Vector3((i - 1.5f) * 2.6f, 0f, side * 3.4f);
                    pos.y = CityTerrain.Instance != null ? CityTerrain.Instance.HeightAt(pos) : 0f;
                    var rig = CharacterRig.Create(roles[i], root, pos, 1.9f, i, side == 1);
                    rig.Face(Vector3.forward); // the rigs' visual front is -forward here: this turns the line-up towards the camera
                    rig.Play(roles[i] == CharacterRole.Archer ? "1H_Ranged_Aiming" : roles[i] == CharacterRole.Cavalry ? "Idle" : "Idle", 0f, 1f, 0.3f);
                }
            }
            var look = centre + new Vector3(0f, 0f, 1.7f);
            look.y = (CityTerrain.Instance != null ? CityTerrain.Instance.HeightAt(look) : 0f) + 1.1f;
            game.Cam.FocusOn(look, 13f);
            game.Cam.Yaw = 0f;
            game.Cam.Pitch = 18f;
            game.Cam.Snap();
            yield return Settle(30);
            yield return Capture("06b_troop_types");
            foreach (var rig in root.GetComponentsInChildren<CharacterRig>()) if (rig.Role == CharacterRole.Spearman || rig.Role == CharacterRole.Swordsman) rig.Play(rig.Role == CharacterRole.Spearman ? "1H_Melee_Attack_Stab" : "1H_Melee_Attack_Chop", 0f, 1f, 0.4f);
            foreach (var rig in root.GetComponentsInChildren<CharacterRig>()) if (rig.Character == "Horse") rig.Play("1H_Melee_Attack_Slice_Diagonal", 0f, 1f, 0.4f);
            foreach (var rig in root.GetComponentsInChildren<CharacterRig>()) if (rig.Role == CharacterRole.Archer) rig.Play("1H_Ranged_Shoot", 0f, 1f, 0.3f);
            yield return Settle(2);
            yield return Capture("06c_troop_types_action");
            Destroy(root.gameObject);
        }

        /// <summary>A square, label-free render of the keep for the app icon (Assets/Art/Icon/castle_icon.png).</summary>
        private IEnumerator IconShot(GameBootstrap game)
        {
            var canvas = game.Hud.GetComponent<Canvas>();
            var labels = new List<GameObject>();
            foreach (var t in FindObjectsByType<TMPro.TextMeshPro>(FindObjectsSortMode.None)) if (t.gameObject.activeSelf) { labels.Add(t.gameObject); t.gameObject.SetActive(false); }
            canvas.enabled = false;
            var castle = CityTerrain.KeepCenter;
            View(game, castle + new Vector3(0f, 2.6f, 0f), 15f, 35f, 24f);
            yield return Settle(20);
            var rt = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1 };
            rt.Create();
            _cam.targetTexture = rt;
            yield return null;
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1024, 1024, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_dir, "app_icon.png"), tex.EncodeToPNG());
            Destroy(tex);
            _cam.targetTexture = _rt;
            rt.Release();
            canvas.enabled = true;
            foreach (var g in labels) if (g != null) g.SetActive(true);
            Note("saved app_icon.png");
        }

        private static void OpenBuildMenu(GameBootstrap game)
        {
            game.OpenPlot(7, 1, "Tavern");
        }

        private void View(GameBootstrap game, Vector3 focus, float distance, float yaw, float pitch)
        {
            game.Cam.Focus = focus;
            game.Cam.Distance = distance;
            game.Cam.Yaw = yaw;
            game.Cam.Pitch = pitch;
            game.Cam.Snap();
        }

        private static IEnumerator Settle(int frames)
        {
            for (int i = 0; i < frames; i++) yield return null;
        }

        private static IEnumerator Wait(Func<bool> condition, float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>A HUD-free render at its own resolution (splash art).</summary>
        private void CaptureClean(string name, int w, int h)
        {
            var canvas = GameBootstrap.Instance.Hud.GetComponent<Canvas>();
            canvas.enabled = false;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            _cam.targetTexture = rt;
            _cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
            _cam.targetTexture = _rt;
            rt.Release();
            canvas.enabled = true;
            Note("saved " + name);
        }

        private IEnumerator Capture(string name, Action before = null)
        {
            before?.Invoke();
            yield return null;
            // WaitForEndOfFrame never resumes in a batchmode editor, so render explicitly (off-screen cameras such as the portrait stage first).
            foreach (var c in Camera.allCameras) if (c != _cam && c.enabled && c.targetTexture != null) c.Render();
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            var path = Path.Combine(_dir, name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            Note("saved " + path);
        }

        // ---------------- scripted lord ----------------

        private static readonly (string kind, int x, int y)[] Plan =
        {
            ("LumberMill", 9, 5), ("StoneQuarry", 13, 4), ("Farm", 6, 6), ("Well", 8, 9), ("House", 8, 12), ("Barracks", 14, 11), ("ArcheryRange", 14, 8),
            ("Warehouse", 6, 13), ("IronMine", 17, 5), ("CityWalls", 10, 14), ("HeroHall", 14, 15),
            ("Watchtower", 9, 8), ("TrainingGrounds", 17, 9), ("Tavern", 17, 13), ("Academy", 10, 17), ("Blacksmith", 6, 16),
            ("Treasury", 13, 18), ("Hospital", 3, 9), ("Marketplace", 17, 17), ("Prison", 3, 13), ("DefensiveTowers", 13, 14),
            ("CavalryStables", 3, 5), ("Embassy", 20, 9), ("WaterTower", 20, 5)
        };

        private void Progress(OfflineRealm realm, int targetCastle)
        {
            int steps = 0;
            CityPayloadDto city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            while (steps++ < 6000 && city.castleLevel < targetCastle)
            {
                Call(realm, "POST", "/api/city/collect", "{}");
                city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
                var castle = Find(city, "RoyalCastle");
                if (castle != null && castle.canUpgrade) city = Mut(realm, "/api/city/buildings/" + castle.id + "/upgrade", "{}", city);
                // t75u: the castle lists the halls it needs; raise (or place) those first
                castle = Find(city, "RoyalCastle");
                if (castle != null && castle.needs != null)
                    foreach (var need in castle.needs)
                    {
                        var hall = Find(city, need.id);
                        if (hall == null)
                        {
                            foreach (var p in Plan) if (p.kind == need.id) city = PlacePlan(realm, p.kind, p.x, p.y, city);
                        }
                        else if (hall.canUpgrade) city = Mut(realm, "/api/city/buildings/" + hall.id + "/upgrade", "{}", city);
                    }
                foreach (var p in Plan)
                {
                    if (Find(city, p.kind) != null) continue;
                    var opt = Option(city, p.kind);
                    if (opt == null || !opt.available) continue;
                    city = PlacePlan(realm, p.kind, p.x, p.y, city);
                }
                // keep producers and the military halls a little behind the keep
                var list = new List<BuildingDto>(city.buildings);
                list.Sort((a, b) => a.level.CompareTo(b.level));
                foreach (var b in list)
                {
                    if (b.kind == "RoyalCastle" || !b.canUpgrade) continue;
                    if (b.level >= Mathf.Max(1, city.castleLevel - 1 - (Producer(b.kind) ? 0 : 3))) continue;
                    city = Mut(realm, "/api/city/buildings/" + b.id + "/upgrade", "{}", city);
                }
                realm.FastForward(TimeSpan.FromMinutes(40));
            }
            realm.FastForward(TimeSpan.FromDays(1));
            city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            // leave one hall visibly under construction
            var mason = Find(city, "Barracks");
            if (mason != null && mason.canUpgrade) Mut(realm, "/api/city/buildings/" + mason.id + "/upgrade", "{}", city);
            city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            var summary = "castle " + city.castleLevel + " after " + steps + " steps; halls:";
            foreach (var b in city.buildings) summary += " " + b.kind + "@" + b.level + (b.busy ? "(busy)" : "");
            Note(summary);
            var missing = "";
            foreach (var p in Plan) if (Find(city, p.kind) == null) missing += p.kind + " ";
            if (missing.Length > 0) Note("not built: " + missing);
        }

        /// <summary>Alliance, chat, help, reinforcements, the 3D state map and the weekend war, all through /api/world
        /// (offline: the realm's seeded bot lords decide with the same WorldDesk the server uses).</summary>
        private IEnumerator WorldShots(GameBootstrap game, OfflineRealm realm)
        {
            var map = JsonUtility.FromJson<WorldReply>(Call(realm, "GET", "/api/world", null)).world;
            Note("world: " + map.stateName + " " + map.castleCount + "/" + map.cap + " castles, " + map.alliances.Count + " alliances, war vs " + map.war.enemyStateName + " open=" + map.war.open);
            var open = map.alliances.Find(a => a.open);
            Note("join: " + World(realm, "{\"action\":\"join_alliance\",\"allianceId\":\"" + open.id + "\"}"));
            Note("chat: " + World(realm, "{\"action\":\"chat\",\"text\":\"Aamir here. Holding the east road, send word if raiders cross the river.\"}"));
            var city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            foreach (var b in city.buildings) if (b.canUpgrade && b.kind != "RoyalCastle") { Mut(realm, "/api/city/buildings/" + b.id + "/upgrade", "{}", city); Note("upgrading " + b.kind + " for a help request"); break; }
            Note("help ask: " + World(realm, "{\"action\":\"request_help\",\"kind\":\"build\"}"));
            Note("help all: " + World(realm, "{\"action\":\"help_all\"}"));
            realm.FastForward(TimeSpan.FromMinutes(30)); // bot lords take their turns: chat, help, reinforce
            var now = JsonUtility.FromJson<WorldReply>(Call(realm, "GET", "/api/world", null)).world;
            var ally = now.members.Find(m => m.bot && m.room > 0);
            var pick = AlliancePanel.Pick(now.home, Math.Min(ally != null ? ally.room : 0, 6));
            if (ally != null && pick.Count > 0) Note("reinforce " + ally.name + ": " + World(realm, JsonUtility.ToJson(new WorldRequest { action = "reinforce", targetId = ally.id, troops = pick })));
            else Note("reinforce skipped: no soldiers at home or no room");

            bool ready = false;
            game.Alliance.Refresh(() => ready = true);
            yield return Wait(() => ready, 10f);
            foreach (var tab in new[] { ("ALLIANCE", "16_alliance"), ("CHAT", "17_alliance_chat"), ("HELP", "18_alliance_help"), ("REINFORCE", "19_alliance_reinforce"), ("WAR", "20_war_closed") })
            {
                game.Alliance.Open(tab.Item1);
                yield return Settle(10);
                yield return Capture(tab.Item2);
            }
            game.Alliance.Close();

            game.WorldMap.Open(game.Alliance.View);
            yield return Settle(40);
            yield return Capture("21_state_map");
            var near = game.WorldMap.View.nearby.Find(c => c.ally && !c.you);
            if (near != null)
            {
                game.WorldMap.Select(near.id);
                game.WorldMap.FocusCastle(near.id, 60f);
                game.Cam.Pitch = 34f;
                game.Cam.Snap();
                yield return Settle(30);
                yield return Capture("22_state_map_ally");
            }
            game.WorldMap.Close();
            yield return Settle(5);

            yield return ContinentShots(game, realm);
            yield return GatherShots(game, realm);

            // jump the realm clock into the weekly window (Friday 18:00 UTC + 1 h) and raid the paired state
            var window = WarWindow.Evaluate(realm.Clock());
            var shift = window.Open ? TimeSpan.Zero : window.StartsAt.AddHours(1) - realm.Clock();
            var baseClock = realm.Clock;
            realm.Clock = () => baseClock() + shift;
            Note("clock moved " + shift.TotalHours.ToString("0.0") + " h into the war window");
            var war = JsonUtility.FromJson<WorldReply>(Call(realm, "GET", "/api/world", null)).world;
            var home = war.home;
            if (war.war.targets.Count > 0 && home.Count > 0)
            {
                var target = war.war.targets[war.war.targets.Count - 1];
                foreach (var t in war.war.targets) if (!t.shielded && t.defenders < target.defenders) target = t;
                var raid = JsonUtility.FromJson<WorldReply>(Call(realm, "POST", "/api/world", JsonUtility.ToJson(new WorldRequest { action = "attack", targetId = target.id, troops = home })));
                Note("raid on " + target.lord + " (" + target.defenders + " defenders): " + raid.error + " " + raid.battleTitle + " — " + raid.battleSummary + " score " + (raid.world != null ? raid.world.war.ourScore + ":" + raid.world.war.theirScore : "?"));
                Note("march: " + raid.message + " marching=" + (raid.world != null ? raid.world.war.marching.Count : -1));
                ready = false;
                game.Alliance.Refresh(() => ready = true);
                yield return Wait(() => ready, 10f);
                game.Alliance.Open("WAR");
                yield return Settle(10);
                yield return Capture("23_war_march");
                game.Alliance.Close();
                game.WorldMap.Open(game.Alliance.View);
                yield return Settle(10);
                game.WorldMap.ColumnsAt(0.55f);
                var mid = Vector3.Lerp(game.WorldMap.Spot(game.WorldMap.View.you != null ? game.WorldMap.View.you.id : ""), game.WorldMap.Spot(target.id), 0.55f);
                View(game, mid, 42f, 38f, 62f);
                yield return Settle(40);
                yield return Capture("24_state_map_march");
                game.WorldMap.Close();
                yield return Settle(5);
                // wait out the march on the realm clock; the next read resolves the fight
                realm.Clock = () => baseClock() + shift + TimeSpan.FromSeconds(WorldDesk.RaidMarchSeconds + 5);
            }
            ready = false;
            game.Alliance.Refresh(() => ready = true);
            yield return Wait(() => ready, 10f);
            Note("after march: " + game.Alliance.LastBattle + " score " + game.Alliance.View.war.ourScore + ":" + game.Alliance.View.war.theirScore);
            game.Alliance.Open("WAR");
            yield return Settle(10);
            yield return Capture("25_war_open");
            game.Alliance.Close();
            game.WorldMap.Open(game.Alliance.View);
            var bank = game.WorldMap.View.war.targets.Count > 0 ? game.WorldMap.View.war.targets[0].id : "";
            if (bank != "") { game.WorldMap.Select(bank); game.WorldMap.FocusCastle(bank, 95f); }
            yield return Settle(40);
            yield return Capture("26_state_map_war");
            game.WorldMap.Close();
            yield return Settle(10);
        }

        /// <summary>The resource sites on the state map and one gather column: out, at work, and home with the cargo.</summary>
        /// <summary>t75u: the state map seen from a keep on each of the four continents (your keep swaps places with a
        /// bot's there for the frame, then goes home): snow, desert, marsh and jungle ground, props and weather, and the
        /// minimap of the whole state.</summary>
        /// <summary>t83u: what the phone showed wrong, re-checked: the opening view, the farthest zoom and lowest tilt the
        /// city camera allows (no void past the land), the night, and the folded / unfolded quest strip.</summary>
        private IEnumerator DeviceShots(GameBootstrap game)
        {
            Note("camera start: distance " + game.Cam.Distance + ", pitch " + game.Cam.Pitch + ", max " + game.Cam.MaxDistance + ", min pitch " + game.Cam.MinPitch);
            yield return Capture("50_city_opening_view");
            game.Cam.Distance = 999f; game.Cam.Pitch = 5f; game.Cam.Focus = new Vector3(-500f, 0f, -500f);
            yield return Settle(90);
            Note("after a full pinch-out and pan: distance " + game.Cam.Distance + ", pitch " + game.Cam.Pitch + ", focus " + game.Cam.Focus);
            yield return Capture("51_city_max_zoom_corner");
            game.Cam.Focus = new Vector3(500f, 0f, 500f);
            yield return Settle(90);
            yield return Capture("51b_city_max_zoom_far_corner");
            var keep = CityTerrain.KeepCenter;
            game.Day.Phase = 0.0f;
            View(game, keep + new Vector3(1f, 0f, 3f), 60f, 35f, 46f);
            yield return Settle(40);
            yield return Capture("52_city_night");
            game.Day.Phase = 0.34f;
            game.Tracker.SetExpanded(true);
            yield return Settle(10);
            yield return Capture("53_quest_strip_open");
            game.Tracker.SetExpanded(false);
            yield return Settle(10);
            // the King's advisor: the arrow over the keep, then the ring on UPGRADE once the keep card is open
            game.EnterCityCamera(); game.Cam.Snap();
            yield return Settle(20);
            yield return Capture("54_guide_tap_the_keep");
            game.Select("RoyalCastle");
            yield return Settle(20);
            Note("guide: " + game.Guide.Hint);
            yield return Capture("55_guide_press_upgrade");
            game.Deselect();
            // the intro: cart arrival at the ruin
            var intro = IntroCinematic.Play(game, null);
            foreach (var (t, name) in new[] { (2.5f, "56_intro_cart_road"), (7.5f, "57_intro_alongside"), (13.5f, "58_intro_keep_crane") })
            {
                intro.Seek(t);
                yield return Settle(6);
                intro.Seek(t);
                yield return Capture(name);
            }
            intro.Finish();
            PlayerPrefs.DeleteKey(IntroCinematic.SeenKey);
            yield return Settle(20);
            // the region (t86u): framed island, haze over the sea, no troops -> greyed marches + GO TO BARRACKS, one toast
            game.Field.Open();
            yield return Settle(90);
            Note("field camera: distance " + game.Cam.Distance + ", max " + game.Cam.MaxDistance + ", pitch " + game.Cam.Pitch);
            yield return Capture("60_region_opening_view");
            for (int i = 0; i < 5; i++) game.Field.March("npc_0");
            yield return Settle(10);
            Note("toast: " + game.Field.ToastText);
            yield return Capture("61_region_no_troops");
            game.Cam.Distance = 999f; game.Cam.Pitch = 5f; game.Cam.Focus = new Vector3(-5000f, 0f, -5000f);
            yield return Settle(90);
            Note("field after a full pinch-out and pan: distance " + game.Cam.Distance + ", pitch " + game.Cam.Pitch);
            yield return Capture("62_region_max_zoom_corner");
            bool trained = false;
            game.Field.Train("swordsman", 5, () => trained = true);
            yield return Wait(() => trained, 20f);
            game.Field.Refresh();
            yield return Settle(30);
            yield return Capture("63_region_with_troops");
            game.Field.Close();
            yield return Settle(10);
        }

        /// <summary>The Blender-built estate halls (t84u) lined up south of the walls, two rows of four.</summary>
        private static IEnumerator Real(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        private static void CloseSplashes()
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None))
                if (t != null && t.name == "Splash") UnityEngine.Object.Destroy(t.gameObject);
        }

        /// <summary>t87u feel: every effect below is triggered by a real route (upgrade, finish, collect, claim), never staged.</summary>
        private IEnumerator FeelShots(GameBootstrap game, OfflineRealm realm)
        {
            var keep0 = CityTerrain.KeepCenter;
            var city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            var keep = Find(city, "RoyalCastle");
            Mut(realm, "/api/city/buildings/" + keep.id + "/upgrade", "{}", city);
            game.Refresh();
            yield return Settle(20);
            View(game, keep0 + new Vector3(1f, 0f, 3f), ZoomBands.CityDefault - 6f, 35f, 46f);
            yield return Real(0.6f);
            yield return Capture("80_feel_scaffold_bar");
            realm.FastForward(TimeSpan.FromMinutes(5));
            game.Refresh();
            yield return Real(0.55f);
            yield return Capture("81_feel_beam_power");
            yield return Real(2.3f);
            Note("keep splash open: " + (GameObject.Find("Splash") != null));
            yield return Capture("83_feel_keep_splash");
            CloseSplashes();
            yield return Settle(5);
            game.Tracker.Refresh(true);
            yield return Wait(() => game.Tracker.Current != null && game.Tracker.Current.done, 10f);
            bool claimed = false;
            if (game.Tracker.Current != null && game.Tracker.Current.done) game.Tracker.Claim(() => claimed = true); else Note("feel: no claimable quest");
            yield return Wait(() => claimed, 10f);
            yield return Real(1.0f);
            yield return Capture("84_feel_reward_splash");
            CloseSplashes();

            // a few days in, then a real harvest
            Progress(realm, 4);
            bool reloaded = false;
            game.Api.GetCity(c => reloaded = true, m => reloaded = true);
            yield return Wait(() => reloaded, 10f);
            game.Refresh();
            yield return Settle(60);
            CloseSplashes();
            realm.FastForward(TimeSpan.FromHours(6)); // let the masons finish whatever the days left on the scaffold
            Call(realm, "POST", "/api/city/collect", "{}");
            game.Refresh();
            yield return Settle(30);
            city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            var farm = Find(city, "Farm");
            if (farm != null)
            {
                var up = Mut(realm, "/api/city/buildings/" + farm.id + "/upgrade", "{}", city);
                var f2 = Find(up, "Farm");
                Note("feel: farm upgrade -> busy=" + (f2 != null && f2.busy));
                game.Refresh();
                yield return Settle(20);
                View(game, CityTerrain.CellCenter(farm.x, farm.y, farm.width, farm.height) + new Vector3(0f, 0f, 1f), ZoomBands.CityDefault - 10f, 35f, 44f);
                yield return Real(0.6f);
                yield return Capture("85_feel_farm_scaffold");
                realm.FastForward(TimeSpan.FromHours(2));
                game.Refresh();
                yield return Real(0.5f);
                yield return Capture("86_feel_farm_beam");
                yield return Real(2.5f);
            }
            realm.FastForward(TimeSpan.FromHours(3));
            city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            var mill = Find(city, "LumberMill") ?? Find(city, "Farm");
            View(game, (mill != null ? CityTerrain.CellCenter(mill.x, mill.y, mill.width, mill.height) : keep0) + new Vector3(0f, 0f, 2f), ZoomBands.CityDefault, 35f, 50f);
            yield return Settle(20);
            game.Collect();
            yield return Real(0.3f);
            yield return Capture("82_feel_collect_icons");
            yield return Real(0.35f);
            yield return Capture("82b_feel_collect_icons");
        }

        /// <summary>t87u screens: the bottom-half build menu with tabs, the hall info pane, the chapter widget and its task list.</summary>
        private IEnumerator MenuShots(GameBootstrap game, OfflineRealm realm)
        {
            var city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            var keep = Find(city, "RoyalCastle");
            Mut(realm, "/api/city/buildings/" + keep.id + "/upgrade", "{}", city);
            realm.FastForward(TimeSpan.FromMinutes(5));
            game.Refresh();
            yield return Settle(30);
            CloseSplashes();
            game.Tracker.Refresh(true);
            yield return Wait(() => game.Tracker.Current != null && game.Tracker.Current.done, 8f);
            var keep0 = CityTerrain.KeepCenter;
            View(game, keep0 + new Vector3(1f, 0f, 3f), ZoomBands.CityDefault - 6f, 35f, 46f);
            yield return Real(1f);
            yield return Capture("100_chapter_widget");
            game.Chapter.Open();
            yield return Real(1f);
            yield return Capture("101_chapter_tasks_claim");
            game.Chapter.Close();
            bool ok = false; game.Tracker.Claim(() => ok = true);
            yield return Wait(() => ok, 6f);
            CloseSplashes();
            game.Refresh();
            yield return Settle(20);
            game.OpenPlot(6, 6);
            yield return Real(1.5f);
            yield return Capture("102_build_menu_resources");
            game.Hud.SelectBuild("Farm");
            yield return Real(2.5f);
            yield return Capture("103_build_info_farm");
            game.Hud.SelectBuild("Barracks");
            yield return Real(2.5f);
            yield return Capture("104_build_menu_military");
            game.Deselect();
            game.Hud.SetBuildChoices(null, null, null);
            // the loading screen, mid-way and after a failed trip (RETRY / BACK)
            game.Loading.Pose("Raising the banners", 0.64f);
            yield return Real(0.3f);
            yield return Capture("105_loading");
            game.Loading.Pose("Knocking on the server's gate", 0.31f, "No answer from https://castlewars-api.onrender.com (a sleeping free server can take a minute).");
            yield return Real(0.3f);
            yield return Capture("106_loading_retry");
            game.Loading.Hide(true);
            // t87u part 2 (a): the castle upgrade screen with its needs, then GO flying to a missing hall
            game.Refresh();
            yield return Settle(10);
            game.Select("RoyalCastle");
            game.Castle.Open();
            yield return Real(2.5f);
            yield return Capture("107_castle_upgrade");
            UnityEngine.UI.Button go = null;
            foreach (var b in game.Hud.SafeRoot.GetComponentsInChildren<UnityEngine.UI.Button>()) if (b.name.StartsWith("CastleGo_")) { go = b; break; }
            Note(go != null ? "pressing " + go.name : "no castle need is missing");
            if (go != null)
            {
                go.onClick.Invoke();
                yield return Real(2.5f);
                yield return Capture("108_castle_go");
            }
            game.Deselect();
            game.Hud.SetBuildChoices(null, null, null);
            // t87u part 2 (c): the speed-up picker on a real construction (today's login reward brings gold and two 5m build speed-ups)
            bool claimed = false;
            game.Api.ProgressAct(new DeskRequest { action = "claim_login" }, "shot-login", _ => claimed = true, _ => claimed = true);
            yield return Wait(() => claimed, 6f);
            string busyKind = null;
            foreach (var k in new[] { "Farm", "LumberMill", "StoneQuarry" })
            {
                game.Refresh();
                yield return Settle(10);
                if (Find(game.City, k) != null || !KingGuide.FreeCell(game.City, k, out int fx, out int fy)) continue;
                bool placed = false; game.PlaceAt(k, fx, fy, () => placed = true);
                yield return Wait(() => placed, 6f);
                busyKind = k; break;
            }
            Note("speed-up target " + (busyKind ?? "none"));
            if (busyKind != null)
            {
                game.Refresh();
                yield return Settle(10);
                game.GoTo(busyKind);
                yield return Real(1.5f);
                yield return Capture("109a_hall_speed_up_button");
                game.Speed.Open("build");
                yield return Real(2.5f);
                yield return Capture("109b_speedup_picker");
                game.Speed.Close();
                game.Deselect();
            }
        }

        /// <summary>t87u tutorial: the chapter card, the lord's line, Maerith's instruction under the golden gauntlet.</summary>
        private IEnumerator GuideShots(GameBootstrap game, OfflineRealm realm)
        {
            PlayerPrefs.DeleteKey(KingGuide.HiddenKey);
            PlayerPrefs.DeleteKey(KingGuide.ChapterSeenKey);
            KingGuide.SuppressChapterCards = false;
            game.Guide.Replay();
            var keep0 = CityTerrain.KeepCenter;
            View(game, keep0 + new Vector3(1f, 0f, 3f), ZoomBands.CityDefault - 6f, 35f, 46f);
            game.Tracker.Refresh(true);
            yield return Wait(() => ChapterCard.Showing, 10f);
            yield return Real(1.2f);
            yield return Capture("95_chapter_card_1");
            yield return Wait(() => !ChapterCard.Showing, 8f);
            yield return Real(0.5f);
            Note("guide speaker: " + (game.Guide != null ? game.Guide.Speaker : "none"));
            yield return Capture("96_guide_lord_line");
            yield return Real(4.5f);
            yield return Capture("97_guide_gauntlet_keep");
            KingGuide.SuppressChapterCards = true;
        }

        /// <summary>M11 Last Banner: a brand-new lord through the real routes: chapter card, T01 the burned farm, its
        /// REPAIR card, T02 the harvest, the keep repair, T03 the catalog, then the chain played on to Tareth (T09) and
        /// Ilyen (T12). Every step is claimed through the desk only when the city or the counters show it done.</summary>
        private IEnumerator StoryShots(GameBootstrap game, OfflineRealm realm)
        {
            PlayerPrefs.DeleteKey(KingGuide.HiddenKey);
            PlayerPrefs.DeleteKey(KingGuide.ChapterSeenKey);
            KingGuide.SuppressChapterCards = false;
            game.Guide.Replay();
            var fresh = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            Note("story start: castle " + fresh.castleLevel + ", buildings " + string.Join(", ", Array.ConvertAll(fresh.buildings, b => b.kind + " L" + b.level + " @" + b.x + "," + b.y)) + ", purse " + string.Join(" ", Array.ConvertAll(fresh.resources, r => r.id + "=" + r.amount)));
            var farm = Find(fresh, "Farm");
            var farmAt = CityTerrain.CellCenter(farm.x, farm.y, farm.width, farm.height);
            var keep0 = CityTerrain.KeepCenter;
            View(game, farmAt + new Vector3(2f, 0f, -3f), ZoomBands.CityDefault - 12f, 35f, 44f);
            game.Tracker.Refresh(true);
            yield return Wait(() => ChapterCard.Showing, 10f);
            yield return Real(1.2f);
            yield return Capture("200_story_chapter_1");
            yield return Wait(() => !ChapterCard.Showing, 8f);
            yield return Real(5.5f); // past the lord's own line
            Note("T01 guide: " + game.Guide.Speaker + " / " + game.Guide.Hint);
            yield return Capture("201_t01_burned_farm");
            game.Select("Farm");
            yield return Real(1.2f);
            Note("farm card: " + game.Hud.DetailTitle.text + " / " + game.Hud.UpgradeLabel.text + " / " + game.Guide.Hint);
            yield return Capture("202_t01_farm_repair_card");
            game.Deselect();
            var fix = Mut(realm, "/api/city/buildings/" + farm.id + "/upgrade", "{}", fresh);
            realm.FastForward(TimeSpan.FromSeconds(6));
            yield return Reload(game);
            Note("T01 claim: " + Desk(realm, "{\"action\":\"claim_campaign\"}"));
            game.Tracker.Refresh(true);
            yield return Real(2f);
            Note("T02 guide: " + game.Guide.Speaker + " / " + game.Guide.Hint);
            yield return Capture("203_t02_collect_harvest");
            game.Collect(); // the real COLLECT: it also marks T02 on the desk
            yield return Real(1.5f);
            Note("T02 claim: " + Desk(realm, "{\"action\":\"claim_campaign\"}"));
            var city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            var keep = Find(city, "RoyalCastle");
            Mut(realm, "/api/city/buildings/" + keep.id + "/upgrade", "{}", city);
            realm.FastForward(TimeSpan.FromMinutes(1));
            Note("oath claim: " + Desk(realm, "{\"action\":\"claim_campaign\"}"));
            yield return Reload(game);
            game.Tracker.Refresh(true);
            View(game, keep0 + new Vector3(0f, 0f, -4f), ZoomBands.CityDefault - 6f, 35f, 46f);
            yield return Real(5.5f);
            Note("T03 guide: " + game.Guide.Speaker + " / " + game.Guide.Hint);
            yield return Capture("205_t03_build_catalog");
            city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            var house = Array.Find(city.buildings, b => b.kind == "House" && b.level == 0);
            if (house != null)
            {
                game.Guide.gameObject.SetActive(false);
                View(game, CityTerrain.CellCenter(house.x, house.y, house.width, house.height), 22f, 35f, 40f);
                yield return Real(1.5f);
                yield return Capture("206_damaged_cottages");
                game.Guide.gameObject.SetActive(true);
            }

            // play the chain on through the real routes to the captain's first step, then the scout's
            KingGuide.SuppressChapterCards = true;
            Progress(realm, 3);
            string at = AdvanceStory(realm, "t09_barracks");
            Note("story at " + at);
            yield return Reload(game);
            game.Tracker.Refresh(true);
            PlayerPrefs.SetInt(KingGuide.ChapterSeenKey, 1);
            KingGuide.SuppressChapterCards = false;
            View(game, keep0 + new Vector3(-2f, 0f, -6f), ZoomBands.CityDefault - 4f, 35f, 46f);
            ClearSplash(game);
            yield return Wait(() => ChapterCard.Showing, 6f);
            if (ChapterCard.Showing) { yield return Real(1.2f); yield return Capture("207_story_chapter_2"); yield return Wait(() => !ChapterCard.Showing, 8f); }
            KingGuide.SuppressChapterCards = true;
            ClearSplash(game);
            yield return Real(5.5f);
            Note("Tareth guide (" + at + "): " + game.Guide.Speaker + " / " + game.Guide.Hint);
            yield return Capture("208_tareth_" + at);
            at = AdvanceStory(realm, "t12_map");
            Note("story at " + at);
            yield return Reload(game);
            game.Tracker.Refresh(true);
            ClearSplash(game);
            yield return Real(5.5f);
            Note("Ilyen guide (" + at + "): " + game.Guide.Speaker + " / " + game.Guide.Hint);
            yield return Capture("209_ilyen_" + at);
        }

        /// <summary>M12 war on the state map, through the offline realm's WorldDesk (the same rules the server runs): the
        /// guide beside the keep card with a chapter 4+ speaker, then a lord in a bot alliance next to its tower, the
        /// territory, a new tower going up, a rival tower scouted, a rally mustering with bot seats, marching, the
        /// survivors walking home with loot, and a scout recalled on the road.</summary>
        private IEnumerator WarShots(GameBootstrap game, OfflineRealm realm)
        {
            KingGuide.SuppressChapterCards = true;
            CloseSplashes();
            Progress(realm, 8);
            var city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            if (Find(city, "Watchtower") == null) foreach (var p in Plan) if (p.kind == "Watchtower") city = PlacePlan(realm, p.kind, p.x, p.y, city);
            realm.FastForward(TimeSpan.FromHours(4));
            city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            var tower = Find(city, "Watchtower");
            Note("war city: keep " + city.castleLevel + ", watchtower " + (tower != null ? tower.level.ToString() : "none"));
            // the story as far as the routes carry it, for a chapter 4+ guide line with its portrait
            string at = AdvanceStory(realm, "c4_chat");
            Note("war story at " + at);
            yield return Reload(game);
            game.Tracker.Refresh(true);
            ClearSplash(game);
            var keep0 = CityTerrain.KeepCenter;
            View(game, keep0 + new Vector3(-2f, 0f, -6f), ZoomBands.CityDefault - 4f, 35f, 46f);
            yield return Real(5.5f);
            Note("guide " + at + ": " + game.Guide.Speaker + " / " + game.Guide.Hint);
            yield return Capture("300_guide_" + at);
            game.Select("RoyalCastle");
            yield return Real(1.5f);
            var card = game.Hud.DetailRoot != null ? game.Hud.DetailRoot.transform as RectTransform : null;
            Note("guide beside keep card: overlaps=" + game.Guide.Overlaps(card) + " title='" + game.Hud.DetailTitle.text + "'");
            yield return Capture("301_guide_beside_keep_card");
            game.Deselect();

            // soldiers for the rally and a bot alliance to ride with
            Note("train: " + Call(realm, "POST", "/api/field/train", "{\"unitId\":\"spearman\",\"count\":120,\"tier\":1}").Substring(0, 50));
            realm.FastForward(TimeSpan.FromHours(8));
            Note("train: " + Call(realm, "POST", "/api/field/train", "{\"unitId\":\"swordsman\",\"count\":120,\"tier\":1}").Substring(0, 50));
            realm.FastForward(TimeSpan.FromHours(8));
            bool seeded = false; game.Alliance.Refresh(() => seeded = true); // the realm lays out the state on its first visit
            yield return Wait(() => seeded, 10f);
            var w = realm.ShotsWorld;
            if (w == null) { Note("war: no state world"); yield break; }
            var me = w.castles.Find(c => !c.bot);
            Alliance al = null;
            foreach (var a in w.alliances) if (a.bot && (al == null || a.members.Count > al.members.Count) && a.members.Count < WorldDesk.AllianceMembers) al = a;
            if (string.IsNullOrEmpty(me.allianceId) && al != null) Note("join " + al.tag + ": " + World(realm, "{\"action\":\"join_alliance\",\"allianceId\":\"" + al.id + "\"}"));
            w = realm.ShotsWorld; me = w.castles.Find(c => !c.bot);
            AllianceStructure own = null;
            foreach (var st in w.structures) if (st.allianceId == me.allianceId && st.kind == "AllianceTower" && (own == null || string.CompareOrdinal(st.id, own.id) < 0)) own = st;
            if (own == null) { Note("war: the alliance holds no tower"); yield break; }
            // move the keep onto the alliance's ground beside its tower (teleport is free once an hour)
            string moved = "";
            foreach (var off in new[] { (4, 0), (-4, 0), (0, 4), (0, -4), (4, 4), (-4, -4), (5, -3), (-3, 5) })
            {
                moved = World(realm, "{\"action\":\"teleport\",\"x\":" + (own.x + off.Item1) + ",\"y\":" + (own.y + off.Item2) + "}");
                if (moved.StartsWith("ok")) break;
            }
            Note("teleport beside " + own.name + " (" + own.x + "," + own.y + "): " + moved);
            game.Refresh();
            yield return Settle(20);
            CloseSplashes();
            bool ready = false; game.Alliance.Refresh(() => ready = true);
            yield return Wait(() => ready, 10f);
            game.WorldMap.Open(game.Alliance.View);
            yield return Settle(40);
            var map = game.WorldMap;
            var v = map.View;
            Note("war map: " + v.structures.Count + " structures (" + map.StructureCount + " drawn), " + v.territories.Count + " territories (" + map.TerritoryCount + " drawn), here=" + v.territoryHere + ", watchtower " + v.watchtowerLevel + ", rally cap " + v.rallyCap + ", towers " + v.towerLimit);
            View(game, map.Spot(own.id), 95f, 50f, 30f);
            yield return Settle(30);
            yield return Capture("310_map_territory");
            StructureView fort = null; foreach (var x in v.structures) if (x.kind == "AllianceFortress" && map.StructureCount > 0 && (fort == null || x.distance < fort.distance)) fort = x;
            if (fort != null)
            {
                map.JumpTo(fort.x, fort.y);
                yield return Settle(40);
                Note("fortress card: " + Strip(map.CardText) + " [" + map.CardButtons + "]");
                View(game, map.TileSpot(fort.x, fort.y, fort.w, fort.h), 52f, 42f, 30f);
                yield return Settle(15);
                yield return Capture("310b_fortress_4x4");
                map.JumpHome();
                yield return Settle(40);
            }
            map.Select(own.id);
            View(game, map.Spot(own.id), 48f, 42f, 30f);
            yield return Settle(20);
            Note("own tower card: " + Strip(map.CardText) + " [" + map.CardButtons + "]");
            yield return Capture("311_own_tower_card");

            // a new tower on a tile touching the alliance's ground: the tile card, then BUILD TOWER
            TerritoryView land = null;
            foreach (var t in v.territories) if (t.structureId == own.id) land = t;
            int bx = land != null ? land.x + land.w : own.x + 12, by = land != null ? land.y + land.h / 2 : own.y;
            map.JumpTo(bx, by);
            yield return Settle(40);
            Note("tile card: " + Strip(map.CardText) + " [" + map.CardButtons + "]");
            View(game, map.TileSpot(bx, by, 2, 2) + new Vector3(-6f, 0f, 0f), 60f, 46f, 30f);
            yield return Settle(10);
            yield return Capture("312_tile_card_build_tower");
            map.Press(2);
            yield return Settle(60);
            v = map.View;
            Note("build tower: " + (v.structures.Exists(x => x.mine && !x.built) ? "going up" : "not started") + " · " + StatusText(game));
            View(game, map.TileSpot(bx, by, 2, 2), 44f, 42f, 30f);
            yield return Settle(20);
            yield return Capture("313_tower_going_up");

            // the nearest rival structure: card, scout, report
            StructureView rival = null;
            foreach (var x in v.structures) if (!x.mine && (rival == null || x.distance < rival.distance)) rival = x;
            if (rival == null) { Note("war: no rival structure in view"); map.Close(); yield break; }
            map.JumpHome();
            yield return Settle(40);
            map.JumpTo(rival.x, rival.y);
            yield return Settle(40);
            Note("rival card: " + Strip(map.CardText) + " [" + map.CardButtons + "]");
            View(game, map.Spot(rival.id), 50f, 42f, 30f);
            yield return Settle(10);
            yield return Capture("314_rival_tower_card");
            map.Press(2); // SCOUT
            yield return Settle(40);
            v = map.View;
            Note("scout: " + v.columns.Count + " column(s) " + StatusText(game));
            map.JumpHome();
            yield return Settle(40);
            map.RefreshColumns();
            map.ColumnsAt(0.35f);
            View(game, Vector3.Lerp(map.Spot(map.View.you.id), map.Spot(rival.id), 0.35f), 60f, 44f, 30f);
            yield return Settle(20);
            yield return Capture("315_scout_riding");
            MarchView sc = null; foreach (var c in map.View.columns) if (c.kind == "scout") sc = c;
            if (sc != null) realm.FastForward(TimeSpan.FromSeconds(sc.arrivesAt - sc.departsAt + 2));
            map.JumpTo(rival.x, rival.y);
            yield return Settle(50);
            Note("report: " + Strip(map.CardText) + " · reports " + map.View.scoutReports.Count + " · " + StatusText(game));
            View(game, map.Spot(rival.id), 50f, 42f, 30f);
            yield return Settle(10);
            yield return Capture("316_scout_report_card");

            // RALLY: mustering at the keep with bot seats, then on the march, then home with the loot
            map.Press(1);
            yield return Settle(40);
            Note("rally: " + StatusText(game));
            realm.FastForward(TimeSpan.FromSeconds(WorldDesk.BotJoinDelaySeconds + 20));
            map.JumpHome();
            yield return Settle(50);
            v = map.View;
            RallyView rally = v.rallies.Count > 0 ? v.rallies[0] : null;
            Note("rally mustering: " + (rally != null ? rally.count + "/" + rally.cap + " seats " + string.Join(", ", rally.seats.ConvertAll(x => x.name + " " + x.count + (x.bot ? " bot" : ""))) : "none"));
            if (rally == null) { map.Close(); yield break; }
            map.RefreshColumns();
            View(game, map.TileSpot(rally.fromX, rally.fromY, 2, 2) + new Vector3(0f, 0f, 2f), 46f, 44f, 30f);
            yield return Settle(20);
            yield return Capture("317_rally_mustering_bots");
            realm.FastForward(TimeSpan.FromSeconds(rally.musterEndsAt - DateTimeOffset.Parse(v.serverNow).ToUnixTimeSeconds() + 5));
            map.JumpHome();
            yield return Settle(50);
            v = map.View;
            rally = v.rallies.Count > 0 ? v.rallies[0] : null;
            Note("rally marching: " + (rally != null ? rally.phase + " lands at " + rally.arrivesAt : "none"));
            map.RefreshColumns();
            map.ColumnsAt(0.5f);
            View(game, Vector3.Lerp(map.Spot(v.you.id), map.Spot(rival.id), 0.5f), 70f, 46f, 30f);
            yield return Settle(20);
            yield return Capture("318_rally_marching");
            if (rally != null) realm.FastForward(TimeSpan.FromSeconds(rally.arrivesAt - rally.musterEndsAt + 5));
            map.JumpHome();
            yield return Settle(50);
            v = map.View;
            MarchView home = null; foreach (var c in v.columns) if (c.kind == "return" && c.count > 0) home = c;
            Note("after the rally: " + StatusText(game) + " · return columns " + v.columns.Count + (home != null ? " · " + home.count + " carrying " + home.loot : ""));
            map.RefreshColumns();
            map.ColumnsAt(0.4f);
            View(game, Vector3.Lerp(map.TileSpot(rival.x, rival.y, 2, 2), map.Spot(v.you.id), 0.4f), 60f, 44f, 30f);
            yield return Settle(20);
            yield return Capture("319_return_with_loot");

            // RECALL: a scout on a neighbouring lord's keep called back from the columns panel
            CastleView next = null;
            foreach (var c in v.nearby) if (!c.you && !c.ally && (next == null || c.distance < next.distance)) next = c;
            if (next != null)
            {
                map.Select(next.id);
                Note("neighbour card: " + Strip(map.CardText) + " [" + map.CardButtons + "]");
                map.Press(2);
                yield return Settle(40);
                v = map.View;
                int row = v.gathers.Count + v.war.marching.Count + v.rallies.Count;
                int idx = v.columns.FindIndex(c => c.kind == "scout");
                Note("scout on " + next.name + ": " + StatusText(game) + " · row " + (row + idx));
                if (idx >= 0)
                {
                    map.PressRow(row + idx);
                    yield return Settle(50);
                    v = map.View;
                    Note("recall: " + StatusText(game) + " · columns " + string.Join(", ", v.columns.ConvertAll(c => c.kind + "/" + c.origin)));
                }
            }
            map.RefreshColumns();
            View(game, map.Spot(v.you.id) + new Vector3(6f, 0f, 8f), 70f, 46f, 30f);
            yield return Settle(20);
            yield return Capture("320_recall_columns_panel");
            map.Close();
        }

        /// <summary>M13 through the offline realm's WorldDesk: the MAIL badge, the mailbox (welcome gold, scout and rally
        /// letters, alliance mail), a letter being written, rankings by power, kills and alliance, the running event, and
        /// chat with MUTE and REPORT on every line and the muted list.</summary>
        private IEnumerator SocialShots(GameBootstrap game, OfflineRealm realm)
        {
            KingGuide.SuppressChapterCards = true;
            CloseSplashes();
            Progress(realm, 6);
            var city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            if (Find(city, "Watchtower") == null) foreach (var p in Plan) if (p.kind == "Watchtower") city = PlacePlan(realm, p.kind, p.x, p.y, city);
            Note("train: " + Call(realm, "POST", "/api/field/train", "{\"unitId\":\"spearman\",\"count\":80,\"tier\":1}").Substring(0, 40));
            realm.FastForward(TimeSpan.FromHours(8));
            bool seeded = false; game.Alliance.Refresh(() => seeded = true);
            yield return Wait(() => seeded, 10f);
            var w = realm.ShotsWorld;
            if (w == null) { Note("social: no state world"); yield break; }
            var me = w.castles.Find(c => !c.bot);
            Alliance al = null;
            foreach (var a in w.alliances) if (a.bot && (al == null || a.members.Count > al.members.Count) && a.members.Count < WorldDesk.AllianceMembers) al = a;
            if (string.IsNullOrEmpty(me.allianceId) && al != null) Note("join " + al.tag + ": " + World(realm, "{\"action\":\"join_alliance\",\"allianceId\":\"" + al.id + "\"}"));
            // a scout letter: the nearest bot keep
            WorldCastle near = null;
            foreach (var c in w.castles) if (c.bot && c.allianceId != me.allianceId && (near == null || Math.Abs(c.x - me.x) + Math.Abs(c.y - me.y) < Math.Abs(near.x - me.x) + Math.Abs(near.y - me.y))) near = c;
            if (near != null) Note("scout " + near.lord + ": " + World(realm, "{\"action\":\"scout\",\"targetId\":\"" + near.id + "\"}"));
            realm.FastForward(TimeSpan.FromMinutes(10));
            // a battle letter: a one-minute rally on the nearest rival tower
            w = realm.ShotsWorld; me = w.castles.Find(c => !c.bot);
            AllianceStructure tower = null;
            foreach (var st in w.structures) if (st.allianceId != me.allianceId && (tower == null || Math.Abs(st.x - me.x) + Math.Abs(st.y - me.y) < Math.Abs(tower.x - me.x) + Math.Abs(tower.y - me.y))) tower = st;
            if (tower != null)
            {
                Note("rally on " + tower.name + ": " + World(realm, "{\"action\":\"start_rally\",\"targetId\":\"" + tower.id + "\",\"seconds\":60,\"troops\":[{\"unitId\":\"spearman\",\"tier\":1,\"count\":80}]}"));
                realm.FastForward(TimeSpan.FromMinutes(2));
                Call(realm, "GET", "/api/world", null);
                realm.FastForward(TimeSpan.FromHours(2));
                Call(realm, "GET", "/api/world", null);
            }
            Note("alliance mail: " + World(realm, "{\"action\":\"alliance_mail\",\"name\":\"Muster at the toll road\",\"text\":\"Lords of the banner: the Ash Standard gathers past the river. Bring spears and your scouts; we ride at dusk.\"}"));
            game.Refresh();
            yield return Settle(20);
            CloseSplashes();
            bool got = false; game.Social.Refresh(); yield return Real(1f); got = game.Social.View != null;
            Note("social view: " + got + " mail " + (got ? game.Social.View.mail.Count + " (" + game.Social.View.mailUnread + " unread): " + string.Join(" | ", game.Social.View.mail.ConvertAll(m => m.kind + ":" + m.subject)) : ""));
            var keep0 = CityTerrain.KeepCenter;
            View(game, keep0 + new Vector3(-2f, 0f, -6f), ZoomBands.CityDefault - 4f, 35f, 46f);
            game.Guide.gameObject.SetActive(false);
            yield return Real(1.5f);
            yield return Capture("400_hud_mail_badge");
            game.Social.Open("MAIL");
            yield return Real(1.2f);
            yield return Capture("410_mail_inbox");
            var scoutMail = game.Social.View.mail.Find(m => m.kind == "scout") ?? game.Social.View.mail.Find(m => m.kind == "battle");
            if (scoutMail != null) { game.Social.OpenMail = scoutMail.id; game.Social.Act(new WorldRequest { action = "mail_read", requestId = scoutMail.id }); }
            yield return Real(1.2f);
            yield return Capture("411_mail_report_open");
            bool claimed = false;
            game.Social.Act(new WorldRequest { action = "mail_claim", requestId = "all" }, null, () => claimed = true);
            yield return Wait(() => claimed, 5f);
            Note("claim: " + StatusText(game));
            game.Social.Compose("Hold the river ford", "Spears to the ford by nightfall. Report anything with black pennants.");
            yield return Real(1f);
            yield return Capture("412_mail_alliance_letter");
            game.Social.Composing = false;
            game.Social.Tab = "RANKINGS";
            foreach (var board in new[] { "POWER", "KILLS", "ALLIANCES" })
            {
                game.Social.Board = board;
                game.Social.Redraw();
                yield return Real(1f);
                yield return Capture("42" + (board == "POWER" ? "0" : board == "KILLS" ? "1" : "2") + "_rankings_" + board.ToLowerInvariant());
            }
            Note("ranks: power " + game.Social.View.youPowerRank + ", kills " + game.Social.View.youKillsRank + " (" + game.Social.View.kills + "), alliance " + game.Social.View.youAllianceRank);
            game.Social.Tab = "EVENTS";
            game.Social.Redraw();
            yield return Real(1f);
            var ev = game.Social.View.events;
            Note("event: " + ev.name + " " + ev.points + " pts rank " + ev.rank + ", leaders " + ev.top.Count + ", next " + game.Social.View.nextEvent.name);
            yield return Capture("430_event");
            game.Social.Close();

            // chat: a kingdom line of ours, the bots' lines with MUTE and REPORT, then a report and the muted list
            bool posted = false;
            game.Chat.Open("KINGDOM");
            yield return Real(1.5f);
            game.Chat.Post(new WorldRequest { action = "chat", kind = "kingdom", text = "Has anyone seen a royal rider on the toll road?" }, () => posted = true);
            yield return Wait(() => posted, 5f);
            yield return Real(1f);
            var lines = game.Chat.View != null ? game.Chat.View.kingdomChat : null;
            ChatLine botLine = null;
            if (lines != null) foreach (var l in lines) if (!l.system && l.fromId != game.Chat.View.you.id) botLine = l;
            Note("kingdom lines: " + (lines?.Count ?? 0) + ", last bot line: " + (botLine != null ? botLine.fromName + ": " + botLine.text : "none"));
            yield return Capture("440_chat_kingdom_mute_report");
            if (botLine != null)
            {
                game.Chat.Moderate("report_chat", botLine.fromId, botLine.fromName, botLine.text);
                yield return Real(1.5f);
                Note("report: " + StatusText(game) + " · hidden=" + !game.Chat.View.kingdomChat.Exists(l => l.fromId == botLine.fromId));
                yield return Capture("441_chat_after_report");
                game.Chat.Open("PLAYERS");
                yield return Real(1f);
                yield return Capture("442_chat_muted_list");
                game.Chat.Moderate("unmute", botLine.fromId, botLine.fromName);
                yield return Real(1f);
                Note("unmute: " + StatusText(game));
            }
            game.Chat.Close();
            game.Social.Open("MAIL");
            yield return Real(1.2f);
            yield return Capture("413_mail_after_report");
            game.Social.Close();
            game.Guide.gameObject.SetActive(true);
        }

        private static string Strip(string rich) => System.Text.RegularExpressions.Regex.Replace(rich ?? "", "<[^>]+>", "").Replace("\n", " | ");
        private static string StatusText(GameBootstrap game) => game.Hud != null && game.Hud.Status != null ? game.Hud.Status.text : "";

        private static void ClearSplash(GameBootstrap game)
        {
            foreach (Transform t in game.Hud.SafeRoot)
                if (t.name == "Splash") Destroy(t.gameObject);
        }

        private IEnumerator Reload(GameBootstrap game)
        {
            bool reloaded = false;
            game.Api.GetCity(c => reloaded = true, m => reloaded = true);
            yield return Wait(() => reloaded, 10f);
            game.Refresh();
            yield return Settle(20);
            yield return Real(2.6f); // a keep level-up brings its splash 2.2 s later
            ClearSplash(game);
        }

        /// <summary>Claims every story step the city and counters already show done (look-here steps are marked, the
        /// muster, the summon and the assignment are done through their own routes) until <paramref name="stopAt"/>.</summary>
        private string AdvanceStory(OfflineRealm realm, string stopAt)
        {
            int marches = 0, heals = 0, gathers = 0, studies = 0;
            for (int guard = 0; guard < 80; guard++)
            {
                var p = JsonUtility.FromJson<DeskReply>(Call(realm, "GET", "/api/progress", null)).progress;
                var c = p.campaign;
                if (c == null || c.finished || c.stepId == stopAt) return c != null ? c.stepId : "done";
                if (c.done) { Desk(realm, "{\"action\":\"claim_campaign\"}"); continue; }
                if (c.mark) { Desk(realm, "{\"action\":\"story_mark\",\"stepId\":\"" + c.stepId + "\"}"); continue; }
                if (c.stepId == "t09_barracks")
                {
                    Call(realm, "POST", "/api/field/train", "{\"unitId\":\"swordsman\",\"count\":20,\"tier\":1}");
                    realm.FastForward(TimeSpan.FromHours(2));
                    continue;
                }
                if (c.stepId == "t10_hero") { Desk(realm, "{\"action\":\"summon\",\"pulls\":1}"); continue; }
                if (c.stepId == "t11_legion" && p.heroes.Count > 0) { Desk(realm, "{\"action\":\"assign\",\"heroId\":\"" + p.heroes[0].id + "\"}"); continue; }
                // M13 shots: chapters 2 and 3 played on through the same routes, to reach a chapter 4 guide line
                if (c.stepId == "t14_dispatch" || c.stepId == "t15_win")
                {
                    var field = JsonUtility.FromJson<FieldDto>(Call(realm, "GET", "/api/field", null));
                    NpcDto camp = null;
                    if (field?.npcs != null) foreach (var n in field.npcs) if (!n.defeated && (camp == null || n.level < camp.level)) camp = n;
                    if (camp == null || marches++ > 6) { Note("story: no camp to march on"); return c.stepId; }
                    Call(realm, "POST", "/api/field/train", "{\"unitId\":\"swordsman\",\"count\":40,\"tier\":1}");
                    realm.FastForward(TimeSpan.FromHours(4));
                    field = JsonUtility.FromJson<FieldDto>(Call(realm, "GET", "/api/field", null));
                    var stacks = new List<string>();
                    if (field?.troops != null) foreach (var st in field.troops) if (st.count > 0) stacks.Add("{\"unitId\":\"" + st.unitId + "\",\"tier\":" + st.tier + ",\"count\":" + st.count + "}");
                    Note("story march on " + camp.name + ": " + Call(realm, "POST", "/api/field/march", "{\"npcId\":\"" + camp.id + "\",\"stacks\":[" + string.Join(",", stacks) + "]}").Substring(0, 40));
                    realm.FastForward(TimeSpan.FromHours(2));
                    Call(realm, "GET", "/api/field", null);
                    continue;
                }
                if (c.stepId == "t16_loot") { Desk(realm, "{\"action\":\"read_report\",\"reportId\":\"all\"}"); Desk(realm, "{\"action\":\"story_mark\",\"stepId\":\"t16_loot\"}"); continue; }
                if (c.stepId == "t17_hospital" && heals++ < 3) { Note("story heal: " + Desk(realm, "{\"action\":\"heal\"}")); realm.FastForward(TimeSpan.FromHours(6)); continue; }
                if (c.stepId == "t18_gather" && gathers++ < 3)
                {
                    var wr = JsonUtility.FromJson<WorldReply>(Call(realm, "GET", "/api/world", null));
                    var wv = wr?.world;
                    NodeView site = null;
                    if (wv != null) foreach (var n in wv.nodes) if (!n.occupied && n.amount > 200 && n.respawnIn <= 0 && (site == null || n.distance < site.distance)) site = n;
                    if (site == null) { Note("story: no site to gather"); return c.stepId; }
                    var pick = new List<UnitCount>();
                    foreach (var h in wv.home) if (h.count > 0 && pick.Count < 2) pick.Add(new UnitCount { unitId = h.unitId, tier = h.tier, count = Math.Min(h.count, 30) });
                    var req = new WorldRequest { action = "gather", targetId = site.id, troops = pick };
                    Note("story gather: " + World(realm, JsonUtility.ToJson(req)));
                    realm.FastForward(TimeSpan.FromHours(3));
                    Call(realm, "GET", "/api/world", null);
                    continue;
                }
                if (c.stepId == "t19_research" && studies++ < 2) { Note("story study: " + Desk(realm, "{\"action\":\"research\",\"nodeId\":\"agriculture\"}")); realm.FastForward(TimeSpan.FromHours(12)); Call(realm, "GET", "/api/progress", null); continue; }
                Note("story stops at " + c.stepId + " (" + c.goal + " " + c.value + "/" + c.target + ")");
                return c.stepId;
            }
            return "guard";
        }

        /// <summary>t87u living city: a lord some days in, the city left to run for a few seconds, then framed close.</summary>
        /// <summary>M14 + M15: the SOUND settings, then a hall's MOVE / DEMOLISH / CANCEL WORK through the offline realm:
        /// a protected hall refused, a demolish confirmed, a hall moved and turned with the placement overlay (one blocked
        /// spot first), and an upgrade cancelled with half its cost back.</summary>
        private IEnumerator BuildShots(GameBootstrap game, OfflineRealm realm)
        {
            KingGuide.SuppressChapterCards = true;
            CloseSplashes();
            Progress(realm, 6);
            game.Refresh();
            yield return Settle(30);
            CloseSplashes();
            PlayerPrefs.SetInt(KingGuide.HiddenKey, 1); // the hall card and its new buttons in full view
            var keep0 = CityTerrain.KeepCenter;
            View(game, keep0 + new Vector3(-2f, 0f, -6f), ZoomBands.CityDefault - 4f, 35f, 46f);
            yield return Real(1f);

            // SOUND: music down to 40 %, effects off then on again, saved on the phone
            game.Hud.ShowSettings(true);
            game.Hud.SetSound(null, null, 0.4f, null);
            game.Hud.SetSound(null, false, null, null);
            game.Hud.SetSound(null, true, null, 0.7f);
            yield return Real(0.8f);
            Note("sound: music " + GameAudio.MusicVolume + " on=" + GameAudio.MusicOn + " · sfx " + GameAudio.SfxVolume + " on=" + GameAudio.SfxOn + " · saved " + PlayerPrefs.GetFloat(GameAudio.MusicKey, -1f) + "/" + PlayerPrefs.GetFloat(GameAudio.SfxKey, -1f) + " · clips " + (GameAudio.Instance != null));
            yield return Capture("500_settings_sound");
            game.Hud.ShowSettings(false);

            // DEMOLISH refused: the keep stands on the Farm
            var city = game.City;
            var farm = Find(city, "Farm");
            game.Select("Farm");
            Focus(game, farm);
            yield return Real(1f);
            game.AskDemolish(Find(game.City, "Farm"));
            yield return Real(0.6f);
            Note("farm: " + Find(game.City, "Farm").demolishBlock + " · " + StatusText(game));
            yield return Capture("510_demolish_protected");

            // DEMOLISH the Tavern: card, confirm, gone
            var tavern = Find(game.City, "Tavern");
            if (tavern != null)
            {
                game.Select("Tavern");
                Focus(game, tavern);
                yield return Real(1f);
                yield return Capture("511_hall_card_move_demolish");
                game.AskDemolish(Find(game.City, "Tavern"));
                yield return Real(0.6f);
                yield return Capture("512_demolish_confirm");
                game.Hud.ConfirmOkForShots();
                yield return Settle(20);
                yield return Real(1.5f);
                Note("demolish: " + StatusText(game) + " · tavern left " + (Find(game.City, "Tavern") != null));
                yield return Capture("513_demolished_plot_free");
            }

            // MOVE the Marketplace: overlay where it stands, a blocked spot, then a free plot turned a quarter
            var market = Find(game.City, "Marketplace") ?? Find(game.City, "Treasury");
            if (market != null)
            {
                game.Select(market.kind);
                game.BeginMove(Find(game.City, market.kind));
                Focus(game, market, 4f);
                yield return Real(0.8f);
                var keepB = Find(game.City, "RoyalCastle");
                game.MovePlacementForShots(keepB.x + 2, keepB.y + 2);
                View(game, CityTerrain.CellCenter(keepB.x + 1, keepB.y + 1, 3, 3), ZoomBands.CityDefault - 6f, 38f, 46f);
                yield return Real(0.8f);
                Note("move onto the keep ok=" + game.PlacementOk);
                yield return Capture("520_move_blocked");
                int tx = market.x, ty = market.y;
                if (KingGuide.FreeCell(game.City, market.kind, out int fx, out int fy)) { tx = fx; ty = fy; }
                game.MovePlacementForShots(tx + 1, ty + 1);
                game.RotatePlacementForShots();
                yield return Real(0.6f);
                Note("move to " + tx + "," + ty + " ok=" + game.PlacementOk);
                View(game, CityTerrain.CellCenter(tx, ty, 3, 3), ZoomBands.CityDefault - 10f, 38f, 46f);
                yield return Real(0.8f);
                yield return Capture("521_move_mode");
                game.ConfirmPlacementForShots();
                yield return Settle(20);
                yield return Real(1.2f);
                var moved = Find(game.City, market.kind);
                Note("moved: " + StatusText(game) + " · now " + moved.x + "," + moved.y + " r" + moved.rotation + " (was " + market.x + "," + market.y + " r" + market.rotation + ") lv " + moved.level);
                yield return Capture("522_moved");
            }

            // CANCEL an upgrade: the busy card, the confirm with the refund, the level kept
            BuildingDto well = null;
            foreach (var b in game.City.buildings) if (b.busy && b.kind != "RoyalCastle") well = b;
            float lumber0 = Amount(game.City, "lumber");
            if (well == null)
            {
                well = Find(game.City, "Well");
                bool upgraded = false;
                game.UpgradeKind(well.kind, () => upgraded = true);
                yield return Wait(() => upgraded, 5f);
                yield return Settle(10);
            }
            var busy = Find(game.City, well.kind);
            game.Select(well.kind);
            Focus(game, busy);
            yield return Real(1f);
            Note("upgrade " + well.kind + ": busy " + busy.busy + " · lumber " + lumber0 + " → " + Amount(game.City, "lumber") + " · refund " + string.Join(", ", Array.ConvertAll(busy.cancelRefund ?? new CostDto[0], c => c.amount + " " + c.id)));
            yield return Capture("530_busy_card_cancel_work");
            game.AskCancelWork(busy);
            yield return Real(0.6f);
            yield return Capture("531_cancel_confirm");
            game.Hud.ConfirmOkForShots();
            yield return Settle(20);
            yield return Real(1f);
            var after = Find(game.City, well.kind);
            Note("cancel: " + StatusText(game) + " · level " + after.level + " busy " + after.busy + " · lumber " + Amount(game.City, "lumber"));
            yield return Capture("532_cancelled");
            game.Deselect();
            PlayerPrefs.SetInt(KingGuide.HiddenKey, 0);
            Note("sounds played: " + GameAudio.Played + " (" + string.Join(", ", System.Linq.Enumerable.Select(GameAudio.Counts, kv => kv.Key + " " + kv.Value)) + ")");
        }

        private void Focus(GameBootstrap game, BuildingDto b, float extra = 0f)
        {
            if (b == null) return;
            var size = CityGrid.Rotated(b.width, b.height, b.rotation);
            View(game, CityTerrain.CellCenter(b.x, b.y, size.w, size.h) + new Vector3(4f, 0f, 2f), ZoomBands.CityDefault - 10f + extra, 38f, 46f);
        }

        private static float Amount(CityPayloadDto city, string id)
        {
            if (city?.resources != null) foreach (var r in city.resources) if (r.id == id) return r.amount;
            return 0f;
        }

        private IEnumerator LifeShots(GameBootstrap game, OfflineRealm realm)
        {
            Progress(realm, 6);
            realm.FastForward(TimeSpan.FromHours(8));
            bool reloaded = false;
            game.Api.GetCity(c => reloaded = true, m => reloaded = true);
            yield return Wait(() => reloaded, 10f);
            game.Refresh();
            yield return Settle(30);
            CloseSplashes();
            yield return Real(6f);
            CloseSplashes();
            var city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            Note("life: " + game.Life.transform.childCount + " actor(s)");
            var keep0 = CityTerrain.KeepCenter;
            View(game, keep0 + new Vector3(0f, 0f, -2f), ZoomBands.CityDefault - 4f, 35f, 42f);
            yield return Real(1.5f);
            yield return Capture("90_life_city");
            var farm = Find(city, "Farm");
            if (farm != null)
            {
                View(game, CityTerrain.CellCenter(farm.x, farm.y, farm.width, farm.height), 26f, 35f, 34f);
                yield return Real(1.5f);
                yield return Capture("91_life_farm_sheep");
            }
            var mill = Find(city, "LumberMill");
            if (mill != null)
            {
                View(game, Vector3.Lerp(CityTerrain.CellCenter(mill.x, mill.y, mill.width, mill.height), keep0, 0.5f), 24f, 35f, 34f);
                yield return Real(1.5f);
                yield return Capture("92_life_carriers");
            }
            var smith = Find(city, "Blacksmith");
            if (smith != null)
            {
                View(game, CityTerrain.CellCenter(smith.x, smith.y, smith.width, smith.height), 26f, 35f, 30f);
                yield return Real(1.5f);
                yield return Capture("93_life_forge_smoke");
            }
            View(game, IntroCinematic.RoadPoint(0.5f), 30f, 35f, 34f);
            yield return Real(1.5f);
            yield return Capture("94_life_road_cart");
            // the loading screen's splash art is a clean, wide render of this living city (no HUD)
            View(game, keep0 + new Vector3(-4f, 0f, -6f), ZoomBands.CityDefault + 6f, 25f, 30f);
            yield return Real(1.5f);
            CaptureClean("splash_art", 1920, 1080);
            // t87u part 2 (b): the training screen (live soldier on the spotlit pedestal)
            game.Select("Barracks");
            yield return Real(1f);
            yield return Capture("110_hall_train_button");
            game.Training.Open("Barracks");
            yield return Real(2.5f);
            yield return Capture("111_training_swordsman");
            game.Training.Pick("spearman");
            yield return Real(2f);
            yield return Capture("112_training_spearman");
            game.Training.Close();
            game.Select("ArcheryRange");
            if (game.SelectedKind == "ArcheryRange")
            {
                game.Training.Open("ArcheryRange");
                yield return Real(2.5f);
                yield return Capture("113_training_archer");
                game.Training.Close();
            }
            game.Deselect();
        }

        private IEnumerator EstateShots(GameBootstrap game)
        {
            var rows = new[]
            {
                new[] { ("Farm", 8), ("LumberMill", 4), ("StoneQuarry", 4), ("IronMine", 4) },
                new[] { ("GoldMine", 4), ("Barracks", 4), ("Blacksmith", 4), ("Farm", 1) },
            };
            game.Cam.PanMin = new Vector2(-200f, -200f); game.Cam.PanMax = new Vector2(200f, 200f); game.Cam.MaxDistance = 120f; game.Cam.MinPitch = 20f;
            game.Hud.CityRoot.SetActive(false);
            for (int r = 0; r < rows.Length; r++)
            {
                var lineup = new GameObject("Estate lineup").transform;
                for (int i = 0; i < 4; i++)
                {
                    var (kind, level) = rows[r][i];
                    var def = BuildingCatalog.Get((BuildingId)Enum.Parse(typeof(BuildingId), kind));
                    BuildingVisuals.Create(lineup, "lineup" + r + i, kind, level, L(i * 6), L(1), def.Width, def.Height, true);
                }
                var mid = CityTerrain.CellCenter(L(9), L(1), 4, 4);
                View(game, mid + new Vector3(0f, 0f, 2f), 46f, 0f, 34f);
                yield return Settle(40);
                int spinners = lineup.GetComponentsInChildren<Spinner>().Length;
                Note("estate row " + r + ": " + spinners + " moving part(s)");
                game.Hud.CityRoot.SetActive(false);
                yield return Capture("70_estate_row_" + r);
                View(game, CityTerrain.CellCenter(L(1), L(1), 3, 3) + new Vector3(0f, 0f, 1f), 26f, 0f, 30f);
                yield return Settle(30);
                game.Hud.CityRoot.SetActive(false);
                yield return Capture("71_estate_close_" + r);
                UnityEngine.Object.Destroy(lineup.gameObject);
                yield return null;
            }
            game.Hud.CityRoot.SetActive(true);
        }

        /// <summary>t89u: every troop type, ours and the bandits', close up idle, walking and attacking, front and side, to check weapons.</summary>
        private IEnumerator TroopCloseups(GameBootstrap game)
        {
            CloseSplashes();
            // t94u: list anything still drawn with a photo texture, so the low-poly pass can find it
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty("_BaseMap")) continue;
                    var t = m.GetTexture("_BaseMap");
                    if (t == null || t == Texture2D.whiteTexture || t.name == "UnityWhite") continue;
                    var root = r.transform; string path = root.name;
                    for (int k = 0; k < 3 && root.parent != null; k++) { root = root.parent; path = root.name + "/" + path; }
                    Note("TEXTURED " + path + " mat " + m.name + " tex " + t.name);
                }
            game.Hud.CityRoot.SetActive(false);
            game.Cam.PanMin = new Vector2(-200f, -200f); game.Cam.PanMax = new Vector2(200f, 200f); game.Cam.MinPitch = 2f; game.Cam.MinDistance = 2f;
            var roles = new[] { CharacterRole.Swordsman, CharacterRole.Spearman, CharacterRole.Archer, CharacterRole.Cavalry, CharacterRole.Commander };
            float sx = CityTerrain.BridgeX + 6f;
            var spot = new Vector3(sx, 0f, CityTerrain.RiverCenterZ(sx) + 7f);
            spot.y = CityTerrain.Instance != null ? CityTerrain.Instance.HeightAt(spot) : 0f;
            if (CityTerrain.Instance != null) Note("troop spot " + spot + " ground " + CityTerrain.Instance.HeightAt(spot + Vector3.left * 1.5f) + ".." + CityTerrain.Instance.HeightAt(spot + Vector3.right * 1.5f));
            for (int i = 0; i < roles.Length; i++)
            {
                var root = new GameObject("Troop closeup").transform;
                var rigs = new List<CharacterRig>();
                for (int e = 0; e < 2; e++)
                {
                    if (roles[i] == CharacterRole.Commander && e == 1) continue;
                    var rig = CharacterRig.Create(roles[i], root, spot + new Vector3(e == 0 ? -0.9f : 0.9f, 0f, 0f), 1.9f, 0, e == 1);
                    rig.Face(Vector3.back);
                    rigs.Add(rig);
                }
                string name = roles[i].ToString().ToLowerInvariant();
                string attack = roles[i] == CharacterRole.Archer ? "1H_Ranged_Shoot" : roles[i] == CharacterRole.Spearman ? "1H_Melee_Attack_Stab" : roles[i] == CharacterRole.Cavalry ? "1H_Melee_Attack_Slice_Diagonal" : "1H_Melee_Attack_Chop";
                var states = new[] { ("idle", "Idle", 0.3f), ("walk", "Walking_A", 0.3f), ("attack", attack, 0.45f) };
                float dist = roles[i] == CharacterRole.Cavalry ? 5.5f : 3.4f;
                var look = spot + Vector3.up * (roles[i] == CharacterRole.Cavalry ? 1.8f : 1.0f);
                foreach (var (tag, clip, at) in states)
                {
                    foreach (var rig in rigs) { rig.Play(clip, 0f, 1f, at); rig.Evaluate(0f); }
                    foreach (var view in new[] { ("front", 180f + 25f), ("side", 270f) })
                    {
                        game.Cam.FocusOn(look, dist);
                        game.Cam.Yaw = view.Item2; game.Cam.Pitch = 10f;
                        game.Cam.Snap();
                        yield return Settle(8);
                        game.Hud.CityRoot.SetActive(false);
                        yield return Capture("160_troop_" + name + "_" + tag + "_" + view.Item1);
                    }
                }
                UnityEngine.Object.Destroy(root.gameObject);
                yield return null;
            }
            game.Hud.CityRoot.SetActive(true);
        }

        /// <summary>t88u: the dressed city (lamps, fences, gardens, goods) and the river through the grounds with its bridges.</summary>
        /// <summary>M10b (t101u): wells, the water tower, the water chip on the HUD, population on the keep card, and thirsty villagers.</summary>
        /// <summary>M10c: the 4 m interior grid (placement overlay green / red, a turned hall, roads and planters, more land) and the 1200-tile state map (tile search, chunk streaming).</summary>
        private IEnumerator GridShots(GameBootstrap game, OfflineRealm realm)
        {
            Progress(realm, 6);
            realm.FastForward(TimeSpan.FromHours(2));
            Call(realm, "POST", "/api/city/collect", "{}");
            bool reloaded = false;
            game.Api.GetCity(c => reloaded = true, m => reloaded = true);
            yield return Wait(() => reloaded, 10f);
            game.Refresh();
            yield return Settle(30);
            CloseSplashes();
            yield return Real(3f);
            CloseSplashes();
            var city = game.City;
            Note("grid: land " + (city.grid != null ? city.grid.size : 0) + " next " + (city.grid != null ? city.grid.nextSize + " at keep " + city.grid.nextKeepLevel : "-") + ", " + city.buildings.Length + " buildings");
            string kind = null;
            // the biggest hall the lord may still raise (a second house or well when every unique hall stands)
            int best = 0;
            foreach (var o in city.buildOptions)
                if (o.available && o.kind != "Road" && o.kind != "Decoration" && o.width * o.height > best) { best = o.width * o.height; kind = o.kind; }
            Note("placement kind " + (kind ?? "none"));
            if (kind != null && KingGuide.FreeCell(city, kind, out int fx, out int fy))
            {
                var o = Option(city, kind);
                game.PlaceWithOverlay(kind, fx + (o.width - 1) / 2, fy + (o.height - 1) / 2);
                yield return Settle(10);
                var at = CityTerrain.CellCenter(fx, fy, o.width, o.height);
                View(game, at + new Vector3(0f, 0f, 2f), 34f, 20f, 48f);
                yield return Real(1.2f);
                Note("placement green ok=" + game.PlacementOk);
                yield return Capture("180_placement_green");
                game.MovePlacementForShots(CityGrid.CastleX + 2, CityGrid.CastleY + 1);
                View(game, CityTerrain.CellCenter(CityGrid.CastleX, CityGrid.CastleY, 6, 6) + new Vector3(0f, 0f, -2f), 38f, 20f, 48f);
                yield return Real(1.2f);
                Note("placement red ok=" + game.PlacementOk);
                yield return Capture("181_placement_red");
                game.MovePlacementForShots(fx + (o.width - 1) / 2, fy + (o.height - 1) / 2);
                game.RotatePlacementForShots();
                yield return Real(0.5f);
                game.ConfirmPlacementForShots();
                yield return Settle(30);
                var placed = Find(game.City, kind);
                Note("placed " + kind + (placed != null ? " @" + placed.x + "," + placed.y + " rot " + placed.rotation + " " + placed.width + "x" + placed.height : " FAILED"));
                if (placed != null)
                {
                    View(game, CityTerrain.CellCenter(placed.x, placed.y, placed.width, placed.height), 30f, 30f, 40f);
                    yield return Real(1.5f);
                    game.Hud.CityRoot.SetActive(false);
                    yield return Capture("182_hall_rotated_" + placed.rotation);
                    game.Hud.CityRoot.SetActive(true);
                }
            }
            // a paved lane from the street with planters beside it (instant 1x1 tiles, the overlay keeps laying)
            game.Deselect();
            int roadX = CityGrid.CastleX + 2, roadY = CityGrid.CastleY - 1;
            int laid = 0;
            for (int i = 0; i < 6; i++)
            {
                var r = Mut(realm, "/api/city/buildings", "{\"buildingId\":\"Road\",\"x\":" + (roadX + i) + ",\"y\":" + (roadY - 1) + "}", null);
                if (r != null) laid++;
            }
            for (int i = 0; i < 3; i++) Mut(realm, "/api/city/buildings", "{\"buildingId\":\"Decoration\",\"x\":" + (roadX + i * 2) + ",\"y\":" + (roadY - 2) + "}", null);
            reloaded = false;
            game.Api.GetCity(c => reloaded = true, m => reloaded = true);
            yield return Wait(() => reloaded, 10f);
            game.Refresh();
            yield return Settle(30);
            Note("roads laid " + laid);
            View(game, CityTerrain.CellCenter(roadX, roadY - 2, 6, 2), 26f, 15f, 46f);
            yield return Real(1.5f);
            game.Hud.CityRoot.SetActive(false);
            yield return Capture("183_roads_planters");
            game.Hud.CityRoot.SetActive(true);
            // more land: the realm clock runs until the purse covers the next ring
            string unlock = "";
            for (int d = 0; d < 12; d++)
            {
                var res = Call(realm, "POST", "/api/city/land/unlock", "{}");
                var m = JsonUtility.FromJson<MutationDto>(res);
                unlock = m != null && string.IsNullOrEmpty(m.error) ? "ok" : (m != null ? m.error + " " + m.message : res);
                if (unlock == "ok") break;
                realm.FastForward(TimeSpan.FromHours(12));
                Call(realm, "POST", "/api/city/collect", "{}");
            }
            reloaded = false;
            game.Api.GetCity(c => reloaded = true, m => reloaded = true);
            yield return Wait(() => reloaded, 10f);
            game.Refresh();
            yield return Settle(60);
            Note("land unlock: " + unlock + " -> " + (game.City.grid != null ? game.City.grid.size : 0));
            View(game, CityTerrain.KeepCenter + new Vector3(0f, 0f, -10f), ZoomBands.CityDefault + 40f, 25f, 55f);
            yield return Real(2f);
            yield return Capture("184_land_" + (game.City.grid != null ? game.City.grid.size : 0));
            game.Select("RoyalCastle");
            yield return Settle(20);
            yield return Capture("185_keep_card_land");
            game.Deselect();
            // the state map: tile coordinates, 3x3 streamed chunks, jump to the capital
            bool ready = false; game.Alliance.Refresh(() => ready = true);
            yield return Wait(() => ready, 10f);
            game.WorldMap.Open(game.Alliance.View);
            yield return Settle(30);
            var v = game.WorldMap.View;
            Note("map home: focus " + v.focusX + ":" + v.focusY + " chunks " + v.chunks.Count + " objects " + v.objects.Count + " keeps " + v.nearby.Count + " markers built " + game.WorldMap.MarkersBuilt);
            View(game, WorldMapPresenter.Origin + new Vector3(0f, 0f, 4f), 60f, 30f, 40f);
            yield return Settle(30);
            game.WorldMap.Select(v.you.id);
            Note("map plates: " + game.WorldMap.PlateReport());
            yield return Capture("186_map_tiles_home");
            game.WorldMap.TypeCoords((WorldGrid.StateTiles / 2) + ":" + (WorldGrid.StateTiles / 2));
            yield return Settle(60);
            v = game.WorldMap.View;
            Note("map jump: focus " + v.focusX + ":" + v.focusY + " chunks " + string.Join(" ", v.chunks) + " objects " + v.objects.Count + " markers built " + game.WorldMap.MarkersBuilt + " pooled " + game.WorldMap.PooledMarkers);
            View(game, WorldMapPresenter.Origin, 90f, 30f, 44f);
            yield return Settle(30);
            yield return Capture("187_map_jump_coords");
            game.WorldMap.JumpHome();
            yield return Settle(60);
            Note("map back home: markers built " + game.WorldMap.MarkersBuilt + " pooled " + game.WorldMap.PooledMarkers);
            game.WorldMap.Close();
        }

        private IEnumerator WaterShots(GameBootstrap game, OfflineRealm realm)
        {
            Progress(realm, 6);
            realm.FastForward(TimeSpan.FromHours(2));
            Call(realm, "POST", "/api/city/collect", "{}");
            var city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            Note("water: keep " + city.castleLevel + " citizens " + city.citizens + " happiness " + city.happiness + " mood " + city.mood + " purse " + string.Join(" ", Array.ConvertAll(city.resources, r => r.id + "=" + (int)r.amount)));
            foreach (var b in city.buildings) if (b.kind == "Well" || b.kind == "WaterTower" || b.kind == "House") Note("water hall " + b.kind + " L" + b.level + " @" + b.x + "," + b.y);
            bool reloaded = false;
            game.Api.GetCity(c => reloaded = true, m => reloaded = true);
            yield return Wait(() => reloaded, 10f);
            game.Refresh();
            yield return Settle(30);
            CloseSplashes();
            yield return Real(4f);
            CloseSplashes();
            var wellB = Find(game.City, "Well");
            var well = wellB != null ? CityTerrain.CellCenter(wellB.x, wellB.y, wellB.width, wellB.height) : CityTerrain.KeepCenter;
            View(game, well + new Vector3(0f, 0f, 1f), 16f, 30f, 32f);
            yield return Real(1.5f);
            yield return Capture("170_well_hud_water");
            var towerB = Find(game.City, "WaterTower");
            var tower = towerB != null ? CityTerrain.CellCenter(towerB.x, towerB.y, towerB.width, towerB.height) : CityTerrain.KeepCenter;
            View(game, tower, 22f, 210f, 26f);
            yield return Real(1.5f);
            game.Hud.CityRoot.SetActive(false);
            yield return Capture("171_water_tower");
            game.Hud.CityRoot.SetActive(true);
            game.Select("RoyalCastle");
            yield return Settle(20);
            yield return Capture("172_keep_card_population");
            game.Deselect();
            // dry wells: the villagers grow thirsty and show it
            realm.Lift(city.castleLevel, 0, -1);
            realm.DrainForShots("water");
            reloaded = false;
            game.Api.GetCity(c => reloaded = true, m => reloaded = true);
            yield return Wait(() => reloaded, 10f);
            game.Refresh();
            yield return Settle(20);
            var c2 = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            Note("thirsty: happiness " + c2.happiness + " mood " + c2.mood + " bubbles " + game.Citizens.Mood);
            var keep0 = CityTerrain.KeepCenter;
            View(game, keep0 + new Vector3(0f, 0f, -12f), 24f, 20f, 30f);
            yield return Real(2.5f);
            yield return Capture("173_thirsty_villagers");
        }

        private IEnumerator GroundsShots(GameBootstrap game, OfflineRealm realm)
        {
            Progress(realm, 6);
            realm.FastForward(TimeSpan.FromHours(8));
            bool reloaded = false;
            game.Api.GetCity(c => reloaded = true, m => reloaded = true);
            yield return Wait(() => reloaded, 10f);
            game.Refresh();
            yield return Settle(30);
            CloseSplashes();
            yield return Real(5f);
            CloseSplashes();
            var decor = UnityEngine.Object.FindFirstObjectByType<CityDecor>();
            Note("decor: " + (decor != null ? decor.transform.childCount : -1) + " prop(s)");
            game.Cam.PanMin = new Vector2(-200f, -200f); game.Cam.PanMax = new Vector2(200f, 200f); game.Cam.MaxDistance = 140f; game.Cam.MinPitch = 15f;
            var keep0 = CityTerrain.KeepCenter;
            View(game, keep0 + new Vector3(0f, 0f, -2f), ZoomBands.CityDefault - 4f, 35f, 42f);
            yield return Real(1.5f);
            yield return Capture("150_city_dressed");
            bool hud = game.Hud.CityRoot.activeSelf;
            game.Hud.CityRoot.SetActive(false);
            View(game, new Vector3(CityTerrain.Center.x, 0f, 2f), 110f, 0f, 50f);
            yield return Real(1.5f);
            game.Hud.CityRoot.SetActive(false);
            yield return Capture("151_city_overview_river");
            // t92u: layout checks from straight above and at an angle, clouds out of the way
            var clouds = GameObject.Find("Clouds");
            if (clouds != null) clouds.SetActive(false);
            game.Cam.MaxPitch = 89f;
            View(game, new Vector3(CityTerrain.Center.x, 0f, CityTerrain.Center.z - 8f), 105f, 0f, 89f);
            yield return Real(1.2f);
            game.Hud.CityRoot.SetActive(false);
            yield return Capture("157_city_topdown");
            View(game, new Vector3(CityTerrain.Center.x, 0f, CityTerrain.Center.z - 4f), 75f, 35f, 38f);
            yield return Real(1.2f);
            game.Hud.CityRoot.SetActive(false);
            yield return Capture("158_city_angled");
            game.Cam.MaxPitch = 78f;
            if (clouds != null) clouds.SetActive(true);
            View(game, keep0 + new Vector3(-12f, 0f, -10f), 26f, 25f, 34f);
            yield return Real(1.5f);
            game.Hud.CityRoot.SetActive(false);
            yield return Capture("152_city_props_close");
            float rz = CityTerrain.RiverCenterZ(CityTerrain.BridgeX);
            View(game, new Vector3(CityTerrain.BridgeX, 0f, rz), 30f, 25f, 28f);
            yield return Real(1.5f);
            game.Hud.CityRoot.SetActive(false);
            yield return Capture("153_river_bridge");
            float wx = -CityRampart.Margin;
            View(game, new Vector3(wx + 6f, 0f, CityTerrain.RiverCenterZ(wx)), 30f, 60f, 26f);
            yield return Real(1.5f);
            game.Hud.CityRoot.SetActive(false);
            yield return Capture("154_river_water_gate");
            float jx = CityTerrain.Center.x - 19f;
            View(game, new Vector3(jx, 0f, CityTerrain.RiverCenterZ(jx) + 2f), 20f, -30f, 30f);
            yield return Real(1.2f);
            game.Hud.CityRoot.SetActive(false);
            yield return Capture("155_river_jetty");
            yield return Real(1.0f);
            game.Hud.CityRoot.SetActive(false);
            yield return Capture("155b_river_jetty_later");
            float fx = CityTerrain.Center.x + 23f;
            View(game, new Vector3(fx, 0f, CityTerrain.RiverCenterZ(fx)), 24f, 200f, 30f);
            yield return Real(1.2f);
            game.Hud.CityRoot.SetActive(false);
            yield return Capture("156_river_footbridge");
            game.Hud.CityRoot.SetActive(hud);
        }

        /// <summary>t88u: the unique Blender halls in lineups of four, wide and close, with their idle parts counted.</summary>
        private IEnumerator HallShots(GameBootstrap game)
        {
            var rows = new[]
            {
                new[] { "Academy", "Hospital", "Tavern", "Warehouse" },
                new[] { "Marketplace", "Embassy", "Watchtower", "TradeCenter" },
                new[] { "ArcheryRange", "CavalryStables", "TrainingGrounds", "HeroHall" },
                new[] { "AllianceCenter", "Prison", "DefensiveTowers", "Treasury" },
            };
            game.Cam.PanMin = new Vector2(-200f, -200f); game.Cam.PanMax = new Vector2(200f, 200f); game.Cam.MaxDistance = 120f; game.Cam.MinPitch = 20f;
            game.Hud.CityRoot.SetActive(false);
            for (int r = 0; r <= rows.Length; r++)
            {
                var lineup = new GameObject("Hall lineup").transform;
                if (r == rows.Length)
                {
                    // the city wall with its gatehouse
                    var wd = BuildingCatalog.Get(BuildingId.CityWalls);
                    BuildingVisuals.Create(lineup, "lineupwall", "CityWalls", 12, L(6), L(1), wd.Width, wd.Height, true);
                    View(game, CityTerrain.CellCenter(L(6), L(1), wd.Width, wd.Height) + new Vector3(0f, 0f, 1f), 30f, 0f, 26f);
                    yield return Settle(40);
                    Note("walls: " + lineup.GetComponentsInChildren<Spinner>().Length + " moving part(s)");
                    game.Hud.CityRoot.SetActive(false);
                    yield return Capture("144_hall_walls_gate");
                    UnityEngine.Object.Destroy(lineup.gameObject);
                    break;
                }
                for (int i = 0; i < 4; i++)
                {
                    var kind = rows[r][i];
                    var def = BuildingCatalog.Get((BuildingId)Enum.Parse(typeof(BuildingId), kind));
                    BuildingVisuals.Create(lineup, "lineup" + r + i, kind, 3, L(i * 6), L(1), def.Width, def.Height, true);
                }
                View(game, CityTerrain.CellCenter(L(9), L(1), 4, 4) + new Vector3(0f, 0f, 2f), 46f, 0f, 34f);
                yield return Settle(40);
                Note("hall row " + r + ": " + lineup.GetComponentsInChildren<Spinner>().Length + " moving part(s)");
                game.Hud.CityRoot.SetActive(false);
                yield return Capture("14" + r + "_halls_row_" + r);
                View(game, CityTerrain.CellCenter(L(1), L(1), 3, 3) + new Vector3(0f, 0f, 1f), 26f, 0f, 30f);
                yield return Settle(30);
                game.Hud.CityRoot.SetActive(false);
                yield return Capture("14" + r + "b_halls_close_" + r);
                UnityEngine.Object.Destroy(lineup.gameObject);
                yield return null;
            }
            game.Hud.CityRoot.SetActive(true);
        }

        /// <summary>t87u part 2 (d): nameplates and shield domes, a bandit camp with its level badge, a march line with its column.</summary>
        private IEnumerator MapShots(GameBootstrap game, OfflineRealm realm)
        {
            CloseSplashes();
            // soldiers at home for the march: a real drill order, then the realm clock runs it out
            Note("train: " + Call(realm, "POST", "/api/field/train", "{\"unitId\":\"swordsman\",\"count\":24,\"tier\":1}").Substring(0, 60));
            realm.FastForward(TimeSpan.FromHours(3));
            Note("train archers: " + Call(realm, "POST", "/api/field/train", "{\"unitId\":\"archer\",\"count\":12,\"tier\":1}").Substring(0, 60));
            realm.FastForward(TimeSpan.FromHours(3));
            game.Refresh();
            yield return Settle(20);
            CloseSplashes();
            bool f = false; game.Field.Refresh(() => f = true);
            yield return Wait(() => f, 10f);
            bool ready = false; game.Alliance.Refresh(() => ready = true);
            yield return Wait(() => ready, 10f);
            game.WorldMap.Open(game.Alliance.View);
            yield return Settle(30);
            var v = game.WorldMap.View;
            int shielded = 0; foreach (var c in v.nearby) if (c.shielded) shielded++;
            Note("map: " + v.nearby.Count + " keeps, " + shielded + " shielded, you shielded=" + v.you.shielded + ", camps " + (game.Field.Data?.npcs?.Length ?? 0));
            View(game, WorldMapPresenter.Origin + new Vector3(0f, 0f, 4f), 75f, 44f, 30f);
            yield return Settle(40);
            yield return Capture("120_map_plates_shields");
            NpcDto camp = null;
            if (game.Field.Data?.npcs != null) foreach (var n in game.Field.Data.npcs) if (!n.defeated) { camp = n; break; }
            if (camp == null) { Note("no open bandit camp"); game.WorldMap.Close(); yield break; }
            game.WorldMap.Select("camp:" + camp.id);
            View(game, game.WorldMap.Spot("camp:" + camp.id), 46f, 42f, 30f);
            yield return Settle(40);
            yield return Capture("121_map_bandit_camp");
            bool marched = false; game.Field.March(camp.id, () => marched = true);
            yield return Wait(() => marched, 10f);
            Note("field march: " + (game.Field.Data != null && game.Field.Data.hasMarch) + " " + (game.Field.Data != null && game.Field.Data.hasMarch ? game.Field.Data.march.departsAt + " → " + game.Field.Data.march.arrivesAt : ""));
            game.WorldMap.RefreshColumns();
            Note("map columns: " + game.WorldMap.ColumnCount);
            yield return Real(1f);
            game.WorldMap.ColumnsAt(0.45f);
            var mid = Vector3.Lerp(game.WorldMap.Spot(v.you.id), game.WorldMap.Spot("camp:" + camp.id), 0.45f);
            View(game, mid, 52f, 42f, 30f);
            yield return Settle(40);
            yield return Capture("122_map_march_line");
            game.WorldMap.Close();
            yield return Settle(5);
            // t87u part 2 (f): the same march arrives; the replay shows the charge dust, arrow arcs and the fallen
            var fm = game.Field.Data != null && game.Field.Data.hasMarch ? game.Field.Data.march : null;
            if (fm == null) yield break;
            double travel = (DateTime.Parse(fm.arrivesAt).ToUniversalTime() - DateTime.Parse(fm.departsAt).ToUniversalTime()).TotalSeconds;
            realm.FastForward(TimeSpan.FromSeconds(travel + 2));
            game.Field.Open();
            yield return Wait(() => game.Field.Data != null, 10f);
            bool refreshed = false; game.Field.Refresh(() => refreshed = true);
            yield return Wait(() => refreshed, 10f);
            if (!game.Field.Data.hasReport) { Note("no battle report"); yield break; }
            bool done = false;
            game.Field.WatchReport(() => done = true);
            yield return new WaitForSeconds(0.7f);
            yield return Capture("130_battle_charge_dust");
            yield return new WaitForSeconds(1.6f);
            yield return Capture("131_battle_arrows");
            yield return new WaitForSeconds(1.0f);
            yield return Capture("131b_battle_arrows");
            yield return new WaitForSeconds(2.2f);
            yield return Capture("132_battle_falls");
            yield return Wait(() => done, 60f);
            yield return Capture("133_battle_result");
            game.Field.ClearBattle();
            game.Field.Close();
        }

        private IEnumerator ContinentShots(GameBootstrap game, OfflineRealm realm)
        {
            var w = realm.ShotsWorld;
            var me = w != null ? w.castles.Find(c => !c.bot) : null;
            if (me == null) { Note("continent shots: no keep"); yield break; }
            int homeX = me.x, homeY = me.y;
            foreach (var id in Continents.All)
            {
                var centre = Continents.Centre(Continents.Index(id));
                // a bot keep a little way from the continent's heart, so the board shows land around it
                WorldCastle other = null; double best = double.MaxValue;
                foreach (var c in w.castles)
                {
                    if (!c.bot || Continents.At(c.x, c.y) != id) continue;
                    double d = Math.Abs(Math.Sqrt((c.x - centre.x) * (c.x - centre.x) + (c.y - centre.y) * (c.y - centre.y)) - 24);
                    if (d < best) { best = d; other = c; }
                }
                if (other == null) continue;
                int ox = other.x, oy = other.y;
                other.x = me.x; other.y = me.y; me.x = ox; me.y = oy;
                bool done = false;
                game.Alliance.Refresh(() => done = true);
                yield return Wait(() => done, 10f);
                game.WorldMap.Open(game.Alliance.View);
                game.Cam.Pitch = 40f;
                game.Cam.FocusOn(WorldMapPresenter.Origin + new Vector3(0f, 0f, 8f), 120f);
                game.Cam.Snap();
                yield return Settle(60);
                Note("continent " + id + ": keep at " + me.x + "," + me.y + " (" + Continents.At(me.x, me.y) + "), " + game.WorldMap.View.nearby.Count + " keeps and " + game.WorldMap.View.nodes.Count + " sites drawn");
                CloseSplashes();
                yield return Settle(3);
                yield return Capture("21b_continent_" + id);
                // t88u: closer, to show the continent's own ground and props
                game.Cam.Pitch = 32f;
                game.Cam.FocusOn(WorldMapPresenter.Origin + new Vector3(14f, 0f, 30f), 62f);
                game.Cam.Snap();
                yield return Settle(10);
                CloseSplashes();
                yield return Capture("21c_continent_" + id + "_close");
                if (id == Continents.All[0])
                {
                    game.Cam.Pitch = 52f;
                    game.Cam.FocusOn(WorldMapPresenter.Origin + new Vector3(0f, 0f, 30f), 250f);
                    game.Cam.Snap();
                    yield return Settle(10);
                    CloseSplashes();
                    yield return Capture("21d_state_board_wide");
                }
                game.WorldMap.Close();
                yield return Settle(5);
                // and back home again
                me.x = homeX; me.y = homeY;
                other.x = ox; other.y = oy;
            }
            bool back = false;
            game.Alliance.Refresh(() => back = true);
            yield return Wait(() => back, 10f);
        }

        private IEnumerator GatherShots(GameBootstrap game, OfflineRealm realm)
        {
            var wv = JsonUtility.FromJson<WorldReply>(Call(realm, "GET", "/api/world", null)).world;
            Note("sites near the keep: " + wv.nodes.Count + " (" + string.Join(", ", wv.nodes.GetRange(0, Math.Min(6, wv.nodes.Count)).ConvertAll(n => WorldDesk.NodeLabel(n.kind, n.level) + " " + n.amount + " @" + n.distance)) + ")");
            var site = wv.nodes.Find(n => n.kind == "lumber" && !n.occupied && n.amount > 0) ?? wv.nodes[0];
            bool ready = false;
            game.Alliance.Refresh(() => ready = true);
            yield return Wait(() => ready, 10f);
            game.WorldMap.Open(game.Alliance.View);
            yield return Settle(20);
            game.WorldMap.Select(site.id);
            game.WorldMap.FocusCastle(site.id, 80f);
            game.Cam.Pitch = 40f;
            game.Cam.Snap();
            yield return Settle(40);
            yield return Capture("21b_map_resource_sites");
            game.WorldMap.Close();
            yield return Settle(5);

            var pick = AlliancePanel.Pick(wv.home, 16);
            var sent = JsonUtility.FromJson<WorldReply>(Call(realm, "POST", "/api/world", JsonUtility.ToJson(new WorldRequest { action = "gather", targetId = site.id, troops = pick })));
            Note("gather: " + (string.IsNullOrEmpty(sent.error) ? "ok " : "ERROR " + sent.error + " ") + sent.message);
            if (!string.IsNullOrEmpty(sent.error) || sent.world.gathers.Count == 0) yield break;
            var g = sent.world.gathers[0];
            Note("column " + g.count + " soldiers, carry " + g.capacity + ", out " + (g.arrivesAt - g.departsAt) + " s");
            realm.FastForward(TimeSpan.FromSeconds((g.arrivesAt - g.departsAt) * 0.5));
            ready = false;
            game.Alliance.Refresh(() => ready = true);
            yield return Wait(() => ready, 10f);
            game.WorldMap.Open(game.Alliance.View);
            yield return Settle(10);
            game.WorldMap.ColumnsAt(0.5f);
            game.WorldMap.Select(site.id);
            var you = game.WorldMap.View.you.id;
            var mid = Vector3.Lerp(game.WorldMap.Spot(you), game.WorldMap.Spot(site.id), 0.5f);
            View(game, mid, 46f, 36f, 58f);
            yield return Settle(40);
            yield return Capture("21c_gather_march");
            game.WorldMap.Close();
            yield return Settle(5);

            realm.FastForward(TimeSpan.FromSeconds((g.arrivesAt - g.departsAt) * 0.5 + 40));
            ready = false;
            game.Alliance.Refresh(() => ready = true);
            yield return Wait(() => ready, 10f);
            var at = game.Alliance.View.gathers.Count > 0 ? game.Alliance.View.gathers[0] : null;
            Note("at the site: " + (at != null ? at.phase + " " + at.cargo + "/" + at.capacity + ", done in " + (at.gatherEndsAt - at.arrivesAt) + " s" : "none"));
            game.WorldMap.Open(game.Alliance.View);
            yield return Settle(10);
            game.WorldMap.Select(site.id);
            game.WorldMap.FocusCastle(site.id, 50f);
            game.Cam.Pitch = 36f;
            game.Cam.Snap();
            yield return Settle(40);
            yield return Capture("21d_gathering");
            game.WorldMap.Close();
            yield return Settle(5);

            // the column walks home and the cargo lands in the stores
            var before = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            realm.FastForward(TimeSpan.FromHours(2));
            Call(realm, "GET", "/api/world", null);
            var after = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            decimal Lumber(CityPayloadDto c) { foreach (var r in c.resources) if (r.id == "lumber") return (decimal)r.amount; return 0m; }
            Note("lumber " + Lumber(before) + " -> " + Lumber(after) + " (includes 2 h of mill output)");
        }

        // ---------------- t74u: starter quests, speed-ups, shop, chat ----------------

        /// <summary>The first starter quests as a new lord plays them: repair the keep, CLAIM on the HUD tracker, place a
        /// farm, spend the oath's speed-up on the real build timer, then the daily reward and the shop. Every step goes
        /// through the same routes the buttons use.</summary>
        private IEnumerator StarterShots(GameBootstrap game, OfflineRealm realm)
        {
            var city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            var keep = Find(city, "RoyalCastle");
            Mut(realm, "/api/city/buildings/" + keep.id + "/upgrade", "{}", city);
            realm.FastForward(TimeSpan.FromMinutes(1));
            game.Refresh();
            yield return Settle(30);
            game.Tracker.Refresh(true);
            yield return Wait(() => game.Tracker.Current != null && game.Tracker.Current.done, 10f);
            Note("tracker: " + (game.Tracker.Current != null ? game.Tracker.Current.stepId + " done=" + game.Tracker.Current.done : "none"));
            var keep0 = CityTerrain.KeepCenter;
            View(game, keep0 + new Vector3(1f, 0f, 3f), ZoomBands.CityDefault - 4f, 35f, 50f);
            yield return Settle(30);
            yield return Capture("30_quest_tracker_claim");
            bool done = false;
            game.Tracker.Claim(() => done = true);
            yield return Wait(() => done, 10f);
            yield return Settle(20);
            Note("after claim: " + (game.Tracker.Current != null ? game.Tracker.Current.stepId + " " + game.Tracker.Current.value + "/" + game.Tracker.Current.target : "none"));

            city = JsonUtility.FromJson<CityPayloadDto>(Call(realm, "GET", "/api/city", null));
            Mut(realm, "/api/city/buildings", "{\"buildingId\":\"Farm\",\"x\":6,\"y\":6}", city);
            game.Refresh();
            yield return Settle(20);
            game.Shop.View = null;
            game.Shop.Open("ITEMS");
            yield return Wait(() => game.Shop.View != null, 10f);
            yield return Settle(15);
            Note("items: build " + game.Shop.View.buildLabel + " " + game.Shop.View.buildSecondsLeft + " s, " + game.Shop.View.items.Count + " item kind(s)");
            yield return Capture("31_speedup_items");
            done = false;
            game.Shop.Act(new DeskRequest { action = "use_item", itemId = "speed_build_5m", target = "build", count = 1 }, "The masons hurry.");
            yield return Settle(30);
            Note("after speed-up: build " + game.Shop.View.buildSecondsLeft + " s left");
            yield return Capture("32_speedup_used");

            game.Shop.Open("DAILY");
            yield return Settle(15);
            yield return Capture("33_shop_daily_before");
            game.Shop.Act(new DeskRequest { action = "claim_login" }, "Today's reward is in your stores.");
            yield return Settle(30);
            Note("gold after login: " + game.Shop.View.gold);
            yield return Capture("34_shop_daily_claimed");
            game.Shop.Open("SHOP");
            yield return Settle(15);
            yield return Capture("35_shop");
            game.Shop.Act(new DeskRequest { action = "buy", offerId = "crate_food", count = 1 }, "Bought.");
            yield return Settle(30);
            Note("gold after crate: " + game.Shop.View.gold);
            yield return Capture("35b_shop_bought");
            game.Shop.Open("GOLD");
            yield return Settle(15);
            yield return Capture("36_shop_gold_packs");
            game.Shop.Close();
            game.Refresh();
            yield return Settle(30);
            game.Tracker.Refresh(true);
            yield return Settle(30);
            Note("tracker now: " + (game.Tracker.Current != null ? game.Tracker.Current.stepId + " " + game.Tracker.Current.value + "/" + game.Tracker.Current.target : "none"));
            yield return Capture("37_quest_tracker_farm_done");

            game.Chat.View = null;
            game.Chat.Open("KINGDOM");
            yield return Wait(() => game.Chat.View != null, 10f);
            yield return Settle(15);
            yield return Capture("38_chat_locked");
            game.Chat.Close();
        }

        /// <summary>The three chat channels and the players list, at keep 4+ (the shots' lord is days in by now).</summary>
        private IEnumerator ChatShots(GameBootstrap game, OfflineRealm realm)
        {
            var map = JsonUtility.FromJson<WorldReply>(Call(realm, "GET", "/api/world", null)).world;
            Note("chat unlocked=" + map.chatUnlocked + " at keep " + map.you.keepLevel);
            var open = map.alliances.Find(a => a.open);
            if (!map.inAlliance && open != null) Note("join: " + World(realm, "{\"action\":\"join_alliance\",\"allianceId\":\"" + open.id + "\"}"));
            var bot = map.nearby.Find(c => c.bot);
            // chat lines carry the realm clock, so the capture moves the clock itself between lines (rate limit: 1 per 2 s)
            var baseClock = realm.Clock;
            var shift = TimeSpan.Zero;
            realm.Clock = () => baseClock() + shift;
            shift += TimeSpan.FromHours(3);
            Call(realm, "GET", "/api/world", null); // bot lords take their turns: kingdom and alliance chatter
            Note("kingdom: " + World(realm, "{\"action\":\"chat\",\"kind\":\"kingdom\",\"text\":\"Aamir of the east road. Trading lumber for stone, whisper me.\"}"));
            shift += TimeSpan.FromSeconds(5);
            Note("alliance: " + World(realm, "{\"action\":\"chat\",\"kind\":\"alliance\",\"text\":\"Holding the east road, send word if raiders cross the river.\"}"));
            shift += TimeSpan.FromSeconds(5);
            Note("private: " + World(realm, "{\"action\":\"chat\",\"kind\":\"private\",\"targetId\":\"" + bot.id + "\",\"text\":\"Well met, neighbour. Shall we keep the road between us peaceful?\"}"));
            shift += TimeSpan.FromSeconds(5);
            Note("filtered: " + World(realm, "{\"action\":\"chat\",\"kind\":\"kingdom\",\"text\":\"Whoever burned my farm is a bastard.\"}"));
            shift += TimeSpan.FromMinutes(12); // the bot answers the private words on its next turn
            game.Chat.View = null;
            game.Chat.Open("KINGDOM");
            yield return Wait(() => game.Chat.View != null, 10f);
            yield return Settle(20);
            yield return Capture("39_chat_kingdom");
            game.Chat.Open("ALLIANCE");
            yield return Settle(20);
            yield return Capture("40_chat_alliance");
            game.Chat.DmWith = "";
            game.Chat.Open("PRIVATE");
            yield return Settle(15);
            yield return Capture("41_chat_private_list");
            game.Chat.OpenPrivate(bot.id, bot.lord);
            yield return Settle(20);
            Note("dm thread: " + game.Chat.View.privateChat.Count + " line(s)");
            yield return Capture("42_chat_private");
            game.Chat.ProfileId = bot.id;
            game.Chat.Open("PLAYERS");
            yield return Settle(20);
            yield return Capture("43_chat_players_profile");
            game.Chat.Close();
            yield return Settle(5);
        }

        private string World(OfflineRealm realm, string body)
        {
            var reply = JsonUtility.FromJson<WorldReply>(Call(realm, "POST", "/api/world", body));
            return string.IsNullOrEmpty(reply.error) ? "ok " + reply.message : "ERROR " + reply.error + " " + reply.message;
        }

        private string Desk(OfflineRealm realm, string body)
        {
            var reply = JsonUtility.FromJson<DeskReply>(Call(realm, "POST", "/api/progress", body));
            if (reply == null) return "no reply";
            if (!string.IsNullOrEmpty(reply.error)) return reply.error + ": " + reply.message;
            return "ok" + (reply.newHeroes != null && reply.newHeroes.Count > 0 ? " " + string.Join(", ", reply.newHeroes.ConvertAll(h => h.rarity + " " + h.name)) : "");
        }

        private static bool Producer(string kind) => kind == "Farm" || kind == "GoldMine" || kind == "LumberMill" || kind == "StoneQuarry" || kind == "Warehouse" || kind == "IronMine";

        /// <summary>
        /// M10c: the plan was drawn on the old 24-tile grid; its spot is moved into the 128 frame (CityGrid.FromLegacy),
        /// and when the bigger spec footprint does not fit there the nearest free plot is used.
        /// </summary>
        private CityPayloadDto PlacePlan(OfflineRealm realm, string kind, int legacyX, int legacyY, CityPayloadDto city)
        {
            int before = city.buildings != null ? city.buildings.Length : 0;
            var next = Mut(realm, "/api/city/buildings", "{\"buildingId\":\"" + kind + "\",\"x\":" + CityGrid.FromLegacy(legacyX) + ",\"y\":" + CityGrid.FromLegacy(legacyY) + "}", city);
            if (next.buildings != null && next.buildings.Length > before) return next;
            if (!KingGuide.FreeCell(city, kind, out int fx, out int fy)) return city;
            return Mut(realm, "/api/city/buildings", "{\"buildingId\":\"" + kind + "\",\"x\":" + fx + ",\"y\":" + fy + "}", city);
        }

        /// <summary>A lineup / showcase tile: old row-1 cells moved inside the 128 frame's land.</summary>
        private static int L(int v) => CityGrid.Offset(CityGrid.StartSize) + v;

        private CityPayloadDto Mut(OfflineRealm realm, string path, string body, CityPayloadDto fallback)
        {
            var text = Call(realm, "POST", path, body);
            var m = JsonUtility.FromJson<MutationDto>(text);
            if (m != null && string.IsNullOrEmpty(m.error) && m.city != null && m.city.buildings != null) return m.city;
            return fallback;
        }

        private static string Call(OfflineRealm realm, string method, string path, string body)
        {
            return realm.Handle(method, path, body, null);
        }

        private static BuildingDto Find(CityPayloadDto city, string kind)
        {
            if (city.buildings == null) return null;
            foreach (var b in city.buildings) if (b.kind == kind) return b;
            return null;
        }

        private static BuildOptionDto Option(CityPayloadDto city, string kind)
        {
            if (city.buildOptions == null) return null;
            foreach (var o in city.buildOptions) if (o.kind == kind) return o;
            return null;
        }
    }
}
