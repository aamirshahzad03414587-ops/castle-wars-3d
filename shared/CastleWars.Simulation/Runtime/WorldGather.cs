using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    /// <summary>A resource site on the state map: farmland (food), forest (lumber), quarry (stone) or a vein (ore).</summary>
    [Serializable]
    public sealed class ResourceNode
    {
        public string id = "";
        public string kind = "";
        public int level = 1;
        public int x;
        public int y;
        public int amount;
        public int max;
        /// <summary>Unix seconds when a worked-out site grows back; 0 while it still has stock.</summary>
        public long respawnAt;
        /// <summary>The gather column working the site (one at a time); empty when free.</summary>
        public string gatherId = "";
    }

    /// <summary>A gather column: out to the site, gathering, then home with the cargo.</summary>
    [Serializable]
    public sealed class GatherMarch
    {
        public string id = "";
        public string ownerId = "";
        public string ownerName = "";
        public string nodeId = "";
        public string kind = "";
        public int level = 1;
        public int x;
        public int y;
        public int fromX;
        public int fromY;
        public List<UnitCount> troops = new List<UnitCount>();
        public int capacity;
        /// <summary>What the column carries (reserved at the site on arrival, cut back on a recall).</summary>
        public int cargo;
        public int travel;
        public long departsAt;
        public long arrivesAt;
        /// <summary>0 until the column reaches the site.</summary>
        public long gatherEndsAt;
        /// <summary>0 until the column reaches the site (or is recalled).</summary>
        public long returnsAt;
        public bool recalled;
        public string note = "";
        /// <summary>M12: gather rate bonus in percent (your alliance's territory); 0 on older columns.</summary>
        public int bonus;
    }

    [Serializable] public sealed class NodeView { public string id; public string kind; public int level; public int x; public int y; public int amount; public int max; public int respawnIn; public bool occupied; public bool mine; public int distance; public int marchSeconds; public float ratePerMinute; public string continent;
        /// <summary>M12: the gather bonus (percent) a column gets here, inside your alliance's territory.</summary>
        public int bonus; }
    [Serializable] public sealed class GatherView { public string id; public string nodeId; public string kind; public int level; public int x; public int y; public int fromX; public int fromY; public int count; public int capacity; public int cargo; public long departsAt; public long arrivesAt; public long gatherEndsAt; public long returnsAt; public string phase; public List<UnitCount> troops = new List<UnitCount>(); }

    public static partial class WorldDesk
    {
        /// <summary>Resource sites per state, spread over the four continents (t75u; was 260 on one realm).</summary>
        public const int NodeCount = 520;
        public const int RespawnSeconds = 1800;
        /// <summary>A new keep stands under a 72-hour beginner shield; attacking anyone ends it early.</summary>
        public const int BeginnerShieldSeconds = 72 * 3600;
        /// <summary>A real state keeps this many spiral slots free for newcomers; past that a newcomer takes a bot's place.</summary>
        public const int NewcomerRoom = 40;
        public static readonly string[] NodeKinds = { "food", "lumber", "stone", "ore" };

        public static int NodeAmount(int level) => 1200 + 900 * (Math.Max(1, level) - 1);
        /// <summary>Units gathered per second at a site of this level (L1 30 a minute, L5 90 a minute).</summary>
        public static double GatherRate(int level) => 0.5 + 0.25 * (Math.Max(1, level) - 1);
        // M10c: tiles are a third of the old size on the 1200-tile grid, so a tile takes a third of the time
        public static int MarchSeconds(double tiles) => 20 + (int)Math.Round(1.0 * tiles);
        public static int GatherSlots(int keepLevel) => Math.Max(1, Math.Min(4, 1 + keepLevel / 5));

        public static int Capacity(List<UnitCount> troops)
        {
            int c = 0;
            if (troops != null)
                foreach (var t in troops)
                    if (t != null && t.count > 0 && UnitCatalog.TryGet(t.unitId ?? "", out var u)) c += t.count * u.Load;
            return c;
        }

        public static ResourceId NodeResource(string kind)
        {
            ResourceIds.TryParse(kind ?? "", out var id);
            return id;
        }

        public static string NodeLabel(string kind, int level)
        {
            if (kind == "water") return "Spring Lv " + level;
            string site = kind == "food" ? "Farmland" : kind == "lumber" ? "Forest" : kind == "stone" ? "Quarry" : "Ore vein";
            return site + " Lv " + level;
        }

        // ---------------- generation ----------------

        /// <summary>Seeds the state's resource sites once, in the gaps between the castle spiral slots.</summary>
        public static void EnsureNodes(WorldData w)
        {
            w.Normalise();
            if (w.nodes.Count > 0) { EnsureWaterSites(w); return; }
            EnsureNodesCore(w);
            EnsureWaterSites(w);
        }

        /// <summary>M10b: springs (oases on the desert) where an army can draw water; one per this many other sites.</summary>
        public const int WaterSiteCount = 110;

        public static string WaterSiteLabel(ResourceNode n) => (Continents.At(n.x, n.y) == Continents.Desert ? "Oasis" : "Spring") + " Lv " + n.level;

        /// <summary>
        /// M10b (t101u): springs and oases join the gathering sites. States seeded before water get them added once,
        /// in free gaps, without moving or touching any existing site or keep.
        /// </summary>
        public static void EnsureWaterSites(WorldData w)
        {
            foreach (var n in w.nodes) if (n.kind == "water") return;
            int seed = unchecked((int)Rng.HashString(w.stateId + ":water"));
            int slots = Math.Max(w.cap, KingdomRules.DefaultCastleCap);
            var taken = new HashSet<long>();
            for (int i = 0; i < slots; i++) { var p = Position(i); taken.Add((long)p.x * 100000 + p.y); }
            foreach (var c in w.castles) taken.Add((long)c.x * 100000 + c.y);
            foreach (var n in w.nodes) taken.Add((long)n.x * 100000 + n.y);
            double outer = Continents.Pitch * Math.Sqrt(slots / 4.0 + 1.5) + 4;
            int made = 0;
            for (int attempt = 0; made < WaterSiteCount && attempt < WaterSiteCount * 60; attempt++)
            {
                int continent = attempt % 4;
                var centre = Continents.Centre(continent);
                double r = outer * Math.Sqrt(Rng.Unit(seed, attempt * 3 + 1));
                double a = Rng.Unit(seed, attempt * 3 + 2) * Math.PI * 2;
                int x = (int)Math.Round(centre.x + r * Math.Cos(a));
                int y = (int)Math.Round(centre.y + r * Math.Sin(a));
                if (x < 1 || y < 1 || x >= MapSize - 1 || y >= MapSize - 1) continue;
                if (Continents.At(x, y) != Continents.All[continent]) continue;
                bool clear = true;
                for (int dx = -3; dx <= 3 && clear; dx++)
                    for (int dy = -3; dy <= 3 && clear; dy++)
                        if (taken.Contains((long)(x + dx) * 100000 + (y + dy))) clear = false;
                if (!clear) continue;
                int level = Math.Max(1, Math.Min(5, 1 + (int)((1.0 - r / outer) * 3.2 + Rng.Unit(seed, attempt * 3 + 3) * 1.8)));
                int max = NodeAmount(level);
                w.nodes.Add(new ResourceNode { id = w.stateId + "-water-" + made.ToString("000"), kind = "water", level = level, x = x, y = y, amount = max, max = max });
                taken.Add((long)x * 100000 + y);
                made++;
            }
        }

        private static void EnsureNodesCore(WorldData w)
        {
            int seed = unchecked((int)Rng.HashString(w.stateId + ":nodes"));
            int slots = Math.Max(w.cap, KingdomRules.DefaultCastleCap);
            var taken = new HashSet<long>();
            for (int i = 0; i < slots; i++) { var p = Position(i); taken.Add((long)p.x * 100000 + p.y); }
            // sites on all four continents, round each continent's spiral of keeps
            double outer = Continents.Pitch * Math.Sqrt(slots / 4.0 + 1.5) + 4;
            int made = 0;
            for (int attempt = 0; made < NodeCount && attempt < NodeCount * 40; attempt++)
            {
                int continent = attempt % 4;
                var centre = Continents.Centre(continent);
                double r = outer * Math.Sqrt(Rng.Unit(seed, attempt * 5 + 1));
                double a = Rng.Unit(seed, attempt * 5 + 2) * Math.PI * 2;
                int x = (int)Math.Round(centre.x + r * Math.Cos(a));
                int y = (int)Math.Round(centre.y + r * Math.Sin(a));
                if (x < 1 || y < 1 || x >= MapSize - 1 || y >= MapSize - 1) continue;
                if (Continents.At(x, y) != Continents.All[continent]) continue;
                bool clear = true;
                // keeps own 2x2 tiles from their anchor; keep a clear ring round every keep (M10c footprints)
                for (int dx = -3; dx <= 3 && clear; dx++)
                    for (int dy = -3; dy <= 3 && clear; dy++)
                        if (taken.Contains((long)(x + dx) * 100000 + (y + dy))) clear = false;
                if (!clear) continue;
                // richer sites toward the middle of the state
                double inner = 1.0 - r / outer;
                int level = Math.Max(1, Math.Min(5, 1 + (int)(inner * 3.2 + Rng.Unit(seed, attempt * 5 + 3) * 1.8)));
                string kind = NodeKinds[(made + (int)(Rng.Unit(seed, attempt * 5 + 4) * 4)) % 4];
                int max = NodeAmount(level);
                w.nodes.Add(new ResourceNode { id = w.stateId + "-node-" + made.ToString("000"), kind = kind, level = level, x = x, y = y, amount = max, max = max });
                taken.Add((long)x * 100000 + y);
                made++;
            }
        }

        /// <summary>Fills a real state with bot lords (and bot alliances) once, leaving NewcomerRoom free slots; real keeps keep their places.</summary>
        public static void FillWithBots(WorldData w, DateTimeOffset now)
        {
            w.Normalise();
            if (w.filled || w.border) return;
            w.filled = true;
            int target = Math.Max(0, w.cap - NewcomerRoom);
            int have = w.castles.Count;
            if (have >= target) return;
            var bots = Generate(w.stateId, w.stateName, w.sequence, target, unchecked((int)Rng.HashString(w.stateId + ":bots")), now, false);
            var added = new HashSet<string>();
            var used = new HashSet<long>();
            foreach (var k in w.castles) used.Add((long)k.x * 100000 + k.y);
            for (int i = have; i < bots.castles.Count; i++)
            {
                var b = bots.castles[i];
                if (used.Contains((long)b.x * 100000 + b.y)) { var p = FreeSpot(w, i % 4); b.x = p.x; b.y = p.y; }
                used.Add((long)b.x * 100000 + b.y);
                w.castles.Add(b); added.Add(b.id);
            }
            foreach (var al in bots.alliances)
            {
                al.members.RemoveAll(m => !added.Contains(m));
                if (al.members.Count == 0) continue;
                if (!added.Contains(al.leaderId)) al.leaderId = al.members[0];
                al.chat.RemoveAll(c => !added.Contains(c.fromId));
                w.alliances.Add(al);
            }
            w.seq = Math.Max(w.seq, bots.seq);
        }

        /// <summary>When the state is full, a newcomer takes the place of the outermost bot that holds no one's soldiers.</summary>
        private static WorldCastle EvictBot(WorldData w, string continent = null)
        {
            // prefer the outermost free bot on the newcomer's continent, else any
            if (continent != null)
            {
                var c = EvictBotOn(w, continent);
                if (c != null) return c;
            }
            return EvictBotOn(w, null);
        }

        private static WorldCastle EvictBotOn(WorldData w, string continent)
        {
            for (int i = w.castles.Count - 1; i >= 0; i--)
            {
                var c = w.castles[i];
                if (!c.bot) continue;
                if (continent != null && Continents.At(c.x, c.y) != continent) continue;
                bool tied = false;
                foreach (var r in w.reinforcements) if (r.fromId == c.id || r.toId == c.id) { tied = true; break; }
                if (tied) continue;
                foreach (var al in w.alliances)
                {
                    al.members.Remove(c.id);
                    if (al.leaderId == c.id) al.leaderId = al.members.Count > 0 ? al.members[0] : "";
                }
                w.castles.RemoveAt(i);
                return c;
            }
            return null;
        }

        // ---------------- the gather march ----------------

        /// <summary>Moves every column through its legs up to t; hands the acting lord the columns that are home.</summary>
        private static WorldEffects StepGathers(WorldData w, WorldActor actor, long t)
        {
            var fx = new WorldEffects();
            foreach (var g in w.gathers) Advance(w, g, t);
            for (int i = w.gathers.Count - 1; i >= 0; i--)
            {
                var g = w.gathers[i];
                if (actor == null || g.ownerId != actor.Id || g.returnsAt <= 0 || g.returnsAt > t) continue;
                fx.TroopsBack.AddRange(Copy(g.troops));
                if (g.cargo > 0) fx.Granted = fx.Granted.Add(ResourceBag.Of((NodeResource(g.kind), (decimal)g.cargo)));
                EventPoints(w, g.ownerId, actor.Name, "harvest", g.cargo / 10, t); // M13: the Harvest Rush
                fx.Gathered.Add(new GatherReturn { Id = g.id, Resource = NodeResource(g.kind), Amount = g.cargo, Soldiers = Total(g.troops) });
                w.gathers.RemoveAt(i);
            }
            foreach (var n in w.nodes)
            {
                if (n.respawnAt > 0 && n.respawnAt <= t && string.IsNullOrEmpty(n.gatherId)) { n.amount = n.max; n.respawnAt = 0; }
            }
            return fx;
        }

        private static void Advance(WorldData w, GatherMarch g, long t)
        {
            var node = Node(w, g.nodeId);
            if (g.gatherEndsAt == 0 && g.arrivesAt <= t)
            {
                if (node == null || node.amount <= 0 || node.respawnAt > 0)
                {
                    g.cargo = 0; g.gatherEndsAt = g.arrivesAt; g.returnsAt = g.arrivesAt + g.travel;
                    g.note = "the site was worked out before they arrived";
                    if (node != null && node.gatherId == g.id) node.gatherId = "";
                }
                else
                {
                    int planned = Math.Min(node.amount, g.capacity);
                    node.amount -= planned;
                    g.cargo = planned;
                    g.gatherEndsAt = g.arrivesAt + (long)Math.Ceiling(planned / Rate(node.level, g));
                    g.returnsAt = g.gatherEndsAt + g.travel;
                }
            }
            if (g.gatherEndsAt > 0 && g.gatherEndsAt <= t && node != null && node.gatherId == g.id)
            {
                node.gatherId = "";
                if (node.amount <= 0 && node.respawnAt == 0) node.respawnAt = g.gatherEndsAt + RespawnSeconds;
            }
        }

        private static int OwnBonus(WorldData w, WorldCastle me, ResourceNode n, long t)
        {
            if (string.IsNullOrEmpty(me.allianceId)) return 0;
            var held = TerritoryAt(w, n.x, n.y, t);
            return held != null && held.allianceId == me.allianceId ? TerritoryGatherBonus : 0;
        }

        private static double Rate(int level, GatherMarch g) => GatherRate(level) * (1.0 + Math.Max(0, g.bonus) / 100.0);

        public static ResourceNode Node(WorldData w, string id)
        {
            foreach (var n in w.nodes) if (n.id == id) return n;
            return null;
        }

        private static WorldResult StartGather(WorldData w, WorldActor actor, WorldRequest req, long t, WorldEffects fx)
        {
            var me = w.Castle(actor.Id);
            var node = Node(w, req.targetId);
            if (node == null) return WorldResult.Fail(RuleCodes.NotFound, "That site is not on this state's map.");
            if (node.amount <= 0 || node.respawnAt > 0) return WorldResult.Fail("depleted", NodeLabel(node.kind, node.level) + " is worked out. It grows back in " + Math.Max(1, (node.respawnAt - t) / 60 + 1) + " minutes.");
            if (!string.IsNullOrEmpty(node.gatherId)) return WorldResult.Fail("occupied", "Another column is already working that site.");
            int mine = 0;
            foreach (var g in w.gathers) if (g.ownerId == actor.Id) mine++;
            int slots = GatherSlots(actor.KeepLevel);
            if (mine >= slots) return WorldResult.Fail("march_slots", "All " + slots + " of your gather columns are out. More open with the keep (every 5 levels).");
            var troops = Positive(req.troops);
            if (Total(troops) <= 0) return WorldResult.Fail("bad_request", "Pick soldiers to send.");
            if (!Has(actor.Home, troops)) return WorldResult.Fail("insufficient_troops", "Not that many soldiers are at home.");
            double tiles = Math.Sqrt((double)(node.x - me.x) * (node.x - me.x) + (double)(node.y - me.y) * (node.y - me.y));
            int travel = MarchSeconds(tiles);
            var march = new GatherMarch
            {
                id = w.NextId("gather"), ownerId = actor.Id, ownerName = actor.Name, nodeId = node.id, kind = node.kind, level = node.level,
                x = node.x, y = node.y, fromX = me.x, fromY = me.y, troops = Copy(troops), capacity = Capacity(troops), travel = travel,
                departsAt = t, arrivesAt = t + travel
            };
            var held = TerritoryAt(w, node.x, node.y, t);
            if (held != null && held.allianceId == me.allianceId && !string.IsNullOrEmpty(me.allianceId)) march.bonus = TerritoryGatherBonus;
            node.gatherId = march.id;
            w.gathers.Add(march);
            fx.TroopsOut.AddRange(troops);
            return WorldResult.Done(Total(troops) + " soldiers march to the " + NodeLabel(node.kind, node.level) + ". They arrive in " + travel + " s and can carry " + Math.Min(march.capacity, node.amount) + " " + node.kind + ".");
        }

        private static WorldResult RecallGather(WorldData w, WorldActor actor, WorldRequest req, long t)
        {
            GatherMarch g = null;
            foreach (var x in w.gathers) if (x.ownerId == actor.Id && (x.id == req.requestId || x.id == req.targetId)) g = x;
            if (g == null) return WorldResult.Fail(RuleCodes.NotFound, "No such gather column.");
            if (g.recalled || (g.gatherEndsAt > 0 && g.gatherEndsAt <= t)) return WorldResult.Fail("returning", "That column is already on its way home.");
            var node = Node(w, g.nodeId);
            if (g.arrivesAt > t)
            {
                g.cargo = 0; g.gatherEndsAt = t; g.returnsAt = t + (t - g.departsAt);
            }
            else
            {
                double rate = Rate(node != null ? node.level : g.level, g);
                int gathered = Math.Min(g.cargo, (int)Math.Floor(rate * (t - g.arrivesAt)));
                if (node != null) node.amount += g.cargo - gathered;
                g.cargo = gathered; g.gatherEndsAt = t; g.returnsAt = t + g.travel;
            }
            g.recalled = true;
            if (node != null && node.gatherId == g.id) node.gatherId = "";
            return WorldResult.Done("The column turns for home" + (g.cargo > 0 ? " with " + g.cargo + " " + g.kind : "") + ".");
        }

        public static string Phase(GatherMarch g, long t)
        {
            if (g.arrivesAt > t && !g.recalled) return "outbound";
            if (g.gatherEndsAt > t) return "gathering";
            return "returning";
        }

        private static void ViewGathers(WorldView v, WorldData w, WorldActor actor, WorldCastle me, long t)
        {
            v.gatherSlots = GatherSlots(actor.KeepLevel);
            foreach (var g in w.gathers)
            {
                if (g.ownerId != actor.Id) continue;
                v.gathers.Add(new GatherView
                {
                    id = g.id, nodeId = g.nodeId, kind = g.kind, level = g.level, x = g.x, y = g.y, fromX = g.fromX, fromY = g.fromY,
                    count = Total(g.troops), capacity = g.capacity, cargo = g.cargo, departsAt = g.departsAt, arrivesAt = g.arrivesAt,
                    gatherEndsAt = g.gatherEndsAt, returnsAt = g.returnsAt, phase = Phase(g, t), troops = Copy(g.troops)
                });
            }
            var near = new List<ResourceNode>(w.nodes);
            long D(ResourceNode n) => (long)(n.x - me.x) * (n.x - me.x) + (long)(n.y - me.y) * (n.y - me.y);
            near.Sort((a, b) => D(a).CompareTo(D(b)));
            for (int i = 0; i < near.Count && i < 48; i++)
            {
                var n = near[i];
                double tiles = Math.Sqrt(D(n));
                string owner = "";
                foreach (var g in w.gathers) if (g.id == n.gatherId) owner = g.ownerId;
                v.nodes.Add(new NodeView
                {
                    id = n.id, kind = n.kind, level = n.level, x = n.x, y = n.y, amount = n.amount, max = n.max,
                    respawnIn = n.respawnAt > t ? (int)(n.respawnAt - t) : 0, occupied = !string.IsNullOrEmpty(n.gatherId), mine = owner == actor.Id,
                    distance = (int)Math.Round(tiles), marchSeconds = MarchSeconds(tiles), ratePerMinute = (float)(GatherRate(n.level) * 60 * (1 + OwnBonus(w, me, n, t) / 100.0)), bonus = OwnBonus(w, me, n, t),
                    continent = Continents.At(n.x, n.y)
                });
            }
        }
    }
}
