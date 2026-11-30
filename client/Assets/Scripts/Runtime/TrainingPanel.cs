using System;
using System.Collections.Generic;
using System.Globalization;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// t87u part 2 (b): the training screen of a drill hall. The real animated soldier (the same rig the field uses)
    /// stands on a stone pedestal under a spotlight in a small stage far below the city, rendered live into the panel;
    /// tabs for the hall's troop types, the stats, a quantity slider with -/+ and MAX, the cost with checkmarks and the
    /// drill time from the shared TrainingRules, and TRAIN, which sends the real /api/field/train order.
    /// </summary>
    public sealed class TrainingPanel : MonoBehaviour
    {
        private const int StageLayer = 30;
        private GameBootstrap _game;
        private RectTransform _root, _tabs, _costs;
        private TextMeshProUGUI _head, _name, _stats, _count, _time, _block;
        private Slider _slider;
        private Button _train, _speed;
        private TextMeshProUGUI _queue;
        private string _hall;
        private UnitDefinition _unit;
        private int _hallLevel;

        private Transform _stage, _turn;
        private Camera _stageCam;
        private RenderTexture _rt;
        private CharacterRig _rig;
        private string _rigFor;
        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        public string Unit => _unit?.Id;
        public RenderTexture StageTexture => _rt;
        public Camera StageCamera => _stageCam;

        public static TrainingPanel Create(GameBootstrap game)
        {
            var p = new GameObject("Training").AddComponent<TrainingPanel>();
            p._game = game;
            p.Build();
            return p;
        }

        public static bool IsDrillHall(string kind) => kind == "Barracks" || kind == "ArcheryRange" || kind == "CavalryStables";

        private static CharacterRole RoleFor(string unitId)
        {
            switch (unitId)
            {
                case "spearman": return CharacterRole.Spearman;
                case "archer": return CharacterRole.Archer;
                case "cavalry": return CharacterRole.Cavalry;
                default: return CharacterRole.Swordsman;
            }
        }

        private void Build()
        {
            _root = UiSkin.Rect(_game.Hud.SafeRoot, "Training", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var dim = UiSkin.Image(_root, null, new Color(0f, 0f, 0f, 0.6f));
            dim.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            var card = UiSkin.Rect(_root, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1640f, 880f));
            UiSkin.Image(card, UiSkin.Panel);
            card.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
            var h = UiSkin.Rect(card, "Head", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(40f, -24f), new Vector2(-140f, 60f));
            _head = UiSkin.Text(h, "", 40f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            _head.textWrappingMode = TextWrappingModes.NoWrap; _head.overflowMode = TextOverflowModes.Overflow; _head.characterSpacing = 4f;
            UiSkin.Button(card, "X", new Vector2(1f, 1f), new Vector2(-50f, -50f), new Vector2(70f, 70f), Close, false, 30f);

            // the live stage
            var view = UiSkin.Rect(card, "Stage", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -96f), new Vector2(720f, 754f));
            UiSkin.Image(view, null, new Color(0.04f, 0.035f, 0.03f, 1f));
            var raw = UiSkin.Rect(view, "Live", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, -12f)).gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            _rt = new RenderTexture(700, 734, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1, name = "Training stage" };
            raw.texture = _rt;

            // right side: tabs, name, stats, quantity, cost, time, TRAIN
            _tabs = UiSkin.Rect(card, "Tabs", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(790f, -100f), new Vector2(-830f, 80f));
            var hl = _tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 14f; hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false;
            var nm = UiSkin.Rect(card, "Name", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(790f, -196f), new Vector2(-830f, 60f));
            _name = UiSkin.Text(nm, "", 46f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            var st = UiSkin.Rect(card, "Stats", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(790f, -262f), new Vector2(-830f, 120f));
            _stats = UiSkin.Text(st, "", 26f, UiSkin.Parchment, TextAlignmentOptions.TopLeft);

            var ql = UiSkin.Rect(card, "Qty label", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(790f, -400f), new Vector2(-830f, 40f));
            UiSkin.Text(ql, "QUANTITY", 26f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true).characterSpacing = 6f;
            var qc = UiSkin.Rect(card, "Count", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -394f), new Vector2(300f, 50f));
            _count = UiSkin.Text(qc, "", 38f, UiSkin.Parchment, TextAlignmentOptions.TopRight, true);
            _count.textWrappingMode = TextWrappingModes.NoWrap; _count.overflowMode = TextOverflowModes.Overflow;
            UiSkin.Button(card, "-", new Vector2(0f, 1f), new Vector2(830f, -490f), new Vector2(80f, 80f), () => Nudge(-1), false, 44f).name = "TrainMinus";
            UiSkin.Button(card, "+", new Vector2(1f, 1f), new Vector2(-250f, -490f), new Vector2(80f, 80f), () => Nudge(1), false, 44f).name = "TrainPlus";
            UiSkin.Button(card, "MAX", new Vector2(1f, 1f), new Vector2(-120f, -490f), new Vector2(140f, 80f), () => _slider.value = _slider.maxValue, false, 28f).name = "TrainMax";
            _slider = MakeSlider(card);

            var cl = UiSkin.Rect(card, "Cost label", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(790f, -560f), new Vector2(-830f, 40f));
            UiSkin.Text(cl, "COST", 26f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true).characterSpacing = 6f;
            _costs = UiSkin.Rect(card, "Costs", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(790f, -606f), new Vector2(-830f, 60f));
            var cg = _costs.gameObject.AddComponent<GridLayoutGroup>();
            cg.cellSize = new Vector2(190f, 56f); cg.spacing = new Vector2(12f, 0f);
            var tm = UiSkin.Rect(card, "Time", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(790f, 150f), new Vector2(-1200f, 50f));
            _time = UiSkin.Text(tm, "", 30f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft, true);
            var bl = UiSkin.Rect(card, "Block", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(790f, 60f), new Vector2(-1200f, 80f));
            _block = UiSkin.Text(bl, "", 24f, UiSkin.Bad, TextAlignmentOptions.MidlineLeft);
            _train = UiSkin.Button(card, "TRAIN", new Vector2(1f, 0f), new Vector2(-200f, 90f), new Vector2(320f, 110f), Train, true, 40f);
            _train.name = "TrainConfirm";
            _speed = UiSkin.Button(card, "SPEED UP", new Vector2(1f, 0f), new Vector2(-560f, 90f), new Vector2(260f, 90f), () => _game.Speed.Open("train"), false, 30f);
            _speed.name = "TrainSpeedUp";
            _queue = UiSkin.Text(UiSkin.Rect(card, "Queue", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(790f, -680f), new Vector2(-830f, 40f)), "", 24f, UiSkin.Muted, TextAlignmentOptions.TopLeft);
            _root.gameObject.SetActive(false);
        }

        private Slider MakeSlider(RectTransform card)
        {
            var rt = UiSkin.Rect(card, "Slider", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(890f, -470f), new Vector2(-1180f, 40f));
            var bg = UiSkin.Rect(rt, "Track", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 18f));
            UiSkin.Image(bg, null, new Color(0f, 0f, 0f, 0.6f));
            var fillArea = UiSkin.Rect(rt, "Fill area", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 18f));
            var fill = UiSkin.Rect(fillArea, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            UiSkin.Image(fill, null, new Color(1f, 0.78f, 0.3f));
            var handleArea = UiSkin.Rect(rt, "Handle area", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-40f, 0f));
            var handle = UiSkin.Rect(handleArea, "Handle", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 60f));
            var hi = UiSkin.Image(handle, UiSkin.ButtonGold);
            var s = rt.gameObject.AddComponent<Slider>();
            s.fillRect = fill; s.handleRect = handle; s.targetGraphic = hi;
            s.direction = Slider.Direction.LeftToRight; s.wholeNumbers = true; s.minValue = 1; s.maxValue = 10; s.value = 1;
            s.onValueChanged.AddListener(_ => Refresh());
            return s;
        }

        public void Open(string hallKind)
        {
            _hall = hallKind;
            _hallLevel = LevelOf(hallKind);
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            for (int i = _tabs.childCount - 1; i >= 0; i--) Destroy(_tabs.GetChild(i).gameObject);
            UnitDefinition first = null;
            foreach (var u in UnitCatalog.All)
            {
                if (u.Hall.ToString() != hallKind || !TrainingRules.IsDrillClass(u.Class)) continue;
                if (first == null) first = u;
                var unit = u;
                var tab = UiSkin.Button(_tabs, u.Name.ToUpperInvariant(), Vector2.zero, Vector2.zero, new Vector2(260f, 76f), () => Pick(unit), false, 28f);
                tab.name = "TrainTab_" + u.Id;
            }
            _head.text = BuildingCatalog.Get((BuildingId)Enum.Parse(typeof(BuildingId), hallKind)).Name.ToUpperInvariant() + "  <color=#E8DCC0>Lv " + _hallLevel + "</color>";
            EnsureStage();
            _stage.gameObject.SetActive(true);
            _game.Field?.Refresh();
            if (first != null) Pick(first);
        }

        public void Pick(string unitId) { if (UnitCatalog.TryGet(unitId, out var u)) Pick(u); }

        private void Pick(UnitDefinition unit)
        {
            _unit = unit;
            foreach (Transform t in _tabs)
                t.GetComponent<Image>().sprite = t.name == "TrainTab_" + unit.Id ? UiSkin.ButtonGold : UiSkin.ButtonSteel;
            _name.text = unit.Name;
            _stats.text = "Attack <color=#EEC261>" + unit.Attack + "</color>   Defense <color=#EEC261>" + unit.Defense + "</color>   Health <color=#EEC261>" + unit.Health + "</color>\n"
                + "Speed <color=#EEC261>" + unit.Speed.ToString("0.00") + "</color>   Range <color=#EEC261>" + unit.Range.ToString("0.#") + "</color>   Carries <color=#EEC261>" + unit.Load + "</color>   Upkeep <color=#EEC261>" + unit.UpkeepPerHour.ToString("0.##") + "</color> food/h";
            int afford = Affordable(unit);
            _slider.maxValue = Mathf.Max(1, Mathf.Min(TrainingRules.MaxCount, afford));
            _slider.value = Mathf.Clamp(Mathf.Min(10, afford), 1, (int)_slider.maxValue);
            Stand(unit);
            Refresh();
        }

        private void Nudge(int d) { _slider.value = Mathf.Clamp(_slider.value + d, _slider.minValue, _slider.maxValue); }

        private int LevelOf(string kind)
        {
            int have = 0;
            if (_game.City?.buildings != null) foreach (var b in _game.City.buildings) if (b.kind == kind && b.level > have) have = b.level;
            return have;
        }

        private float Have(string id)
        {
            if (_game.City?.resources == null) return 0f;
            foreach (var r in _game.City.resources) if (r.id == id) return r.amount;
            return 0f;
        }

        private int Affordable(UnitDefinition unit)
        {
            var one = UnitMath.TrainCost(unit, 1, 1);
            int best = TrainingRules.MaxCount;
            foreach (var id in ResourceIds.All)
            {
                decimal per = one[id];
                if (per <= 0m) continue;
                best = Mathf.Min(best, Mathf.FloorToInt(Have(ResourceIds.Key(id)) / (float)per));
            }
            return Mathf.Max(0, best);
        }

        private void Refresh()
        {
            if (_unit == null) return;
            int n = (int)_slider.value;
            _count.text = n + " <size=60%><color=#A89F8C>/ " + (int)_slider.maxValue + "</color></size>";
            var cost = UnitMath.TrainCost(_unit, n, 1);
            for (int i = _costs.childCount - 1; i >= 0; i--) Destroy(_costs.GetChild(i).gameObject);
            bool afford = true;
            foreach (var rid in ResourceIds.All)
            {
                decimal amount = cost[rid];
                if (amount <= 0m) continue;
                string id = ResourceIds.Key(rid);
                bool enough = Have(id) + 0.001f >= (float)amount;
                afford &= enough;
                var cell = UiSkin.Rect(_costs, id, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                var ic = UiSkin.Rect(cell, "Icon", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(50f, 50f));
                UiSkin.Image(ic, IconFactory.Resource(id)).preserveAspect = true;
                var tx = UiSkin.Rect(cell, "Amount", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
                tx.offsetMin = new Vector2(54f, 0f); tx.offsetMax = new Vector2(-40f, 0f);
                var t = UiSkin.Text(tx, CityHud.Short((int)amount), 26f, enough ? UiSkin.Parchment : UiSkin.Bad, TextAlignmentOptions.MidlineLeft, true);
                t.enableAutoSizing = true; t.fontSizeMin = 14f; t.fontSizeMax = 26f;
                var ck = UiSkin.Rect(cell, "Check", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(34f, 34f));
                UiSkin.Image(ck, CityHud.Mark(enough)).raycastTarget = false;
            }
            int secs = TrainingRules.DurationSeconds(_unit, n, _hallLevel);
            _time.text = "DRILL TIME  " + GameBootstrap.FormatSpan(TimeSpan.FromSeconds(secs));
            int castle = LevelOf("RoyalCastle");
            bool unlocked = _hallLevel >= 1 && UnitMath.CanTrain(castle, _hallLevel, _unit, 1);
            bool can = unlocked && afford;
            _block.text = !unlocked ? _unit.Name + " is still locked here." : !afford ? "The stores cannot cover that company." : "";
            _train.interactable = can;
            _train.GetComponent<Image>().sprite = can ? UiSkin.ButtonGold : UiSkin.ButtonDisabled;
        }

        private void Train()
        {
            if (_unit == null) return;
            int n = (int)_slider.value;
            string name = _unit.Name;
            _train.interactable = false;
            _game.Field.Train(_unit.Id, n, () =>
            {
                _game.Hud.ShowStatus("Drill sergeants take " + n + " recruits for " + name + ".");
                _game.Refresh();
                Close();
            });
        }

        public void Close()
        {
            _root.gameObject.SetActive(false);
            if (_stage != null) _stage.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (_game.City == null || _game.SelectedKind != _hall) { Close(); return; }
            if (_turn != null) _turn.Rotate(0f, 14f * Time.unscaledDeltaTime, 0f, Space.Self);
            int running = 0; string first = "";
            var data = _game.Field?.Data;
            if (data?.training != null)
                foreach (var o in data.training)
                    if (o.hall == _hall && DateTime.TryParse(o.finishesAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at) && at.ToUniversalTime() > _game.ServerNow)
                    { running++; if (first == "" ) first = o.count + " " + (UnitCatalog.TryGet(o.unitId, out var u) ? u.Name : o.unitId); }
            _speed.gameObject.SetActive(running > 0);
            _queue.text = running > 0 ? "In drill: " + first + (running > 1 ? " and " + (running - 1) + " more" : "") : "";
        }

        // ---------------- the stage ----------------

        private static void Layer(GameObject go) { foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = StageLayer; }

        private static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        private void EnsureStage()
        {
            if (_stage != null) return;
            _stage = new GameObject("Training stage").transform;
            _stage.position = new Vector3(0f, -800f, 0f);
            var floor = ArtLibrary.Tinted("LitBase", new Color(0.12f, 0.1f, 0.08f));
            var stone = ArtLibrary.Tinted("LitBase", new Color(0.55f, 0.52f, 0.48f));
            var stoneDark = ArtLibrary.Tinted("LitBase", new Color(0.36f, 0.34f, 0.31f));
            var gold = ArtLibrary.Tinted("LitBase", new Color(0.8f, 0.58f, 0.22f));
            Prim(PrimitiveType.Cylinder, _stage, new Vector3(0f, -0.05f, 0f), new Vector3(16f, 0.05f, 16f), floor);
            _turn = new GameObject("Turn").transform; _turn.SetParent(_stage, false);
            Prim(PrimitiveType.Cylinder, _turn, new Vector3(0f, 0.1f, 0f), new Vector3(3.6f, 0.1f, 3.6f), stoneDark);
            Prim(PrimitiveType.Cylinder, _turn, new Vector3(0f, 0.42f, 0f), new Vector3(2.9f, 0.22f, 2.9f), stone);
            Prim(PrimitiveType.Cylinder, _turn, new Vector3(0f, 0.66f, 0f), new Vector3(3.05f, 0.03f, 3.05f), gold);
            Prim(PrimitiveType.Cylinder, _turn, new Vector3(0f, 0.22f, 0f), new Vector3(3.15f, 0.025f, 3.15f), gold);
            // the spotlight's visible cone (a soft transparent shell) and the bright pool it throws
            var beam = new Material(ArtLibrary.Material("PlotGold")) { name = "Stage beam" };
            beam.color = new Color(1f, 0.9f, 0.65f, 0.05f);
            var cone = new GameObject("Beam").AddComponent<MeshFilter>();
            cone.transform.SetParent(_stage, false);
            cone.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            cone.mesh = Cone(1.75f, 0.25f, 7.5f, 28);
            cone.gameObject.AddComponent<MeshRenderer>().sharedMaterial = beam;
            var pool = new Material(beam) { name = "Stage pool" }; pool.color = new Color(1f, 0.88f, 0.6f, 0.06f);
            Prim(PrimitiveType.Cylinder, _stage, new Vector3(0f, 0.69f, 0f), new Vector3(3.0f, 0.005f, 3.0f), pool);

            var spot = new GameObject("Spot").AddComponent<Light>();
            spot.transform.SetParent(_stage, false);
            spot.transform.localPosition = new Vector3(0f, 8.2f, -0.4f);
            spot.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -1f, 0.05f));
            spot.type = LightType.Spot; spot.spotAngle = 34f; spot.innerSpotAngle = 18f; spot.range = 14f;
            spot.intensity = 26f; spot.color = new Color(1f, 0.9f, 0.72f); spot.shadows = LightShadows.None;
            spot.cullingMask = 1 << StageLayer;
            var rim = new GameObject("Rim").AddComponent<Light>();
            rim.transform.SetParent(_stage, false);
            rim.transform.localPosition = new Vector3(-2.5f, 3.5f, 3f);
            rim.type = LightType.Point; rim.range = 7f; rim.intensity = 8f; rim.color = new Color(0.55f, 0.65f, 1f);
            rim.cullingMask = 1 << StageLayer;

            var camGo = new GameObject("Stage camera");
            camGo.transform.SetParent(_stage, false);
            _stageCam = camGo.AddComponent<Camera>();
            _stageCam.cullingMask = 1 << StageLayer;
            _stageCam.clearFlags = CameraClearFlags.SolidColor;
            _stageCam.backgroundColor = new Color(0.045f, 0.038f, 0.032f, 1f);
            _stageCam.fieldOfView = 30f; _stageCam.nearClipPlane = 0.1f; _stageCam.farClipPlane = 60f;
            _stageCam.transform.localPosition = new Vector3(0f, 2.6f, -9.4f);
            _stageCam.transform.LookAt(_stage.position + new Vector3(0f, 1.75f, 0f));
            _stageCam.targetTexture = _rt;
            var data = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = false; data.renderShadows = true;
            Layer(_stage.gameObject);
        }

        private void Stand(UnitDefinition unit)
        {
            if (_rigFor == unit.Id && _rig != null) return;
            if (_rig != null) Destroy(_rig.gameObject);
            _rigFor = unit.Id;
            var role = RoleFor(unit.Id);
            _rig = CharacterRig.Create(role, _turn, new Vector3(0f, 0.7f, 0f), role == CharacterRole.Cavalry ? 1.55f : 2.05f);
            _rig.transform.localRotation = Quaternion.identity;
            _rig.Play("Idle", 0f);
            Layer(_rig.gameObject);
            foreach (var r in _rig.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.updateWhenOffscreen = true;
            _turn.localRotation = Quaternion.Euler(0f, 205f, 0f); // three-quarter view toward the camera, then a slow turn
        }

        private static Mesh Cone(float bottom, float top, float height, int seg)
        {
            var m = new Mesh { name = "Stage cone" };
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * bottom); v.Add(d * top + Vector3.up * height);
            }
            for (int i = 0; i < seg; i++)
            {
                int k = i * 2;
                t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3, k, k + 2, k + 1, k + 2, k + 3, k + 1 });
            }
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals();
            return m;
        }
    }
}
