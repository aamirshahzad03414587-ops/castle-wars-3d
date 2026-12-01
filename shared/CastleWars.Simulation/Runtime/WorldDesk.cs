using System;
using System.Collections.Generic;
using System.Globalization;

namespace CastleWars.Simulation
{
    public sealed class WorldResult
    {
        public bool Ok;
        public string Code = "";
        public string Message = "";
        public static WorldResult Done(string message = "") => new WorldResult { Ok = true, Message = message };
        public static WorldResult Fail(string code, string message) => new WorldResult { Ok = false, Code = code, Message = message };
    }

    /// <summary>
    /// The one place alliances, the state map, reinforcements and the weekly cross-state war are decided.
    /// The ASP.NET server (a jsonb row per state) and the offline realm (the phone save, with bot castles and
    /// bot alliances) call the same methods with the same WorldData and persist what comes back.
    /// </summary>
    public static partial class WorldDesk
    {
        public const int AllianceGold = 300;
        /// <summary>A war raid's column takes this long to reach the enemy keep.</summary>
        public const int RaidMarchSeconds = 180;
        /// <summary>Bot garrisons regrow 1% of their full strength (at least one soldier) per 15 minutes: empty to full in about a day.</summary>
        public const int RecoverStepSeconds = 900;
        public const double RecoverPerStep = 0.01;
        public const int AllianceMembers = 50;
        public const int HelpMax = 10;
        public const int HelpSeconds = 120;
        public const int ChatKeep = 60;
        public const int ChatUnlockKeep = 4;
        public const int ChatMaxLength = 200;
        public const int KingdomChatKeep = 120;
        public const int DmKeep = 600;
        public const int DmPerPairKeep = 60;
        /// <summary>Rate limit, across every channel: one line per 2 s and at most 5 per 30 s.</summary>
        public const int ChatGapSeconds = 2;
        public const int ChatBurst = 5;
        public const int ChatBurstWindow = 30;
        public const int ShieldSeconds = 3600;
        public const long BotStepSeconds = 600;
        /// <summary>M10c (t102u, spec/WORLD_GRID_SPEC.yaml): one state map of 1200×1200 tiles of 20 m holding all four
        /// continents (was 400 in v3d-0.6..0.11, 210 before).</summary>
        public const int MapSize = WorldGrid.StateTiles;
        /// <summary>Map layout version: 2 = four continents on 400 tiles, 3 = the 1200-tile grid (every coordinate x3).</summary>
        public const int LayoutVersion = 3;
        /// <summary>How much the 1200-tile grid scales a 400-tile layout.</summary>
        public const int GridScale = 3;

        // ---------------- generation ----------------

        private static readonly string[] Given = { "Aldous", "Bertram", "Cedric", "Duncan", "Edwin", "Fulke", "Godfrey", "Hamon", "Ivo", "Jocelyn", "Lambert", "Matilda", "Nigel", "Osric", "Piers", "Ranulf", "Sibyl", "Thurstan", "Ulric", "Walter", "Yvain", "Agnes", "Beatrix", "Isolde" };
        private static readonly string[] Houses = { "Ashford", "Blackmere", "Coldbrook", "Dunmoor", "Elmstead", "Fallowmere", "Greyhallow", "Harrowgate", "Ironwood", "Kettleby", "Longmarch", "Mirefield", "Northhold", "Oakhurst", "Redfern", "Stonebridge", "Thornbury", "Underhill", "Wyndham", "Yarrow" };
        private static readonly string[] AllianceNames = { "Iron Covenant", "Order of the Lantern", "Ravens of Ash", "Oath of the River", "Stonewatch", "Wolves of the March", "Golden Spurs", "Thorn Brotherhood", "Hearth Guard", "Crown of Embers" };
        private static readonly string[] AllianceTags = { "IRON", "LANT", "RAVN", "OATH", "STON", "WOLF", "GOLD", "THRN", "HRTH", "EMBR" };
        private static readonly string[] Mottos = { "Hold the gate.", "No keep stands alone.", "Steel before gold.", "We rebuild what was burned.", "Watch the border.", "The river remembers." };
        private static readonly string[] BotChat =
        {
            "Morning, lords. Quarry is full again.", "Who needs help on a build? Post it.", "Border scouts saw banners near the river.",
            "Remember: the war window opens Friday 18:00 UTC.", "Sent spears to the new keep in the east.", "Spearmen first if they ride at us.",
            "Archery range finally level ten.", "Heal before the war, beds fill fast.", "Thanks for the helps!", "Anyone trading iron for wood?",
            "Their cavalry keep hitting our archers. Bring pikes.", "Keep your troops home when you sleep."
        };

        private static readonly string[] KingdomBotChat =
        {
            "Good morning, Ember March!", "Anyone know when the war window opens?", "Ore vein north of the river is free.", "Recruiting for our alliance, all keep levels welcome.",
            "Bandits at the old toll again.", "Selling nothing, buying patience.", "Who has the biggest farm in the state?", "Hold your shields when you sleep, raiders are out.",
            "Thanks to whoever helped my build.", "New lords: do the starter quests, they pay well.", "The quarries refill overnight.", "Long live the March."
        };
        private static readonly string[] BotDmReplies =
        {
            "Well met, lord. Keep your walls high.", "Greetings! Our alliance is always looking for brave lords.", "I am busy with the harvest, but thank you for the word.",
            "Peace between our keeps, friend.", "Ha! Come visit when your keep is taller.", "Send word if raiders cross your river."
        };

        /// <summary>A state filled with bot lords and bot alliances, for the offline realm and for a border state with no players yet.</summary>
        /// <summary>M13: every bot lord of a state has his own name. The rolled given name and house are kept when free;
        /// otherwise the next free pairing is taken, and once all 480 pairings are used a regnal number is added.</summary>
        public static string UniqueLord(HashSet<string> used, int given, int house)
        {
            int combos = Given.Length * Houses.Length, start = given * Houses.Length + house;
            for (int k = 0; k < combos; k++)
            {
                int j = (start + k * 7) % combos; // 7 is coprime with 480: the walk visits every pairing once
                string name = Given[j / Houses.Length] + " of " + Houses[j % Houses.Length];
                if (used.Add(name)) return name;
            }
            string baseName = Given[given] + " of " + Houses[house];
            for (int n = 2; ; n++) { string name = baseName + " " + Roman(n); if (used.Add(name)) return name; }
        }

        public static string Roman(int n)
        {
            var vals = new[] { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
            var syms = new[] { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < vals.Length; i++) while (n >= vals[i]) { sb.Append(syms[i]); n -= vals[i]; }
            return sb.ToString();
        }

        /// <summary>M13: worlds saved before names were unique: a bot lord whose name is already taken (by a player or an
        /// earlier bot) gets the next free one; the old name is kept in lordWas so RollbackNames can restore it.</summary>
        public static void UniqueNames(WorldData w)
        {
            var used = new HashSet<string>();
            foreach (var c in w.castles) if (!c.bot) used.Add(c.lord);
            foreach (var c in w.castles)
            {
                if (!c.bot) continue;
                if (used.Add(c.lord)) continue;
                int of = c.lord.IndexOf(" of ", StringComparison.Ordinal);
                int g = Math.Max(0, Array.IndexOf(Given, of > 0 ? c.lord.Substring(0, of) : c.lord));
                int h = Math.Max(0, Array.IndexOf(Houses, of > 0 ? c.lord.Substring(of + 4).Split(' ')[0] : ""));
                if (string.IsNullOrEmpty(c.lordWas)) c.lordWas = c.lord;
                c.lord = UniqueLord(used, g, h);
                int at = c.lord.IndexOf(" of ", StringComparison.Ordinal);
                c.name = "Keep of " + (at > 0 ? c.lord.Substring(at + 4) : c.lord);
            }
        }

        /// <summary>Undoes UniqueNames (bot lords take back the names they had).</summary>
        public static void RollbackNames(WorldData w)
        {
            foreach (var c in w.castles)
            {
                if (string.IsNullOrEmpty(c.lordWas)) continue;
                c.lord = c.lordWas; c.lordWas = "";
                int at = c.lord.IndexOf(" of ", StringComparison.Ordinal);
                c.name = "Keep of " + (at > 0 ? c.lord.Substring(at + 4) : c.lord);
            }
            w.namesUnique = false;
        }

        public static WorldData Generate(string stateId, string stateName, int sequence, int bots, int seed, DateTimeOffset now, bool border)
        {
            var w = new WorldData { stateId = stateId, stateName = stateName, sequence = sequence, border = border, lastBotTick = now.ToUnixTimeSeconds() };
            int allianceCount = Math.Min(AllianceNames.Length, Math.Max(2, bots / 60));
            for (int a = 0; a < allianceCount; a++)
            {
                int pick = (a + (int)(Rng.Unit(seed, 900) * AllianceNames.Length)) % AllianceNames.Length;
                w.alliances.Add(new Alliance
                {
                    id = stateId + "-a" + a, name = AllianceNames[pick], tag = AllianceTags[pick], motto = Mottos[(pick + a) % Mottos.Length],
                    bot = true, createdAt = now.ToUnixTimeSeconds() - 86400L * (30 + a)
                });
            }
            var usedNames = new HashSet<string>();
            for (int i = 0; i < bots; i++)
            {
                double u = Rng.Unit(seed, i * 7 + 1);
                int keep = 1 + (int)(Math.Pow(Rng.Unit(seed, i * 7 + 2), 1.6) * 24);
                var pos = Position(i);
                var c = new WorldCastle
                {
                    id = stateId + "-bot-" + i.ToString("0000", CultureInfo.InvariantCulture),
                    lord = UniqueLord(usedNames, (int)(u * Given.Length) % Given.Length, (int)(Rng.Unit(seed, i * 7 + 3) * Houses.Length) % Houses.Length),
                    x = pos.x, y = pos.y, keepLevel = keep, bot = true
                };
                c.name = "Keep of " + c.lord.Substring(c.lord.IndexOf(" of ", StringComparison.Ordinal) + 4);
                c.defense = BotDefense(keep, seed + i);
                c.full = Copy(c.defense);
                c.power = Power(c.defense, keep);
                if (Rng.Unit(seed, i * 7 + 4) < 0.62)
                {
                    var al = w.alliances[(int)(Rng.Unit(seed, i * 7 + 5) * allianceCount) % allianceCount];
                    if (al.members.Count < AllianceMembers - 10) { al.members.Add(c.id); c.allianceId = al.id; if (string.IsNullOrEmpty(al.leaderId)) al.leaderId = c.id; }
                }
                w.castles.Add(c);
            }
            foreach (var al in w.alliances)
            {
                for (int k = 0; k < 3 && al.members.Count > 0; k++)
                {
                    var who = w.Castle(al.members[(int)(Rng.Unit(seed, 950 + k) * al.members.Count) % al.members.Count]);
                    al.chat.Add(new ChatLine { at = now.ToUnixTimeSeconds() - 3600 * (3 - k), fromId = who.id, fromName = who.lord, text = BotChat[(int)(Rng.Unit(seed, 960 + k + al.members.Count) * BotChat.Length) % BotChat.Length] });
                }
            }
            w.seq = bots;
            w.filled = true;
            w.layout = LayoutVersion;
            EnsureNodes(w);
            return w;
        }

        /// <summary>Castle slot n: slots take turns over the four continents (n % 4), each continent filling its own
        /// sunflower spiral (n / 4), so a full state of 1,000 puts about 250 keeps on every continent.</summary>
        public static (int x, int y) Position(int index) => Continents.Spot(index % 4, index / 4);

        /// <summary>Lays an older world out on the four-continent map: keeps take the slots in list order (ids, levels,
        /// alliances and garrisons are untouched), and the resource sites are seeded again once no column is out.</summary>
        public static void EnsureLayout(WorldData w)
        {
            if (w.layout >= LayoutVersion) return;
            if (w.layout == 2)
            {
                // M10c: the 400-tile four-continent map grows to 1200 tiles; every stored tile coordinate scales x3, so
                // keeps keep their neighbours, sites stay where they were and marches stay on their roads
                ScaleLayout(w, GridScale, 1);
                w.layout = LayoutVersion;
                return;
            }
            if (w.layout == 0)
                for (int i = 0; i < w.castles.Count; i++) { var p = Position(i); w.castles[i].x = p.x; w.castles[i].y = p.y; }
            if (w.gathers.Count == 0) { w.nodes.Clear(); w.layout = LayoutVersion; }
            else w.layout = 1; // castles moved; sites wait until the last column is home
        }

        /// <summary>Multiplies (or with div divides) every tile coordinate the world stores. Used by the v3 migration and its rollback.</summary>
        public static void ScaleLayout(WorldData w, int mul, int div)
        {
            int S(int v) => (int)Math.Round(v * (double)mul / div);
            foreach (var c in w.castles) { c.x = S(c.x); c.y = S(c.y); }
            foreach (var n in w.nodes) { n.x = S(n.x); n.y = S(n.y); }
            foreach (var g in w.gathers) { g.x = S(g.x); g.y = S(g.y); g.fromX = S(g.fromX); g.fromY = S(g.fromY); }
        }

        /// <summary>Rollback of the M10c layout (to run before an older server reads the world): back to 400 tiles.</summary>
        public static void RollbackLayoutV3(WorldData w)
        {
            if (w.layout != LayoutVersion) return;
            ScaleLayout(w, 1, GridScale);
            w.layout = 2;
        }

        /// <summary>Tile occupancy of a state (logical footprints only, t104u): keeps 2x2, sites 1x1, the capital 10x10.</summary>
        public static WorldOccupancy Occupancy(WorldData w)
        {
            var o = new WorldOccupancy();
            foreach (var c in w.castles) o.Add(c.id, WorldObjectKind.PlayerCastle, c.x, c.y, force: true);
            foreach (var n in w.nodes) o.Add(n.id, WorldObjectKind.ResourceTile, n.x, n.y, force: true);
            if (w.structures != null) foreach (var s in w.structures) o.Add(s.id, StructureKind(s), s.x, s.y, force: true);
            return o;
        }

        public static List<UnitCount> BotDefense(int keepLevel, int seed)
        {
            int tier = Math.Max(1, Math.Min(6, 1 + keepLevel / 5));
            int total = 12 + keepLevel * 9 + (int)(Rng.Unit(seed, 3) * keepLevel * 4);
            var ids = new[] { "swordsman", "spearman", "archer", "cavalry" };
            var list = new List<UnitCount>();
            double[] w = { 0.3 + Rng.Unit(seed, 4) * 0.2, 0.25 + Rng.Unit(seed, 5) * 0.2, 0.2 + Rng.Unit(seed, 6) * 0.2, 0.1 + Rng.Unit(seed, 7) * 0.15 };
            double sum = w[0] + w[1] + w[2] + w[3];
            for (int i = 0; i < 4; i++)
            {
                int n = (int)Math.Round(total * w[i] / sum);
                if (n > 0) list.Add(new UnitCount { unitId = ids[i], tier = tier, count = n });
            }
            return list;
        }

        public static int Power(List<UnitCount> troops, int keepLevel)
        {
            int p = keepLevel * 150;
            if (troops != null) foreach (var t in troops) p += t.count * (6 + t.tier * 6);
            return p;
        }

        /// <summary>States are paired for the weekend war: 1 with 2, 3 with 4, and so on.</summary>
        public static int WarPartner(int sequence) => sequence % 2 == 1 ? sequence + 1 : Math.Max(1, sequence - 1);

        // ---------------- visit ----------------

        /// <summary>
        /// Every visit: place or refresh the lord's castle, run the bot lords for the time that passed,
        /// roll the war week, and hand the lord what is owed (helps on its timers, soldiers sent home).
        /// </summary>
        public static WorldEffects Sync(WorldData w, WorldData enemy, WorldActor actor, DateTimeOffset now)
        {
            w.Normalise();
            enemy?.Normalise();
            var fx = new WorldEffects();
            long t = now.ToUnixTimeSeconds();
            EnsureLayout(w);
            if (enemy != null) EnsureLayout(enemy);
            FillWithBots(w, now);
            EnsureNodes(w);
            EnsureTerritory(w, t);
            var me = Register(w, actor.Id, actor.Name, t);
            me.lord = actor.Name;
            me.name = "Keep of " + actor.Name;
            me.keepLevel = Math.Max(0, actor.KeepLevel);
            me.defense = Copy(actor.Home);
            me.power = actor.Power > 0 ? actor.Power : Power(actor.Home, me.keepLevel);
            me.lastSeen = t;
            me.bot = false;

            // soldiers this lord sent that their host has dismissed come home now
            for (int i = w.reinforcements.Count - 1; i >= 0; i--)
            {
                var r = w.reinforcements[i];
                if (r.fromId == actor.Id && r.returning) { fx.TroopsBack.Add(new UnitCount { unitId = r.unitId, tier = r.tier, count = r.count }); w.reinforcements.RemoveAt(i); }
            }
            // allied soldiers this lord has dismissed from the keep go home to their sender
            foreach (var r in w.reinforcements)
                if (r.toId == actor.Id && !r.returning && !actor.GarrisonFrom.Contains(r.fromId)) r.returning = true;
            for (int i = w.reinforcements.Count - 1; i >= 0; i--)
            {
                var r = w.reinforcements[i];
                var from = w.Castle(r.fromId);
                if (r.returning && from != null && from.bot) { Merge(from.defense, r.unitId, r.tier, r.count); w.reinforcements.RemoveAt(i); }
            }

            fx.Merge(BotTick(w, enemy, actor, now));
            Recover(w, t);
            if (enemy != null) Recover(enemy, t);
            fx.Merge(LandRaids(w, enemy, actor, now));
            fx.Merge(StepGathers(w, actor, t));
            fx.Merge(StepWar(w, enemy, actor, t));
            StepSocial(w, me, t);
            // helps owed on this lord's timers; a request whose timer is gone closes
            var al = w.AllianceById(me.allianceId);
            if (al != null)
            {
                for (int i = al.help.Count - 1; i >= 0; i--)
                {
                    var h = al.help[i];
                    if (h.fromId != actor.Id) continue;
                    bool live = h.kind == "build" ? actor.Building : h.kind == "research" ? actor.Researching : false;
                    int owed = h.helpers.Count * h.secondsEach - h.claimedSeconds;
                    if (live && owed > 0)
                    {
                        if (h.kind == "build") fx.BuildSecondsSaved += owed; else fx.ResearchSecondsSaved += owed;
                        h.claimedSeconds += owed;
                    }
                    if (!live || h.helpers.Count >= h.max) al.help.RemoveAt(i);
                }
            }

            RollWar(w, enemy, now);
            return fx;
        }

        /// <summary>Places a lord's keep on the state map (the next free spiral spot) if it is not there yet.</summary>
        /// <summary>
        /// Places a lord's keep on the state map if it is not there yet: the next free spiral spot, or, in a full state,
        /// the spot of the outermost bot. A new keep starts at level 0 under the 72-hour beginner shield.
        /// </summary>
        public static WorldCastle Register(WorldData w, string id, string name, long now = 0)
        {
            w.Normalise();
            var c = w.Castle(id);
            if (c != null) return c;
            long t = now > 0 ? now : w.lastBotTick;
            (int x, int y) pos;
            int landing = Continents.LandingFor(id); // t75u: a newcomer lands on a random continent
            var evicted = w.castles.Count >= w.cap ? EvictBot(w, Continents.All[landing]) : null;
            pos = evicted != null ? (evicted.x, evicted.y) : FreeSpot(w, landing);
            c = new WorldCastle { id = id, lord = name, name = "Keep of " + name, x = pos.x, y = pos.y, keepLevel = 0, shieldUntil = t + BeginnerShieldSeconds, lastSeen = t };
            w.castles.Add(c);
            return c;
        }

        private static (int x, int y) FreeSpot(WorldData w, int continent)
        {
            // M10c: a spot is free only if the whole 2x2 keep footprint is (keeps may have teleported onto the spiral)
            var occ = Occupancy(w);
            int room = (w.castles.Count + w.cap) / 4 + 8;
            for (int i = 0; i < room; i++)
            {
                var p = Continents.Spot(continent, i);
                if (occ.Check(WorldObjectKind.PlayerCastle, p.x, p.y) == "") return p;
            }
            var s = Continents.Spot(continent, 0);
            if (occ.Nearest(WorldObjectKind.PlayerCastle, s.x, s.y, 200, out int fx, out int fy)) return (fx, fy);
            return Position(w.castles.Count);
        }

        private static void RollWar(WorldData w, WorldData enemy, DateTimeOffset now)
        {
            var window = WarWindow.Evaluate(now);
            if (w.war.key != window.Key)
            {
                if (!string.IsNullOrEmpty(w.war.key) && (w.war.ourScore > 0 || w.war.theirScore > 0))
                    w.war.lastResult = (w.war.ourScore >= w.war.theirScore ? "Won" : "Lost") + " the last war against " + w.war.enemyStateName + ", " + w.war.ourScore + " to " + w.war.theirScore + ".";
                w.war.key = window.Key; w.war.ourScore = 0; w.war.theirScore = 0; w.war.log.Clear();
            }
            if (enemy != null) { w.war.enemyStateId = enemy.stateId; w.war.enemyStateName = enemy.stateName; }
        }

        /// <summary>Bot lords act in fixed ten-minute steps, seeded by the state and the step, so a replay gives the same world.</summary>
        private static WorldEffects BotTick(WorldData w, WorldData enemy, WorldActor actor, DateTimeOffset now)
        {
            var fx = new WorldEffects();
            long t = now.ToUnixTimeSeconds();
            if (w.lastBotTick <= 0) w.lastBotTick = t;
            long steps = (t - w.lastBotTick) / BotStepSeconds;
            if (steps <= 0) return fx;
            if (steps > 144) { w.lastBotTick = t - 144 * BotStepSeconds; steps = 144; }
            var me = w.Castle(actor.Id);
            for (long s = 0; s < steps; s++)
            {
                w.lastBotTick += BotStepSeconds;
                long at = w.lastBotTick;
                int seed = unchecked((int)Rng.HashString(w.stateId + ":" + at));
                BotKingdomChat(w, seed, at);
                foreach (var al in w.alliances)
                {
                    var bots = new List<WorldCastle>();
                    foreach (var id in al.members) { var c = w.Castle(id); if (c != null && c.bot) bots.Add(c); }
                    if (bots.Count == 0) continue;
                    int aSeed = seed ^ (int)Rng.HashString(al.id);
                    if (Rng.Unit(aSeed, 1) < 0.18)
                    {
                        var who = bots[(int)(Rng.Unit(aSeed, 2) * bots.Count) % bots.Count];
                        Say(al, who.id, who.lord, BotChat[(int)(Rng.Unit(aSeed, 3) * BotChat.Length) % BotChat.Length], at);
                    }
                    // bot allies answer help calls, one or two per step
                    foreach (var h in al.help)
                    {
                        int answers = 1 + (int)(Rng.Unit(aSeed, 4) * 2);
                        for (int k = 0; k < bots.Count && answers > 0 && h.helpers.Count < h.max; k++)
                        {
                            var b = bots[(k + (int)(Rng.Unit(aSeed, 5) * bots.Count)) % bots.Count];
                            if (b.id == h.fromId || h.helpers.Contains(b.id)) continue;
                            h.helpers.Add(b.id); answers--;
                        }
                    }
                    // now and then a bot ally garrisons a player's keep
                    if (me != null && al.id == me.allianceId && Rng.Unit(aSeed, 6) < 0.08)
                    {
                        int housed = 0;
                        foreach (var r in w.reinforcements) if (r.toId == me.id) housed += r.count;
                        int room = Reinforcements.Cap(me.keepLevel) - housed;
                        var b = bots[(int)(Rng.Unit(aSeed, 7) * bots.Count) % bots.Count];
                        int n = Math.Min(room, 6 + (int)(Rng.Unit(aSeed, 8) * 14));
                        bool already = false;
                        foreach (var r in w.reinforcements) if (r.toId == me.id && r.fromId == b.id) already = true;
                        if (n > 0 && !already)
                        {
                            string unit = new[] { "spearman", "swordsman", "archer" }[(int)(Rng.Unit(aSeed, 9) * 3) % 3];
                            int tier = Math.Max(1, Math.Min(6, 1 + b.keepLevel / 6));
                            var sent = new List<UnitCount> { new UnitCount { unitId = unit, tier = tier, count = n } };
                            w.reinforcements.Add(new Reinforcement { id = w.NextId("rf"), fromId = b.id, fromName = b.lord, toId = me.id, toName = me.lord, unitId = unit, tier = tier, count = n, at = at });
                            fx.Garrison.Add(new GarrisonChange { TargetId = me.id, FromId = b.id, FromName = b.lord, Troops = sent });
                            Say(al, b.id, b.lord, "Sent " + n + " " + Plural(unit, n) + " to hold your walls, " + me.lord + ".", at);
                        }
                    }
                }
                // bot castles fight the weekend war on both sides
                var window = WarWindow.Evaluate(DateTimeOffset.FromUnixTimeSeconds(at));
                if (window.Open && enemy != null && w.war.key == window.Key)
                {
                    bool oursFight = HasBots(w), theirsFight = HasBots(enemy);
                    if (oursFight && Rng.Unit(seed, 20) < 0.5)
                    {
                        int pts = 20 + (int)(Rng.Unit(seed, 21) * 90);
                        w.war.ourScore += pts;
                        if (Rng.Unit(seed, 22) < 0.4) Log(w.war, at, RandomBot(w, seed, 23) + " burned a keep in " + enemy.stateName + ".", pts, true);
                    }
                    if (theirsFight && Rng.Unit(seed, 24) < 0.5)
                    {
                        int pts = 20 + (int)(Rng.Unit(seed, 25) * 90);
                        w.war.theirScore += pts;
                        if (Rng.Unit(seed, 26) < 0.4) Log(w.war, at, RandomBot(enemy, seed, 27) + " of " + enemy.stateName + " raided our border.", pts, false);
                    }
                }
            }
            return fx;
        }

        private static bool HasBots(WorldData w)
        {
            foreach (var c in w.castles) if (c.bot) return true;
            return false;
        }

        private static string RandomBot(WorldData w, int seed, int index)
        {
            for (int k = 0; k < 8; k++)
            {
                var c = w.castles[(int)(Rng.Unit(seed, index + k) * w.castles.Count) % w.castles.Count];
                if (c.bot) return c.lord;
            }
            return "A border lord";
        }

        // ---------------- actions ----------------

        public static WorldEffects Apply(WorldData w, WorldData enemy, WorldActor actor, WorldRequest req, CityState city, DateTimeOffset now, int seed, out WorldResult result)
        {
            var fx = Sync(w, enemy, actor, now);
            var me = w.Castle(actor.Id);
            string action = req?.action ?? "";
            long t = now.ToUnixTimeSeconds();
            var al = w.AllianceById(me.allianceId);
            switch (action)
            {
                case "create_alliance":
                {
                    if (al != null) { result = WorldResult.Fail("in_alliance", "Leave your alliance first."); break; }
                    string name = Clean(req.name, 24), tag = Clean(req.tag, 4).ToUpperInvariant().Replace(" ", "");
                    if (name.Length < 3) { result = WorldResult.Fail("bad_name", "An alliance name needs 3 to 24 letters."); break; }
                    if (tag.Length < 2) { result = WorldResult.Fail("bad_tag", "A tag needs 2 to 4 letters."); break; }
                    bool taken = false;
                    foreach (var a in w.alliances) if (string.Equals(a.tag, tag, StringComparison.OrdinalIgnoreCase) || string.Equals(a.name, name, StringComparison.OrdinalIgnoreCase)) taken = true;
                    if (taken) { result = WorldResult.Fail("taken", "That name or tag is already flown in this state."); break; }
                    var cost = ResourceBag.Of((ResourceId.Gold, AllianceGold));
                    if (city != null && !city.Resources.CanAfford(cost)) { result = WorldResult.Fail(RuleCodes.CannotAfford, "Founding an alliance costs " + AllianceGold + " gold."); break; }
                    var made = new Alliance { id = w.NextId(w.stateId + "-a"), name = name, tag = tag, motto = "Founded by " + actor.Name + ".", leaderId = actor.Id, createdAt = t };
                    made.members.Add(actor.Id);
                    w.alliances.Add(made);
                    me.allianceId = made.id;
                    Say(made, "", "", actor.Name + " founded " + name + " [" + tag + "].", t, true);
                    fx.Spent = fx.Spent.Add(cost);
                    result = WorldResult.Done(name + " [" + tag + "] is founded.");
                    break;
                }
                case "join_alliance":
                {
                    if (al != null) { result = WorldResult.Fail("in_alliance", "Leave your alliance first."); break; }
                    var target = w.AllianceById(req.allianceId);
                    if (target == null) { result = WorldResult.Fail(RuleCodes.NotFound, "No such alliance in this state."); break; }
                    if (target.members.Count >= AllianceMembers) { result = WorldResult.Fail("full", "That alliance has " + AllianceMembers + " members already."); break; }
                    target.members.Add(actor.Id);
                    me.allianceId = target.id;
                    Say(target, "", "", actor.Name + " joined the alliance.", t, true);
                    result = WorldResult.Done("You ride under the banner of " + target.name + ".");
                    break;
                }
                case "leave_alliance":
                {
                    if (al == null) { result = WorldResult.Fail("no_alliance", "You are not in an alliance."); break; }
                    al.members.Remove(actor.Id);
                    me.allianceId = "";
                    al.help.RemoveAll(h => h.fromId == actor.Id);
                    Say(al, "", "", actor.Name + " left the alliance.", t, true);
                    if (al.leaderId == actor.Id) al.leaderId = al.members.Count > 0 ? al.members[0] : "";
                    if (al.members.Count == 0 && !al.bot) w.alliances.Remove(al);
                    // soldiers lent inside the alliance come home
                    foreach (var r in w.reinforcements) if (r.fromId == actor.Id || r.toId == actor.Id) r.returning = true;
                    result = WorldResult.Done("You left " + al.name + ". Lent soldiers are marching home.");
                    break;
                }
                case "chat":
                    result = Chat(w, al, me, actor, req, t);
                    break;
                case "request_help":
                {
                    if (al == null) { result = WorldResult.Fail("no_alliance", "Join an alliance to ask for help."); break; }
                    string kind = req.kind == "research" ? "research" : "build";
                    bool live = kind == "build" ? actor.Building : actor.Researching;
                    if (!live) { result = WorldResult.Fail("nothing_running", kind == "build" ? "Nothing is being built." : "Nothing is being studied."); break; }
                    bool open = false;
                    foreach (var h in al.help) if (h.fromId == actor.Id && h.kind == kind) open = true;
                    if (open) { result = WorldResult.Fail("already_asked", "Your call for help is already posted."); break; }
                    al.help.Add(new HelpRequest { id = w.NextId("help"), fromId = actor.Id, fromName = actor.Name, kind = kind, label = kind == "build" ? actor.BuildingLabel : actor.ResearchLabel, max = HelpMax, secondsEach = HelpSeconds, createdAt = t });
                    result = WorldResult.Done("Your allies can now help. Each help takes " + HelpSeconds / 60 + " minutes off the timer.");
                    break;
                }
                case "help":
                case "help_all":
                {
                    if (al == null) { result = WorldResult.Fail("no_alliance", "Join an alliance to help."); break; }
                    int n = 0;
                    foreach (var h in al.help)
                    {
                        if (action == "help" && h.id != req.requestId) continue;
                        if (h.fromId == actor.Id || h.helpers.Contains(actor.Id) || h.helpers.Count >= h.max) continue;
                        h.helpers.Add(actor.Id); n++;
                    }
                    result = n > 0 ? WorldResult.Done("You helped " + n + " ally timer" + (n > 1 ? "s" : "") + ".") : WorldResult.Fail("nothing_to_help", "Nothing to help right now.");
                    break;
                }
                case "reinforce":
                {
                    if (al == null) { result = WorldResult.Fail("no_alliance", "Only allies can be reinforced."); break; }
                    var target = w.Castle(req.targetId);
                    if (target == null || target.allianceId != al.id || target.id == actor.Id) { result = WorldResult.Fail("not_ally", "Pick an ally's keep."); break; }
                    var troops = Positive(req.troops);
                    int sending = Total(troops);
                    if (sending <= 0) { result = WorldResult.Fail("bad_request", "Send at least one soldier."); break; }
                    if (!Has(actor.Home, troops)) { result = WorldResult.Fail("insufficient_troops", "Not that many soldiers are at home."); break; }
                    int housed = 0;
                    foreach (var r in w.reinforcements) if (r.toId == target.id && !r.returning) housed += r.count;
                    int room = Reinforcements.Cap(target.keepLevel) - housed;
                    if (sending > room) { result = WorldResult.Fail("garrison_full", target.lord + "'s keep can house " + Math.Max(0, room) + " more allied soldiers."); break; }
                    foreach (var tr in troops)
                        w.reinforcements.Add(new Reinforcement { id = w.NextId("rf"), fromId = actor.Id, fromName = actor.Name, toId = target.id, toName = target.lord, unitId = tr.unitId, tier = tr.tier, count = tr.count, at = t });
                    fx.TroopsOut.AddRange(troops);
                    if (!target.bot) fx.Garrison.Add(new GarrisonChange { TargetId = target.id, FromId = actor.Id, FromName = actor.Name, Troops = Copy(troops) });
                    Say(al, "", "", actor.Name + " sent " + sending + " soldiers to " + target.lord + ".", t, true);
                    result = WorldResult.Done(sending + " soldiers march to " + target.lord + "'s walls.");
                    break;
                }
                case "recall_reinforcement":
                {
                    var back = new List<UnitCount>();
                    string toId = "";
                    for (int i = w.reinforcements.Count - 1; i >= 0; i--)
                    {
                        var r = w.reinforcements[i];
                        if (r.fromId != actor.Id) continue;
                        if (r.id != req.reinforcementId && r.toId != req.targetId) continue;
                        back.Add(new UnitCount { unitId = r.unitId, tier = r.tier, count = r.count });
                        toId = r.toId;
                        w.reinforcements.RemoveAt(i);
                    }
                    if (back.Count == 0) { result = WorldResult.Fail(RuleCodes.NotFound, "None of your soldiers are there."); break; }
                    fx.TroopsBack.AddRange(back);
                    var host = w.Castle(toId);
                    if (host != null && !host.bot) fx.Garrison.Add(new GarrisonChange { TargetId = toId, FromId = actor.Id, Remove = true });
                    result = WorldResult.Done(Total(back) + " soldiers are home again.");
                    break;
                }
                case "attack":
                    result = Attack(w, enemy, actor, req, now, seed, fx);
                    // the beginner shield is for building up, not for raiding from behind
                    if (result.Ok && me.shieldUntil > t) { me.shieldUntil = 0; result.Message += " Your beginner shield is down."; }
                    break;
                case "gather":
                    result = StartGather(w, actor, req, t, fx);
                    break;
                case "teleport":
                    result = Teleport(w, me, req, t);
                    break;
                case "recall_gather":
                    result = RecallGather(w, actor, req, t);
                    break;
                // M12: scouting, rallies, recall of any column, and alliance territory
                case "scout":
                    result = Scout(w, enemy, actor, req, city, t, fx);
                    break;
                case "start_rally":
                    result = StartRally(w, enemy, actor, req, now, fx);
                    break;
                case "join_rally":
                    result = JoinRally(w, actor, req, t, fx);
                    break;
                case "recall_march":
                    result = Recall(w, actor, req, t, fx);
                    break;
                case "build_structure":
                    result = BuildStructure(w, actor, req, city, t, fx);
                    break;
                case "demolish_structure":
                    result = Demolish(w, actor, req, t);
                    break;
                // M13: mail, timed events and chat moderation
                case "mail_read":
                case "mail_claim":
                case "mail_delete":
                    result = MailAction(w, actor, req, fx, action);
                    break;
                case "alliance_mail":
                    result = AllianceMail(w, al, me, actor, req, t);
                    break;
                case "event_claim":
                    result = ClaimEventTier(w, actor, req, t, fx);
                    break;
                case "mute":
                case "unmute":
                case "report_chat":
                    result = Moderate(w, me, actor, req, t, action);
                    break;
                default:
                    result = WorldResult.Fail("bad_request", "Unknown world action '" + action + "'.");
                    break;
            }
            return fx;
        }

        private static WorldResult Attack(WorldData w, WorldData enemy, WorldActor actor, WorldRequest req, DateTimeOffset now, int seed, WorldEffects fx)
        {
            if (enemy == null) return WorldResult.Fail("no_enemy", "This state has no war partner.");
            var target = enemy.Castle(req.targetId);
            if (target == null) return WorldResult.Fail(RuleCodes.NotFound, "That keep is not in " + enemy.stateName + ".");
            var ruling = WarWindow.Judge(w.stateId, enemy.stateId, now);
            if (!ruling.Allowed) return WorldResult.Fail("war_closed", ruling.Reason);
            long t = now.ToUnixTimeSeconds();
            if (target.shieldUntil > t) return WorldResult.Fail("shielded", target.lord + "'s keep is still smoking. Its shield lifts in " + ((target.shieldUntil - t) / 60 + 1) + " minutes.");
            var troops = Positive(req.troops);
            if (Total(troops) <= 0) return WorldResult.Fail("bad_request", "Pick soldiers for the raid.");
            if (!Has(actor.Home, troops)) return WorldResult.Fail("insufficient_troops", "Not that many soldiers are at home.");
            fx.TroopsOut.AddRange(troops);
            var raid = new Raid
            {
                id = w.NextId("raid"), fromId = actor.Id, fromName = actor.Name, targetId = target.id, targetName = target.name,
                troops = Copy(troops), departsAt = t, arrivesAt = t + RaidMarchSeconds
            };
            w.raids.Add(raid);
            return WorldResult.Done(Total(troops) + " soldiers march on " + target.name + ". They reach it in " + (RaidMarchSeconds / 60) + " minutes.");
        }

        /// <summary>Raids of this lord whose column has arrived fight now, with the real battle resolver.
        /// A target shielded by an earlier raid, or a war window that closed on the way, sends the column home unfought.</summary>
        private static WorldEffects LandRaids(WorldData w, WorldData enemy, WorldActor actor, DateTimeOffset now)
        {
            var fx = new WorldEffects();
            long t = now.ToUnixTimeSeconds();
            var due = w.raids.FindAll(r => r.fromId == actor.Id && r.arrivesAt <= t);
            due.Sort((a, b) => a.arrivesAt.CompareTo(b.arrivesAt));
            foreach (var raid in due)
            {
                w.raids.Remove(raid);
                var target = enemy?.Castle(raid.targetId);
                var at = DateTimeOffset.FromUnixTimeSeconds(raid.arrivesAt);
                string why = target == null ? "the keep is gone from the map"
                    : !WarWindow.Judge(w.stateId, enemy.stateId, at).Allowed ? "the war window closed before they arrived"
                    : target.shieldUntil > raid.arrivesAt ? target.name + " was already burned and shielded" : null;
                var me = w.Castle(actor.Id);
                int back = (int)Math.Max(1, raid.arrivesAt - raid.departsAt);
                if (why != null)
                {
                    // M12: the column walks home (it used to be home at once)
                    Homeward(w, actor.Id, actor.Name, false, "raid", "enemy", raid.targetId, raid.targetName, me.x, me.y, me.x, me.y, raid.troops, null, raid.arrivesAt, back, why);
                    Log(w.war, raid.arrivesAt, actor.Name + "'s column turned back: " + why + ".", 0, true);
                    continue;
                }
                var fought = new WorldEffects();
                Fight(w, enemy, actor, raid, target, fought);
                // survivors and loot come home on the road back; the battle and the defenders' losses stand now
                Homeward(w, actor.Id, actor.Name, false, "raid", "enemy", raid.targetId, raid.targetName, me.x, me.y, me.x, me.y, fought.TroopsBack, Lines(fought.Granted), raid.arrivesAt, back,
                    fought.Battle != null && fought.Battle.Winner == "attacker" ? "victory" : "defeat");
                fought.TroopsBack.Clear(); fought.Granted = new ResourceBag();
                fx.Merge(fought);
            }
            return fx;
        }

        private static void Fight(WorldData w, WorldData enemy, WorldActor actor, Raid raid, WorldCastle target, WorldEffects fx)
        {
            long t = raid.arrivesAt;
            var attackers = new List<ArmyStack>();
            foreach (var tr in raid.troops) attackers.Add(new ArmyStack { UnitId = tr.unitId, Tier = tr.tier, Count = tr.count });
            var defenders = new List<ArmyStack>();
            foreach (var d in target.defense) if (d.count > 0) defenders.Add(new ArmyStack { UnitId = d.unitId, Tier = d.tier, Count = d.count });
            int seed = unchecked((int)Rng.HashString(raid.id + ":" + raid.targetId));
            // t75u: the fight is on the target's continent (snow = mountains, desert = hills, marsh = swamp, jungle = forest)
            var report = BattleResolver.Resolve(attackers, defenders, Continents.Battlefield(Continents.At(target.x, target.y)), actor.Commander, seed, actor.Mods, null);
            foreach (var line in report.Attacker) if (line.Remaining > 0) fx.TroopsBack.Add(new UnitCount { unitId = line.UnitId, tier = line.Tier, count = line.Remaining });
            var lost = new List<UnitCount>();
            int killed = 0;
            foreach (var line in report.Defender)
            {
                if (line.Lost <= 0) continue;
                lost.Add(new UnitCount { unitId = line.UnitId, tier = line.Tier, count = line.Lost });
                killed += line.Lost * line.Tier;
            }
            foreach (var l in lost) Merge(target.defense, l.unitId, l.tier, -l.count);
            target.defense.RemoveAll(d => d.count <= 0);
            target.power = Power(target.defense, target.keepLevel);
            if (!target.bot && lost.Count > 0) fx.DefenderLosses.Add(new DefenderLoss { TargetId = target.id, Lost = lost });
            bool won = report.Winner == "attacker";
            int points = killed * 3 + (won ? 50 + target.keepLevel * 10 : 0);
            w.war.ourScore += points;
            enemy.war.theirScore += points;
            if (won)
            {
                target.shieldUntil = t + ShieldSeconds;
                fx.Granted = fx.Granted.Add(ResourceBag.Of((ResourceId.Ore, 60 + target.keepLevel * 20), (ResourceId.Food, 80 + target.keepLevel * 25), (ResourceId.Stone, 40 + target.keepLevel * 15)));
            }
            Log(w.war, t, actor.Name + (won ? " burned " : " was thrown back from ") + target.name + " (" + enemy.stateName + ").", points, true);
            Log(enemy.war, t, actor.Name + " of " + w.stateName + (won ? " burned " : " was thrown back from ") + target.name + ".", points, false);
            var title = (won ? "War victory at " : "War defeat at ") + target.name;
            // M13: kills for the rankings and the event, and a letter to both lords
            Kills(w, actor.Id, killed, t);
            int ownLost = 0; foreach (var line in report.Attacker) ownLost += line.Lost;
            BattleMail(w, actor.Id, title, report, killed, ownLost, won ? "ore, food and stone" : "", t);
            if (!target.bot) Mail(enemy, target.id, "battle", "Watch captain", "Raid on " + target.name,
                actor.Name + " of " + w.stateName + (won ? " burned your keep" : " was thrown back from your walls") + ". You lost " + Total(lost) + " soldiers.", t);
            fx.Battle = report;
            fx.BattleTitle = title;
            fx.Battles.Add(new WorldBattle { Report = report, Title = title });
            fx.EnemyChanged = true;
        }

        /// <summary>Bot keeps regrow lost soldiers toward their full garrison in 15-minute steps.</summary>
        public static void Recover(WorldData w, long t)
        {
            if (w.lastRecover <= 0) { w.lastRecover = t; return; }
            long steps = (t - w.lastRecover) / RecoverStepSeconds;
            if (steps <= 0) return;
            w.lastRecover += steps * RecoverStepSeconds;
            foreach (var c in w.castles)
            {
                if (!c.bot || c.full.Count == 0) continue;
                int missing = 0, total = 0;
                foreach (var f in c.full)
                {
                    total += f.count;
                    var cur = c.defense.Find(d => d.unitId == f.unitId && d.tier == f.tier);
                    missing += Math.Max(0, f.count - (cur != null ? cur.count : 0));
                }
                if (missing == 0) { c.regrow = 0; continue; }
                c.regrow += total * RecoverPerStep * steps;
                int add = (int)Math.Min(missing, Math.Floor(c.regrow));
                c.regrow -= add;
                // one soldier at a time to the stack furthest below its full strength
                for (int n = 0; n < add; n++)
                {
                    UnitCount pick = null; double worst = 1.0;
                    foreach (var f in c.full)
                    {
                        var cur = c.defense.Find(d => d.unitId == f.unitId && d.tier == f.tier);
                        double ratio = f.count == 0 ? 1.0 : (cur != null ? cur.count : 0) / (double)f.count;
                        if (ratio < worst) { worst = ratio; pick = f; }
                    }
                    if (pick == null) break;
                    Merge(c.defense, pick.unitId, pick.tier, 1);
                }
                if (add > 0) c.power = Power(c.defense, c.keepLevel);
            }
        }

        public static string Plural(string unitId, int count)
        {
            if (count == 1) return unitId;
            return unitId.EndsWith("man") ? unitId.Substring(0, unitId.Length - 3) + "men" : unitId + "s";
        }

        /// <summary>Hours between two moves of the same keep.</summary>
        public const int TeleportCooldownSeconds = 3600;

        /// <summary>
        /// M10c: moves the lord's keep to a tile (server-authoritative). Only the logical 2x2 footprint is checked
        /// against terrain, the state edge and every other footprint; columns must be home first.
        /// </summary>
        private static WorldResult Teleport(WorldData w, WorldCastle me, WorldRequest req, long t)
        {
            if (req.x < 0 || req.y < 0) return WorldResult.Fail("bad_request", "Pick a tile to move to.");
            foreach (var g in w.gathers) if (g.ownerId == me.id) return WorldResult.Fail("columns_out", "Bring your gather columns home first.");
            foreach (var r in w.raids) if (r.fromId == me.id) return WorldResult.Fail("columns_out", "Wait for your raid to come home.");
            foreach (var m in w.marches) if (m.ownerId == me.id) return WorldResult.Fail("columns_out", "Wait for your columns and scouts to come home.");
            foreach (var r in w.rallies) if (r.seats.Exists(s => s.ownerId == me.id)) return WorldResult.Fail("columns_out", "Your soldiers are in a rally.");
            if (me.teleportAt > 0 && t - me.teleportAt < TeleportCooldownSeconds) return WorldResult.Fail("cooldown", "Your keep moved recently. Try again in " + ((TeleportCooldownSeconds - (t - me.teleportAt)) / 60 + 1) + " min.");
            var occ = Occupancy(w);
            string why = occ.Move(me.id, req.x, req.y);
            if (why == "occupied") return WorldResult.Fail("occupied", "Those tiles are taken. A keep needs 2x2 free tiles.");
            if (why == "terrain") return WorldResult.Fail("terrain", "A keep cannot stand on open water.");
            if (why == "out_of_bounds") return WorldResult.Fail("out_of_bounds", "That is off the edge of the state.");
            if (why.Length > 0) return WorldResult.Fail(why, "The keep cannot move there.");
            // M12: another alliance's territory is closed to your keep (every tile of the 2x2 footprint is checked)
            for (int dx = 0; dx < 2; dx++)
                for (int dy = 0; dy < 2; dy++)
                {
                    var held = TerritoryAt(w, req.x + dx, req.y + dy, t);
                    if (held != null && held.allianceId != me.allianceId) { occ.Move(me.id, me.x, me.y); return WorldResult.Fail("territory", "That ground is held by " + held.name + "."); }
                }
            me.x = req.x; me.y = req.y; me.teleportAt = t;
            return WorldResult.Done("Your keep now stands at " + WorldGrid.FormatCoords(me.x, me.y) + ".");
        }

        // ---------------- view ----------------

        /// <summary>Chunks streamed round the focus tile: radius 1 = 3x3 chunks of 32 tiles (96 x 96 tiles).</summary>
        public const int ViewChunkRadius = 1;

        public static WorldView View(WorldData w, WorldData enemy, WorldActor actor, DateTimeOffset now) => View(w, enemy, actor, now, -1, -1);

        /// <summary>The state map round a focus tile (M10c chunk streaming); the focus defaults to the lord's keep.</summary>
        public static WorldView View(WorldData w, WorldData enemy, WorldActor actor, DateTimeOffset now, int focusX, int focusY)
        {
            w.Normalise();
            var me = w.Castle(actor.Id);
            var v = new WorldView
            {
                serverNow = now.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture), stateId = w.stateId, stateName = w.stateName, sequence = w.sequence,
                castleCount = w.castles.Count, cap = w.cap, allianceGold = AllianceGold
            };
            v.home.AddRange(Copy(actor.Home));
            if (me == null) return v;
            var al = w.AllianceById(me.allianceId);
            v.you = Castle(me, me, al, w, false, now);
            v.mapSize = MapSize;
            foreach (var id in Continents.All)
            {
                int keeps = 0, lords = 0;
                foreach (var c in w.castles) if (Continents.At(c.x, c.y) == id) { keeps++; if (!c.bot) lords++; }
                var centre = Continents.Centre(Continents.Index(id));
                v.continents.Add(new ContinentView { id = id, name = Continents.Name(id), blurb = Continents.Blurb(id), keeps = keeps, players = lords, x = centre.x, y = centre.y, yours = Continents.At(me.x, me.y) == id });
            }
            // M10c: stream the chunks round the focus; every object there comes with its logical tile footprint
            if (focusX < 0 || focusY < 0 || focusX >= MapSize || focusY >= MapSize) { focusX = me.x; focusY = me.y; }
            v.focusX = focusX; v.focusY = focusY; v.chunkTiles = WorldGrid.ChunkTiles; v.tileMeters = WorldGrid.TileMeters;
            var chunks = WorldGrid.ChunksAround(focusX, focusY, ViewChunkRadius);
            foreach (var ch in chunks) v.chunks.Add(ch.cx + "," + ch.cy);
            var occ = Occupancy(w);
            var inChunks = new HashSet<string>();
            foreach (var e in occ.InChunks(chunks))
            {
                inChunks.Add(e.Id);
                v.objects.Add(new MapObjectView { id = e.Id, kind = e.Kind.ToString(), x = e.Rect.X, y = e.Rect.Y, w = e.Rect.W, h = e.Rect.H });
            }
            var focus = new WorldCastle { x = focusX, y = focusY };
            var near = new List<WorldCastle>(w.castles);
            near.Sort((a, b) => Dist(a, focus).CompareTo(Dist(b, focus)));
            for (int i = 0; i < near.Count; i++)
                if (i < 72 || inChunks.Contains(near[i].id)) v.nearby.Add(Castle(near[i], me, al, w, false, now));
            if (!v.nearby.Exists(c => c.id == me.id)) v.nearby.Add(Castle(me, me, al, w, false, now));
            v.inAlliance = al != null;
            if (al != null)
            {
                v.alliance = Summary(al, w);
                foreach (var id in al.members)
                {
                    var c = w.Castle(id);
                    if (c == null) continue;
                    int sent = 0, housed = 0;
                    foreach (var r in w.reinforcements)
                    {
                        if (r.toId != id || r.returning) continue;
                        housed += r.count;
                        if (r.fromId == actor.Id) sent += r.count;
                    }
                    v.members.Add(new MemberView { id = c.id, name = c.lord, power = c.power, keepLevel = c.keepLevel, leader = al.leaderId == c.id, bot = c.bot, you = c.id == actor.Id, sentByYou = sent, room = Math.Max(0, Reinforcements.Cap(c.keepLevel) - housed) });
                }
                v.members.Sort((a, b) => b.power.CompareTo(a.power));
                int from = Math.Max(0, al.chat.Count - 40);
                for (int i = from; i < al.chat.Count; i++) v.chat.Add(al.chat[i]);
                foreach (var h in al.help)
                    v.help.Add(new HelpView { id = h.id, fromName = h.fromName, kind = h.kind, label = h.label, helps = h.helpers.Count, max = h.max, mine = h.fromId == actor.Id, canHelp = h.fromId != actor.Id && !h.helpers.Contains(actor.Id) && h.helpers.Count < h.max, secondsEach = h.secondsEach });
            }
            foreach (var a in w.alliances) v.alliances.Add(Summary(a, w));
            v.alliances.Sort((a, b) => b.power.CompareTo(a.power));
            foreach (var r in w.reinforcements)
                if (r.fromId == actor.Id && !r.returning) v.sent.Add(new ReinforcementView { id = r.id, toId = r.toId, toName = r.toName, unitId = r.unitId, tier = r.tier, count = r.count });

            var window = WarWindow.Evaluate(now);
            v.war = new WarView
            {
                open = window.Open, startsAt = window.StartsAt.ToString("o", CultureInfo.InvariantCulture), endsAt = window.EndsAt.ToString("o", CultureInfo.InvariantCulture),
                key = window.Key, enemyStateId = enemy?.stateId ?? "", enemyStateName = enemy?.stateName ?? "", ourScore = w.war.ourScore, theirScore = w.war.theirScore, lastResult = w.war.lastResult ?? ""
            };
            v.war.marchSeconds = RaidMarchSeconds;
            foreach (var r in w.raids)
                if (r.fromId == actor.Id) v.war.marching.Add(new RaidView { id = r.id, targetId = r.targetId, targetName = r.targetName, count = Total(r.troops), departsAt = r.departsAt, arrivesAt = r.arrivesAt, troops = Copy(r.troops) });
            ViewGathers(v, w, actor, me, now.ToUnixTimeSeconds());
            ViewWar(v, w, actor, me, al, now.ToUnixTimeSeconds(), chunks);
            v.chatUnlockLevel = ChatUnlockKeep; v.chatMaxLength = ChatMaxLength; v.chatUnlocked = actor.KeepLevel >= ChatUnlockKeep;
            for (int i = Math.Max(0, w.kingdomChat.Count - 50); i < w.kingdomChat.Count; i++) v.kingdomChat.Add(w.kingdomChat[i]);
            var myDms = new List<ChatLine>();
            foreach (var l in w.dms) if (l.fromId == actor.Id || l.toId == actor.Id) myDms.Add(l);
            for (int i = Math.Max(0, myDms.Count - 120); i < myDms.Count; i++) v.privateChat.Add(myDms[i]);
            ViewSocial(v, w, actor, me, al, now.ToUnixTimeSeconds());
            int fromLog = Math.Max(0, w.war.log.Count - 25);
            for (int i = w.war.log.Count - 1; i >= fromLog; i--) v.war.log.Add(w.war.log[i]);
            if (enemy != null)
            {
                enemy.Normalise();
                var targets = new List<WorldCastle>(enemy.castles);
                int mine = Math.Max(1, me.power);
                targets.Sort((a, b) => Math.Abs(a.power - mine).CompareTo(Math.Abs(b.power - mine)));
                for (int i = 0; i < targets.Count && i < 24; i++) v.war.targets.Add(Castle(targets[i], me, null, enemy, true, now));
            }
            return v;
        }

        private static CastleView Castle(WorldCastle c, WorldCastle me, Alliance mine, WorldData w, bool enemy, DateTimeOffset now)
        {
            var al = w.AllianceById(c.allianceId);
            int defenders = 0;
            foreach (var d in c.defense) defenders += d.count;
            return new CastleView
            {
                id = c.id, lord = c.lord, name = c.name, x = c.x, y = c.y, keepLevel = c.keepLevel, power = c.power, allianceId = c.allianceId ?? "",
                allianceTag = al?.tag ?? "", bot = c.bot, you = c.id == me.id, ally = mine != null && c.allianceId == mine.id && c.id != me.id, enemy = enemy,
                shielded = c.shieldUntil > now.ToUnixTimeSeconds(), distance = enemy ? 0 : (int)Math.Round(Math.Sqrt(Dist(c, me))), defenders = defenders,
                continent = Continents.At(c.x, c.y)
            };
        }

        private static AllianceSummary Summary(Alliance a, WorldData w)
        {
            int power = 0;
            foreach (var id in a.members) { var c = w.Castle(id); if (c != null) power += c.power; }
            var leader = w.Castle(a.leaderId);
            return new AllianceSummary { id = a.id, name = a.name, tag = a.tag, motto = a.motto, members = a.members.Count, power = power, leader = leader?.lord ?? "", bot = a.bot, open = a.members.Count < AllianceMembers };
        }

        // ---------------- helpers ----------------

        // ---------------- chat (t74u): Kingdom, Alliance and Private ----------------

        private static WorldResult Chat(WorldData w, Alliance al, WorldCastle me, WorldActor actor, WorldRequest req, long t)
        {
            string kind = req.kind == "kingdom" || req.kind == "private" ? req.kind : "alliance";
            if (actor.KeepLevel < ChatUnlockKeep) return WorldResult.Fail("chat_locked", "Chat opens at keep level " + ChatUnlockKeep + ". Your keep is level " + actor.KeepLevel + ".");
            if (me != null && me.silencedUntil > t) return WorldResult.Fail("silenced", "You are silenced for " + ((me.silencedUntil - t) / 60 + 1) + " more minutes after reports from other lords.");
            string raw = (req.text ?? "").Trim();
            if (raw.Length > ChatMaxLength) return WorldResult.Fail("too_long", "Keep it under " + ChatMaxLength + " characters (" + raw.Length + ").");
            string text = ChatFilter.Mask(Clean(raw, ChatMaxLength));
            if (text.Length == 0) return WorldResult.Fail("bad_request", "Write something first.");
            string limited = RateLimited(w, al, actor.Id, t);
            if (limited != null) return WorldResult.Fail("rate_limited", limited);
            switch (kind)
            {
                case "kingdom":
                    w.kingdomChat.Add(new ChatLine { at = t, fromId = actor.Id, fromName = actor.Name, text = text });
                    if (w.kingdomChat.Count > KingdomChatKeep) w.kingdomChat.RemoveRange(0, w.kingdomChat.Count - KingdomChatKeep);
                    return WorldResult.Done();
                case "private":
                {
                    var to = w.Castle(req.targetId);
                    if (to == null || to.id == actor.Id) return WorldResult.Fail(RuleCodes.NotFound, "Pick another lord of this state.");
                    w.dms.Add(new ChatLine { at = t, fromId = actor.Id, fromName = actor.Name, toId = to.id, toName = to.lord, text = text });
                    TrimDms(w, actor.Id, to.id);
                    return WorldResult.Done("Sent to " + to.lord + ".");
                }
                default:
                    if (al == null) return WorldResult.Fail("no_alliance", "Join an alliance to use its chat.");
                    Say(al, actor.Id, actor.Name, text, t);
                    return WorldResult.Done();
            }
        }

        /// <summary>Null when the lord may speak; otherwise why not. Counts lines in every channel the lord can write to.</summary>
        public static string RateLimited(WorldData w, Alliance al, string id, long t)
        {
            long last = 0; int burst = 0;
            void Count(List<ChatLine> lines)
            {
                if (lines == null) return;
                for (int i = lines.Count - 1; i >= 0; i--)
                {
                    var l = lines[i];
                    if (t - l.at > ChatBurstWindow) break;
                    if (l.fromId != id || l.system) continue;
                    burst++;
                    if (l.at > last) last = l.at;
                }
            }
            Count(w.kingdomChat); Count(w.dms); if (al != null) Count(al.chat);
            if (last > 0 && t - last < ChatGapSeconds) return "Slow down: one message every " + ChatGapSeconds + " seconds.";
            if (burst >= ChatBurst) return "Slow down: at most " + ChatBurst + " messages in " + ChatBurstWindow + " seconds.";
            return null;
        }

        private static void TrimDms(WorldData w, string a, string b)
        {
            int pair = 0;
            for (int i = w.dms.Count - 1; i >= 0; i--)
            {
                var l = w.dms[i];
                bool match = (l.fromId == a && l.toId == b) || (l.fromId == b && l.toId == a);
                if (!match) continue;
                if (++pair > DmPerPairKeep) w.dms.RemoveAt(i);
            }
            if (w.dms.Count > DmKeep) w.dms.RemoveRange(0, w.dms.Count - DmKeep);
        }

        /// <summary>Bot lords now and then talk in the Kingdom channel and answer private words sent to them.</summary>
        private static void BotKingdomChat(WorldData w, int seed, long at)
        {
            if (w.castles.Count == 0) return;
            if (Rng.Unit(seed, 71) < 0.3)
            {
                var who = w.castles[(int)(Rng.Unit(seed, 72) * w.castles.Count) % w.castles.Count];
                if (who.bot)
                {
                    w.kingdomChat.Add(new ChatLine { at = at, fromId = who.id, fromName = who.lord, text = KingdomBotChat[(int)(Rng.Unit(seed, 73) * KingdomBotChat.Length) % KingdomBotChat.Length] });
                    if (w.kingdomChat.Count > KingdomChatKeep) w.kingdomChat.RemoveRange(0, w.kingdomChat.Count - KingdomChatKeep);
                }
            }
            var replies = new List<ChatLine>();
            foreach (var l in w.dms)
            {
                if (l.answered || l.at > at) continue;
                var to = w.Castle(l.toId);
                if (to == null || !to.bot) continue;
                l.answered = true;
                // one answer per sender per step, so a burst of words gets one reply
                if (replies.Exists(r => r.toId == l.fromId && r.fromId == to.id)) continue;
                replies.Add(new ChatLine { at = at, fromId = to.id, fromName = to.lord, toId = l.fromId, toName = l.fromName, text = BotDmReplies[(int)(Rng.Unit(seed, 74 + replies.Count) * BotDmReplies.Length) % BotDmReplies.Length], answered = true });
            }
            foreach (var r in replies) { w.dms.Add(r); TrimDms(w, r.fromId, r.toId); }
        }

        private static void Say(Alliance al, string fromId, string fromName, string text, long at, bool system = false)
        {
            al.chat.Add(new ChatLine { at = at, fromId = fromId, fromName = fromName, text = text, system = system });
            if (al.chat.Count > ChatKeep) al.chat.RemoveRange(0, al.chat.Count - ChatKeep);
        }

        private static void Log(WarScore war, long at, string text, int points, bool ours)
        {
            war.log.Add(new WarEntry { at = at, text = text, points = points, ours = ours });
            if (war.log.Count > 80) war.log.RemoveRange(0, war.log.Count - 80);
        }

        private static long Dist(WorldCastle a, WorldCastle b) => (long)(a.x - b.x) * (a.x - b.x) + (long)(a.y - b.y) * (a.y - b.y);

        public static string Clean(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (char ch in s.Trim())
            {
                if (char.IsControl(ch) || ch == '<' || ch == '>') continue;
                sb.Append(ch);
                if (sb.Length >= max) break;
            }
            return sb.ToString().Trim();
        }

        private static List<UnitCount> Positive(List<UnitCount> troops)
        {
            var list = new List<UnitCount>();
            if (troops == null) return list;
            foreach (var t in troops)
            {
                if (t == null || t.count <= 0 || !UnitCatalog.TryGet(t.unitId ?? "", out _)) continue;
                bool merged = false;
                foreach (var l in list) if (l.unitId == t.unitId && l.tier == t.tier) { l.count += t.count; merged = true; }
                if (!merged) list.Add(new UnitCount { unitId = t.unitId, tier = Math.Max(1, t.tier), count = t.count });
            }
            return list;
        }

        public static int Total(List<UnitCount> troops)
        {
            int n = 0;
            if (troops != null) foreach (var t in troops) n += Math.Max(0, t.count);
            return n;
        }

        private static bool Has(List<UnitCount> home, List<UnitCount> want)
        {
            foreach (var w in want)
            {
                int have = 0;
                foreach (var h in home) if (h.unitId == w.unitId && h.tier == w.tier) have += h.count;
                if (have < w.count) return false;
            }
            return true;
        }

        private static void Merge(List<UnitCount> list, string unitId, int tier, int count)
        {
            foreach (var l in list) if (l.unitId == unitId && l.tier == tier) { l.count += count; return; }
            if (count > 0) list.Add(new UnitCount { unitId = unitId, tier = tier, count = count });
        }

        public static List<UnitCount> Copy(List<UnitCount> troops)
        {
            var list = new List<UnitCount>();
            if (troops != null) foreach (var t in troops) if (t.count > 0) list.Add(new UnitCount { unitId = t.unitId, tier = t.tier, count = t.count });
            return list;
        }

        /// <summary>Adds allied soldiers to a host's Progress without the cap check; the cap was checked against the world record.</summary>
        public static void House(Progress host, GarrisonChange change, DateTimeOffset now)
        {
            host.Normalise();
            if (change.Remove) { host.garrison.RemoveAll(g => g.fromId == change.FromId); return; }
            foreach (var t in change.Troops)
            {
                bool merged = false;
                foreach (var g in host.garrison)
                    if (g.fromId == change.FromId && g.unitId == t.unitId && g.tier == t.tier) { g.count += t.count; merged = true; }
                if (!merged) host.garrison.Add(new GarrisonEntry { fromId = change.FromId, fromName = change.FromName, unitId = t.unitId, tier = t.tier, count = t.count, arrivedAt = now.ToUnixTimeSeconds() });
            }
        }
    }
}
