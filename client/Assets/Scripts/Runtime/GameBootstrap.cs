using System;
using System.Collections.Generic;
using System.Globalization;
using CastleWars.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CastleWars.Client
{
    /// <summary>
    /// Builds the scene in code: terrain, lights, post-processing, camera, HUD, city and field.
    /// The city drawn is always the one the realm (online server or the on-device offline realm) returned.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }
        public CityApi Api { get; private set; }
        public CityHud Hud { get; private set; }
        public StrategyCamera Cam { get; private set; }
        public DayNightCycle Day { get; private set; }
        public FieldPresenter Field { get; private set; }
        public CitizenPool Citizens { get; private set; }
        public CityLife Life { get; private set; }
        public KingdomPanel Kingdom { get; private set; }
        public AlliancePanel Alliance { get; private set; }
        public ShopPanel Shop { get; private set; }
        public ChatPanel Chat { get; private set; }
        public SocialPanel Social { get; private set; }
        public QuestTracker Tracker { get; private set; }
        public KingGuide Guide { get; private set; }
        public LoadingScreen Loading { get; private set; }
        public CastleUpgradePanel Castle { get; private set; }
        public TrainingPanel Training { get; private set; }
        public SpeedUpPanel Speed { get; private set; }
        public ChapterPanel Chapter { get; private set; }
        public IntroCinematic Intro { get; set; }
        public WorldMapPresenter WorldMap { get; private set; }
        public CityPayloadDto City => _city;
        public bool Busy => _refreshing || _pending > 0;

        private Transform _buildings;
        private CityPayloadDto _city;
        private DateTime _serverNow;
        private DateTime _receivedAt;
        private string _selectedId;

        /// <summary>The kind of the hall whose card is open (empty when none).</summary>
        public string SelectedKind
        {
            get
            {
                if (string.IsNullOrEmpty(_selectedId) || _city == null || _city.buildings == null || Hud == null || !Hud.DetailRoot.activeSelf) return "";
                foreach (var b in _city.buildings) if (b.id == _selectedId) return b.kind;
                return "";
            }
        }
        private int _cellX = -1;
        private int _cellY = -1;
        private string _pickedKind;
        private GameObject _ghost;
        private bool _fastDay;
        private bool _refreshing;
        private int _pending;
        private float _nextPoll;
        private string _deviceId;
        private string _layoutSignature = "";

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            _deviceId = PlayerPrefs.GetString("castlewars.device", "");
            if (string.IsNullOrEmpty(_deviceId))
            {
                _deviceId = "device-" + Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString("castlewars.device", _deviceId);
            }
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();

            CityTerrain.Create();
            PlacementGrid.Create();
            _buildings = new GameObject("Buildings").transform;

            CreateLights();
            CreateVolume();
            CreateCamera();

            Citizens = CitizenPool.Create();
            Life = CityLife.Create();
            Api = gameObject.AddComponent<CityApi>();
            Api.BaseUrl = LoadServerUrl();
            Hud = CityHud.Create();
            GameAudio.Create(transform);
            Hud.ServerField.text = Api.BaseUrl;
            Hud.OnPlay += Play;
            Hud.SetRealm(PlayerPrefs.GetString("castlewars.realm", "offline"), false);
            Hud.OnRealm += realm => { PlayerPrefs.SetString("castlewars.realm", realm); PlayerPrefs.Save(); };
            Hud.OnTestServer += TestServer;
            Hud.OnSwitchRealm += SwitchRealm;
            Hud.OnGuest += Guest;
            Hud.OnLogin += Login;
            Hud.OnRegister += Register;
            Hud.OnCollect += Collect;
            Hud.OnField += OpenField;
            Hud.OnUpgrade += () =>
            {
                var sel = FindBuilding(_selectedId);
                if (sel != null && sel.busy) Speed.Open("build");
                else if (SelectedKind == "RoyalCastle") Castle.Open();
                else UpgradeSelected();
            };
            Hud.OnBuild += BuildSelected;
            Hud.OnPreset += preset => GraphicsPresetApplier.Apply((GraphicsPreset)preset);
            Hud.OnToggleDay += ToggleDay;
            Hud.OnCloseDetail += Deselect;
            Loading = LoadingScreen.Create(Hud.transform);
            Castle = CastleUpgradePanel.Create(this);
            Training = TrainingPanel.Create(this);
            Speed = SpeedUpPanel.Create(this);
            Hud.OnTrain += () => { if (TrainingPanel.IsDrillHall(SelectedKind)) Training.Open(SelectedKind); };
            Hud.OnExpand += ExpandLand;
            // M15: move, demolish, cancel work
            Hud.OnMove += () => BeginMove(FindBuilding(_selectedId));
            Hud.OnDemolish += () => AskDemolish(FindBuilding(_selectedId));
            Hud.OnCancelWork += () => AskCancelWork(FindBuilding(_selectedId));
            if (!ShotDirector.Enabled) Loading.Boot();
            Kingdom = KingdomPanel.Create(Hud.SafeRoot, Api);
            Kingdom.Status = message => Hud.ShowStatus(message);
            Kingdom.Changed = Refresh;
            Hud.OnKingdom += () => Kingdom.Open();
            Alliance = AlliancePanel.Create(Hud.SafeRoot, Api);
            Alliance.Status = message => Hud.ShowStatus(message);
            Alliance.Changed = Refresh;
            Hud.OnAlliance += () => { Alliance.Open(); Tracker?.Mark("t20_alliance"); };
            Shop = ShopPanel.Create(Hud.SafeRoot, Api);
            Shop.Status = message => Hud.ShowStatus(message);
            Shop.Changed = Refresh;
            Hud.OnShop += () => Shop.Open();
            Chat = ChatPanel.Create(Hud.SafeRoot, Api);
            Chat.Status = message => Hud.ShowStatus(message);
            Chat.Changed = () => Tracker?.Refresh(true);
            Hud.OnChat += () => Chat.Open();
            // M13: mail, rankings and timed events; the MAIL button shows the unread count from every world reply
            Social = SocialPanel.Create(Hud.SafeRoot, Api);
            Social.Status = message => Hud.ShowStatus(message);
            Social.Changed = () => { if (Social.View != null) Hud.Badge("MAIL", Social.View.mailUnread); };
            Hud.OnMail += () => Social.Open();
            Chat.Moderated = () => Social.Refresh();
            Tracker = QuestTracker.Create(Hud.CityRoot.transform, Api);
            Tracker.Status = message => Hud.ShowStatus(message);
            Tracker.Changed = Refresh;
            Tracker.Rewarded = RewardSplash;
            Tracker.OpenDetails = () => Kingdom.Open(Tracker.Current != null && Tracker.Current.finished ? "QUESTS" : "CAMPAIGN");
            Guide = KingGuide.Create(this);
            Chapter = ChapterPanel.Create(this);
            WorldMap = gameObject.AddComponent<WorldMapPresenter>();
            WorldMap.Bind(Api, Cam, Hud, Alliance);
            Alliance.OpenMap = view => { WorldMap.Open(view); Tracker?.Mark("t12_map"); };
            Hud.OnWorld += () => Alliance.Refresh(() => { if (Alliance.View != null) { WorldMap.Open(Alliance.View); Tracker?.Mark("t12_map"); } });
            WorldMap.Closed += () =>
            {
                EnterCityCamera();
                Refresh();
            };

            Field = gameObject.AddComponent<FieldPresenter>();
            Field.Bind(Api, Cam, Hud);
            WorldMap.Field = Field;
            Field.Closed += () =>
            {
                EnterCityCamera();
                Refresh();
            };
            // t86u: nobody to march with -> back to the city, on the barracks (or a free plot to build one)
            Field.GoToBarracks += () =>
            {
                bool has = false;
                if (_city != null && _city.buildings != null) foreach (var b in _city.buildings) if (b.kind == "Barracks") has = true;
                if (has) { Select("Barracks"); Hud.ShowStatus("Train soldiers here, or with the +5 buttons in the region."); }
                else Hud.ShowStatus("Build a Barracks first: tap an empty plot in the city.");
            };

            GraphicsPresetApplier.Apply(PlayerPrefs.HasKey("castlewars.preset") ? (GraphicsPreset)PlayerPrefs.GetInt("castlewars.preset") : GraphicsPresetApplier.DefaultForDevice());
            Hud.ShowLogin();
            TitleBackdrop();
        }

        /// <summary>Before anyone signs in, the title screen looks at a ruined level-1 keep instead of empty grass.</summary>
        private void TitleBackdrop()
        {
            var keep = BuildingCatalog.Get(BuildingId.RoyalCastle);
            var view = BuildingVisuals.Create(_buildings, "title-keep", "RoyalCastle", 13, CityGrid.CastleX, CityGrid.CastleY, keep.Width, keep.Height, keep.BespokeMesh);
            foreach (var label in view.GetComponentsInChildren<TMPro.TMP_Text>(true)) label.gameObject.SetActive(false);
            CityRampart.Build(_buildings, 0);
            // keep the ruin off to the right of the title and the PLAY button
            var right = Quaternion.Euler(0f, 35f, 0f) * Vector3.right;
            Cam.Focus = CastleFocus() - right * 5.5f + Vector3.up * 1.6f;
            Cam.Distance = 19f;
            Cam.MinPitch = 10f; // the title backdrop looks low across the ruin; the city limits apply once you play
            Cam.Pitch = 14f;
            Cam.Yaw = 35f;
            Cam.Snap();
        }

        // ---------------- scene ----------------

        private void CreateLights()
        {
            foreach (var old in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (old.type == LightType.Directional) Destroy(old.gameObject);
            }
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            var moonGo = new GameObject("Moon");
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.shadows = LightShadows.None;
            moon.intensity = 0f;
            moon.color = new Color(0.55f, 0.65f, 1f);
            moonGo.transform.rotation = Quaternion.Euler(60f, 120f, 0f);
            Day = sunGo.AddComponent<DayNightCycle>();
            Day.Sun = sun;
            Day.Moon = moon;
            RenderSettings.sun = sun;
        }

        private static void CreateVolume()
        {
            var profile = Resources.Load<VolumeProfile>("CastleWarsVolume");
            if (profile == null) return;
            var go = new GameObject("Post Volume");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;
        }

        private void CreateCamera()
        {
            var cameraGo = Camera.main != null ? Camera.main.gameObject : new GameObject("Main Camera");
            var camera = cameraGo.GetComponent<Camera>();
            if (camera == null) camera = cameraGo.AddComponent<Camera>();
            cameraGo.tag = "MainCamera";
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = 900f;
            camera.fieldOfView = 38f;
            camera.clearFlags = CameraClearFlags.Skybox;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            data.renderShadows = true;
            if (cameraGo.GetComponent<AudioListener>() == null) cameraGo.AddComponent<AudioListener>();
            foreach (var extra in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) if (extra.gameObject != cameraGo) Destroy(extra);
            Cam = cameraGo.GetComponent<StrategyCamera>();
            if (Cam == null) Cam = cameraGo.AddComponent<StrategyCamera>();
            Cam.CollisionMask = 0;
            Cam.MinDistance = 9f;
            // t83u: the city camera stays over the land: zoom out to a whole-city view at most, pan only over the walls
            // and their fields, and never tilt so low that the horizon (and the void past the terrain) shows
            Cam.MaxDistance = CityMaxDistance;
            Cam.MinPitch = CityMinPitch;
            SetPanLimits();
            Cam.Clicked += OnClick;
            Cam.BandChanged += band => { if (Hud != null) Hud.Band.text = BandName(band); };
            Cam.Focus = CastleFocus();
            Cam.Distance = CityStartDistance;
            Cam.Pitch = 50f;
        }

        /// <summary>M10c: the camera pans over the unlocked land, the walls and the river grounds south of them.</summary>
        private void SetPanLimits()
        {
            float half = CityTerrain.Half;
            Cam.PanMin = new Vector2(CityTerrain.Center.x - half - 12f, CityTerrain.Center.z - half - CityTerrain.SouthBand - 8f);
            Cam.PanMax = new Vector2(CityTerrain.Center.x + half + 12f, CityTerrain.Center.z + half + 12f);
        }

        /// <summary>The city opens close on the keep; the farthest zoom still shows only the walls and the fields around them.</summary>
        public const float CityStartDistance = 30f, CityMaxDistance = 85f, CityMinPitch = 42f;

        /// <summary>Into the city: close on the keep, with the city's zoom, tilt and pan limits.</summary>
        public void EnterCityCamera()
        {
            Cam.MaxDistance = CityMaxDistance;
            Cam.MinPitch = CityMinPitch;
            Cam.Pitch = 50f;
            Cam.Yaw = 35f;
            Cam.FocusOn(CastleFocus(), CityStartDistance);
        }

        private static Vector3 CastleFocus()
        {
            return CityTerrain.KeepCenter;
        }

        // ---------------- loop ----------------

        private void Update()
        {
            if (_city == null || Hud == null) return;
            if (_placing != null && PlacementGrid.Instance != null && PlacementGrid.Instance.OverlayVisible && Camera.main != null)
            {
                // the X / check / turn buttons ride just south of the footprint on screen
                // the point just south of the plot, in the camera's pixels (the HUD converts with its own canvas camera)
                var sp = Camera.main.WorldToScreenPoint(PlacementGrid.Instance.OverlayAnchor);
                Hud.PlacementAt(new Vector2(sp.x, sp.y), _placeOk, _placeNote);
            }
            if (Time.unscaledTime > _nextPoll && !Field.IsOpen)
            {
                _nextPoll = Time.unscaledTime + (Api.IsOffline ? 5f : 20f);
                Refresh();
            }
            if (string.IsNullOrEmpty(_selectedId)) return;
            var building = FindBuilding(_selectedId);
            if (building == null || !building.busy || string.IsNullOrEmpty(building.finishesAt)) return;
            if (DateTime.TryParse(building.finishesAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var finish))
            {
                var now = _serverNow + (DateTime.UtcNow - _receivedAt);
                var left = finish.ToUniversalTime() - now;
                if (left.TotalSeconds < 0)
                {
                    Hud.Detail.text = "The masons are setting the last stones.";
                    Refresh();
                    return;
                }
                Hud.Detail.text = "Masons at work — level " + building.nextLevel + " in <color=#EEC261>" + FormatSpan(left) + "</color>.";
            }
        }

        // ---------------- sign-in ----------------

        /// <summary>PLAY follows the realm switch: the phone's own kingdom, or a guest castle on the online server.</summary>
        private void Play()
        {
            if (Hud.Realm == "online") Guest(); else PlayOffline();
        }

        /// <summary>Asks the server in the address box for /health without signing in.</summary>
        private void TestServer()
        {
            ApplyServerField();
            Hud.ServerNote.text = "Knocking on " + Api.BaseUrl + " (a sleeping free server can take a minute)...";
            Api.Health(text => Hud.ServerNote.text = "<color=#8CDB73>Online:</color> " + text, error => Hud.ServerNote.text = "<color=#F26B59>No answer:</color> " + error);
        }

        /// <summary>Back to the title screen to pick the other realm. The phone save and the server account both stay.</summary>
        private void SwitchRealm()
        {
            PlayerPrefs.Save();
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Starts (or resumes) the single-player kingdom saved on this device.</summary>
        public void PlayOffline()
        {
            Loading.Begin("Opening your kingdom", PlayOffline, Hud.ShowLogin);
            if (Api.Offline == null) Api.Offline = new OfflineRealm();
            Hud.ShowStatus("Opening your kingdom...");
            Api.Guest(_deviceId, Hud.NameField != null ? Hud.NameField.text : "", SignedIn, Fail);
        }

        private void Guest()
        {
            ApplyServerField();
            Api.Offline = null;
            Loading.Begin("Knocking on the server's gate", Guest, Hud.ShowLogin);
            Hud.ShowStatus("Asking the server for a guest castle...");
            Api.Guest(_deviceId, Hud.NameField.text, SignedIn, Fail);
        }

        private void Login()
        {
            ApplyServerField();
            Api.Offline = null;
            Loading.Begin("Signing in", Login, Hud.ShowLogin);
            Hud.ShowStatus("Signing in...");
            Api.Login(Hud.EmailField.text, Hud.PasswordField.text, SignedIn, Fail);
        }

        private void Register()
        {
            ApplyServerField();
            Api.Offline = null;
            Loading.Begin("Registering your house", Register, Hud.ShowLogin);
            Hud.ShowStatus("Registering...");
            Api.Register(Hud.EmailField.text, Hud.PasswordField.text, Hud.NameField.text, SignedIn, Fail);
        }

        private void SignedIn(AuthDto auth)
        {
            Api.AccessToken = auth.accessToken;
            Loading.SignedIn();
            if (!Api.IsOffline)
            {
                PlayerPrefs.SetString("castlewars.access", auth.accessToken);
                PlayerPrefs.SetString("castlewars.refresh", auth.refreshToken);
            }
            Hud.ShowStatus("Welcome, " + auth.displayName + ".");
            Hud.RealmLine.text = Api.IsOffline ? "Realm: <color=#EEC261>this phone</color>\n(offline save, bot lords)" : "Realm: <color=#8DB8FF>online</color>\n" + Api.BaseUrl;
            EnterCityCamera();
            Refresh();
            // the campaign intro greets a lord who has not sworn the oath yet
            if (!ShotDirector.Enabled)
            {
                Api.Progress(reply =>
                {
                    // t84u: a new lord sees the cart arrive at the ruin, then the King's advisor guides the first builds
                    if (reply.progress != null && reply.progress.campaign != null && reply.progress.campaign.index == 0 && !IntroCinematic.Seen) Intro = IntroCinematic.Play(this, null);
                }, _ => { });
            }
        }

        // ---------------- city ----------------

        private float _mailPollAt;

        public void Refresh()
        {
            if (_refreshing) return;
            _refreshing = true;
            Api.GetCity(city =>
            {
                _refreshing = false;
                ApplyCity(city);
                Tracker?.Refresh();
                // M13: the unread-mail badge, at most every 30 s
                if (Social != null && !Social.IsOpen && Time.unscaledTime >= _mailPollAt) { _mailPollAt = Time.unscaledTime + 30f; Social.Refresh(); }
            }, message =>
            {
                _refreshing = false;
                Fail(message);
            });
        }

        private void ApplyCity(CityPayloadDto city)
        {
            Loading?.Arrived();
            var before = _city;
            _city = city;
            if (DateTime.TryParse(city.serverNow, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var serverNow))
            {
                _serverNow = serverNow.ToUniversalTime();
                _receivedAt = DateTime.UtcNow;
            }
            // M10c: the valley, walls and click grid follow the unlocked land
            int land = city.grid != null && city.grid.size > 0 ? city.grid.size : CityGrid.StartSize;
            if (land != CityTerrain.LandSize)
            {
                CityTerrain.SetLand(land);
                _layoutSignature = null;
                if (Cam != null) SetPanLimits();
            }
            Hud.ShowCity(city);
            if (Citizens != null) Citizens.SetMood(MoodOf(city));
            Hud.Band.text = BandName(ZoomBands.FromDistance(Cam.Distance));
            Rebuild(city);
            if (!string.IsNullOrEmpty(_selectedId)) ShowBuilding(FindBuilding(_selectedId));
            if (before != null && before.accountId == city.accountId) { Celebrate(before, city); Accrue(before, city); }
        }

        // ---------------- t87u feel ----------------

        private readonly Dictionary<string, BuildingView> _views = new Dictionary<string, BuildingView>();
        private RectTransform _fxLayer;

        /// <summary>A layer under the city HUD for build bars and flying icons (hidden with the HUD in the region and intro).</summary>
        public RectTransform FxLayer
        {
            get
            {
                if (_fxLayer == null)
                {
                    _fxLayer = UiSkin.Rect(Hud.CityRoot.transform, "Fx layer", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                    _fxLayer.SetAsFirstSibling();
                }
                return _fxLayer;
            }
        }

        public DateTime ServerNow => _serverNow + (DateTime.UtcNow - _receivedAt);

        /// <summary>Halls that finished since the last payload get the light beam, flecks and Power +X; a keep level-up opens the splash.</summary>
        private void Celebrate(CityPayloadDto before, CityPayloadDto after)
        {
            if (after.buildings == null || Field.IsOpen) return;
            var old = new Dictionary<string, int>();
            if (before.buildings != null) foreach (var b in before.buildings) old[b.id] = b.level;
            int power = after.power - before.power;
            bool first = true;
            foreach (var b in after.buildings)
            {
                int was = old.TryGetValue(b.id, out var l) ? l : 0;
                if (b.level <= was) continue;
                var at = CityTerrain.CellCenter(b.x, b.y, b.width, b.height);
                float h = _views.TryGetValue(b.id, out var v) && v != null ? ArtLibrary.LocalBounds(v.gameObject).size.y : 8f;
                CityFx.Celebrate(at, h, first && power > 0 ? "POWER +" + power.ToString("N0", CultureInfo.InvariantCulture) : "LEVEL " + b.level);
                if (first) GameAudio.Play(Sfx.Complete);
                first = false;
                if (b.kind == "RoyalCastle") StartCoroutine(Later(2.2f, () => KeepSplash(b.level)));
            }
        }

        private static System.Collections.IEnumerator Later(float seconds, Action act)
        {
            yield return new WaitForSecondsRealtime(seconds);
            act();
        }

        public void KeepSplash(int level)
        {
            var cards = new List<(Sprite, string, string)>();
            foreach (var def in BuildingCatalog.All)
                if (def.MinCastleLevel == level && def.Id != BuildingId.RoyalCastle) cards.Add((CityHud.BuildingIcon(def.Id.ToString()), def.Name, def.Summary));
            string line = cards.Count > 0 ? "New halls can be raised in your city" : "Every hall may now rise to level " + level;
            if (cards.Count == 0) cards.Add((CityHud.BuildingIcon("RoyalCastle"), "Higher halls", "Halls can now be upgraded up to the keep's level."));
            CityFx.Splash(Hud.SafeRoot, "THE KEEP RISES", "KEEP LEVEL " + level, line, cards);
        }

        public void RewardSplash(string quest, List<(string id, double amount)> granted, string items)
        {
            var cards = new List<(Sprite, string, string)>();
            foreach (var (id, amount) in granted) cards.Add((IconFactory.Resource(id), "+" + amount.ToString("N0", CultureInfo.InvariantCulture), CityHud.ResourceName(id)));
            if (!string.IsNullOrEmpty(items)) cards.Add((UiSkin.Ticket, "ITEMS", items));
            CityFx.Splash(Hud.SafeRoot, "QUEST COMPLETE", "REWARDS", quest, cards);
        }

        // Every payload settles production on the server, so the polls between COLLECT presses already banked the harvest;
        // keep the rises seen since the last press so the press can show what the halls brought in.
        private readonly Dictionary<string, float> _harvest = new Dictionary<string, float>();

        private void Accrue(CityPayloadDto before, CityPayloadDto after)
        {
            if (before.resources == null || after.resources == null) return;
            foreach (var r in after.resources)
                foreach (var o in before.resources)
                    if (o.id == r.id && r.amount > o.amount) _harvest[r.id] = (_harvest.TryGetValue(r.id, out var h) ? h : 0f) + (r.amount - o.amount);
        }

        /// <summary>COLLECT: icons pop out of the halls that made each resource and fly to its purse chip.</summary>
        private void FlyHarvest(CityPayloadDto before, CityPayloadDto after)
        {
            if (before == null || before.resources == null || after.resources == null || after.buildings == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            float delay = 0f;
            foreach (var r in after.resources)
            {
                float gain = _harvest.TryGetValue(r.id, out var g) ? g : 0f;
                if (gain < 1f) continue;
                string kind = r.id == "food" ? "Farm" : r.id == "water" ? "Well" : r.id == "lumber" ? "LumberMill" : r.id == "stone" ? "StoneQuarry" : r.id == "ore" ? "IronMine" : r.id == "gold" ? "GoldMine" : null;
                var chip = FindChip(r.id);
                int shown = 0;
                foreach (var b in after.buildings)
                {
                    if (b.kind != kind || shown >= 3) continue;
                    var at = CityTerrain.CellCenter(b.x, b.y, b.width, b.height) + Vector3.up * 4f;
                    var sp = cam.WorldToScreenPoint(at);
                    if (sp.z <= 0f) continue;
                    // a hall off screen still sends its icons in from the nearest edge
                    sp.x = Mathf.Clamp(sp.x, cam.pixelWidth * 0.12f, cam.pixelWidth * 0.80f);
                    sp.y = Mathf.Clamp(sp.y, cam.pixelHeight * 0.14f, cam.pixelHeight * 0.72f);
                    CityFx.FlyIcons(this, FxLayer, sp, chip, IconFactory.Resource(r.id), 4, delay);
                    if (shown == 0) CityFx.FloatText(at + Vector3.up * 2f, "+" + Mathf.RoundToInt(gain).ToString("N0", CultureInfo.InvariantCulture), new Color(0.65f, 1f, 0.55f), 7f, 2f);
                    shown++; delay += 0.08f;
                }
            }
            _harvest.Clear();
        }

        private RectTransform FindChip(string id)
        {
            foreach (var t in Hud.CityRoot.GetComponentsInChildren<RectTransform>(true))
                if (t.name == id && t.parent != null && t.parent.name == "Resources") return t;
            return null;
        }

        private void Rebuild(CityPayloadDto city)
        {
            var signature = Signature(city);
            if (signature == _layoutSignature) return;
            _layoutSignature = signature;
            for (int i = _buildings.childCount - 1; i >= 0; i--)
            {
                var child = _buildings.GetChild(i).gameObject;
                if (child == _ghost) continue;
                Destroy(child);
            }
            _views.Clear();
            foreach (var bar in FxLayer.GetComponentsInChildren<BuildBar>(true)) Destroy(bar.gameObject);
            var doors = new List<Vector3>();
            var footprints = new List<RectInt>();
            var castle = new RectInt(CityGrid.CastleX, CityGrid.CastleY, 6, 6);
            if (city.buildings != null)
            {
                foreach (var b in city.buildings)
                {
                    var size = CityGrid.Rotated(b.width, b.height, b.rotation);
                    var view = BuildingVisuals.Create(_buildings, b.id, b.kind, b.level, b.x, b.y, size.w, size.h, b.bespokeMesh, b.busy, false, b.rotation);
                    view.Rotation = b.rotation;
                    _views[b.id] = view;
                    if (b.busy && DateTime.TryParse(b.finishesAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var done))
                    {
                        var finish = done.ToUniversalTime();
                        float left = (float)(finish - ServerNow).TotalSeconds;
                        BuildBar.Create(FxLayer, view.transform, ArtLibrary.LocalBounds(view.gameObject).size.y + 1.5f, finish, Mathf.Max(left, b.nextSeconds), () => ServerNow);
                    }
                    var rect = new RectInt(b.x, b.y, size.w, size.h);
                    footprints.Add(rect);
                    if (b.kind == "RoyalCastle") castle = rect;
                    if (!BuildingVisuals.IsTile(b.kind)) doors.Add(CityTerrain.CellCenter(b.x, b.y, b.width, b.height));
                }
            }
            int wallLevel = 0;
            if (city.buildings != null) foreach (var b in city.buildings) if (b.kind == "CityWalls") wallLevel = b.level;
            CityRampart.Build(_buildings, wallLevel);
            if (CityTerrain.Instance != null) CityTerrain.Instance.PaintCity(footprints, castle);
            CityDecor.Build(_buildings, footprints, castle);
            var halls = new List<RectInt>();
            foreach (var f in footprints) if (!f.Equals(castle)) halls.Add(f);
            Citizens.Retarget(doors, halls);
            Citizens.SetMood(MoodOf(city));
            var gate = CityTerrain.CellCenter(castle.x, castle.y, castle.width, castle.height);
            var facing = Quaternion.Euler(0f, BuildingVisuals.FacingYaw, 0f) * Vector3.forward;
            Citizens.PlaceGuards(gate + facing * (castle.width * CityTerrain.Cell * 0.5f + 2.2f), BuildingVisuals.FacingYaw);
            Life.Rebuild(city, _views);
        }

        private static string Signature(CityPayloadDto city)
        {
            if (city.buildings == null) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var b in city.buildings) sb.Append(b.id).Append(':').Append(b.level).Append(b.busy ? "b" : "").Append('@').Append(b.x).Append(',').Append(b.y).Append('r').Append(b.rotation).Append(';');
            if (city.grid != null) sb.Append("land").Append(city.grid.size);
            return sb.ToString();
        }

        private void OnClick(BuildingView view, int x, int y)
        {
            if (Field.IsOpen) return;
            if (_placing != null)
            {
                // M10c: while placing, a tap anywhere on the land moves the footprint there (snapped to the tile)
                if (view != null) { x = view.CellX; y = view.CellY; }
                MovePlacement(x, y);
                return;
            }
            if (view != null)
            {
                ClearGhost();
                _selectedId = view.InstanceId;
                _cellX = -1;
                Cam.FocusOn(view.transform.position, Mathf.Min(Cam.Distance, ZoomBands.DefaultDistance(ZoomBand.CloseUp) + 6f));
                ShowBuilding(FindBuilding(view.InstanceId));
            }
            else
            {
                _selectedId = null;
                _cellX = x;
                _cellY = y;
                ShowCell(x, y);
            }
        }

        public void Select(string kind)
        {
            if (_city == null || _city.buildings == null) return;
            foreach (var b in _city.buildings)
            {
                if (b.kind != kind) continue;
                _selectedId = b.id;
                ShowBuilding(b);
                return;
            }
        }

        /// <summary>GO (castle needs, chapter tasks): fly the camera to that hall and open its card, or, when it is not
        /// built yet, to the free plot nearest the keep with the build menu on that hall.</summary>
        public void GoTo(string kind)
        {
            if (_city?.buildings == null) return;
            foreach (var b in _city.buildings)
                if (b.kind == kind && _views.TryGetValue(b.id, out var view) && view != null) { OnClick(view, b.x, b.y); return; }
            if (KingGuide.FreeCell(_city, kind, out int x, out int y))
            {
                Cam.FocusOn(CityTerrain.CellCenter(x, y, 2, 2), Mathf.Min(Cam.Distance, ZoomBands.DefaultDistance(ZoomBand.CloseUp) + 10f));
                OpenPlot(x, y, kind);
            }
        }

        /// <summary>Opens the build strip for an empty plot, as a tap on the ground does.</summary>
        public void OpenPlot(int x, int y, string previewKind = null)
        {
            OnClick(null, x, y);
            if (!string.IsNullOrEmpty(previewKind)) Hud.SelectBuild(previewKind);
        }

        /// <summary>M10b: which store is empty, for the bubbles over the villagers.</summary>
        public static string MoodOf(CityPayloadDto city)
        {
            if (city == null || city.happiness >= 100 || city.resources == null) return "";
            float food = 1f, water = 1f;
            foreach (var r in city.resources) { if (r.id == "food") food = r.amount; if (r.id == "water") water = r.amount; }
            return food <= 0f && water <= 0f ? "both" : water <= 0f ? "water" : food <= 0f ? "food" : "";
        }

        private void ShowBuilding(BuildingDto building)
        {
            Hud.SetBuildChoices(null, null, null);
            if (building == null)
            {
                Deselect();
                return;
            }
            string body;
            if (building.busy) body = "Masons at work on level " + building.nextLevel + ".";
            else if (building.level >= BuildingCatalog.MaxLevel) body = "This hall stands at its full height.";
            else body = "Next: level " + building.nextLevel + " · " + FormatSpan(TimeSpan.FromSeconds(building.nextSeconds)) + (string.IsNullOrEmpty(building.blockMessage) ? "" : "\n<color=#F26B59>" + building.blockMessage + "</color>");
            // production by level and time (t75u): what the hall makes per hour now and after the upgrade
            if (building.perHour != null && building.perHour.Length > 0)
            {
                var now = string.Join(", ", System.Array.ConvertAll(building.perHour, p => p.amount.ToString("N0") + " " + p.id + "/h"));
                var next = building.nextPerHour != null && building.nextPerHour.Length > 0 && building.level < BuildingCatalog.MaxLevel
                    ? "  →  " + string.Join(", ", System.Array.ConvertAll(building.nextPerHour, p => p.amount.ToString("N0") + "/h")) : "";
                body = "<color=#8CDB73>Makes " + now + next + "</color>\n" + body;
            }
            // M10b: the keep and houses show the people: citizens, happiness and what is wrong
            if ((building.kind == "RoyalCastle" || building.kind == "House") && _city != null)
            {
                string col = _city.happiness >= 100 ? "#8CDB73" : _city.happiness >= 50 ? "#E8B04A" : "#F26B59";
                body = "<color=" + col + ">Citizens " + _city.citizens + " · Happiness " + _city.happiness + "% · " + (_city.mood ?? "") + "</color>\n" + body;
            }
            // M11: a level-0 hall with no masons is a ruin (the keep) or a damaged starter: it is repaired, not upgraded
            string button = building.busy ? "SPEED UP" : building.level >= BuildingCatalog.MaxLevel ? "" : building.level == 0 ? "REPAIR" : "UPGRADE";
            Hud.ShowHall(building.name + "  <size=70%><color=#EEC261>Lv " + building.level + "</color></size>", CityHud.BuildingIcon(building.kind), body,
                building.busy ? "" : CityHud.CostLine(building.costs, _city), button, building.busy || building.canUpgrade || building.kind == "RoyalCastle");
            Hud.ShowTrain(TrainingPanel.IsDrillHall(building.kind) && building.level >= 1);
            if (building.kind == "RoyalCastle" && _city?.grid != null)
            {
                var g = _city.grid;
                string landLine = "Land " + g.size + "×" + g.size + " tiles (4 m)";
                if (g.nextSize > 0) landLine += " · next " + g.nextSize + "×" + g.nextSize + " at keep " + g.nextKeepLevel + ": " + CityHud.CostLine(g.nextCosts, _city);
                Hud.Detail.text = landLine + "\n" + Hud.Detail.text;
                Hud.ShowExpand(g.nextSize > 0, g.nextSize > 0 && _city.castleLevel >= g.nextKeepLevel);
                Tracker?.Mark("t06_inspect"); // the keep's card lists what the next level needs
            }
            Hud.ShowWorks(building.canMove, building.kind != "RoyalCastle", string.IsNullOrEmpty(building.demolishBlock), building.busy);
        }

        /// <summary>M10c: buy the next ring of land (server-checked: keep level and cost).</summary>
        private void ExpandLand()
        {
            _pending++;
            Api.UnlockLand("land-" + Guid.NewGuid().ToString("N"), city =>
            {
                _pending--;
                Hud.ShowStatus("Your grounds now reach " + (city.grid != null ? city.grid.size + "×" + city.grid.size : "further") + " tiles.");
                ApplyCity(city);
            }, message => { _pending--; Fail(message); });
        }

        private void ShowCell(int x, int y)
        {
            Hud.HideHall();
            if (_city == null || _city.buildOptions == null) return;
            PlacementGrid.Instance.ShowPlot(x, y, 2, 2, true);
            Hud.SetBuildChoices(_city.buildOptions, Preview, BuildSelected);
        }

        private void Preview(string kind)
        {
            ClearGhost();
            var option = FindOption(kind);
            if (option == null || _cellX < 0) return;
            _pickedKind = kind;
            bool ok = option.available && LocalCheck(option, _cellX, _cellY, 0) == "";
            PlacementGrid.Instance.ShowPlot(_cellX, _cellY, option.width, option.height, ok);
            _ghost = BuildingVisuals.Create(_buildings, "ghost", option.kind, 1, _cellX, _cellY, option.width, option.height, option.bespokeMesh, false, true).gameObject;
            _ghost.name = "Preview " + option.kind;
            foreach (var c in _ghost.GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        private bool Overlaps(int x, int y, int w, int h)
        {
            if (_city == null || _city.buildings == null) return false;
            var r = new RectInt(x, y, w, h);
            foreach (var b in _city.buildings)
            {
                if (_movingId != null && b.id == _movingId) continue;
                var size = CityGrid.Rotated(b.width, b.height, b.rotation);
                if (r.Overlaps(new RectInt(b.x, b.y, size.w, size.h))) return true;
            }
            return false;
        }

        /// <summary>
        /// M10c: the same ground rule the server runs (CityEngine.CheckGround), on the client's copy, for the overlay's colour:
        /// "" when free, else out_of_bounds, terrain or overlap. The server still decides.
        /// </summary>
        private string LocalCheck(BuildOptionDto option, int x, int y, int rotation)
        {
            if (option == null) return RuleCodes.UnknownBuilding;
            var size = CityGrid.Rotated(option.width, option.height, rotation);
            int land = _city?.grid != null && _city.grid.size > 0 ? _city.grid.size : CityGrid.StartSize;
            if (!CityGrid.InPlay(land, x, y, size.w, size.h)) return RuleCodes.OutOfBounds;
            if (!CityGrid.Buildable(x, y, size.w, size.h)) return RuleCodes.Terrain;
            if (Overlaps(x, y, size.w, size.h)) return RuleCodes.Overlap;
            return "";
        }

        private static string GroundNote(string code)
        {
            if (code == RuleCodes.OutOfBounds) return "Outside your land";
            if (code == RuleCodes.Terrain) return "Not in the river";
            if (code == RuleCodes.Overlap) return "Ground taken";
            return "";
        }

        // ---------------- M10c placement mode ----------------

        private string _placing;
        private int _placeX, _placeY, _placeRot;

        /// <summary>The footprint, ghost and X / check / turn buttons for a hall picked in the build menu.</summary>
        private void BeginPlacement(string kind, int x, int y)
        {
            var option = FindOption(kind);
            if (option == null) return;
            if (kind == "LumberMill") Tracker?.Mark("t03_catalog");
            Hud.SetBuildChoices(null, null, null);
            Hud.HideHall();
            _placing = kind;
            _placeRot = 0;
            // start on the tapped tile, or the nearest free plot when that one is blocked
            if (LocalCheck(option, x, y, 0) != "" && KingGuide.FreeCell(_city, kind, out int fx, out int fy) && (Mathf.Abs(fx - x) + Mathf.Abs(fy - y) < 12 || LocalCheck(option, x, y, 0) == RuleCodes.OutOfBounds)) { x = fx; y = fy; }
            Hud.ShowPlacement(true, ConfirmPlacement, CancelPlacement, RotatePlacement);
            MovePlacement(x, y);
        }

        private void MovePlacement(int x, int y)
        {
            var option = PlacingOption();
            if (option == null) { CancelPlacement(); return; }
            var size = CityGrid.Rotated(option.width, option.height, _placeRot);
            // the tap is the footprint's centre tile for bigger halls
            _placeX = x - (size.w - 1) / 2; _placeY = y - (size.h - 1) / 2;
            string why = option.available ? LocalCheck(option, _placeX, _placeY, _placeRot) : option.blockCode;
            if (_ghost != null) Destroy(_ghost);
            _ghost = BuildingVisuals.Create(_buildings, "ghost", option.kind, _movingId != null ? Mathf.Max(1, _movingLevel) : 1, _placeX, _placeY, size.w, size.h, option.bespokeMesh, false, true, _placeRot).gameObject;
            _ghost.name = "Preview " + option.kind;
            foreach (var c in _ghost.GetComponentsInChildren<Collider>()) c.enabled = false;
            PlacementGrid.Instance.ShowPlacement(_placeX, _placeY, size.w, size.h, why == "");
            _placeOk = why == "";
            _placeNote = why == "" ? option.name + " · " + size.w + "×" + size.h : option.available ? GroundNote(why) : option.blockMessage;
        }

        private bool _placeOk;
        private string _placeNote = "";

        // ---------------- M15: move a hall with the placement overlay; demolish and cancel with a confirm ----------------

        private string _movingId;
        private int _movingLevel;
        private BuildOptionDto _movingOption;

        private BuildOptionDto PlacingOption() => _movingId != null ? _movingOption : FindOption(_placing);

        /// <summary>MOVE on a hall's card: the same footprint, ghost and X / check / turn buttons as a new hall, starting where it stands.</summary>
        public void BeginMove(BuildingDto b)
        {
            if (b == null || !b.canMove) return;
            Hud.SetBuildChoices(null, null, null);
            Hud.HideHall();
            _movingId = b.id;
            _movingLevel = b.level;
            _movingOption = new BuildOptionDto { kind = b.kind, name = b.name, width = b.width, height = b.height, bespokeMesh = b.bespokeMesh, available = true };
            if (_views.TryGetValue(b.id, out var view) && view != null) view.gameObject.SetActive(false);
            _placing = b.kind;
            _placeRot = b.rotation;
            Hud.ShowPlacement(true, ConfirmPlacement, CancelPlacement, RotatePlacement);
            var size = CityGrid.Rotated(b.width, b.height, b.rotation);
            MovePlacement(b.x + (size.w - 1) / 2, b.y + (size.h - 1) / 2);
            Hud.ShowStatus("Tap the ground where the " + b.name + " should stand, turn it, then press the check.", 3f);
        }

        private void EndMove()
        {
            if (_movingId != null && _views.TryGetValue(_movingId, out var view) && view != null) view.gameObject.SetActive(true);
            _movingId = null;
            _movingOption = null;
        }

        private void ConfirmMove()
        {
            string id = _movingId, name = _movingOption != null ? _movingOption.name : "hall";
            int x = _placeX, y = _placeY, rot = _placeRot;
            _pending++;
            Api.Move(id, x, y, rot, "move-" + Guid.NewGuid().ToString("N"), city =>
            {
                _pending--;
                EndMove();
                _placing = null;
                Hud.ShowPlacement(false);
                ClearGhost();
                PlacementGrid.Instance.Hide();
                ApplyCity(city);
                Hud.ShowStatus("The " + name + " now stands on its new plot.");
                GameAudio.Play(Sfx.Build);
            }, message =>
            {
                _pending--;
                Fail(message);
            });
        }

        public void AskDemolish(BuildingDto b)
        {
            if (b == null) return;
            if (!string.IsNullOrEmpty(b.demolishBlock)) { Hud.ShowStatus(b.demolishBlock, 4f); return; }
            Hud.Confirm("DEMOLISH " + b.name.ToUpperInvariant() + "?",
                "The " + b.name + " (level " + b.level + ") will be torn down and its plot cleared.\n<color=#F26B59>Nothing is refunded and this cannot be undone.</color>",
                "DEMOLISH", () => Demolish(b.id, b.name));
        }

        private void Demolish(string id, string name)
        {
            _pending++;
            Api.Demolish(id, "demolish-" + Guid.NewGuid().ToString("N"), city =>
            {
                _pending--;
                Deselect();
                ApplyCity(city);
                Hud.ShowStatus("The " + name + " is torn down. The plot is free.");
                GameAudio.Play(Sfx.Demolish);
            }, message => { _pending--; Fail(message); });
        }

        public void AskCancelWork(BuildingDto b)
        {
            if (b == null || !b.busy) return;
            string what = b.level >= 1 ? "Work on level " + b.nextLevel + " stops; the " + b.name + " stays at level " + b.level + "."
                : b.kind == "RoyalCastle" ? "The repair stops and the keep stays a ruin." : "The unfinished " + b.name + " is taken down and the plot cleared.";
            var parts = new List<string>();
            if (b.cancelRefund != null) foreach (var c in b.cancelRefund) if (c.amount > 0f) parts.Add(c.amount.ToString("N0", CultureInfo.InvariantCulture) + " " + c.id);
            string back = parts.Count > 0 ? string.Join(", ", parts) : "nothing";
            Hud.Confirm("CANCEL THE WORK?", what + "\nHalf the cost comes back: " + back, "STOP WORK", () => CancelWork(b.id));
        }

        private void CancelWork(string id)
        {
            _pending++;
            Api.CancelWork(id, "cancel-" + Guid.NewGuid().ToString("N"), city =>
            {
                _pending--;
                ApplyCity(city);
                var still = FindBuilding(id);
                if (still != null) ShowBuilding(still); else Deselect();
                Hud.ShowStatus("The masons down tools. Half the cost is back in the stores.");
                GameAudio.Play(Sfx.Collect);
            }, message => { _pending--; Fail(message); });
        }

        private void RotatePlacement()
        {
            if (_placing == null) return;
            _placeRot = (_placeRot + 90) % 360;
            var option = PlacingOption();
            var size = option != null ? CityGrid.Rotated(option.width, option.height, _placeRot) : (w: 1, h: 1);
            MovePlacement(_placeX + (size.w - 1) / 2, _placeY + (size.h - 1) / 2);
        }

        private void CancelPlacement()
        {
            EndMove();
            _placing = null;
            Hud.ShowPlacement(false);
            Deselect();
        }

        private void ConfirmPlacement()
        {
            if (_placing == null) return;
            if (!_placeOk) { Hud.ShowStatus(_placeNote, 2.5f); return; }
            if (_movingId != null) { ConfirmMove(); return; }
            string kind = _placing;
            var option = FindOption(kind);
            int x = _placeX, y = _placeY, rot = _placeRot;
            _pending++;
            Api.Place(kind, x, y, rot, "place-" + Guid.NewGuid().ToString("N"), city =>
            {
                _pending--;
                ApplyCity(city);
                var again = FindOption(kind);
                // roads and planters: keep laying, one tile further on
                if (option != null && option.instant && again != null && again.available)
                {
                    Hud.ShowStatus(option.name + " laid.");
                    GameAudio.Play(Sfx.Build, 0.6f);
                    MovePlacement(x + (rot == 90 || rot == 270 ? 0 : 1), y + (rot == 90 || rot == 270 ? 1 : 0));
                    return;
                }
                _placing = null;
                Hud.ShowPlacement(false);
                ClearGhost();
                PlacementGrid.Instance.Hide();
                _cellX = -1;
                Hud.ShowStatus("Masons are raising the " + (option != null ? option.name : kind) + ".");
                GameAudio.Play(Sfx.Build);
            }, message =>
            {
                _pending--;
                Fail(message);
            });
        }

        public void PlaceAt(string kind, int x, int y, Action done = null)
        {
            _cellX = x;
            _cellY = y;
            BuildSelected(kind, done);
        }

        /// <summary>BUILD in the menu opens the placement overlay (move, turn, then the check button places it).</summary>
        private void BuildSelected(string kind)
        {
            if (_cellX < 0) return;
            BeginPlacement(kind, _cellX, _cellY);
        }

        /// <summary>The shots and the guide: open the placement overlay on a tile and confirm it at once.</summary>
        public void PlaceWithOverlay(string kind, int x, int y, int rotation = 0)
        {
            _cellX = x; _cellY = y;
            BeginPlacement(kind, x, y);
            for (int r = 0; r < rotation; r += 90) RotatePlacement();
        }

        public void ConfirmPlacementForShots() => ConfirmPlacement();
        public void MovePlacementForShots(int x, int y) => MovePlacement(x, y);
        public void RotatePlacementForShots() => RotatePlacement();
        public bool PlacementOk => _placeOk;
        public bool Placing => _placing != null;

        private void BuildSelected(string kind, Action done)
        {
            if (_cellX < 0) return;
            _pending++;
            Api.Place(kind, _cellX, _cellY, "place-" + Guid.NewGuid().ToString("N"), city =>
            {
                _pending--;
                ClearGhost();
                Hud.SetBuildChoices(null, null, null);
                PlacementGrid.Instance.Hide();
                _cellX = -1;
                Hud.ShowStatus("Masons are raising the " + (FindOption(kind) != null ? FindOption(kind).name : kind) + ".");
                GameAudio.Play(Sfx.Build);
                ApplyCity(city);
                done?.Invoke();
            }, message =>
            {
                _pending--;
                Fail(message);
                done?.Invoke();
            });
        }

        public void UpgradeKind(string kind, Action done = null)
        {
            Select(kind);
            UpgradeSelected(done);
        }

        private void UpgradeSelected() => UpgradeSelected(null);

        private void UpgradeSelected(Action done)
        {
            if (string.IsNullOrEmpty(_selectedId)) return;
            _pending++;
            Api.Upgrade(_selectedId, "upgrade-" + Guid.NewGuid().ToString("N"), city =>
            {
                _pending--;
                Hud.ShowStatus("The masons begin the next level.");
                GameAudio.Play(Sfx.Build);
                ApplyCity(city);
                done?.Invoke();
            }, message =>
            {
                _pending--;
                Fail(message);
                done?.Invoke();
            });
        }

        public void Collect()
        {
            Tracker?.Mark("t02_harvest");
            Api.Collect("collect-" + Guid.NewGuid().ToString("N"), city =>
            {
                Hud.ShowStatus("Taxes and harvests counted.");
                GameAudio.Play(Sfx.Collect);
                var before = _city;
                ApplyCity(city); // also adds this press's own settle to the harvest
                FlyHarvest(before, city);
            }, Fail);
        }

        private void OpenField()
        {
            Deselect();
            Field.Open();
            Tracker?.Mark("t13_threat"); // the region panel lists the Ash Standard camps: strength, march time, loot
        }

        public void Deselect()
        {
            EndMove();
            if (_placing != null) { _placing = null; Hud.ShowPlacement(false); }
            _selectedId = null;
            _cellX = -1;
            ClearGhost();
            Hud.HideHall();
            Hud.SetBuildChoices(null, null, null);
            PlacementGrid.Instance.Hide();
        }

        private void Fail(string message)
        {
            if (_city != null) GameAudio.Play(Sfx.Error);
            Loading?.Failed(message);
            if (_city == null) Hud.ShowLogin();
            Hud.ShowStatus(message, 5f);
        }

        private void ToggleDay()
        {
            _fastDay = !_fastDay;
            Day.SetLength(_fastDay ? 40f : 480f);
            Hud.ShowStatus(_fastDay ? "Days pass quickly." : "Days pass at their usual pace.");
        }

        private void ApplyServerField()
        {
            if (Hud.ServerField != null && !string.IsNullOrEmpty(Hud.ServerField.text))
            {
                Api.BaseUrl = Hud.ServerField.text.Trim();
                PlayerPrefs.SetString("castlewars.server", Api.BaseUrl);
            }
        }

        private BuildingDto FindBuilding(string id)
        {
            if (_city == null || _city.buildings == null || string.IsNullOrEmpty(id)) return null;
            foreach (var b in _city.buildings) if (b.id == id) return b;
            return null;
        }

        private BuildOptionDto FindOption(string kind)
        {
            if (_city == null || _city.buildOptions == null) return null;
            foreach (var o in _city.buildOptions) if (o.kind == kind) return o;
            return null;
        }

        private void ClearGhost()
        {
            if (_ghost != null) Destroy(_ghost);
            _ghost = null;
            _pickedKind = null;
        }

        public static string FormatSpan(TimeSpan span)
        {
            if (span.TotalHours >= 1d) return (int)span.TotalHours + "h " + span.Minutes + "m";
            if (span.TotalMinutes >= 1d) return span.Minutes + "m " + span.Seconds + "s";
            return Math.Max(0, span.Seconds) + "s";
        }

        private static string BandName(ZoomBand band)
        {
            switch (band)
            {
                case ZoomBand.CloseUp: return "CLOSE-UP";
                case ZoomBand.City: return "CITY";
                case ZoomBand.Region: return "REGION";
                default: return "WORLD";
            }
        }

        /// <summary>The live free Render web service (srv-dc6mpudg1s2s73d3g1s0, Frankfurt). It sleeps after 15 idle minutes.</summary>
        public const string LiveServer = "https://castlewars-api.onrender.com";

        private static string LoadServerUrl()
        {
            var saved = PlayerPrefs.GetString("castlewars.server", "");
            // older builds saved the dev-box address; a phone can't reach that, so move it to the live realm
            if (!string.IsNullOrEmpty(saved) && !saved.Contains("127.0.0.1") && !saved.Contains("localhost")) return saved;
            return LiveServer;
        }
    }
}
