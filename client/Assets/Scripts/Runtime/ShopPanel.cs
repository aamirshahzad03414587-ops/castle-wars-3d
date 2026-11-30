using System;
using System.Globalization;
using System.Linq;
using CastleWars.Simulation;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// Gold coins (t74u): the Shop (crates, speed-ups, tickets, skins coming soon), Items (speed-ups used on the running
    /// build, training or research timer), Daily (seven-day login calendar and the day's event) and Gold (real-money
    /// packs, visibly disabled: there is no purchase path). Every button posts one DeskRequest to /api/progress; the
    /// server or the offline realm decides with the shared ProgressionDesk.
    /// </summary>
    public sealed class ShopPanel : TabbedPanel
    {
        public static readonly string[] Names = { "SHOP", "ITEMS", "DAILY", "GOLD" };
        protected override string[] TabNames => Names;
        public ProgressView View;

        public static ShopPanel Create(RectTransform safeRoot, CityApi api)
        {
            var host = new GameObject("Shop panel");
            host.transform.SetParent(safeRoot, false);
            var panel = host.AddComponent<ShopPanel>();
            panel.Api = api;
            panel.Tab = "SHOP";
            panel.Build(safeRoot, "Shop");
            return panel;
        }

        public override void Refresh()
        {
            Api.Progress(reply => { if (reply.progress != null) View = reply.progress; if (IsOpen) Redraw(); }, e => Status?.Invoke(e));
        }

        public void Act(DeskRequest request, string done)
        {
            Api.ProgressAct(request, Key("shop-" + request.action), reply =>
            {
                if (!string.IsNullOrEmpty(reply.error)) Status?.Invoke(string.IsNullOrEmpty(reply.message) ? reply.error : reply.message);
                else
                {
                    var got = reply.granted != null && reply.granted.Count > 0 ? " +" + string.Join(", +", reply.granted.Select(g => g.amount.ToString("N0", CultureInfo.InvariantCulture) + " " + g.id)) + "." : "";
                    var saved = reply.secondsSaved > 0 ? " " + Span(reply.secondsSaved) + " saved." : "";
                    Status?.Invoke(done + got + saved);
                    Changed?.Invoke();
                }
                if (reply.progress != null) View = reply.progress;
                if (IsOpen) Redraw();
            }, e => { Status?.Invoke(e); Refresh(); });
        }

        protected override void Draw()
        {
            if (View == null) { Note("Opening the merchant's ledger...", 30f, UiSkin.Muted); return; }
            _purse.text = "<color=#FFD45E>Gold " + View.gold.ToString("N0", CultureInfo.InvariantCulture) + "</color>   Speed-ups " + View.items.Sum(i => i.count);
            switch (Tab)
            {
                case "ITEMS": ItemsTab(); break;
                case "DAILY": DailyTab(); break;
                case "GOLD": GoldTab(); break;
                default: ShopTab(); break;
            }
        }

        private void ShopTab()
        {
            _title.text = "MERCHANT";
            Note("Gold coins come from quests, the daily reward and the daily event. Spend them here.", 27f, UiSkin.Muted);
            foreach (var o in View.shop.Where(o => o.kind != "pack"))
            {
                var row = Card(116f, o.enabled ? Color.white : new Color(0.75f, 0.75f, 0.75f, 0.75f));
                string body = o.enabled ? (string.IsNullOrEmpty(o.grants) ? "" : o.grants) : "<color=#BDB39E>" + o.note + "</color>";
                Label(row, o.name, body);
                string id = o.id;
                string label = !o.enabled ? "SOON" : o.gold + " GOLD";
                RowButton(row, label, () => Act(new DeskRequest { action = "buy", offerId = id, count = 1 }, "Bought."), o.enabled && o.affordable, o.enabled);
            }
        }

        private void ItemsTab()
        {
            _title.text = "ITEMS";
            Note("<color=#EEC261>Running now:</color>  Build " + (View.buildSecondsLeft > 0 ? View.buildLabel + " · " + Span(View.buildSecondsLeft) : "idle")
                + "   ·   Training " + (View.trainSecondsLeft > 0 ? View.trainLabel + " · " + Span(View.trainSecondsLeft) : "idle")
                + "   ·   Study " + (View.researchSecondsLeft > 0 ? View.researchName + " · " + Span(View.researchSecondsLeft) : "idle"), 27f, UiSkin.Parchment);
            if (View.items.Count == 0) { Note("No speed-ups yet. Quests, the daily reward and the shop give them.", 28f, UiSkin.Muted); return; }
            foreach (var i in View.items)
            {
                var row = Card(130f, Color.white);
                string fits = i.kind == "any" ? "build, training or research" : i.kind == "build" ? "construction only" : "training only";
                Label(row, i.count + "×  " + i.name, "Takes " + Span(i.seconds) + " off a timer · " + fits, 760f);
                string id = i.id;
                if (i.kind != "train")
                    UiSkin.Button(row, "BUILD", new Vector2(1f, 0.5f), new Vector2(i.kind == "any" ? -620f : -150f, 0f), new Vector2(220f, 84f), () => Act(new DeskRequest { action = "use_item", itemId = id, target = "build", count = 1 }, "The masons hurry."), true, 28f).interactable = View.buildSecondsLeft > 0;
                if (i.kind != "build")
                    UiSkin.Button(row, "TRAIN", new Vector2(1f, 0.5f), new Vector2(i.kind == "any" ? -385f : -150f, 0f), new Vector2(220f, 84f), () => Act(new DeskRequest { action = "use_item", itemId = id, target = "train", count = 1 }, "The drill sergeants hurry."), true, 28f).interactable = View.trainSecondsLeft > 0;
                if (i.kind == "any")
                    UiSkin.Button(row, "STUDY", new Vector2(1f, 0.5f), new Vector2(-150f, 0f), new Vector2(220f, 84f), () => Act(new DeskRequest { action = "use_item", itemId = id, target = "research", count = 1 }, "The scholars hurry."), true, 28f).interactable = View.researchSecondsLeft > 0;
            }
        }

        private void DailyTab()
        {
            _title.text = "DAILY";
            var l = View.login;
            Note("LOGIN CALENDAR — day " + l.nextDay + " of 7" + (l.claimedToday ? " (claimed, next at 04:00 Dubai)" : ""), 30f, UiSkin.Gold, true);
            var bar = Bar(150f);
            foreach (var d in l.days)
            {
                var b = BarButton(bar, "DAY " + d.day + "\n" + d.gold + " gold", null, false, d.today && !l.claimedToday, 200f);
                if (d.claimed) b.GetComponentInChildren<TMPro.TextMeshProUGUI>().text = "DAY " + d.day + "\nCLAIMED";
            }
            var claim = Bar(110f);
            var today = l.days.FirstOrDefault(d => d.day == l.nextDay);
            BarButton(claim, l.claimedToday ? "CLAIMED TODAY" : "CLAIM DAY " + l.nextDay + "  (" + (today != null ? today.gold + " gold + " + today.item : "") + ")", () => Act(new DeskRequest { action = "claim_login" }, "Today's reward is in your stores."), !l.claimedToday, true, 1100f);
            var e = View.dailyEvent;
            Note("TODAY'S EVENT — " + e.title.ToUpperInvariant() + "  <size=75%><color=#BDB39E>ends in " + Span(e.secondsLeft) + "</color></size>", 30f, UiSkin.Gold, true);
            Note(e.blurb + "  Progress: <color=#8CDB73>" + e.progress.ToString("N0", CultureInfo.InvariantCulture) + "</color>", 27f, UiSkin.Parchment);
            foreach (var t in e.tiers)
            {
                var row = Card(104f, t.claimed ? new Color(0.75f, 0.75f, 0.75f, 0.7f) : Color.white);
                Label(row, "Tier " + t.tier + "  <size=75%><color=" + (t.done ? "#8CDB73" : "#BDB39E") + ">" + Math.Min(e.progress, t.target).ToString("N0", CultureInfo.InvariantCulture) + "/" + t.target.ToString("N0", CultureInfo.InvariantCulture) + "</color></size>", "Reward: " + t.gold + " gold");
                int tier = t.tier;
                RowButton(row, t.claimed ? "CLAIMED" : t.done ? "CLAIM" : "IN PROGRESS", () => Act(new DeskRequest { action = "claim_event", tier = tier }, "Event reward claimed."), t.done && !t.claimed);
            }
        }

        private void GoldTab()
        {
            _title.text = "GOLD PACKS";
            Note("Real-money purchases are not available in this build. The packs below are shown so you know what is planned; nothing can be bought and no payment details are ever asked for.", 28f, UiSkin.Parchment);
            foreach (var o in View.shop.Where(o => o.kind == "pack"))
            {
                var row = Card(116f, new Color(0.75f, 0.75f, 0.75f, 0.75f));
                Label(row, o.name, "<color=#BDB39E>" + o.note + "</color>");
                RowButton(row, "COMING SOON", null, false, false);
            }
        }
    }
}
