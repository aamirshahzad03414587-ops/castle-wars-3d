using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CastleWars.Simulation;
using TMPro;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// Chat (t74u), open from keep level 4: Kingdom (every lord of the state), Alliance, Private (1:1) and a Players list
    /// with a profile card that starts a private conversation. The server (or the offline realm, where bot lords talk and
    /// answer) owns every line, the length limit, the rate limit and the profanity filter; the panel polls /api/world
    /// every few seconds while it is open and only draws what comes back.
    /// </summary>
    public sealed class ChatPanel : TabbedPanel
    {
        public static readonly string[] Names = { "KINGDOM", "ALLIANCE", "PRIVATE", "PLAYERS" };
        protected override string[] TabNames => Names;
        public WorldView View;
        public string DmWith = "";
        public string DmName = "";
        public string ProfileId = "";
        public const float PollSeconds = 4f;
        /// <summary>M13: a mute or report went through (the mailbox has a new letter).</summary>
        public Action Moderated;

        private TMP_InputField _input;
        private UnityEngine.UI.Button _send;
        private TextMeshProUGUI _hint;
        private Coroutine _poll;
        private bool _sending;

        public static ChatPanel Create(RectTransform safeRoot, CityApi api)
        {
            var host = new GameObject("Chat panel");
            host.transform.SetParent(safeRoot, false);
            var panel = host.AddComponent<ChatPanel>();
            panel.Api = api;
            panel.Tab = "KINGDOM";
            panel.Build(safeRoot, "Chat", 150f);
            panel.BuildInput();
            return panel;
        }

        private void BuildInput()
        {
            var row = UiSkin.Rect(_frame, "Compose", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(400f, 30f), new Vector2(-440f, 100f));
            _input = Input(row, "Write to the realm (200 characters)...", WorldDesk.ChatMaxLength, 300f);
            _send = UiSkin.Button(row, "SEND", new Vector2(1f, 0.5f), new Vector2(-140f, 0f), new Vector2(270f, 96f), Send, true, 36f);
            var hintRt = UiSkin.Rect(_frame, "Hint", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 40f), new Vector2(350f, 90f));
            _hint = UiSkin.Text(hintRt, "", 22f, UiSkin.Muted, TextAlignmentOptions.BottomLeft);
            _hint.richText = true;
        }

        public override void Open(string tab = null)
        {
            if (tab == "PLAYERS") _toTop = true;
            base.Open(tab);
            if (_poll != null) StopCoroutine(_poll);
            _poll = StartCoroutine(Poll());
        }

        public override void Close()
        {
            base.Close();
            if (_poll != null) { StopCoroutine(_poll); _poll = null; }
        }

        private IEnumerator Poll()
        {
            while (IsOpen)
            {
                yield return new WaitForSecondsRealtime(PollSeconds);
                if (IsOpen && !_sending) Refresh();
            }
        }

        public override void Refresh()
        {
            Api.World(reply => { if (reply.world != null) View = reply.world; if (IsOpen) Redraw(); }, e => Status?.Invoke(e));
        }

        protected override void OnTab() { if (Tab != "PRIVATE") ProfileId = Tab == "PLAYERS" ? ProfileId : ""; _toTop = Tab == "PLAYERS"; }
        private bool _toTop;

        public void OpenPrivate(string id, string name)
        {
            DmWith = id; DmName = name; Tab = "PRIVATE";
            if (!IsOpen) Open("PRIVATE"); else Redraw();
        }

        private void Send()
        {
            if (View == null || _input == null) return;
            string text = _input.text ?? "";
            if (string.IsNullOrWhiteSpace(text)) return;
            var req = new WorldRequest { action = "chat", text = text };
            if (Tab == "KINGDOM") req.kind = "kingdom";
            else if (Tab == "ALLIANCE") req.kind = "alliance";
            else if (Tab == "PRIVATE" && !string.IsNullOrEmpty(DmWith)) { req.kind = "private"; req.targetId = DmWith; }
            else { Status?.Invoke("Pick a lord to write to first."); return; }
            Post(req);
        }

        /// <summary>Sends one line (also used by the screenshot director).</summary>
        public void Post(WorldRequest req, Action after = null)
        {
            _sending = true;
            Api.WorldAct(req, Key("chat-" + req.kind), reply =>
            {
                _sending = false;
                if (!string.IsNullOrEmpty(reply.error)) Status?.Invoke(string.IsNullOrEmpty(reply.message) ? reply.error : reply.message);
                else { if (_input != null) _input.text = ""; Changed?.Invoke(); }
                if (reply.world != null) View = reply.world;
                if (IsOpen) Redraw();
                after?.Invoke();
            }, e => { _sending = false; Status?.Invoke(e); after?.Invoke(); });
        }

        protected override void Draw()
        {
            if (View == null) { Note("Listening at the hall door...", 30f, UiSkin.Muted); SetCompose(false, ""); return; }
            _purse.text = View.stateName + "  ·  keep " + View.you.keepLevel;
            if (!View.chatUnlocked)
            {
                _title.text = "CHAT";
                Note("Chat opens at keep level " + View.chatUnlockLevel + ". Your keep is level " + View.you.keepLevel + ". Follow the starter quests to raise it.", 32f, UiSkin.Parchment);
                Note("Until then you can still read the Kingdom channel below.", 26f, UiSkin.Muted);
                Lines(View.kingdomChat, false);
                SetCompose(false, "Chat opens at keep " + View.chatUnlockLevel);
                return;
            }
            if (View.silencedFor > 0) Note("<color=#FF8A7A>You are silenced for " + Span(View.silencedFor) + " after reports from several lords. You can still read.</color>", 28f, UiSkin.Bad);
            switch (Tab)
            {
                case "ALLIANCE":
                    _title.text = View.inAlliance ? "ALLIANCE · [" + View.alliance.tag + "] " + View.alliance.name : "ALLIANCE CHAT";
                    if (!View.inAlliance) { Note("You are not in an alliance. Join one from the ALLIANCE screen to talk with allies.", 30f, UiSkin.Parchment); SetCompose(false, "Join an alliance first"); return; }
                    Lines(View.chat, false);
                    SetCompose(true, "Write to your alliance...");
                    break;
                case "PRIVATE": PrivateTab(); break;
                case "PLAYERS": PlayersTab(); break;
                default:
                    _title.text = "KINGDOM · " + View.stateName;
                    Lines(View.kingdomChat, true);
                    SetCompose(true, "Write to every lord of " + View.stateName + "...");
                    break;
            }
        }

        private void SetCompose(bool on, string hint)
        {
            if (_input == null) return;
            _input.interactable = on;
            _send.interactable = on;
            ((TextMeshProUGUI)_input.placeholder).text = hint;
            _hint.text = "Max " + WorldDesk.ChatMaxLength + " characters\n1 line / " + WorldDesk.ChatGapSeconds + " s, " + WorldDesk.ChatBurst + " / " + WorldDesk.ChatBurstWindow + " s\nRefreshes every " + (int)PollSeconds + " s";
        }

        private void Lines(List<ChatLine> lines, bool reply)
        {
            if (lines == null || lines.Count == 0) { Note("No words yet. Say hello.", 28f, UiSkin.Muted); return; }
            foreach (var c in lines.Skip(Math.Max(0, lines.Count - 40)))
            {
                bool mine = c.fromId == View.you.id;
                if (c.system) { Note("<color=#BDB39E>" + Dubai(c.at) + "  " + c.text + "</color>", 24f, UiSkin.Muted); continue; }
                var row = Card(96f, mine ? new Color(1f, 0.95f, 0.8f, 0.95f) : Color.white);
                Label(row, (mine ? "<color=#EEC261>You</color>" : c.fromName) + "  <size=70%><color=#BDB39E>" + Dubai(c.at) + " Dubai</color></size>", c.text, mine ? 40f : reply ? 640f : 420f);
                if (!mine)
                {
                    string id = c.fromId, name = c.fromName, said = c.text;
                    // M13: mute (for you) and report (the realm silences a lord three lords report) on every line
                    float x = -24f;
                    x = Small(row, "REPORT", x, 180f, () => Moderate("report_chat", id, name, said));
                    x = Small(row, "MUTE", x, 150f, () => Moderate("mute", id, name, said));
                    if (reply) Small(row, "WHISPER", x, 200f, () => OpenPrivate(id, name), true);
                }
            }
            StartCoroutine(ScrollToEnd());
        }

        private float Small(RectTransform row, string label, float right, float width, Action click, bool gold = false)
        {
            var b = UiSkin.Button(row, label, new Vector2(1f, 0.5f), new Vector2(right - width / 2f, 0f), new Vector2(width, 72f), click, gold, 24f);
            b.name = "Line" + label;
            return right - width - 12f;
        }

        /// <summary>Mute, unmute or report a lord through the realm (also used by the screenshot director).</summary>
        public void Moderate(string action, string id, string name, string text = "")
        {
            Api.WorldAct(new WorldRequest { action = action, targetId = id, text = text ?? "", kind = Tab == "ALLIANCE" ? "alliance" : Tab == "PRIVATE" ? "private" : "kingdom" }, Key("chat-" + action), reply =>
            {
                Status?.Invoke(!string.IsNullOrEmpty(reply.error) ? (string.IsNullOrEmpty(reply.message) ? reply.error : reply.message) : reply.message);
                if (reply.world != null) View = reply.world;
                if (string.IsNullOrEmpty(reply.error)) Moderated?.Invoke();
                if (IsOpen) Redraw();
            }, e => Status?.Invoke(e));
        }

        private IEnumerator ScrollTop()
        {
            yield return null;
            if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
        }

        private IEnumerator ScrollToEnd()
        {
            yield return null;
            if (_scroll != null) _scroll.verticalNormalizedPosition = 0f;
        }

        private void PrivateTab()
        {
            if (string.IsNullOrEmpty(DmWith))
            {
                _title.text = "PRIVATE";
                var partners = new List<(string id, string name, ChatLine last)>();
                foreach (var l in View.privateChat)
                {
                    bool outgoing = l.fromId == View.you.id;
                    string id = outgoing ? l.toId : l.fromId, name = outgoing ? l.toName : l.fromName;
                    partners.RemoveAll(p => p.id == id);
                    partners.Add((id, name, l));
                }
                if (partners.Count == 0) Note("No private conversations yet. Open PLAYERS and pick a lord, or tap WHISPER on a Kingdom line.", 28f, UiSkin.Muted);
                foreach (var p in Enumerable.Reverse(partners))
                {
                    var row = Card(110f, Color.white);
                    Label(row, p.name, (p.last.fromId == View.you.id ? "You: " : "") + p.last.text + "  <size=70%><color=#BDB39E>" + Dubai(p.last.at) + "</color></size>");
                    string id = p.id, name = p.name;
                    RowButton(row, "OPEN", () => OpenPrivate(id, name), true);
                }
                SetCompose(false, "Pick a conversation");
                return;
            }
            _title.text = "PRIVATE · " + DmName;
            var bar = Bar(90f);
            BarButton(bar, "< ALL CONVERSATIONS", () => { DmWith = ""; Redraw(); }, true, false, 520f);
            string with = DmWith, withName = DmName;
            BarButton(bar, "MUTE", () => Moderate("mute", with, withName), true, false, 200f);
            BarButton(bar, "REPORT", () => Moderate("report_chat", with, withName, View.privateChat.LastOrDefault(l => l.fromId == with)?.text ?? ""), true, false, 220f);
            var thread = View.privateChat.Where(l => l.fromId == DmWith || l.toId == DmWith).ToList();
            Lines(thread, false);
            SetCompose(true, "Write to " + DmName + "...");
        }

        private void PlayersTab()
        {
            _title.text = "LORDS OF " + View.stateName.ToUpperInvariant();
            SetCompose(false, "Pick a lord, then MESSAGE");
            var all = View.nearby.Where(c => !c.you).ToList();
            var profile = all.FirstOrDefault(c => c.id == ProfileId) ?? View.members.Where(m => m.id == ProfileId).Select(m => new CastleView { id = m.id, lord = m.name, keepLevel = m.keepLevel, power = m.power, bot = m.bot, ally = true }).FirstOrDefault();
            if (profile != null)
            {
                var card = Card(200f, new Color(1f, 0.95f, 0.8f, 1f));
                Label(card, profile.lord + (string.IsNullOrEmpty(profile.allianceTag) ? "" : "  [" + profile.allianceTag + "]"),
                    "Keep level " + profile.keepLevel + " · power " + profile.power.ToString("N0") + (profile.distance > 0 ? " · " + profile.distance + " tiles away" : "") + (profile.ally ? " · ally" : "") + (profile.shielded ? " · shielded" : "") + "\n" + (profile.bot ? "<color=#BDB39E>A lord of the March (computer-run)</color>" : "<color=#8CDB73>A player</color>"), 420f);
                string id = profile.id, name = profile.lord;
                RowButton(card, "MESSAGE", () => OpenPrivate(id, name), true, true, 40f);
                RowButton(card, "CLOSE", () => { ProfileId = ""; Redraw(); }, true, false, -50f);
            }
            if (_toTop) { _toTop = false; StartCoroutine(ScrollTop()); }
            if (View.mutes.Count > 0)
            {
                Note("<color=#EEC261>MUTED</color>  " + View.mutes.Count + " lord" + (View.mutes.Count == 1 ? "" : "s") + ": their lines are hidden from you.", 28f, UiSkin.Parchment);
                foreach (var m in View.mutes)
                {
                    var mr = Card(84f, new Color(0.9f, 0.9f, 0.9f, 1f));
                    Label(mr, m.name, "", 260f);
                    string mid = m.id, mname = m.name;
                    RowButton(mr, "UNMUTE", () => Moderate("unmute", mid, mname), true, false, 0f, 210f);
                }
            }
            Note("Nearest " + all.Count + " keeps. Tap PROFILE to see a lord and start a private conversation.", 26f, UiSkin.Muted);
            foreach (var c in all.Take(40))
            {
                var row = Card(96f, c.id == ProfileId ? new Color(1f, 0.95f, 0.8f, 1f) : Color.white);
                Label(row, c.lord + (string.IsNullOrEmpty(c.allianceTag) ? "" : "  <size=75%>[" + c.allianceTag + "]</size>"), "Keep " + c.keepLevel + " · power " + c.power.ToString("N0") + " · " + c.distance + " tiles", 260f);
                string id = c.id;
                RowButton(row, "PROFILE", () => { ProfileId = id; Redraw(); if (_scroll != null) _scroll.verticalNormalizedPosition = 1f; }, true, false, 0f, 210f);
            }
        }
    }
}
