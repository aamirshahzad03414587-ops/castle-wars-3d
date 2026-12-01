using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Terrain = CastleWars.Simulation.Terrain;

namespace CastleWars.Client
{
    /// <summary>
    /// The region around the city: a hex board built from KayKit tiles, the home keep, enemy camps with their
    /// real garrison counts, a marching column that walks at the speed the realm reported, and a battle replay
    /// that plays the realm's round-by-round report with real attack, hit and death animations.
    /// The view never decides who wins: the winner, damage and losses come from BattleResolver's report.
    /// </summary>
    public sealed class FieldPresenter : MonoBehaviour
    {
        // calmer, less saturated ground colours for the region board (multiplied onto the kit atlas)
        // multiplied onto the Poly Haven grass photo, so they stay close to white
        private static readonly Color MeadowTint = new Color(0.86f, 1.00f, 0.80f);
        private static readonly Color GrassTint = new Color(0.94f, 1.00f, 0.84f);
        private static readonly Color HeathTint = new Color(1.00f, 0.90f, 0.70f);
        private static readonly Color ForestTint = new Color(0.70f, 0.84f, 0.64f);
        private static readonly Color RoadTint = new Color(0.70f, 0.56f, 0.40f);
        private static readonly Color WaterTint = new Color(0.62f, 0.74f, 0.80f);
        private static readonly Color DecoTint = new Color(0.80f, 0.86f, 0.78f);
        public static readonly Vector3 RegionOrigin = new Vector3(560f, 0f, 60f);
        public const float TileScale = 3f;
        public const float UnitsPerField = 2.4f;
        public const float SoldierHeight = 1.55f;
        private const int BoardRadius = 9;

        private float _cityMaxDistance = 85f, _cityMinPitch = 42f, _cityYaw;
        public const float FieldStartDistance = 88f, FieldMaxDistance = 100f;
        /// <summary>Raised by GO TO BARRACKS when there is nobody to march with.</summary>
        public event Action GoToBarracks;
        public bool IsOpen { get; private set; }
        public bool Playing => _playing;
        public FieldDto Data => _field;
        public event Action Closed;

        private CityApi _api;
        private StrategyCamera _camera;
        private CityHud _hud;
        private FieldDto _field;
        private Transform _board;
        private Transform _sites;
        private Transform _squad;
        private Transform _battle;
        private Transform _trail;
        private readonly List<CharacterRig> _marchers = new List<CharacterRig>();
        private RectTransform _panel;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _body;
        private TextMeshProUGUI _log;
        private RectTransform _actions;
        private DateTime _serverNow;
        private DateTime _receivedAt;
        private float _nextPoll;
        private bool _playing;
        private string _watchedReport = "";
        private string _sitesSignature = "";
        private Vector2 _cityPanMin, _cityPanMax;
        private float _cityPitch;

        public void Bind(CityApi api, StrategyCamera camera, CityHud hud)
        {
            _api = api;
            _camera = camera;
            _hud = hud;
            BuildBoard();
            BuildPanel();
        }

        // ---------------- open / close ----------------

        public void Open()
        {
            GameAudio.DuckAmbience(true);
            IsOpen = true;
            _cityPanMin = _camera.PanMin;
            _cityPanMax = _camera.PanMax;
            _cityPitch = _camera.Pitch;
            _cityMaxDistance = _camera.MaxDistance; _cityMinPitch = _camera.MinPitch;
            _cityYaw = _camera.Yaw;
            // t86u: open framed on the island (the panel covers the right third, so the island sits left of centre),
            // zoom and pan clamped to the island, and the sea fades into haze instead of ending at a hard edge
            var c = BoardCenter();
            _camera.MaxDistance = FieldMaxDistance; _camera.MinPitch = 38f;
            _camera.PanMin = new Vector2(c.x - 8f, c.z - 22f);
            _camera.PanMax = new Vector2(c.x + 30f, c.z + 18f);
            _camera.Pitch = 52f; _camera.Yaw = 0f;
            _camera.FocusOn(c + new Vector3(13f, 0f, -6f), FieldStartDistance);
            DayNightCycle.FogRange = new Vector2(120f, 320f);
            _camera.Snap();
            if (_hud != null && _hud.CityRoot != null) _hud.CityRoot.SetActive(false);
            ShowBoard(true);
            _panel.gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            GameAudio.DuckAmbience(false);
            if (_playing) return;
            IsOpen = false;
            _panel.gameObject.SetActive(false);
            ShowBoard(false);
            _camera.PanMin = _cityPanMin;
            _camera.PanMax = _cityPanMax;
            _camera.Pitch = _cityPitch;
            _camera.MaxDistance = _cityMaxDistance; _camera.MinPitch = _cityMinPitch; _camera.Yaw = _cityYaw;
            DayNightCycle.FogRange = DayNightCycle.CityFog;
            if (_hud != null && _hud.CityRoot != null) _hud.CityRoot.SetActive(true);
            _camera.Snap();
            Closed?.Invoke();
        }

        public void Refresh(Action done = null)
        {
            if (_api == null || string.IsNullOrEmpty(_api.AccessToken)) return;
            _api.Field(f => { Apply(f); done?.Invoke(); }, message => { Log(message); done?.Invoke(); });
        }

        // ---------------- actions ----------------

        public void Train(string unitId, int count, Action done = null)
        {
            _api.Train(unitId, count, 1, "train-" + Guid.NewGuid().ToString("N"), f =>
            {
                Apply(f);
                Log("Drill sergeants take " + count + " recruits for " + UnitName(unitId) + ".");
                done?.Invoke();
            }, m => { Log(m); done?.Invoke(); });
        }

        public void Appoint(Action done = null)
        {
            _api.Appoint("a stern warden who guards the ruined gate", "appoint-" + Guid.NewGuid().ToString("N"), f =>
            {
                Apply(f);
                Log("A commander answers the banner: " + f.commander.name + ".");
                done?.Invoke();
            }, m => { Log(m); done?.Invoke(); });
        }

        public void March(string npcId, Action done = null)
        {
            if (_field == null || _field.troops == null || _field.troops.Length == 0)
            {
                Toast("Train soldiers first: nobody is in the barracks.");
                done?.Invoke();
                return;
            }
            var best = _field.troops[0];
            foreach (var t in _field.troops) if (t.count > best.count) best = t;
            var body = "{\"npcId\":\"" + npcId + "\",\"stacks\":[";
            for (int i = 0; i < _field.troops.Length; i++)
            {
                var t = _field.troops[i];
                if (i > 0) body += ",";
                body += "{\"unitId\":\"" + t.unitId + "\",\"tier\":" + t.tier + ",\"count\":" + t.count + "}";
            }
            body += "]}";
            _api.MarchRaw(body, "march-" + Guid.NewGuid().ToString("N"), f =>
            {
                Apply(f);
                GameAudio.Play(Sfx.March);
                Log("The column marches on " + f.march.npcName + ".");
                done?.Invoke();
            }, m => { Log(m); done?.Invoke(); });
        }

        public void WatchReport(Action done = null)
        {
            if (_field == null || !_field.hasReport || _playing) { done?.Invoke(); return; }
            StartCoroutine(PlayReport(_field.reportJson, done));
        }

        // ---------------- loop ----------------

        private void Update()
        {
            if (_field == null || _playing) return;
            MoveSquad();
            if (!IsOpen) return;
            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + (SomethingDue() ? 1.5f : 6f);
            Refresh();
        }

        private DateTime Now => _serverNow + (DateTime.UtcNow - _receivedAt);

        private void MoveSquad()
        {
            if (!_field.hasMarch || _squad == null || !_squad.gameObject.activeSelf) return;
            var npc = Find(_field.march.npcId);
            if (npc == null) return;
            if (!TryTime(_field.march.departsAt, out var depart) || !TryTime(_field.march.arrivesAt, out var arrive)) return;
            double span = (arrive - depart).TotalSeconds;
            float t = span <= 0.01 ? 1f : Mathf.Clamp01((float)((Now - depart).TotalSeconds / span));
            PlaceSquad(t, npc);
        }

        public void PlaceSquad(float t, NpcDto npc)
        {
            var from = Gate(HomeWorld(), CampWorld(npc));
            var to = Gate(CampWorld(npc), HomeWorld());
            var pos = Vector3.Lerp(from, to, t);
            var dir = (to - from);
            dir.y = 0f;
            _squad.position = pos;
            if (dir.sqrMagnitude > 0.01f) _squad.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        private bool SomethingDue()
        {
            if (_field.hasMarch && TryTime(_field.march.arrivesAt, out var arrive) && Now >= arrive) return true;
            if (_field.training == null) return false;
            foreach (var o in _field.training) if (TryTime(o.finishesAt, out var f) && Now >= f) return true;
            return false;
        }

        private void Apply(FieldDto field)
        {
            if (field == null) return;
            bool hadMarch = _field != null && _field.hasMarch;
            _field = field;
            if (TryTime(field.serverNow, out var server))
            {
                _serverNow = server;
                _receivedAt = DateTime.UtcNow;
            }
            RebuildSites();
            if (field.hasMarch) ShowSquad(field.march);
            else HideSquad();
            UpdatePanel();
            if (hadMarch && !field.hasMarch && field.hasReport && field.reportJson != _watchedReport && IsOpen) Log("Your column has reached the camp. Press WATCH BATTLE.");
        }

        // ---------------- board ----------------

        private Vector3 BoardCenter() => RegionOrigin + new Vector3(4f, 0f, 8f) * UnitsPerField;

        public Vector3 HomeWorld() => Snap(RegionOrigin);
        public Vector3 CampWorld(NpcDto npc) => Snap(RegionOrigin + new Vector3(npc.x, 0f, npc.y) * UnitsPerField);
        public Vector3 BattleSpot(NpcDto npc) => Gate(CampWorld(npc), HomeWorld());

        private static Vector3 Gate(Vector3 site, Vector3 toward)
        {
            var d = toward - site;
            d.y = 0f;
            return site + d.normalized * TileScale * 2.4f;
        }

        private static float HexW => 2f * TileScale;
        private static float HexDz => 1.7320508f * TileScale;

        private static Vector3 HexToWorld(Vector3 center, int q, int r)
        {
            return center + new Vector3(HexW * (q + r * 0.5f), 0f, HexDz * r);
        }

        private Vector3 Snap(Vector3 world)
        {
            var c = BoardCenter();
            float r = (world.z - c.z) / HexDz;
            float q = (world.x - c.x) / HexW - r * 0.5f;
            int rq = Mathf.RoundToInt(q), rr = Mathf.RoundToInt(r);
            return HexToWorld(c, rq, rr);
        }

        private static int HexDistance(int q, int r) => (Mathf.Abs(q) + Mathf.Abs(r) + Mathf.Abs(q + r)) / 2;

        private static float Noise(int q, int r, int salt)
        {
            uint h = (uint)(q * 73856093 ^ r * 19349663 ^ salt * 83492791);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xffff) / 65535f;
        }

        private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a; ab.y = 0f;
            var ap = p - a; ap.y = 0f;
            float t = ab.sqrMagnitude < 0.001f ? 0f : Mathf.Clamp01(Vector3.Dot(ap, ab) / ab.sqrMagnitude);
            var closest = a + ab * t;
            closest.y = p.y;
            return Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(closest.x, 0f, closest.z));
        }

        private void BuildBoard()
        {
            _board = new GameObject("Region board").transform;
            _sites = new GameObject("Region sites").transform;
            _trail = new GameObject("March trail").transform;
            var center = BoardCenter();
            var home = HomeWorld();
            var camps = new List<Vector3>();
            foreach (var c in NpcCamps.ForNewCity()) camps.Add(Snap(RegionOrigin + new Vector3(c.X, 0f, c.Y) * UnitsPerField));
            var flavours = new List<Terrain>();
            foreach (var c in NpcCamps.ForNewCity()) flavours.Add(c.Terrain);

            // t86u: textured hex prisms (grass, trail, rock, sand) instead of the KayKit hex_grass tiles whose lime tops read as yellow
            var hexes = new HexBoardMesh(HexW);
            var side = GroundMesh.Ground("rocky_trail_diff_1k", new Color(0.58f, 0.50f, 0.42f));
            var rock = GroundMesh.Ground("rocky_trail_diff_1k", new Color(0.80f, 0.78f, 0.74f));
            var sand = GroundMesh.Ground("rocky_trail_diff_1k", new Color(1.00f, 0.90f, 0.70f));
            var road = GroundMesh.Ground("rocky_trail_diff_1k", new Color(0.92f, 0.84f, 0.72f));
            System.Func<int, int, bool> isWater = (q, r) => { int dd = HexDistance(q, r); return dd >= BoardRadius || (dd == BoardRadius - 1 && Noise(q, r, 1) < 0.45f); };
            for (int q = -BoardRadius; q <= BoardRadius; q++)
            {
                for (int r = -BoardRadius; r <= BoardRadius; r++)
                {
                    int d = HexDistance(q, r);
                    if (d > BoardRadius) continue;
                    var pos = HexToWorld(center, q, r);
                    if (isWater(q, r))
                    {
                        // a sandy shelf under the shallows
                        hexes.Prism(pos + Vector3.down * 1.9f, -5f, sand, side, GroundMesh.DirtTile, 0.1f);
                        if (Noise(q, r, 9) < 0.18f) ArtLibrary.Spawn(Noise(q, r, 10) < 0.5f ? "Nature/waterlily_A" : "Nature/waterplant_B", _board, pos + new Vector3(0f, -0.9f, 0f), TileScale, Noise(q, r, 11) * 360f);
                        continue;
                    }
                    bool shore = isWater(q + 1, r) || isWater(q - 1, r) || isWater(q, r + 1) || isWater(q, r - 1) || isWater(q + 1, r - 1) || isWater(q - 1, r + 1);
                    // keep the home, the camps, the roads and the battle grounds clear
                    float clear = Vector3.Distance(Flat(pos), Flat(home));
                    bool reserved = clear < HexW * 1.6f;
                    bool isRoad = false;
                    float nearest = float.MaxValue;
                    int nearestCamp = -1;
                    for (int i = 0; i < camps.Count; i++)
                    {
                        float dc = Vector3.Distance(Flat(pos), Flat(camps[i]));
                        if (dc < nearest) { nearest = dc; nearestCamp = i; }
                        if (dc < HexW * 1.3f) reserved = true;
                        if (DistanceToSegment(pos, home, camps[i]) < HexW * 0.75f) { reserved = true; isRoad = true; }
                    }
                    var flavour = nearestCamp >= 0 && nearest < HexW * 3.2f ? flavours[nearestCamp] : Terrain.Plains;
                    // ground: meadow, grass and dry heath patches, darker under forests, a trodden trail on the roads, sand on the shore
                    float patch = Mathf.PerlinNoise(q * 0.33f + 4.1f, r * 0.33f + 9.7f);
                    Color tint = patch < 0.4f ? MeadowTint : patch < 0.6f ? GrassTint : HeathTint;
                    if (flavour == Terrain.Forest) tint = ForestTint;
                    else if (flavour == Terrain.Hills) tint = HeathTint;
                    Material top = GroundMesh.Ground("aerial_grass_rock_diff_1k", tint);
                    if (isRoad && clear > HexW * 1.6f) top = road;
                    float n = Noise(q, r, 2);
                    // relief: raised grassy highlands, rocky crags towards the coast, low beaches at the water
                    bool highland = !reserved && d >= 2 && Mathf.PerlinNoise(q * 0.28f + 1.3f, r * 0.28f + 6.2f) > 0.6f;
                    bool crag = !reserved && !shore && d >= BoardRadius - 3 && n < 0.45f;
                    if (shore && !reserved) { top = sand; pos.y -= 0.45f; }
                    else if (crag) { pos.y += TileScale * (n < 0.2f ? 1.6f : 1.0f); top = n < 0.3f ? rock : GroundMesh.Ground("aerial_grass_rock_diff_1k", HeathTint); }
                    else if (highland) pos.y += TileScale * 0.5f;
                    hexes.Prism(pos, -5f, top, side, top == sand || top == road || top == rock ? GroundMesh.DirtTile : GroundMesh.GrassTile);
                    if (reserved || shore && n > 0.25f) continue;
                    float yaw = Noise(q, r, 3) * 360f;
                    string deco = null;
                    if (flavour == Terrain.Forest) deco = n < 0.75f ? (n < 0.4f ? "Nature/trees_A_large" : "Nature/trees_B_medium") : null;
                    else if (flavour == Terrain.Hills) deco = n < 0.6f ? (n < 0.3f ? "Nature/rock_single_" + (char)('A' + (int)(Noise(q, r, 4) * 4.99f)) : "Nature/trees_B_small") : null;
                    else if (crag) deco = n < 0.12f ? "Nature/trees_A_medium" : n < 0.3f ? "Nature/rock_single_" + (char)('A' + (int)(Noise(q, r, 4) * 4.99f)) : "Nature/trees_B_large";
                    else if (highland && n < 0.35f) deco = n < 0.15f ? "Nature/trees_A_large" : "Nature/trees_B_large";
                    else if (n < 0.22f) deco = "Nature/trees_A_medium";
                    else if (n < 0.32f) deco = "Nature/trees_B_small";
                    else if (n < 0.37f) deco = "Nature/rock_single_" + (char)('A' + (int)(Noise(q, r, 4) * 4.99f));
                    else if (n < 0.43f) deco = "Nature/tree_single_A";
                    if (deco != null) ArtLibrary.Paint(ArtLibrary.Spawn(deco, _board, pos, TileScale, yaw), ArtLibrary.Tinted("KayKitAtlas", DecoTint));
                }
            }
            hexes.Build(_board, "Region hexes");
            // a calm sea under the board so the island edge never shows the sky
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "Region sea";
            Destroy(sea.GetComponent<Collider>());
            sea.transform.SetParent(_board, false);
            sea.transform.position = center + new Vector3(0f, -0.35f * TileScale, 0f);
            sea.transform.localScale = new Vector3(400f, 1f, 400f); // 4 km: the far sea melts into the haze (see FogRange)
            var seaRenderer = sea.GetComponent<Renderer>();
            seaRenderer.sharedMaterial = ArtLibrary.Material("Water");
            seaRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            seaRenderer.receiveShadows = false;
            for (int i = 0; i < 6; i++)
            {
                var cloud = ArtLibrary.Spawn(i % 2 == 0 ? "Nature/cloud_big" : "Nature/cloud_small", _board, center + new Vector3(Mathf.Sin(i * 1.7f) * 130f, 30f + i * 3f, 60f + Mathf.Abs(Mathf.Cos(i * 2.3f)) * 90f), TileScale * 2.6f, i * 47f); // far off over the sea, never between the camera and the island
                foreach (var rr in cloud.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                cloud.AddComponent<Drift>().Speed = 0.6f + i * 0.15f;
            }

            _squad = new GameObject("Marching column").transform;
            _squad.gameObject.SetActive(false);
            _battle = new GameObject("Battle").transform;
            ShowBoard(IsOpen);
        }

        /// <summary>v0.13: the region island sits just east of the city valley; drawn from the city it rose over the
        /// land's edge as a pale hill, so it is only shown while the region view is open.</summary>
        private void ShowBoard(bool on)
        {
            if (_board != null) _board.gameObject.SetActive(on);
            if (_sites != null) _sites.gameObject.SetActive(on);
            if (_trail != null) _trail.gameObject.SetActive(on);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private void RebuildSites()
        {
            var sig = "";
            if (_field.npcs != null) foreach (var n in _field.npcs) sig += n.id + (n.defeated ? "x" : "o") + Garrison(n) + ";";
            if (sig == _sitesSignature) return;
            _sitesSignature = sig;
            for (int i = _sites.childCount - 1; i >= 0; i--) Destroy(_sites.GetChild(i).gameObject);

            var home = new GameObject("Home keep").transform;
            home.SetParent(_sites, false);
            home.position = HomeWorld();
            ArtLibrary.Spawn("Castle/Castle_Keep", home, Vector3.zero, TileScale * 0.07f, 35f, null);
            var neighbours = new[] { new Vector3(HexW, 0f, 0f), new Vector3(-HexW * 0.5f, 0f, HexDz), new Vector3(-HexW * 0.5f, 0f, -HexDz), new Vector3(HexW * 0.5f, 0f, -HexDz) };
            ArtLibrary.Spawn("Buildings/building_home_A_blue", home, neighbours[1], TileScale, 200f);
            ArtLibrary.Spawn("Buildings/building_windmill_blue", home, neighbours[2], TileScale, 240f);
            ArtLibrary.Spawn("Buildings/building_home_B_blue", home, neighbours[3], TileScale, 180f);
            Label(home, "YOUR KEEP", new Color(0.62f, 0.8f, 1f), 9f);

            if (_field.npcs == null) return;
            foreach (var npc in _field.npcs)
            {
                var site = new GameObject("Camp " + npc.name).transform;
                site.SetParent(_sites, false);
                site.position = CampWorld(npc);
                var face = Quaternion.LookRotation(Flat(HomeWorld() - site.position).normalized).eulerAngles.y;
                if (npc.defeated)
                {
                    ArtLibrary.Spawn("Neutral/building_destroyed", site, Vector3.zero, TileScale, face);
                    ArtLibrary.Spawn("Props/flag_blue", site, new Vector3(1.6f, 0f, 1.2f), TileScale, face);
                    Label(site, npc.name + "  <size=70%><color=#8FD07A>TAKEN</color></size>", new Color(0.85f, 0.85f, 0.8f), 7f);
                    continue;
                }
                switch (npc.level)
                {
                    case 1:
                        ArtLibrary.Spawn("BuildingsRed/building_tower_base_red", site, Vector3.zero, TileScale, face);
                        ArtLibrary.Spawn("Props/tent", site, Quaternion.Euler(0f, face, 0f) * new Vector3(2.4f, 0f, -1.2f), TileScale, face + 30f);
                        break;
                    case 2:
                        ArtLibrary.Spawn("BuildingsRed/building_barracks_red", site, Vector3.zero, TileScale, face);
                        ArtLibrary.Spawn("Props/tent", site, Quaternion.Euler(0f, face, 0f) * new Vector3(-2.6f, 0f, -1.4f), TileScale, face - 20f);
                        ArtLibrary.Spawn("Props/tent", site, Quaternion.Euler(0f, face, 0f) * new Vector3(2.6f, 0f, -1.6f), TileScale, face + 25f);
                        break;
                    default:
                        ArtLibrary.Spawn("BuildingsRed/building_tower_A_red", site, Vector3.zero, TileScale, face);
                        ArtLibrary.Spawn("BuildingsRed/building_archeryrange_red", site, Quaternion.Euler(0f, face, 0f) * new Vector3(-3.4f, 0f, -2.2f), TileScale * 0.8f, face);
                        ArtLibrary.Spawn("Props/tent", site, Quaternion.Euler(0f, face, 0f) * new Vector3(3.0f, 0f, -1.8f), TileScale, face + 15f);
                        break;
                }
                ArtLibrary.Spawn("Props/flag_red", site, Quaternion.Euler(0f, face, 0f) * new Vector3(1.8f, 0f, 1.8f), TileScale, face);
                int garrison = Garrison(npc);
                var guardRoles = Column(npc.troops, 6);
                for (int i = 0; i < guardRoles.Count; i++)
                {
                    int shown = guardRoles.Count;
                    var local = Quaternion.Euler(0f, face, 0f) * new Vector3((i - (shown - 1) * 0.5f) * 1.7f, 0f, 3.4f + (i % 2) * 0.9f);
                    var g = CharacterRig.Create(guardRoles[i], site, local, SoldierHeight, i, true);
                    g.Face(Quaternion.Euler(0f, face, 0f) * Vector3.forward);
                    g.Play(guardRoles[i] == CharacterRole.Archer ? "1H_Ranged_Aiming" : i % 3 == 0 ? "2H_Melee_Idle" : "Idle", 0f, 0.9f + i * 0.05f, i * 0.23f);
                }
                Label(site, npc.name + "  <size=70%><color=#F26B59>Lv " + npc.level + " · " + garrison + " men</color></size>", new Color(1f, 0.9f, 0.75f), 7f);
            }
        }

        private static int Garrison(NpcDto npc)
        {
            int n = 0;
            if (npc.troops != null) foreach (var t in npc.troops) n += t.count;
            return n;
        }

        private static void Label(Transform root, string text, Color color, float y)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            var t = go.AddComponent<TextMeshPro>();
            t.font = UiSkin.TitleFont;
            t.text = text;
            t.fontSize = 7f;
            t.alignment = TextAlignmentOptions.Center;
            t.color = color;
            t.outlineWidth = 0.25f;
            t.outlineColor = new Color32(20, 14, 8, 255);
            t.fontStyle = FontStyles.Bold;
            t.rectTransform.sizeDelta = new Vector2(30f, 3f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            go.AddComponent<Billboard>();
        }

        // ---------------- marching column ----------------

        private string _squadSignature = "";

        private void ShowSquad(MarchDto march)
        {
            _squad.gameObject.SetActive(true);
            var sig = march.id;
            if (sig == _squadSignature) return;
            _squadSignature = sig;
            foreach (var m in _marchers) if (m != null) Destroy(m.gameObject);
            _marchers.Clear();
            for (int i = _squad.childCount - 1; i >= 0; i--) Destroy(_squad.GetChild(i).gameObject);
            var roles = Column(march.troops, 12);
            // an open column: four files, wide intervals, a little stagger so it reads as a company, not a block
            int cols = 4;
            for (int i = 0; i < roles.Count; i++)
            {
                int row = i / cols, col = i % cols;
                float jitterX = (Mathf.PerlinNoise(i * 0.73f, 1.3f) - 0.5f) * 0.5f;
                float jitterZ = (Mathf.PerlinNoise(2.1f, i * 0.61f) - 0.5f) * 0.6f;
                bool mounted = roles[i] == CharacterRole.Cavalry;
                var local = new Vector3((col - 1.5f) * 2.0f + (row % 2) * 0.45f + jitterX, 0f, -row * (mounted ? 3.0f : 2.3f) + jitterZ);
                var rig = CharacterRig.Create(roles[i], _squad, local, SoldierHeight, i);
                rig.transform.localRotation = Quaternion.Euler(0f, rig.Character == "Horse" ? CharacterRig.HorseYaw : 0f, 0f);
                rig.Play("Walking_A", 0f, 1f, (i * 0.17f) % 1f);
                _marchers.Add(rig);
            }
            var flag = ArtLibrary.Spawn("Props/flag_blue", _squad, new Vector3(0f, 0f, 1.6f), TileScale * 0.7f, 0f);
            flag.name = "Standard";
            DrawTrail(march);
        }

        private void DrawTrail(MarchDto march)
        {
            for (int i = _trail.childCount - 1; i >= 0; i--) Destroy(_trail.GetChild(i).gameObject);
            var npc = Find(march.npcId);
            if (npc == null) return;
            var a = Gate(HomeWorld(), CampWorld(npc));
            var b = Gate(CampWorld(npc), HomeWorld());
            int steps = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(a, b) / 2.2f));
            for (int i = 0; i <= steps; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)steps) + Vector3.up * 0.05f;
                var dot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(dot.GetComponent<Collider>());
                dot.name = "Trail";
                dot.transform.SetParent(_trail, false);
                dot.transform.position = p;
                dot.transform.localScale = new Vector3(0.55f, 0.02f, 0.55f);
                var rend = dot.GetComponent<Renderer>();
                rend.sharedMaterial = ArtLibrary.Material("PlotGold");
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void HideSquad()
        {
            _squad.gameObject.SetActive(false);
            for (int i = _trail.childCount - 1; i >= 0; i--) Destroy(_trail.GetChild(i).gameObject);
            _squadSignature = "";
        }

        private static List<CharacterRole> Column(StackDto[] stacks, int max)
        {
            var list = new List<CharacterRole>();
            int total = 0;
            if (stacks != null) foreach (var s in stacks) total += s.count;
            if (total <= 0) { list.Add(CharacterRole.Swordsman); return list; }
            int shown = Mathf.Clamp(total, 1, max);
            foreach (var s in stacks)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(shown * (s.count / (float)total)));
                for (int i = 0; i < n && list.Count < max; i++) list.Add(RoleFor(s.unitId));
            }
            return list;
        }

        /// <summary>The animated human model that stands for each of the four troop types.</summary>
        public static CharacterRole RoleFor(string unitId)
        {
            if (!UnitCatalog.TryGet(unitId ?? "", out var unit)) return CharacterRole.Swordsman;
            switch (unit.Class)
            {
                case UnitClass.Ranged: return CharacterRole.Archer;
                case UnitClass.Cavalry: return CharacterRole.Cavalry;
                case UnitClass.Spear: return CharacterRole.Spearman;
                default: return CharacterRole.Swordsman;
            }
        }

        // ---------------- battle replay ----------------

        private sealed class Fighter
        {
            public CharacterRig Rig;
            public bool Ranged;
            public bool Dead;
            public Vector3 Home;
        }

        private IEnumerator PlayReport(string json, Action done)
        {
            var envelope = JsonUtility.FromJson<ReportEnvelope>(json);
            if (envelope == null || envelope.report == null) { done?.Invoke(); yield break; }
            _playing = true;
            _watchedReport = json;
            NpcDto npc = null;
            if (_field.npcs != null) foreach (var n in _field.npcs) if (n.name == envelope.npcName) npc = n;
            var spot = npc != null ? BattleSpot(npc) : BoardCenter();
            var toCamp = npc != null ? Flat(CampWorld(npc) - HomeWorld()).normalized : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, toCamp);
            _camera.FocusOn(spot + Vector3.up * 0.6f, 19f);
            _camera.Yaw = Quaternion.LookRotation(side).eulerAngles.y + 20f;
            _camera.Pitch = 28f;

            for (int i = _battle.childCount - 1; i >= 0; i--) Destroy(_battle.GetChild(i).gameObject);
            var report = envelope.report;
            var attackers = Lines(report.attacker, report, true);
            var defenders = Lines(report.defender, report, false);
            var left = SpawnSide(attackers, spot - toCamp * 6.5f, toCamp, side, true);
            var right = SpawnSide(defenders, spot + toCamp * 6.5f, -toCamp, side, false);
            int leftDeaths = Deaths(report.attacker, left.Count);
            int rightDeaths = Deaths(report.defender, right.Count);
            Log("<color=#EEC261>Battle of " + envelope.npcName + "</color> — " + report.terrain + (string.IsNullOrEmpty(report.commanderName) ? "" : " · led by " + report.commanderName));

            // close the gap
            foreach (var f in left) f.Rig.Play("Running_A", 0.15f);
            foreach (var f in right) f.Rig.Play("Running_A", 0.15f);
            float t = 0f, dustAt = 0f;
            while (t < 1.3f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 1.3f);
                // t87u: the charge kicks up dust at the runners' feet
                if (t >= dustAt)
                {
                    dustAt = t + 0.16f;
                    foreach (var team in new[] { left, right })
                        foreach (var f in team) if (!f.Ranged && UnityEngine.Random.value < 0.45f) BattleFx.Dust(this, _battle, f.Rig.transform.position, 0.8f, 2);
                }
                foreach (var f in left) if (!f.Ranged) f.Rig.transform.position = f.Home + toCamp * MeleeAdvance * k;
                foreach (var f in right) if (!f.Ranged) f.Rig.transform.position = f.Home - toCamp * MeleeAdvance * k;
                yield return null;
            }
            foreach (var f in left) f.Rig.Play(Guard(f), 0.2f);
            foreach (var f in right) f.Rig.Play(Guard(f), 0.2f);

            var rounds = report.rounds ?? new RoundDto[0];
            float totalToLeft = 0f, totalToRight = 0f;
            foreach (var r in rounds) { totalToLeft += r.defenderDamage; totalToRight += r.attackerDamage; }
            float dealtLeft = 0f, dealtRight = 0f;
            int killedLeft = 0, killedRight = 0;
            foreach (var round in rounds)
            {
                Log("Round " + round.number + ": you dealt <color=#8FD07A>" + Mathf.RoundToInt(round.attackerDamage) + "</color>, took <color=#F26B59>" + Mathf.RoundToInt(round.defenderDamage) + "</color> · morale " + Mathf.RoundToInt(round.attackerMorale) + " / " + Mathf.RoundToInt(round.defenderMorale) + (string.IsNullOrEmpty(round.note) ? "" : " · " + round.note));
                dealtRight += round.attackerDamage;
                dealtLeft += round.defenderDamage;
                int wantRight = totalToRight <= 0f ? 0 : Mathf.Min(rightDeaths, Mathf.RoundToInt(rightDeaths * dealtRight / totalToRight));
                int wantLeft = totalToLeft <= 0f ? 0 : Mathf.Min(leftDeaths, Mathf.RoundToInt(leftDeaths * dealtLeft / totalToLeft));
                // a real exchange: every soldier still standing swings, stabs or looses again and again,
                // the other side flinches, and the round's losses fall in the middle of it
                GameAudio.Play(Sfx.Battle, 0.9f);
                yield return Exchange(left, right, RoundSeconds * 0.55f, round.number);
                killedRight = Fall(right, wantRight, killedRight);
                killedLeft = Fall(left, wantLeft, killedLeft);
                yield return Exchange(left, right, RoundSeconds * 0.45f, round.number + 7);
            }
            Fall(right, rightDeaths, killedRight);
            Fall(left, leftDeaths, killedLeft);
            yield return new WaitForSeconds(0.6f);
            bool won = report.winner == "attacker";
            foreach (var f in won ? left : right) if (!f.Dead) f.Rig.Play("Cheer", 0.2f, 1f, Mathf.Repeat(f.Home.x, 1f));
            foreach (var f in won ? right : left) if (!f.Dead) f.Rig.Play("Idle", 0.3f);
            string rewards = "";
            if (envelope.rewards != null) foreach (var c in envelope.rewards) rewards += " +" + c.amount + " " + c.id;
            Log((won ? "<color=#8FD07A>VICTORY.</color> " : "<color=#F26B59>DEFEAT.</color> ") + report.summary + (rewards.Length > 0 ? "\nSpoils:" + rewards : ""));
            yield return new WaitForSeconds(2.5f);
            _playing = false;
            _sitesSignature = "";
            done?.Invoke();
            Refresh();
        }

        /// <summary>Clears the battle actors so the board shows the realm's state again.</summary>
        public void ClearBattle()
        {
            for (int i = _battle.childCount - 1; i >= 0; i--) Destroy(_battle.GetChild(i).gameObject);
        }

        private static List<CharacterRole> Lines(CasualtyDto[] lines, ReportBody report, bool attacker)
        {
            var roles = new List<CharacterRole>();
            int total = 0;
            if (lines != null) foreach (var l in lines) total += l.lost + l.remaining;
            int shown = Mathf.Clamp(total, 1, 10);
            if (lines == null || total == 0)
            {
                for (int i = 0; i < 3; i++) roles.Add(CharacterRole.Swordsman);
                return roles;
            }
            foreach (var l in lines)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(shown * (l.lost + l.remaining) / (float)total));
                var role = RoleFor(l.unitId);
                for (int i = 0; i < n && roles.Count < 10; i++) roles.Add(role);
            }
            return roles;
        }

        private static int Deaths(CasualtyDto[] lines, int shown)
        {
            if (lines == null) return 0;
            int lost = 0, total = 0;
            foreach (var l in lines) { lost += l.lost; total += l.lost + l.remaining; }
            if (total == 0) return 0;
            return Mathf.Clamp(Mathf.RoundToInt(shown * lost / (float)total), lost > 0 ? 1 : 0, shown);
        }

        private List<Fighter> SpawnSide(List<CharacterRole> roles, Vector3 center, Vector3 facing, Vector3 side, bool attacker)
        {
            var list = new List<Fighter>();
            int melee = 0, ranged = 0;
            foreach (var r in roles) if (r == CharacterRole.Archer) ranged++; else melee++;
            int mi = 0, ri = 0;
            for (int i = 0; i < roles.Count; i++)
            {
                bool isRanged = roles[i] == CharacterRole.Archer;
                int index = isRanged ? ri++ : mi++;
                int count = isRanged ? ranged : melee;
                var pos = center + side * ((index - (count - 1) * 0.5f) * 1.6f) - facing * (isRanged ? 2.4f : 0f) + side * (isRanged ? 0.6f : 0f);
                var rig = CharacterRig.Create(roles[i], _battle, pos, SoldierHeight, i, !attacker);
                rig.Face(facing);
                rig.Play("Idle", 0f, 1f, i * 0.13f);
                list.Add(new Fighter { Rig = rig, Ranged = isRanged, Home = pos });
            }
            if (!attacker) return list;
            var flag = ArtLibrary.Spawn("Props/flag_blue", _battle, center - facing * 4.2f, TileScale * 0.7f, Quaternion.LookRotation(facing).eulerAngles.y);
            flag.name = "Standard";
            return list;
        }

        public const float MeleeAdvance = 5.7f;
        public static float RoundSeconds = 3.2f;

        private IEnumerator Exchange(List<Fighter> left, List<Fighter> right, float seconds, int seed)
        {
            var rng = new System.Random(seed * 7919 + left.Count * 31 + right.Count);
            var next = new Dictionary<Fighter, float>();
            foreach (var f in left) next[f] = (float)rng.NextDouble() * 0.5f;
            foreach (var f in right) next[f] = 0.25f + (float)rng.NextDouble() * 0.5f;
            float t = 0f;
            while (t < seconds)
            {
                foreach (var pair in new[] { (left, right), (right, left) })
                {
                    foreach (var f in pair.Item1)
                    {
                        if (f.Dead || next[f] > t) continue;
                        string clip = AttackClip(f, rng.Next(4));
                        float speed = 0.95f + (float)rng.NextDouble() * 0.25f;
                        f.Rig.Play(clip, 0.08f, speed, 0f);
                        f.Rig.StartCoroutine(BackToGuard(f, f.Rig.ClipLength(clip) / speed));
                        next[f] = t + f.Rig.ClipLength(clip) / speed + 0.15f + (float)rng.NextDouble() * 0.45f;
                        // the soldier opposite (or a random one for archers) takes the blow
                        var foes = pair.Item2.FindAll(o => !o.Dead);
                        if (f.Ranged && foes.Count > 0)
                        {
                            // t87u: a real arrow arcs from the bow to its mark; the mark flinches when it lands
                            var mark = foes[rng.Next(foes.Count)];
                            var shooter = f;
                            f.Rig.StartCoroutine(Loose(this, shooter, mark));
                            continue;
                        }
                        if (foes.Count > 0 && rng.NextDouble() < 0.55)
                        {
                            var target = foes[rng.Next(foes.Count)];
                            if (next[target] > t + 0.5f)
                            {
                                target.Rig.StartCoroutine(Flinch(target, 0.3f));
                            }
                        }
                    }
                }
                t += Time.deltaTime;
                yield return null;
            }
        }

        private IEnumerator Loose(MonoBehaviour host, Fighter shooter, Fighter mark)
        {
            yield return new WaitForSeconds(0.38f);
            if (shooter.Dead || mark == null || mark.Rig == null) yield break;
            var from = shooter.Rig.transform.position + Vector3.up * SoldierHeight * 0.72f + shooter.Rig.transform.forward * 0.4f;
            var to = mark.Rig.transform.position + Vector3.up * SoldierHeight * 0.45f;
            BattleFx.Arrow(host, _battle, from, to, () => { if (!mark.Dead && mark.Rig != null) { mark.Rig.Play("Hit_A", 0.06f); mark.Rig.StartCoroutine(BackToGuard(mark, 0.5f)); } });
        }

        private static IEnumerator Flinch(Fighter f, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (f.Dead) yield break;
            f.Rig.Play(f.Rig.Role == CharacterRole.Cavalry ? "Hit_A" : (f.Ranged ? "Hit_A" : "Block_Hit"), 0.06f);
            f.Rig.StartCoroutine(BackToGuard(f, 0.55f));
        }

        private static string AttackClip(Fighter f, int pick)
        {
            switch (f.Rig.Role)
            {
                case CharacterRole.Archer: return "1H_Ranged_Shoot";
                case CharacterRole.Spearman: return pick % 2 == 0 ? "1H_Melee_Attack_Stab" : "1H_Melee_Attack_Chop";
                case CharacterRole.Cavalry: return pick % 2 == 0 ? "1H_Melee_Attack_Slice_Diagonal" : "1H_Melee_Attack_Slice_Horizontal";
                default:
                    switch (pick)
                    {
                        case 0: return "1H_Melee_Attack_Chop";
                        case 1: return "1H_Melee_Attack_Slice_Horizontal";
                        case 2: return "1H_Melee_Attack_Slice_Diagonal";
                        default: return "1H_Melee_Attack_Stab";
                    }
            }
        }

        private static void Strike(List<Fighter> side, int seed)
        {
            for (int i = 0; i < side.Count; i++)
            {
                var f = side[i];
                if (f.Dead) continue;
                if ((i + seed) % 3 == 2) continue;
                string clip;
                switch (f.Rig.Role)
                {
                    case CharacterRole.Archer: clip = "1H_Ranged_Shoot"; break;
                    case CharacterRole.Spearman: clip = "1H_Melee_Attack_Stab"; break;
                    case CharacterRole.Cavalry: clip = "1H_Melee_Attack_Slice_Diagonal"; break;
                    default: clip = (i + seed) % 2 == 0 ? "1H_Melee_Attack_Chop" : "1H_Melee_Attack_Slice_Horizontal"; break;
                }
                f.Rig.Play(clip, 0.08f, 1.1f, 0f);
                f.Rig.StartCoroutine(BackToGuard(f, f.Rig.ClipLength(clip) / 1.1f));
            }
        }

        private static IEnumerator BackToGuard(Fighter f, float after)
        {
            yield return new WaitForSeconds(after * 0.95f);
            if (f.Dead) yield break;
            f.Rig.Play(Guard(f), 0.15f);
        }

        private static string Guard(Fighter f)
        {
            if (f.Ranged) return "1H_Ranged_Aiming";
            if (f.Rig.Role == CharacterRole.Cavalry) return "Idle";
            return f.Rig.Enemy ? "2H_Melee_Idle" : "Blocking";
        }

        /// <summary>t87u: dust where a soldier hits the ground, half way into his fall.</summary>
        private static IEnumerator FallDust(Fighter f)
        {
            yield return new WaitForSeconds(0.55f);
            if (f.Rig != null) BattleFx.Dust(f.Rig, f.Rig.transform.parent, f.Rig.transform.position + f.Rig.transform.forward * -0.6f, 1.1f, 6);
        }

        private static int Fall(List<Fighter> side, int want, int already)
        {
            int k = already;
            for (int i = side.Count - 1; i >= 0 && k < want; i--)
            {
                // melee front line falls first, then the archers behind it
                var f = side[(i + side.Count / 2) % side.Count];
                if (f.Dead) continue;
                f.Dead = true;
                f.Rig.StopAllCoroutines();
                f.Rig.Play(k % 2 == 0 ? "Death_A" : "Death_B", 0.06f);
                f.Rig.StartCoroutine(FallDust(f));
                k++;
            }
            for (int i = 0; i < side.Count; i++) if (!side[i].Dead && i % 2 == already % 2) { side[i].Rig.Play("Hit_A", 0.05f); side[i].Rig.StartCoroutine(BackToGuard(side[i], 0.5f)); }
            return k;
        }

        // ---------------- panel ----------------

        private RectTransform _toastRt;
        private TextMeshProUGUI _toast;
        private float _toastUntil;

        private void BuildPanel()
        {
            var parent = _hud != null ? (Transform)_hud.SafeRoot : null;
            _panel = UiSkin.Rect(parent, "Region panel", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(720f, -48f));
            UiSkin.Image(_panel, UiSkin.Panel);
            var head = UiSkin.Rect(_panel, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(-60f, 64f));
            _title = UiSkin.Text(head, "THE REGION", 44f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            var body = UiSkin.Rect(_panel, "Body", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(-64f, 128f));
            _body = UiSkin.Text(body, "", 27f, UiSkin.Parchment, TextAlignmentOptions.TopLeft);
            _body.richText = true;
            _body.enableAutoSizing = true; _body.fontSizeMin = 20f; _body.fontSizeMax = 27f;
            _body.overflowMode = TextOverflowModes.Truncate;
            // t86u: one tight column: troops to train, the commander, the marches; the log sits below them, never over them
            _actions = UiSkin.Rect(_panel, "Actions", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -224f), new Vector2(-48f, 560f));
            var logRt = UiSkin.Rect(_panel, "Log", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(-64f, 96f));
            UiSkin.Image(logRt, UiSkin.PanelSoft, new Color(1f, 1f, 1f, 0.75f));
            _log = UiSkin.Text(logRt, "", 22f, UiSkin.Parchment, TextAlignmentOptions.BottomLeft);
            _log.margin = new Vector4(16, 8, 16, 8);
            _log.overflowMode = TextOverflowModes.Truncate;
            UiSkin.Button(_panel, "BACK TO CITY", new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(420f, 80f), Close, false, 30f);
            _panel.gameObject.SetActive(false);

            // a single toast over the board (left of the panel), so warnings never stack or cover a button
            _toastRt = UiSkin.Rect(parent, "Region toast", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(-372f, -40f), new Vector2(-900f, 84f));
            UiSkin.Image(_toastRt, UiSkin.Panel, new Color(1f, 1f, 1f, 0.95f)).raycastTarget = false;
            _toast = UiSkin.Text(_toastRt, "", 30f, UiSkin.Parchment, TextAlignmentOptions.Center);
            _toast.margin = new Vector4(24, 6, 24, 6);
            _toast.enableAutoSizing = true; _toast.fontSizeMin = 20f; _toast.fontSizeMax = 30f;
            _toastRt.gameObject.SetActive(false);
        }

        private readonly List<string> _lines = new List<string>();

        /// <summary>The battle/march log: three lines, and a line that is already there moves to the bottom instead of repeating.</summary>
        private void Log(string line)
        {
            _lines.Remove(line);
            _lines.Add(line);
            while (_lines.Count > 3) _lines.RemoveAt(0);
            if (_log != null) _log.text = string.Join("\n", _lines);
        }

        /// <summary>A short warning over the board; a new one replaces the old one.</summary>
        public void Toast(string message, float seconds = 3.5f)
        {
            if (_toast == null) return;
            _toast.text = message;
            _toastUntil = Time.unscaledTime + seconds;
            _toastRt.gameObject.SetActive(true);
            _toastRt.SetAsLastSibling();
        }

        public string ToastText => _toastRt != null && _toastRt.gameObject.activeSelf ? _toast.text : "";

        private void LateUpdate()
        {
            if (_toastRt != null && _toastRt.gameObject.activeSelf && (Time.unscaledTime > _toastUntil || !IsOpen)) _toastRt.gameObject.SetActive(false);
        }

        private void UpdatePanel()
        {
            if (_body == null) return;
            var sb = new System.Text.StringBuilder();
            sb.Append("<color=#EEC261>At home</color>  ");
            if (_field.troops == null || _field.troops.Length == 0) sb.Append("<color=#A89F8C>no soldiers</color>");
            else foreach (var t in _field.troops) sb.Append(t.count).Append(' ').Append(UnitName(t.unitId)).Append("   ");
            sb.Append('\n');
            if (_field.training != null && _field.training.Length > 0)
            {
                sb.Append("<color=#EEC261>Drilling</color>  ");
                foreach (var o in _field.training)
                {
                    TryTime(o.finishesAt, out var f);
                    sb.Append(o.count).Append(' ').Append(UnitName(o.unitId)).Append(" · ").Append(GameBootstrap.FormatSpan(f - Now)).Append("   ");
                }
                sb.Append('\n');
            }
            sb.Append("<color=#EEC261>Commander</color>  ").Append(_field.hasCommander ? _field.commander.name + " <color=#A89F8C>(" + _field.commander.abilityName + ", power " + _field.commander.power + ")</color>" : "<color=#A89F8C>none — appointing costs 1 ticket</color>").Append('\n');
            if (_field.hasMarch)
            {
                TryTime(_field.march.arrivesAt, out var a);
                sb.Append("<color=#EEC261>On the road</color>  to ").Append(_field.march.npcName).Append(" · arrives in ").Append(GameBootstrap.FormatSpan(a - Now)).Append('\n');
            }
            _body.text = sb.ToString();

            for (int i = _actions.childCount - 1; i >= 0; i--) Destroy(_actions.GetChild(i).gameObject);
            var top = new Vector2(0.5f, 1f);
            Section("TRAIN AT THE BARRACKS", -14f);
            // big 2x2 troop buttons with the unit's portrait
            var units = new[] { ("swordsman", "SWORDSMEN"), ("spearman", "SPEARMEN"), ("archer", "ARCHERS"), ("cavalry", "CAVALRY") };
            for (int i = 0; i < 4; i++)
            {
                var (id, label) = units[i];
                float x = i % 2 == 0 ? -161f : 161f, y = i < 2 ? -78f : -170f;
                var b = UiSkin.Button(_actions, "+5 " + label, top, new Vector2(x, y), new Vector2(312f, 84f), () => Train(id, 5), false, 26f);
                var label0 = b.GetComponentInChildren<TextMeshProUGUI>();
                label0.margin = new Vector4(80, 0, 10, 0);
                label0.enableAutoSizing = true; label0.fontSizeMin = 16f; label0.fontSizeMax = 26f;
                var icon = UiSkin.Rect(b.transform, "Icon", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(68f, 68f));
                var img = UiSkin.Image(icon, null); img.preserveAspect = true; img.raycastTarget = false;
                img.sprite = UnitIcon(id);
                if (img.sprite == null) img.enabled = false;
            }
            float row = -262f;
            if (!_field.hasCommander) { UiSkin.Button(_actions, "APPOINT COMMANDER  (1 TICKET)", top, new Vector2(0f, row), new Vector2(640f, 70f), () => Appoint(), false, 24f); row -= 82f; }
            else if (_field.hasReport) { UiSkin.Button(_actions, "WATCH BATTLE", top, new Vector2(0f, row), new Vector2(640f, 70f), () => WatchReport(), true, 28f); row -= 82f; }
            if (_field.hasMarch) return;
            Section("MARCH", row + 20f);
            row -= 26f;
            bool none = _field.troops == null || _field.troops.Length == 0;
            if (none)
            {
                // nobody to send: the marches are greyed out, with the reason and a way to fix it
                var hint = UiSkin.Rect(_actions, "No troops", top, top, new Vector2(0.5f, 1f), new Vector2(-140f, row + 8f), new Vector2(360f, 70f));
                var ht = UiSkin.Text(hint, "Nobody is in the barracks yet. Train soldiers, then march.", 22f, new Color(0.85f, 0.80f, 0.70f), TextAlignmentOptions.Left);
                ht.textWrappingMode = TextWrappingModes.Normal;
                var go = UiSkin.Button(_actions, "GO TO BARRACKS", top, new Vector2(186f, row - 27f), new Vector2(272f, 62f), () => { Close(); GoToBarracks?.Invoke(); }, true, 21f);
                var gt = go.GetComponentInChildren<TextMeshProUGUI>(); gt.enableAutoSizing = true; gt.fontSizeMin = 15f; gt.fontSizeMax = 21f;
                row -= 76f;
            }
            if (_field.npcs != null)
            {
                int shown = 0;
                foreach (var npc in _field.npcs)
                {
                    if (npc.defeated) continue;
                    var id = npc.id;
                    var b = UiSkin.Button(_actions, "MARCH ON " + npc.name.ToUpperInvariant(), top, new Vector2(0f, row - 30f), new Vector2(640f, 60f), () => March(id), !none, 22f);
                    if (none)
                    {
                        b.interactable = false;
                        b.GetComponent<Image>().sprite = UiSkin.ButtonDisabled;
                        b.GetComponentInChildren<TextMeshProUGUI>().color = new Color(0.62f, 0.60f, 0.56f);
                    }
                    row -= 68f;
                    if (++shown >= (none ? 2 : 3)) break;
                }
            }
        }

        private void Section(string label, float y)
        {
            var rt = UiSkin.Rect(_actions, label, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y + 14f), new Vector2(-20f, 30f));
            var t = UiSkin.Text(rt, label, 20f, UiSkin.Gold, TextAlignmentOptions.Left, true);
            t.characterSpacing = 4f;
        }

        private static readonly Dictionary<string, Sprite> UnitIcons = new Dictionary<string, Sprite>();

        private static Sprite UnitIcon(string id)
        {
            if (UnitIcons.TryGetValue(id, out var s)) return s;
            var role = id == "spearman" ? CharacterRole.Spearman : id == "archer" ? CharacterRole.Archer : id == "cavalry" ? CharacterRole.Cavalry : CharacterRole.Swordsman;
            s = role == CharacterRole.Cavalry ? IconFactory.Model("Animals/Horse", null, 250f, 8f, 128) : IconFactory.Model(CharacterRig.ModelPath(role), null, 200f, 8f, 128);
            UnitIcons[id] = s;
            return s;
        }

        // ---------------- helpers ----------------

        private NpcDto Find(string id)
        {
            if (_field == null || _field.npcs == null) return null;
            foreach (var n in _field.npcs) if (n.id == id) return n;
            return null;
        }

        private static string UnitName(string id)
        {
            return UnitCatalog.TryGet(id ?? "", out var unit) ? unit.Name : id;
        }

        private static bool TryTime(string iso, out DateTime value)
        {
            value = DateTime.MinValue;
            if (string.IsNullOrEmpty(iso)) return false;
            if (!DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out value)) return false;
            value = value.ToUniversalTime();
            return true;
        }
    }

    /// <summary>Slowly drifts a cloud across the sky and wraps it around.</summary>
    public sealed class Drift : MonoBehaviour
    {
        public float Speed = 1f;
        private Vector3 _start;
        private void Start() { _start = transform.position; }
        private void Update()
        {
            var p = transform.position;
            p.x += Speed * Time.deltaTime;
            if (p.x > _start.x + 80f) p.x = _start.x - 80f;
            transform.position = p;
        }
    }
}
