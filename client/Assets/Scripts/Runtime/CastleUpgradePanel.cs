using System;
using System.Collections.Generic;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// t87u part 2 (a): the Royal Castle upgrade screen. A turning 3D keep, the halls the next level unlocks, every
    /// castle need of the shared rules (UpgradeRules.CastleNeeds) ticked or crossed with a GO button that flies the
    /// camera to that hall (or to a free plot with the build menu when it is not built yet), the cost with checkmarks,
    /// the build time and UPGRADE, which only the real rules enable.
    /// </summary>
    public sealed class CastleUpgradePanel : MonoBehaviour
    {
        private GameBootstrap _game;
        private RectTransform _root, _needs, _costs, _unlocks;
        private TextMeshProUGUI _head, _time, _block;
        private Turntable _preview;
        private Button _upgrade;
        public bool IsOpen => _root != null && _root.gameObject.activeSelf;

        public static CastleUpgradePanel Create(GameBootstrap game)
        {
            var p = new GameObject("Castle upgrade").AddComponent<CastleUpgradePanel>();
            p._game = game;
            p.Build();
            return p;
        }

        private void Build()
        {
            _root = UiSkin.Rect(_game.Hud.SafeRoot, "Castle upgrade", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var dim = UiSkin.Image(_root, null, new Color(0f, 0f, 0f, 0.6f));
            dim.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            var card = UiSkin.Rect(_root, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1640f, 880f));
            UiSkin.Image(card, UiSkin.Panel);
            card.gameObject.AddComponent<Button>().transition = Selectable.Transition.None; // taps on the card do not close it
            var h = UiSkin.Rect(card, "Head", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(40f, -24f), new Vector2(-140f, 64f));
            _head = UiSkin.Text(h, "", 44f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            _head.textWrappingMode = TextWrappingModes.NoWrap; _head.overflowMode = TextOverflowModes.Overflow; _head.characterSpacing = 4f;
            UiSkin.Button(card, "X", new Vector2(1f, 1f), new Vector2(-50f, -50f), new Vector2(70f, 70f), Close, false, 30f);

            // left: the keep turning on its plinth, its build time and what the level unlocks
            var stage = UiSkin.Rect(card, "Stage", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -100f), new Vector2(520f, 520f));
            UiSkin.Image(stage, null, new Color(0f, 0f, 0f, 0.35f));
            var prev = UiSkin.Rect(stage, "Preview", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20f, -20f));
            _preview = prev.gameObject.AddComponent<Turntable>();
            _preview.Image = UiSkin.Image(prev, null); _preview.Image.preserveAspect = true; _preview.Image.raycastTarget = false;
            var tm = UiSkin.Rect(card, "Time", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -630f), new Vector2(520f, 40f));
            _time = UiSkin.Text(tm, "", 28f, UiSkin.Parchment, TextAlignmentOptions.Center, true);
            var ul = UiSkin.Rect(card, "Unlocks label", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -676f), new Vector2(520f, 36f));
            UiSkin.Text(ul, "UNLOCKS", 24f, UiSkin.Gold, TextAlignmentOptions.Center, true).characterSpacing = 6f;
            _unlocks = UiSkin.Rect(card, "Unlocks", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -716f), new Vector2(520f, 140f));
            var hl = _unlocks.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10f; hl.childAlignment = TextAnchor.UpperCenter; hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false;

            // right: needs (two columns), cost row, block line, UPGRADE
            var nl = UiSkin.Rect(card, "Needs label", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(590f, -100f), new Vector2(-630f, 40f));
            UiSkin.Text(nl, "REQUIREMENTS", 28f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true).characterSpacing = 6f;
            _needs = UiSkin.Rect(card, "Needs", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(590f, -146f), new Vector2(-630f, 470f));
            var g = _needs.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(495f, 84f); g.spacing = new Vector2(10f, 10f); g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 2;
            var cl = UiSkin.Rect(card, "Cost label", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(590f, 196f), new Vector2(-630f, 40f));
            UiSkin.Text(cl, "RESOURCES", 28f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true).characterSpacing = 6f;
            _costs = UiSkin.Rect(card, "Costs", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(590f, 130f), new Vector2(-630f, 60f));
            var cg = _costs.gameObject.AddComponent<GridLayoutGroup>();
            cg.cellSize = new Vector2(190f, 56f); cg.spacing = new Vector2(12f, 0f);
            var bl = UiSkin.Rect(card, "Block", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(590f, 40f), new Vector2(-1000f, 80f));
            _block = UiSkin.Text(bl, "", 24f, UiSkin.Bad, TextAlignmentOptions.MidlineLeft);
            _upgrade = UiSkin.Button(card, "UPGRADE", new Vector2(1f, 0f), new Vector2(-200f, 80f), new Vector2(320f, 104f), Upgrade, true, 38f);
            _upgrade.name = "CastleUpgrade";
            _root.gameObject.SetActive(false);
        }

        public void Open()
        {
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            Fill();
        }

        public void Close() { _root.gameObject.SetActive(false); }

        private void Update()
        {
            if (!IsOpen) return;
            if (_game.City == null || _game.SelectedKind != "RoyalCastle") { Close(); return; }
            var sig = Signature();
            if (sig != _sig) Fill();
        }

        private string _sig;
        private string Signature()
        {
            var c = _game.City;
            var sb = new System.Text.StringBuilder();
            if (c.buildings != null) foreach (var b in c.buildings) sb.Append(b.kind).Append(b.level).Append(b.busy ? "b" : "");
            if (c.resources != null) foreach (var r in c.resources) sb.Append(r.id).Append(Mathf.FloorToInt(r.amount));
            return sb.ToString();
        }

        private BuildingDto Keep()
        {
            if (_game.City?.buildings == null) return null;
            foreach (var b in _game.City.buildings) if (b.kind == "RoyalCastle") return b;
            return null;
        }

        private int LevelOf(BuildingId kind)
        {
            int have = 0;
            if (_game.City?.buildings != null)
                foreach (var b in _game.City.buildings) if (b.kind == kind.ToString() && b.level > have) have = b.level;
            return have;
        }

        private bool Built(BuildingId kind)
        {
            if (_game.City?.buildings != null) foreach (var b in _game.City.buildings) if (b.kind == kind.ToString()) return true;
            return false;
        }

        private float Have(string id)
        {
            if (_game.City?.resources == null) return 0f;
            foreach (var r in _game.City.resources) if (r.id == id) return r.amount;
            return 0f;
        }

        private void Fill()
        {
            _sig = Signature();
            var keep = Keep();
            if (keep == null) { Close(); return; }
            int next = keep.level + 1;
            _head.text = "ROYAL CASTLE  <color=#E8DCC0>Lv " + keep.level + "  →  Lv " + next + "</color>";
            _preview.Show(CityHud.ModelFor("RoyalCastle"));
            _time.text = keep.busy ? "MASONS AT WORK" : "BUILD TIME  " + GameBootstrap.FormatSpan(TimeSpan.FromSeconds(keep.nextSeconds));

            for (int i = _unlocks.childCount - 1; i >= 0; i--) Destroy(_unlocks.GetChild(i).gameObject);
            int shown = 0;
            foreach (var def in BuildingCatalog.All)
            {
                if (def.MinCastleLevel != next || def.Id == BuildingId.RoyalCastle || BuildingCatalog.Retired(def.Id) || shown >= 4) continue;
                shown++;
                var cell = UiSkin.Rect(_unlocks, def.Name, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(118f, 140f));
                var ic = UiSkin.Rect(cell, "Icon", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(100f, 100f));
                var im = UiSkin.Image(ic, CityHud.BuildingIcon(def.Id.ToString())); im.preserveAspect = true; im.raycastTarget = false;
                var nm = UiSkin.Rect(cell, "Name", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 38f));
                var t = UiSkin.Text(nm, def.Name, 18f, UiSkin.Parchment, TextAlignmentOptions.Center);
                t.enableAutoSizing = true; t.fontSizeMin = 12f; t.fontSizeMax = 18f;
            }
            if (shown == 0)
            {
                var cell = UiSkin.Rect(_unlocks, "Higher", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(500f, 120f));
                UiSkin.Text(cell, "Every hall may rise to level " + next + ".", 24f, UiSkin.Parchment, TextAlignmentOptions.Top);
            }

            for (int i = _needs.childCount - 1; i >= 0; i--) Destroy(_needs.GetChild(i).gameObject);
            bool allMet = true;
            foreach (var need in UpgradeRules.CastleNeeds(next))
            {
                int have = LevelOf(need.kind);
                bool met = have >= need.level;
                allMet &= met;
                var def = BuildingCatalog.Get(need.kind);
                var row = UiSkin.Rect(_needs, "Need_" + need.kind, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                UiSkin.Image(row, null, met ? new Color(0.2f, 0.32f, 0.16f, 0.55f) : new Color(0.36f, 0.12f, 0.08f, 0.55f));
                var ic = UiSkin.Rect(row, "Icon", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(76f, 76f));
                var im = UiSkin.Image(ic, CityHud.BuildingIcon(need.kind.ToString())); im.preserveAspect = true; im.raycastTarget = false;
                var tx = UiSkin.Rect(row, "Label", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
                tx.offsetMin = new Vector2(92f, 4f); tx.offsetMax = new Vector2(met ? -60f : -170f, -4f);
                string yours = !Built(need.kind) ? "not built" : "yours Lv " + have;
                var t = UiSkin.Text(tx, def.Name + " <color=#EEC261>Lv " + need.level + "</color>\n<size=72%><color=#C9BFA8>" + yours + "</color></size>", 26f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft, true);
                t.enableAutoSizing = true; t.fontSizeMin = 16f; t.fontSizeMax = 26f;
                if (met)
                {
                    var ck = UiSkin.Rect(row, "Check", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(40f, 40f));
                    UiSkin.Image(ck, CityHud.Mark(true)).raycastTarget = false;
                }
                else
                {
                    var kind = need.kind.ToString();
                    UiSkin.Button(row, "GO", new Vector2(1f, 0.5f), new Vector2(-80f, 0f), new Vector2(140f, 64f), () => { Close(); _game.GoTo(kind); }, true, 28f).name = "CastleGo_" + kind;
                }
            }

            for (int i = _costs.childCount - 1; i >= 0; i--) Destroy(_costs.GetChild(i).gameObject);
            bool afford = true;
            if (keep.costs != null)
                foreach (var c in keep.costs)
                {
                    bool enough = Have(c.id) + 0.001f >= c.amount;
                    afford &= enough;
                    var cell = UiSkin.Rect(_costs, c.id, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                    var ic = UiSkin.Rect(cell, "Icon", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(50f, 50f));
                    UiSkin.Image(ic, IconFactory.Resource(c.id)).preserveAspect = true;
                    var tx = UiSkin.Rect(cell, "Amount", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
                    tx.offsetMin = new Vector2(54f, 0f); tx.offsetMax = new Vector2(-40f, 0f);
                    var t = UiSkin.Text(tx, CityHud.Short(c.amount), 26f, enough ? UiSkin.Parchment : UiSkin.Bad, TextAlignmentOptions.MidlineLeft, true);
                    t.enableAutoSizing = true; t.fontSizeMin = 14f; t.fontSizeMax = 26f;
                    var ck = UiSkin.Rect(cell, "Check", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(34f, 34f));
                    UiSkin.Image(ck, CityHud.Mark(enough)).raycastTarget = false;
                }

            bool can = keep.canUpgrade && !keep.busy;
            _block.text = can ? "" : keep.busy ? "The masons are already raising the keep." : !allMet ? "Raise the crossed halls first: tap GO to fly there." : !afford ? "The stores cannot cover that yet." : keep.blockMessage;
            _upgrade.interactable = can;
            _upgrade.GetComponent<Image>().sprite = can ? UiSkin.ButtonGold : UiSkin.ButtonDisabled;
        }

        private void Upgrade()
        {
            Close();
            _game.UpgradeKind("RoyalCastle");
        }
    }
}
