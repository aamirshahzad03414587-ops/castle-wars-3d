using System;
using System.Collections.Generic;
using System.Globalization;
using CastleWars.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// Builds the city scene in code and refuses to invent a castle the server did not send.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        private CityApi _api;
        private CityHud _hud;
        private StrategyCamera _camera;
        private CitizenPool _citizens;
        private DayNightCycle _day;
        private Transform _buildings;
        private CityPayloadDto _city;
        private DateTime _serverNow;
        private DateTime _receivedAt;
        private string _selectedId;
        private int _cellX = -1;
        private int _cellY = -1;
        private GameObject _ghost;
        private bool _fastDay;
        private bool _refreshing;
        private string _deviceId;

        private void Start()
        {
            _deviceId = PlayerPrefs.GetString("castlewars.device", "");
            if (string.IsNullOrEmpty(_deviceId))
            {
                _deviceId = "device-" + Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString("castlewars.device", _deviceId);
            }

            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();

            CityTerrain.Create();
            PlacementGrid.Create();
            _buildings = new GameObject("Buildings").transform;

            var lightGo = new GameObject("Sun");
            var sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            _day = lightGo.AddComponent<DayNightCycle>();
            _day.Sun = sun;

            var cameraGo = Camera.main != null ? Camera.main.gameObject : new GameObject("Main Camera");
            if (cameraGo.GetComponent<Camera>() == null) cameraGo.AddComponent<Camera>();
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.GetComponent<Camera>();
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 800f;
            _camera = cameraGo.GetComponent<StrategyCamera>();
            if (_camera == null) _camera = cameraGo.AddComponent<StrategyCamera>();
            var terrainLayer = LayerMask.NameToLayer("Terrain");
            _camera.CollisionMask = terrainLayer >= 0 ? 1 << terrainLayer : 0;
            _camera.Clicked += OnClick;
            _camera.BandChanged += band => { if (_hud != null) _hud.Band.text = BandName(band); };
            _camera.Focus = new Vector3(CityGrid.CastleX * CityTerrain.Cell, 0f, CityGrid.CastleY * CityTerrain.Cell);

            _citizens = CitizenPool.Create();
            _api = gameObject.AddComponent<CityApi>();
            _api.BaseUrl = LoadServerUrl();
            _hud = CityHud.Create();
            _hud.ServerField.text = _api.BaseUrl;
            _hud.OnGuest += Guest;
            _hud.OnLogin += Login;
            _hud.OnRegister += Register;
            _hud.OnCollect += Collect;
            _hud.OnField += () =>
            {
                var field = GetComponent<FieldPresenter>();
                if (field != null)
                {
                    _camera.FocusOn(FieldPresenter.Origin + new Vector3(6f, 0f, 8f));
                    field.Open();
                }
            };
            var presenter = gameObject.AddComponent<FieldPresenter>();
            presenter.Bind(_api, _camera);
            _hud.OnUpgrade += UpgradeSelected;
            _hud.OnBuild += BuildSelected;
            _hud.OnPreset += preset => GraphicsPresetApplier.Apply((GraphicsPreset)preset);
            _hud.OnToggleDay += ToggleDay;
            if (PlayerPrefs.HasKey("castlewars.preset")) GraphicsPresetApplier.Apply((GraphicsPreset)PlayerPrefs.GetInt("castlewars.preset"));
            else GraphicsPresetApplier.Apply(GraphicsPreset.High);
            _hud.ShowStatus("Sign in to raise the castle. Nothing on this hill is yours until the server says so.");
        }

        private void Update()
        {
            if (_city == null || _hud == null || string.IsNullOrEmpty(_selectedId)) return;
            var building = FindBuilding(_selectedId);
            if (building == null || !building.busy || string.IsNullOrEmpty(building.finishesAt)) return;
            if (DateTime.TryParse(building.finishesAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var finish))
            {
                var now = _serverNow + (DateTime.UtcNow - _receivedAt);
                var left = finish.ToUniversalTime() - now;
                if (left.TotalSeconds < 0)
                {
                    _hud.Detail.text = building.name + " should be finished. Asking the server.";
                    if (!_refreshing) Refresh();
                    return;
                }
                _hud.Detail.text = building.name + " level " + building.level + " — masons finish in " + Format(left) + ".\n" + building.blockMessage;
            }
        }

        private void Guest()
        {
            ApplyServerField();
            _hud.ShowStatus("Asking the server for a guest castle...");
            _api.Guest(_deviceId, _hud.NameField.text, SignedIn, Fail);
        }

        private void Login()
        {
            ApplyServerField();
            _hud.ShowStatus("Signing in...");
            _api.Login(_hud.EmailField.text, _hud.PasswordField.text, SignedIn, Fail);
        }

        private void Register()
        {
            ApplyServerField();
            _hud.ShowStatus("Registering...");
            _api.Register(_hud.EmailField.text, _hud.PasswordField.text, _hud.NameField.text, SignedIn, Fail);
        }

        private void SignedIn(AuthDto auth)
        {
            _api.AccessToken = auth.accessToken;
            PlayerPrefs.SetString("castlewars.access", auth.accessToken);
            PlayerPrefs.SetString("castlewars.refresh", auth.refreshToken);
            _hud.ShowStatus("Signed in as " + auth.displayName + ". Loading the city...");
            Refresh();
        }

        private void Refresh()
        {
            if (_refreshing) return;
            _refreshing = true;
            _api.GetCity(city =>
            {
                _refreshing = false;
                ApplyCity(city);
            }, message =>
            {
                _refreshing = false;
                Fail(message);
            });
        }

        private void ApplyCity(CityPayloadDto city)
        {
            _city = city;
            if (DateTime.TryParse(city.serverNow, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var serverNow))
            {
                _serverNow = serverNow.ToUniversalTime();
                _receivedAt = DateTime.UtcNow;
            }
            _hud.ShowCity(ResourceLine(city));
            _hud.Band.text = BandName(ZoomBands.FromDistance(_camera.Distance));
            Rebuild(city);
            if (!string.IsNullOrEmpty(_selectedId)) ShowBuilding(FindBuilding(_selectedId));
            else if (_cellX >= 0) ShowCell(_cellX, _cellY);
        }

        private void Rebuild(CityPayloadDto city)
        {
            for (int i = _buildings.childCount - 1; i >= 0; i--) Destroy(_buildings.GetChild(i).gameObject);
            var doors = new List<Vector3>();
            if (city.buildings != null)
            {
                for (int i = 0; i < city.buildings.Length; i++)
                {
                    var building = city.buildings[i];
                    BuildingVisuals.Create(_buildings, building.id, building.kind, building.level, building.x, building.y, building.width, building.height, building.bespokeMesh);
                    doors.Add(CityTerrain.CellCenter(building.x, building.y, building.width, building.height));
                }
            }
            _citizens.Retarget(doors);
        }

        private void OnClick(BuildingView view, int x, int y)
        {
            ClearGhost();
            if (view != null)
            {
                _selectedId = view.InstanceId;
                _cellX = -1;
                _camera.FocusOn(view.transform.position);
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

        private void ShowBuilding(BuildingDto building)
        {
            _hud.SetBuildChoices(null, null);
            if (building == null)
            {
                _hud.Detail.text = "That hall is gone. Refreshing.";
                return;
            }
            _hud.UpgradeLabel.text = building.level <= 0 ? "Building" : "Upgrade";
            _hud.UpgradeButton.interactable = building.canUpgrade;
            _hud.Detail.text = building.name + "  level " + building.level + "  stage " + building.stage
                + (building.bespokeMesh ? "" : "\nTEMPORARY mesh — this hall has no bespoke model yet.")
                + "\nNext level " + building.nextLevel + " takes " + building.nextSeconds + "s. " + CostLine(building.costs)
                + (string.IsNullOrEmpty(building.blockMessage) ? "" : "\n" + building.blockMessage);
        }

        private void ShowCell(int x, int y)
        {
            _hud.UpgradeButton.interactable = false;
            _hud.Detail.text = "Empty plot " + x + ", " + y + ". Choose a hall. The picture is a temporary preview.";
            if (_city == null || _city.buildOptions == null) return;
            _hud.SetBuildChoices(_city.buildOptions, kind =>
            {
                ClearGhost();
                var option = FindOption(kind);
                if (option == null) return;
                _ghost = BuildingVisuals.Create(_buildings, "ghost", option.kind, 1, x, y, option.width, option.height, option.bespokeMesh).gameObject;
                _ghost.name = "PREVIEW " + option.kind;
            });
        }

        private void BuildSelected(string kind)
        {
            if (_cellX < 0) return;
            var key = "place-" + Guid.NewGuid().ToString("N");
            _hud.Detail.text = "Asking the server to raise " + kind + "...";
            _api.Place(kind, _cellX, _cellY, key, city =>
            {
                ClearGhost();
                ApplyCity(city);
            }, Fail);
        }

        private void UpgradeSelected()
        {
            if (string.IsNullOrEmpty(_selectedId)) return;
            var key = "upgrade-" + Guid.NewGuid().ToString("N");
            _api.Upgrade(_selectedId, key, ApplyCity, Fail);
        }

        private void Collect()
        {
            _api.Collect("collect-" + Guid.NewGuid().ToString("N"), ApplyCity, Fail);
        }

        private void Fail(string message)
        {
            if (_city == null) _hud.ShowLogin();
            _hud.ShowStatus(message);
            _hud.Detail.text = message;
        }

        private void ToggleDay()
        {
            _fastDay = !_fastDay;
            _day.SetLength(_fastDay ? 40f : 480f);
        }

        private void ApplyServerField()
        {
            if (_hud.ServerField != null && !string.IsNullOrEmpty(_hud.ServerField.text))
            {
                _api.BaseUrl = _hud.ServerField.text.Trim();
                PlayerPrefs.SetString("castlewars.server", _api.BaseUrl);
            }
        }

        private BuildingDto FindBuilding(string id)
        {
            if (_city == null || _city.buildings == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < _city.buildings.Length; i++)
            {
                if (_city.buildings[i].id == id) return _city.buildings[i];
            }
            return null;
        }

        private BuildOptionDto FindOption(string kind)
        {
            if (_city == null || _city.buildOptions == null) return null;
            for (int i = 0; i < _city.buildOptions.Length; i++)
            {
                if (_city.buildOptions[i].kind == kind) return _city.buildOptions[i];
            }
            return null;
        }

        private void ClearGhost()
        {
            if (_ghost != null) Destroy(_ghost);
            _ghost = null;
        }

        private static string ResourceLine(CityPayloadDto city)
        {
            return city.displayName + "  ·  " + city.stateName
                + "   Food " + Stock(city, "food")
                + "   Wood " + Stock(city, "wood")
                + "   Stone " + Stock(city, "stone")
                + "   Iron " + Stock(city, "iron")
                + "   Gold " + Stock(city, "gold")
                + "   Tickets " + Amount(city, "tickets");
        }

        private static string Stock(CityPayloadDto city, string id)
        {
            return Mathf.FloorToInt(Amount(city, id)) + "/" + Mathf.FloorToInt(Cap(city, id));
        }

        private static float Amount(CityPayloadDto city, string id)
        {
            if (city.resources == null) return 0f;
            for (int i = 0; i < city.resources.Length; i++)
            {
                if (city.resources[i].id == id) return city.resources[i].amount;
            }
            return 0f;
        }

        private static float Cap(CityPayloadDto city, string id)
        {
            if (city.storage == null) return 0f;
            for (int i = 0; i < city.storage.Length; i++)
            {
                if (city.storage[i].id == id) return city.storage[i].cap;
            }
            return 0f;
        }

        private static string CostLine(CostDto[] costs)
        {
            if (costs == null || costs.Length == 0) return "";
            var text = "Cost";
            for (int i = 0; i < costs.Length; i++) text += " " + costs[i].amount + " " + costs[i].id;
            return text;
        }

        private static string Format(TimeSpan span)
        {
            if (span.TotalHours >= 1d) return (int)span.TotalHours + "h " + span.Minutes + "m";
            if (span.TotalMinutes >= 1d) return span.Minutes + "m " + span.Seconds + "s";
            return Math.Max(0, span.Seconds) + "s";
        }

        private static string BandName(ZoomBand band)
        {
            switch (band)
            {
                case ZoomBand.CloseUp: return "Close-up";
                case ZoomBand.City: return "City";
                case ZoomBand.Region: return "Region altitude";
                default: return "World altitude — the map of other castles is not in this build";
            }
        }

        private static string LoadServerUrl()
        {
            var saved = PlayerPrefs.GetString("castlewars.server", "");
            if (!string.IsNullOrEmpty(saved)) return saved;
            var path = System.IO.Path.Combine(Application.streamingAssetsPath, "server.json");
            if (path.Contains("://")) return "http://127.0.0.1:5088";
            if (!System.IO.File.Exists(path)) return "http://127.0.0.1:5088";
            var json = System.IO.File.ReadAllText(path);
            var marker = "\"baseUrl\"";
            var index = json.IndexOf(marker, StringComparison.Ordinal);
            if (index < 0) return "http://127.0.0.1:5088";
            var start = json.IndexOf('"', index + marker.Length);
            if (start < 0) return "http://127.0.0.1:5088";
            var end = json.IndexOf('"', start + 1);
            if (end < 0) return "http://127.0.0.1:5088";
            return json.Substring(start + 1, end - start - 1);
        }
    }
}
