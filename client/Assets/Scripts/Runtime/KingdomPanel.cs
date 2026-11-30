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
    /// The kingdom screens: Heroes (summon, forge, assign), Research, Hospital, Quests, Campaign, Reports and Garrison.
    /// Every button posts one DeskRequest to /api/progress; the server or the offline realm decides with the shared
    /// ProgressionDesk and the panel only redraws the view it gets back.
    /// </summary>
    public sealed class KingdomPanel : MonoBehaviour
    {
        public static readonly string[] Tabs = { "HEROES", "RESEARCH", "HOSPITAL", "QUESTS", "CAMPAIGN", "REPORTS", "GARRISON" };

        public CityApi Api;
        public Action<string> Status;
        public Action Changed;
        public ProgressView View;
        public string Tab = "HEROES";
        public bool IsOpen => _root != null && _root.activeSelf;

        private GameObject _root;
        private RectTransform _content;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _purse;
        private readonly Dictionary<string, Button> _tabs = new Dictionary<string, Button>();
        private TMP_InputField _forge;
        public string ResearchTreeShown = "Economy";
        public string OpenReportId = "";
        private List<HeroCard> _justSummoned = new List<HeroCard>();
        private int _keySeq;

        public static KingdomPanel Create(RectTransform safeRoot, CityApi api)
        {
            var host = new GameObject("Kingdom panel");
            host.transform.SetParent(safeRoot, false);
            var panel = host.AddComponent<KingdomPanel>();
            panel.Api = api;
            panel.Build(safeRoot);
            return panel;
        }

        private void Build(RectTransform safeRoot)
        {
            var dim = UiSkin.Rect(safeRoot, "Kingdom", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _root = dim.gameObject;
            UiSkin.Image(dim, null, new Color(0f, 0f, 0f, 0.55f));
            var frame = UiSkin.Rect(dim, "Frame", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(2160f, 960f));
            UiSkin.Image(frame, UiSkin.Panel);
            var head = UiSkin.Rect(frame, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(40f, -22f), new Vector2(-700f, 70f));
            _title = UiSkin.Text(head, "THE KINGDOM", 48f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            _title.textWrappingMode = TextWrappingModes.NoWrap;
            var purse = UiSkin.Rect(frame, "Purse", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-130f, -30f), new Vector2(900f, 60f));
            _purse = UiSkin.Text(purse, "", 30f, UiSkin.Parchment, TextAlignmentOptions.TopRight);
            _purse.richText = true;
            UiSkin.Button(frame, "X", new Vector2(1f, 1f), new Vector2(-56f, -56f), new Vector2(76f, 76f), Close, false, 34f);

            for (int i = 0; i < Tabs.Length; i++)
            {
                string tab = Tabs[i];
                _tabs[tab] = UiSkin.Button(frame, tab, new Vector2(0f, 1f), new Vector2(200f, -150f - i * 112f), new Vector2(330f, 98f), () => { Tab = tab; Redraw(); }, false, 30f);
            }

            var viewport = UiSkin.Rect(frame, "Viewport", Vector2.zero, Vector2.one, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            viewport.offsetMin = new Vector2(400f, 34f);
            viewport.offsetMax = new Vector2(-40f, -110f);
            UiSkin.Image(viewport, UiSkin.PanelSoft, new Color(1f, 1f, 1f, 0.55f));
            viewport.gameObject.AddComponent<RectMask2D>();
            _content = UiSkin.Rect(viewport, "Content", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 0f));
            var layout = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(22, 22, 20, 20);
            layout.spacing = 14f;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            var fit = _content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            _root.SetActive(false);
        }

        // ---------------- open / refresh ----------------

        public void Open(string tab = null)
        {
            if (!string.IsNullOrEmpty(tab)) Tab = tab;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            Refresh();
        }

        public void Close()
        {
            _root.SetActive(false);
        }

        public void Refresh()
        {
            Api.Progress(reply => { Show(reply); }, error => Status?.Invoke(error));
        }

        private void Act(DeskRequest request, string done)
        {
            string key = "desk-" + request.action + "-" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture) + "-" + (++_keySeq);
            Api.ProgressAct(request, key, reply =>
            {
                if (!string.IsNullOrEmpty(reply.error)) Status?.Invoke(string.IsNullOrEmpty(reply.message) ? reply.error : reply.message);
                else
                {
                    if (reply.newHeroes != null && reply.newHeroes.Count > 0) _justSummoned = reply.newHeroes;
                    var granted = reply.granted != null && reply.granted.Count > 0 ? " Received " + string.Join(", ", reply.granted.Select(g => g.amount.ToString("N0", CultureInfo.InvariantCulture) + " " + g.id)) + "." : "";
                    Status?.Invoke(done + granted + (reply.ticketsGranted > 0 ? " +" + reply.ticketsGranted + " ticket(s)." : ""));
                    Changed?.Invoke();
                }
                if (reply.progress != null) Show(reply);
                else Refresh();
            }, error => { Status?.Invoke(error); Refresh(); });
        }

        private void Show(DeskReply reply)
        {
            if (reply.progress != null) View = reply.progress;
            Redraw();
        }

        public void Redraw()
        {
            foreach (var pair in _tabs)
            {
                var img = pair.Value.GetComponent<Image>();
                img.sprite = pair.Key == Tab ? UiSkin.ButtonGold : UiSkin.ButtonSteel;
                pair.Value.GetComponentInChildren<TextMeshProUGUI>().color = pair.Key == Tab ? new Color(0.22f, 0.13f, 0.04f) : UiSkin.Parchment;
            }
            if (View != null && _tabs.TryGetValue("REPORTS", out var rb))
                rb.GetComponentInChildren<TextMeshProUGUI>().text = View.unread > 0 ? "REPORTS (" + View.unread + ")" : "REPORTS";
            for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);
            _forge = null;
            if (View == null) { Row("Reading the ledger...", "", null); return; }
            _purse.text = "<color=#C9B3FF>Tickets " + View.tickets + "</color>   <color=#EEC261>Charters " + View.forgeCharters + "</color>   Legendary in ≤ " + View.pityLeft;
            switch (Tab)
            {
                case "HEROES": Heroes(); break;
                case "RESEARCH": ResearchTab(); break;
                case "HOSPITAL": HospitalTab(); break;
                case "QUESTS": QuestsTab(); break;
                case "CAMPAIGN": CampaignTab(); break;
                case "REPORTS": ReportsTab(); break;
                default: GarrisonTab(); break;
            }
        }

        // ---------------- tabs ----------------

        private void Heroes()
        {
            _title.text = "HERO HALL";
            var bar = Bar(140f);
            Button(bar, "SUMMON ×1", 0, () => Act(new DeskRequest { action = "summon", pulls = 1 }, "The banners are raised."), View.tickets >= 1, true);
            Button(bar, "SUMMON ×10", 1, () => Act(new DeskRequest { action = "summon", pulls = 10 }, "Ten champions answer the call."), View.tickets >= 10, true);
            Button(bar, "BUY TICKET  " + View.ticketGoldPrice.ToString("N0", CultureInfo.InvariantCulture) + " GOLD", 2, () => Act(new DeskRequest { action = "buy_ticket" }, "A summon ticket was bought."), true, false, 520f);
            Note(View.odds + ". " + (View.pityLeft <= 1 ? "The next pull is a guaranteed legendary." : "A legendary is guaranteed within " + View.pityLeft + " pulls.") + " Every legendary grants a forge charter.", 26f, UiSkin.Muted);
            if (_justSummoned.Count > 0)
            {
                Note("JUST SUMMONED", 30f, UiSkin.Gold, true);
                foreach (var h in _justSummoned) HeroRow(h, true);
                _justSummoned = new List<HeroCard>();
            }
            if (View.forgeCharters > 0)
            {
                Note("LEGENDARY FORGE — describe your champion. The balancer keeps the stats inside the legendary budget, so words cannot buy more power than a pull.", 27f, UiSkin.Gold);
                var row = Bar(110f);
                var box = UiSkin.Rect(row, "Forge text", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
                box.offsetMax = new Vector2(-380f, 0f);
                UiSkin.Image(box, UiSkin.PanelSoft);
                var area = UiSkin.Rect(box, "Text Area", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-40f, -16f));
                area.gameObject.AddComponent<RectMask2D>();
                var text = UiSkin.Text(area, "", 30f, UiSkin.Parchment, TextAlignmentOptions.MidlineLeft);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                _forge = box.gameObject.AddComponent<TMP_InputField>();
                _forge.textViewport = area; _forge.textComponent = text; _forge.fontAsset = UiSkin.BodyFont; _forge.pointSize = 30f;
                _forge.text = "A grey-bearded castellan who holds the walls through any siege";
                var fb = UiSkin.Button(row, "FORGE", new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(340f, 96f), null, true, 36f);
                fb.onClick.AddListener(() => Act(new DeskRequest { action = "forge", description = _forge != null ? _forge.text : "" }, "The forge has shaped a legend."));
            }
            Note(View.heroes.Count == 0 ? "No heroes yet. Spend a ticket to summon your first commander." : "YOUR HEROES (" + View.heroes.Count + ") — the commander leads every march.", 30f, UiSkin.Gold, true);
            foreach (var h in View.heroes.Take(30)) HeroRow(h, false);
        }

        private void HeroRow(HeroCard h, bool fresh)
        {
            bool active = h.id == View.activeHeroId;
            var row = Card(150f, RarityTint(h.rarity));
            var portrait = UiSkin.Rect(row, "Portrait", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(128f, 128f));
            UiSkin.Image(portrait, UiSkin.Circle);
            var face = UiSkin.Rect(portrait, "Face", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-14f, -14f));
            var img = UiSkin.Image(face, Portrait(h.role));
            img.preserveAspect = true;
            var t = UiSkin.Rect(row, "Name", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(160f, -12f), new Vector2(-560f, 50f));
            var name = UiSkin.Text(t, "<color=" + RarityHex(h.rarity) + ">" + h.rarity.ToUpperInvariant() + "</color>  " + h.name + (h.forged ? "  <size=70%><color=#EEC261>FORGED</color></size>" : ""), 34f, UiSkin.Parchment, TextAlignmentOptions.TopLeft, true);
            name.richText = true; name.textWrappingMode = TextWrappingModes.NoWrap;
            var b = UiSkin.Rect(row, "Body", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(160f, -62f), new Vector2(-560f, -70f));
            b.offsetMin = new Vector2(160f, 10f); b.offsetMax = new Vector2(-400f, -60f);
            var body = UiSkin.Text(b, h.title + " · " + h.role + " · power <b>" + h.power + "</b>  ATK " + h.attack + "  DEF " + h.defense + "  HP " + h.health + "  ARMY +" + h.armyBoost + "\n" + h.abilityName + ": " + h.abilityDescription, 24f, UiSkin.Muted, TextAlignmentOptions.TopLeft);
            body.richText = true;
            if (active)
            {
                var tag = UiSkin.Rect(row, "Active", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(340f, 70f));
                UiSkin.Image(tag, UiSkin.PanelSoft);
                UiSkin.Text(tag, "COMMANDER", 30f, UiSkin.Good, TextAlignmentOptions.Center, true);
            }
            else
            {
                string id = h.id;
                UiSkin.Button(row, "MAKE COMMANDER", new Vector2(1f, 0.5f), new Vector2(-194f, 0f), new Vector2(340f, 88f), () => Act(new DeskRequest { action = "assign", heroId = id }, h.name + " now leads your marches."), !fresh, 26f);
            }
        }

        private void ResearchTab()
        {
            _title.text = "ACADEMY RESEARCH";
            var bar = Bar(110f);
            string[] trees = { "Economy", "Military", "Defense" };
            for (int i = 0; i < 3; i++)
            {
                string tree = trees[i];
                Button(bar, tree.ToUpperInvariant(), i, () => { ResearchTreeShown = tree; Redraw(); }, true, tree == ResearchTreeShown, 330f);
            }
            if (View.academyLevel < 1) Note("Build the Academy in your city to start research.", 30f, UiSkin.Bad);
            else Note("Academy level " + View.academyLevel + ". A research level needs the Academy at that level. One study at a time.", 26f, UiSkin.Muted);
            if (View.researching) Note("Studying " + View.researchName + " → level " + View.researchToLevel + ", done in " + Left(View.researchFinishesAt) + ".", 30f, UiSkin.Good, true);
            foreach (var n in View.research.Where(r => r.tree == ResearchTreeShown))
            {
                var row = Card(128f, new Color(1f, 1f, 1f, 0.9f));
                Label(row, n.name + "  <size=75%><color=#EEC261>Lv " + n.level + "/" + n.maxLevel + "</color></size>", "+" + Pct(n.percent) + "% " + Effect(n.effect) + " now, +" + Pct(n.perLevel) + "% per level" + (string.IsNullOrEmpty(n.requires) ? "" : " · needs " + n.requires) + "\n" + (n.level < n.maxLevel ? "Next: " + Cost(n.nextCost) + " · " + Span(n.nextSeconds) : ""), 0f);
                string id = n.id;
                var bt = UiSkin.Button(row, n.available ? "STUDY" : (n.blockMessage ?? "LOCKED"), new Vector2(1f, 0.5f), new Vector2(-194f, 0f), new Vector2(340f, 88f), () => Act(new DeskRequest { action = "research", nodeId = id }, "The scholars begin " + n.name + "."), n.available, n.available ? 34f : 20f);
                bt.interactable = n.available;
            }
        }

        private void HospitalTab()
        {
            _title.text = "HOSPITAL";
            if (View.hospitalLevel < 1)
            {
                Note("Build the Hospital to save the wounded. Without it every fallen soldier is lost.", 30f, UiSkin.Bad);
            }
            Note("Beds " + View.woundedCount + " / " + View.hospitalCapacity + (View.hospitalLevel > 0 ? "  (Hospital level " + View.hospitalLevel + ")" : "") + ". Six in ten fallen soldiers are carried home wounded while there are beds.", 28f, UiSkin.Parchment);
            if (View.healing) Note("Healing " + View.healingCount + " soldiers, back in " + Left(View.healFinishesAt) + ".", 30f, UiSkin.Good, true);
            foreach (var w in View.wounded.Where(w => w.count > 0))
            {
                var row = Card(96f, new Color(1f, 1f, 1f, 0.9f));
                Label(row, w.count + " × " + UnitName(w.unitId) + "  <size=75%>T" + w.tier + "</size>", "Wounded, waiting for the surgeons.", 0f);
            }
            if (View.woundedCount > 0 && !View.healing)
            {
                var bar = Bar(120f);
                Button(bar, "HEAL ALL  " + Cost(View.healCost) + "  " + Span(View.healSeconds), 0, () => Act(new DeskRequest { action = "heal" }, "The surgeons are at work."), View.hospitalLevel > 0, true, 1100f);
            }
            if (View.woundedCount == 0 && !View.healing) Note("No wounded. Every soldier is fit for the field.", 28f, UiSkin.Muted);
        }

        private void QuestsTab()
        {
            _title.text = "QUESTS";
            Note("DAILY — resets at 04:00 Dubai (00:00 UTC)", 30f, UiSkin.Gold, true);
            foreach (var q in View.daily) QuestRow(q);
            Note("WEEKLY — resets Monday 04:00 Dubai", 30f, UiSkin.Gold, true);
            foreach (var q in View.weekly) QuestRow(q);
        }

        private void QuestRow(QuestView q)
        {
            var row = Card(104f, q.claimed ? new Color(0.75f, 0.75f, 0.75f, 0.7f) : new Color(1f, 1f, 1f, 0.9f));
            Label(row, q.title + "  <size=75%><color=" + (q.done ? "#8CDB73" : "#BDB39E") + ">" + q.progress + "/" + q.target + "</color></size>", "Reward: " + q.reward, 0f);
            string id = q.id;
            var b = UiSkin.Button(row, q.claimed ? "CLAIMED" : (q.done ? "CLAIM" : "IN PROGRESS"), new Vector2(1f, 0.5f), new Vector2(-194f, 0f), new Vector2(340f, 80f), () => Act(new DeskRequest { action = "claim_quest", questId = id }, "Quest reward claimed."), q.done && !q.claimed, 28f);
            b.interactable = q.done && !q.claimed;
        }

        private void CampaignTab()
        {
            var c = View.campaign;
            _title.text = "CAMPAIGN";
            Note(c.chapter.ToUpperInvariant(), 36f, UiSkin.Gold, true);
            Note(c.intro, 28f, UiSkin.Parchment);
            if (c.finished) { Note("Chapter complete. The March is a kingdom again — for now.", 30f, UiSkin.Good, true); return; }
            Note("Step " + (c.index + 1) + " of " + c.total, 26f, UiSkin.Muted);
            var row = Card(200f, new Color(1f, 1f, 1f, 0.95f));
            Label(row, c.title, c.story + "\n<color=#EEC261>Goal:</color> " + c.goal + "\n<color=#EEC261>Reward:</color> " + c.reward, 0f);
            var b = UiSkin.Button(row, c.done ? "CLAIM" : "NOT YET", new Vector2(1f, 0.5f), new Vector2(-194f, 0f), new Vector2(340f, 96f), () => Act(new DeskRequest { action = "claim_campaign" }, "The chronicle moves on."), c.done, 34f);
            b.interactable = c.done;
        }

        private void ReportsTab()
        {
            _title.text = "BATTLE REPORTS";
            if (View.reports.Count == 0) { Note("No reports yet. March on a bandit camp from the FIELD.", 30f, UiSkin.Muted); return; }
            if (View.unread > 0)
            {
                var bar = Bar(100f);
                Button(bar, "MARK ALL READ", 0, () => Act(new DeskRequest { action = "read_all" }, "All reports read."), true, false, 400f);
            }
            foreach (var r in View.reports)
            {
                bool open = r.id == OpenReportId;
                var row = Card(open ? 330f : 116f, r.read ? new Color(0.82f, 0.82f, 0.82f, 0.8f) : new Color(1f, 1f, 1f, 0.95f));
                string when = DateTimeOffset.FromUnixTimeSeconds(r.at).ToOffset(TimeSpan.FromHours(4)).ToString("dd MMM HH:mm", CultureInfo.InvariantCulture) + " Dubai";
                string head = (r.read ? "" : "<color=#EEC261>● </color>") + "<color=" + (r.winner == "attacker" ? "#8CDB73" : "#F26B59") + ">" + r.title + "</color>";
                Label(row, head, when + " · " + r.summary + (open ? "\n" + Detail(r.payload) : ""), 0f);
                string id = r.id;
                UiSkin.Button(row, open ? "CLOSE" : "OPEN", new Vector2(1f, 1f), new Vector2(-194f, -58f), new Vector2(340f, 80f), () =>
                {
                    OpenReportId = open ? "" : id;
                    if (!r.read) Act(new DeskRequest { action = "read_report", reportId = id }, "Report read.");
                    else Redraw();
                }, false, 28f);
            }
        }

        [Serializable] private class PayloadBody { public string winner; public string summary; public string terrain; public string commanderName; public CasualtyDto[] attacker; public CasualtyDto[] defender; }
        [Serializable] private class PayloadOut { public string npcName; public PayloadBody report; public CostDto[] rewards; }

        private static string Detail(string payload)
        {
            try
            {
                var p = JsonUtility.FromJson<PayloadOut>(payload ?? "{}");
                if (p == null || p.report == null) return "";
                string side(CasualtyDto[] lines) => lines == null ? "—" : string.Join(", ", lines.Select(l => UnitName(l.unitId) + " T" + l.tier + " lost " + l.lost + ", " + l.remaining + " left"));
                return "<color=#EEC261>Terrain</color> " + p.report.terrain + (string.IsNullOrEmpty(p.report.commanderName) ? "" : "  <color=#EEC261>Commander</color> " + p.report.commanderName) +
                    "\n<color=#EEC261>Yours</color> " + side(p.report.attacker) + "\n<color=#EEC261>Foe</color> " + side(p.report.defender) +
                    (p.rewards != null && p.rewards.Length > 0 ? "\n<color=#EEC261>Loot</color> " + string.Join(", ", p.rewards.Select(c => c.amount + " " + c.id)) : "");
            }
            catch (Exception) { return ""; }
        }

        private void GarrisonTab()
        {
            _title.text = "GARRISON";
            var g = View.garrison;
            Note("Allied soldiers stationed in your keep: " + g.count + " / " + g.cap + ". They defend your city alongside your own troops.", 28f, UiSkin.Parchment);
            if (g.entries.Count == 0)
                Note(Api != null && Api.IsOffline
                    ? "Reinforcements come from alliance members. On this phone your alliance is made of bot lords, and they send soldiers on their own."
                    : "No allies stationed yet. Alliance members can send reinforcements up to the cap.", 28f, UiSkin.Muted);
            foreach (var e in g.entries)
            {
                var row = Card(96f, new Color(1f, 1f, 1f, 0.9f));
                Label(row, e.count + " × " + UnitName(e.unitId) + " T" + e.tier, "From " + e.fromName, 0f);
                string from = e.fromId;
                UiSkin.Button(row, "SEND HOME", new Vector2(1f, 0.5f), new Vector2(-194f, 0f), new Vector2(340f, 80f), () => Act(new DeskRequest { action = "recall_garrison", fromId = from }, "The allies march home."), false, 28f);
            }
        }

        // ---------------- building blocks ----------------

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

        private void Button(RectTransform bar, string label, int slot, Action click, bool enabled, bool gold, float width = 360f)
        {
            float x = 0f;
            for (int i = 0; i < bar.childCount; i++) x += ((RectTransform)bar.GetChild(i)).sizeDelta.x + 20f;
            var b = UiSkin.Button(bar, label, new Vector2(0f, 0.5f), new Vector2(x + width / 2f, 0f), new Vector2(width, Mathf.Min(100f, bar.sizeDelta.y - 10f)), click, gold, 30f);
            b.interactable = enabled;
        }

        private void Note(string text, float size, Color color, bool title = false)
        {
            var rt = UiSkin.Rect(_content, "Note", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 40f));
            var t = UiSkin.Text(rt, text, size, color, TextAlignmentOptions.TopLeft, title);
            t.richText = true;
            t.overflowMode = TextOverflowModes.Overflow;
            var fit = rt.gameObject.AddComponent<LayoutElement>();
            fit.preferredHeight = Mathf.Max(size * 1.3f, t.GetPreferredValues(text, 1640f, 0f).y + 6f);
        }

        private void Row(string title, string body, Action click)
        {
            var row = Card(110f, Color.white);
            Label(row, title, body, 0f);
        }

        private static void Label(RectTransform row, string title, string body, float right)
        {
            var t = UiSkin.Rect(row, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(28f, -12f), new Vector2(-420f, 48f));
            var head = UiSkin.Text(t, title, 32f, UiSkin.Gold, TextAlignmentOptions.TopLeft, true);
            head.richText = true; head.textWrappingMode = TextWrappingModes.NoWrap;
            var b = UiSkin.Rect(row, "Body", Vector2.zero, Vector2.one, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            b.offsetMin = new Vector2(28f, 8f); b.offsetMax = new Vector2(-400f, -58f);
            var text = UiSkin.Text(b, body, 25f, UiSkin.Parchment, TextAlignmentOptions.TopLeft);
            text.richText = true;
        }

        private static readonly Dictionary<string, Sprite> Portraits = new Dictionary<string, Sprite>();

        private static Sprite Portrait(string role)
        {
            string model = role == "Tracker" ? "Humans/Archer" : role == "Breaker" ? "Humans/Spearman" : role == "Marshal" || role == "Castellan" ? "Humans/Commander" : role == "Mender" ? "Humans/Townsman" : "Humans/Swordsman";
            if (Portraits.TryGetValue(model, out var s) && s != null) return s;
            s = IconFactory.Model(model, null, 180f, 8f, 160);
            Portraits[model] = s;
            return s;
        }

        private static Color RarityTint(string rarity) => rarity == "Legendary" ? new Color(1f, 0.9f, 0.62f, 1f) : rarity == "Epic" ? new Color(0.88f, 0.78f, 1f, 1f) : new Color(0.8f, 0.88f, 1f, 0.95f);
        private static string RarityHex(string rarity) => rarity == "Legendary" ? "#FFC94D" : rarity == "Epic" ? "#C79BFF" : "#8DB8FF";
        private static string Pct(float v) => v.ToString(v % 1f == 0f ? "0" : "0.#", CultureInfo.InvariantCulture);

        private static string Effect(string effect)
        {
            switch (effect)
            {
                case "food_production": return "food output";
                case "wood_production": return "wood output";
                case "stone_production": return "stone output";
                case "iron_production": return "iron output";
                case "gold_production": return "gold output";
                case "march_speed": return "march speed";
                case "infantry_attack": return "swordsman attack";
                case "spear_attack": return "spearman attack";
                case "ranged_attack": return "archer attack";
                case "cavalry_attack": return "cavalry attack";
                case "troop_health": return "troop health";
                case "defense_health": return "health when defending";
                case "hospital_capacity": return "hospital beds";
                case "training_speed": return "training speed";
                case "reinforcement_cap": return "garrison room";
                default: return effect.Replace('_', ' ');
            }
        }

        private static string UnitName(string id) => UnitCatalog.TryGet(id ?? "", out var u) ? u.Name : id;

        private static string Cost(List<CostLine> lines) => lines == null || lines.Count == 0 ? "free" : string.Join("  ", lines.Select(l => Short(l.amount) + " " + l.id));

        private static string Short(int v) => v >= 1000000 ? (v / 1000000f).ToString("0.#", CultureInfo.InvariantCulture) + "M" : v >= 1000 ? (v / 1000f).ToString("0.#", CultureInfo.InvariantCulture) + "K" : v.ToString(CultureInfo.InvariantCulture);

        private static string Span(int seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
            if (t.TotalHours >= 1) return (int)t.TotalHours + "h " + t.Minutes + "m";
            if (t.TotalMinutes >= 1) return t.Minutes + "m " + t.Seconds + "s";
            return t.Seconds + "s";
        }

        private string Left(string iso)
        {
            if (!DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)) return "a moment";
            DateTimeOffset.TryParse(View.serverNow, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var now);
            return Span((int)(at - now).TotalSeconds);
        }
    }
}
