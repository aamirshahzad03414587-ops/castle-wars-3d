using System;
using System.Collections.Generic;
using System.Globalization;

namespace CastleWars.Simulation
{
    // ---------------- M13 records: mail, chat moderation and timed events (stored in WorldData, JSON) ----------------

    /// <summary>One letter in a lord's mailbox: a battle or scout report, a system letter (welcome, event rewards,
    /// moderation notices) or alliance mail. System letters may carry gold to claim.</summary>
    [Serializable]
    public sealed class MailItem
    {
        public string id = "";
        public string toId = "";
        /// <summary>battle, scout, system, alliance.</summary>
        public string kind = "";
        public string fromName = "";
        public string subject = "";
        public string body = "";
        public long at;
        public bool read;
        public int gold;
        public bool claimed;
        public string refId = "";
    }

    [Serializable] public sealed class ChatMute { public string ownerId = ""; public string mutedId = ""; public string mutedName = ""; public long at; }

    [Serializable]
    public sealed class ChatReport
    {
        public string id = "";
        public string reporterId = "";
        public string fromId = "";
        public string fromName = "";
        public string text = "";
        public string channel = "";
        public long at;
    }

    /// <summary>A lord's points in one timed event, and which reward tiers he has claimed (bit i = tier i).</summary>
    [Serializable] public sealed class EventScore { public string key = ""; public string lordId = ""; public string lordName = ""; public int points; public int claimedTiers; }

    // ---------------- views ----------------

    [Serializable] public sealed class MailView { public string id; public string kind; public string fromName; public string subject; public string body; public long at; public bool read; public int gold; public bool claimed; }
    [Serializable] public sealed class RankRow { public int rank; public string id; public string name; public string tag; public long value; public bool you; public bool bot; }
    [Serializable] public sealed class TimedTierView { public int points; public int gold; public bool reached; public bool claimed; }
    [Serializable]
    public sealed class TimedEventView
    {
        public string key; public string kind; public string name; public string blurb; public long startsAt; public long endsAt;
        public int points; public int rank;
        public List<TimedTierView> tiers = new List<TimedTierView>();
        public List<RankRow> top = new List<RankRow>();
        public List<int> rankGold = new List<int>();
    }
    [Serializable] public sealed class MuteView { public string id; public string name; }

    /// <summary>
    /// M13 social layer on the same WorldDesk the server and the offline realm run: one mailbox per lord (battle and
    /// scout reports, system and alliance mail), rankings by power, kills and alliance power, three-day timed events
    /// with gold rewards (in-game gold only; nothing here costs real money), and chat moderation: the profanity filter
    /// on every line and letter, per-lord mutes, and reports that silence a lord for an hour once three lords report him.
    /// </summary>
    public static partial class WorldDesk
    {
        public const int MailKeep = 60;
        public const int MailBodyMax = 500;
        public const int MailSubjectMax = 60;
        public const int AllianceMailGapSeconds = 600;
        public const int WelcomeGold = 100;
        public const int ReportsToSilence = 3;
        public const int ReportWindowSeconds = 86400;
        public const int SilenceSeconds = 3600;
        public const int MuteKeep = 100;
        public const int EventSeconds = 3 * 86400;
        public static readonly DateTimeOffset EventEpoch = new DateTimeOffset(2026, 1, 5, 0, 0, 0, TimeSpan.Zero); // a Monday
        public static readonly string[] EventKinds = { "harvest", "warpath", "watch" };
        public static readonly int[] EventTierPoints = { 100, 400, 1000 };
        public static readonly int[] EventTierGold = { 50, 150, 400 };
        public static readonly int[] EventRankGold = { 500, 300, 300, 150, 150, 150, 150, 150, 150, 150 };

        public static string EventName(string kind) => kind == "harvest" ? "Harvest Rush" : kind == "warpath" ? "Blood on the Border" : "The Long Watch";
        public static string EventBlurb(string kind) => kind == "harvest" ? "Bring resources home from the state map: 1 point for every 10 carried."
            : kind == "warpath" ? "Defeat soldiers in raids and rallies: 1 point per soldier, times his tier."
            : "Scout keeps and towers (20 points a report) and raise alliance towers or fortresses (100 points).";

        /// <summary>The event running at t: its index since the epoch, kind, key and window.</summary>
        public static (long index, string kind, string key, long startsAt, long endsAt) EventAt(long t)
        {
            long epoch = EventEpoch.ToUnixTimeSeconds();
            long index = (long)Math.Floor((t - epoch) / (double)EventSeconds);
            string kind = EventKinds[(int)(((index % EventKinds.Length) + EventKinds.Length) % EventKinds.Length)];
            long start = epoch + index * EventSeconds;
            return (index, kind, kind + "-" + index.ToString(CultureInfo.InvariantCulture), start, start + EventSeconds);
        }

        // ---------------- normalise, rollback ----------------

        public static void NormaliseSocial(WorldData w)
        {
            if (w.mail == null) w.mail = new List<MailItem>();
            if (w.mutes == null) w.mutes = new List<ChatMute>();
            if (w.chatReports == null) w.chatReports = new List<ChatReport>();
            if (w.eventScores == null) w.eventScores = new List<EventScore>();
            if (w.settledEvents == null) w.settledEvents = new List<string>();
            if (w.socialRev < 1 && w.castles != null)
            {
                // bot lords have fought before the lord arrived: their kills follow their power
                foreach (var c in w.castles)
                    if (c.bot && c.kills == 0) c.kills = (int)(Math.Max(0, c.power) * (0.2 + 0.8 * Rng.Unit(unchecked((int)Rng.HashString(c.id)), 77)) / 6.0);
                w.socialRev = 1;
            }
        }

        /// <summary>Reversible: drops the M13 records and the kills counters; names come back via RollbackNames.</summary>
        public static void RollbackM13(WorldData w)
        {
            w.mail.Clear(); w.mutes.Clear(); w.chatReports.Clear(); w.eventScores.Clear(); w.settledEvents.Clear();
            foreach (var c in w.castles) { c.kills = 0; c.silencedUntil = 0; c.welcomed = false; c.allianceMailAt = 0; }
            w.socialRev = 0;
            RollbackNames(w);
        }

        // ---------------- mail ----------------

        public static MailItem Mail(WorldData w, string toId, string kind, string from, string subject, string body, long t, int gold = 0, string refId = "")
        {
            if (string.IsNullOrEmpty(toId)) return null;
            var to = w.Castle(toId);
            if (to != null && to.bot) return null; // bot lords read no letters
            var m = new MailItem { id = w.NextId("mail"), toId = toId, kind = kind, fromName = from ?? "", subject = subject ?? "", body = body ?? "", at = t, gold = Math.Max(0, gold), refId = refId ?? "" };
            w.mail.Add(m);
            int count = 0;
            for (int i = w.mail.Count - 1; i >= 0; i--)
            {
                var x = w.mail[i];
                if (x.toId != toId) continue;
                if (++count > MailKeep && (x.gold == 0 || x.claimed)) w.mail.RemoveAt(i);
            }
            return m;
        }

        /// <summary>Once per lord: the chancery's welcome, with gold to claim.</summary>
        private static void Welcome(WorldData w, WorldCastle me, long t)
        {
            if (me == null || me.bot || me.welcomed) return;
            me.welcomed = true;
            Mail(w, me.id, "system", "Royal Chancery", "Welcome to " + w.stateName,
                "Lord " + me.lord + ", your banner is entered in the rolls of " + w.stateName + ". Letters reach you here: battle and scout reports, word from your alliance, and the chancery's notices. Take this purse for the road.", t, WelcomeGold);
        }

        private static WorldResult MailAction(WorldData w, WorldActor actor, WorldRequest req, WorldEffects fx, string action)
        {
            string id = req.requestId ?? "";
            var mine = w.mail.FindAll(m => m.toId == actor.Id);
            switch (action)
            {
                case "mail_read":
                {
                    int n = 0;
                    foreach (var m in mine) if ((id == "all" || m.id == id) && !m.read) { m.read = true; n++; }
                    if (n == 0 && id != "all" && !mine.Exists(m => m.id == id)) return WorldResult.Fail(RuleCodes.NotFound, "No such letter.");
                    return WorldResult.Done(id == "all" ? "All letters read." : "");
                }
                case "mail_claim":
                {
                    int gold = 0;
                    foreach (var m in mine)
                        if ((id == "all" || m.id == id) && m.gold > 0 && !m.claimed) { m.claimed = true; m.read = true; gold += m.gold; }
                    if (gold == 0) return WorldResult.Fail(id == "all" || mine.Exists(m => m.id == id) ? "nothing_to_claim" : RuleCodes.NotFound, "Nothing to claim here.");
                    fx.Granted = fx.Granted.Add(ResourceBag.Of((ResourceId.Gold, (decimal)gold)));
                    return WorldResult.Done(gold + " gold added to your treasury.");
                }
                default: // mail_delete: one letter, or "read" for every read letter without unclaimed gold
                {
                    int n = w.mail.RemoveAll(m => m.toId == actor.Id && (id == "read" ? m.read : m.id == id) && (m.gold == 0 || m.claimed));
                    if (n == 0) return WorldResult.Fail(mine.Exists(m => m.id == id) ? "unclaimed" : RuleCodes.NotFound, mine.Exists(m => m.id == id) ? "Claim the gold in that letter first." : "No letters to delete.");
                    return WorldResult.Done(n == 1 ? "Letter deleted." : n + " letters deleted.");
                }
            }
        }

        private static WorldResult AllianceMail(WorldData w, Alliance al, WorldCastle me, WorldActor actor, WorldRequest req, long t)
        {
            if (al == null) return WorldResult.Fail("no_alliance", "Join an alliance to write to it.");
            if (actor.KeepLevel < ChatUnlockKeep) return WorldResult.Fail("chat_locked", "Alliance mail opens at keep level " + ChatUnlockKeep + ".");
            if (me.silencedUntil > t) return WorldResult.Fail("silenced", "You are silenced for " + ((me.silencedUntil - t) / 60 + 1) + " more minutes after reports from other lords.");
            if (me.allianceMailAt > 0 && t - me.allianceMailAt < AllianceMailGapSeconds) return WorldResult.Fail("rate_limited", "One alliance letter every " + AllianceMailGapSeconds / 60 + " minutes. Next in " + ((AllianceMailGapSeconds - (t - me.allianceMailAt)) / 60 + 1) + " min.");
            string subject = ChatFilter.Mask(Clean(req.name ?? "", MailSubjectMax));
            string body = ChatFilter.Mask(Clean(req.text ?? "", MailBodyMax));
            if (body.Length == 0) return WorldResult.Fail("bad_request", "Write the letter first.");
            if (subject.Length == 0) subject = "Word from " + actor.Name;
            int sent = 0;
            foreach (var id in al.members) if (Mail(w, id, "alliance", actor.Name + " [" + al.tag + "]", subject, body, t) != null) sent++;
            me.allianceMailAt = t;
            Say(al, "", "", actor.Name + " sent a letter to the alliance: " + subject, t, true);
            return WorldResult.Done("Letter sent to " + sent + " lord" + (sent == 1 ? "" : "s") + " of [" + al.tag + "].");
        }

        // ---------------- battles and scouts into the mailbox, kills and event points ----------------

        /// <summary>A battle letter for a lord (raid, rally seat or defender).</summary>
        public static void BattleMail(WorldData w, string toId, string title, BattleReport report, int killed, int lostOwn, string loot, long t)
        {
            string body = title + ". " + (report != null && report.Winner == "attacker" ? "The attack carried the day." : "The attack was thrown back.")
                + " Enemy fallen: " + killed + ". Our fallen: " + lostOwn + "." + (string.IsNullOrEmpty(loot) ? "" : " Spoils on the road home: " + loot + ".");
            Mail(w, toId, "battle", "Field Marshal", title, body, t);
        }

        public static string LootText(List<ResourceLine> loot)
        {
            if (loot == null || loot.Count == 0) return "";
            var parts = new List<string>();
            foreach (var l in loot) if (l.amount > 0) parts.Add(l.amount + " " + l.id.ToLowerInvariant());
            return string.Join(", ", parts);
        }

        public static void ScoutMail(WorldData w, ScoutReport rep, long t)
        {
            var parts = new List<string>();
            foreach (var u in rep.troops) parts.Add((rep.precision > 1 ? "~" : "") + u.count + " " + Plural(u.unitId, u.count));
            string body = rep.lord == "gone" ? "The rider found nothing there any more."
                : (string.IsNullOrEmpty(rep.allianceTag) ? "" : "[" + rep.allianceTag + "] ") + rep.lord + (rep.keepLevel > 0 ? ", keep " + rep.keepLevel : "") + ". "
                  + (rep.precision > 1 ? "About " : "") + rep.defenders + " defenders" + (parts.Count > 0 ? " (" + string.Join(", ", parts) + ")" : "") + "."
                  + (rep.allied > 0 ? " " + rep.allied + " allied soldiers stand with them." : "") + (rep.shielded ? " The keep is shielded." : "");
            Mail(w, rep.ownerId, "scout", "Your scout", "Scout report: " + rep.targetName, body, t, 0, rep.id);
            EventPoints(w, rep.ownerId, "", "watch", 20, t);
        }

        public static void Kills(WorldData w, string id, int killed, long t)
        {
            if (killed <= 0) return;
            var c = w.Castle(id);
            if (c != null) c.kills += killed;
            EventPoints(w, id, c?.lord ?? "", "warpath", killed, t);
        }

        /// <summary>Adds points to the running event when it is of this kind (bots score on their own curve).</summary>
        public static void EventPoints(WorldData w, string id, string name, string kind, int points, long t)
        {
            if (points <= 0 || string.IsNullOrEmpty(id)) return;
            var c = w.Castle(id);
            if (c == null || c.bot) return;
            var ev = EventAt(t);
            if (ev.kind != kind) return;
            var s = w.eventScores.Find(x => x.key == ev.key && x.lordId == id);
            if (s == null) { s = new EventScore { key = ev.key, lordId = id }; w.eventScores.Add(s); }
            s.lordName = c.lord;
            s.points += points;
        }

        /// <summary>A bot lord's points in an event, by how far through it is: a few bots chase the top places.</summary>
        public static int BotPoints(string botId, string key, double fraction)
        {
            double u = Rng.Unit(unchecked((int)Rng.HashString(botId + ":" + key)), 5);
            if (u < 0.8) return 0;
            return (int)(Math.Pow(u, 8) * 1600 * Math.Max(0, Math.Min(1, fraction)));
        }

        private static List<RankRow> EventRanking(WorldData w, string key, double fraction, string youId)
        {
            var rows = new List<RankRow>();
            foreach (var s in w.eventScores) if (s.key == key && s.points > 0) rows.Add(new RankRow { id = s.lordId, name = s.lordName, value = s.points, you = s.lordId == youId });
            foreach (var c in w.castles)
            {
                if (!c.bot) continue;
                int p = BotPoints(c.id, key, fraction);
                if (p > 0) rows.Add(new RankRow { id = c.id, name = c.lord, value = p, bot = true });
            }
            rows.Sort((a, b) => b.value != a.value ? b.value.CompareTo(a.value) : string.CompareOrdinal(a.id, b.id));
            for (int i = 0; i < rows.Count; i++) rows[i].rank = i + 1;
            return rows;
        }

        /// <summary>The event just ended pays out once: rank gold to the top ten lords and any reached tier left unclaimed.</summary>
        private static void SettleEvents(WorldData w, long t)
        {
            var now = EventAt(t);
            var prev = EventAt(now.startsAt - 1);
            if (w.settledEvents.Contains(prev.key)) return;
            w.settledEvents.Add(prev.key);
            if (w.settledEvents.Count > 12) w.settledEvents.RemoveRange(0, w.settledEvents.Count - 12);
            var ranking = EventRanking(w, prev.key, 1.0, "");
            foreach (var row in ranking)
            {
                if (row.bot) continue;
                var s = w.eventScores.Find(x => x.key == prev.key && x.lordId == row.id);
                int gold = row.rank <= EventRankGold.Length ? EventRankGold[row.rank - 1] : 0;
                int owed = 0;
                for (int i = 0; i < EventTierPoints.Length; i++) if (s != null && s.points >= EventTierPoints[i] && (s.claimedTiers & (1 << i)) == 0) { owed += EventTierGold[i]; s.claimedTiers |= 1 << i; }
                if (gold + owed <= 0) continue;
                Mail(w, row.id, "system", "Royal Chancery", EventName(prev.kind) + ": results",
                    "The " + EventName(prev.kind) + " is over. You finished " + Ordinal(row.rank) + " with " + row.value + " points."
                    + (gold > 0 ? " The crown pays " + gold + " gold to its top ten." : "") + (owed > 0 ? " Unclaimed tier rewards: " + owed + " gold." : ""), t, gold + owed, prev.key);
            }
            w.eventScores.RemoveAll(x => x.key != prev.key && x.key != now.key);
        }

        public static string Ordinal(int n) => n + (n % 100 >= 11 && n % 100 <= 13 ? "th" : n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th");

        private static WorldResult ClaimEventTier(WorldData w, WorldActor actor, WorldRequest req, long t, WorldEffects fx)
        {
            var ev = EventAt(t);
            int tier = req.x;
            if (tier < 0 || tier >= EventTierPoints.Length) return WorldResult.Fail("bad_request", "No such reward tier.");
            var s = w.eventScores.Find(x => x.key == ev.key && x.lordId == actor.Id);
            int points = s?.points ?? 0;
            if (points < EventTierPoints[tier]) return WorldResult.Fail("not_yet", "Reach " + EventTierPoints[tier] + " points first (" + points + " now).");
            if ((s.claimedTiers & (1 << tier)) != 0) return WorldResult.Fail("claimed", "Already claimed.");
            s.claimedTiers |= 1 << tier;
            fx.Granted = fx.Granted.Add(ResourceBag.Of((ResourceId.Gold, (decimal)EventTierGold[tier])));
            return WorldResult.Done(EventTierGold[tier] + " gold from the " + EventName(ev.kind) + ".");
        }

        // ---------------- moderation ----------------

        private static WorldResult Moderate(WorldData w, WorldCastle me, WorldActor actor, WorldRequest req, long t, string action)
        {
            var who = w.Castle(req.targetId);
            if (who == null || who.id == actor.Id) return WorldResult.Fail(RuleCodes.NotFound, "Pick another lord of this state.");
            if (action == "unmute")
            {
                int n = w.mutes.RemoveAll(m => m.ownerId == actor.Id && m.mutedId == who.id);
                return n > 0 ? WorldResult.Done(who.lord + " is no longer muted.") : WorldResult.Fail(RuleCodes.NotFound, who.lord + " was not muted.");
            }
            bool already = w.mutes.Exists(m => m.ownerId == actor.Id && m.mutedId == who.id);
            if (!already)
            {
                if (w.mutes.FindAll(m => m.ownerId == actor.Id).Count >= MuteKeep) return WorldResult.Fail("too_many", "You can mute at most " + MuteKeep + " lords.");
                w.mutes.Add(new ChatMute { ownerId = actor.Id, mutedId = who.id, mutedName = who.lord, at = t });
            }
            if (action == "mute") return WorldResult.Done(already ? who.lord + " is already muted." : who.lord + " is muted: you no longer see their lines.");
            // report: one report per reporter and lord a day; three lords reporting the same lord silence him for an hour
            if (w.chatReports.Exists(r => r.reporterId == actor.Id && r.fromId == who.id && t - r.at < ReportWindowSeconds))
                return WorldResult.Done("You already reported " + who.lord + " today. They stay muted for you.");
            w.chatReports.Add(new ChatReport { id = w.NextId("report"), reporterId = actor.Id, fromId = who.id, fromName = who.lord, text = Clean(req.text ?? "", ChatMaxLength), channel = req.kind ?? "", at = t });
            w.chatReports.RemoveAll(r => t - r.at > ReportWindowSeconds * 7);
            var reporters = new HashSet<string>();
            foreach (var r in w.chatReports) if (r.fromId == who.id && t - r.at < ReportWindowSeconds) reporters.Add(r.reporterId);
            bool silenced = false;
            if (reporters.Count >= ReportsToSilence && who.silencedUntil <= t)
            {
                who.silencedUntil = t + SilenceSeconds;
                silenced = true;
                Mail(w, who.id, "system", "Royal Chancery", "You are silenced for an hour",
                    reporters.Count + " lords reported your words in chat. You cannot write in chat or alliance mail for " + SilenceSeconds / 60 + " minutes.", t);
            }
            Mail(w, actor.Id, "system", "Royal Chancery", "Report received",
                "Your report on " + who.lord + " is entered. They are muted for you" + (silenced ? " and silenced for an hour after reports from several lords." : "."), t);
            return WorldResult.Done("Reported. " + who.lord + " is muted for you" + (silenced ? " and silenced for an hour." : "."));
        }

        private static bool Muted(WorldData w, string ownerId, string fromId)
        {
            foreach (var m in w.mutes) if (m.ownerId == ownerId && m.mutedId == fromId) return true;
            return false;
        }

        // ---------------- visit and view ----------------

        /// <summary>Called on every visit (Sync): the welcome letter and the event that just ended.</summary>
        private static void StepSocial(WorldData w, WorldCastle me, long t)
        {
            Welcome(w, me, t);
            SettleEvents(w, t);
        }

        private static List<RankRow> Rank(List<RankRow> all, string youId, int top, out int yourRank)
        {
            all.Sort((a, b) => b.value != a.value ? b.value.CompareTo(a.value) : string.CompareOrdinal(a.id, b.id));
            var list = new List<RankRow>();
            yourRank = 0;
            for (int i = 0; i < all.Count; i++)
            {
                all[i].rank = i + 1;
                if (all[i].id == youId) { all[i].you = true; yourRank = i + 1; }
                if (i < top) list.Add(all[i]);
            }
            if (yourRank > top) list.Add(all[yourRank - 1]);
            return list;
        }

        private static void ViewSocial(WorldView v, WorldData w, WorldActor actor, WorldCastle me, Alliance al, long t)
        {
            // mail, newest first
            for (int i = w.mail.Count - 1; i >= 0; i--)
            {
                var m = w.mail[i];
                if (m.toId != actor.Id) continue;
                v.mail.Add(new MailView { id = m.id, kind = m.kind, fromName = m.fromName, subject = m.subject, body = m.body, at = m.at, read = m.read, gold = m.gold, claimed = m.claimed });
                if (!m.read) v.mailUnread++;
            }
            // rankings
            var tags = new Dictionary<string, string>();
            foreach (var a in w.alliances) tags[a.id] = a.tag;
            var power = new List<RankRow>(); var kills = new List<RankRow>();
            foreach (var c in w.castles)
            {
                string tag = !string.IsNullOrEmpty(c.allianceId) && tags.TryGetValue(c.allianceId, out var tg) ? tg : "";
                power.Add(new RankRow { id = c.id, name = c.lord, tag = tag, value = c.power, bot = c.bot });
                kills.Add(new RankRow { id = c.id, name = c.lord, tag = tag, value = c.kills, bot = c.bot });
            }
            v.rankPower = Rank(power, actor.Id, 20, out v.youPowerRank);
            v.rankKills = Rank(kills, actor.Id, 20, out v.youKillsRank);
            var alliances = new List<RankRow>();
            foreach (var a in w.alliances) { var s = Summary(a, w); alliances.Add(new RankRow { id = a.id, name = a.name, tag = a.tag, value = s.power, bot = a.bot }); }
            v.rankAlliances = Rank(alliances, al?.id ?? "", 10, out v.youAllianceRank);
            v.kills = me.kills;
            // the running event
            var ev = EventAt(t);
            double fraction = (t - ev.startsAt) / (double)EventSeconds;
            var ranking = EventRanking(w, ev.key, fraction, actor.Id);
            var mine = w.eventScores.Find(x => x.key == ev.key && x.lordId == actor.Id);
            var view = new TimedEventView { key = ev.key, kind = ev.kind, name = EventName(ev.kind), blurb = EventBlurb(ev.kind), startsAt = ev.startsAt, endsAt = ev.endsAt, points = mine?.points ?? 0 };
            for (int i = 0; i < EventTierPoints.Length; i++)
                view.tiers.Add(new TimedTierView { points = EventTierPoints[i], gold = EventTierGold[i], reached = view.points >= EventTierPoints[i], claimed = mine != null && (mine.claimedTiers & (1 << i)) != 0 });
            for (int i = 0; i < ranking.Count; i++)
            {
                if (ranking[i].you) view.rank = i + 1;
                if (i < 10) view.top.Add(ranking[i]);
            }
            if (view.rank > 10) view.top.Add(ranking[view.rank - 1]);
            view.rankGold.AddRange(EventRankGold);
            v.events = view;
            var next = EventAt(ev.endsAt);
            v.nextEvent = new TimedEventView { key = next.key, kind = next.kind, name = EventName(next.kind), blurb = EventBlurb(next.kind), startsAt = next.startsAt, endsAt = next.endsAt };
            // moderation
            foreach (var m in w.mutes) if (m.ownerId == actor.Id) v.mutes.Add(new MuteView { id = m.mutedId, name = m.mutedName });
            v.silencedFor = me.silencedUntil > t ? (int)(me.silencedUntil - t) : 0;
            if (v.mutes.Count > 0)
            {
                v.kingdomChat.RemoveAll(l => !l.system && Muted(w, actor.Id, l.fromId));
                v.chat.RemoveAll(l => !l.system && Muted(w, actor.Id, l.fromId));
                v.privateChat.RemoveAll(l => l.fromId != actor.Id && Muted(w, actor.Id, l.fromId));
            }
        }
    }
}
