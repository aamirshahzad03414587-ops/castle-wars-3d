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
    /// The alliance screens: Alliance (found / join / members), Chat, Help, Reinforce and the weekly War, plus a button
    /// into the 3D state map. Every button posts one WorldRequest to /api/world; the server (or, offline, the realm with
    /// its seeded bot lords) decides with the shared WorldDesk and the panel only redraws the view it gets back.
    /// </summary>
    public sealed class AlliancePanel : MonoBehaviour
    {
        public static readonly string[] Tabs = { "ALLIANCE", "CHAT", "HELP", "REINFORCE", "WAR", "STATE MAP" };

        public CityApi Api;
        public Action<string> Status;
        public Action Changed;
        public Action<WorldView> OpenMap;
        /// <summary>Raised whenever a fresh view arrives (the state map redraws from it).</summary>
        public Action<WorldView> Updated;
        public WorldView View;
        public string Tab = "ALLIANCE";
        public string LastBattle = "";
        public bool IsOpen => _root != null && _root.activeSelf;

        private GameObject _root;
        private RectTransform _content;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _purse;
        private readonly Dictionary<string, Button> _tabs = new Dictionary<string, Button>();
        private TMP_InputField _name, _tag, _chat;
        private int _keySeq;
        private Coroutine _arrival;

        public static AlliancePanel Create(RectTransform safeRoot, CityApi api)
        {
            var host = new GameObject("Alliance panel");
            host.transform.SetParent(safeRoot, false);
            var panel = host.AddComponent<AlliancePanel>();
            panel.Api = api;
            panel.Build(safeRoot);
            return panel;
        }

        private void Build(RectTransform safeRoot)
        {
            var dim = UiSkin.Rect(safeRoot, "Alliance", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _root = dim.gameObject;
            UiSkin.Image(dim, null, new Color(0f, 0f, 0f, 0.55f));
            var frame = UiSkin.Rect(dim, "Frame", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(2160f, 960f));
            UiSkin.Image(frame, UiSkin.Panel);
            var head = UiSkin.Rect(frame, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(40f, -22f), new Vector2(-900f, 70f));
            _title = UiSkin.Text(head, "ALLIANCE", 48f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            _title.textWrappingMode = TextWrappingModes.NoWrap;
            var purse = UiSkin.Rect(frame, "State", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-130f, -30f), new Vector2(1100f, 60f));
            _purse = UiSkin.Text(purse, "", 30f, UiSkin.Parchment, TextAlignmentOptions.TopRight);
            _purse.richText = true;
            UiSkin.Button(frame, "X", new Vector2(1f, 1f), new Vector2(-56f, -56f), new Vector2(76f, 76f), Close, false, 34f);
            for (int i = 0; i < Tabs.Length; i++)
            {
                string tab = Tabs[i];
                _tabs[tab] = UiSkin.Button(frame, tab, new Vector2(0f, 1f), new Vector2(200f, -150f - i * 120f), new Vector2(330f, 104f), () =>
                {
                    if (tab == "STATE MAP") { if (View != null) { Close(); OpenMap?.Invoke(View); } return; }
                    Tab = tab; Redraw();
                }, tab == "STATE MAP", 30f);
            }
            var viewport = UiSkin.Rect(frame, "Viewport", Vector2.zero, Vector2.one, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            viewport.offsetMin = new Vector2(400f, 34f);
            viewport.offsetMax = new Vector2(-40f, -110f);
            UiSkin.Image(viewport, UiSkin.PanelSoft, new Color(1f, 1f, 1f, 0.55f));
            viewport.gameObject.AddComponent<RectMask2D>();
            _content = UiSkin.Rect(viewport, "Content", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            var layout = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(22, 22, 20, 20);
            layout.spacing = 14f;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            _root.SetActive(false);
        }

        // ---------------- open / refresh / act ----------------

        public void Open(string tab = null)
        {
            if (!string.IsNullOrEmpty(tab)) Tab = tab;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            Refresh();
        }

        public void Close() => _root.SetActive(false);

        public void Refresh(Action done = null)
        {
            Api.World(reply =>
            {
                // a raid column that arrived since the last read fought on the server; tell the lord how it went
                if (!string.IsNullOrEmpty(reply.battleTitle)) { LastBattle = reply.battleTitle + ". " + reply.battleSummary; Status?.Invoke(reply.battleTitle + "."); Changed?.Invoke(); }
                Show(reply); done?.Invoke();
            }, error => { Status?.Invoke(error); done?.Invoke(); });
        }

        public void Act(WorldRequest request, string done, Action after = null)
        {
            string key = "world-" + request.action + "-" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture) + "-" + (++_keySeq);
            Api.WorldAct(request, key, reply =>
            {
                if (!string.IsNullOrEmpty(reply.error)) Status?.Invoke(string.IsNullOrEmpty(reply.message) ? reply.error : reply.message);
                else
                {
                    if (!string.IsNullOrEmpty(reply.battleTitle)) LastBattle = reply.battleTitle + ". " + reply.battleSummary;
                    // M14: a column on the road gets the drum; a raid that lands at once gets the clash
                    if (!string.IsNullOrEmpty(reply.battleTitle)) GameAudio.Play(Sfx.Battle);
                    else if (request.action == "attack" || request.action == "gather" || request.action == "scout" || request.action == "start_rally" || request.action == "join_rally" || request.action == "reinforce") GameAudio.Play(Sfx.March);
                    Status?.Invoke(!string.IsNullOrEmpty(reply.battleTitle) ? reply.battleTitle + "." : (string.IsNullOrEmpty(reply.message) ? done : reply.message));
                    Changed?.Invoke();
                }
                if (reply.world != null) Show(reply); else Refresh();
                after?.Invoke();
            }, error => { Status?.Invoke(error); Refresh(); after?.Invoke(); });
        }

        private void Show(WorldReply reply)
        {
            if (reply.world != null) View = reply.world;
            if (IsOpen) Redraw();
            if (View != null) { Updated?.Invoke(View); WatchArrivals(); }
        }

        /// <summary>Re-reads the world one second after the next raid column is due, so the fight shows up without a tap.</summary>
        private void WatchArrivals()
        {
            if (_arrival != null) { StopCoroutine(_arrival); _arrival = null; }
            if (View.war == null || View.war.marching.Count == 0) return;
            long now = Parse(View.serverNow).ToUnixTimeSeconds();
            long next = View.war.marching.Min(r => r.arrivesAt);
            _arrival = StartCoroutine(RefreshAfter(Mathf.Max(1f, next - now + 1f)));
        }

        private System.Collections.IEnumerator RefreshAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            _arrival = null;
            Refresh();
        }

        public void Redraw()
        {
            foreach (var pair in _tabs)
            {
                if (pair.Key == "STATE MAP") continue;
                pair.Value.GetComponent<Image>().sprite = pair.Key == Tab ? UiSkin.ButtonGold : UiSkin.ButtonSteel;
                pair.Value.GetComponentInChildren<TextMeshProUGUI>().color = pair.Key == Tab ? new Color(0.22f, 0.13f, 0.04f) : UiSkin.Parchment;
            }
            for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);
            _name = _tag = _chat = null;
            if (View == null) { Note("Reading the state ledger...", 30f, UiSkin.Muted); return; }
            _purse.text = "<color=#EEC261>" + View.stateName + "</color>   " + View.castleCount.ToString("N0", CultureInfo.InvariantCulture) + " / " + View.cap.ToString("N0", CultureInfo.InvariantCulture) + " castles"
                + (Api != null && Api.IsOffline ? "   <color=#A9A9A9>bot lords on this phone</color>" : "");
            switch (Tab)
            {
                case "CHAT": ChatTab(); break;
                case "HELP": HelpTab(); break;
                case "REINFORCE": ReinforceTab(); break;
                case "WAR": WarTab(); break;
                default: AllianceTab(); break;
            }
        }

        // ---------------- tabs ----------------

        private void AllianceTab()
        {
            if (!View.inAlliance)
            {
                _title.text = "ALLIANCES";
                Note("You stand alone. Join an alliance to chat, trade help on timers and station soldiers in each other's keeps.", 28f, UiSkin.Parchment);
                Note("FOUND YOUR OWN — " + View.allianceGold.ToString("N0", CultureInfo.InvariantCulture) + " gold", 30f, UiSkin.Gold, true);
                var row = Bar(104f);
                _name = Input(row, "The Iron Oath", 0f, 760f, 32);
                _tag = Input(row, "OATH", 780f, 220f, 5);
                var found = UiSkin.Button(row, "FOUND", new Vector2(0f, 0.5f), new Vector2(1020f + 160f, 0f), new Vector2(320f, 94f), null, true, 32f);
                found.onClick.AddListener(() => Act(new WorldRequest { action = "create_alliance", name = _name != null ? _name.text : "", tag = _tag != null ? _tag.text : "" }, "Your banner is raised."));
                Note("OPEN ALLIANCES IN " + View.stateName.ToUpperInvariant(), 30f, UiSkin.Gold, true);
                foreach (var a in View.alliances.Take(24))
                {
                    var card = Card(110f, a.open ? Color.white : new Color(0.8f, 0.8f, 0.8f, 0.8f));
                    Label(card, "[" + a.tag + "] " + a.name, a.members + " / " + WorldDesk.AllianceMembers + " lords · power " + a.power.ToString("N0", CultureInfo.InvariantCulture) + " · led by " + a.leader + (a.bot ? " <color=#A9A9A9>(bot)</color>" : "") + (string.IsNullOrEmpty(a.motto) ? "" : "\n<i>" + a.motto + "</i>"));
                    string id = a.id;
                    var join = UiSkin.Button(card, a.open ? "JOIN" : "FULL", new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(300f, 86f), () => Act(new WorldRequest { action = "join_alliance", allianceId = id }, "You swore the oath."), a.open, 30f);
                    join.interactable = a.open;
                }
                return;
            }
            var al = View.alliance;
            _title.text = "[" + al.tag + "] " + al.name.ToUpperInvariant();
            var top = Card(130f, new Color(1f, 0.95f, 0.82f, 1f));
            Label(top, al.members + " / " + WorldDesk.AllianceMembers + " lords · power " + al.power.ToString("N0", CultureInfo.InvariantCulture), "Led by " + al.leader + (string.IsNullOrEmpty(al.motto) ? "" : " · <i>" + al.motto + "</i>"));
            UiSkin.Button(top, "LEAVE", new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(300f, 86f), () => Act(new WorldRequest { action = "leave_alliance" }, "You left the alliance."), false, 30f);
            Note("MEMBERS", 30f, UiSkin.Gold, true);
            foreach (var m in View.members.Take(50))
            {
                var card = Card(96f, m.you ? new Color(0.85f, 0.95f, 1f, 1f) : Color.white);
                Label(card, (m.leader ? "<color=#FFC94D>LEADER</color>  " : "") + m.name + (m.you ? "  <size=75%><color=#8DB8FF>YOU</color></size>" : "") + (m.bot ? "  <size=70%><color=#A9A9A9>bot</color></size>" : ""),
                    "Keep " + m.keepLevel + " · power " + m.power.ToString("N0", CultureInfo.InvariantCulture) + (m.sentByYou > 0 ? " · <color=#8CDB73>" + m.sentByYou + " of your soldiers stationed</color>" : ""));
            }
        }

        private void ChatTab()
        {
            _title.text = "ALLIANCE CHAT";
            if (!View.inAlliance) { Note("Join an alliance first.", 30f, UiSkin.Muted); return; }
            var row = Bar(104f);
            _chat = Input(row, "", 0f, 1240f, 200);
            var send = UiSkin.Button(row, "SEND", new Vector2(0f, 0.5f), new Vector2(1260f + 150f, 0f), new Vector2(300f, 94f), null, true, 32f);
            send.onClick.AddListener(() => { var text = _chat != null ? _chat.text : ""; if (!string.IsNullOrWhiteSpace(text)) Act(new WorldRequest { action = "chat", text = text }, "Sent."); });
            if (View.chat.Count == 0) Note("No words yet.", 28f, UiSkin.Muted);
            for (int i = View.chat.Count - 1; i >= 0; i--)
            {
                var c = View.chat[i];
                string when = DateTimeOffset.FromUnixTimeSeconds(c.at).ToLocalTime().ToString("ddd HH:mm", CultureInfo.InvariantCulture);
                if (c.system) Note("<color=#A9A9A9>" + when + "  " + c.text + "</color>", 26f, UiSkin.Muted);
                else Note("<color=#A9A9A9>" + when + "</color>  <color=#EEC261>" + c.fromName + "</color>: " + c.text, 28f, UiSkin.Parchment);
            }
        }

        private void HelpTab()
        {
            _title.text = "ALLIANCE HELP";
            if (!View.inAlliance) { Note("Join an alliance first. Allies can take " + (WorldDesk.HelpSeconds / 60) + " minutes off your timers, up to " + WorldDesk.HelpMax + " times each.", 30f, UiSkin.Muted); return; }
            var bar = Bar(110f);
            Button(bar, "ASK: BUILDING", () => Act(new WorldRequest { action = "request_help", kind = "build" }, "Your allies can now help."), true, true);
            Button(bar, "ASK: RESEARCH", () => Act(new WorldRequest { action = "request_help", kind = "research" }, "Your allies can now help."), true, true);
            Button(bar, "HELP ALL", () => Act(new WorldRequest { action = "help_all" }, "You helped every ally you could."), View.help.Any(h => h.canHelp), false);
            Note("Each help takes " + (WorldDesk.HelpSeconds / 60) + " minutes off a real build or research timer. Help you receive is paid out the next time you open the city.", 26f, UiSkin.Muted);
            if (View.help.Count == 0) Note("Nobody is asking right now.", 28f, UiSkin.Muted);
            foreach (var h in View.help)
            {
                var card = Card(100f, h.mine ? new Color(0.85f, 0.95f, 1f, 1f) : Color.white);
                Label(card, (h.mine ? "Your " : h.fromName + "'s ") + h.label, (h.kind == "research" ? "Research" : "Construction") + " · helped " + h.helps + " / " + h.max);
                string id = h.id;
                if (!h.mine) { var b = UiSkin.Button(card, "HELP", new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(300f, 80f), () => Act(new WorldRequest { action = "help", requestId = id }, "You helped."), true, 30f); b.interactable = h.canHelp; }
            }
        }

        private void ReinforceTab()
        {
            _title.text = "REINFORCEMENTS";
            int home = View.home.Sum(t => t.count);
            Note("Soldiers at home: " + home + (home > 0 ? "  (" + string.Join(", ", View.home.Select(t => t.count + " " + UnitName(t.unitId) + " T" + t.tier)) + ")" : "") + ". Stationed soldiers defend the ally's keep until they or you send them home.", 28f, UiSkin.Parchment);
            if (View.sent.Count > 0)
            {
                Note("YOUR SOLDIERS ABROAD", 30f, UiSkin.Gold, true);
                foreach (var group in View.sent.GroupBy(r => r.toId))
                {
                    var card = Card(96f, Color.white);
                    Label(card, group.Sum(r => r.count) + " soldiers in " + group.First().toName + "'s keep", string.Join(", ", group.Select(r => r.count + " " + UnitName(r.unitId) + " T" + r.tier)));
                    string to = group.Key;
                    UiSkin.Button(card, "RECALL", new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(300f, 80f), () => Act(new WorldRequest { action = "recall_reinforcement", targetId = to }, "They march home."), false, 30f);
                }
            }
            if (!View.inAlliance) { Note("Join an alliance to station soldiers with allies.", 28f, UiSkin.Muted); return; }
            Note("SEND TO AN ALLY", 30f, UiSkin.Gold, true);
            foreach (var m in View.members.Where(m => !m.you).Take(40))
            {
                var card = Card(96f, Color.white);
                Label(card, m.name + (m.bot ? "  <size=70%><color=#A9A9A9>bot</color></size>" : ""), "Keep " + m.keepLevel + " · room for " + m.room + (m.sentByYou > 0 ? " · " + m.sentByYou + " of yours there" : ""));
                var pick = Pick(View.home, Math.Min(m.room, 20));
                string id = m.id;
                var b = UiSkin.Button(card, pick.Count > 0 ? "SEND " + pick.Sum(t => t.count) : "SEND", new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(300f, 80f), () => Act(new WorldRequest { action = "reinforce", targetId = id, troops = pick }, "The column sets out."), true, 30f);
                b.interactable = pick.Count > 0;
            }
        }

        private void WarTab()
        {
            var w = View.war;
            _title.text = "WEEKEND WAR";
            var starts = Parse(w.startsAt); var ends = Parse(w.endsAt); var now = Parse(View.serverNow);
            var top = Card(150f, w.open ? new Color(1f, 0.82f, 0.78f, 1f) : new Color(1f, 0.95f, 0.82f, 1f));
            Label(top, w.open ? "<color=#FF6B57>THE WAR IS ON</color> — ends in " + Span(ends - now) : "The war opens in " + Span(starts - now),
                View.stateName + " against " + w.enemyStateName + ". Every Friday 18:00 UTC for 48 hours (" + starts.ToLocalTime().ToString("ddd HH:mm", CultureInfo.InvariantCulture) + " to " + ends.ToLocalTime().ToString("ddd HH:mm", CultureInfo.InvariantCulture) + " your time)."
                + (string.IsNullOrEmpty(w.lastResult) ? "" : "\n" + w.lastResult));
            var score = UiSkin.Rect(top, "Score", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-30f, 0f), new Vector2(420f, 120f));
            var st = UiSkin.Text(score, "<color=#8DB8FF>" + w.ourScore + "</color>  :  <color=#FF6B57>" + w.theirScore + "</color>", 64f, UiSkin.Parchment, TextAlignmentOptions.MidlineRight, true);
            st.richText = true;
            if (w.marching.Count > 0)
            {
                Note("COLUMNS ON THE MARCH — raids take " + (w.marchSeconds / 60) + " minutes to reach the enemy keep", 28f, UiSkin.Gold, true);
                foreach (var m in w.marching)
                {
                    var card = Card(104f, new Color(0.9f, 0.95f, 1f, 1f));
                    Label(card, m.count + " soldiers → " + m.targetName, "Arrives in " + Span(DateTimeOffset.FromUnixTimeSeconds(m.arrivesAt) - now) + " · " + string.Join(", ", m.troops.Select(t => t.count + " " + UnitName(t.unitId) + " T" + t.tier)));
                }
            }
            if (!string.IsNullOrEmpty(LastBattle)) Note("LAST RAID — " + LastBattle, 26f, UiSkin.Gold);
            int home = View.home.Sum(t => t.count);
            Note("RAID TARGETS IN " + (w.enemyStateName ?? "").ToUpperInvariant() + " — your " + home + " soldiers at home march (" + (w.marchSeconds / 60) + " min); points = enemy soldiers felled × 3, +50 and more for a win. Raided bot keeps regrow about 1% of their garrison every 15 minutes.", 28f, UiSkin.Gold, true);
            foreach (var t in w.targets.Take(16))
            {
                var card = Card(96f, t.shielded ? new Color(0.8f, 0.8f, 0.85f, 0.85f) : Color.white);
                Label(card, t.lord + " — " + t.name + (t.bot ? "  <size=70%><color=#A9A9A9>bot</color></size>" : ""), "Keep " + t.keepLevel + " · power " + t.power.ToString("N0", CultureInfo.InvariantCulture) + " · " + t.defenders + " defenders" + (t.shielded ? " · <color=#8DB8FF>shielded</color>" : ""));
                string id = t.id;
                var troops = WorldDesk.Copy(View.home);
                var b = UiSkin.Button(card, "ATTACK", new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(300f, 80f), () => Act(new WorldRequest { action = "attack", targetId = id, troops = troops }, "The column marches."), true, 30f);
                b.interactable = w.open && !t.shielded && home > 0;
            }
            Note("WAR LOG", 30f, UiSkin.Gold, true);
            if (w.log.Count == 0) Note("Quiet on the border.", 26f, UiSkin.Muted);
            foreach (var l in w.log.Take(14))
                Note("<color=#A9A9A9>" + DateTimeOffset.FromUnixTimeSeconds(l.at).ToLocalTime().ToString("ddd HH:mm", CultureInfo.InvariantCulture) + "</color>  " + (l.ours ? "<color=#8DB8FF>" : "<color=#FF8A7A>") + l.text + "</color>" + (l.points > 0 ? "  +" + l.points : ""), 26f, UiSkin.Parchment);
        }

        // ---------------- helpers ----------------

        /// <summary>Picks up to <paramref name="max"/> soldiers from the largest stacks at home.</summary>
        public static List<UnitCount> Pick(List<UnitCount> home, int max)
        {
            var list = new List<UnitCount>();
            foreach (var t in home.Where(t => t.count > 0).OrderByDescending(t => t.count))
            {
                if (max <= 0) break;
                int n = Math.Min(max, t.count);
                list.Add(new UnitCount { unitId = t.unitId, tier = t.tier, count = n });
                max -= n;
            }
            return list;
        }

        private static DateTimeOffset Parse(string iso) => DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? d : DateTimeOffset.UtcNow;

        private static string Span(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return t.TotalDays >= 1 ? (int)t.TotalDays + "d " + t.Hours + "h" : t.TotalHours >= 1 ? (int)t.TotalHours + "h " + t.Minutes + "m" : t.Minutes + "m";
        }

        public static string UnitName(string id) => UnitCatalog.TryGet(id ?? "", out var u) ? u.Name : id;

        private RectTransform Card(float height, Color tint)
        {
            var rt = UiSkin.Rect(_content, "Row", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, height));
            UiSkin.Image(rt, UiSkin.Panel, tint);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height; le.minHeight = height;
            return rt;
        }

        private RectTransform Bar(float height)
        {
            var rt = UiSkin.Rect(_content, "Bar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, height));
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height; le.minHeight = height;
            return rt;
        }

        private void Button(RectTransform bar, string label, Action click, bool enabled, bool gold, float width = 420f)
        {
            float x = 0f;
            for (int i = 0; i < bar.childCount; i++) x += ((RectTransform)bar.GetChild(i)).sizeDelta.x + 20f;
            var b = UiSkin.Button(bar, label, new Vector2(0f, 0.5f), new Vector2(x + width / 2f, 0f), new Vector2(width, Mathf.Min(100f, bar.sizeDelta.y - 10f)), click, gold, 30f);
            b.interactable = enabled;
        }

        private TMP_InputField Input(RectTransform row, string value, float x, float width, int limit)
        {
            var box = UiSkin.Rect(row, "Input", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(width, 94f));
            UiSkin.Image(box, UiSkin.PanelSoft);
            var area = UiSkin.Rect(box, "Text Area", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-40f, -16f));
            area.gameObject.AddComponent<RectMask2D>();
            var text = UiSkin.Text(area, "", 30f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area; field.textComponent = text; field.fontAsset = UiSkin.BodyFont; field.pointSize = 30f;
            field.characterLimit = limit;
            field.text = value;
            return field;
        }

        private void Note(string text, float size, Color color, bool title = false)
        {
            var rt = UiSkin.Rect(_content, "Note", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 40f));
            var t = UiSkin.Text(rt, text, size, color, TextAlignmentOptions.TopLeft, title);
            t.richText = true;
            t.overflowMode = TextOverflowModes.Overflow;
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = Mathf.Max(size * 1.3f, t.GetPreferredValues(text, 1640f, 0f).y + 6f);
        }

        private static void Label(RectTransform row, string title, string body)
        {
            var t = UiSkin.Rect(row, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(28f, -12f), new Vector2(-420f, 48f));
            var head = UiSkin.Text(t, title, 32f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            head.richText = true; head.textWrappingMode = TextWrappingModes.NoWrap;
            var b = UiSkin.Rect(row, "Body", Vector2.zero, Vector2.one, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            b.offsetMin = new Vector2(28f, 8f); b.offsetMax = new Vector2(-400f, -58f);
            var text = UiSkin.Text(b, body, 25f, UiSkin.Parchment, TextAlignmentOptions.TopLeft);
            text.richText = true;
        }
    }
}
