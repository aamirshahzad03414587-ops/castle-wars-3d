using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CastleWars.Simulation;
using UnityEngine;
using Terrain = CastleWars.Simulation.Terrain;

namespace CastleWars.Client
{
    /// <summary>
    /// The on-device realm used when no Castle Wars server is configured (the phone build's default).
    /// It answers the same routes as the ASP.NET API with the same shared rules (CityEngine, TrainingRules,
    /// MarchMath, BattleResolver, NpcCamps, HeroForge) and the same JSON shapes, and saves to persistentDataPath.
    /// It is single-player: other castles, states and weekly wars need the online server.
    /// </summary>
    public sealed class OfflineRealm
    {
        [Serializable] private class SavedBuilding { public string id; public string kind; public int level; public int x; public int y; public long finishesAt; public int rotation; public int legacyX = -1; public int legacyY = -1; }
        [Serializable] private class SavedAmount { public string id; public string amount; }
        [Serializable] private class SavedStack { public string unitId; public int tier; public int count; }
        [Serializable] private class SavedOrder { public string id; public string unitId; public int tier; public int count; public string hall; public long finishesAt; }
        [Serializable] private class SavedNpc { public string id; public string campId; public string name; public int x; public int y; public string terrain; public int level; public bool defeated; public SavedStack[] troops; }
        [Serializable] private class SavedMarch { public string id; public string npcId; public long departsAt; public long arrivesAt; public SavedStack[] troops; public bool hasCommander; }
        [Serializable] private class SavedCommander { public string id; public string name; public string title; public string role; public string rarity; public int attack; public int defense; public int health; public int armyBoost; public int power; public string abilityName; public string abilityType; public int abilityDamage; public int abilityCooldown; public int abilityBonus; }
        [Serializable] private class SavedKey { public string key; public string json; }

        [Serializable]
        private class Save
        {
            public int version = 1;
            public string accountId;
            public string deviceId;
            public string displayName;
            public long lastResourceAt;
            /// <summary>M10b: ticks when food and water both ran dry, 0 when not.</summary>
            public long starvedSince;
            /// <summary>M10b: phone saves from before water get 300 water once (mirrors the server migration).</summary>
            public bool waterGranted;
            /// <summary>M10c: 0 or 1 = a phone save on the old 24 grid (moved into the 128 frame on read), 2 = frame tiles.</summary>
            public int gridVersion;
            public int gridSize;
            public SavedBuilding[] buildings;
            public SavedAmount[] resources;
            public SavedStack[] troops;
            public SavedOrder[] training;
            public SavedNpc[] npcs;
            public bool hasMarch;
            public SavedMarch march;
            public bool hasCommander;
            public SavedCommander commander;
            public string lastReportJson;
            public SavedKey[] keys;
            public bool hasProgress;
            public Progress progress;
            public bool hasWorld;
            public WorldData world;
            public WorldData enemy;
        }

        [Serializable] private class ReportOut { public string marchId; public string npcId; public string npcName; public ReportBodyOut report; public CostDto[] rewards; }
        [Serializable] private class ReportBodyOut { public int seed; public string winner; public string terrain; public string commanderName; public string summary; public RoundDto[] rounds; public CasualtyDto[] attacker; public CasualtyDto[] defender; }

        public Func<DateTimeOffset> Clock = () => DateTimeOffset.UtcNow;
        public static string SavePath => Path.Combine(Application.persistentDataPath, "castlewars-realm.json");
        private Save _save;

        public bool HasSave => File.Exists(SavePath);

        public void Reset()
        {
            if (File.Exists(SavePath)) File.Delete(SavePath);
            _save = null;
        }

        // ---------------- routes ----------------

        public string Handle(string method, string path, string body, string key)
        {
            try
            {
                if (path == "/api/auth/guest") return Guest(body);
                if (path == "/api/auth/register" || path == "/api/auth/login") return Error("offline", "Email accounts need the online server. Use Play to keep a kingdom on this phone.");
                Load();
                if (_save == null) return Error("unauthorized", "Start a kingdom first.");
                if (!string.IsNullOrEmpty(key) && _save.keys != null)
                {
                    var stored = _save.keys.FirstOrDefault(k => k.key == key);
                    if (stored != null) return stored.json;
                }
                string result;
                if (method == "GET" && path == "/api/city") result = City(null);
                else if (path == "/api/city/collect") result = City("collect");
                else if (path == "/api/city/buildings") result = Place(body);
                else if (path.StartsWith("/api/city/buildings/") && path.EndsWith("/upgrade")) result = Upgrade(path.Substring(20, path.Length - 28));
                else if (path.StartsWith("/api/city/buildings/") && path.EndsWith("/rotate")) result = Rotate(path.Substring(20, path.Length - 27), body);
                else if (path.StartsWith("/api/city/buildings/") && path.EndsWith("/cancel")) result = Works(path.Substring(20, path.Length - 27), "cancel", body);
                else if (path.StartsWith("/api/city/buildings/") && path.EndsWith("/demolish")) result = Works(path.Substring(20, path.Length - 29), "demolish", body);
                else if (path.StartsWith("/api/city/buildings/") && path.EndsWith("/move")) result = Works(path.Substring(20, path.Length - 25), "move", body);
                else if (path == "/api/city/land/unlock") result = UnlockLand();
                else if (method == "GET" && path == "/api/field") result = Field();
                else if (path == "/api/field/train") result = Train(body);
                else if (path == "/api/field/commander") result = Appoint(body);
                else if (path == "/api/field/march") result = March(body);
                else if (method == "GET" && path == "/api/progress") result = ProgressGet();
                else if (path == "/api/progress") result = ProgressPost(body);
                else if (method == "GET" && (path == "/api/world" || path.StartsWith("/api/world?"))) result = WorldRun(null, Query(path, "x"), Query(path, "y"));
                else if (path == "/api/world") result = WorldRun(JsonUtility.FromJson<WorldRequest>(string.IsNullOrEmpty(body) ? "{}" : body));
                else return Error("not_found", "This route is not available offline: " + path);
                if (!string.IsNullOrEmpty(key) && !IsError(result))
                {
                    var keys = new List<SavedKey>(_save.keys ?? new SavedKey[0]) { new SavedKey { key = key, json = result } };
                    if (keys.Count > 64) keys.RemoveRange(0, keys.Count - 64);
                    _save.keys = keys.ToArray();
                }
                Persist();
                return result;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return Error("internal", "The realm stumbled: " + ex.Message);
            }
        }

        private string Guest(string body)
        {
            var req = JsonUtility.FromJson<GuestRequestDto>(body ?? "{}");
            Load();
            if (_save == null)
            {
                var now = Clock();
                var state = CityEngine.CreateNew(now, Guid.NewGuid());
                _save = new Save
                {
                    accountId = Guid.NewGuid().ToString(),
                    deviceId = req != null ? req.deviceId : "",
                    displayName = req != null && !string.IsNullOrWhiteSpace(req.displayName) ? req.displayName.Trim() : "Lord of the Keep",
                    npcs = NpcCamps.ForNewCity().Select(c => new SavedNpc
                    {
                        id = Guid.NewGuid().ToString(),
                        campId = c.CampId,
                        name = c.Name,
                        x = c.X,
                        y = c.Y,
                        terrain = c.Terrain.ToString(),
                        level = c.Level,
                        defeated = false,
                        troops = c.Troops.Select(t => new SavedStack { unitId = t.UnitId, tier = t.Tier, count = t.Count }).ToArray()
                    }).ToArray(),
                    troops = new SavedStack[0],
                    training = new SavedOrder[0],
                    keys = new SavedKey[0]
                };
                WriteState(state);
                Persist();
            }
            var auth = new AuthDto
            {
                accessToken = "offline:" + _save.accountId,
                refreshToken = "",
                expiresAt = Clock().AddYears(10).ToString("o"),
                accountId = _save.accountId,
                displayName = _save.displayName,
                isGuest = true,
                stateId = "state-1"
            };
            return JsonUtility.ToJson(auth);
        }

        private string City(string action)
        {
            var now = Clock();
            ResolveDue(now);
            var state = ReadState();
            var settled = CityEngine.Settle(state, now);
            var p = Prog();
            var bonus = Research.ProductionBonus(p, settled.Accrued, settled.State);
            if (bonus.AnyNonZero()) settled.State.Resources = settled.State.Resources.Add(bonus);
            Quests.Record(p, QuestEvent.Login, 1, now);
            if (action == "collect") Quests.Record(p, QuestEvent.Collect, 1, now);
            WriteState(settled.State);
            var payload = Map(settled.State, now);
            if (action == null) return JsonUtility.ToJson(payload);
            return JsonUtility.ToJson(new MutationDto { replayed = false, city = payload });
        }

        private string Place(string body)
        {
            var req = JsonUtility.FromJson<PlaceRequestDto>(body ?? "{}");
            if (req == null || !BuildingCatalog.TryGet(req.buildingId ?? "", out var def)) return Error(RuleCodes.UnknownBuilding, "That building is not in the ledger.");
            var now = Clock();
            ResolveDue(now);
            var action = CityEngine.Place(ReadState(), Guid.NewGuid(), def.Id, req.x, req.y, now, req.rotation);
            return Mutation(action, now);
        }

        private string Rotate(string id, string body)
        {
            if (!Guid.TryParse(id, out var guid)) return Error(RuleCodes.NotFound, "That hall is not in this city.");
            var req = JsonUtility.FromJson<RotateRequestDto>(body ?? "{}") ?? new RotateRequestDto();
            var now = Clock();
            ResolveDue(now);
            return Mutation(CityEngine.Rotate(ReadState(), guid, req.rotation, now), now);
        }

        /// <summary>M15 offline: the same CityEngine rules the server runs for cancel, demolish and move.</summary>
        private string Works(string id, string what, string body)
        {
            if (!Guid.TryParse(id, out var guid)) return Error(RuleCodes.NotFound, "That hall is not in this city.");
            var now = Clock();
            ResolveDue(now);
            var state = ReadState();
            if (what == "cancel") return Mutation(CityEngine.CancelWork(state, guid, now), now, false);
            if (what == "demolish") return Mutation(CityEngine.Demolish(state, guid, now), now, false);
            var req = JsonUtility.FromJson<MoveRequestDto>(string.IsNullOrEmpty(body) ? "{}" : body) ?? new MoveRequestDto();
            return Mutation(CityEngine.Move(state, guid, req.x, req.y, req.rotation, now), now, false);
        }

        private string UnlockLand()
        {
            var now = Clock();
            ResolveDue(now);
            return Mutation(CityEngine.UnlockLand(ReadState(), now), now);
        }

        private string Upgrade(string id)
        {
            if (!Guid.TryParse(id, out var guid)) return Error(RuleCodes.NotFound, "That hall is not in this city.");
            var now = Clock();
            ResolveDue(now);
            var action = CityEngine.Upgrade(ReadState(), guid, now);
            return Mutation(action, now);
        }

        private string Mutation(ActionResult action, DateTimeOffset now, bool counts = true)
        {
            if (!action.Ok)
            {
                return JsonUtility.ToJson(new MutationDto { error = action.Code, message = action.Message, city = Map(action.State, now) });
            }
            WriteState(action.State);
            if (counts) Quests.Record(Prog(), QuestEvent.Upgrade, 1, now);
            return JsonUtility.ToJson(new MutationDto { replayed = false, city = Map(action.State, now) });
        }

        private string Field()
        {
            var now = Clock();
            ResolveDue(now);
            return JsonUtility.ToJson(Snapshot(now));
        }

        private string Train(string body)
        {
            var req = JsonUtility.FromJson<StackDto>(body ?? "{}");
            var now = Clock();
            ResolveDue(now);
            if (req == null || !UnitCatalog.TryGet(req.unitId ?? "", out var unit) || !TrainingRules.IsDrillClass(unit.Class)) return Error("not_trainable", "That troop type does not exist. Train archers, swordsmen, cavalry or spearmen.");
            if (req.count < 1 || req.count > TrainingRules.MaxCount || req.tier < 1 || req.tier > TroopTiers.MaxTier) return Error("bad_request", "Send a company of 1 to 200 at a tier from 1 to 6.");
            var state = CityEngine.Settle(ReadState(), now).State;
            int castle = Level(state, BuildingId.RoyalCastle);
            int hall = Level(state, unit.Hall);
            if (hall < 1) return Error("prerequisites", BuildingCatalog.Get(unit.Hall).Name + " has to be standing first.");
            if (!UnitMath.CanTrain(castle, hall, unit, req.tier)) return Error("prerequisites", unit.Name + " tier " + req.tier + " is still locked.");
            var queued = (_save.training ?? new SavedOrder[0]).Where(o => o.hall == unit.Hall.ToString()).ToList();
            if (queued.Count >= TrainingRules.QueueSlots(hall)) return Error("queue_full", "That yard's drill queue is full.");
            var cost = UnitMath.TrainCost(unit, req.count, req.tier);
            if (!state.Resources.CanAfford(cost)) return Error("insufficient_resources", "The stores cannot cover that company.");
            state.Resources = state.Resources.Spend(cost);
            WriteState(state);
            var finish = TrainingRules.ScheduleFinish(queued.Select(o => new TrainingOrder { Id = Guid.Parse(o.id), FinishesAt = new DateTimeOffset(o.finishesAt, TimeSpan.Zero) }).ToList(), now, Research.Faster(Prog(), "training_speed", TrainingRules.DurationSeconds(unit, req.count, hall)));
            var list = new List<SavedOrder>(_save.training ?? new SavedOrder[0])
            {
                new SavedOrder { id = Guid.NewGuid().ToString(), unitId = unit.Id, tier = req.tier, count = req.count, hall = unit.Hall.ToString(), finishesAt = finish.UtcTicks }
            };
            _save.training = list.ToArray();
            Quests.Record(Prog(), QuestEvent.Train, req.count, now);
            return JsonUtility.ToJson(Snapshot(now));
        }

        private string Appoint(string body)
        {
            var req = JsonUtility.FromJson<AppointDto>(body ?? "{}");
            var now = Clock();
            ResolveDue(now);
            if (_save.hasCommander) return Error("duplicate", "You already have a commander. This build keeps a single appointment.");
            var state = ReadState();
            var cost = ResourceBag.Of((ResourceId.Tickets, 1m));
            if (!state.Resources.CanAfford(cost)) return Error("insufficient_resources", "Appointing a commander takes one ticket.");
            var hero = HeroForge.FromDescription(req == null || string.IsNullOrWhiteSpace(req.description) ? "a warden of the ruined gate" : req.description, HeroRarity.Rare, new AbilitySignature[0]);
            state.Resources = state.Resources.Spend(cost);
            WriteState(state);
            _save.hasCommander = true;
            _save.commander = new SavedCommander
            {
                id = Guid.NewGuid().ToString(), name = hero.Name, title = hero.Title, role = hero.Role.ToString(), rarity = hero.Rarity.ToString(),
                attack = hero.Attack, defense = hero.Defense, health = hero.Health, armyBoost = hero.ArmyBoost, power = hero.Power,
                abilityName = hero.Ability.Name, abilityType = hero.Ability.Type.ToString(), abilityDamage = hero.Ability.Damage,
                abilityCooldown = hero.Ability.CooldownSec, abilityBonus = hero.Ability.Bonus
            };
            return JsonUtility.ToJson(Snapshot(now));
        }

        [Serializable] private class MarchBody { public string npcId; public StackDto[] stacks; }

        private string March(string body)
        {
            var req = JsonUtility.FromJson<MarchBody>(body ?? "{}");
            var now = Clock();
            ResolveDue(now);
            if (_save.hasMarch) return Error("busy", "A company is already on the road.");
            var npc = (_save.npcs ?? new SavedNpc[0]).FirstOrDefault(n => n.id == (req != null ? req.npcId : ""));
            if (npc == null) return Error("not_found", "That camp is not on your map.");
            if (npc.defeated) return Error("defeated", "That camp is already broken.");
            var wanted = new List<ArmyStack>();
            if (req.stacks != null)
            {
                foreach (var s in req.stacks)
                {
                    if (s == null || s.count <= 0) continue;
                    if (!UnitCatalog.TryGet(s.unitId ?? "", out var unit) || !TrainingRules.IsDrillClass(unit.Class)) return Error("not_trainable", "That troop type does not exist. March archers, swordsmen, cavalry or spearmen.");
                    wanted.Add(new ArmyStack { UnitId = unit.Id, Tier = s.tier, Count = s.count });
                }
            }
            if (wanted.Count == 0) return Error("bad_request", "Send at least one soldier.");
            var troops = new List<SavedStack>(_save.troops ?? new SavedStack[0]);
            foreach (var w in wanted)
            {
                var row = troops.FirstOrDefault(t => t.unitId == w.UnitId && t.tier == w.Tier);
                if (row == null || row.count < w.Count) return Error("insufficient_troops", "You don't have those soldiers at home.");
            }
            foreach (var w in wanted)
            {
                var row = troops.First(t => t.unitId == w.UnitId && t.tier == w.Tier);
                row.count -= w.Count;
                if (row.count == 0) troops.Remove(row);
            }
            _save.troops = troops.ToArray();
            int seconds = Research.Faster(Prog(), "march_speed", MarchMath.TravelSeconds(MarchMath.Distance(npc.x, npc.y), MarchMath.SlowestSpeed(wanted)));
            _save.hasMarch = true;
            _save.march = new SavedMarch
            {
                id = Guid.NewGuid().ToString(),
                npcId = npc.id,
                departsAt = now.UtcTicks,
                arrivesAt = now.AddSeconds(seconds).UtcTicks,
                troops = wanted.Select(w => new SavedStack { unitId = w.UnitId, tier = w.Tier, count = w.Count }).ToArray(),
                hasCommander = _save.hasCommander || ProgressionDesk.Commander(Prog()) != null
            };
            ProgressionDesk.AfterMarch(Prog()); // M11 (T14)
            return JsonUtility.ToJson(Snapshot(now));
        }

        // ---------------- clock-driven resolution ----------------

        private void ResolveDue(DateTimeOffset now)
        {
            var orders = new List<SavedOrder>(_save.training ?? new SavedOrder[0]);
            foreach (var o in orders.Where(o => o.finishesAt <= now.UtcTicks).OrderBy(o => o.finishesAt).ToList())
            {
                AddTroops(o.unitId, o.tier, o.count);
                orders.Remove(o);
            }
            _save.training = orders.ToArray();
            foreach (var healed in ProgressionDesk.Tick(Prog(), now).TroopsHome) AddTroops(healed.unitId, healed.tier, healed.count);
            if (_save.hasMarch && _save.march != null && _save.march.arrivesAt <= now.UtcTicks)
            {
                var march = _save.march;
                var npc = _save.npcs.First(n => n.id == march.npcId);
                if (!Enum.TryParse(npc.terrain, out Terrain terrain)) terrain = Terrain.Plains;
                var prog = Prog();
                CommanderEffect effect = march.hasCommander ? ProgressionDesk.Commander(prog) : null;
                if (effect == null && march.hasCommander && _save.hasCommander)
                {
                    var c = _save.commander;
                    effect = new CommanderEffect
                    {
                        Name = c.name, ArmyBoost = c.armyBoost, AbilityType = (AbilityType)Enum.Parse(typeof(AbilityType), c.abilityType),
                        AbilityDamage = c.abilityDamage, AbilityCooldown = c.abilityCooldown, AbilityBonus = c.abilityBonus
                    };
                }
                var attackers = march.troops.Select(t => new ArmyStack { UnitId = t.unitId, Tier = t.tier, Count = t.count }).ToList();
                var defenders = npc.troops.Where(t => t.count > 0).Select(t => new ArmyStack { UnitId = t.unitId, Tier = t.tier, Count = t.count }).ToList();
                int seed = Math.Abs(march.id.GetHashCode());
                var report = BattleResolver.Resolve(attackers, defenders, terrain, effect, seed, Research.Modifiers(prog, false), null);
                foreach (var line in report.Attacker) if (line.Remaining > 0) AddTroops(line.UnitId, line.Tier, line.Remaining);
                var reward = new ResourceBag();
                if (report.Winner == "attacker" && !npc.defeated)
                {
                    npc.defeated = true;
                    reward = NpcCamps.VictoryLoot(npc.level);
                    var state = ReadState();
                    state.Resources = state.Resources.Add(reward);
                    WriteState(state);
                }
                var output = new ReportOut
                {
                    marchId = march.id,
                    npcId = npc.id,
                    npcName = npc.name,
                    rewards = Costs(reward),
                    report = Body(report)
                };
                _save.lastReportJson = JsonUtility.ToJson(output);
                var fallen = BattleTitle(npc.name, report.Winner);
                ProgressionDesk.AfterBattle(prog, report, fallen, Level(ReadState(), BuildingId.Hospital), _save.lastReportJson, now);
                _save.hasMarch = false;
                _save.march = null;
            }
        }

        private static ReportBodyOut Body(BattleReport report) => new ReportBodyOut
        {
            seed = report.Seed,
            winner = report.Winner,
            terrain = report.Terrain.ToString(),
            commanderName = report.CommanderName ?? "",
            summary = report.Summary ?? "",
            rounds = report.Rounds.Select(r => new RoundDto { number = r.Number, attackerDamage = r.AttackerDamage, defenderDamage = r.DefenderDamage, attackerMorale = r.AttackerMorale, defenderMorale = r.DefenderMorale, note = r.Note }).ToArray(),
            attacker = report.Attacker.Select(Casualty).ToArray(),
            defender = report.Defender.Select(Casualty).ToArray()
        };

        private static string BattleTitle(string camp, string winner) => (winner == "attacker" ? "Victory at " : "Defeat at ") + camp;

        // ---------------- progression (shared ProgressionDesk) ----------------

        private Progress Prog()
        {
            if (!_save.hasProgress || _save.progress == null) { _save.progress = Progress.CreateNew(); _save.hasProgress = true; }
            _save.progress.Normalise();
            return _save.progress;
        }

        private string ProgressGet()
        {
            var now = Clock();
            ResolveDue(now);
            var state = CityEngine.Settle(ReadState(), now).State;
            WriteState(state);
            return JsonUtility.ToJson(new DeskReply { progress = ProgressionDesk.View(Prog(), state, now, Timers(state, now)) });
        }

        private string ProgressPost(string body)
        {
            var req = JsonUtility.FromJson<DeskRequest>(string.IsNullOrEmpty(body) ? "{}" : body);
            var now = Clock();
            ResolveDue(now);
            var state = CityEngine.Settle(ReadState(), now).State;
            var p = Prog();
            int seed = unchecked((int)Rng.HashString(_save.accountId + ":" + now.UtcTicks));
            var timers = Timers(state, now);
            var fx = ProgressionDesk.Apply(p, req, state, now, seed, out var result, timers);
            foreach (var t in fx.TroopsHome) AddTroops(t.unitId, t.tier, t.count);
            if (!result.Ok)
            {
                WriteState(state);
                return JsonUtility.ToJson(new DeskReply { error = result.Code ?? "rejected", message = result.Message ?? "Rejected.", progress = ProgressionDesk.View(p, state, now, timers) });
            }
            if (fx.Spent.AnyNonZero()) state.Resources = state.Resources.Spend(fx.Spent);
            if (fx.Granted.AnyNonZero()) state.Resources = state.Resources.Add(fx.Granted);
            foreach (var t in result.Troops) AddTroops(t.unitId, t.tier, t.count);
            if (req.action == "heal") foreach (var t in p.healJob.troops) Quests.Record(p, QuestEvent.Heal, t.count, now);
            ApplySpeedUps(state, fx, now);
            WriteState(CityEngine.Settle(state, now).State);
            ResolveDue(now); // training a speed-up finished comes home now
            state = ReadState();
            return JsonUtility.ToJson(new DeskReply
            {
                newHeroes = result.Heroes, granted = ProgressionDesk.Lines(fx.Granted), ticketsGranted = result.TicketsGranted,
                itemsGranted = result.ItemsGranted, secondsSaved = result.SecondsSaved,
                progress = ProgressionDesk.View(p, state, now, Timers(state, now))
            });
        }

        private DeskTimers Timers(CityState state, DateTimeOffset now)
        {
            var orders = (_save.training ?? new SavedOrder[0]).Select(o => (new DateTimeOffset(o.finishesAt, TimeSpan.Zero), o.count + " " + o.unitId + " (" + o.hall + ")"));
            return ProgressionDesk.Timers(state, orders, now);
        }

        /// <summary>Same rule as the server: the soonest build, and every order in the hall with the longest queue.</summary>
        private void ApplySpeedUps(CityState state, DeskEffects fx, DateTimeOffset now)
        {
            if (fx.BuildSecondsSaved > 0)
            {
                var job = state.Buildings.Where(b => b.FinishesAt.HasValue && b.FinishesAt > now).OrderBy(b => b.FinishesAt).FirstOrDefault();
                if (job != null) { var t = job.FinishesAt.Value.AddSeconds(-fx.BuildSecondsSaved); job.FinishesAt = t < now ? now : t; }
            }
            if (fx.TrainSecondsSaved > 0 && _save.training != null && _save.training.Length > 0)
            {
                long nowTicks = now.UtcTicks;
                var live = _save.training.Where(o => o.finishesAt > nowTicks).ToList();
                if (live.Count == 0) return;
                string hall = live.OrderByDescending(o => o.finishesAt).First().hall;
                long cut = TimeSpan.FromSeconds(fx.TrainSecondsSaved).Ticks;
                foreach (var o in live.Where(o => o.hall == hall)) o.finishesAt = Math.Max(nowTicks, o.finishesAt - cut);
            }
        }


        // ---------------- alliances, state map and the weekly war (shared WorldDesk, bot lords offline) ----------------

        /// <summary>Offline the state is the player plus about 960 seeded bot lords, and the war partner is a 1,000-bot border state.
        /// Bot lords chat, ask for help, help back, send reinforcements and raid during the war window, all from the shared desk.</summary>
        private void EnsureWorld(DateTimeOffset now)
        {
            if (_save.hasWorld && _save.world != null && _save.enemy != null && _save.world.castles.Count > 0) { _save.world.Normalise(); _save.enemy.Normalise(); return; }
            int seed = unchecked((int)Rng.HashString(_save.accountId));
            _save.world = WorldDesk.Generate("state-1", KingdomRules.StateName(1) + " (this phone)", 1, KingdomRules.DefaultCastleCap - 40, seed, now, false);
            _save.enemy = WorldDesk.Generate("state-2", KingdomRules.StateName(2) + " (bots)", 2, KingdomRules.DefaultCastleCap, seed ^ 0x5bd1e995, now, true);
            WorldDesk.Register(_save.world, _save.accountId, _save.displayName);
            _save.hasWorld = true;
        }

        /// <summary>An int from a "?x=1&amp;y=2" query, or -1.</summary>
        private static int Query(string path, string name)
        {
            int q = path.IndexOf('?');
            if (q < 0) return -1;
            foreach (var part in path.Substring(q + 1).Split('&'))
            {
                var kv = part.Split('=');
                if (kv.Length == 2 && kv[0] == name && int.TryParse(kv[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) return v;
            }
            return -1;
        }

        public string WorldRun(WorldRequest req) => WorldRun(req, -1, -1);

        public string WorldRun(WorldRequest req, int focusX, int focusY)
        {
            var now = Clock();
            ResolveDue(now);
            EnsureWorld(now);
            var state = CityEngine.Settle(ReadState(), now).State;
            var p = Prog();
            var actor = Actor(state, p, now);
            WorldResult result = WorldResult.Done();
            WorldEffects fx = req == null
                ? WorldDesk.Sync(_save.world, _save.enemy, actor, now)
                : WorldDesk.Apply(_save.world, _save.enemy, actor, req, state, now, unchecked((int)Rng.HashString(_save.accountId + ":w:" + now.UtcTicks)), out result);

            foreach (var t in fx.TroopsOut) AddTroops(t.unitId, t.tier, -t.count);
            _save.troops = (_save.troops ?? new SavedStack[0]).Where(t => t.count > 0).ToArray();
            foreach (var t in fx.TroopsBack) AddTroops(t.unitId, t.tier, t.count);
            if (fx.Spent.AnyNonZero()) state.Resources = state.Resources.Spend(fx.Spent);
            if (fx.Granted.AnyNonZero()) state.Resources = state.Resources.Add(fx.Granted);
            if (fx.BuildSecondsSaved > 0)
            {
                var job = state.Buildings.Where(b => b.FinishesAt.HasValue && b.FinishesAt > now).OrderBy(b => b.FinishesAt).FirstOrDefault();
                if (job != null) { var t = job.FinishesAt.Value.AddSeconds(-fx.BuildSecondsSaved); job.FinishesAt = t < now ? now : t; }
            }
            if (fx.ResearchSecondsSaved > 0 && p.hasResearchJob)
                p.researchJob.finishesAt = Math.Max(now.ToUnixTimeSeconds(), p.researchJob.finishesAt - fx.ResearchSecondsSaved);
            foreach (var b in fx.Battles)
            {
                var output = new ReportOut { marchId = Guid.NewGuid().ToString(), npcId = "", npcName = b.Title, rewards = Costs(fx.Granted), report = Body(b.Report) };
                _save.lastReportJson = JsonUtility.ToJson(output);
                ProgressionDesk.AfterBattle(p, b.Report, b.Title, Level(state, BuildingId.Hospital), _save.lastReportJson, now);
            }
            var meOnMap = _save.world.Castle(_save.accountId);
            ProgressionDesk.AfterWorld(p, req, result, fx, meOnMap != null && !string.IsNullOrEmpty(meOnMap.allianceId), now);
            // offline every other castle is a bot: only this lord's own garrison book is kept
            foreach (var g in fx.Garrison) if (g.TargetId == _save.accountId) WorldDesk.House(p, g, now);
            WriteState(state);

            var after = new List<UnitCount>((_save.troops ?? new SavedStack[0]).Select(t => new UnitCount { unitId = t.unitId, tier = t.tier, count = t.count }));
            actor.Home = after;
            var reply = new WorldReply
            {
                error = result.Ok ? "" : (result.Code ?? "rejected"), message = result.Message ?? "", world = WorldDesk.View(_save.world, _save.enemy, actor, now, focusX, focusY),
                battleTitle = fx.BattleTitle ?? "", battleWinner = fx.Battle != null ? fx.Battle.Winner : "", battleSummary = fx.Battle != null ? fx.Battle.Summary ?? "" : ""
            };
            return JsonUtility.ToJson(reply);
        }

        private WorldActor Actor(CityState state, Progress p, DateTimeOffset now)
        {
            var home = (_save.troops ?? new SavedStack[0]).Where(t => t.count > 0).Select(t => new UnitCount { unitId = t.unitId, tier = t.tier, count = t.count }).ToList();
            var building = state.Buildings.Where(b => b.FinishesAt.HasValue && b.FinishesAt > now).OrderBy(b => b.FinishesAt).FirstOrDefault();
            var node = p.hasResearchJob ? ResearchCatalog.Get(p.researchJob.id) : null;
            var commander = ProgressionDesk.Commander(p);
            if (commander == null && _save.hasCommander && _save.commander != null)
            {
                var c = _save.commander;
                commander = new CommanderEffect { Name = c.name, ArmyBoost = c.armyBoost, AbilityType = (AbilityType)Enum.Parse(typeof(AbilityType), c.abilityType), AbilityDamage = c.abilityDamage, AbilityCooldown = c.abilityCooldown, AbilityBonus = c.abilityBonus };
            }
            return new WorldActor
            {
                Id = _save.accountId,
                Name = string.IsNullOrWhiteSpace(_save.displayName) ? "Lord" : _save.displayName,
                KeepLevel = Math.Max(0, Level(state, BuildingId.RoyalCastle)),
                WatchtowerLevel = Level(state, BuildingId.Watchtower),
                Power = CityEngine.CityPower(state) + WorldDesk.Power(home, 0),
                Home = home,
                GarrisonFrom = p.garrison.Select(g => g.fromId).Distinct().ToList(),
                Building = building != null,
                BuildingLabel = building != null ? building.Kind + " " + building.Level : "",
                Researching = p.hasResearchJob && p.researchJob.finishesAt > now.ToUnixTimeSeconds(),
                ResearchLabel = node != null ? node.Name + " " + p.researchJob.toLevel : "",
                Commander = commander,
                Mods = Research.Modifiers(p, false),
                HospitalLevel = Level(state, BuildingId.Hospital)
            };
        }

        private static CasualtyDto Casualty(CasualtyLine l) => new CasualtyDto { unitId = l.UnitId, tier = l.Tier, lost = l.Lost, remaining = l.Remaining };

        private void AddTroops(string unitId, int tier, int count)
        {
            var troops = new List<SavedStack>(_save.troops ?? new SavedStack[0]);
            var row = troops.FirstOrDefault(t => t.unitId == unitId && t.tier == tier);
            if (row == null) troops.Add(new SavedStack { unitId = unitId, tier = tier, count = count });
            else row.count += count;
            _save.troops = troops.ToArray();
        }

        private FieldDto Snapshot(DateTimeOffset now)
        {
            var npcs = (_save.npcs ?? new SavedNpc[0]).OrderBy(n => n.level).ToArray();
            var field = new FieldDto
            {
                serverNow = now.ToUniversalTime().ToString("o"),
                troops = (_save.troops ?? new SavedStack[0]).Where(t => t.count > 0).OrderBy(t => t.unitId).Select(t => new StackDto { unitId = t.unitId, tier = t.tier, count = t.count }).ToArray(),
                training = (_save.training ?? new SavedOrder[0]).OrderBy(o => o.finishesAt).Select(o => new TrainingDto { id = o.id, unitId = o.unitId, tier = o.tier, count = o.count, hall = o.hall, finishesAt = Iso(o.finishesAt) }).ToArray(),
                hasCommander = _save.hasCommander || HeroSummons.Active(Prog()) != null,
                commander = HeroSummons.Active(Prog()) is HeroCard hero
                    ? new CommanderDto { id = hero.id, name = hero.name, title = hero.title, role = hero.role, rarity = hero.rarity, power = hero.power, abilityName = hero.abilityName, abilityType = hero.abilityType }
                    : _save.hasCommander ? new CommanderDto { id = _save.commander.id, name = _save.commander.name, title = _save.commander.title, role = _save.commander.role, rarity = _save.commander.rarity, power = _save.commander.power, abilityName = _save.commander.abilityName, abilityType = _save.commander.abilityType } : new CommanderDto(),
                npcs = npcs.Select(n => new NpcDto { id = n.id, campId = n.campId, name = n.name, x = n.x, y = n.y, terrain = n.terrain, level = n.level, defeated = n.defeated, troops = (n.troops ?? new SavedStack[0]).Select(t => new StackDto { unitId = t.unitId, tier = t.tier, count = t.count }).ToArray() }).ToArray(),
                hasMarch = _save.hasMarch,
                march = _save.hasMarch ? new MarchDto { id = _save.march.id, npcId = _save.march.npcId, npcName = npcs.First(n => n.id == _save.march.npcId).name, departsAt = Iso(_save.march.departsAt), arrivesAt = Iso(_save.march.arrivesAt), troops = _save.march.troops.Select(t => new StackDto { unitId = t.unitId, tier = t.tier, count = t.count }).ToArray() } : new MarchDto(),
                hasReport = !string.IsNullOrEmpty(_save.lastReportJson),
                reportJson = _save.lastReportJson ?? ""
            };
            return field;
        }

        // ---------------- mapping (mirrors server CityMapper) ----------------

        private CityPayloadDto Map(CityState state, DateTimeOffset now)
        {
            int castleLevel = CityEngine.CastleLevel(state);
            int warehouse = CityEngine.WarehouseLevel(state);
            int heroHall = CityEngine.HeroHallLevel(state);
            var rates = CityEngine.ProductionPerHour(state);
            decimal upkeep = Population.FoodPerHour(state);
            decimal drink = Population.WaterPerHour(state);
            int queueSlots = BuildingCatalog.QueueSlotsForCastleLevel(castleLevel);
            int queueUsed = CityEngine.QueueUsed(state, now);
            bool queueFull = queueUsed >= queueSlots;
            var resources = new List<ResourceDto>();
            var storage = new List<StorageDto>();
            foreach (var id in ResourceIds.All)
            {
                resources.Add(new ResourceDto { id = ResourceIds.Key(id), amount = F(state.Resources[id]) });
                decimal perHour = rates[id];
                if (id == ResourceId.Food) perHour -= upkeep;
                if (id == ResourceId.Water) perHour -= drink;
                storage.Add(new StorageDto { id = ResourceIds.Key(id), cap = F(BuildingCatalog.StorageCap(id, castleLevel, warehouse, heroHall)), protectedAmount = F(BuildingCatalog.ProtectedAmount(id, warehouse)), perHour = F(perHour) });
            }
            var buildings = new List<BuildingDto>();
            foreach (var b in state.Buildings.OrderBy(i => i.Kind.ToString(), StringComparer.Ordinal))
            {
                var def = BuildingCatalog.Get(b.Kind);
                bool busy = b.FinishesAt.HasValue && b.FinishesAt.Value > now;
                int top = def.TopLevel;
                int next = Math.Min(top, b.Level + 1);
                var spec = b.Level >= top ? null : BuildingCatalog.Level(b.Kind, Math.Max(1, next));
                string code = "", message = "";
                bool can = true;
                if (b.Level >= top) { can = false; code = RuleCodes.MaxLevel; message = top < BuildingCatalog.MaxLevel ? def.Name + " has no levels to raise." : "This building has reached level 30."; }
                else if (busy) { can = false; code = RuleCodes.Busy; message = "Masons are already working here."; }
                else if (CityEngine.RankBlock(state, b, out var rankMessage) is string rank && rank.Length > 0) { can = false; code = rank; message = rankMessage; }
                else if (queueFull) { can = false; code = RuleCodes.QueueFull; message = "Every mason is already at work."; }
                else if (spec != null && !state.Resources.CanAfford(spec.Cost)) { can = false; code = RuleCodes.CannotAfford; message = "The stores cannot cover that."; }
                buildings.Add(new BuildingDto
                {
                    id = b.Id.ToString(), kind = b.Kind.ToString(), name = def.Name, level = b.Level, x = b.X, y = b.Y, width = def.Width, height = def.Height,
                    stage = BuildingCatalog.VisualStage(b.Level), busy = busy, finishesAt = busy ? b.FinishesAt.Value.ToUniversalTime().ToString("o") : "",
                    rotation = b.Rotation, footprint = CityGrid.ClassName(def.Footprint),
                    nextLevel = b.Level >= top ? b.Level : next, nextSeconds = CityEngine.IsDamaged(b) ? CityEngine.RepairSeconds : spec != null ? spec.Seconds : 0, canUpgrade = can,
                    blockCode = code, blockMessage = message, bespokeMesh = def.BespokeMesh, costs = spec == null ? new CostDto[0] : Costs(spec.Cost),
                    needs = b.Kind == BuildingId.RoyalCastle && b.Level < BuildingCatalog.MaxLevel ? CityEngine.MissingForCastle(state, b.Level + 1).Select(n => new CostDto { id = n.kind.ToString(), amount = n.level }).ToArray() : new CostDto[0],
                    perHour = b.Level > 0 ? Costs(BuildingCatalog.Level(b.Kind, b.Level).ProductionPerHour) : new CostDto[0],
                    nextPerHour = spec == null ? new CostDto[0] : Costs(spec.ProductionPerHour),
                    demolishBlock = CityEngine.ProtectedBy(state, b, false, out var keepWhy).Length > 0 ? keepWhy : busy ? "Masons are at work here: cancel the work first." : "",
                    canMove = b.Kind != BuildingId.RoyalCastle,
                    cancelRefund = busy ? Costs(CityEngine.CancelRefund(b)) : new CostDto[0]
                });
            }
            var options = CityEngine.BuildOptions(state, now).Select(o => new BuildOptionDto
            {
                kind = o.Kind.ToString(), name = o.Name, width = o.Width, height = o.Height, seconds = o.Seconds, available = o.Available,
                blockCode = o.BlockCode, blockMessage = o.BlockMessage, bespokeMesh = o.BespokeMesh, costs = Costs(o.Cost),
                footprint = o.Footprint, maxCount = o.MaxCount, count = CityEngine.CountKind(state, o.Kind), instant = o.Instant
            }).ToArray();
            int gsize = CityGrid.ClampSize(state.GridSize), gnext = gsize + CityGrid.UnlockStep;
            var grid = new GridDto
            {
                frame = CityGrid.Frame, tileMeters = CityGrid.TileMeters, size = gsize, offset = CityGrid.Offset(gsize), maxSize = CityGrid.MaxSize,
                nextSize = gsize >= CityGrid.MaxSize ? 0 : gnext, nextKeepLevel = gsize >= CityGrid.MaxSize ? 0 : CityGrid.UnlockKeepLevel(gnext),
                nextCosts = gsize >= CityGrid.MaxSize ? new CostDto[0] : Costs(CityGrid.UnlockCost(gnext))
            };
            return new CityPayloadDto
            {
                serverNow = now.ToUniversalTime().ToString("o"), accountId = _save.accountId, displayName = _save.displayName, isGuest = true,
                stateId = "state-1", stateName = KingdomRules.StateName(1) + " (this phone)", castleLevel = castleLevel, queueSlots = queueSlots, queueUsed = queueUsed,
                power = CityEngine.CityPower(state), castleSkinId = "", legionSkinId = "", cosmeticsAffectStats = false,
                resources = resources.ToArray(), storage = storage.ToArray(), buildings = buildings.ToArray(), buildOptions = options,
                citizens = Population.Citizens(state), happiness = Population.Happiness(state), mood = Population.Mood(state),
                grid = grid
            };
        }

        private static CostDto[] Costs(ResourceBag bag)
        {
            var list = new List<CostDto>();
            foreach (var id in new[] { ResourceId.Gold, ResourceId.Food, ResourceId.Water, ResourceId.Lumber, ResourceId.Stone, ResourceId.Ore })
            {
                int amount = (int)bag[id];
                if (amount > 0) list.Add(new CostDto { id = ResourceIds.Key(id), amount = amount });
            }
            return list.ToArray();
        }

        // ---------------- persistence ----------------

        private CityState ReadState()
        {
            var bag = new ResourceBag();
            foreach (var r in _save.resources ?? new SavedAmount[0])
            {
                if (ResourceIds.TryParse(r.id, out var id)) bag = bag.Set(id, decimal.Parse(r.amount, CultureInfo.InvariantCulture));
            }
            if (!_save.waterGranted)
            {
                if (!(_save.resources ?? new SavedAmount[0]).Any(r => r.id == "water")) bag = bag.Set(ResourceId.Water, 300m);
                _save.waterGranted = true;
            }
            return new CityState
            {
                Buildings = (_save.buildings ?? new SavedBuilding[0]).Select(b => new PlacedBuilding
                {
                    Id = Guid.Parse(b.id), Kind = (BuildingId)Enum.Parse(typeof(BuildingId), b.kind), Level = b.level, X = b.x, Y = b.y,
                    FinishesAt = b.finishesAt > 0 ? new DateTimeOffset(b.finishesAt, TimeSpan.Zero) : (DateTimeOffset?)null,
                    Rotation = b.rotation, LegacyX = b.legacyX >= 0 ? b.legacyX : (int?)null, LegacyY = b.legacyY >= 0 ? b.legacyY : (int?)null
                }).ToList(),
                // M10c: phone saves from before the interior grid are version 0/1 and get moved on this read (CityGrid.Migrate)
                GridVersion = _save.gridVersion <= 0 ? 1 : _save.gridVersion,
                GridSize = _save.gridSize <= 0 ? CityGrid.StartSize : _save.gridSize,
                Resources = bag,
                LastResourceAt = new DateTimeOffset(_save.lastResourceAt, TimeSpan.Zero),
                // M10b: the garrison at home eats and drinks (and deserts when both stores are empty too long)
                Troops = ReadTroops(),
                StarvedSince = _save.starvedSince > 0 ? new DateTimeOffset(_save.starvedSince, TimeSpan.Zero) : (DateTimeOffset?)null
            };
        }

        private readonly Dictionary<string, int> _troopsAtRead = new Dictionary<string, int>();

        private List<TroopStack> ReadTroops()
        {
            _troopsAtRead.Clear();
            var list = (_save.troops ?? new SavedStack[0]).Where(t => t.count > 0).Select(t => new TroopStack { UnitId = t.unitId, Tier = t.tier, Count = t.count }).ToList();
            foreach (var t in list) _troopsAtRead[t.UnitId + ":" + t.Tier] = t.Count;
            return list;
        }

        private void WriteState(CityState state)
        {
            _save.lastResourceAt = state.LastResourceAt.UtcTicks;
            _save.starvedSince = state.StarvedSince.HasValue ? state.StarvedSince.Value.UtcTicks : 0;
            // only the soldiers who deserted since the read leave (troops marched out or recalled meanwhile stay as they are)
            if (state.Troops != null && _save.troops != null)
                foreach (var row in _save.troops)
                {
                    var left = state.Troops.FirstOrDefault(t => t.UnitId == row.unitId && t.Tier == row.tier);
                    if (left == null || !_troopsAtRead.TryGetValue(row.unitId + ":" + row.tier, out int read)) continue;
                    if (left.Count < read) row.count = Math.Max(0, row.count - (read - left.Count));
                }
            _save.resources = state.Resources.Entries().Select(e => new SavedAmount { id = ResourceIds.Key(e.Id), amount = e.Amount.ToString(CultureInfo.InvariantCulture) }).ToArray();
            _save.buildings = state.Buildings.Select(b => new SavedBuilding { id = b.Id.ToString(), kind = b.Kind.ToString(), level = b.Level, x = b.X, y = b.Y, finishesAt = b.FinishesAt.HasValue ? b.FinishesAt.Value.UtcTicks : 0, rotation = b.Rotation, legacyX = b.LegacyX ?? -1, legacyY = b.LegacyY ?? -1 }).ToArray();
            _save.gridVersion = state.GridVersion;
            _save.gridSize = state.GridSize;
        }

        private void Load()
        {
            if (_save != null) return;
            if (!File.Exists(SavePath)) return;
            _save = JsonUtility.FromJson<Save>(File.ReadAllText(SavePath));
        }

        /// <summary>The phone's state map, for the screenshot fixture (it moves your keep to each continent in turn).</summary>
        public WorldData ShotsWorld { get { Load(); return _save != null ? _save.world : null; } }

        private void Persist()
        {
            if (_save == null) return;
            var tmp = SavePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(_save));
            if (File.Exists(SavePath)) File.Delete(SavePath);
            File.Move(tmp, SavePath);
        }

        private static int Level(CityState state, BuildingId kind)
        {
            var row = state.Buildings.FirstOrDefault(b => b.Kind == kind);
            return row != null ? row.Level : 0;
        }

        private static bool IsError(string json) => json.Contains("\"error\":\"") && !json.Contains("\"error\":\"\"");
        private static string Iso(long ticks) => new DateTimeOffset(ticks, TimeSpan.Zero).ToString("o");
        private static float F(decimal v) => (float)decimal.Round(v, 2, MidpointRounding.AwayFromZero);
        private static string Error(string code, string message) => "{\"error\":\"" + code + "\",\"message\":\"" + message.Replace("\"", "'") + "\"}";

        /// <summary>Test and capture hook only (like the server tests' Lift helper): sets the keep level, the gold purse and,
        /// when materials &gt;= 0, every material, so a test or screenshot can open keep-gated screens without a two-hour
        /// playthrough. Never called by the game itself.</summary>
        public void Lift(int keepLevel, int gold, int materials = -1)
        {
            Load();
            if (_save == null) return;
            foreach (var b in _save.buildings) if (b.kind == "RoyalCastle") { b.level = keepLevel; b.finishesAt = 0; }
            var list = new List<SavedAmount>(_save.resources ?? new SavedAmount[0]);
            void Set(string id, int v)
            {
                list.RemoveAll(a => a.id == id);
                list.Add(new SavedAmount { id = id, amount = v.ToString(System.Globalization.CultureInfo.InvariantCulture) });
            }
            Set("gold", gold);
            if (materials >= 0) foreach (var id in new[] { "food", "water", "lumber", "stone", "ore" }) Set(id, materials);
            _save.resources = list.ToArray();
            Persist();
        }

        /// <summary>Shots hook (M10b): empties one store (e.g. "water") and stops its producers so the mood shows.</summary>
        public void DrainForShots(string id)
        {
            Load();
            if (_save == null) return;
            var list = new List<SavedAmount>(_save.resources ?? new SavedAmount[0]);
            list.RemoveAll(a => a.id == id);
            list.Add(new SavedAmount { id = id, amount = "0" });
            _save.resources = list.ToArray();
            if (id == "water") _save.buildings = _save.buildings.Where(b => b.kind != "Well" && b.kind != "WaterTower").ToArray();
            Persist();
        }

        /// <summary>Test hook: moves every timer forward so a test or a capture does not have to wait.</summary>
        public void FastForward(TimeSpan span)
        {
            Load();
            if (_save == null) return;
            long d = span.Ticks;
            _save.lastResourceAt -= d;
            if (_save.buildings != null) foreach (var b in _save.buildings) if (b.finishesAt > 0) b.finishesAt -= d;
            if (_save.training != null) foreach (var o in _save.training) o.finishesAt -= d;
            if (_save.hasMarch && _save.march != null) { _save.march.departsAt -= d; _save.march.arrivesAt -= d; }
            if (_save.progress != null)
            {
                long sec = (long)span.TotalSeconds;
                if (_save.progress.hasResearchJob) _save.progress.researchJob.finishesAt -= sec;
                if (_save.progress.hasHealJob) _save.progress.healJob.finishesAt -= sec;
            }
            if (_save.hasWorld && _save.world != null)
            {
                long sec = (long)span.TotalSeconds;
                _save.world.lastBotTick -= sec;
                _save.world.war.lastBotTick -= sec;
                // gather columns and worked-out sites run on absolute times too
                if (_save.world.gathers != null)
                    foreach (var g in _save.world.gathers)
                    {
                        g.departsAt -= sec; g.arrivesAt -= sec;
                        if (g.gatherEndsAt > 0) g.gatherEndsAt -= sec;
                        if (g.returnsAt > 0) g.returnsAt -= sec;
                    }
                if (_save.world.nodes != null) foreach (var n in _save.world.nodes) if (n.respawnAt > 0) n.respawnAt -= sec;
                // M12: raids, rallies, scouts and homeward columns, towers going up and the reports' ages
                foreach (var r in _save.world.raids) { r.departsAt -= sec; r.arrivesAt -= sec; }
                foreach (var r in _save.world.rallies)
                {
                    r.createdAt -= sec; r.musterEndsAt -= sec; if (r.arrivesAt > 0) r.arrivesAt -= sec;
                    foreach (var seat in r.seats) seat.joinedAt -= sec;
                }
                foreach (var m in _save.world.marches) { m.departsAt -= sec; m.arrivesAt -= sec; }
                foreach (var st in _save.world.structures) { st.startedAt -= sec; st.finishesAt -= sec; }
                foreach (var rep in _save.world.scoutReports) rep.at -= sec;
            }
            Persist();
        }
    }
}
