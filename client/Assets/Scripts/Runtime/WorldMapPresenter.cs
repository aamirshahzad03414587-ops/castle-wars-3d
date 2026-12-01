using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CastleWars.Client
{
    /// <summary>
    /// The state map in 3D: the 72 castles nearest to the player (real stone keep and tower models from the castle kit,
    /// sized by keep level, flags for you / allies / others) on a hex meadow, and across the border river the paired
    /// state's war targets under red flags. Data comes from the /api/world view; tapping a castle selects it and the
    /// bottom card offers REINFORCE (ally) or ATTACK (war target, only while the weekly window is open).
    /// Resource sites (farmland, forest, quarry, ore vein; real kit models) stand between the keeps; tapping one offers
    /// GATHER, and every gather column is drawn on the road out, at the site, and on the road home with its cargo.
    /// </summary>
    public sealed partial class WorldMapPresenter : MonoBehaviour
    {
        public static readonly Vector3 Origin = new Vector3(1300f, 0f, 60f);
        public const float Spacing = 3.4f;
        private const float TileScale = 5f;
        private const int BoardRadius = 19; // t88u: a bigger board (was 15)
        private static float HexW => 2f * TileScale;
        private static float HexDz => 1.7320508f * TileScale;

        public bool IsOpen { get; private set; }
        public event Action Closed;
        public AlliancePanel Panel;
        public WorldView View { get; private set; }
        public string SelectedId = "";

        private CityApi _api;
        private StrategyCamera _camera;
        private CityHud _hud;
        private Transform _board, _sites;
        private RectTransform _ui;
        private TextMeshProUGUI _head, _info;
        private Button _act;
        private TextMeshProUGUI _actLabel;
        private Action _action;
        private Vector2 _panMin, _panMax;
        private float _pitch, _maxDistance = 85f, _minPitch = 42f;
        private string _signature = "";
        private readonly Dictionary<string, Vector3> _spots = new Dictionary<string, Vector3>();
        private readonly Dictionary<string, CastleView> _castles = new Dictionary<string, CastleView>();
        private readonly Dictionary<string, NodeView> _nodes = new Dictionary<string, NodeView>();
        private readonly Dictionary<string, Vector3> _nodeSpots = new Dictionary<string, Vector3>();
        private TextMeshProUGUI _marches;
        private float _nextPoll;
        private Vector3 _outward = Vector3.forward;
        private float _riverAt = 60f;
        private GameObject _ring;
        private Vector2 _pressAt;
        /// <summary>The field presenter: its bandit camps and its march are drawn on the state map too (t87u).</summary>
        public FieldPresenter Field;
        private readonly Dictionary<string, NpcDto> _camps = new Dictionary<string, NpcDto>();
        private readonly Dictionary<string, Vector3> _campSpots = new Dictionary<string, Vector3>();
        private string _campSig = "";

        private string CampSignature()
        {
            var npcs = Field?.Data?.npcs;
            if (npcs == null) return "";
            return string.Join(";", npcs.Select(n => n.id + (n.defeated ? "x" : "o") + n.level));
        }

        public void Bind(CityApi api, StrategyCamera camera, CityHud hud, AlliancePanel panel)
        {
            _api = api; _camera = camera; _hud = hud; Panel = panel;
            // while the map looks at a jumped-to tile, the alliance panel's home view does not pull it back
            panel.Updated += view => { if (IsOpen && _jumpX < 0) Show(view); };
            BuildUi();
        }

        // ---------------- open / close ----------------

        public void Open(WorldView view)
        {
            GameAudio.DuckAmbience(true);
            if (!IsOpen)
            {
                _panMin = _camera.PanMin; _panMax = _camera.PanMax; _pitch = _camera.Pitch;
                _maxDistance = _camera.MaxDistance; _minPitch = _camera.MinPitch;
                _camera.MaxDistance = 300f; _camera.MinPitch = 26f;
                _camera.PanMin = new Vector2(Origin.x - 210f, Origin.z - 210f);
                _camera.PanMax = new Vector2(Origin.x + 210f, Origin.z + 210f);
                _camera.Pitch = 48f;
            }
            IsOpen = true;
            Field?.Refresh();
            if (_hud != null && _hud.CityRoot != null) _hud.CityRoot.SetActive(false);
            _ui.gameObject.SetActive(true);
            _ui.SetAsLastSibling();
            Show(view);
            _camera.FocusOn(Origin + _outward * 18f, 150f);
            _camera.Snap();
        }

        public void Close()
        {
            GameAudio.DuckAmbience(false);
            if (!IsOpen) return;
            IsOpen = false;
            _frozen = false;
            if (_columnRoot != null) { Destroy(_columnRoot.gameObject); _columnRoot = null; _columnSig = ""; _columns.Clear(); }
            _ui.gameObject.SetActive(false);
            _camera.PanMin = _panMin; _camera.PanMax = _panMax; _camera.Pitch = _pitch;
            _camera.MaxDistance = _maxDistance; _camera.MinPitch = _minPitch;
            if (_hud != null && _hud.CityRoot != null) _hud.CityRoot.SetActive(true);
            _camera.Snap();
            Closed?.Invoke();
        }

        public void Refresh()
        {
            if (Panel == null) return;
            if (_jumpX >= 0) { JumpTo(_jumpX, _jumpY); return; }
            Panel.Refresh(() => { if (IsOpen && Panel.View != null) Show(Panel.View); });
        }

        // ---------------- M10c coordinates: tile search, jump and teleport ----------------

        private int _jumpX = -1, _jumpY = -1;
        private TMP_InputField _coords;
        private TextMeshProUGUI _tileText;

        /// <summary>The tile in the middle of the drawn chunks: the keep, or the tile jumped to.</summary>
        public int FocusX => View != null && View.focusX >= 0 ? View.focusX : View?.you?.x ?? 0;
        public int FocusY => View != null && View.focusY >= 0 ? View.focusY : View?.you?.y ?? 0;

        /// <summary>Streams the 3x3 chunks (32 tiles each) round a tile from the realm and centres the map there.</summary>
        public void JumpTo(int x, int y)
        {
            x = Mathf.Clamp(x, 0, WorldGrid.StateTiles - 1); y = Mathf.Clamp(y, 0, WorldGrid.StateTiles - 1);
            _jumpX = x; _jumpY = y;
            _api.World(x, y, reply =>
            {
                if (!IsOpen || reply.world == null) return;
                SelectedId = "";
                Show(reply.world);
                _camera.FocusOn(Origin, 150f);
                _camera.Snap();
                SelectTile(x, y);
            }, error => _hud?.ShowStatus(error));
        }

        public void JumpHome()
        {
            _jumpX = _jumpY = -1;
            SelectedId = "";
            Panel.Refresh(() =>
            {
                if (!IsOpen || Panel.View == null) return;
                Show(Panel.View);
                _camera.FocusOn(Origin + _outward * 18f, 150f);
                _camera.Snap();
            });
        }

        private void SearchCoords()
        {
            if (_coords == null) return;
            if (WorldGrid.TryParseCoords(_coords.text, out int x, out int y)) JumpTo(x, y);
            else _hud?.ShowStatus("Type a tile as X:Y, for example 600:600 (0 to " + (WorldGrid.StateTiles - 1) + ").");
        }

        /// <summary>The card for an empty tile: what lies there and TELEPORT (the realm checks terrain, footprint and cooldown).</summary>
        private void SelectTile(int x, int y)
        {
            if (View == null) return;
            Second(null, false, null);
            var st = View.structures.FirstOrDefault(o => x >= o.x && x < o.x + o.w && y >= o.y && y < o.y + o.h);
            if (st != null && _structures.ContainsKey(st.id)) { Select(st.id); return; }
            var hit = View.objects.FirstOrDefault(o => x >= o.x && x < o.x + o.w && y >= o.y && y < o.y + o.h);
            if (hit != null && (_castles.ContainsKey(hit.id) || _nodes.ContainsKey(hit.id))) { Select(hit.id); return; }
            if (hit != null && hit.kind != WorldObjectKind.PlayerCastle.ToString() && hit.kind != WorldObjectKind.ResourceTile.ToString())
            {
                // a landmark (the capital, a regional city, a fortress) holds these tiles: no teleport onto it
                SelectedId = "";
                if (_ring != null) _ring.transform.position = TileSpot(hit.x, hit.y, hit.w, hit.h) + Vector3.up * 0.15f;
                _info.text = "<color=#EEC261>" + hit.kind + "</color>   <size=80%>tiles " + hit.x + ":" + hit.y + " – " + (hit.x + hit.w - 1) + ":" + (hit.y + hit.h - 1) + " (" + hit.w + "×" + hit.h + ")</size>\nThese tiles are taken; a keep cannot be raised here.";
                _actLabel.text = "TAKEN";
                _act.interactable = false;
                _action = null;
                return;
            }
            SelectedId = "";
            if (_ring != null) _ring.transform.position = TileSpot(x, y, 2, 2) + Vector3.up * 0.15f;
            string land = Continents.At(x, y);
            _info.text = "<color=#EEC261>Tile " + x + ":" + y + "</color>   <size=80%>" + (land == Continents.Water ? "open water" : Continents.Name(land)) + " · chunk " + (x / WorldGrid.ChunkTiles) + "," + (y / WorldGrid.ChunkTiles) + "</size>\nA keep needs 2×2 free land tiles (" + WorldGrid.TileMeters * 2 + " m). Teleporting is free once an hour.";
            _actLabel.text = "TELEPORT";
            _act.interactable = land != Continents.Water;
            _action = () => Panel.Act(new WorldRequest { action = "teleport", x = x, y = y }, "Your keep stands on its new ground.", () => { _jumpX = _jumpY = -1; JumpTo(x, y); });
            TileWar(x, y);
        }

        /// <summary>The 3D spot of a tile footprint's centre (anchor x,y; w x h tiles), relative to the focus tile.</summary>
        public Vector3 TileSpot(int x, int y, int w, int h)
            => Origin + new Vector3(x + w * 0.5f - FocusX - 1f, 0f, y + h * 0.5f - FocusY - 1f) * Spacing;

        public void Show(WorldView view)
        {
            View = view;
            if (view == null) return;
            Rebuild();
            Columns();
            _head.text = "<color=#EEC261>" + view.stateName + "</color>   " + view.castleCount.ToString("N0", CultureInfo.InvariantCulture) + " / " + view.cap.ToString("N0", CultureInfo.InvariantCulture) + " castles"
                + "   <size=80%>across the river: <color=#FF8A7A>" + view.war.enemyStateName + "</color> " + (view.war.open ? "<color=#FF6B57>WAR " + view.war.ourScore + " : " + view.war.theirScore + "</color>" : "war Fri 18:00 UTC") + "</size>";
            var here = view.continents.FirstOrDefault(c => c.yours);
            if (here != null) _head.text += "   <size=80%>· you hold land in <color=#9EE07A>" + here.name + "</color></size>";
            Select(string.IsNullOrEmpty(SelectedId) || (!_castles.ContainsKey(SelectedId) && !_structures.ContainsKey(SelectedId) && !_nodes.ContainsKey(SelectedId) && !_camps.ContainsKey(SelectedId)) ? view.you.id : SelectedId);
            Marches();
        }

        // ---------------- raid columns ----------------

        private sealed class Column { public Transform Root; public Vector3 From, To; public long Departs, Arrives; }
        private readonly List<Column> _columns = new List<Column>();
        private Transform _columnRoot;
        private double _clockOffset; // server unix seconds minus device unix seconds when the view arrived
        private string _columnSig = "";

        /// <summary>Each marching raid is drawn as a small column of the soldiers it carries, placed on the road by the
        /// server's departure and arrival times (the fight itself is decided by the server when it arrives).</summary>
        private void Columns()
        {
            var v = View;
            _clockOffset = DateTimeOffset.TryParse(v.serverNow, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var sn) ? sn.ToUnixTimeSeconds() - DateTimeOffset.UtcNow.ToUnixTimeSeconds() : 0;
            long nowS = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + (long)_clockOffset;
            var fm = Field?.Data != null && Field.Data.hasMarch ? Field.Data.march : null;
            var sig = string.Join(";", v.war.marching.Select(m => m.id)) + "|" + string.Join(";", v.gathers.Select(g => g.id + g.phase)) + "|" + (fm != null ? fm.id : "") + "|" + _campSpots.Count + "|" + WarColumnSignature(v);
            if (sig == _columnSig && _columnRoot != null) return;
            _columnSig = sig;
            if (_columnRoot != null) Destroy(_columnRoot.gameObject);
            _columns.Clear();
            _columnRoot = new GameObject("Raid columns").transform;
            foreach (var m in v.war.marching)
            {
                if (!_spots.ContainsKey(m.targetId)) continue;
                var col = new Column { Root = new GameObject("Column to " + m.targetName).transform, From = Spot(v.you.id), To = _spots[m.targetId], Departs = m.departsAt, Arrives = m.arrivesAt };
                col.Root.SetParent(_columnRoot, false);
                var dir = col.To - col.From; dir.y = 0f;
                col.Root.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward);
                int shown = Mathf.Clamp(m.count / 5, 3, 9);
                var stacks = m.troops.Where(t => t.count > 0).ToList();
                for (int i = 0; i < shown && stacks.Count > 0; i++)
                {
                    var role = FieldPresenter.RoleFor(stacks[i % stacks.Count].unitId);
                    var local = new Vector3(((i % 3) - 1) * 1.6f, 0f, -(i / 3) * 2.2f);
                    var rig = CharacterRig.Create(role, col.Root, local, 1.55f * 1.4f, i);
                    rig.transform.localRotation = Quaternion.Euler(0f, rig.Character == "Horse" ? CharacterRig.HorseYaw : 0f, 0f);
                    rig.Play("Walking_A", 0f, 1f, (i * 0.17f) % 1f);
                }
                ArtLibrary.Spawn("Props/flag_blue", col.Root, new Vector3(0f, 0f, 1.8f), TileScale * 0.6f, 0f);
                Label(col.Root, m.count + " → " + m.targetName, new Color(0.6f, 0.8f, 1f), 5f);
                MapDecor.Dashes(_columnRoot, col.From, col.To, new Color(1f, 0.42f, 0.32f));
                _columns.Add(col);
            }
            foreach (var g in v.gathers)
            {
                if (!_nodeSpots.TryGetValue(g.nodeId, out var site)) site = Origin + new Vector3(g.x - v.you.x, 0f, g.y - v.you.y) * Spacing;
                var home = Spot(v.you.id);
                bool back = g.phase == "returning";
                bool working = g.phase == "gathering";
                var col = new Column
                {
                    Root = new GameObject("Gather column " + g.id).transform,
                    From = back ? site : home, To = back ? home : site,
                    Departs = back ? g.gatherEndsAt : g.departsAt, Arrives = back ? g.returnsAt : (working ? 0 : g.arrivesAt)
                };
                col.Root.SetParent(_columnRoot, false);
                var dir = col.To - col.From; dir.y = 0f;
                col.Root.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward);
                int shown = Mathf.Clamp(g.count / 4, 2, 6);
                var stacks = g.troops.Where(t => t.count > 0).ToList();
                for (int i = 0; i < shown && stacks.Count > 0; i++)
                {
                    var role = FieldPresenter.RoleFor(stacks[i % stacks.Count].unitId);
                    var local = working ? Quaternion.Euler(0f, i * (360f / shown), 0f) * new Vector3(0f, 0f, 4.2f) : new Vector3(((i % 2) - 0.5f) * 1.6f, 0f, -(i / 2) * 2.2f);
                    var rig = CharacterRig.Create(role, col.Root, local, 1.55f * 1.4f, i);
                    rig.transform.localRotation = Quaternion.Euler(0f, (working ? i * (360f / shown) + 180f : 0f) + (rig.Character == "Horse" ? CharacterRig.HorseYaw : 0f), 0f);
                    rig.Play(working ? "PickUp" : "Walking_A", 0f, 1f, (i * 0.17f) % 1f);
                }
                if (back) ArtLibrary.Spawn(g.kind == "lumber" ? "Props/resource_lumber" : g.kind == "food" ? "Props/sack" : "Props/resource_stone", col.Root, new Vector3(0f, 0f, 1.8f), TileScale * 0.7f, 0f);
                else if (!working) ArtLibrary.Spawn("Props/flag_blue", col.Root, new Vector3(0f, 0f, 1.8f), TileScale * 0.6f, 0f);
                string label = working ? "gathering " + g.cargo + " " + g.kind : back ? "↩ " + g.cargo + " " + g.kind : g.count + " → " + WorldDesk.NodeLabel(g.kind, g.level);
                Label(col.Root, label, new Color(0.75f, 0.95f, 0.6f), 5.5f);
                if (!working) MapDecor.Dashes(_columnRoot, col.From, col.To, back ? new Color(0.95f, 0.85f, 0.45f) : new Color(0.55f, 0.9f, 0.5f));
                _columns.Add(col);
            }
            // t87u: your field march on a bandit camp, a small column walking the dashed line to it
            if (fm != null && _campSpots.TryGetValue("camp:" + fm.npcId, out var campAt)
                && DateTimeOffset.TryParse(fm.departsAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dep)
                && DateTimeOffset.TryParse(fm.arrivesAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var arr))
            {
                var col = new Column { Root = new GameObject("Field march " + fm.npcName).transform, From = Spot(v.you.id), To = campAt, Departs = dep.ToUnixTimeSeconds(), Arrives = arr.ToUnixTimeSeconds() };
                col.Root.SetParent(_columnRoot, false);
                var dir = col.To - col.From; dir.y = 0f;
                col.Root.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward);
                int count = 0; if (fm.troops != null) foreach (var t in fm.troops) count += t.count;
                var roles = fm.troops != null ? fm.troops.Where(t => t.count > 0).Select(t => FieldPresenter.RoleFor(t.unitId)).ToList() : new List<CharacterRole>();
                if (roles.Count == 0) roles.Add(CharacterRole.Swordsman);
                int shown = Mathf.Clamp(count / 5, 3, 6);
                for (int i = 0; i < shown; i++)
                {
                    var local = new Vector3(((i % 2) - 0.5f) * 1.6f, 0f, -(i / 2) * 2.2f);
                    var rig = CharacterRig.Create(roles[i % roles.Count], col.Root, local, 1.55f * 1.4f, i);
                    rig.transform.localRotation = Quaternion.Euler(0f, rig.Character == "Horse" ? CharacterRig.HorseYaw : 0f, 0f);
                    rig.Play("Walking_A", 0f, 1f, (i * 0.17f) % 1f);
                }
                ArtLibrary.Spawn("Props/flag_blue", col.Root, new Vector3(0f, 0f, 1.8f), TileScale * 0.6f, 0f);
                Label(col.Root, count + " → " + fm.npcName, new Color(0.6f, 0.8f, 1f), 5f);
                MapDecor.Dashes(_columnRoot, col.From, col.To, new Color(1f, 0.42f, 0.32f));
                _columns.Add(col);
            }
            WarColumns(v);
            PlaceColumns();
        }

        private void PlaceColumns()
        {
            double now = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + _clockOffset;
            foreach (var c in _columns)
            {
                if (c.Arrives == 0) { c.Root.position = c.To; continue; } // a column at work stands on its site
                float t = c.Arrives > c.Departs ? Mathf.Clamp01((float)((now - c.Departs) / (c.Arrives - c.Departs))) : 1f;
                c.Root.position = Vector3.Lerp(c.From, c.To, Mathf.Lerp(0.08f, 0.92f, t));
            }
        }

        public int ColumnCount => _columns.Count;
        public void RefreshColumns() { _columnSig = ""; if (View != null) Columns(); }

        /// <summary>Capture hook: put the columns where they would be at a given fraction of the march.</summary>
        public void ColumnsAt(float fraction)
        {
            foreach (var c in _columns) c.Root.position = c.Arrives == 0 ? c.To : Vector3.Lerp(c.From, c.To, Mathf.Lerp(0.08f, 0.92f, fraction));
            _frozen = true;
        }
        private bool _frozen;

        public Vector3 Spot(string id) => _spots.TryGetValue(id, out var p) ? p : _nodeSpots.TryGetValue(id ?? "", out var n) ? n : _campSpots.TryGetValue(id ?? "", out var c) ? c : Origin;

        public void FocusCastle(string id, float distance = 70f)
        {
            _camera.FocusOn(Spot(id), distance);
            _camera.Snap();
        }

        // ---------------- board ----------------

        private void Rebuild()
        {
            var v = View;
            var you = v.you;
            var sig = v.stateId + ":" + you.id + ":" + you.x + "," + you.y + ":" + FocusX + "," + FocusY + ":" + string.Join(";", v.nearby.Select(c => c.id + c.keepLevel + (c.ally ? "a" : "") + c.allianceTag)) + "|" + string.Join(";", v.war.targets.Select(t => t.id + (t.shielded ? "s" : "")))
                + "|" + string.Join(";", v.nodes.Select(n => n.id + (n.amount * 4 / Math.Max(1, n.max)) + (n.occupied ? "o" : "") + (n.respawnIn > 0 ? "r" : ""))) + "|" + WarSignature(v);
            _campSig = CampSignature();
            sig += "|" + _campSig;
            if (sig == _signature) return;
            _signature = sig;
            if (_board != null) Destroy(_board.gameObject);
            _biome = null;
            ReturnMarkers();
            if (_ring != null) { Destroy(_ring); _ring = null; }
            _spots.Clear(); _castles.Clear(); _structures.Clear(); _nodes.Clear(); _nodeSpots.Clear(); _camps.Clear(); _campSpots.Clear();
            _board = new GameObject("State map board").transform;
            if (_sites == null) _sites = new GameObject("State map castles").transform;

            // the player sits near the rim of the sunflower state; the border river runs beyond them, away from the centre
            var centre = new Vector2(WorldDesk.MapSize / 2f, WorldDesk.MapSize / 2f);
            var away = new Vector2(you.x, you.y) - centre;
            _outward = away.sqrMagnitude < 1f ? Vector3.forward : new Vector3(away.x, 0f, away.y).normalized;
            float far = 0f;
            foreach (var c in v.nearby)
            {
                // M10c: the castle's logical 2x2 footprint, centred, relative to the focus tile
                var fp = WorldGrid.Footprint(WorldObjectKind.PlayerCastle);
                var p = TileSpot(c.x, c.y, fp.w, fp.h);
                _spots[c.id] = p; _castles[c.id] = c;
                far = Mathf.Max(far, Vector3.Dot(p - Origin, _outward));
            }
            _riverAt = far + 16f;
            // resource sites inside the drawn part of the state
            float reach = 0f;
            foreach (var c in v.nearby) reach = Mathf.Max(reach, (_spots[c.id] - Origin).magnitude);
            foreach (var n in v.nodes)
            {
                var p = TileSpot(n.x, n.y, 1, 1);
                if ((p - Origin).magnitude > reach + 2f || Vector3.Dot(p - Origin, _outward) > _riverAt - 6f) continue;
                _nodeSpots[n.id] = p; _nodes[n.id] = n;
            }

            // t87u: the bandit camps of your own field around your keep, in the direction they lie from it, further
            // out the higher their level
            var npcs = Field?.Data?.npcs;
            if (npcs != null)
                foreach (var npc in npcs)
                {
                    var off = new Vector3(npc.x, 0f, npc.y);
                    var dir = off.sqrMagnitude > 0.01f ? off.normalized : Vector3.right;
                    float radius = 30f + npc.level * 9f;
                    Vector3 p = Origin + dir * radius;
                    for (int k = 0; k < 16 && !Clear(p); k++) p = Origin + Quaternion.Euler(0f, (k + 1) * 23f * (k % 2 == 0 ? 1f : -1f), 0f) * dir * (radius + k);
                    _campSpots["camp:" + npc.id] = p; _camps["camp:" + npc.id] = npc;
                }

            // war targets in rows beyond the river, nearest power first in the middle
            var side = Vector3.Cross(Vector3.up, _outward);
            for (int i = 0; i < v.war.targets.Count; i++)
            {
                var t = v.war.targets[i];
                int row = i / 8, col = i % 8;
                float lateral = (col - 3.5f) * 19f + (row % 2 == 1 ? 9.5f : 0f);
                var p = Origin + _outward * (_riverAt + 30f + row * 20f) + side * lateral;
                _spots[t.id] = p; _castles[t.id] = t;
            }

            // M12: alliance towers and fortresses at their logical footprints (kept clear of decoration)
            WarSpots(reach);

            // t86u: textured hex prisms (Poly Haven grass / trail photos, plain snow) instead of KayKit hex_grass, whose
            // lime atlas tops read as flat yellow on phones
            var hexes = new HexBoardMesh(HexW);
            var hexSide = GroundMesh.Ground("rocky_trail_diff_1k", new Color(0.58f, 0.50f, 0.42f));
            var hexRock = GroundMesh.Ground("rocky_trail_diff_1k", new Color(0.80f, 0.78f, 0.74f));
            for (int q = -BoardRadius; q <= BoardRadius; q++)
            {
                for (int r = -BoardRadius; r <= BoardRadius; r++)
                {
                    int d = (Mathf.Abs(q) + Mathf.Abs(r) + Mathf.Abs(q + r)) / 2;
                    if (d > BoardRadius) continue;
                    var pos = Origin + _outward * 30f + new Vector3(HexW * (q + r * 0.5f), 0f, HexDz * r);
                    float along = Vector3.Dot(pos - Origin, _outward);
                    if (along > _riverAt - 2f && along < _riverAt + 12f) continue; // the border river
                    if (d == BoardRadius) continue;
                    bool enemyBank = along >= _riverAt + 12f;
                    float n = Noise(q, r, 2);
                    // t75u: which continent of the state this tile stands on (the board is drawn around you, so the
                    // tile's place in the state is your keep's tile plus its offset); straits are open water
                    int sx = FocusX + Mathf.RoundToInt((pos.x - Origin.x) / Spacing), sy = FocusY + Mathf.RoundToInt((pos.z - Origin.z) / Spacing);
                    string land = enemyBank ? "" : Continents.At(sx, sy);
                    if (land == Continents.Water)
                    {
                        if (Continents.Bridge(sx, sy)) hexes.Prism(pos, -5f, GroundMesh.Ground("rocky_trail_diff_1k", new Color(0.92f, 0.84f, 0.72f)), hexSide, GroundMesh.DirtTile);
                        continue;
                    }
                    // the Mirelands are half water: open pools between the grass, lilies on them
                    if (land == Continents.Marsh && Noise(q, r, 9) < 0.3f && Clear(pos))
                    {
                        if (Noise(q, r, 5) < 0.6f) ArtLibrary.Spawn("Nature/waterlily_" + (Noise(q, r, 6) < 0.5f ? "A" : "B"), _board, pos + Vector3.down * 0.28f * TileScale, TileScale, Noise(q, r, 3) * 360f);
                        continue;
                    }
                    string kind = enemyBank ? "" : land;
                    Material ground;
                    float tile = GroundMesh.GrassTile;
                    // t88u: each continent has its own ground photo (Poly Haven CC0): grainy snow, wind-rippled sand, wet mud
                    // between the Mirelands' grass, and deep green jungle grass
                    if (kind == Continents.Snow) { ground = GroundMesh.Ground("snow_grain_512", Color.Lerp(new Color(0.94f, 0.96f, 1f), Color.white, Mathf.Round(n * 2f) / 2f)); tile = GroundMesh.DirtTile; }
                    else if (kind == Continents.Desert) { ground = GroundMesh.Ground("sand_01_512", Color.Lerp(new Color(1f, 0.88f, 0.70f), new Color(1f, 0.95f, 0.82f), Mathf.Round(n * 2f) / 2f)); tile = GroundMesh.DirtTile; }
                    else if (kind == Continents.Marsh && Noise(q, r, 13) < 0.45f) { ground = GroundMesh.Ground("brown_mud_02_512", new Color(0.95f, 0.92f, 0.86f)); tile = GroundMesh.DirtTile; }
                    else ground = GroundMesh.Ground("aerial_grass_rock_diff_1k", HexGrass(kind, Mathf.Round(n * 2f) / 2f));
                    // green lands get raised crags at the rim instead of the KayKit grass mountains
                    bool clear = Clear(pos);
                    bool crag = clear && d >= BoardRadius - 2 && n < 0.5f && kind != Continents.Snow && kind != Continents.Desert;
                    if (crag) { pos.y += TileScale * (n < 0.25f ? 1.6f : 1.0f); if (n < 0.25f) { ground = hexRock; tile = GroundMesh.DirtTile; } }
                    hexes.Prism(pos, -5f, ground, hexSide, tile);
                    if (clear) Deco(kind, q, r, d, pos, n);
                }
            }
            hexes.Build(_board, "State hexes");
            if (_biome != null && _biome.childCount > 0) StaticBatchingUtility.Combine(_biome.gameObject);
            _landHere = Continents.At(FocusX, FocusY);
            BiomeProps.Weather(_landHere, _board, Origin + _outward * 18f, 110f);
            MiniMap();
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "State map river";
            Destroy(sea.GetComponent<Collider>());
            sea.transform.SetParent(_board, false);
            sea.transform.position = Origin + _outward * 30f + new Vector3(0f, -0.35f * TileScale, 0f);
            sea.transform.localScale = new Vector3(40f, 1f, 40f);
            var rr = sea.GetComponent<Renderer>();
            rr.sharedMaterial = ArtLibrary.Material("Water");
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            foreach (var pair in _castles) Castle(pair.Value, _spots[pair.Key]);
            // M10c: the state capital (10x10 tiles) and other large world objects streamed in, at their logical footprints
            foreach (var o in v.objects)
                if (o.kind == WorldObjectKind.StateCapital.ToString() || o.kind == WorldObjectKind.RegionalCity.ToString())
                    Landmark(o);
            WarBoard();
            foreach (var pair in _nodes) Site(pair.Value, _nodeSpots[pair.Key]);
            foreach (var pair in _camps) Camp(pair.Key, pair.Value, _campSpots[pair.Key]);
            _ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _ring.name = "Selection";
            Destroy(_ring.GetComponent<Collider>());
            _ring.transform.SetParent(_sites, false);
            _ring.transform.localScale = new Vector3(Spacing * 2.3f, 0.08f, Spacing * 2.3f); // round the 2x2 castle footprint
            _ring.GetComponent<Renderer>().sharedMaterial = ArtLibrary.Material("PlotGold");
        }

        private string _landHere = "";

        private Transform _biome;

        /// <summary>A Blender-built biome prop (tools/build_estate.py, Map_*), parented under one root that is static-batched.</summary>
        private void Prop(string model, Vector3 pos, float yaw, float scale)
        {
            if (_biome == null)
            {
                _biome = new GameObject("Biome props").transform;
                _biome.SetParent(_board, false);
            }
            var go = ArtLibrary.Spawn("Estate/" + model, _biome, pos, scale, yaw, null);
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>
        /// The props on one tile (t88u: fuller and more distinct). Frostmark: snow pines, snow-capped rocks, ice shards,
        /// drifts and frozen ponds under white peaks. Sunscorch: sandstone mesas and arches, dunes, cacti, oases with palms.
        /// Mirelands: mud pools with reeds, drowned dead trees, fishers' stilt huts. Verdant Wilds: buttress-rooted
        /// canopy trees, ferns, palms and overgrown ruins.
        /// </summary>
        private void Deco(string land, int q, int r, int d, Vector3 pos, float n)
        {
            float yaw = Mathf.Floor(Noise(q, r, 3) * 6f) * 60f, n2 = Noise(q, r, 4);
            var leaf = ArtLibrary.Tinted("KayKitAtlas", new Color(0.80f, 0.86f, 0.78f));
            bool rim = d >= BoardRadius - 2 && n < 0.5f;
            float s = 0.85f + n2 * 0.35f;
            switch (land)
            {
                case Continents.Snow:
                    if (rim) ArtLibrary.Paint(ArtLibrary.Spawn(n < 0.25f ? "Nature/mountain_A" : "Nature/mountain_B", _board, pos, TileScale, yaw), ArtLibrary.Tinted("LitBase", new Color(0.86f, 0.89f, 0.95f)));
                    else if (n < 0.26f) for (int i = 0; i < 4; i++) BiomeProps.Spawn(BiomeProps.SnowPine, _board, pos + Scatter(q, r, i, 3f), 1.5f + n2 * 0.9f, yaw + i * 70f);
                    else if (n < 0.33f) Prop("Map_SnowRock", pos, yaw, s);
                    else if (n < 0.38f) Prop("Map_IceShards", pos, yaw, s);
                    else if (n < 0.45f) Prop("Map_Snowdrift", pos, yaw, s);
                    else if (n < 0.48f) Prop("Map_FrozenPond", pos, yaw, 1f);
                    else if (n < 0.56f) { BiomeProps.Spawn(BiomeProps.SnowPine, _board, pos + Scatter(q, r, 0, 2.5f), 1.8f, yaw); Prop("Map_Snowdrift", pos + Scatter(q, r, 1, 2f), yaw + 90f, 0.6f); }
                    break;
                case Continents.Desert:
                    if (rim) ArtLibrary.Paint(ArtLibrary.Spawn(n < 0.25f ? "Nature/hills_A" : "Nature/hill_single_B", _board, pos, TileScale, yaw), ArtLibrary.Tinted("LitBase", new Color(0.82f, 0.64f, 0.42f)));
                    else if (n < 0.12f) for (int i = 0; i < 3; i++) BiomeProps.Spawn(BiomeProps.Cactus, _board, pos + Scatter(q, r, i, 2.8f), 1.1f + n2 * 0.6f, yaw + i * 90f);
                    else if (n < 0.15f) { Prop("Map_Oasis", pos, yaw, 1f); for (int i = 0; i < 3; i++) BiomeProps.Spawn(BiomeProps.Palm, _board, pos + Scatter(q, r, i, 3.4f), 1.3f + n2 * 0.4f, yaw + i * 120f); }
                    else if (n < 0.22f) Prop("Map_Mesa", pos, yaw, s);
                    else if (n < 0.34f) Prop("Map_Dune", pos, yaw, s * 1.1f);
                    else if (n < 0.37f) Prop("Map_DesertArch", pos, yaw, s);
                    else if (n < 0.42f) ArtLibrary.Paint(ArtLibrary.Spawn("Nature/rock_single_" + (char)('A' + (int)(n2 * 4.99f)), _board, pos, TileScale, yaw), ArtLibrary.Tinted("LitBase", new Color(0.78f, 0.58f, 0.40f)));
                    break;
                case Continents.Marsh:
                    if (rim) Prop("Map_DeadTree", pos, yaw, 1.4f);
                    else if (n < 0.2f) for (int i = 0; i < 4; i++) BiomeProps.Spawn(BiomeProps.Reeds, _board, pos + Scatter(q, r, i, 3f), 1.6f + n2, yaw + i * 50f);
                    else if (n < 0.3f) Prop("Map_MudPool", pos, yaw, s);
                    else if (n < 0.4f) Prop("Map_DeadTree", pos, yaw, s * 1.1f);
                    else if (n < 0.43f) Prop("Map_StiltHut", pos, yaw, 1f);
                    else if (n < 0.5f) ArtLibrary.Paint(ArtLibrary.Spawn("Nature/trees_B_small", _board, pos, TileScale, yaw), ArtLibrary.Tinted("KayKitAtlas", new Color(0.50f, 0.58f, 0.46f)));
                    else if (n < 0.55f) ArtLibrary.Spawn("Nature/waterplant_A", _board, pos, TileScale, yaw);
                    break;
                case Continents.Jungle:
                    if (rim) Prop(n < 0.25f ? "Map_JungleTree" : "Map_JungleTree2", pos, yaw, 1.3f);
                    else if (n < 0.22f) { Prop(n2 < 0.5f ? "Map_JungleTree" : "Map_JungleTree2", pos, yaw, s); Prop("Map_Ferns", pos + Scatter(q, r, 1, 3f), yaw + 60f, 0.8f); }
                    else if (n < 0.32f) for (int i = 0; i < 2; i++) BiomeProps.Spawn(BiomeProps.Palm, _board, pos + Scatter(q, r, i, 2.6f), 1.4f + n2 * 0.5f, yaw + i * 140f);
                    else if (n < 0.44f) Prop("Map_Ferns", pos, yaw, s);
                    else if (n < 0.47f) Prop("Map_JungleRuin", pos, yaw, 1f);
                    else if (n < 0.56f) ArtLibrary.Paint(ArtLibrary.Spawn(n2 < 0.5f ? "Nature/trees_B_large" : "Nature/trees_A_large", _board, pos, TileScale, yaw), ArtLibrary.Tinted("KayKitAtlas", new Color(0.55f, 0.85f, 0.50f)));
                    break;
                default:
                    string deco = null;
                    if (rim) deco = n < 0.25f ? "Nature/rock_single_" + (char)('A' + (int)(n2 * 4.99f)) : "Nature/trees_B_large";
                    else if (n < 0.16f) deco = "Nature/trees_A_medium";
                    else if (n < 0.24f) deco = "Nature/trees_B_small";
                    if (deco != null) ArtLibrary.Paint(ArtLibrary.Spawn(deco, _board, pos, TileScale, yaw), leaf);
                    break;
            }
        }

        /// <summary>Tints for the grass photo per continent (multiplied, so close to white).</summary>
        private static Color HexGrass(string land, float n)
        {
            switch (land)
            {
                case Continents.Marsh: return Color.Lerp(new Color(0.66f, 0.76f, 0.62f), new Color(0.72f, 0.80f, 0.64f), n);
                case Continents.Jungle: return Color.Lerp(new Color(0.52f, 0.86f, 0.44f), new Color(0.60f, 0.92f, 0.48f), n);
                case "": return new Color(1.00f, 0.90f, 0.70f); // the far bank: dry heath
                default: return Color.Lerp(new Color(0.86f, 1.00f, 0.80f), new Color(0.94f, 1.00f, 0.84f), n);
            }
        }

        private static Vector3 Scatter(int q, int r, int i, float spread)
        {
            float a = Noise(q + i * 13, r - i * 7, 11) * Mathf.PI * 2f, d = (0.3f + Noise(q - i, r + i, 12) * 0.7f) * spread;
            return new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
        }

        private RawImage _mini;
        private RectTransform _miniDot, _miniView;
        private TextMeshProUGUI _miniText;
        private static Texture2D _miniTex;

        /// <summary>The whole state in the top-right corner: the four continents, the straits, your keep and the part drawn in 3D.</summary>
        private void MiniMap()
        {
            var v = View;
            if (_mini == null || v == null || v.you == null) return;
            if (_miniTex == null) _miniTex = BiomeProps.Minimap(160);
            _mini.texture = _miniTex;
            float size = WorldDesk.MapSize;
            var box = ((RectTransform)_mini.transform).rect.size;
            _miniDot.anchoredPosition = new Vector2(v.you.x / size * box.x, v.you.y / size * box.y);
            // M10c: the frame is the 3x3 chunks streamed round the focus tile
            float w = Mathf.Max(6f, (v.chunkTiles > 0 ? v.chunkTiles : WorldGrid.ChunkTiles) * 3f / size * box.x);
            _miniView.sizeDelta = new Vector2(w, w);
            _miniView.anchoredPosition = new Vector2((FocusX + 1f) / size * box.x, (FocusY + 1f) / size * box.y);
            var lines = new List<string>();
            foreach (var c in v.continents)
                lines.Add((c.yours ? "<color=#EEC261>> " : "<color=#E8DCC0>") + c.name + "</color>  <size=85%>" + c.keeps.ToString("N0", CultureInfo.InvariantCulture) + " keeps · " + c.players + " lords</size>");
            _miniText.text = string.Join("\n", lines);
        }

        private bool Clear(Vector3 pos)
        {
            foreach (var p in _spots.Values) if ((p - pos).sqrMagnitude < 11f * 11f) return false;
            foreach (var p in _nodeSpots.Values) if ((p - pos).sqrMagnitude < 8f * 8f) return false;
            foreach (var p in _campSpots.Values) if ((p - pos).sqrMagnitude < 8f * 8f) return false;
            return true;
        }

        // ---------------- M10c pooled markers ----------------

        private readonly Dictionary<string, Stack<Transform>> _pool = new Dictionary<string, Stack<Transform>>();
        private Transform _poolRoot;
        public int PooledMarkers { get { int n = 0; foreach (var st in _pool.Values) n += st.Count; return n; } }
        public int MarkersBuilt { get; private set; }

        /// <summary>Every castle and site marker goes back to the pool (its look kept, its name plate and shield dropped).</summary>
        private void ReturnMarkers()
        {
            if (_sites == null) return;
            if (_poolRoot == null) { _poolRoot = new GameObject("Map marker pool").transform; _poolRoot.gameObject.SetActive(false); }
            for (int i = _sites.childCount - 1; i >= 0; i--)
            {
                var child = _sites.GetChild(i);
                var m = child.GetComponent<MapCastle>();
                if (m == null || string.IsNullOrEmpty(m.PoolKey)) { Destroy(child.gameObject); continue; }
                for (int k = child.childCount - 1; k >= 0; k--)
                {
                    var part = child.GetChild(k);
                    if (part.name != "Model") Destroy(part.gameObject);
                }
                child.SetParent(_poolRoot, false);
                if (!_pool.TryGetValue(m.PoolKey, out var stack)) _pool[m.PoolKey] = stack = new Stack<Transform>();
                stack.Push(child);
            }
        }

        private Transform TakeMarker(string key, string name, out bool fresh)
        {
            fresh = false;
            Transform root;
            if (_pool.TryGetValue(key, out var stack) && stack.Count > 0) root = stack.Pop();
            else
            {
                root = new GameObject().transform;
                root.gameObject.AddComponent<MapCastle>().PoolKey = key;
                fresh = true;
                MarkersBuilt++;
            }
            root.name = name;
            root.SetParent(_sites, false);
            return root;
        }

        private void Castle(CastleView c, Vector3 at)
        {
            var fp = WorldGrid.Footprint(WorldObjectKind.PlayerCastle);
            string key = "castle:" + CastleLook(c);
            var root = TakeMarker(key, "Castle " + c.lord, out bool fresh);
            root.position = at;
            float yaw = Noise(c.x, c.y, 7) * 360f;
            if (fresh) CastleBody(root, c, yaw);
            float size = fp.w * Spacing;
            var col = root.GetComponent<BoxCollider>(); if (col == null) col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, size * 0.5f, 0f);
            col.size = new Vector3(size, size, size);
            root.GetComponent<MapCastle>().Id = c.id;
            // t87u: a shield dome over keeps that cannot be raided now (beginner shield, or burned and shielded)
            if (c.shielded) MapDecor.Shield(root, size * 0.5f);
            if (c.you || c.ally || c.enemy || c.keepLevel >= 12 || (at - Origin).sqrMagnitude < 34f * 34f)
            {
                string tag = string.IsNullOrEmpty(c.allianceTag) ? "" : "[" + c.allianceTag + "] ";
                var color = c.you ? new Color(0.55f, 0.75f, 1f) : c.ally ? new Color(0.6f, 0.8f, 1f) : c.enemy ? new Color(1f, 0.5f, 0.42f) : new Color(0.96f, 0.91f, 0.8f);
                var badge = c.you || c.ally ? new Color(0.45f, 0.68f, 1f) : c.enemy ? new Color(0.95f, 0.38f, 0.3f) : new Color(0.95f, 0.76f, 0.32f);
                bool mine = c.you || c.ally || (!string.IsNullOrEmpty(c.allianceId) && View?.you != null && c.allianceId == View.you.allianceId);
                MapDecor.Plate(root, (c.you ? "YOU · " : "") + tag + c.lord + (c.shielded ? "  <size=75%><color=#9FD0FF>SHIELD</color></size>" : ""), color, size + 4.5f, c.keepLevel, badge, mine);
            }
        }

        private void Landmark(MapObjectView o)
        {
            var root = TakeMarker("landmark:" + o.kind, o.kind + " " + o.id, out bool fresh);
            root.position = TileSpot(o.x, o.y, o.w, o.h);
            if (fresh) LandmarkBody(root, o);
            float size = o.w * Spacing;
            var col = root.GetComponent<BoxCollider>(); if (col == null) col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, size * 0.3f, 0f);
            col.size = new Vector3(size, size * 0.6f, size);
            root.GetComponent<MapCastle>().Id = o.id;
            string title = o.kind == WorldObjectKind.StateCapital.ToString() ? "State capital" : o.kind == WorldObjectKind.RegionalCity.ToString() ? "Regional city" : "Alliance fortress";
            MapDecor.Plate(root, title + "  <size=75%>" + o.x + ":" + o.y + "</size>", new Color(1f, 0.9f, 0.6f), size * 0.55f + 4f, 0, new Color(0.95f, 0.76f, 0.32f), true);
        }

        /// <summary>A great keep inside a curtain of towers, shrunk (t104u) into the object's logical footprint (10x10 for the capital).</summary>
        public static Transform LandmarkBody(Transform root, MapObjectView o)
        {
            var body = new GameObject("Model").transform;
            body.SetParent(root, false);
            float side = o.w * Spacing;
            var keep = ArtLibrary.Spawn("Castle/Castle_GreatKeep", body, Vector3.zero, 1f, 0f, null);
            var b = ArtLibrary.LocalBounds(keep);
            float width = Mathf.Max(b.size.x, b.size.z);
            if (width > 0.01f) keep.transform.localScale = Vector3.one * (side * 0.5f / width);
            for (int i = 0; i < 8; i++)
            {
                var off = Quaternion.Euler(0f, i * 45f, 0f) * new Vector3(0f, 0f, side * 0.4f);
                var tower = ArtLibrary.Spawn("Castle/Castle_Tower", body, off, 1f, i * 45f, null);
                var tb = ArtLibrary.LocalBounds(tower);
                float tw = Mathf.Max(tb.size.x, tb.size.z);
                if (tw > 0.01f) tower.transform.localScale = Vector3.one * (side * 0.12f / tw);
            }
            BuildingVisuals.FitFootprint(root, body, o.w * Spacing * 0.96f, o.h * Spacing * 0.96f);
            return body;
        }

        /// <summary>For the shots: how many markers carry a name plate and how many of those draw.</summary>
        public string PlateReport()
        {
            if (_sites == null) return "no markers";
            int plates = 0, drawn = 0, markers = 0;
            foreach (Transform m in _sites)
            {
                markers++;
                var p = m.Find("Nameplate");
                if (p == null) continue;
                plates++;
                foreach (var r in p.GetComponentsInChildren<Renderer>()) if (r.enabled) { drawn++; break; }
            }
            return markers + " markers, " + plates + " plates, " + drawn + " drawn (declutter: " + LabelDeclutter.Registered + " labels, " + LabelDeclutter.Visible + " visible, " + LabelDeclutter.PinnedVisible + " pinned)";
        }

        /// <summary>What a castle marker looks like (the pool key): keep or great keep, towers, flag colour.</summary>
        public static string CastleLook(CastleView c)
        {
            string flag = c.you || c.ally ? "blue" : c.enemy ? "red" : string.IsNullOrEmpty(c.allianceTag) ? "yellow" : "green";
            return (c.keepLevel >= 15 ? "great" : "keep") + (c.keepLevel >= 20 ? 4 : c.keepLevel >= 8 ? 2 : 0) + flag + Mathf.Clamp(c.keepLevel, 1, 30) / 5;
        }

        /// <summary>
        /// The keep, its towers and flag under root/Model, then shrunk (t104u) until the ground-plane bounds fit the castle's
        /// logical 2x2 tile footprint on the map (2 x <see cref="Spacing"/> per side).
        /// </summary>
        public static Transform CastleBody(Transform root, CastleView c, float yaw)
        {
            var body = new GameObject("Model").transform;
            body.SetParent(root, false);
            var fp = WorldGrid.Footprint(WorldObjectKind.PlayerCastle);
            string model = c.keepLevel >= 15 ? "Castle/Castle_GreatKeep" : "Castle/Castle_Keep";
            var keep = ArtLibrary.Spawn(model, body, Vector3.zero, 1f, yaw, null);
            var b = ArtLibrary.LocalBounds(keep);
            float width = Mathf.Max(b.size.x, b.size.z);
            float target = 7f + Mathf.Clamp(c.keepLevel, 1, 30) * 0.22f;
            if (width > 0.01f) keep.transform.localScale = Vector3.one * (target / width);
            if (c.keepLevel >= 8)
            {
                int towers = c.keepLevel >= 20 ? 4 : 2;
                for (int i = 0; i < towers; i++)
                {
                    var off = Quaternion.Euler(0f, yaw + 45f + i * (360f / towers), 0f) * new Vector3(0f, 0f, target * 0.62f);
                    var tower = ArtLibrary.Spawn("Castle/Castle_Tower", body, off, 1f, yaw, null);
                    var tb = ArtLibrary.LocalBounds(tower);
                    float tw = Mathf.Max(tb.size.x, tb.size.z);
                    if (tw > 0.01f) tower.transform.localScale = Vector3.one * (target * 0.3f / tw);
                }
            }
            string flag = c.you ? "Props/flag_blue" : c.ally ? "Props/flag_blue" : c.enemy ? "Props/flag_red" : (string.IsNullOrEmpty(c.allianceTag) ? "Props/flag_yellow" : "Props/flag_green");
            ArtLibrary.Spawn(flag, body, Quaternion.Euler(0f, yaw, 0f) * new Vector3(target * 0.55f, 0f, -target * 0.45f), TileScale * 0.8f, yaw);
            // bigger keeps fill more of their plot, but never past it
            float fill = 0.78f + 0.2f * Mathf.Clamp01(c.keepLevel / 30f);
            BuildingVisuals.FitFootprint(root, body, fp.w * Spacing * fill, fp.h * Spacing * fill);
            return body;
        }

        /// <summary>A resource site from the hex kit: wheat field and sacks, a stand of trees and cut logs, a quarry of stone, or a dark ore outcrop.</summary>
        private void Site(NodeView n, Vector3 at)
        {
            bool dry = n.amount <= 0 || n.respawnIn > 0;
            var root = TakeMarker("site:" + n.kind + (dry ? "x" : "o") + Mathf.Min(n.level, 3) + (Continents.At(n.x, n.y) == Continents.Desert ? "d" : ""), "Site " + n.id, out bool fresh);
            root.position = at;
            if (fresh) SiteBody(root, n);
            var col = root.GetComponent<BoxCollider>(); if (col == null) col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 2.5f, 0f);
            col.size = new Vector3(Spacing * 1.6f, 5f, Spacing * 1.6f); // a finger-sized tap target round the 1x1 tile
            root.GetComponent<MapCastle>().Id = n.id;
            var color = dry ? new Color(0.7f, 0.66f, 0.6f) : n.kind == "water" ? new Color(0.55f, 0.82f, 1f) : n.kind == "food" ? new Color(0.95f, 0.85f, 0.45f) : n.kind == "lumber" ? new Color(0.6f, 0.9f, 0.5f) : n.kind == "stone" ? new Color(0.85f, 0.85f, 0.9f) : new Color(0.95f, 0.65f, 0.5f);
            Label(root, (n.kind == "water" ? (Continents.At(n.x, n.y) == Continents.Desert ? "Oasis Lv " : "Spring Lv ") + n.level : WorldDesk.NodeLabel(n.kind, n.level)) + (dry ? "  (worked out)" : "  " + n.amount.ToString("N0", CultureInfo.InvariantCulture)), color, 6.5f);
        }

        /// <summary>The site's props under root/Model, shrunk (t104u) into its logical 1x1 map tile.</summary>
        public static Transform SiteBody(Transform root, NodeView n)
        {
            var body = new GameObject("Model").transform;
            body.SetParent(root, false);
            float yaw = Mathf.Floor(Noise(n.x, n.y, 9) * 6f) * 60f;
            bool dry = n.amount <= 0 || n.respawnIn > 0;
            var pale = ArtLibrary.Tinted("KayKitAtlas", dry ? new Color(0.62f, 0.58f, 0.5f) : Color.white);
            float s = TileScale * (0.85f + n.level * 0.07f);
            switch (n.kind)
            {
                case "food":
                    ArtLibrary.Paint(ArtLibrary.Spawn("Neutral/building_grain", body, Vector3.zero, s, yaw), pale);
                    ArtLibrary.Paint(ArtLibrary.Spawn("Props/sack", body, Quaternion.Euler(0f, yaw, 0f) * new Vector3(3.2f, 0f, -2.2f), TileScale, yaw), pale);
                    break;
                case "lumber":
                    if (!dry) ArtLibrary.Paint(ArtLibrary.Spawn(n.level >= 3 ? "Nature/trees_A_large" : "Nature/trees_B_medium", body, Vector3.zero, s, yaw), pale);
                    else ArtLibrary.Paint(ArtLibrary.Spawn("Nature/trees_A_cut", body, Vector3.zero, s, yaw), pale);
                    ArtLibrary.Paint(ArtLibrary.Spawn("Props/resource_lumber", body, Quaternion.Euler(0f, yaw, 0f) * new Vector3(3.4f, 0f, -2f), TileScale, yaw), pale);
                    break;
                case "water":
                    // M10b: springs, and oases on the Sunscorch desert
                    ArtLibrary.Spawn(Continents.At(n.x, n.y) == Continents.Desert ? "Estate/Low_Oasis" : "Estate/Low_Spring", body, Vector3.zero, s * 0.55f, yaw, null);
                    break;
                case "stone":
                    ArtLibrary.Paint(ArtLibrary.Spawn("Nature/rock_single_C", body, Vector3.zero, s * 1.2f, yaw), pale);
                    ArtLibrary.Paint(ArtLibrary.Spawn("Props/resource_stone", body, Quaternion.Euler(0f, yaw, 0f) * new Vector3(3.2f, 0f, -2f), TileScale, yaw), pale);
                    ArtLibrary.Paint(ArtLibrary.Spawn("Props/resource_stone", body, Quaternion.Euler(0f, yaw, 0f) * new Vector3(-3f, 0f, -2.4f), TileScale * 0.8f, yaw + 40f), pale);
                    break;
                default:
                    var ore = ArtLibrary.Tinted("KayKitAtlas", dry ? new Color(0.5f, 0.48f, 0.46f) : new Color(0.58f, 0.42f, 0.36f));
                    ArtLibrary.Paint(ArtLibrary.Spawn("Nature/rock_single_E", body, Vector3.zero, s * 1.25f, yaw), ore);
                    ArtLibrary.Paint(ArtLibrary.Spawn("Nature/rock_single_A", body, Quaternion.Euler(0f, yaw, 0f) * new Vector3(-2.6f, 0f, 2f), s * 0.8f, yaw + 90f), ore);
                    ArtLibrary.Paint(ArtLibrary.Spawn("Props/wheelbarrow", body, Quaternion.Euler(0f, yaw, 0f) * new Vector3(3.2f, 0f, -2.2f), TileScale, yaw), pale);
                    break;
            }
            var fp = WorldGrid.Footprint(WorldObjectKind.ResourceTile);
            BuildingVisuals.FitFootprint(root, body, fp.w * Spacing * 0.96f, fp.h * Spacing * 0.96f);
            return body;
        }

        /// <summary>A bandit camp of your field on the state map: tents, a red tower and idle bandits round it, a level badge.</summary>
        private void Camp(string key, NpcDto npc, Vector3 at)
        {
            var root = new GameObject("Camp " + npc.name).transform;
            root.SetParent(_sites, false);
            root.position = at;
            float face = Quaternion.LookRotation((Origin - at).sqrMagnitude > 0.01f ? (Origin - at).normalized : Vector3.forward).eulerAngles.y;
            if (npc.defeated)
            {
                ArtLibrary.Spawn("Neutral/building_destroyed", root, Vector3.zero, TileScale * 0.8f, face);
                ArtLibrary.Spawn("Props/flag_blue", root, new Vector3(1.6f, 0f, 1.2f), TileScale * 0.7f, face);
            }
            else
            {
                ArtLibrary.Spawn(npc.level >= 3 ? "BuildingsRed/building_tower_A_red" : "BuildingsRed/building_tower_base_red", root, Vector3.zero, TileScale * 0.8f, face);
                ArtLibrary.Spawn("Props/tent", root, Quaternion.Euler(0f, face, 0f) * new Vector3(2.8f, 0f, -1.4f), TileScale * 0.8f, face + 30f);
                if (npc.level >= 2) ArtLibrary.Spawn("Props/tent", root, Quaternion.Euler(0f, face, 0f) * new Vector3(-2.8f, 0f, -1.6f), TileScale * 0.8f, face - 25f);
                ArtLibrary.Spawn("Props/flag_red", root, Quaternion.Euler(0f, face, 0f) * new Vector3(1.8f, 0f, 2f), TileScale * 0.7f, face);
                int guards = Mathf.Clamp(npc.level + 1, 2, 4);
                for (int i = 0; i < guards; i++)
                {
                    var role = i % 3 == 2 ? CharacterRole.Archer : i % 2 == 0 ? CharacterRole.Swordsman : CharacterRole.Spearman;
                    var local = Quaternion.Euler(0f, face + (i - (guards - 1) * 0.5f) * 34f, 0f) * new Vector3(0f, 0f, 4.4f);
                    var g = CharacterRig.Create(role, root, local, 1.55f * 1.3f, i, true);
                    g.Face(-local);
                    g.Play(role == CharacterRole.Archer ? "Idle" : i % 2 == 0 ? "2H_Melee_Idle" : "Idle", 0f, 0.9f + i * 0.05f, i * 0.23f);
                }
            }
            var col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 2.5f, 0f);
            col.size = new Vector3(10f, 5f, 10f);
            root.gameObject.AddComponent<MapCastle>().Id = key;
            int men = 0; if (npc.troops != null) foreach (var t in npc.troops) men += t.count;
            MapDecor.Plate(root, npc.name + (npc.defeated ? "  <color=#8FD07A>TAKEN</color>" : "  <size=80%><color=#FFB0A0>" + men + " men</color></size>"),
                new Color(1f, 0.88f, 0.78f), 9f, npc.level, npc.defeated ? new Color(0.55f, 0.75f, 0.5f) : new Color(0.92f, 0.3f, 0.24f));
        }

        private static void Label(Transform root, string text, Color color, float y)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            var t = go.AddComponent<TextMeshPro>();
            t.font = UiSkin.TitleFont;
            t.text = text;
            t.fontSize = 6f;
            t.alignment = TextAlignmentOptions.Center;
            t.color = color;
            t.outlineWidth = 0.25f;
            t.outlineColor = new Color32(20, 14, 8, 255);
            t.fontStyle = FontStyles.Bold;
            t.rectTransform.sizeDelta = new Vector2(40f, 3f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            go.AddComponent<Billboard>();
            var size = t.GetPreferredValues(text, 60f, 4f);
            LabelDeclutter.Add(go, y < 6f ? 500f : -10f, size.x + 0.6f, 2.2f, 0f);
        }

        public static float Noise(int q, int r, int salt)
        {
            unchecked
            {
                uint h = (uint)(q * 73856093) ^ (uint)(r * 19349663) ^ (uint)(salt * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFF) / 65535f;
            }
        }

        // ---------------- selection ----------------

        public void Select(string id)
        {
            Second(null, false, null);
            if (View != null && _structures.TryGetValue(id ?? "", out var structure)) { SelectStructure(structure); return; }
            if (View != null && _nodes.TryGetValue(id ?? "", out var site)) { SelectSite(site); return; }
            if (View != null && _camps.TryGetValue(id ?? "", out var camp)) { SelectCamp(id, camp); return; }
            if (View == null || !_castles.TryGetValue(id ?? "", out var c)) return;
            SelectedId = id;
            if (_ring != null) _ring.transform.position = Spot(id) + Vector3.up * 0.15f;
            var w = View.war;
            string relation = c.you ? "Your keep" : c.ally ? "Ally" + (string.IsNullOrEmpty(c.allianceTag) ? "" : " [" + c.allianceTag + "]") : c.enemy ? "Enemy — " + w.enemyStateName : string.IsNullOrEmpty(c.allianceTag) ? "Unaligned lord" : "[" + c.allianceTag + "]";
            _info.text = "<color=#EEC261>" + c.lord + "</color> — " + c.name + "   <size=80%>" + relation + (c.bot ? " · bot" : "") + (c.enemy ? "" : " · tile " + c.x + ":" + c.y) + "</size>\nKeep " + c.keepLevel + (c.enemy || string.IsNullOrEmpty(c.continent) ? "" : " · " + Continents.Name(c.continent)) + " · power " + c.power.ToString("N0", CultureInfo.InvariantCulture)
                + (c.enemy ? " · " + c.defenders + " defenders" + (c.shielded ? " · shielded" : "") : c.you ? "" : " · " + c.distance + " leagues away");
            _action = null;
            int home = View.home.Sum(t => t.count);
            if (c.ally && !c.you)
            {
                var member = View.members.FirstOrDefault(m => m.id == c.id);
                var pick = AlliancePanel.Pick(View.home, Math.Min(member != null ? member.room : 0, 20));
                _actLabel.text = pick.Count > 0 ? "REINFORCE " + pick.Sum(t => t.count) : "REINFORCE";
                _act.interactable = pick.Count > 0;
                _action = () => Panel.Act(new WorldRequest { action = "reinforce", targetId = c.id, troops = pick }, "The column sets out.", Refresh);
            }
            else if (c.enemy)
            {
                _actLabel.text = w.open ? "ATTACK (" + home + ")" : "WAR CLOSED";
                _act.interactable = w.open && !c.shielded && home > 0;
                var troops = WorldDesk.Copy(View.home);
                _action = () => Panel.Act(new WorldRequest { action = "attack", targetId = c.id, troops = troops }, "The column marches.", Refresh);
            }
            else
            {
                _actLabel.text = "ALLIANCE";
                _act.interactable = true;
                _action = () => { Close(); Panel.Open("ALLIANCE"); };
            }
            CastleWar(c);
        }

        /// <summary>The bandit camp card: level and garrison, then ATTACK with everyone at home (the field's own march).</summary>
        private void SelectCamp(string key, NpcDto npc)
        {
            SelectedId = key;
            if (_ring != null) _ring.transform.position = Spot(key) + Vector3.up * 0.15f;
            int men = 0; if (npc.troops != null) foreach (var t in npc.troops) men += t.count;
            var data = Field?.Data;
            int home = 0; if (data?.troops != null) foreach (var t in data.troops) home += t.count;
            bool marching = data != null && data.hasMarch;
            _info.text = "<color=#EEC261>" + npc.name + "</color>   <size=80%>bandit camp · level " + npc.level + "</size>\n"
                + (npc.defeated ? "<color=#8FD07A>Taken: the road is safe.</color>" : men + " bandits hold it. " + (home > 0 ? "You have " + home + " soldiers at home." : "<color=#FF8A7A>No soldiers at home: train some at the barracks.</color>"));
            _action = null;
            if (npc.defeated) { _actLabel.text = "TAKEN"; _act.interactable = false; return; }
            if (marching) { _actLabel.text = "COLUMN OUT"; _act.interactable = false; return; }
            _actLabel.text = "ATTACK (" + home + ")";
            _act.interactable = home > 0;
            _action = () => Field.March(npc.id, () => { _columnSig = ""; Columns(); Select(key); });
        }

        /// <summary>The site card: stock, rate and march time, then GATHER with the soldiers at home, or RECALL for your own column there.</summary>
        private void SelectSite(NodeView n)
        {
            SelectedId = n.id;
            if (_ring != null) _ring.transform.position = Spot(n.id) + Vector3.up * 0.15f;
            var mine = View.gathers.FirstOrDefault(g => g.nodeId == n.id);
            string stock = n.respawnIn > 0 ? "worked out · grows back in " + (n.respawnIn / 60 + 1) + " min" : n.amount.ToString("N0", CultureInfo.InvariantCulture) + " / " + n.max.ToString("N0", CultureInfo.InvariantCulture) + " " + n.kind;
            var pick = AlliancePanel.Pick(View.home, 60);
            int carry = WorldDesk.Capacity(pick);
            _info.text = "<color=#EEC261>" + WorldDesk.NodeLabel(n.kind, n.level) + "</color>   <size=80%>" + stock + "</size>\n"
                + n.ratePerMinute.ToString("0", CultureInfo.InvariantCulture) + " " + n.kind + " a minute · march " + n.marchSeconds + " s each way · " + n.distance + " leagues"
                + (mine != null ? "\n<color=#9EE07A>Your column: " + mine.phase + " · carrying " + mine.cargo + " / " + mine.capacity + "</color>" : pick.Count > 0 ? "\nSend " + pick.Sum(t => t.count) + " soldiers · carry " + carry : "\n<color=#FF8A7A>No soldiers at home: train some at the barracks.</color>");
            _action = null;
            if (mine != null)
            {
                _actLabel.text = mine.phase == "returning" ? "ON THE WAY HOME" : "RECALL";
                _act.interactable = mine.phase != "returning";
                _action = () => Panel.Act(new WorldRequest { action = "recall_gather", requestId = mine.id }, "The column turns for home.", Refresh);
            }
            else if (n.occupied || n.respawnIn > 0 || n.amount <= 0)
            {
                _actLabel.text = n.occupied ? "OCCUPIED" : "WORKED OUT";
                _act.interactable = false;
            }
            else
            {
                int busy = View.gathers.Count;
                _actLabel.text = busy >= View.gatherSlots ? "COLUMNS OUT " + busy + "/" + View.gatherSlots : "GATHER " + pick.Sum(t => t.count);
                _act.interactable = pick.Count > 0 && busy < View.gatherSlots;
                _action = () => Panel.Act(new WorldRequest { action = "gather", targetId = n.id, troops = pick }, "The column marches to the site.", Refresh);
            }
        }

        /// <summary>Your gather columns, with their phase and the next timer, in the left panel.</summary>
        private void Marches()
        {
            if (_marches == null || View == null) return;
            WarRows();
        }

        private void LateUpdate()
        {
            // a city refresh (after an action) re-shows the city HUD; the map keeps it hidden while open
            if (IsOpen && _hud != null && _hud.CityRoot != null && _hud.CityRoot.activeSelf) _hud.CityRoot.SetActive(false);
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (!_frozen)
            {
                PlaceColumns();
                if (Time.unscaledTime >= _nextPoll && View != null)
                {
                    _nextPoll = Time.unscaledTime + 1f;
                    Marches();
                    if (CampSignature() != _campSig) { _signature = ""; Rebuild(); }
                    Columns();
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + (long)_clockOffset;
                    // a column reached its site, finished, or came home: ask the realm for the new state
                    if (View.gathers.Any(g => (g.phase == "outbound" && g.arrivesAt <= now) || (g.phase == "gathering" && g.gatherEndsAt <= now) || (g.phase == "returning" && g.returnsAt <= now)))
                    { _nextPoll = Time.unscaledTime + 4f; Refresh(); }
                    else if (WarDue(now)) { _nextPoll = Time.unscaledTime + 4f; Refresh(); }
                }
            }
            var pointer = Pointer.current;
            if (pointer == null) return;
            if (pointer.press.wasPressedThisFrame) _pressAt = pointer.position.ReadValue();
            if (!pointer.press.wasReleasedThisFrame) return;
            var at = pointer.position.ReadValue();
            if ((at - _pressAt).sqrMagnitude > 30f * 30f) return; // a drag pans the camera
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (Physics.Raycast(cam.ScreenPointToRay(at), out var hit, 2000f))
            {
                var m = hit.collider.GetComponentInParent<MapCastle>();
                if (m != null) Select(m.Id);
            }
        }

        // ---------------- ui ----------------

        private void BuildUi()
        {
            _ui = UiSkin.Rect(_hud.SafeRoot, "State map", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var top = UiSkin.Rect(_ui, "Head", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(-80f, 96f));
            UiSkin.Image(top, UiSkin.Panel, new Color(1f, 1f, 1f, 0.92f));
            var ht = UiSkin.Rect(top, "Text", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-460f, -10f));
            _head = UiSkin.Text(ht, "", 30f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft, true);
            _head.richText = true; _head.textWrappingMode = TextWrappingModes.NoWrap;
            UiSkin.Button(top, "BACK", new Vector2(1f, 0.5f), new Vector2(-130f, 0f), new Vector2(220f, 80f), Close, false, 30f);
            var card = UiSkin.Rect(_ui, "Castle card", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1700f, 170f));
            UiSkin.Image(card, UiSkin.Panel, new Color(1f, 1f, 1f, 0.95f));
            var it = UiSkin.Rect(card, "Info", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            it.offsetMin = new Vector2(36f, 16f); it.offsetMax = new Vector2(-460f, -16f);
            _info = UiSkin.Text(it, "", 32f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft);
            _info.richText = true;
            _info.enableAutoSizing = true; _info.fontSizeMin = 20f; _info.fontSizeMax = 32f;
            _infoRect = it;
            _act = UiSkin.Button(card, "ALLIANCE", new Vector2(1f, 0.5f), new Vector2(-220f, 0f), new Vector2(380f, 110f), () => _action?.Invoke(), true, 34f);
            _actLabel = _act.GetComponentInChildren<TextMeshProUGUI>();
            var legend = UiSkin.Rect(_ui, "Legend", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 220f), new Vector2(470f, 224f));
            UiSkin.Image(legend, UiSkin.Panel, new Color(1f, 1f, 1f, 0.85f));
            var lt = UiSkin.Rect(legend, "Text", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-40f, -20f));
            var l = UiSkin.Text(lt, "<color=#8DB8FF>Blue flag</color>  you & allies\n<color=#7CC46A>Green flag</color>  other alliances\n<color=#E8D36A>Yellow flag</color>  unaligned\n<color=#FF6B57>Red flag</color>  enemy state\n<color=#8DB8FF>Blue</color>/<color=#FF8A6A>red</color> ground  alliance territory", 26f, UiSkin.Parchment, TextAlignmentOptions.TopLeft);
            l.richText = true;
            var mp = UiSkin.Rect(_ui, "Gather columns", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -140f), new Vector2(700f, 120f));
            _marchPanel = mp;
            UiSkin.Image(mp, UiSkin.Panel, new Color(1f, 1f, 1f, 0.85f));
            var mt = UiSkin.Rect(mp, "Text", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(-40f, 90f));
            _marches = UiSkin.Text(mt, "", 26f, UiSkin.Parchment, TextAlignmentOptions.TopLeft);
            _marches.richText = true;
            BuildWarUi(card, mp);
            // t75u: the whole state (four continents) as a small map, your keep marked
            var mm = UiSkin.Rect(_ui, "State minimap", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -136f), new Vector2(360f, 520f));
            UiSkin.Image(mm, UiSkin.Panel, new Color(1f, 1f, 1f, 0.9f));
            var pic = UiSkin.Rect(mm, "Map", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(320f, 320f));
            _mini = pic.gameObject.AddComponent<RawImage>();
            _mini.raycastTarget = false;
            _miniView = UiSkin.Rect(pic, "Drawn", Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
            var frame = _miniView.gameObject.AddComponent<Outline>();
            var fi = _miniView.gameObject.AddComponent<Image>(); fi.color = new Color(1f, 1f, 1f, 0.18f); fi.raycastTarget = false;
            frame.effectColor = new Color(1f, 0.95f, 0.75f, 0.9f); frame.effectDistance = new Vector2(2f, 2f);
            _miniDot = UiSkin.Rect(pic, "You", Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f));
            var dot = _miniDot.gameObject.AddComponent<Image>(); dot.color = new Color(1f, 0.25f, 0.2f); dot.raycastTarget = false;
            var mtxt = UiSkin.Rect(mm, "Continents", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(-30f, 160f));
            _miniText = UiSkin.Text(mtxt, "", 24f, UiSkin.Parchment, TextAlignmentOptions.TopLeft);
            _miniText.richText = true;
            // M10c: find a tile by its coordinates (X:Y), jump there (3x3 chunks stream in) or back home
            var find = UiSkin.Rect(_ui, "Tile search", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -270f), new Vector2(620f, 100f));
            _findPanel = find;
            UiSkin.Image(find, UiSkin.Panel, new Color(1f, 1f, 1f, 0.9f));
            var boxRt = UiSkin.Rect(find, "Coords", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            boxRt.offsetMin = new Vector2(16f, 14f); boxRt.offsetMax = new Vector2(-300f, -14f);
            UiSkin.Image(boxRt, UiSkin.PanelSoft);
            var area = UiSkin.Rect(boxRt, "Text Area", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-30f, -10f));
            area.gameObject.AddComponent<RectMask2D>();
            var hint = UiSkin.Text(area, "X:Y  e.g. 600:600", 28f, UiSkin.Muted, TextAlignmentOptions.MidlineLeft);
            var typed = UiSkin.Text(area, "", 32f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft);
            typed.textWrappingMode = TextWrappingModes.NoWrap;
            _coords = boxRt.gameObject.AddComponent<TMP_InputField>();
            _coords.textViewport = area; _coords.textComponent = typed; _coords.placeholder = hint; _coords.fontAsset = UiSkin.BodyFont; _coords.pointSize = 32f;
            _coords.characterLimit = 11;
            _coords.contentType = TMP_InputField.ContentType.Standard;
            _coords.onSubmit.AddListener(_ => SearchCoords());
            UiSkin.Button(find, "GO", new Vector2(1f, 0.5f), new Vector2(-218f, 0f), new Vector2(150f, 76f), SearchCoords, true, 30f).name = "TileGo";
            UiSkin.Button(find, "HOME", new Vector2(1f, 0.5f), new Vector2(-76f, 0f), new Vector2(130f, 76f), JumpHome, false, 26f).name = "TileHome";
            _ui.gameObject.SetActive(false);
        }

        /// <summary>For the shots: type coordinates into the search box and press GO.</summary>
        public void TypeCoords(string text) { if (_coords != null) _coords.text = text; SearchCoords(); }
    }

    /// <summary>Marks a castle on the state map so a tap can find it.</summary>
    public sealed class MapCastle : MonoBehaviour { public string Id; public string PoolKey; }
}
