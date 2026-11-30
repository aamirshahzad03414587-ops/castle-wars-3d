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

        private void Build()
        {
            var root = _game.Hud.CityRoot.transform;
            _card = UiSkin.Rect(root, "Advisor", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 10f), new Vector2(680f, 190f));
            UiSkin.Image(_card, UiSkin.Panel);
            var face = UiSkin.Rect(_card, "Portrait", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(150f, 150f));
            UiSkin.Image(face, UiSkin.CircleGold);
            var faceIcon = UiSkin.Rect(face, "Face", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-22f, -22f));
            var img = UiSkin.Image(faceIcon, null); img.preserveAspect = true; img.raycastTarget = false;
            StartCoroutine(Later(() => img.sprite = IconFactory.Model(CharacterRig.ModelPath(CharacterRole.Commander), null, 200f, 8f, 192)));
            var t = UiSkin.Rect(_card, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(180f, -14f), new Vector2(-250f, 34f));
            _title = UiSkin.Text(t, "MAERITH, THE KING'S ADVISOR", 22f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            var b = UiSkin.Rect(_card, "Say", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            b.offsetMin = new Vector2(180f, 14f); b.offsetMax = new Vector2(-24f, -50f);
            _text = UiSkin.Text(b, "", 27f, UiSkin.Parchment, TextAlignmentOptions.TopLeft);
            _text.textWrappingMode = TextWrappingModes.Normal; _text.richText = true;
            _text.enableAutoSizing = true; _text.fontSizeMin = 18f; _text.fontSizeMax = 27f;
            UiSkin.Button(_card, "HIDE", new Vector2(1f, 1f), new Vector2(-62f, -30f), new Vector2(104f, 46f), () => { PlayerPrefs.SetInt(HiddenKey, 1); Clear(); _card.gameObject.SetActive(false); }, false, 20f);

            // the world arrow: a gold shaft and head built from solids, bobbing over the target
            _arrow = new GameObject("Guide arrow").transform;
            var gold = ArtLibrary.Material("PlotGold");
            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(shaft.GetComponent<Collider>());
            shaft.transform.SetParent(_arrow, false); shaft.transform.localPosition = new Vector3(0f, 2.2f, 0f); shaft.transform.localScale = new Vector3(0.45f, 1.2f, 0.45f);
            shaft.GetComponent<Renderer>().sharedMaterial = gold;
            for (int i = 0; i < 2; i++)
            {
                var head = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(head.GetComponent<Collider>());
                head.transform.SetParent(_arrow, false); head.transform.localPosition = new Vector3(0f, 0.75f, 0f);
                head.transform.localRotation = Quaternion.Euler(45f, i * 90f, 0f) * Quaternion.identity;
                head.transform.localScale = new Vector3(0.18f, 1.25f, 1.25f);
                head.GetComponent<Renderer>().sharedMaterial = gold;
            }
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

        private void Clear() { _arrowOn = false; _ringTarget = null; _arrow.gameObject.SetActive(false); _ring.gameObject.SetActive(false); }

        private void Update()
        {
            var q = _game.Tracker != null ? _game.Tracker.Current : null;
            bool show = q != null && !q.finished && q.band <= 1 && PlayerPrefs.GetInt(HiddenKey, 0) == 0 && _game.Hud.CityRoot.activeInHierarchy && _game.City != null;
            if (!show) { if (_card.gameObject.activeSelf) _card.gameObject.SetActive(false); Clear(); return; }
            if (!_card.gameObject.activeSelf) _card.gameObject.SetActive(true);
            Decide(q);
            _text.text = Hint;
            _arrow.gameObject.SetActive(_arrowOn);
            if (_arrowOn) { _arrow.position = _arrowAt + Vector3.up * (5.5f + Mathf.Sin(Time.unscaledTime * 4f) * 0.6f); _arrow.Rotate(0f, 90f * Time.unscaledDeltaTime, 0f, Space.World); }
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
            string kind = KindFor(q.stepId);
            switch (q.stepId)
            {
                case "c1_oath":
                case "s_keep2":
                    if (_game.SelectedKind == "RoyalCastle") { Hint = "Press <color=#EEC261>UPGRADE</color>. The masons start at once."; _ringTarget = (RectTransform)hud.UpgradeButton.transform; }
                    else { Hint = q.stepId == "c1_oath" ? "Our keep is a ruin. <color=#EEC261>Tap the keep</color> under the arrow to repair it." : "Raise the keep: <color=#EEC261>tap the keep</color>, then UPGRADE."; Point(Keep()); }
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
                    Hint = "Choose <color=#EEC261>" + name + "</color> in the list, then confirm it on the plot.";
                    _ringTarget = Find(hud.BuildList, kind);
                }
                else
                {
                    Hint = q.goal + ": <color=#EEC261>tap the empty ground</color> under the arrow to open the build list.";
                    var plot = FreePlot(kind);
                    if (plot.HasValue) Point(plot.Value);
                }
                return;
            }
            Hint = q.story;
        }

        private static string KindFor(string step)
        {
            switch (step)
            {
                case "s_farm": return "Farm";
                case "s_mill": return "LumberMill";
                case "s_quarry": return "StoneQuarry";
                case "s_barracks": return "Barracks";
                case "s_mine": return "IronMine";
                default: return "";
            }
        }

        private void Point(Vector3 at) { _arrowOn = true; _arrowAt = at; }

        private static Vector3 Keep() => CityTerrain.CellCenter(CityGrid.CastleX, CityGrid.CastleY, 3, 3);

        private static RectTransform Find(Transform root, string name)
        {
            if (root == null) return null;
            foreach (var t in root.GetComponentsInChildren<RectTransform>(false)) if (t.name == name) return t;
            return null;
        }

        /// <summary>The free spot for a new hall closest to the keep's south side, inside the walls.</summary>
        public Vector3? FreePlot(string kind)
        {
            var city = _game.City;
            if (city == null || city.buildings == null) return null;
            var def = BuildingCatalog.Get((BuildingId)System.Enum.Parse(typeof(BuildingId), kind));
            int w = def.Width, h = def.Height;
            var taken = new bool[CityGrid.Size, CityGrid.Size];
            foreach (var b in city.buildings)
                for (int y = Mathf.Max(0, b.y - 1); y < Mathf.Min(CityGrid.Size, b.y + b.height + 1); y++)
                    for (int x = Mathf.Max(0, b.x - 1); x < Mathf.Min(CityGrid.Size, b.x + b.width + 1); x++) taken[x, y] = true;
            float best = float.MaxValue; Vector3? spot = null;
            var target = new Vector2(CityGrid.CastleX + 1.5f, CityGrid.CastleY - 3f);
            for (int y = 1; y + h < CityGrid.Size - 1; y++)
                for (int x = 1; x + w < CityGrid.Size - 1; x++)
                {
                    bool free = true;
                    for (int yy = y; yy < y + h && free; yy++) for (int xx = x; xx < x + w && free; xx++) free = !taken[xx, yy];
                    if (!free) continue;
                    float d = (new Vector2(x + w * 0.5f, y + h * 0.5f) - target).sqrMagnitude;
                    if (d < best) { best = d; spot = CityTerrain.CellCenter(x, y, w, h); }
                }
            return spot;
        }
    }
}
