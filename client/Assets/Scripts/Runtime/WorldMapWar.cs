using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// M12 on the state map: alliance towers and fortresses at their logical footprints with their territory tinted on the
    /// ground, scout riders, rallies mustering at the leader's keep and marching on their target, and every column on its
    /// way home. The cards offer SCOUT, RALLY, JOIN, RECALL and BUILD TOWER; the realm (server, or the offline realm with
    /// the same WorldDesk rules) decides every one of them.
    /// </summary>
    public sealed partial class WorldMapPresenter
    {
        private readonly Dictionary<string, StructureView> _structures = new Dictionary<string, StructureView>();
        private Button _act2, _act3;
        private RectTransform _infoRect, _marchPanel, _findPanel;
        private TextMeshProUGUI _act2Label, _act3Label;
        private Action _action2, _action3;
        private readonly List<(TextMeshProUGUI text, Button button, TextMeshProUGUI label)> _rows = new List<(TextMeshProUGUI, Button, TextMeshProUGUI)>();
        private readonly List<Action> _rowActions = new List<Action>();
        private string _lastReport = null;
        public static readonly Color OurLand = new Color(0.35f, 0.62f, 1f);
        public static readonly Color RivalLand = new Color(0.95f, 0.45f, 0.3f);

        public int StructureCount => _structures.Count;
        public int TerritoryCount { get; private set; }

        private static long Now(double offset) => DateTimeOffset.UtcNow.ToUnixTimeSeconds() + (long)offset;

        private static string Clock(long seconds) { seconds = Math.Max(0, seconds); return (seconds / 60) + ":" + (seconds % 60).ToString("00", CultureInfo.InvariantCulture); }

        /// <summary>Signature of what the war layer draws on the board (structures and territory).</summary>
        private string WarSignature(WorldView v)
            => string.Join(";", v.structures.Select(s => s.id + (s.built ? "b" : "u") + (s.mine ? "m" : ""))) + "|" + string.Join(";", v.territories.Select(t => t.structureId));

        // ---------------- board: structures and territory ----------------

        private void WarSpots(float reach)
        {
            TerritoryCount = 0;
            foreach (var s in View.structures)
            {
                var at = TileSpot(s.x, s.y, s.w, s.h);
                if ((at - Origin).magnitude > reach + 30f) continue;
                _spots[s.id] = at; _structures[s.id] = s;
            }
        }

        private void WarBoard()
        {
            var v = View;
            foreach (var t in v.territories)
            {
                if (!_structures.ContainsKey(t.structureId)) continue;
                var at = TileSpot(t.x, t.y, t.w, t.h);
                MapDecor.Territory(_board, at + Vector3.up * 0.25f, t.w * Spacing, t.h * Spacing, t.mine ? OurLand : RivalLand);
                TerritoryCount++;
            }
            foreach (var pair in _structures) Structure(pair.Value, _spots[pair.Key]);
        }

        private void Structure(StructureView s, Vector3 at)
        {
            bool fort = s.kind == WorldObjectKind.AllianceFortress.ToString();
            var root = TakeMarker("structure:" + (fort ? "fort" : "tower") + (s.mine ? "b" : "r") + (s.built ? "1" : "0"), s.name, out bool fresh);
            root.position = at;
            if (fresh) StructureBody(root, s);
            float size = s.w * Spacing;
            var col = root.GetComponent<BoxCollider>(); if (col == null) col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, size * 0.5f, 0f);
            col.size = new Vector3(size, size, size);
            root.GetComponent<MapCastle>().Id = s.id;
            string tag = string.IsNullOrEmpty(s.tag) ? "" : "[" + s.tag + "] ";
            string what = fort ? "Fortress" : "Tower";
            var color = s.mine ? new Color(0.6f, 0.8f, 1f) : new Color(1f, 0.62f, 0.5f);
            var badge = s.mine ? new Color(0.45f, 0.68f, 1f) : new Color(0.95f, 0.45f, 0.3f);
            MapDecor.Plate(root, tag + what + (s.built ? "" : "  <size=75%><color=#EEC261>building " + Clock(s.finishesIn) + "</color></size>"), color, size * (fort ? 0.75f : 1.1f) + 4f, fort ? 10 : 5, badge, true);
        }

        /// <summary>A watchtower (2x2) or a great keep in a ring of towers (4x4), shrunk into the logical footprint, under
        /// the owner's flag; scaffolding while it is still going up.</summary>
        public static Transform StructureBody(Transform root, StructureView s)
        {
            var body = new GameObject("Model").transform;
            body.SetParent(root, false);
            bool fort = s.kind == WorldObjectKind.AllianceFortress.ToString();
            float side = s.w * Spacing;
            string flag = s.mine ? "Props/flag_blue" : "Props/flag_red";
            if (fort)
            {
                var keep = ArtLibrary.Spawn("Castle/Castle_GreatKeep", body, Vector3.zero, 1f, 0f, null);
                Fit(keep, side * 0.55f);
                for (int i = 0; i < 4; i++)
                {
                    var off = Quaternion.Euler(0f, 45f + i * 90f, 0f) * new Vector3(0f, 0f, side * 0.42f);
                    Fit(ArtLibrary.Spawn("Castle/Castle_Tower", body, off, 1f, i * 90f, null), side * 0.18f);
                }
                for (int i = 0; i < 4; i++)
                {
                    var off = Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0f, 0f, side * 0.42f);
                    Fit(ArtLibrary.Spawn("Castle/Castle_Wall", body, off, 1f, i * 90f + 90f, null), side * 0.4f);
                }
                ArtLibrary.Spawn(flag, body, new Vector3(side * 0.3f, 0f, -side * 0.3f), TileScale * 0.9f, 0f);
            }
            else
            {
                var tower = ArtLibrary.Spawn("Castle/Castle_WatchTower", body, Vector3.zero, 1f, 0f, null);
                Fit(tower, side * 0.55f);
                ArtLibrary.Spawn(flag, body, new Vector3(side * 0.3f, 0f, -side * 0.25f), TileScale * 0.8f, 0f);
            }
            if (!s.built)
            {
                // half-raised: the masonry stands at half height inside timber scaffolding
                body.localScale = new Vector3(1f, 0.55f, 1f);
                var wb = ArtLibrary.LocalBounds(body.gameObject);
                var lb = new Bounds(new Vector3(0f, wb.size.y * 0.5f, 0f), new Vector3(Mathf.Min(wb.size.x, side * 0.55f), wb.size.y, Mathf.Min(wb.size.z, side * 0.55f)));
                CityFx.Scaffold(root, lb);
            }
            BuildingVisuals.FitFootprint(root, body, side * 0.94f, s.h * Spacing * 0.94f);
            return body;
        }

        private static void Fit(GameObject go, float width)
        {
            var b = ArtLibrary.LocalBounds(go);
            float w = Mathf.Max(b.size.x, b.size.z);
            if (w > 0.01f) go.transform.localScale = Vector3.one * (width / w);
        }

        // ---------------- columns: scouts, rallies, homeward ----------------

        private string WarColumnSignature(WorldView v)
            => string.Join(";", v.columns.Select(c => c.id + c.kind)) + "|" + string.Join(";", v.rallies.Select(r => r.id + r.phase + r.seats.Count));

        private void WarColumns(WorldView v)
        {
            var home = Spot(v.you.id);
            foreach (var m in v.columns)
            {
                Vector3 there = _spots.TryGetValue(m.targetId ?? "", out var p) ? p : TileSpot(m.kind == "scout" ? m.toX : m.fromX, m.kind == "scout" ? m.toY : m.fromY, 2, 2);
                bool back = m.kind == "return";
                var col = new Column { Root = new GameObject((back ? "Homeward " : "Scout ") + m.id).transform, From = back ? there : home, To = back ? home : there, Departs = m.departsAt, Arrives = m.arrivesAt };
                col.Root.SetParent(_columnRoot, false);
                Face(col);
                if (!back || m.count == 0)
                {
                    // one rider on a horse, larger than a column's soldiers, under a yellow pennant on a gold ring so he
                    // reads at the normal map zoom
                    var rig = CharacterRig.Create(CharacterRole.Cavalry, col.Root, Vector3.zero, 1.55f * 2.4f, 3);
                    rig.transform.localRotation = Quaternion.Euler(0f, rig.Character == "Horse" ? CharacterRig.HorseYaw : 0f, 0f);
                    rig.Play("Running_A", 0f, 1.2f, 0.3f);
                    ArtLibrary.Spawn("Props/flag_yellow", col.Root, new Vector3(0.9f, 0f, -1.2f), TileScale * 0.75f, 0f);
                    var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    ring.name = "Scout ring";
                    Destroy(ring.GetComponent<Collider>());
                    ring.transform.SetParent(col.Root, false);
                    ring.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                    ring.transform.localScale = new Vector3(5.2f, 0.05f, 5.2f);
                    ring.GetComponent<Renderer>().sharedMaterial = ArtLibrary.Material("PlotGold");
                }
                else Rigs(col.Root, m.troops, m.count, 2, 6);
                if (back && !string.IsNullOrEmpty(m.loot)) ArtLibrary.Spawn("Props/sack", col.Root, new Vector3(0f, 0f, 1.8f), TileScale * 0.7f, 0f);
                string label = back ? "↩ " + (m.count > 0 ? m.count + " " : "") + (m.origin == "scout" ? "scout" : "home") + (string.IsNullOrEmpty(m.loot) ? "" : " · " + m.loot) : "scout → " + m.targetName;
                Label(col.Root, label, back ? new Color(0.95f, 0.85f, 0.45f) : new Color(1f, 0.9f, 0.45f), back ? 5.5f : 8f);
                MapDecor.Dashes(_columnRoot, col.From, col.To, back ? new Color(0.95f, 0.85f, 0.45f) : new Color(0.7f, 0.85f, 1f));
                _columns.Add(col);
            }
            long now = Now(_clockOffset);
            foreach (var r in v.rallies)
            {
                var from = TileSpot(r.fromX, r.fromY, 2, 2);
                Vector3 to = _spots.TryGetValue(r.targetId ?? "", out var p) ? p : TileSpot(r.toX, r.toY, 2, 2);
                bool mustering = r.phase == "mustering" && now < r.musterEndsAt;
                var col = new Column { Root = new GameObject("Rally " + r.id).transform, From = from, To = to, Departs = r.musterEndsAt, Arrives = mustering ? 0 : r.arrivesAt };
                col.Root.SetParent(_columnRoot, false);
                Face(col);
                if (mustering)
                {
                    // the rally gathers in a ring before the leader's gate, one figure per seat (bots included)
                    col.To = from + (to - from).normalized * Spacing * 2.4f;
                    int n = Mathf.Clamp(r.seats.Count * 2, 4, 10);
                    for (int i = 0; i < n; i++)
                    {
                        var at = Quaternion.Euler(0f, i * (360f / n), 0f) * new Vector3(0f, 0f, 3.6f);
                        var rig = CharacterRig.Create(i % 3 == 0 ? CharacterRole.Spearman : i % 3 == 1 ? CharacterRole.Swordsman : CharacterRole.Archer, col.Root, at, 1.55f * 1.4f, i);
                        rig.transform.localRotation = Quaternion.Euler(0f, i * (360f / n) + 180f, 0f);
                        rig.Play("Idle", 0f, 1f, (i * 0.21f) % 1f);
                    }
                    ArtLibrary.Spawn("Props/flag_blue", col.Root, Vector3.zero, TileScale * 1.0f, 0f);
                    Label(col.Root, "RALLY " + r.count + "/" + r.cap + " · marches in " + Clock(r.musterEndsAt - now), new Color(1f, 0.85f, 0.4f), 6.5f);
                }
                else
                {
                    var stacks = new List<UnitCount> { new UnitCount { unitId = "spearman", count = r.count / 3 }, new UnitCount { unitId = "swordsman", count = r.count / 3 }, new UnitCount { unitId = "cavalry", count = r.count / 3 } };
                    Rigs(col.Root, stacks, r.count, 6, 12);
                    ArtLibrary.Spawn("Props/flag_blue", col.Root, new Vector3(0f, 0f, 2.4f), TileScale * 0.9f, 0f);
                    Label(col.Root, "RALLY " + r.count + " → " + r.targetName, new Color(1f, 0.75f, 0.4f), 6f);
                    MapDecor.Dashes(_columnRoot, from, to, new Color(1f, 0.55f, 0.25f));
                }
                _columns.Add(col);
            }
        }

        private static void Face(Column col)
        {
            var dir = col.To - col.From; dir.y = 0f;
            col.Root.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward);
        }

        private static void Rigs(Transform root, List<UnitCount> troops, int count, int min, int max)
        {
            int shown = Mathf.Clamp(count / 5, min, max);
            var stacks = troops.Where(t => t.count > 0).ToList();
            if (stacks.Count == 0) stacks.Add(new UnitCount { unitId = "swordsman", count = 1 });
            for (int i = 0; i < shown; i++)
            {
                var role = FieldPresenter.RoleFor(stacks[i % stacks.Count].unitId);
                var local = new Vector3(((i % 3) - 1) * 1.6f, 0f, -(i / 3) * 2.2f);
                var rig = CharacterRig.Create(role, root, local, 1.55f * 1.4f, i);
                rig.transform.localRotation = Quaternion.Euler(0f, rig.Character == "Horse" ? CharacterRig.HorseYaw : 0f, 0f);
                rig.Play("Walking_A", 0f, 1f, (i * 0.17f) % 1f);
            }
        }

        /// <summary>A column or rally reached a turning point: time to ask the realm.</summary>
        private bool WarDue(long now)
            => View.columns.Any(c => c.arrivesAt <= now) || View.rallies.Any(r => (r.phase == "mustering" && r.musterEndsAt <= now) || r.arrivesAt <= now) || View.war.marching.Any(m => m.arrivesAt <= now);

        // ---------------- cards ----------------

        private void Second(string label2, bool on2, Action a2, string label3 = null, bool on3 = false, Action a3 = null)
        {
            if (_act2 == null) return;
            _act2.gameObject.SetActive(label2 != null);
            _act3.gameObject.SetActive(label3 != null);
            if (label2 != null) { _act2Label.text = label2; _act2.interactable = on2; }
            if (label3 != null) { _act3Label.text = label3; _act3.interactable = on3; }
            _action2 = a2; _action3 = a3;
            if (_infoRect != null) _infoRect.offsetMax = new Vector2(label3 != null ? -1020f : label2 != null ? -730f : -460f, -16f);
        }

        /// <summary>The newest scout report on a target, as one line for its card.</summary>
        public string ReportLine(string targetId)
        {
            var r = View?.scoutReports?.FirstOrDefault(x => x.targetId == targetId);
            if (r == null) return "";
            long ago = Math.Max(0, Now(_clockOffset) - r.at);
            string troops = string.Join(", ", r.troops.Take(3).Select(t => (r.precision > 1 ? "~" : "") + t.count + " " + WorldDesk.Plural(t.unitId, t.count)));
            return "\n<color=#9FD0FF>Scouted " + (ago < 60 ? ago + " s" : ago / 60 + " min") + " ago: " + (r.precision > 1 ? "~" : "") + r.defenders + " defenders"
                + (troops.Length > 0 ? " (" + troops + ")" : "") + (r.allied > 0 ? " + " + r.allied + " allied" : "") + (r.shielded ? " · shielded" : "") + "</color>";
        }

        private void ScoutButton(string id, string name, bool on = true)
        {
            int out_ = View.columns.Count(c => c.kind == "scout");
            bool can = View.watchtowerLevel > 0 && out_ < WorldDesk.ScoutsInFlight;
            string label = View.watchtowerLevel <= 0 ? "SCOUT (TOWER)" : out_ >= WorldDesk.ScoutsInFlight ? "SCOUTS OUT" : "SCOUT";
            _scoutAction = () => Panel.Act(new WorldRequest { action = "scout", targetId = id }, "A scout rides for " + name + ".", Refresh);
            _scoutLabel = label; _scoutOn = can && on;
        }
        private Action _scoutAction; private string _scoutLabel; private bool _scoutOn;

        private List<UnitCount> RallyPick() => AlliancePanel.Pick(View.home, Math.Max(1, View.rallyCap));

        private void RallyAction(string id, string name, out string label, out bool on, out Action act)
        {
            var pick = RallyPick();
            bool leading = View.rallies.Any(r => r.leader);
            label = !View.inAlliance ? "RALLY (ALLIANCE)" : leading ? "RALLY OPEN" : "RALLY " + pick.Sum(t => t.count);
            on = View.inAlliance && !leading && pick.Count > 0;
            act = () => Panel.Act(new WorldRequest { action = "start_rally", targetId = id, troops = pick, seconds = 300 }, "The rally horn sounds. Allies have five minutes to join.", Refresh);
        }

        /// <summary>SCOUT (and RALLY on a war target) beside the castle card's own button.</summary>
        private void CastleWar(CastleView c)
        {
            if (c.you || c.ally) { Second(null, false, null); return; }
            ScoutButton(c.id, c.name);
            if (c.enemy)
            {
                RallyAction(c.id, c.name, out var l, out var on, out var a);
                Second(_scoutLabel, _scoutOn, _scoutAction, l, on && View.war.open && !c.shielded, a);
            }
            else Second(_scoutLabel, _scoutOn, _scoutAction);
            _info.text += ReportLine(c.id);
        }

        private void SelectStructure(StructureView s)
        {
            SelectedId = s.id;
            if (_ring != null) _ring.transform.position = Spot(s.id) + Vector3.up * 0.15f;
            bool fort = s.kind == WorldObjectKind.AllianceFortress.ToString();
            string tag = string.IsNullOrEmpty(s.tag) ? "" : " [" + s.tag + "]";
            int side = s.w + 2 * s.claim;
            _info.text = "<color=#EEC261>" + s.name + "</color>" + tag + "   <size=80%>" + (fort ? "alliance fortress" : "alliance tower") + " · tiles " + s.x + ":" + s.y + " (" + s.w + "×" + s.h + ") · " + s.distance + " leagues</size>\n"
                + (s.built ? "Holds " + side + "×" + side + " tiles of territory" : "<color=#EEC261>Going up: done in " + Clock(s.finishesIn) + "</color>; territory holds once it stands")
                + (s.mine ? " · garrison " + s.defenders + (s.built ? " · gathering here is +" + WorldDesk.TerritoryGatherBonus + "%" : "") : " · rivals' keeps may not move in") + ReportLine(s.id);
            _action = null;
            if (s.mine)
            {
                _actLabel.text = "YOUR GROUND";
                _act.interactable = false;
                Second(null, false, null);
                return;
            }
            RallyAction(s.id, s.name, out var label, out var on, out var act);
            _actLabel.text = label; _act.interactable = on; _action = act;
            ScoutButton(s.id, s.name);
            Second(_scoutLabel, _scoutOn, _scoutAction);
        }

        /// <summary>The empty-tile card's war part: whose territory it is, and BUILD TOWER / FORTRESS for alliance members.</summary>
        private void TileWar(int x, int y)
        {
            var held = View.territories.FirstOrDefault(t => x >= t.x && x < t.x + t.w && y >= t.y && y < t.y + t.h);
            if (held != null) _info.text += "\n" + (held.mine ? "<color=#8DB8FF>Your alliance's territory.</color>" : "<color=#FF8A7A>Held by [" + held.tag + "]: your keep may not move here.</color>");
            if (!View.inAlliance) { Second(null, false, null); return; }
            var ours = View.structures.Where(s => s.mine).ToList();
            bool towerUp = ours.Any(s => s.built && s.kind == WorldObjectKind.AllianceTower.ToString());
            bool fortress = ours.Any(s => s.kind == WorldObjectKind.AllianceFortress.ToString());
            int towers = ours.Count(s => s.kind == WorldObjectKind.AllianceTower.ToString());
            Second(towers >= View.towerLimit ? "TOWERS " + towers + "/" + View.towerLimit : "BUILD TOWER", towers < View.towerLimit && (held == null || held.mine),
                () => Panel.Act(new WorldRequest { action = "build_structure", kind = "tower", x = x, y = y }, "The masons start on the tower.", () => { _signature = ""; Refresh(); }),
                fortress ? "FORTRESS UP" : "FORTRESS", !fortress && towerUp && (held == null || held.mine),
                () => Panel.Act(new WorldRequest { action = "build_structure", kind = "fortress", x = x, y = y }, "The masons start on the fortress.", () => { _signature = ""; Refresh(); }));
        }

        // ---------------- columns panel ----------------

        private void BuildWarUi(RectTransform card, RectTransform panel)
        {
            _act2 = UiSkin.Button(card, "SCOUT", new Vector2(1f, 0.5f), new Vector2(-570f, 0f), new Vector2(280f, 96f), () => _action2?.Invoke(), false, 28f);
            _act2.name = "MapAct2";
            _act2Label = _act2.GetComponentInChildren<TextMeshProUGUI>();
            _act3 = UiSkin.Button(card, "RALLY", new Vector2(1f, 0.5f), new Vector2(-860f, 0f), new Vector2(280f, 96f), () => _action3?.Invoke(), false, 28f);
            _act3.name = "MapAct3";
            _act3Label = _act3.GetComponentInChildren<TextMeshProUGUI>();
            foreach (var l in new[] { _act2Label, _act3Label }) { l.enableAutoSizing = true; l.fontSizeMin = 18f; l.fontSizeMax = 28f; }
            _act2.gameObject.SetActive(false); _act3.gameObject.SetActive(false);
            for (int i = 0; i < 5; i++)
            {
                var row = UiSkin.Rect(panel, "Row " + i, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -62f - i * 56f), new Vector2(-30f, 52f));
                var tr = UiSkin.Rect(row, "Text", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
                tr.offsetMin = new Vector2(10f, 0f); tr.offsetMax = new Vector2(-190f, 0f);
                var t = UiSkin.Text(tr, "", 24f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft);
                t.richText = true; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis;
                int k = i;
                var b = UiSkin.Button(row, "RECALL", new Vector2(1f, 0.5f), new Vector2(-88f, 0f), new Vector2(170f, 48f), () => { if (k < _rowActions.Count) _rowActions[k]?.Invoke(); }, false, 20f);
                b.name = "RowAct" + i;
                _rows.Add((t, b, b.GetComponentInChildren<TextMeshProUGUI>()));
                _rowActions.Add(null);
                row.gameObject.SetActive(false);
            }
        }

        /// <summary>Every column of yours on the road, with RECALL / JOIN / CALL OFF, and the alliance's open rallies.</summary>
        private void WarRows()
        {
            if (View == null || _rows.Count == 0) return;
            long now = Now(_clockOffset);
            var lines = new List<(string text, string button, Action act)>();
            foreach (var g in View.gathers)
            {
                long next = g.phase == "outbound" ? g.arrivesAt : g.phase == "gathering" ? g.gatherEndsAt : g.returnsAt;
                string verb = g.phase == "outbound" ? "→ " + WorldDesk.NodeLabel(g.kind, g.level) : g.phase == "gathering" ? "gathering " + g.cargo + " " + g.kind : "home with " + g.cargo + " " + g.kind;
                lines.Add((g.count + " " + verb + "  <color=#9EE07A>" + Clock(next - now) + "</color>", g.phase == "returning" ? null : "RECALL",
                    () => Panel.Act(new WorldRequest { action = "recall_gather", requestId = g.id }, "The column turns for home.", Refresh)));
            }
            foreach (var m in View.war.marching)
                lines.Add((m.count + " raid → " + m.targetName + "  <color=#FF9A7A>" + Clock(m.arrivesAt - now) + "</color>", "RECALL",
                    () => Panel.Act(new WorldRequest { action = "recall_march", requestId = m.id }, "The raid turns for home.", Refresh)));
            foreach (var r in View.rallies)
            {
                bool mustering = r.phase == "mustering" && now < r.musterEndsAt;
                string t = "RALLY " + r.count + "/" + r.cap + " → " + r.targetName + "  <color=#FFD27A>" + (mustering ? "marches " + Clock(r.musterEndsAt - now) : "lands " + Clock(r.arrivesAt - now)) + "</color>";
                if (r.leader) lines.Add((t, mustering ? "CALL OFF" : "TURN BACK", () => Panel.Act(new WorldRequest { action = "recall_march", requestId = r.id }, "The rally is called off.", Refresh)));
                else if (r.joined) lines.Add((t, mustering ? "LEAVE" : null, () => Panel.Act(new WorldRequest { action = "recall_march", requestId = r.id }, "Your soldiers leave the rally.", Refresh)));
                else
                {
                    var pick = AlliancePanel.Pick(View.home, Math.Max(0, r.cap - r.count));
                    lines.Add((r.leaderName + "'s " + t, mustering && pick.Count > 0 ? "JOIN " + pick.Sum(x => x.count) : null,
                        () => Panel.Act(new WorldRequest { action = "join_rally", requestId = r.id, troops = pick }, "Your soldiers join the rally.", Refresh)));
                }
            }
            foreach (var c in View.columns)
            {
                if (c.kind == "scout")
                    lines.Add(("scout → " + c.targetName + "  <color=#9FD0FF>" + Clock(c.arrivesAt - now) + "</color>", "RECALL",
                        () => Panel.Act(new WorldRequest { action = "recall_march", requestId = c.id }, "The scout turns back.", Refresh)));
                else
                    lines.Add(("home: " + (c.count > 0 ? c.count + " from " : "scout from ") + c.targetName + (string.IsNullOrEmpty(c.loot) ? "" : " · " + c.loot) + "  <color=#9EE07A>" + Clock(c.arrivesAt - now) + "</color>", null, null));
            }
            int slots = View.gatherSlots;
            _marches.text = "<color=#EEC261>COLUMNS</color>  <size=80%>gather " + View.gathers.Count + "/" + slots + " · scouts " + View.columns.Count(c => c.kind == "scout") + "/" + WorldDesk.ScoutsInFlight + "</size>"
                + (lines.Count == 0 ? "\n<size=85%>Tap a site to GATHER, a keep or tower to SCOUT or RALLY.</size>" : "");
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                bool on = i < lines.Count;
                row.text.transform.parent.parent.gameObject.SetActive(on);
                if (!on) { _rowActions[i] = null; continue; }
                row.text.text = lines[i].text;
                row.button.gameObject.SetActive(lines[i].button != null);
                if (lines[i].button != null) row.label.text = lines[i].button;
                _rowActions[i] = lines[i].act;
            }
            int shown = Math.Min(lines.Count, _rows.Count);
            float h = (lines.Count == 0 ? 120f : 70f + shown * 56f);
            if (_marchPanel != null) _marchPanel.sizeDelta = new Vector2(700f, h);
            if (_findPanel != null) _findPanel.anchoredPosition = new Vector2(30f, -140f - h - 10f);
            // a fresh scout report is announced once
            var newest = View.scoutReports.FirstOrDefault();
            if (newest != null && _lastReport != null && newest.id != _lastReport)
                _hud?.ShowStatus("Scout report from " + newest.targetName + ": " + (newest.precision > 1 ? "~" : "") + newest.defenders + " defenders" + (newest.shielded ? ", shielded" : "") + ".");
            if (newest != null) _lastReport = newest.id; else if (_lastReport == null) _lastReport = "";
        }

        /// <summary>For the shots: press a card button (1 = main, 2, 3) or a column row's button.</summary>
        public void Press(int which) { if (which == 1) _action?.Invoke(); else if (which == 2) _action2?.Invoke(); else _action3?.Invoke(); }
        public void PressRow(int i) { if (i < _rowActions.Count) _rowActions[i]?.Invoke(); }
        public string CardText => _info != null ? _info.text : "";
        public string CardButtons => (_actLabel != null ? _actLabel.text : "") + " | " + (_act2 != null && _act2.gameObject.activeSelf ? _act2Label.text : "-") + " | " + (_act3 != null && _act3.gameObject.activeSelf ? _act3Label.text : "-");
    }
}
