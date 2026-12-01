using System.Collections.Generic;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// t75u/t84u: the King's advisor walks a new lord through the first starter quests. A portrait card says what to do
    /// next, a gold arrow bobs over the thing to tap in the city (the keep, a free plot, the barracks) and a pulsing
    /// ring marks the button to press (UPGRADE, the right card in the build list, SHOP, CLAIM). It reads the live quest
    /// chain, so it always points at the current step; it stops after the first band (or when hidden).
    /// </summary>
    public sealed class KingGuide : MonoBehaviour
    {
        public const string HiddenKey = "cw.guide.hidden";
        private GameBootstrap _game;
        private RectTransform _card;
        private TextMeshProUGUI _text, _title;
        private Transform _arrow;
        private RectTransform _ring;
        private RectTransform _ringTarget;
        private Vector3 _arrowAt;
        private bool _arrowOn;
        public string Hint { get; private set; } = "";

        public static KingGuide Create(GameBootstrap game)
        {
            var go = new GameObject("King guide");
            var g = go.AddComponent<KingGuide>();
            g._game = game;
            g.Build();
            return g;
        }

        private RectTransform _portraitRt;
        private Image _portrait;
        private Sprite _maerith, _lord, _tareth, _ilyen;
        private CanvasGroup _group;
        private Transform _ground;
        private string _lastStep, _lastSay;
        private float _slide = 1f, _lordUntil;
        private string _lordLine;
        private bool _spokenByLord;
        public string Speaker { get; private set; } = "";
        /// <summary>Shots turn the chapter cards off except where they are the subject.</summary>
        public static bool SuppressChapterCards;
        public const string ChapterSeenKey = "cw.chapter.seen";

        private void Build()
        {
            var root = _game.Hud.CityRoot.transform;
            // t87u: a visual-novel strip along the bottom; the speaker's full figure stands up out of it on the left
            _card = UiSkin.Rect(root, "Advisor", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(430f, 18f), new Vector2(1010f, 200f));
            _group = _card.gameObject.AddComponent<CanvasGroup>();
            var shade = UiSkin.Image(_card, UiSkin.Panel); shade.color = new Color(1f, 1f, 1f, 0.97f);
            _portraitRt = UiSkin.Rect(_card, "Portrait", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(-10f, 4f), new Vector2(300f, 300f));
            // a head-and-shoulders bust of the real character model, standing up out of the strip
            _portrait = UiSkin.Image(_portraitRt, null); _portrait.preserveAspect = true; _portrait.raycastTarget = false; _portrait.enabled = false;
            StartCoroutine(Later(() =>
            {
                _maerith = IconFactory.Model(CharacterRig.ModelPath(CharacterRole.Commander), null, 20f, 6f, 320, 0.62f);
                _lord = IconFactory.Model(CharacterRig.ModelPath(CharacterRole.Swordsman), null, 340f, 6f, 320, 0.62f);
                // M11: the captain and the scout speak their own steps (spec ADDENDUM_LAST_BANNER §1)
                _tareth = IconFactory.Model(CharacterRig.ModelPath(CharacterRole.Spearman), null, 20f, 6f, 320, 0.62f);
                _ilyen = IconFactory.Model(CharacterRig.ModelPath(CharacterRole.Archer), null, 20f, 6f, 320, 0.62f);
            }));
            var plate = UiSkin.Rect(_card, "Name plate", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(270f, 0f), new Vector2(460f, 52f));
            UiSkin.Image(plate, UiSkin.Panel);
            _title = UiSkin.Text(plate, "MAERITH SENN, QUARTERMASTER", 24f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            _title.enableAutoSizing = true; _title.fontSizeMin = 16f; _title.fontSizeMax = 24f;
            var b = UiSkin.Rect(_card, "Say", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            b.offsetMin = new Vector2(290f, 18f); b.offsetMax = new Vector2(-130f, -36f);
            _text = UiSkin.Text(b, "", 30f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft);
            _text.textWrappingMode = TextWrappingModes.Normal; _text.richText = true;
            _text.enableAutoSizing = true; _text.fontSizeMin = 20f; _text.fontSizeMax = 30f;
            UiSkin.Button(_card, "HIDE", new Vector2(1f, 1f), new Vector2(-66f, -40f), new Vector2(110f, 50f), () => { PlayerPrefs.SetInt(HiddenKey, 1); Clear(); _card.gameObject.SetActive(false); }, false, 20f);
            UiSkin.Button(_card, "NEXT", new Vector2(1f, 0f), new Vector2(-66f, 44f), new Vector2(110f, 56f), () => { _lordUntil = 0f; }, false, 22f);

            // the world pointer: a big golden gauntlet (tools/build_estate.py) tapping the target, over a pulsing gold ring
            _arrow = new GameObject("Guide gauntlet").transform;
            var hand = ArtLibrary.Spawn("Estate/Estate_Gauntlet", _arrow, Vector3.zero, 2.4f, 0f, null);
            foreach (var r in hand.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform; Destroy(_ground.GetComponent<Collider>());
            _ground.name = "Guide ring"; _ground.SetParent(_arrow, false);
            var rm = new Material(ArtLibrary.Material("PlotGold")); rm.SetColor("_BaseColor", new Color(1f, 0.82f, 0.35f, 0.45f));
            _ground.GetComponent<Renderer>().sharedMaterial = rm;
            _ground.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _arrow.gameObject.SetActive(false);

            _ring = UiSkin.Rect(_game.Hud.SafeRoot, "Guide ring", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 100f));
            var ri = UiSkin.Image(_ring, UiSkin.Circle, new Color(1f, 0.85f, 0.35f, 0.38f)); ri.raycastTarget = false;
            var tap = UiSkin.Rect(_ring, "Tap", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(120f, 44f));
            UiSkin.Image(tap, UiSkin.Panel);
            UiSkin.Text(tap, "TAP", 26f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            _ring.gameObject.SetActive(false);
            _card.gameObject.SetActive(false);
        }

        private System.Collections.IEnumerator Later(System.Action a) { yield return null; a(); }


        /// <summary>Start the current step's lines over (the lord first), e.g. after the guide is un-hidden.</summary>
        public void Replay() { _lastStep = null; }

        private void Clear() { _arrowOn = false; _ringTarget = null; _arrow.gameObject.SetActive(false); _ring.gameObject.SetActive(false); }

        /// <summary>The lord's own words when a step opens; Maerith's instructions follow.</summary>
        private static string LordLine(string step)
        {
            switch (step)
            {
                case "t01_farm": return "Three days on the road. Show me where the old fields lie, Maerith.";
                case "c1_oath": return "So this is all that is left of the keep. Then this is where we begin.";
                case "t03_catalog": return "We will need timber for every roof in this valley.";
                case "t09_barracks": return "The Ash Standard watches the road. We need soldiers of our own.";
                case "t07_keep2": return "Raise the hall higher. Let the frontier see that we mean to stay.";
                case "t14_dispatch": return "The toll road is ours by right. Time to take it back.";
                case "t20_alliance": return "We came here alone. We do not have to stay alone.";
                default: return null;
            }
        }

        private void Update()
        {
            var q = _game.Tracker != null ? _game.Tracker.Current : null;
            bool cityUp = _game.Hud.CityRoot.activeInHierarchy && _game.City != null && (_game.Intro == null || !_game.Intro.Playing);
            if (q != null && !q.finished && cityUp && !SuppressChapterCards) ChapterCard.MaybeShow(_game, Chapters.Number(q.band));
            // M11: the guide walks the whole Last Banner tutorial (chapters 1 to 3, T01..T20); M12: and chapters 4 to 10
            bool show = q != null && !q.finished && PlayerPrefs.GetInt(HiddenKey, 0) == 0 && cityUp && (_game.Chapter == null || !_game.Chapter.IsOpen)
                && (_game.Training == null || !_game.Training.IsOpen) && (_game.Speed == null || !_game.Speed.IsOpen)
                && (_game.Castle == null || !_game.Castle.IsOpen || (q != null && (q.stepId == "c1_oath" || q.stepId == "t07_keep2" || q.stepId == "c2_keep3" || q.stepId == "c3_keep4")));
            if (!show) { if (_card.gameObject.activeSelf) _card.gameObject.SetActive(false); Clear(); return; }
            if (!_card.gameObject.activeSelf) { _card.gameObject.SetActive(true); _slide = 0f; }
            if (q.stepId != _lastStep)
            {
                _lastStep = q.stepId;
                _lordLine = LordLine(q.stepId);
                _spokenByLord = _lordLine != null;
                // M12: from chapter 4 the step's speaker opens it in their own words, then gives the instruction
                if (_lordLine == null && !string.IsNullOrEmpty(q.line)) _lordLine = q.line;
                _lordUntil = _lordLine != null && !q.done ? Time.unscaledTime + 4.5f : 0f;
            }
            if (ChapterCard.Showing && _lordUntil > 0f) _lordUntil += Time.unscaledDeltaTime; // the lord speaks after the card, not under it
            Decide(q);
            bool speaking = Time.unscaledTime < _lordUntil;
            bool lord = speaking && _spokenByLord;
            string say = speaking ? "\u201C" + _lordLine + "\u201D" : Hint;
            Speaker = lord ? "THE LORD" : (string.IsNullOrEmpty(q.speakerName) ? "MAERITH SENN, QUARTERMASTER" : q.speakerName.ToUpperInvariant());
            if (say != _lastSay) { _lastSay = say; _slide = 0f; }
            _text.text = say;
            _title.text = Speaker;
            var face = lord ? _lord : q.speaker == "tareth" && _tareth != null ? _tareth : q.speaker == "ilyen" && _ilyen != null ? _ilyen : _maerith;
            if (face != null && _portrait.sprite != face) { _portrait.sprite = face; _portrait.enabled = true; }
            // the strip and the figure slide up a little whenever the line changes
            _slide = Mathf.Min(1f, _slide + Time.unscaledDeltaTime / 0.3f);
            float e = 1f - (1f - _slide) * (1f - _slide);
            // with the build menu open the strip rides above it; with a hall card open it stands beside the card, never
            // over its title (M12: the keep card grew to 1060x560 and its title sat under the strip)
            float baseY = 18f, baseX = 430f, scale = 1f;
            if (_game.Hud.BuildRoot.activeSelf) { baseY = 520f; baseX = 300f; }
            else if (_game.Hud.DetailRoot.activeSelf) Beside((RectTransform)_game.Hud.DetailRoot.transform, out baseX, out baseY, out scale);
            _card.localScale = Vector3.one * scale;
            _card.anchoredPosition = new Vector2(baseX, Mathf.Lerp(baseY - 58f, baseY, e));
            _portraitRt.anchoredPosition = new Vector2(-6f, Mathf.Lerp(-60f, 4f, e));
            _group.alpha = Mathf.Lerp(0.2f, 1f, e);
            if (lord) { _arrowOn = false; _ringTarget = null; }
            _arrow.gameObject.SetActive(_arrowOn);
            if (_arrowOn)
            {
                var cam = Camera.main;
                float tap = Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.6f)), 0.6f);
                _arrow.position = _arrowAt + Vector3.up * (1.6f + tap * 2.0f);
                if (cam != null)
                {
                    var f = cam.transform.forward; f.y = 0f;
                    if (f.sqrMagnitude > 0.001f) _arrow.rotation = Quaternion.LookRotation(f.normalized) * Quaternion.Euler(40f, 0f, 0f); // lean toward the camera so the hand is seen side-on
                }
                _ground.position = _arrowAt + Vector3.up * 0.15f;
                _ground.rotation = Quaternion.identity;
                float g = 3.4f + (1f - tap) * 1.2f;
                _ground.localScale = new Vector3(g / 2.4f, 0.02f, g / 2.4f);
            }
            bool ring = _ringTarget != null && _ringTarget.gameObject.activeInHierarchy;
            _ring.gameObject.SetActive(ring);
            if (ring)
            {
                _ring.SetAsLastSibling();
                var corners = new Vector3[4]; _ringTarget.GetWorldCorners(corners);
                var centre = (corners[0] + corners[2]) * 0.5f;
                _ring.position = centre;
                // a soft halo hugging the button (an ellipse for wide buttons), pulsing a little
                float k = _ringTarget.lossyScale.x / Mathf.Max(0.0001f, _ring.lossyScale.x);
                float pulse = Mathf.Sin(Time.unscaledTime * 5f) * 8f;
                _ring.sizeDelta = new Vector2(_ringTarget.rect.width * k + 26f + pulse, _ringTarget.rect.height * k + 26f + pulse);
            }
        }

        /// <summary>What to say and where to point for the current quest step and what is open on screen.</summary>
        public void Decide(CampaignView q)
        {
            _arrowOn = false; _ringTarget = null;
            var hud = _game.Hud;
            if (q.done)
            {
                Hint = "Well done! Press <color=#EEC261>CLAIM</color> on the quest strip for your reward.";
                _ringTarget = _game.Tracker.ClaimButton != null ? (RectTransform)_game.Tracker.ClaimButton.transform : null;
                return;
            }
            string kind = KindFor(q.stepId, _game.City);
            switch (q.stepId)
            {
                case "t01_farm":
                case "t05_house":
                case "c3_houses":
                case "c2_farm2":
                {
                    string want = q.stepId == "t01_farm" || q.stepId == "c2_farm2" ? "Farm" : "House";
                    bool repair = q.stepId != "c2_farm2";
                    if (_game.SelectedKind == want) { Hint = "Press <color=#EEC261>" + (repair ? "REPAIR" : "UPGRADE") + "</color>. " + (repair ? "It takes five seconds." : "The masons start at once."); _ringTarget = (RectTransform)hud.UpgradeButton.transform; }
                    else { Hint = q.hint; var at = HallAt(want, repair); if (at.HasValue) Point(at.Value); }
                    return;
                }
                case "t02_harvest":
                    Hint = q.hint;
                    _ringTarget = Find(hud.CityRoot.transform, "COLLECT");
                    return;
                case "t06_inspect":
                    Hint = q.hint; Point(Keep());
                    return;
                case "t10_hero": case "t11_legion": case "t16_loot": case "t19_research":
                    Hint = q.hint; _ringTarget = Find(hud.CityRoot.transform, "KINGDOM");
                    return;
                case "t12_map": case "t18_gather":
                    Hint = q.hint; _ringTarget = Find(hud.CityRoot.transform, "STATE");
                    return;
                case "t13_threat": case "t14_dispatch": case "t15_win":
                    Hint = q.hint; _ringTarget = Find(hud.CityRoot.transform, "FIELD");
                    return;
                case "t20_alliance":
                    Hint = q.hint; _ringTarget = Find(hud.CityRoot.transform, "ALLIANCE");
                    return;
                case "t09_barracks" when string.IsNullOrEmpty(kind):
                    if (_game.SelectedKind == "Barracks") { Hint = "Press <color=#EEC261>TRAIN</color> and drill twenty swordsmen."; _ringTarget = (RectTransform)hud.TrainButton.transform; }
                    else { Hint = q.hint; var at = HallAt("Barracks", false); if (at.HasValue) Point(at.Value); }
                    return;
                case "t17_hospital" when string.IsNullOrEmpty(kind):
                    Hint = q.hint; _ringTarget = Find(hud.CityRoot.transform, "KINGDOM");
                    return;
                case "c1_oath":
                case "t07_keep2":
                case "c2_keep3":
                case "c3_keep4":
                    if (_game.SelectedKind == "RoyalCastle") { Hint = "Press <color=#EEC261>UPGRADE</color>. The masons start at once."; _ringTarget = _game.Castle != null && _game.Castle.IsOpen ? Find(hud.SafeRoot, "CastleUpgrade") ?? (RectTransform)hud.UpgradeButton.transform : (RectTransform)hud.UpgradeButton.transform; }
                    else { Hint = q.stepId == "c1_oath" ? "Our keep is a ruin. <color=#EEC261>Tap the keep</color> under the golden hand to repair it." : "Raise the keep: <color=#EEC261>tap the keep</color>, then UPGRADE. Its card lists any hall it still needs."; Point(Keep()); }
                    return;
                case "s_speed":
                    Hint = "A timer is running. Open the <color=#EEC261>SHOP</color>, then ITEMS, and spend a speed-up.";
                    _ringTarget = Find(hud.CityRoot.transform, "SHOP");
                    return;
                case "s_login":
                    Hint = "Lords who hold court are remembered. Open the <color=#EEC261>SHOP</color>, then DAILY, and claim today's reward.";
                    _ringTarget = Find(hud.CityRoot.transform, "SHOP");
                    return;
                case "s_train5":
                    Hint = "Soldiers drill in the field: press <color=#EEC261>FIELD</color>, then train five.";
                    _ringTarget = Find(hud.CityRoot.transform, "FIELD");
                    return;
            }
            if (!string.IsNullOrEmpty(kind))
            {
                var name = BuildingCatalog.Get((BuildingId)System.Enum.Parse(typeof(BuildingId), kind)).Name;
                if (hud.BuildRoot.activeSelf)
                {
                    if (hud.SelectedBuildKind == kind)
                    {
                        Hint = "Good. Press <color=#EEC261>BUILD</color> and the masons start on the plot.";
                        _ringTarget = Find(hud.BuildRoot.transform, "BuildConfirm");
                    }
                    else
                    {
                        Hint = "Choose <color=#EEC261>" + name + "</color> in the list.";
                        _ringTarget = Find(hud.BuildList, kind) ?? Find(hud.BuildRoot.transform, "TAB_" + CityHud.TabFor(kind));
                    }
                }
                else
                {
                    Hint = q.goal + ": <color=#EEC261>tap the empty ground</color> under the golden hand to open the build list.";
                    var plot = FreePlot(kind);
                    if (plot.HasValue) Point(plot.Value);
                }
                return;
            }
            Hint = string.IsNullOrEmpty(q.hint) ? q.story : q.hint;
            // M12: chapters 4 to 10 point by the step's selector
            string sel = q.selector ?? "";
            if (sel.StartsWith("building:"))
            {
                string want = sel.Substring(9);
                if (_game.SelectedKind == want) { Hint = "Press <color=#EEC261>UPGRADE</color>."; _ringTarget = (RectTransform)hud.UpgradeButton.transform; }
                else { var at = HallAt(want, false); if (at.HasValue) Point(at.Value); }
                return;
            }
            string button = sel == "hud:field" ? "FIELD" : sel == "hud:map" ? "STATE" : sel == "hud:alliance" ? "ALLIANCE" : sel == "hud:chat" ? "CHAT"
                : sel == "hud:research" || sel == "hud:heroes" || sel == "hud:reports" || sel == "hud:hospital" ? "KINGDOM" : sel == "hud:events" || sel == "hud:shop" ? "SHOP" : "";
            if (sel == "hud:train") { var at = HallAt("Barracks", false); if (at.HasValue) Point(at.Value); return; }
            if (button.Length > 0) _ringTarget = Find(hud.CityRoot.transform, button);
        }

        /// <summary>The hall a step asks the lord to place (empty when it already stands or the step is not a build).</summary>
        private static string KindFor(string step, CityPayloadDto city)
        {
            bool Has(string k) { if (city?.buildings != null) foreach (var b in city.buildings) if (b.kind == k) return true; return false; }
            string k2;
            switch (step)
            {
                case "t03_catalog": case "t04_mill": k2 = "LumberMill"; break;
                case "s_well": k2 = "Well"; break;
                case "t08_quarry": k2 = Has("StoneQuarry") ? "Warehouse" : "StoneQuarry"; break;
                case "t09_barracks": k2 = "Barracks"; break;
                case "c3_mine": k2 = "IronMine"; break;
                case "c3_academy": k2 = "Academy"; break;
                case "t17_hospital": k2 = "Hospital"; break;
                case "c4_watch": k2 = "Watchtower"; break;
                case "c5_smith": k2 = "Blacksmith"; break;
                case "c5_archers": k2 = "ArcheryRange"; break;
                case "c5_horse": k2 = "CavalryStables"; break;
                case "c6_embassy": k2 = "Embassy"; break;
                case "c7_tower": k2 = "WaterTower"; break;
                default: return "";
            }
            return Has(k2) ? "" : k2;
        }

        /// <summary>Where a hall of a kind stands (a damaged one first when <paramref name="damaged"/>).</summary>
        private Vector3? HallAt(string kind, bool damaged)
        {
            var city = _game.City;
            if (city?.buildings == null) return null;
            BuildingDto pick = null;
            foreach (var b in city.buildings)
                if (b.kind == kind && (pick == null || (damaged && b.level == 0 && !b.busy && pick.level > 0))) pick = b;
            return pick == null ? (Vector3?)null : CityTerrain.CellCenter(pick.x, pick.y, pick.width, pick.height);
        }

        private void Point(Vector3 at) { _arrowOn = true; _arrowAt = at; }

        /// <summary>The strip's spot beside an open card: right of it along the bottom, shrunk to the room left before the
        /// right-hand buttons (GFX / DAY / COLLECT), so the card's title and text are never covered.</summary>
        private void Beside(RectTransform card, out float x, out float y, out float scale)
        {
            var parent = (RectTransform)_card.parent;
            var r = Box(parent, card);
            float rail = parent.rect.width - 560f;
            var gfx = Find(_game.Hud.CityRoot.transform, "GFX");
            if (gfx != null) rail = Mathf.Min(rail, Box(parent, gfx).xMin - 16f);
            x = r.xMax + 24f;
            y = 18f;
            scale = Mathf.Clamp((rail - x) / _card.sizeDelta.x, 0.55f, 1f);
        }

        /// <summary>A rect's box in the parent's space, measured from its bottom-left corner (the strip's anchor).</summary>
        public static Rect Box(RectTransform parent, RectTransform rt)
        {
            var c = new Vector3[4]; rt.GetWorldCorners(c);
            var a = parent.InverseTransformPoint(c[0]); var b = parent.InverseTransformPoint(c[2]);
            var o = parent.rect.min;
            return Rect.MinMaxRect(a.x - o.x, a.y - o.y, b.x - o.x, b.y - o.y);
        }

        /// <summary>For the shots: the strip's and an open card's boxes overlap (they must not).</summary>
        public bool Overlaps(RectTransform card)
        {
            if (!_card.gameObject.activeInHierarchy || card == null || !card.gameObject.activeInHierarchy) return false;
            var parent = (RectTransform)_card.parent;
            var g = Box(parent, _card); var pr = Box(parent, _portraitRt);
            var c = Box(parent, card);
            return g.Overlaps(c) || pr.Overlaps(c);
        }

        private static Vector3 Keep() => CityTerrain.KeepCenter;

        private static RectTransform Find(Transform root, string name)
        {
            if (root == null) return null;
            foreach (var t in root.GetComponentsInChildren<RectTransform>(false)) if (t.name == name) return t;
            return null;
        }

        /// <summary>The free spot for a new hall closest to the keep's south side, inside the walls.</summary>
        public Vector3? FreePlot(string kind)
        {
            if (!FreeCell(_game.City, kind, out int x, out int y)) return null;
            var def = BuildingCatalog.Get((BuildingId)System.Enum.Parse(typeof(BuildingId), kind));
            return CityTerrain.CellCenter(x, y, def.Width, def.Height);
        }

        public static bool FreeCell(CityPayloadDto city, string kind, out int cx, out int cy)
        {
            cx = cy = -1;
            if (city == null || city.buildings == null) return false;
            var def = BuildingCatalog.Get((BuildingId)System.Enum.Parse(typeof(BuildingId), kind));
            int w = def.Width, h = def.Height;
            // M10c: the unlocked land of the 128 frame, off the river (shared CityGrid rules), a tile clear of every hall
            int size = city.grid != null && city.grid.size > 0 ? city.grid.size : CityGrid.StartSize;
            int lo = CityGrid.Offset(size), hi = lo + CityGrid.ClampSize(size);
            var taken = new bool[CityGrid.Frame, CityGrid.Frame];
            foreach (var b in city.buildings)
            {
                int pad = b.kind == "Road" || b.kind == "Decoration" ? 0 : 1;
                for (int y = Mathf.Max(0, b.y - pad); y < Mathf.Min(CityGrid.Frame, b.y + b.height + pad); y++)
                    for (int x = Mathf.Max(0, b.x - pad); x < Mathf.Min(CityGrid.Frame, b.x + b.width + pad); x++) taken[x, y] = true;
            }
            float best = float.MaxValue;
            var target = new Vector2(CityGrid.CastleX + 3f, CityGrid.CastleY - 4f);
            for (int y = lo + 1; y + h < hi; y++)
                for (int x = lo + 1; x + w < hi; x++)
                {
                    if (!CityGrid.Buildable(x, y, w, h)) continue;
                    bool free = true;
                    for (int yy = y; yy < y + h && free; yy++) for (int xx = x; xx < x + w && free; xx++) free = !taken[xx, yy];
                    if (!free) continue;
                    float d = (new Vector2(x + w * 0.5f, y + h * 0.5f) - target).sqrMagnitude;
                    if (d < best) { best = d; cx = x; cy = y; }
                }
            return cx >= 0;
        }
    }
}

namespace CastleWars.Client
{
    /// <summary>t87u: the campaign's quest bands presented as the chapters of the Last Banner addendum (spec/ADDENDUM_LAST_BANNER.md §5).</summary>
    public static class Chapters
    {
        private static readonly string[] Titles =
        {
            "A Roof Before a Crown", "The Broken Road", "Those Who Remain", "The Missing Seal", "A Debt of Steel",
            "The Neighbor's Banner", "Winter Stores", "The False Regent", "Beyond the Frontier", "A Crown of Our Own"
        };
        private static readonly string[] Roman = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

        /// <summary>Bands 0 and 1 (the oath, the first halls, keep 2) are chapter 1; each later band is the next chapter.</summary>
        public static int Number(int band) => Mathf.Clamp(band <= 1 ? 1 : band, 1, Titles.Length);
        public static string Title(int n) => Titles[Mathf.Clamp(n, 1, Titles.Length) - 1];
        public static string Numeral(int n) => Roman[Mathf.Clamp(n, 1, Roman.Length) - 1];

        /// <summary>The chain index of a chapter's first step.</summary>
        public static int FirstIndex(int n)
        {
            for (int i = 0; i < Campaign.Steps.Count; i++) if (Number(Campaign.Steps[i].Band) == n) return i;
            return 0;
        }

        /// <summary>The steps of the starter chain that belong to a chapter.</summary>
        public static List<CampaignStep> Steps(int n)
        {
            var list = new List<CampaignStep>();
            foreach (var s in Campaign.Steps) if (Number(s.Band) == n) list.Add(s);
            return list;
        }
    }

    /// <summary>A full-screen chapter title card: letterbox, "CHAPTER II", the title in gold, a rule, then it fades.</summary>
    public sealed class ChapterCard : MonoBehaviour
    {
        private CanvasGroup _g;
        private float _t;
        private const float Hold = 3.4f;
        public static bool Showing { get; private set; }

        public static void MaybeShow(GameBootstrap game, int chapter)
        {
            if (Showing || PlayerPrefs.GetInt(KingGuide.ChapterSeenKey, 0) >= chapter) return;
            PlayerPrefs.SetInt(KingGuide.ChapterSeenKey, chapter);
            PlayerPrefs.Save();
            Show(game.Hud.SafeRoot.parent, chapter);
        }

        public static GameObject Show(Transform parent, int chapter)
        {
            var root = UiSkin.Rect(parent, "Chapter card", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UiSkin.Image(root, null, new Color(0.02f, 0.015f, 0.01f, 0.86f));
            var top = UiSkin.Rect(root, "Bar top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 130f));
            UiSkin.Image(top, null, Color.black).raycastTarget = false;
            var bottom = UiSkin.Rect(root, "Bar bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 130f));
            UiSkin.Image(bottom, null, Color.black).raycastTarget = false;
            var rays = UiSkin.Rect(root, "Glow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1500f, 1500f));
            var ri = UiSkin.Image(rays, CityFx.Rays()); ri.raycastTarget = false; ri.color = new Color(1f, 1f, 1f, 0.35f);
            rays.gameObject.AddComponent<FxTurn>();
            var k = UiSkin.Rect(root, "Kicker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(1200f, 60f));
            UiSkin.Text(k, "CHAPTER " + Chapters.Numeral(chapter), 40f, UiSkin.Parchment, TextAlignmentOptions.Center, true).characterSpacing = 18f;
            var t = UiSkin.Rect(root, "Title", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1600f, 130f));
            var tt = UiSkin.Text(t, Chapters.Title(chapter), 96f, UiSkin.Gold, TextAlignmentOptions.Center, true);
            tt.enableAutoSizing = true; tt.fontSizeMin = 50f; tt.fontSizeMax = 96f;
            var rule = UiSkin.Rect(root, "Rule", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(720f, 4f));
            UiSkin.Image(rule, null, UiSkin.Gold).raycastTarget = false;
            var l = UiSkin.Rect(root, "Line", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(1400f, 50f));
            UiSkin.Text(l, "THE LAST BANNER", 28f, UiSkin.Muted, TextAlignmentOptions.Center, true).characterSpacing = 10f;
            var card = root.gameObject.AddComponent<ChapterCard>();
            card._g = root.gameObject.AddComponent<CanvasGroup>();
            card._g.alpha = 0f;
            var btn = root.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => card._t = Mathf.Max(card._t, Hold));
            root.SetAsLastSibling();
            Showing = true;
            return root.gameObject;
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            _g.alpha = _t < 0.6f ? _t / 0.6f : _t < Hold ? 1f : 1f - (_t - Hold) / 0.8f;
            if (_t > Hold + 0.8f) Destroy(gameObject);
        }

        private void OnDestroy() { Showing = false; }
    }
}

