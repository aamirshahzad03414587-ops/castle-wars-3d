using System.Text.Json;
using System.Text.Json.Serialization;
using CastleWars.Server.Contracts;
using CastleWars.Server.Infrastructure;
using CastleWars.Simulation;
using Microsoft.EntityFrameworkCore;

namespace CastleWars.Server.Modules;

public static class MilitaryService
{
    public static void SeedCamps(CastleWarsDb db, Guid cityId)
    {
        foreach (var camp in NpcCamps.ForNewCity())
        {
            db.NpcTargets.Add(new NpcTargetRow
            {
                Id = Guid.NewGuid(),
                CityId = cityId,
                CampId = camp.CampId,
                Name = camp.Name,
                X = camp.X,
                Y = camp.Y,
                Terrain = camp.Terrain.ToString(),
                Level = camp.Level,
                TroopsJson = JsonSerializer.Serialize(camp.Troops, ApiJson.Options),
                Defeated = false
            });
        }
    }

    public static async Task ResolveDueAsync(CastleWarsDb db, City city, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var orders = await db.TrainingOrders.Where(order => order.CityId == city.Id && order.FinishesAt <= now).ToListAsync(cancellationToken);
        foreach (var order in orders.OrderBy(order => order.FinishesAt).ThenBy(order => order.Id))
        {
            await AddTroopsAsync(db, city.Id, order.UnitId, order.Tier, order.Count, cancellationToken);
            db.TrainingOrders.Remove(order);
        }

        var (progressRow, progress) = await ProgressService.LoadAsync(db, city.AccountId, now, cancellationToken);
        foreach (var healed in ProgressionDesk.Tick(progress, now).TroopsHome)
        {
            await AddTroopsAsync(db, city.Id, healed.unitId, healed.tier, healed.count, cancellationToken);
        }
        var marches = await db.Marches.Where(march => march.CityId == city.Id && march.Status == "marching" && march.ArrivesAt <= now)
            .ToListAsync(cancellationToken);
        foreach (var march in marches)
        {
            var npc = await db.NpcTargets.SingleAsync(target => target.Id == march.NpcId, cancellationToken);
            if (!Enum.TryParse<Terrain>(npc.Terrain, out var terrain)) terrain = Terrain.Plains;
            CommanderEffect? effect = ProgressionDesk.Commander(progress);
            if (effect == null && march.CommanderId != null)
            {
                var commander = await db.Commanders.SingleOrDefaultAsync(row => row.Id == march.CommanderId, cancellationToken);
                if (commander != null)
                {
                    effect = new CommanderEffect
                    {
                        Name = commander.Name,
                        ArmyBoost = commander.ArmyBoost,
                        AbilityType = Enum.Parse<AbilityType>(commander.AbilityType),
                        AbilityDamage = commander.AbilityDamage,
                        AbilityCooldown = commander.AbilityCooldown,
                        AbilityBonus = commander.AbilityBonus
                    };
                }
            }
            var attackers = ReadStacks(march.TroopsJson);
            var defenders = ReadStacks(npc.TroopsJson);
            int seed = Math.Abs(march.Id.GetHashCode());
            var report = BattleResolver.Resolve(attackers, defenders, terrain, effect, seed, Research.Modifiers(progress, false), null);
            foreach (var line in report.Attacker)
            {
                if (line.Remaining > 0)
                {
                    await AddTroopsAsync(db, city.Id, line.UnitId, line.Tier, line.Remaining, cancellationToken);
                }
            }
            ResourceBag reward = new ResourceBag();
            if (report.Winner == "attacker" && !npc.Defeated)
            {
                npc.Defeated = true;
                reward = NpcCamps.VictoryLoot(npc.Level);
                AddResources(city, reward);
            }
            march.Status = "resolved";
            var payload = JsonSerializer.Serialize(new
            {
                marchId = march.Id,
                npcId = npc.Id,
                npcName = npc.Name,
                report = new
                {
                    seed = report.Seed,
                    winner = report.Winner,
                    terrain = report.Terrain.ToString(),
                    commanderName = report.CommanderName ?? "",
                    summary = report.Summary ?? "",
                    rounds = report.Rounds,
                    attacker = report.Attacker,
                    defender = report.Defender
                },
                rewards = CityMapper.Costs(reward)
            }, ApiJson.Options);
            ProgressionDesk.AfterBattle(progress, report, (report.Winner == "attacker" ? "Victory at " : "Defeat at ") + npc.Name, Level(city, BuildingId.Hospital), payload, now);
            db.BattleReports.Add(new BattleReportRow
            {
                Id = Guid.NewGuid(),
                MarchId = march.Id,
                CityId = city.Id,
                PayloadJson = payload,
                CreatedAt = now
            });
            if (reward.AnyNonZero())
            {
                db.LedgerEntries.Add(new LedgerEntry
                {
                    Id = Guid.NewGuid(),
                    AccountId = city.AccountId,
                    IdempotencyKey = "battle:" + march.Id.ToString("N"),
                    Action = "battle_reward",
                    DeltasJson = JsonSerializer.Serialize(NonZero(reward), ApiJson.Options),
                    BalancesJson = "{}",
                    ResultJson = payload,
                    CreatedAt = now
                });
            }
        }
        ProgressService.Store(progressRow, progress, now);
    }

    public static async Task<IResult> FieldAsync(CastleWarsDb db, IClock clock, Guid accountId, CancellationToken cancellationToken)
    {
        return JsonResults.From(await WithCityAsync(db, clock, accountId, null, async (city, now) =>
        {
            await ResolveDueAsync(db, city, now, cancellationToken);
            return (StatusCodes.Status200OK, await SnapshotAsync(db, city, now, cancellationToken));
        }, cancellationToken));
    }

    public static async Task<IResult> TrainAsync(CastleWarsDb db, IClock clock, Guid accountId, string key, string? unitId, int count, int tier, CancellationToken cancellationToken)
    {
        return JsonResults.From(await WithCityAsync(db, clock, accountId, key, async (city, now) =>
        {
            await ResolveDueAsync(db, city, now, cancellationToken);
            if (!UnitCatalog.TryGet(unitId ?? "", out var unit) || !TrainingRules.IsDrillClass(unit.Class))
            {
                return Fail("not_trainable", "That troop type does not exist. Train archers, swordsmen, cavalry or spearmen.");
            }
            if (count < 1 || count > TrainingRules.MaxCount || tier < 1 || tier > TroopTiers.MaxTier)
            {
                return Fail("bad_request", "Send a company of 1 to 200 at a tier from 1 to 6.");
            }
            int castle = Level(city, BuildingId.RoyalCastle);
            int hall = Level(city, unit.Hall);
            if (hall < 1)
            {
                return Fail("prerequisites", BuildingCatalog.Get(unit.Hall).Name + " has to be standing first.");
            }
            if (!UnitMath.CanTrain(castle, hall, unit, tier))
            {
                return Fail("prerequisites", unit.Name + " tier " + tier + " is still locked.");
            }
            var queued = await db.TrainingOrders.Where(order => order.CityId == city.Id && order.Hall == unit.Hall.ToString()).ToListAsync(cancellationToken);
            if (queued.Count >= TrainingRules.QueueSlots(hall))
            {
                return Fail("queue_full", "That yard's drill queue is full.");
            }
            var cost = UnitMath.TrainCost(unit, count, tier);
            if (!Bag(city).CanAfford(cost))
            {
                return Fail("insufficient_resources", "The stores cannot cover that company.");
            }
            Spend(city, cost);
            var (_, speedProgress) = await ProgressService.LoadAsync(db, city.AccountId, now, cancellationToken);
            var order = new TrainingOrderRow
            {
                Id = Guid.NewGuid(),
                CityId = city.Id,
                UnitId = unit.Id,
                Tier = tier,
                Count = count,
                Hall = unit.Hall.ToString(),
                FinishesAt = TrainingRules.ScheduleFinish(queued.Select(row => new TrainingOrder { Id = row.Id, FinishesAt = row.FinishesAt }).ToList(), now, Research.Faster(speedProgress, "training_speed", TrainingRules.DurationSeconds(unit, count, hall)))
            };
            db.TrainingOrders.Add(order);
            var snapshot = await SnapshotAsync(db, city, now, cancellationToken);
            snapshot.Training = snapshot.Training.Append(new TrainingDto
            {
                Id = order.Id.ToString(),
                UnitId = order.UnitId,
                Tier = order.Tier,
                Count = order.Count,
                Hall = order.Hall,
                FinishesAt = order.FinishesAt.ToUniversalTime().ToString("o")
            }).ToArray();
            await ProgressService.RecordAsync(db, city.AccountId, QuestEvent.Train, count, now, cancellationToken);
            Remember(db, city, key, "train", Negate(cost), snapshot);
            return (StatusCodes.Status200OK, snapshot);
        }, cancellationToken));
    }

    public static async Task<IResult> AppointAsync(CastleWarsDb db, IClock clock, Guid accountId, string key, string? description, CancellationToken cancellationToken)
    {
        return JsonResults.From(await WithCityAsync(db, clock, accountId, key, async (city, now) =>
        {
            await ResolveDueAsync(db, city, now, cancellationToken);
            if (await db.Commanders.AnyAsync(row => row.AccountId == accountId, cancellationToken))
            {
                return Fail("duplicate", "You already have a commander. This build keeps a single appointment.");
            }
            var cost = ResourceBag.Of((ResourceId.Tickets, 1));
            if (!Bag(city).CanAfford(cost))
            {
                return Fail("insufficient_resources", "Appointing a commander takes one ticket.");
            }
            var hero = HeroForge.FromDescription(string.IsNullOrWhiteSpace(description) ? "a warden of the ruined gate" : description, HeroRarity.Rare, Array.Empty<AbilitySignature>());
            Spend(city, cost);
            var row = new CommanderRow
            {
                Id = Guid.NewGuid(),
                AccountId = accountId,
                Name = hero.Name,
                Title = hero.Title,
                Role = hero.Role.ToString(),
                Rarity = hero.Rarity.ToString(),
                Attack = hero.Attack,
                Defense = hero.Defense,
                Health = hero.Health,
                ArmyBoost = hero.ArmyBoost,
                Power = hero.Power,
                AbilityName = hero.Ability.Name,
                AbilityType = hero.Ability.Type.ToString(),
                AbilityDamage = hero.Ability.Damage,
                AbilityCooldown = hero.Ability.CooldownSec,
                AbilityBonus = hero.Ability.Bonus
            };
            db.Commanders.Add(row);
            var profile = await db.Profiles.SingleAsync(item => item.AccountId == accountId, cancellationToken);
            profile.Summons += 1;
            var snapshot = await SnapshotAsync(db, city, now, cancellationToken);
            snapshot.HasCommander = true;
            snapshot.Commander = ToDto(row);
            Remember(db, city, key, "appoint", Negate(cost), snapshot);
            return (StatusCodes.Status200OK, snapshot);
        }, cancellationToken));
    }

    public static async Task<IResult> MarchAsync(CastleWarsDb db, IClock clock, Guid accountId, string key, Guid npcId, StackDto[]? stacks, CancellationToken cancellationToken)
    {
        return JsonResults.From(await WithCityAsync(db, clock, accountId, key, async (city, now) =>
        {
            await ResolveDueAsync(db, city, now, cancellationToken);
            if (await db.Marches.AnyAsync(march => march.CityId == city.Id && march.Status == "marching", cancellationToken))
            {
                return Fail("busy", "A company is already on the road.");
            }
            var npc = await db.NpcTargets.SingleOrDefaultAsync(target => target.Id == npcId && target.CityId == city.Id, cancellationToken);
            if (npc == null) return Fail("not_found", "That camp is not on your map.");
            if (npc.Defeated) return Fail("defeated", "That camp is already broken.");
            var wanted = new List<ArmyStack>();
            if (stacks != null)
            {
                foreach (var stack in stacks)
                {
                    if (stack == null || stack.Count <= 0) continue;
                    if (!UnitCatalog.TryGet(stack.UnitId ?? "", out var unit) || !TrainingRules.IsDrillClass(unit.Class))
                    {
                        return Fail("not_trainable", "That troop type does not exist. March archers, swordsmen, cavalry or spearmen.");
                    }
                    wanted.Add(new ArmyStack { UnitId = unit.Id, Tier = stack.Tier, Count = stack.Count });
                }
            }
            if (wanted.Count == 0) return Fail("bad_request", "Send at least one soldier.");
            foreach (var stack in wanted)
            {
                var row = await FindTroopAsync(db, city.Id, stack.UnitId, stack.Tier, cancellationToken);
                if (row == null || row.Count < stack.Count)
                {
                    return Fail("insufficient_troops", "You don't have those soldiers at home.");
                }
                row.Count -= stack.Count;
                if (row.Count == 0) db.Troops.Remove(row);
            }
            var commander = await db.Commanders.SingleOrDefaultAsync(row => row.AccountId == accountId, cancellationToken);
            var (marchRow, marchProgress) = await ProgressService.LoadAsync(db, city.AccountId, now, cancellationToken);
            int seconds = Research.Faster(marchProgress, "march_speed", MarchMath.TravelSeconds(MarchMath.Distance(npc.X, npc.Y), MarchMath.SlowestSpeed(wanted)));
            // M11 (T14): the story counts the march (saved in the same transaction as the march row)
            ProgressionDesk.AfterMarch(marchProgress);
            ProgressService.Store(marchRow, marchProgress, now);
            var march = new MarchRow
            {
                Id = Guid.NewGuid(),
                CityId = city.Id,
                NpcId = npc.Id,
                DepartsAt = now,
                ArrivesAt = now.AddSeconds(seconds),
                TroopsJson = JsonSerializer.Serialize(wanted, ApiJson.Options),
                CommanderId = commander?.Id,
                Status = "marching"
            };
            db.Marches.Add(march);
            var snapshot = await SnapshotAsync(db, city, now, cancellationToken);
            snapshot.HasMarch = true;
            snapshot.March = ToMarch(march, npc.Name);
            Remember(db, city, key, "march", new ResourceBag(), snapshot);
            return (StatusCodes.Status200OK, snapshot);
        }, cancellationToken));
    }

    private static async Task<ApiReply> WithCityAsync(CastleWarsDb db, IClock clock, Guid accountId, string? clientKey, Func<City, DateTimeOffset, Task<(int status, FieldSnapshot? body)>> work, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var cityId = await db.Cities.Where(city => city.AccountId == accountId).Select(city => city.Id).SingleAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM cities WHERE id = {cityId} FOR UPDATE", cancellationToken);
        if (clientKey != null)
        {
            var existing = await db.LedgerEntries.AsNoTracking()
                .FirstOrDefaultAsync(entry => entry.AccountId == accountId && entry.IdempotencyKey == clientKey, cancellationToken);
            if (existing != null)
            {
                await tx.CommitAsync(cancellationToken);
                return new ApiReply(StatusCodes.Status200OK, existing.ResultJson, true);
            }
        }
        db.ChangeTracker.Clear();
        var city = await db.Cities.Include(item => item.Resources).Include(item => item.Buildings).SingleAsync(item => item.Id == cityId, cancellationToken);
        var now = clock.UtcNow;
        var outcome = await work(city, now);
        if (outcome.status == StatusCodes.Status200OK && outcome.body != null && clientKey == null)
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return new ApiReply(200, JsonResults.Serialize(outcome.body), false);
        }
        if (outcome.status != StatusCodes.Status200OK || outcome.body == null)
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return new ApiReply(outcome.status, JsonResults.Serialize(new { error = outcome.body?.Error ?? "bad_request", message = outcome.body?.Message ?? "Rejected." }), false);
        }
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new ApiReply(200, JsonResults.Serialize(outcome.body), false);
    }

    private static (int status, FieldSnapshot? body) Fail(string code, string message)
    {
        return (StatusCodes.Status400BadRequest, new FieldSnapshot { Error = code, Message = message });
    }

    private static void Remember(CastleWarsDb db, City city, string key, string action, ResourceBag delta, FieldSnapshot snapshot)
    {
        var json = JsonResults.Serialize(snapshot);
        db.LedgerEntries.Add(new LedgerEntry
        {
            Id = Guid.NewGuid(),
            AccountId = city.AccountId,
            IdempotencyKey = key,
            Action = action,
            DeltasJson = JsonSerializer.Serialize(NonZero(delta), ApiJson.Options),
            BalancesJson = "{}",
            ResultJson = json,
            CreatedAt = snapshot.ServerNowParsed
        });
    }

    private static async Task<FieldSnapshot> SnapshotAsync(CastleWarsDb db, City city, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var troops = await db.Troops.Where(row => row.CityId == city.Id && row.Count > 0).OrderBy(row => row.UnitId).ToListAsync(cancellationToken);
        foreach (var local in db.Troops.Local)
        {
            if (local.CityId == city.Id && local.Count > 0 && !troops.Any(row => row.UnitId == local.UnitId && row.Tier == local.Tier))
            {
                troops.Add(local);
            }
        }
        var orders = await db.TrainingOrders.Where(row => row.CityId == city.Id).OrderBy(row => row.FinishesAt).ToListAsync(cancellationToken);
        var npcs = await db.NpcTargets.Where(row => row.CityId == city.Id).OrderBy(row => row.Level).ToListAsync(cancellationToken);
        var march = (await db.Marches.Where(row => row.CityId == city.Id).ToListAsync(cancellationToken))
            .SingleOrDefault(row => row.Status == "marching");
        var report = db.BattleReports.Local.Where(row => row.CityId == city.Id).OrderByDescending(row => row.CreatedAt).FirstOrDefault()
            ?? await db.BattleReports.Where(row => row.CityId == city.Id).OrderByDescending(row => row.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        var commander = await db.Commanders.SingleOrDefaultAsync(row => row.AccountId == city.AccountId, cancellationToken);
        string marchName = "";
        if (march != null)
        {
            var target = npcs.FirstOrDefault(row => row.Id == march.NpcId);
            marchName = target?.Name ?? "";
        }
        var (_, heroProgress) = await ProgressService.LoadAsync(db, city.AccountId, now, cancellationToken);
        var hero = HeroSummons.Active(heroProgress);
        return new FieldSnapshot
        {
            ServerNow = now.ToUniversalTime().ToString("o"),
            ServerNowParsed = now,
            Troops = troops.Select(row => new StackDto { UnitId = row.UnitId, Tier = row.Tier, Count = row.Count }).ToArray(),
            Training = orders.Select(row => new TrainingDto
            {
                Id = row.Id.ToString(),
                UnitId = row.UnitId,
                Tier = row.Tier,
                Count = row.Count,
                Hall = row.Hall,
                FinishesAt = row.FinishesAt.ToUniversalTime().ToString("o")
            }).ToArray(),
            HasCommander = commander != null || hero != null,
            Commander = hero != null
                ? new CommanderDto { Id = hero.id, Name = hero.name, Title = hero.title, Role = hero.role, Rarity = hero.rarity, Power = hero.power, AbilityName = hero.abilityName, AbilityType = hero.abilityType }
                : commander == null ? new CommanderDto() : ToDto(commander),
            Npcs = npcs.Select(row => new NpcDto
            {
                Id = row.Id.ToString(),
                CampId = row.CampId,
                Name = row.Name,
                X = row.X,
                Y = row.Y,
                Terrain = row.Terrain,
                Level = row.Level,
                Defeated = row.Defeated,
                Troops = ReadDtos(row.TroopsJson)
            }).ToArray(),
            HasMarch = march != null,
            March = march == null ? new MarchDto() : ToMarch(march, marchName),
            HasReport = report != null,
            ReportJson = report?.PayloadJson ?? ""
        };
    }

    /// <summary>A troop row, including one added earlier in this unit of work and not saved yet.</summary>
    private static async Task<TroopRow?> FindTroopAsync(CastleWarsDb db, Guid cityId, string unitId, int tier, CancellationToken cancellationToken)
    {
        var local = db.Troops.Local.FirstOrDefault(troop => troop.CityId == cityId && troop.UnitId == unitId && troop.Tier == tier);
        if (local != null) return local;
        return await db.Troops.SingleOrDefaultAsync(troop => troop.CityId == cityId && troop.UnitId == unitId && troop.Tier == tier, cancellationToken);
    }

    internal static async Task AddTroopsAsync(CastleWarsDb db, Guid cityId, string unitId, int tier, int count, CancellationToken cancellationToken)
    {
        var row = await FindTroopAsync(db, cityId, unitId, tier, cancellationToken);
        if (row == null)
        {
            db.Troops.Add(new TroopRow { CityId = cityId, UnitId = unitId, Tier = tier, Count = count });
        }
        else row.Count += count;
    }

    internal static int Level(City city, BuildingId kind)
    {
        var row = city.Buildings.FirstOrDefault(building => building.Kind == kind.ToString());
        return row?.Level ?? 0;
    }

    internal static ResourceBag Bag(City city)
    {
        var bag = new ResourceBag();
        foreach (var row in city.Resources)
        {
            if (ResourceIds.TryParse(row.Resource, out var id)) bag = bag.Set(id, row.Amount);
        }
        return bag;
    }

    internal static void Spend(City city, ResourceBag cost)
    {
        var next = Bag(city).Spend(cost);
        Write(city, next);
    }

    internal static void AddResources(City city, ResourceBag reward)
    {
        Write(city, Bag(city).Add(reward));
    }

    private static void Write(City city, ResourceBag bag)
    {
        foreach (var entry in bag.Entries())
        {
            var key = ResourceIds.Key(entry.Id);
            var row = city.Resources.FirstOrDefault(resource => resource.Resource == key);
            if (row == null) city.Resources.Add(new CityResource { CityId = city.Id, Resource = key, Amount = entry.Amount });
            else row.Amount = entry.Amount;
        }
    }

    private static ResourceBag Negate(ResourceBag bag)
    {
        var next = new ResourceBag();
        foreach (var entry in bag.Entries())
        {
            if (entry.Amount != 0m) next = next.Set(entry.Id, -entry.Amount);
        }
        return next;
    }

    internal static Dictionary<string, decimal> NonZero(ResourceBag bag)
    {
        var dict = new Dictionary<string, decimal>();
        foreach (var entry in bag.Entries())
        {
            if (entry.Amount != 0m) dict[ResourceIds.Key(entry.Id)] = entry.Amount;
        }
        return dict;
    }

    private static List<ArmyStack> ReadStacks(string json)
    {
        var rows = JsonSerializer.Deserialize<List<StackDto>>(json, ApiJson.Options) ?? new List<StackDto>();
        return rows.Where(row => row.Count > 0).Select(row => new ArmyStack { UnitId = row.UnitId ?? "", Tier = row.Tier, Count = row.Count }).ToList();
    }

    private static StackDto[] ReadDtos(string json)
    {
        return JsonSerializer.Deserialize<StackDto[]>(json, ApiJson.Options) ?? Array.Empty<StackDto>();
    }

    private static CommanderDto ToDto(CommanderRow row)
    {
        return new CommanderDto
        {
            Id = row.Id.ToString(),
            Name = row.Name,
            Title = row.Title,
            Role = row.Role,
            Rarity = row.Rarity,
            Attack = row.Attack,
            Defense = row.Defense,
            Health = row.Health,
            ArmyBoost = row.ArmyBoost,
            Power = row.Power,
            AbilityName = row.AbilityName,
            AbilityType = row.AbilityType
        };
    }

    private static MarchDto ToMarch(MarchRow march, string npcName)
    {
        return new MarchDto
        {
            Id = march.Id.ToString(),
            NpcId = march.NpcId.ToString(),
            NpcName = npcName,
            DepartsAt = march.DepartsAt.ToUniversalTime().ToString("o"),
            ArrivesAt = march.ArrivesAt.ToUniversalTime().ToString("o"),
            Troops = ReadDtos(march.TroopsJson)
        };
    }
}

public sealed class FieldSnapshot
{
    public string ServerNow { get; set; } = "";
    [JsonIgnore]
    public DateTimeOffset ServerNowParsed { get; set; }
    public string Error { get; set; } = "";
    public string Message { get; set; } = "";
    public StackDto[] Troops { get; set; } = Array.Empty<StackDto>();
    public TrainingDto[] Training { get; set; } = Array.Empty<TrainingDto>();
    public bool HasCommander { get; set; }
    public CommanderDto Commander { get; set; } = new();
    public NpcDto[] Npcs { get; set; } = Array.Empty<NpcDto>();
    public bool HasMarch { get; set; }
    public MarchDto March { get; set; } = new();
    public bool HasReport { get; set; }
    public string ReportJson { get; set; } = "";
}

public sealed class StackDto
{
    public string? UnitId { get; set; }
    public int Tier { get; set; }
    public int Count { get; set; }
}

public sealed class TrainingDto
{
    public string Id { get; set; } = "";
    public string UnitId { get; set; } = "";
    public int Tier { get; set; }
    public int Count { get; set; }
    public string Hall { get; set; } = "";
    public string FinishesAt { get; set; } = "";
}

public sealed class CommanderDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public string Role { get; set; } = "";
    public string Rarity { get; set; } = "";
    public int Attack { get; set; }
    public int Defense { get; set; }
    public int Health { get; set; }
    public int ArmyBoost { get; set; }
    public int Power { get; set; }
    public string AbilityName { get; set; } = "";
    public string AbilityType { get; set; } = "";
}

public sealed class NpcDto
{
    public string Id { get; set; } = "";
    public string CampId { get; set; } = "";
    public string Name { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public string Terrain { get; set; } = "";
    public int Level { get; set; }
    public bool Defeated { get; set; }
    public StackDto[] Troops { get; set; } = Array.Empty<StackDto>();
}

public sealed class MarchDto
{
    public string Id { get; set; } = "";
    public string NpcId { get; set; } = "";
    public string NpcName { get; set; } = "";
    public string DepartsAt { get; set; } = "";
    public string ArrivesAt { get; set; } = "";
    public StackDto[] Troops { get; set; } = Array.Empty<StackDto>();
}

public sealed class TrainBody
{
    public string? UnitId { get; set; }
    public int Count { get; set; }
    public int Tier { get; set; } = 1;
}

public sealed class AppointBody
{
    public string? Description { get; set; }
}

public sealed class MarchBody
{
    public Guid NpcId { get; set; }
    public StackDto[]? Stacks { get; set; }
}
