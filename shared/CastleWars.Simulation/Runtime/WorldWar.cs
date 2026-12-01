using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    // ---------------- M12 records (stored in WorldData; additive JSON, see WorldDesk.RollbackM12) ----------------

    [Serializable] public sealed class ResourceLine { public string id = ""; public int amount; }

    /// <summary>One lord's soldiers in a rally (bots of the leader's alliance join with part of their garrison).</summary>
    [Serializable]
    public sealed class RallySeat
    {
        public string ownerId = "";
        public string ownerName = "";
        public bool bot;
        public List<UnitCount> troops = new List<UnitCount>();
        public long joinedAt;
    }

    /// <summary>
    /// An alliance rally: the leader opens it on a target, allies add soldiers while it musters, then the whole column
    /// marches and fights as one army. Survivors and loot go home to every seat in their own return column.
    /// </summary>
    [Serializable]
    public sealed class Rally
    {
        public string id = "";
        public string allianceId = "";
        public string leaderId = "";
        public string leaderName = "";
        /// <summary>"castle" (a keep of the war partner state) or "structure" (a rival alliance tower or fortress).</summary>
        public string targetKind = "";
        public string targetId = "";
        public string targetName = "";
        public int toX;
        public int toY;
        public int fromX;
        public int fromY;
        public long createdAt;
        public long musterEndsAt;
        public long arrivesAt;
        public int travel;
        public int cap;
        public bool botsJoined;
        public List<RallySeat> seats = new List<RallySeat>();
    }

    /// <summary>A scout rider out to a target, or any column on its way home (from a raid, a rally, a scout or a recall).</summary>
    [Serializable]
    public sealed class WarMarch
    {
        public string id = "";
        /// <summary>"scout" (outbound rider) or "return" (homeward column).</summary>
        public string kind = "";
        public string ownerId = "";
        public string ownerName = "";
        public bool bot;
        public string targetKind = "";
        public string targetId = "";
        public string targetName = "";
        /// <summary>Where it came from: raid, rally, scout, recall.</summary>
        public string origin = "";
        public int fromX;
        public int fromY;
        public int toX;
        public int toY;
        public List<UnitCount> troops = new List<UnitCount>();
        public List<ResourceLine> loot = new List<ResourceLine>();
        public long departsAt;
        public long arrivesAt;
        public int travel;
        public string note = "";
    }

    /// <summary>What a scout saw on arrival. Precision depends on the sender's watchtower.</summary>
    [Serializable]
    public sealed class ScoutReport
    {
        public string id = "";
        public string ownerId = "";
        public string targetKind = "";
        public string targetId = "";
        public string targetName = "";
        public string lord = "";
        public string allianceTag = "";
        public long at;
        public int keepLevel;
        public int power;
        public bool shielded;
        public int defenders;
        /// <summary>Counts are rounded to this many soldiers (1 = exact).</summary>
        public int precision = 1;
        public int allied;
        public List<UnitCount> troops = new List<UnitCount>();
        public List<ResourceLine> loot = new List<ResourceLine>();
    }

    /// <summary>An alliance tower (2x2 tiles) or fortress (4x4) on the state map; when finished it claims the tiles round
    /// its logical footprint as the alliance's territory.</summary>
    [Serializable]
    public sealed class AllianceStructure
    {
        public string id = "";
        public string allianceId = "";
        /// <summary>WorldObjectKind name: AllianceTower or AllianceFortress.</summary>
        public string kind = "";
        public string name = "";
        public int x;
        public int y;
        public string builderId = "";
        public long startedAt;
        public long finishesAt;
        public List<UnitCount> defense = new List<UnitCount>();
        public List<UnitCount> full = new List<UnitCount>();
        public double regrow;
    }

    [Serializable] public sealed class StructureView { public string id; public string allianceId; public string tag; public string kind; public string name; public int x; public int y; public int w; public int h; public int claim; public bool built; public int finishesIn; public bool mine; public int defenders; public int distance; }
    [Serializable] public sealed class TerritoryView { public string allianceId; public string tag; public string structureId; public int x; public int y; public int w; public int h; public bool mine; }
    [Serializable] public sealed class RallySeatView { public string name; public int count; public bool bot; public bool you; }
    [Serializable] public sealed class RallyView { public string id; public string leaderName; public string targetKind; public string targetId; public string targetName; public string phase; public long musterEndsAt; public long arrivesAt; public int count; public int cap; public bool leader; public bool joined; public int toX; public int toY; public int fromX; public int fromY; public List<RallySeatView> seats = new List<RallySeatView>(); }
    [Serializable] public sealed class MarchView { public string id; public string kind; public string origin; public string targetId; public string targetName; public string targetKind; public int count; public long departsAt; public long arrivesAt; public int fromX; public int fromY; public int toX; public int toY; public string loot; public string note; public List<UnitCount> troops = new List<UnitCount>(); }

    public static partial class WorldDesk
    {
        // ---------------- M12 rules ----------------

        public const int WarRevision = 1;
        public const int ScoutFood = 60;
        public const int ScoutsInFlight = 2;
        public const int ScoutEnemySeconds = 90;
        public const int ReportKeep = 12;
        public static readonly int[] MusterChoices = { 60, 300, 600 };
        public const int BotJoinDelaySeconds = 15;
        public const int BotJoiners = 4;
        public const int TowerClaim = 8;
        public const int FortressClaim = 14;
        public const int TowerSeconds = 600;
        public const int FortressSeconds = 3600;
        /// <summary>Gather rate bonus (percent) on sites inside your alliance's territory.</summary>
        public const int TerritoryGatherBonus = 25;

        public static ResourceBag ScoutCost => ResourceBag.Of((ResourceId.Food, ScoutFood));
        public static int RallyCap(int keepLevel) => 150 + 50 * Math.Max(1, keepLevel);
        public static int MaxTowers(Alliance al) => Math.Min(6, 2 + (al != null ? al.members.Count : 0) / 10);

        /// <summary>Soldiers are counted to the nearest 10 below watchtower 5 (none: to the nearest 50), exactly from 5 on.</summary>
        public static int ScoutPrecision(int watchtowerLevel) => watchtowerLevel >= 5 ? 1 : watchtowerLevel >= 1 ? 10 : 50;

        public static ResourceBag StructureCost(WorldObjectKind kind) => kind == WorldObjectKind.AllianceFortress
            ? ResourceBag.Of((ResourceId.Stone, 2000), (ResourceId.Lumber, 2000), (ResourceId.Gold, 300))
            : ResourceBag.Of((ResourceId.Stone, 400), (ResourceId.Lumber, 400), (ResourceId.Gold, 50));

        public static int Claim(WorldObjectKind kind) => kind == WorldObjectKind.AllianceFortress ? FortressClaim : TowerClaim;

        public static WorldObjectKind StructureKind(AllianceStructure s) => s.kind == WorldObjectKind.AllianceFortress.ToString() ? WorldObjectKind.AllianceFortress : WorldObjectKind.AllianceTower;

        /// <summary>The structure's territory: its logical footprint grown by its claim on every side, clipped to the state.</summary>
        public static TileRect ClaimRect(AllianceStructure s)
        {
            var kind = StructureKind(s);
            var f = WorldGrid.Footprint(kind);
            int r = Claim(kind);
            int x0 = Math.Max(0, s.x - r), y0 = Math.Max(0, s.y - r);
            int x1 = Math.Min(WorldGrid.StateTiles, s.x + f.w + r), y1 = Math.Min(WorldGrid.StateTiles, s.y + f.h + r);
            return new TileRect(x0, y0, x1 - x0, y1 - y0);
        }

        public static bool Built(AllianceStructure s, long t) => s.finishesAt <= t;

        /// <summary>The finished structure whose territory holds a tile, or null (claims never overlap).</summary>
        public static AllianceStructure TerritoryAt(WorldData w, int x, int y, long t)
        {
            foreach (var s in w.structures) if (Built(s, t) && ClaimRect(s).Contains(x, y)) return s;
            return null;
        }

        private static List<UnitCount> StructureGarrison(WorldObjectKind kind)
        {
            int k = kind == WorldObjectKind.AllianceFortress ? 3 : 1;
            return new List<UnitCount>
            {
                new UnitCount { unitId = "spearman", tier = 1, count = 40 * k },
                new UnitCount { unitId = "archer", tier = 1, count = 30 * k },
                new UnitCount { unitId = "swordsman", tier = 1, count = 20 * k }
            };
        }

        // ---------------- migration ----------------

        /// <summary>M12 lists are additive; a world saved before M12 just gains empty ones (and bot alliances their towers).</summary>
        public static void NormaliseWar(WorldData w)
        {
            if (w.rallies == null) w.rallies = new List<Rally>();
            if (w.marches == null) w.marches = new List<WarMarch>();
            if (w.scoutReports == null) w.scoutReports = new List<ScoutReport>();
            if (w.structures == null) w.structures = new List<AllianceStructure>();
            foreach (var r in w.rallies) { if (r.seats == null) r.seats = new List<RallySeat>(); foreach (var s in r.seats) if (s.troops == null) s.troops = new List<UnitCount>(); }
            foreach (var m in w.marches) { if (m.troops == null) m.troops = new List<UnitCount>(); if (m.loot == null) m.loot = new List<ResourceLine>(); }
            foreach (var s in w.structures) { if (s.defense == null) s.defense = new List<UnitCount>(); if (s.full == null) s.full = new List<UnitCount>(); }
            foreach (var r in w.scoutReports) { if (r.troops == null) r.troops = new List<UnitCount>(); if (r.loot == null) r.loot = new List<ResourceLine>(); }
        }

        /// <summary>
        /// Rollback of M12 (run before a v0.13 server reads the world): every soldier on a homeward column or in a rally
        /// becomes a "returning" reinforcement to its own keep, which the older Sync already pays home on the owner's next
        /// visit (bot soldiers go straight back to their garrison). Scouts, reports, rallies and structures are dropped;
        /// loot still on the road is lost. Raids keep their old shape and are untouched.
        /// </summary>
        public static void RollbackM12(WorldData w)
        {
            NormaliseWar(w);
            void Home(string ownerId, string ownerName, bool bot, List<UnitCount> troops)
            {
                foreach (var t in troops)
                {
                    if (t.count <= 0) continue;
                    var c = w.Castle(ownerId);
                    if (bot && c != null) { Merge(c.defense, t.unitId, t.tier, t.count); continue; }
                    w.reinforcements.Add(new Reinforcement { id = w.NextId("rf"), fromId = ownerId, fromName = ownerName, toId = ownerId, toName = ownerName, unitId = t.unitId, tier = t.tier, count = t.count, returning = true });
                }
            }
            foreach (var m in w.marches) Home(m.ownerId, m.ownerName, m.bot, m.troops);
            foreach (var r in w.rallies) foreach (var s in r.seats) Home(s.ownerId, s.ownerName, s.bot, s.troops);
            w.marches.Clear(); w.rallies.Clear(); w.scoutReports.Clear(); w.structures.Clear();
            w.territorySeeded = false;
            w.warRev = 0;
        }

        /// <summary>Bot alliances raise a tower by their leader's keep (and the strongest one a fortress), once per world.</summary>
        public static void EnsureTerritory(WorldData w, long t)
        {
            if (w.territorySeeded) return;
            w.territorySeeded = true;
            w.warRev = WarRevision;
            var occ = Occupancy(w);
            var bots = w.alliances.FindAll(a => a.bot && a.members.Count >= 3);
            bots.Sort((a, b) => b.members.Count.CompareTo(a.members.Count));
            for (int i = 0; i < bots.Count; i++)
            {
                var al = bots[i];
                var lead = w.Castle(al.leaderId) ?? w.Castle(al.members[0]);
                if (lead == null) continue;
                Seed(w, occ, al, WorldObjectKind.AllianceTower, lead.x + 4, lead.y + 4, t);
                if (i == 0) Seed(w, occ, al, WorldObjectKind.AllianceFortress, lead.x - 9, lead.y - 2, t);
            }
        }

        private static void Seed(WorldData w, WorldOccupancy occ, Alliance al, WorldObjectKind kind, int x, int y, long t)
        {
            for (int ring = 0; ring <= 12; ring++)
                for (int dx = -ring; dx <= ring; dx++)
                    for (int dy = -ring; dy <= ring; dy++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring) continue;
                        int sx = x + dx, sy = y + dy;
                        if (occ.Check(kind, sx, sy).Length > 0) continue;
                        var s = NewStructure(w, al, kind, sx, sy, "", t, 0);
                        if (ClaimClash(w, s, al.id) != null) continue;
                        w.structures.Add(s);
                        occ.Add(s.id, kind, sx, sy, force: true);
                        return;
                    }
        }

        private static AllianceStructure NewStructure(WorldData w, Alliance al, WorldObjectKind kind, int x, int y, string builder, long t, int seconds)
        {
            var g = StructureGarrison(kind);
            return new AllianceStructure
            {
                id = w.NextId(kind == WorldObjectKind.AllianceFortress ? "fort" : "tower"), allianceId = al.id, kind = kind.ToString(),
                name = (kind == WorldObjectKind.AllianceFortress ? "Fortress of " : "Tower of ") + al.name, x = x, y = y, builderId = builder,
                startedAt = t, finishesAt = t + seconds, defense = Copy(g), full = Copy(g)
            };
        }

        /// <summary>A structure of another alliance whose territory the new one's would overlap, or null.</summary>
        private static AllianceStructure ClaimClash(WorldData w, AllianceStructure s, string allianceId)
        {
            var mine = ClaimRect(s);
            foreach (var o in w.structures) if (o.allianceId != allianceId && ClaimRect(o).Overlaps(mine)) return o;
            return null;
        }

        // ---------------- the visit step ----------------

        /// <summary>Runs every M12 timer up to t: scouts arrive and report, rallies march and fight, homeward columns
        /// reach their keeps (the acting lord's are paid in fx; a bot's go back to its garrison; other lords collect
        /// theirs on their own next visit). Structure garrisons regrow.</summary>
        private static WorldEffects StepWar(WorldData w, WorldData enemy, WorldActor actor, long t)
        {
            var fx = new WorldEffects();
            // scouts that arrived
            foreach (var m in w.marches.FindAll(x => x.kind == "scout" && x.arrivesAt <= t)) Report(w, enemy, m);
            // rallies: bots join while mustering, then the column lands
            foreach (var r in new List<Rally>(w.rallies))
            {
                if (!r.botsJoined && t >= r.createdAt + BotJoinDelaySeconds && r.createdAt + BotJoinDelaySeconds < r.musterEndsAt) BotsJoin(w, r, r.createdAt + BotJoinDelaySeconds);
                if (r.arrivesAt <= t) LandRally(w, enemy, actor, r, fx);
            }
            // homeward columns
            for (int i = w.marches.Count - 1; i >= 0; i--)
            {
                var m = w.marches[i];
                if (m.kind != "return" || m.arrivesAt > t) continue;
                if (m.bot)
                {
                    var c = w.Castle(m.ownerId);
                    if (c != null) { foreach (var tr in m.troops) Merge(c.defense, tr.unitId, tr.tier, tr.count); c.power = Power(c.defense, c.keepLevel); }
                    w.marches.RemoveAt(i);
                    continue;
                }
                if (actor == null || m.ownerId != actor.Id) continue;
                fx.TroopsBack.AddRange(Copy(m.troops));
                var bag = new ResourceBag();
                foreach (var l in m.loot) if (Enum.TryParse<ResourceId>(l.id, true, out var rid) && l.amount > 0) bag = bag.Add(ResourceBag.Of((rid, (decimal)l.amount)));
                if (bag.AnyNonZero()) fx.Granted = fx.Granted.Add(bag);
                w.marches.RemoveAt(i);
            }
            RecoverStructures(w, t);
            return fx;
        }

        private static void RecoverStructures(WorldData w, long t)
        {
            foreach (var s in w.structures)
            {
                if (s.full.Count == 0) continue;
                if (s.regrow < 0) s.regrow = 0;
                int missing = 0, total = 0;
                foreach (var f in s.full)
                {
                    total += f.count;
                    var cur = s.defense.Find(d => d.unitId == f.unitId && d.tier == f.tier);
                    missing += Math.Max(0, f.count - (cur != null ? cur.count : 0));
                }
                if (missing == 0) continue;
                // the same pace as bot keeps: 1% of full strength per 15 minutes, measured from the last fight
                long since = Math.Max(0, t - s.startedAt);
                int owed = (int)Math.Min(missing, Math.Floor(total * RecoverPerStep * (since / RecoverStepSeconds) - s.regrow));
                if (owed <= 0) continue;
                s.regrow += owed;
                foreach (var f in s.full)
                {
                    if (owed <= 0) break;
                    var cur = s.defense.Find(d => d.unitId == f.unitId && d.tier == f.tier);
                    int have = cur != null ? cur.count : 0;
                    int add = Math.Min(owed, Math.Max(0, f.count - have));
                    if (add > 0) { Merge(s.defense, f.unitId, f.tier, add); owed -= add; }
                }
            }
        }

        // ---------------- scouting ----------------

        private static WorldResult Scout(WorldData w, WorldData enemy, WorldActor actor, WorldRequest req, CityState city, long t, WorldEffects fx)
        {
            var me = w.Castle(actor.Id);
            if (actor.WatchtowerLevel < 1) return WorldResult.Fail("no_watchtower", "Build a Watchtower first: its riders do the scouting.");
            int out_ = 0;
            foreach (var m in w.marches) if (m.kind == "scout" && m.ownerId == actor.Id) out_++;
            if (out_ >= ScoutsInFlight) return WorldResult.Fail("scouts_out", "Both your scouts are already on the road.");
            if (city != null && !city.Resources.CanAfford(ScoutCost)) return WorldResult.Fail(RuleCodes.CannotAfford, "A scout needs " + ScoutFood + " food for the ride.");
            string kind, name; int tx, ty, travel;
            var castle = w.Castle(req.targetId);
            var structure = w.structures.Find(s => s.id == req.targetId);
            var foe = enemy?.Castle(req.targetId);
            if (castle != null && castle.id != actor.Id) { kind = "castle"; name = castle.name; tx = castle.x; ty = castle.y; travel = HalfMarch(me, tx, ty); }
            else if (structure != null) { kind = "structure"; name = structure.name; tx = structure.x; ty = structure.y; travel = HalfMarch(me, tx, ty); }
            else if (foe != null) { kind = "enemy"; name = foe.name; tx = foe.x; ty = foe.y; travel = ScoutEnemySeconds; }
            else return WorldResult.Fail(RuleCodes.NotFound, "Pick a keep, tower or fortress to scout.");
            w.marches.Add(new WarMarch
            {
                id = w.NextId("scout"), kind = "scout", origin = "scout", ownerId = actor.Id, ownerName = actor.Name, targetKind = kind, targetId = req.targetId, targetName = name,
                fromX = me.x, fromY = me.y, toX = tx, toY = ty, departsAt = t, arrivesAt = t + travel, travel = travel,
                note = ScoutPrecision(actor.WatchtowerLevel).ToString(System.Globalization.CultureInfo.InvariantCulture)
            });
            fx.Spent = fx.Spent.Add(ScoutCost);
            return WorldResult.Done("A scout rides for " + name + ". The report comes in " + travel + " s.");
        }

        private static int HalfMarch(WorldCastle me, int x, int y)
        {
            double tiles = Math.Sqrt((double)(x - me.x) * (x - me.x) + (double)(y - me.y) * (y - me.y));
            return Math.Max(15, MarchSeconds(tiles) / 2);
        }

        /// <summary>The scout reaches the target: what it sees is written down, then the rider turns for home.</summary>
        private static void Report(WorldData w, WorldData enemy, WarMarch m)
        {
            int precision = int.TryParse(m.note, out var p) && p > 0 ? p : 10;
            var rep = new ScoutReport { id = w.NextId("intel"), ownerId = m.ownerId, targetKind = m.targetKind, targetId = m.targetId, targetName = m.targetName, at = m.arrivesAt, precision = precision };
            List<UnitCount> seen = null;
            int keep = 1;
            if (m.targetKind == "castle" || m.targetKind == "enemy")
            {
                var c = m.targetKind == "castle" ? w.Castle(m.targetId) : enemy?.Castle(m.targetId);
                if (c != null)
                {
                    seen = c.defense; keep = c.keepLevel;
                    rep.lord = c.lord; rep.keepLevel = c.keepLevel; rep.power = c.power; rep.shielded = c.shieldUntil > m.arrivesAt;
                    var al = (m.targetKind == "castle" ? w : enemy).AllianceById(c.allianceId);
                    rep.allianceTag = al != null ? al.tag : "";
                    foreach (var r in (m.targetKind == "castle" ? w : enemy).reinforcements) if (r.toId == c.id && !r.returning) rep.allied += r.count;
                }
            }
            else
            {
                var s = w.structures.Find(x => x.id == m.targetId);
                if (s != null)
                {
                    seen = s.defense; keep = StructureKind(s) == WorldObjectKind.AllianceFortress ? 10 : 5;
                    var al = w.AllianceById(s.allianceId);
                    rep.allianceTag = al != null ? al.tag : ""; rep.lord = al != null ? al.name : "";
                }
            }
            if (seen != null)
            {
                foreach (var d in seen)
                {
                    if (d.count <= 0) continue;
                    int shown = precision <= 1 ? d.count : Math.Max(precision, (int)Math.Round(d.count / (double)precision) * precision);
                    rep.troops.Add(new UnitCount { unitId = d.unitId, tier = d.tier, count = shown });
                    rep.defenders += shown;
                }
                foreach (var l in LootFor(m.targetKind, keep)) rep.loot.Add(l);
            }
            else rep.lord = "gone";
            m.note = "report in";
            w.scoutReports.Add(rep);
            ScoutMail(w, rep, m.arrivesAt);
            int mine = 0;
            for (int i = w.scoutReports.Count - 1; i >= 0; i--)
                if (w.scoutReports[i].ownerId == m.ownerId && ++mine > ReportKeep) w.scoutReports.RemoveAt(i);
            // the rider turns for home
            m.kind = "return"; m.origin = "scout";
            int back = m.travel;
            m.departsAt = m.arrivesAt; m.arrivesAt = m.arrivesAt + back;
            int fx_ = m.fromX, fy = m.fromY; m.fromX = m.toX; m.fromY = m.toY; m.toX = fx_; m.toY = fy;
        }

        private static List<ResourceLine> LootFor(string targetKind, int level)
        {
            if (targetKind == "structure")
                return new List<ResourceLine> { new ResourceLine { id = "stone", amount = 120 * level }, new ResourceLine { id = "lumber", amount = 120 * level }, new ResourceLine { id = "gold", amount = 10 * level } };
            return new List<ResourceLine> { new ResourceLine { id = "ore", amount = 60 + level * 20 }, new ResourceLine { id = "food", amount = 80 + level * 25 }, new ResourceLine { id = "stone", amount = 40 + level * 15 } };
        }

        // ---------------- return marches and recall ----------------

        private static WarMarch Homeward(WorldData w, string ownerId, string ownerName, bool bot, string origin, string targetKind, string targetId, string targetName,
            int fromX, int fromY, int toX, int toY, List<UnitCount> troops, List<ResourceLine> loot, long departs, int travel, string note)
        {
            var m = new WarMarch
            {
                id = w.NextId("home"), kind = "return", origin = origin, ownerId = ownerId, ownerName = ownerName, bot = bot, targetKind = targetKind, targetId = targetId, targetName = targetName,
                fromX = fromX, fromY = fromY, toX = toX, toY = toY, troops = Positive(troops), loot = loot ?? new List<ResourceLine>(), departsAt = departs, arrivesAt = departs + Math.Max(0, travel), travel = travel, note = note ?? ""
            };
            w.marches.Add(m);
            return m;
        }

        private static List<ResourceLine> Lines(ResourceBag bag)
        {
            var list = new List<ResourceLine>();
            foreach (ResourceId id in Enum.GetValues(typeof(ResourceId)))
            {
                int n = (int)bag[id];
                if (n > 0) list.Add(new ResourceLine { id = id.ToString().ToLowerInvariant(), amount = n });
            }
            return list;
        }

        /// <summary>
        /// Turns a column for home: an outbound raid or scout goes back the way it came (as long as it has been out), a
        /// rally's leader turns the whole rally (while mustering everyone is simply home again), a lord who joined a
        /// mustering rally takes his soldiers back, and a gather column is recalled as before.
        /// </summary>
        private static WorldResult Recall(WorldData w, WorldActor actor, WorldRequest req, long t, WorldEffects fx)
        {
            string id = string.IsNullOrEmpty(req.requestId) ? req.targetId : req.requestId;
            var me = w.Castle(actor.Id);
            var raid = w.raids.Find(r => r.id == id && r.fromId == actor.Id);
            if (raid != null)
            {
                if (raid.arrivesAt <= t) return WorldResult.Fail("landed", "That column has already reached the walls.");
                w.raids.Remove(raid);
                int back = (int)Math.Max(1, t - raid.departsAt);
                Homeward(w, actor.Id, actor.Name, false, "recall", "enemy", raid.targetId, raid.targetName, me.x, me.y, me.x, me.y, raid.troops, null, t, back, "recalled");
                return WorldResult.Done("The column turns for home. It is back in " + back + " s.");
            }
            var scout = w.marches.Find(m => m.id == id && m.ownerId == actor.Id);
            if (scout != null)
            {
                if (scout.kind != "scout") return WorldResult.Fail("returning", "That column is already on its way home.");
                int back = (int)Math.Max(1, t - scout.departsAt);
                scout.kind = "return"; scout.origin = "recall"; scout.note = "recalled";
                scout.arrivesAt = t + back; scout.departsAt = t; scout.travel = back;
                (scout.fromX, scout.toX) = (scout.toX, scout.fromX); (scout.fromY, scout.toY) = (scout.toY, scout.fromY);
                return WorldResult.Done("The scout turns back without a report.");
            }
            var rally = w.rallies.Find(r => r.id == id);
            if (rally != null)
            {
                var seat = rally.seats.Find(s => s.ownerId == actor.Id);
                bool mustering = t < rally.musterEndsAt;
                if (rally.leaderId == actor.Id)
                {
                    w.rallies.Remove(rally);
                    int back = mustering ? 0 : (int)Math.Max(1, t - rally.musterEndsAt);
                    foreach (var s in rally.seats)
                    {
                        if (s.ownerId == actor.Id && back == 0) { fx.TroopsBack.AddRange(Copy(s.troops)); continue; }
                        var home = w.Castle(s.ownerId);
                        Homeward(w, s.ownerId, s.ownerName, s.bot, "recall", rally.targetKind, rally.targetId, rally.targetName, rally.fromX, rally.fromY, home != null ? home.x : rally.fromX, home != null ? home.y : rally.fromY, s.troops, null, t, back, "rally called off");
                    }
                    var al = w.AllianceById(rally.allianceId);
                    if (al != null) Say(al, "", "", actor.Name + " called off the rally on " + rally.targetName + ".", t, true);
                    return WorldResult.Done(mustering ? "The rally is called off. Everyone is home." : "The rally turns for home. It is back in " + back + " s.");
                }
                if (seat == null) return WorldResult.Fail(RuleCodes.NotFound, "You have no soldiers in that rally.");
                if (!mustering) return WorldResult.Fail("marching", "The rally is on the march. Only its leader can turn it back.");
                rally.seats.Remove(seat);
                fx.TroopsBack.AddRange(Copy(seat.troops));
                return WorldResult.Done("Your soldiers leave the rally and are home again.");
            }
            if (w.gathers.Exists(g => g.id == id && g.ownerId == actor.Id)) return RecallGather(w, actor, new WorldRequest { requestId = id }, t);
            return WorldResult.Fail(RuleCodes.NotFound, "No such column of yours is on the road.");
        }

        // ---------------- rallies ----------------

        private static WorldResult StartRally(WorldData w, WorldData enemy, WorldActor actor, WorldRequest req, DateTimeOffset now, WorldEffects fx)
        {
            long t = now.ToUnixTimeSeconds();
            var me = w.Castle(actor.Id);
            var al = w.AllianceById(me.allianceId);
            if (al == null) return WorldResult.Fail("no_alliance", "Rallies are an alliance's war: join one first.");
            if (w.rallies.Exists(r => r.leaderId == actor.Id)) return WorldResult.Fail("rally_open", "You already lead a rally.");
            int muster = Array.IndexOf(MusterChoices, req.seconds) >= 0 ? req.seconds : 300;
            string kind, name; int tx, ty, travel;
            var structure = w.structures.Find(s => s.id == req.targetId);
            var foe = enemy?.Castle(req.targetId);
            if (structure != null)
            {
                if (structure.allianceId == al.id) return WorldResult.Fail("own_structure", "That is your own alliance's " + (StructureKind(structure) == WorldObjectKind.AllianceFortress ? "fortress" : "tower") + ".");
                kind = "structure"; name = structure.name; tx = structure.x; ty = structure.y;
                double tiles = Math.Sqrt((double)(tx - me.x) * (tx - me.x) + (double)(ty - me.y) * (ty - me.y));
                travel = MarchSeconds(tiles);
            }
            else if (foe != null)
            {
                var ruling = WarWindow.Judge(w.stateId, enemy.stateId, now);
                if (!ruling.Allowed) return WorldResult.Fail("war_closed", ruling.Reason);
                if (foe.shieldUntil > t) return WorldResult.Fail("shielded", foe.lord + "'s keep is shielded.");
                kind = "castle"; name = foe.name; tx = foe.x; ty = foe.y; travel = RaidMarchSeconds;
            }
            else return WorldResult.Fail(RuleCodes.NotFound, "Rallies march on a war target or a rival alliance's tower or fortress.");
            var troops = Positive(req.troops);
            if (Total(troops) <= 0) return WorldResult.Fail("bad_request", "Lead the rally with at least one soldier.");
            if (!Has(actor.Home, troops)) return WorldResult.Fail("insufficient_troops", "Not that many soldiers are at home.");
            int cap = RallyCap(actor.KeepLevel);
            if (Total(troops) > cap) return WorldResult.Fail("rally_full", "A keep-" + actor.KeepLevel + " rally holds " + cap + " soldiers.");
            var rally = new Rally
            {
                id = w.NextId("rally"), allianceId = al.id, leaderId = actor.Id, leaderName = actor.Name, targetKind = kind, targetId = req.targetId, targetName = name,
                toX = tx, toY = ty, fromX = me.x, fromY = me.y, createdAt = t, musterEndsAt = t + muster, travel = travel, arrivesAt = t + muster + travel, cap = cap
            };
            rally.seats.Add(new RallySeat { ownerId = actor.Id, ownerName = actor.Name, troops = Copy(troops), joinedAt = t });
            w.rallies.Add(rally);
            fx.TroopsOut.AddRange(troops);
            Say(al, "", "", actor.Name + " opened a rally on " + name + ". It marches in " + muster / 60 + " min; join from the map.", t, true);
            // the beginner shield is for building up, not for war
            if (me.shieldUntil > t) me.shieldUntil = 0;
            return WorldResult.Done("Rally on " + name + " opened with " + Total(troops) + " soldiers. It marches in " + muster / 60 + " min.");
        }

        private static WorldResult JoinRally(WorldData w, WorldActor actor, WorldRequest req, long t, WorldEffects fx)
        {
            var me = w.Castle(actor.Id);
            var rally = w.rallies.Find(r => r.id == req.requestId || r.id == req.targetId);
            if (rally == null) return WorldResult.Fail(RuleCodes.NotFound, "That rally has marched or was called off.");
            if (rally.allianceId != me.allianceId) return WorldResult.Fail("not_ally", "Only the rally's alliance can join it.");
            if (t >= rally.musterEndsAt) return WorldResult.Fail("marching", "The rally has already marched.");
            var troops = Positive(req.troops);
            if (Total(troops) <= 0) return WorldResult.Fail("bad_request", "Send at least one soldier.");
            if (!Has(actor.Home, troops)) return WorldResult.Fail("insufficient_troops", "Not that many soldiers are at home.");
            int room = rally.cap - RallyCount(rally);
            if (Total(troops) > room) return WorldResult.Fail("rally_full", "The rally has room for " + Math.Max(0, room) + " more soldiers.");
            var seat = rally.seats.Find(s => s.ownerId == actor.Id);
            if (seat == null) { seat = new RallySeat { ownerId = actor.Id, ownerName = actor.Name, joinedAt = t }; rally.seats.Add(seat); }
            foreach (var tr in troops) Merge(seat.troops, tr.unitId, tr.tier, tr.count);
            fx.TroopsOut.AddRange(troops);
            return WorldResult.Done(Total(troops) + " soldiers join " + rally.leaderName + "'s rally on " + rally.targetName + ".");
        }

        public static int RallyCount(Rally r) { int n = 0; foreach (var s in r.seats) n += Total(s.troops); return n; }

        /// <summary>Bot lords of the rally's alliance (the nearest few to the leader) answer with a quarter of their garrison.</summary>
        private static void BotsJoin(WorldData w, Rally r, long at)
        {
            r.botsJoined = true;
            var al = w.AllianceById(r.allianceId);
            if (al == null) return;
            var lead = w.Castle(r.leaderId);
            var bots = new List<WorldCastle>();
            foreach (var id in al.members) { var c = w.Castle(id); if (c != null && c.bot && c.id != r.leaderId) bots.Add(c); }
            if (lead != null) bots.Sort((a, b) => Dist(a, lead).CompareTo(Dist(b, lead)));
            int joined = 0;
            foreach (var b in bots)
            {
                if (joined >= BotJoiners) break;
                int room = r.cap - RallyCount(r);
                if (room <= 0) break;
                var give = new List<UnitCount>();
                foreach (var d in b.defense)
                {
                    int n = Math.Min(room - Total(give), d.count / 4);
                    if (n > 0) give.Add(new UnitCount { unitId = d.unitId, tier = d.tier, count = n });
                }
                if (Total(give) <= 0) continue;
                foreach (var g in give) Merge(b.defense, g.unitId, g.tier, -g.count);
                b.defense.RemoveAll(d => d.count <= 0);
                b.power = Power(b.defense, b.keepLevel);
                r.seats.Add(new RallySeat { ownerId = b.id, ownerName = b.lord, bot = true, troops = give, joinedAt = at });
                joined++;
            }
            if (joined > 0) Say(al, "", "", joined + " allies answered " + r.leaderName + "'s rally on " + r.targetName + ".", at, true);
        }

        /// <summary>The rally reaches its target and fights as one army; each seat's survivors and share of the loot go home in their own column.</summary>
        private static void LandRally(WorldData w, WorldData enemy, WorldActor actor, Rally r, WorldEffects fx)
        {
            w.rallies.Remove(r);
            long t = r.arrivesAt;
            var al = w.AllianceById(r.allianceId);
            WorldCastle foe = r.targetKind == "castle" ? enemy?.Castle(r.targetId) : null;
            AllianceStructure st = r.targetKind == "structure" ? w.structures.Find(s => s.id == r.targetId) : null;
            string why = r.targetKind == "castle"
                ? (foe == null ? "the keep is gone from the map" : !WarWindow.Judge(w.stateId, enemy.stateId, DateTimeOffset.FromUnixTimeSeconds(t)).Allowed ? "the war window closed before they arrived" : foe.shieldUntil > t ? foe.name + " was already shielded" : null)
                : (st == null ? "the structure was already razed" : null);
            if (why != null)
            {
                foreach (var s in r.seats) SeatHome(w, r, s, s.troops, null, t, why);
                if (al != null) Say(al, "", "", "The rally on " + r.targetName + " turned back: " + why + ".", t, true);
                return;
            }
            // one army of every seat's soldiers
            var sent = new Dictionary<string, int>();
            foreach (var s in r.seats) foreach (var tr in s.troops) { string k = tr.unitId + "#" + tr.tier; sent[k] = (sent.TryGetValue(k, out var n) ? n : 0) + tr.count; }
            var attackers = new List<ArmyStack>();
            foreach (var kv in sent) { var parts = kv.Key.Split('#'); attackers.Add(new ArmyStack { UnitId = parts[0], Tier = int.Parse(parts[1]), Count = kv.Value }); }
            var defense = foe != null ? foe.defense : st.defense;
            var defenders = new List<ArmyStack>();
            foreach (var d in defense) if (d.count > 0) defenders.Add(new ArmyStack { UnitId = d.unitId, Tier = d.tier, Count = d.count });
            int tx = foe != null ? foe.x : st.x, ty = foe != null ? foe.y : st.y;
            int seed = unchecked((int)Rng.HashString(r.id + ":" + r.targetId));
            bool leads = actor != null && actor.Id == r.leaderId;
            var report = BattleResolver.Resolve(attackers, defenders, Continents.Battlefield(Continents.At(tx, ty)), leads ? actor.Commander : null, seed, leads ? actor.Mods : null, null);
            var left = new Dictionary<string, int>();
            foreach (var line in report.Attacker) left[line.UnitId + "#" + line.Tier] = (left.TryGetValue(line.UnitId + "#" + line.Tier, out var n) ? n : 0) + line.Remaining;
            var lost = new List<UnitCount>();
            int killed = 0;
            foreach (var line in report.Defender)
            {
                if (line.Lost <= 0) continue;
                lost.Add(new UnitCount { unitId = line.UnitId, tier = line.Tier, count = line.Lost });
                killed += line.Lost * line.Tier;
            }
            foreach (var l in lost) Merge(defense, l.unitId, l.tier, -l.count);
            defense.RemoveAll(d => d.count <= 0);
            bool won = report.Winner == "attacker";
            var loot = new ResourceBag();
            if (foe != null)
            {
                foe.power = Power(foe.defense, foe.keepLevel);
                if (!foe.bot && lost.Count > 0) fx.DefenderLosses.Add(new DefenderLoss { TargetId = foe.id, Lost = lost });
                if (!foe.bot) Mail(enemy, foe.id, "battle", "Watch captain", "Rally on " + foe.name,
                    "A rally of " + w.stateName + " led by " + r.leaderName + (won ? " burned your keep" : " was thrown back from your walls") + ". You lost " + Total(lost) + " soldiers.", t);
                int points = killed * 3 + (won ? 80 + foe.keepLevel * 15 : 0);
                w.war.ourScore += points; enemy.war.theirScore += points;
                if (won) { foe.shieldUntil = t + ShieldSeconds; foreach (var l in LootFor("castle", foe.keepLevel)) loot = loot.Add(Bag(l, 2)); }
                Log(w.war, t, r.leaderName + "'s rally" + (won ? " burned " : " was thrown back from ") + foe.name + " (" + enemy.stateName + ").", points, true);
                Log(enemy.war, t, "A rally of " + w.stateName + (won ? " burned " : " was thrown back from ") + foe.name + ".", points, false);
                fx.EnemyChanged = true;
            }
            else
            {
                st.startedAt = t; st.regrow = 0; // the garrison regrows from the fight
                if (won)
                {
                    foreach (var l in LootFor("structure", StructureKind(st) == WorldObjectKind.AllianceFortress ? 10 : 5)) loot = loot.Add(Bag(l, 1));
                    w.structures.Remove(st);
                    var owner = w.AllianceById(st.allianceId);
                    if (owner != null) Say(owner, "", "", st.name + " was razed by a rally of " + (al != null ? "[" + al.tag + "]" : "raiders") + ". Its territory is lost.", t, true);
                }
            }
            // survivors and loot back to every seat, in proportion to what each sent
            int total = 0; foreach (var kv in sent) total += kv.Value;
            foreach (var s in r.seats)
            {
                var back = new List<UnitCount>();
                foreach (var tr in s.troops)
                {
                    string k = tr.unitId + "#" + tr.tier;
                    int keep = sent[k] > 0 ? (int)Math.Floor(tr.count * (double)(left.TryGetValue(k, out var n) ? n : 0) / sent[k]) : 0;
                    if (keep > 0) back.Add(new UnitCount { unitId = tr.unitId, tier = tr.tier, count = keep });
                }
                double share = total > 0 ? Total(s.troops) / (double)total : 0;
                // M13: each seat's share of the kills, and a letter to every lord in the rally
                Kills(w, s.ownerId, (int)Math.Round(killed * share), t);
                int sentHere = Total(s.troops), backHere = Total(back);
                var mine = new List<ResourceLine>();
                foreach (var l in Lines(loot)) { int a = (int)Math.Floor(l.amount * share); if (a > 0) mine.Add(new ResourceLine { id = l.id, amount = a }); }
                SeatHome(w, r, s, back, mine, t, won ? "victory" : "defeat");
                if (!s.bot) BattleMail(w, s.ownerId, (won ? "Rally victory at " : "Rally defeat at ") + r.targetName, report, (int)Math.Round(killed * share), sentHere - backHere, LootText(mine), t);
            }
            var title = (won ? "Rally victory at " : "Rally defeat at ") + r.targetName;
            if (al != null) Say(al, "", "", title + " (" + RallyCount(r) + " soldiers, " + r.seats.Count + " lords).", t, true);
            if (actor != null && r.seats.Exists(s => s.ownerId == actor.Id))
            {
                fx.Battle = report; fx.BattleTitle = title;
                fx.Battles.Add(new WorldBattle { Report = report, Title = title });
            }
        }

        private static ResourceBag Bag(ResourceLine l, int mul)
            => Enum.TryParse<ResourceId>(l.id, true, out var id) ? ResourceBag.Of((id, (decimal)(l.amount * mul))) : new ResourceBag();

        private static void SeatHome(WorldData w, Rally r, RallySeat s, List<UnitCount> troops, List<ResourceLine> loot, long t, string note)
        {
            var home = w.Castle(s.ownerId);
            int hx = home != null ? home.x : r.fromX, hy = home != null ? home.y : r.fromY;
            double tiles = Math.Sqrt((double)(hx - r.toX) * (hx - r.toX) + (double)(hy - r.toY) * (hy - r.toY));
            int travel = r.targetKind == "castle" ? RaidMarchSeconds : MarchSeconds(tiles);
            Homeward(w, s.ownerId, s.ownerName, s.bot, "rally", r.targetKind, r.targetId, r.targetName, r.toX, r.toY, hx, hy, troops, loot, t, travel, note);
        }

        // ---------------- territory ----------------

        private static WorldResult BuildStructure(WorldData w, WorldActor actor, WorldRequest req, CityState city, long t, WorldEffects fx)
        {
            var me = w.Castle(actor.Id);
            var al = w.AllianceById(me.allianceId);
            if (al == null) return WorldResult.Fail("no_alliance", "Towers and fortresses belong to an alliance: join one first.");
            var kind = req.kind == "fortress" ? WorldObjectKind.AllianceFortress : WorldObjectKind.AllianceTower;
            var ours = w.structures.FindAll(s => s.allianceId == al.id);
            int towers = ours.FindAll(s => StructureKind(s) == WorldObjectKind.AllianceTower).Count;
            if (kind == WorldObjectKind.AllianceTower && towers >= MaxTowers(al)) return WorldResult.Fail("limit", "Your alliance holds " + towers + " towers, its most for " + al.members.Count + " members.");
            if (kind == WorldObjectKind.AllianceFortress)
            {
                if (ours.Exists(s => StructureKind(s) == WorldObjectKind.AllianceFortress)) return WorldResult.Fail("limit", "An alliance raises one fortress.");
                if (!ours.Exists(s => StructureKind(s) == WorldObjectKind.AllianceTower && Built(s, t))) return WorldResult.Fail("needs_tower", "Finish a tower first; the fortress stands on held ground.");
            }
            if (req.x < 0 || req.y < 0) return WorldResult.Fail("bad_request", "Pick the tile for its corner.");
            var occ = Occupancy(w);
            string why = occ.Check(kind, req.x, req.y);
            var f = WorldGrid.Footprint(kind);
            if (why == "occupied") return WorldResult.Fail("occupied", "Those tiles are taken. A " + (kind == WorldObjectKind.AllianceFortress ? "fortress needs 4x4" : "tower needs 2x2") + " free tiles.");
            if (why == "terrain") return WorldResult.Fail("terrain", "It cannot stand on open water.");
            if (why.Length > 0) return WorldResult.Fail(why, "It cannot stand there.");
            var s = NewStructure(w, al, kind, req.x, req.y, actor.Id, t, kind == WorldObjectKind.AllianceFortress ? FortressSeconds : TowerSeconds);
            var rival = ClaimClash(w, s, al.id);
            if (rival != null) return WorldResult.Fail("territory", "Too close to " + rival.name + ": territories may not overlap.");
            var claim = ClaimRect(s);
            if (ours.Count == 0)
            {
                bool home = false;
                foreach (var id in al.members) { var c = w.Castle(id); if (c != null && claim.Contains(c.x, c.y)) home = true; }
                if (!home) return WorldResult.Fail("not_connected", "The first tower must stand by a member's keep (within " + TowerClaim + " tiles).");
            }
            else
            {
                bool touches = false;
                foreach (var o in ours) if (ClaimRect(o).Overlaps(claim)) touches = true;
                if (!touches) return WorldResult.Fail("not_connected", "New ground must touch your alliance's territory.");
            }
            var cost = StructureCost(kind);
            if (city != null && !city.Resources.CanAfford(cost)) return WorldResult.Fail(RuleCodes.CannotAfford, "It costs " + (int)cost[ResourceId.Stone] + " stone, " + (int)cost[ResourceId.Lumber] + " lumber and " + (int)cost[ResourceId.Gold] + " gold.");
            w.structures.Add(s);
            fx.Spent = fx.Spent.Add(cost);
            Say(al, "", "", actor.Name + " began " + s.name + " at " + WorldGrid.FormatCoords(s.x, s.y) + ".", t, true);
            EventPoints(w, actor.Id, actor.Name, "watch", 100, t); // M13: The Long Watch
            return WorldResult.Done(s.name + " rises at " + WorldGrid.FormatCoords(s.x, s.y) + " (" + f.w + "x" + f.h + " tiles). Its territory holds once it is finished.");
        }

        private static WorldResult Demolish(WorldData w, WorldActor actor, WorldRequest req, long t)
        {
            var me = w.Castle(actor.Id);
            var al = w.AllianceById(me.allianceId);
            var s = w.structures.Find(x => x.id == req.targetId);
            if (s == null || al == null || s.allianceId != al.id) return WorldResult.Fail(RuleCodes.NotFound, "That is not your alliance's.");
            if (al.leaderId != actor.Id && s.builderId != actor.Id) return WorldResult.Fail("not_leader", "Only its builder or the alliance leader can pull it down.");
            if (w.rallies.Exists(r => r.targetId == s.id)) return WorldResult.Fail("under_attack", "A rally is marching on it.");
            w.structures.Remove(s);
            Say(al, "", "", actor.Name + " pulled down " + s.name + ".", t, true);
            return WorldResult.Done(s.name + " is pulled down; its ground is free.");
        }

        // ---------------- view ----------------

        private static void ViewWar(WorldView v, WorldData w, WorldActor actor, WorldCastle me, Alliance al, long t, List<(int cx, int cy)> chunks)
        {
            v.watchtowerLevel = actor.WatchtowerLevel;
            v.scoutFood = ScoutFood;
            v.scoutPrecision = ScoutPrecision(actor.WatchtowerLevel);
            v.rallyCap = RallyCap(actor.KeepLevel);
            v.towerLimit = MaxTowers(al);
            int minX = int.MaxValue, minY = int.MaxValue, maxX = 0, maxY = 0;
            foreach (var c in chunks)
            {
                minX = Math.Min(minX, c.cx * WorldGrid.ChunkTiles); minY = Math.Min(minY, c.cy * WorldGrid.ChunkTiles);
                maxX = Math.Max(maxX, (c.cx + 1) * WorldGrid.ChunkTiles); maxY = Math.Max(maxY, (c.cy + 1) * WorldGrid.ChunkTiles);
            }
            var area = new TileRect(minX, minY, Math.Max(0, maxX - minX), Math.Max(0, maxY - minY));
            // the six rival structures nearest your keep are always listed too (rally and scout targets)
            var rivals = w.structures.FindAll(s => al == null || s.allianceId != al.id);
            long D(AllianceStructure s) => (long)(s.x - me.x) * (s.x - me.x) + (long)(s.y - me.y) * (s.y - me.y);
            rivals.Sort((a, b) => D(a).CompareTo(D(b)));
            var near = new HashSet<string>();
            for (int i = 0; i < rivals.Count && i < 6; i++) near.Add(rivals[i].id);
            foreach (var s in w.structures)
            {
                var claim = ClaimRect(s);
                bool mine = al != null && s.allianceId == al.id;
                if (!mine && !near.Contains(s.id) && !claim.Overlaps(area)) continue;
                var owner = w.AllianceById(s.allianceId);
                var f = WorldGrid.Footprint(StructureKind(s));
                bool built = Built(s, t);
                v.structures.Add(new StructureView
                {
                    id = s.id, allianceId = s.allianceId, tag = owner != null ? owner.tag : "", kind = s.kind, name = s.name, x = s.x, y = s.y, w = f.w, h = f.h,
                    claim = Claim(StructureKind(s)), built = built, finishesIn = built ? 0 : (int)(s.finishesAt - t), mine = mine,
                    defenders = mine ? Total(s.defense) : 0, distance = (int)Math.Round(Math.Sqrt((double)(s.x - me.x) * (s.x - me.x) + (double)(s.y - me.y) * (s.y - me.y)))
                });
                if (built) v.territories.Add(new TerritoryView { allianceId = s.allianceId, tag = owner != null ? owner.tag : "", structureId = s.id, x = claim.X, y = claim.Y, w = claim.W, h = claim.H, mine = mine });
            }
            var here = TerritoryAt(w, me.x, me.y, t);
            v.territoryHere = here != null ? here.allianceId : "";
            foreach (var r in w.rallies)
            {
                if (al == null || r.allianceId != al.id) continue;
                var rv = new RallyView
                {
                    id = r.id, leaderName = r.leaderName, targetKind = r.targetKind, targetId = r.targetId, targetName = r.targetName, phase = t < r.musterEndsAt ? "mustering" : "marching",
                    musterEndsAt = r.musterEndsAt, arrivesAt = r.arrivesAt, count = RallyCount(r), cap = r.cap, leader = r.leaderId == actor.Id, joined = r.seats.Exists(s => s.ownerId == actor.Id),
                    toX = r.toX, toY = r.toY, fromX = r.fromX, fromY = r.fromY
                };
                foreach (var s in r.seats) rv.seats.Add(new RallySeatView { name = s.ownerName, count = Total(s.troops), bot = s.bot, you = s.ownerId == actor.Id });
                v.rallies.Add(rv);
            }
            foreach (var m in w.marches)
            {
                if (m.ownerId != actor.Id) continue;
                string loot = "";
                foreach (var l in m.loot) loot += (loot.Length > 0 ? ", " : "") + l.amount + " " + l.id;
                v.columns.Add(new MarchView
                {
                    id = m.id, kind = m.kind, origin = m.origin, targetId = m.targetId, targetName = m.targetName, targetKind = m.targetKind, count = Total(m.troops),
                    departsAt = m.departsAt, arrivesAt = m.arrivesAt, fromX = m.fromX, fromY = m.fromY, toX = m.toX, toY = m.toY, loot = loot, note = m.note, troops = Copy(m.troops)
                });
            }
            for (int i = w.scoutReports.Count - 1; i >= 0; i--) if (w.scoutReports[i].ownerId == actor.Id) v.scoutReports.Add(w.scoutReports[i]);
        }
    }
}
