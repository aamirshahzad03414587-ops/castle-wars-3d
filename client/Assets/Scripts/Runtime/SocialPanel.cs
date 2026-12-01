using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// M13 mail, rankings and timed events. Everything shown comes from the realm's WorldDesk (the server, or the offline
    /// realm running the same rules): the mailbox with battle and scout reports, system letters (gold to claim) and
    /// alliance mail; rankings by power, kills and alliance power; the running three-day event with its gold tiers and
    /// the crown's rank rewards. Event rewards are in-game gold only; nothing here is bought with real money.
    /// </summary>
    public sealed class SocialPanel : TabbedPanel
    {
        public static readonly string[] Names = { "MAIL", "RANKINGS", "EVENTS" };
        protected override string[] TabNames => Names;
        public WorldView View;
        public string Board = "POWER";
        public string OpenMail = "";
        public bool Composing;

        private RectTransform _compose;
        private TMP_InputField _subject, _body;

        public static SocialPanel Create(RectTransform safeRoot, CityApi api)
        {
            var host = new GameObject("Social panel");
            host.transform.SetParent(safeRoot, false);
            var panel = host.AddComponent<SocialPanel>();
            panel.Api = api;
            panel.Tab = "MAIL";
            panel.Build(safeRoot, "Mail", 34f);
            panel.BuildCompose();
            return panel;
        }

        private void BuildCompose()
        {
            _compose = UiSkin.Rect(_frame, "Compose", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(400f, 30f), new Vector2(-440f, 210f));
            UiSkin.Image(_compose, UiSkin.Panel, new Color(1f, 1f, 1f, 0.98f));
            var s = UiSkin.Rect(_compose, "Subject", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(20f, -14f), new Vector2(-40f, 84f));
            _subject = Input(s, "Subject (60 characters)", WorldDesk.MailSubjectMax, 300f);
            var b = UiSkin.Rect(_compose, "Body", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(20f, 14f), new Vector2(-40f, 90f));
            _body = Input(b, "Letter to every lord of your alliance (500 characters)", WorldDesk.MailBodyMax, 300f);
            UiSkin.Button(s, "CANCEL", new Vector2(1f, 0.5f), new Vector2(-140f, 0f), new Vector2(270f, 80f), () => { Composing = false; Redraw(); }, false, 30f);
            UiSkin.Button(b, "SEND", new Vector2(1f, 0.5f), new Vector2(-140f, 0f), new Vector2(270f, 84f), SendAllianceMail, true, 34f).name = "MailSend";
            _compose.gameObject.SetActive(false);
        }

        public override void Refresh()
        {
            Api.World(reply => { if (reply.world != null) View = reply.world; Changed?.Invoke(); if (IsOpen) Redraw(); }, e => Status?.Invoke(e));
        }

        /// <summary>One world action through the realm; the reply's view is drawn (also used by the screenshot director).</summary>
        public void Act(WorldRequest req, string done = null, Action after = null)
        {
            Api.WorldAct(req, Key("social-" + req.action), reply =>
            {
                if (!string.IsNullOrEmpty(reply.error)) Status?.Invoke(string.IsNullOrEmpty(reply.message) ? reply.error : reply.message);
                else Status?.Invoke(string.IsNullOrEmpty(reply.message) ? done : reply.message);
                if (reply.world != null) View = reply.world;
                Changed?.Invoke();
                if (IsOpen) Redraw();
                after?.Invoke();
            }, e => { Status?.Invoke(e); after?.Invoke(); });
        }

        public void Compose(string subject, string body)
        {
            Composing = true; Tab = "MAIL";
            if (!IsOpen) Open("MAIL"); else Redraw();
            _subject.text = subject ?? ""; _body.text = body ?? "";
        }

        private void SendAllianceMail()
        {
            Act(new WorldRequest { action = "alliance_mail", name = _subject.text, text = _body.text }, "Letter sent.", () =>
            {
                if (View != null && View.mail.Count > 0 && View.mail[0].kind == "alliance") { Composing = false; _subject.text = ""; _body.text = ""; Redraw(); }
            });
        }

        protected override void Draw()
        {
            if (_compose != null) _compose.gameObject.SetActive(false);
            if (_tabs.TryGetValue("MAIL", out var mb)) mb.GetComponentInChildren<TextMeshProUGUI>().text = View != null && View.mailUnread > 0 ? "MAIL (" + View.mailUnread + ")" : "MAIL";
            if (View == null) { Note("The courier is on the road...", 30f, UiSkin.Muted); return; }
            var purse = View.events != null && !string.IsNullOrEmpty(View.events.name) ? View.events.name + " · " + View.events.points + " pts" : "";
            _purse.text = View.stateName + (purse.Length > 0 ? "  ·  " + purse : "");
            switch (Tab)
            {
                case "RANKINGS": Rankings(); break;
                case "EVENTS": Events(); break;
                default: Mail(); break;
            }
        }

        // ---------------- mail ----------------

        private static string KindLabel(string kind) => kind == "battle" ? "<color=#FF9A7A>BATTLE</color>" : kind == "scout" ? "<color=#9FD0FF>SCOUT</color>"
            : kind == "alliance" ? "<color=#8DB8FF>ALLIANCE</color>" : "<color=#EEC261>CHANCERY</color>";

        private void Mail()
        {
            _title.text = "MAIL";
            if (Composing)
            {
                _title.text = "LETTER TO [" + (View.inAlliance ? View.alliance.tag : "?") + "]";
                _compose.gameObject.SetActive(true);
                Note(View.inAlliance ? "Every lord of " + View.alliance.name + " gets this letter. One letter every " + WorldDesk.AllianceMailGapSeconds / 60 + " minutes; the profanity filter applies." : "Join an alliance to write to it.", 28f, UiSkin.Parchment);
                if (View.silencedFor > 0) Note("<color=#FF8A7A>You are silenced for " + Span(View.silencedFor) + " after reports from other lords.</color>", 28f, UiSkin.Bad);
                return;
            }
            var bar = Bar(96f);
            int gold = View.mail.Where(m => m.gold > 0 && !m.claimed).Sum(m => m.gold);
            BarButton(bar, gold > 0 ? "CLAIM " + gold + " GOLD" : "NOTHING TO CLAIM", () => Act(new WorldRequest { action = "mail_claim", requestId = "all" }), gold > 0, true, 380f);
            BarButton(bar, "READ ALL", () => Act(new WorldRequest { action = "mail_read", requestId = "all" }), View.mailUnread > 0, false, 260f);
            BarButton(bar, "DELETE READ", () => Act(new WorldRequest { action = "mail_delete", requestId = "read" }), View.mail.Any(m => m.read && (m.gold == 0 || m.claimed)), false, 300f);
            BarButton(bar, "WRITE TO ALLIANCE", () => { Composing = true; Redraw(); }, View.inAlliance && View.chatUnlocked, false, 440f);
            if (View.mail.Count == 0) { Note("No letters. Battle and scout reports, word from your alliance and the chancery's notices arrive here.", 28f, UiSkin.Muted); return; }
            foreach (var m in View.mail)
            {
                bool open = m.id == OpenMail;
                string body = open ? m.body : (m.body.Length > 140 ? m.body.Substring(0, 140) + "..." : m.body);
                float h = open ? Mathf.Max(170f, 120f + Mathf.Ceil(m.body.Length / 95f) * 32f) : 150f;
                var row = Card(h, m.read ? Color.white : new Color(1f, 0.95f, 0.8f, 1f));
                Label(row, (m.read ? "" : "<color=#EEC261>● </color>") + KindLabel(m.kind) + "  " + m.subject + "  <size=70%><color=#BDB39E>" + m.fromName + " · " + Dubai(m.at) + " Dubai</color></size>", body, 400f);
                string id = m.id;
                if (m.gold > 0 && !m.claimed) RowButton(row, "CLAIM " + m.gold + " GOLD", () => Act(new WorldRequest { action = "mail_claim", requestId = id }), true, true);
                else if (!m.read || !open) RowButton(row, open ? "CLOSE" : "OPEN", () => { OpenMail = open ? "" : id; if (!m.read) Act(new WorldRequest { action = "mail_read", requestId = id }); else Redraw(); }, true, false);
                else RowButton(row, "DELETE", () => Act(new WorldRequest { action = "mail_delete", requestId = id }), true, false);
            }
        }

        // ---------------- rankings ----------------

        private void Rankings()
        {
            _title.text = "RANKINGS · " + View.stateName;
            var bar = Bar(96f);
            foreach (var b in new[] { "POWER", "KILLS", "ALLIANCES" })
            {
                string k = b;
                BarButton(bar, b, () => { Board = k; Redraw(); }, true, Board == b, 300f);
            }
            var rows = Board == "KILLS" ? View.rankKills : Board == "ALLIANCES" ? View.rankAlliances : View.rankPower;
            int yours = Board == "KILLS" ? View.youKillsRank : Board == "ALLIANCES" ? View.youAllianceRank : View.youPowerRank;
            Note(Board == "ALLIANCES" ? (yours > 0 ? "Your alliance stands " + WorldDesk.Ordinal(yours) + " of " + View.alliances.Count + "." : "You ride under no banner yet.")
                : "You stand " + WorldDesk.Ordinal(yours) + " of " + View.castleCount + " lords" + (Board == "KILLS" ? " with " + View.kills.ToString("N0", CultureInfo.InvariantCulture) + " enemy soldiers defeated." : "."), 28f, UiSkin.Parchment);
            foreach (var r in rows)
            {
                var row = Card(84f, r.you ? new Color(1f, 0.92f, 0.7f, 1f) : Color.white);
                string medal = r.rank == 1 ? "<color=#FFD56A>" : r.rank == 2 ? "<color=#D8D8E0>" : r.rank == 3 ? "<color=#E0A070>" : "<color=#BDB39E>";
                Label(row, medal + "#" + r.rank + "</color>  " + (r.you ? "<color=#EEC261>" + r.name + "</color>" : r.name) + (string.IsNullOrEmpty(r.tag) ? "" : "  <size=75%>[" + r.tag + "]</size>") + (r.bot && Board != "ALLIANCES" ? "  <size=65%><color=#BDB39E>bot</color></size>" : ""), "", 500f);
                var vt = UiSkin.Rect(row, "Value", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-30f, 0f), new Vector2(460f, 60f));
                UiSkin.Text(vt, r.value.ToString("N0", CultureInfo.InvariantCulture) + (Board == "KILLS" ? " defeated" : " power"), 32f, r.you ? UiSkin.Gold : UiSkin.Parchment, TextAlignmentOptions.MidlineRight, true);
            }
        }

        // ---------------- events ----------------

        private void Events()
        {
            var e = View.events;
            _title.text = "EVENTS";
            if (e == null || string.IsNullOrEmpty(e.name)) { Note("No event is running.", 30f, UiSkin.Muted); return; }
            long now = DateTimeOffset.TryParse(View.serverNow, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var sn) ? sn.ToUnixTimeSeconds() : DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var head = Card(210f, new Color(1f, 0.93f, 0.75f, 1f));
            Label(head, e.name.ToUpperInvariant() + "  <size=70%><color=#BDB39E>ends in " + Span((int)(e.endsAt - now)) + " · " + DateTimeOffset.FromUnixTimeSeconds(e.endsAt).ToOffset(TimeSpan.FromHours(4)).ToString("ddd HH:mm", CultureInfo.InvariantCulture) + " Dubai</color></size>",
                e.blurb + "\nYour points: <color=#EEC261>" + e.points.ToString("N0", CultureInfo.InvariantCulture) + "</color>" + (e.rank > 0 ? " · rank " + WorldDesk.Ordinal(e.rank) : " · not ranked yet")
                + "\n<size=85%><color=#BDB39E>Rewards are in-game gold only. The top ten are paid by letter when the event ends: " + string.Join(" / ", e.rankGold.Take(4)) + "... gold.</color></size>", 40f);
            for (int i = 0; i < e.tiers.Count; i++)
            {
                var tr = e.tiers[i];
                var row = Card(96f, tr.reached && !tr.claimed ? new Color(0.85f, 1f, 0.8f, 1f) : Color.white);
                Label(row, "Tier " + (i + 1) + ": " + tr.points.ToString("N0", CultureInfo.InvariantCulture) + " points", tr.gold + " gold" + (tr.reached ? "" : " · " + Math.Max(0, tr.points - e.points) + " to go"), 400f);
                int tier = i;
                RowButton(row, tr.claimed ? "CLAIMED" : tr.reached ? "CLAIM " + tr.gold : "NOT YET", () => Act(new WorldRequest { action = "event_claim", x = tier }), tr.reached && !tr.claimed, tr.reached && !tr.claimed);
            }
            Note("<color=#EEC261>LEADERS</color>", 30f, UiSkin.Gold, true);
            foreach (var r in e.top)
            {
                var row = Card(70f, r.you ? new Color(1f, 0.92f, 0.7f, 1f) : Color.white);
                Label(row, "#" + r.rank + "  " + (r.you ? "<color=#EEC261>" + r.name + "</color>" : r.name), "", 400f);
                var vt = UiSkin.Rect(row, "Value", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-30f, 0f), new Vector2(400f, 56f));
                UiSkin.Text(vt, r.value.ToString("N0", CultureInfo.InvariantCulture) + " pts", 30f, r.you ? UiSkin.Gold : UiSkin.Parchment, TextAlignmentOptions.MidlineRight, true);
            }
            if (View.nextEvent != null && !string.IsNullOrEmpty(View.nextEvent.name))
                Note("Next: <color=#EEC261>" + View.nextEvent.name + "</color> from " + DateTimeOffset.FromUnixTimeSeconds(View.nextEvent.startsAt).ToOffset(TimeSpan.FromHours(4)).ToString("ddd HH:mm", CultureInfo.InvariantCulture) + " Dubai. " + View.nextEvent.blurb, 26f, UiSkin.Muted);
        }
    }
}
