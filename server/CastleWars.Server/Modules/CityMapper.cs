using System.Linq;
using CastleWars.Server.Contracts;
using CastleWars.Server.Infrastructure;
using CastleWars.Simulation;

namespace CastleWars.Server.Modules;

public static class CityMapper
{
    public static CityState ToState(City city)
    {
        var resources = new ResourceBag();
        foreach (var row in city.Resources)
        {
            if (ResourceIds.TryParse(row.Resource, out var id))
            {
                resources = resources.Set(id, row.Amount);
            }
        }
        var buildings = new List<PlacedBuilding>(city.Buildings.Count);
        foreach (var row in city.Buildings)
        {
            buildings.Add(new PlacedBuilding
            {
                Id = row.Id,
                Kind = Enum.Parse<BuildingId>(row.Kind),
                Level = row.Level,
                X = row.X,
                Y = row.Y,
                FinishesAt = row.FinishesAt
            });
        }
        return new CityState
        {
            Buildings = buildings,
            Resources = resources,
            LastResourceAt = city.LastResourceAt,
            Troops = new List<TroopStack>(),
            StarvedSince = city.StarvedSince
        };
    }

    public static void Apply(City city, CityState state)
    {
        city.LastResourceAt = state.LastResourceAt;
        city.StarvedSince = state.StarvedSince;
        foreach (var entry in state.Resources.Entries())
        {
            var key = ResourceIds.Key(entry.Id);
            var row = city.Resources.FirstOrDefault(resource => resource.Resource == key);
            if (row == null)
            {
                city.Resources.Add(new CityResource { CityId = city.Id, Resource = key, Amount = entry.Amount });
            }
            else
            {
                row.Amount = entry.Amount;
            }
        }
        foreach (var building in state.Buildings)
        {
            var row = city.Buildings.FirstOrDefault(item => item.Id == building.Id);
            if (row == null)
            {
                city.Buildings.Add(new CityBuilding
                {
                    Id = building.Id,
                    CityId = city.Id,
                    Kind = building.Kind.ToString(),
                    Level = building.Level,
                    X = building.X,
                    Y = building.Y,
                    FinishesAt = building.FinishesAt
                });
            }
            else
            {
                row.Level = building.Level;
                row.FinishesAt = building.FinishesAt;
            }
        }
    }

    public static CityPayload Map(CityState state, Profile profile, DateTimeOffset now)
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

        var resources = new List<ResourceRow>();
        var storage = new List<StorageRow>();
        foreach (var id in ResourceIds.All)
        {
            resources.Add(new ResourceRow { Id = ResourceIds.Key(id), Amount = Float(state.Resources[id]) });
            decimal perHour = rates[id];
            if (id == ResourceId.Food) perHour -= upkeep;
            if (id == ResourceId.Water) perHour -= drink;
            storage.Add(new StorageRow
            {
                Id = ResourceIds.Key(id),
                Cap = Float(BuildingCatalog.StorageCap(id, castleLevel, warehouse, heroHall)),
                ProtectedAmount = Float(BuildingCatalog.ProtectedAmount(id, warehouse)),
                PerHour = Float(perHour)
            });
        }

        var buildings = new List<BuildingRow>();
        foreach (var building in state.Buildings.OrderBy(item => item.Kind.ToString(), StringComparer.Ordinal))
        {
            var def = BuildingCatalog.Get(building.Kind);
            bool busy = building.FinishesAt.HasValue && building.FinishesAt.Value > now;
            int nextLevel = Math.Min(BuildingCatalog.MaxLevel, building.Level + 1);
            BuildingLevelSpec? spec = building.Level >= BuildingCatalog.MaxLevel ? null : BuildingCatalog.Level(building.Kind, Math.Max(1, nextLevel));
            string code = "";
            string message = "";
            bool can = true;
            if (building.Level >= BuildingCatalog.MaxLevel)
            {
                can = false;
                code = RuleCodes.MaxLevel;
                message = "This building has reached level 30.";
            }
            else if (busy)
            {
                can = false;
                code = RuleCodes.Busy;
                message = "Masons are already working here.";
            }
            else if (CityEngine.RankBlock(state, building, out var rankMessage) is { Length: > 0 } rank)
            {
                can = false;
                code = rank;
                message = rankMessage;
            }
            else if (queueFull)
            {
                can = false;
                code = RuleCodes.QueueFull;
                message = "Every mason is already at work.";
            }
            else if (spec != null && !state.Resources.CanAfford(spec.Cost))
            {
                can = false;
                code = RuleCodes.CannotAfford;
                message = "The stores cannot cover that.";
            }
            buildings.Add(new BuildingRow
            {
                Id = building.Id.ToString(),
                Kind = building.Kind.ToString(),
                Name = def.Name,
                Level = building.Level,
                X = building.X,
                Y = building.Y,
                Width = def.Width,
                Height = def.Height,
                Stage = BuildingCatalog.VisualStage(building.Level),
                Busy = busy,
                FinishesAt = busy ? building.FinishesAt!.Value.ToUniversalTime().ToString("o") : "",
                NextLevel = building.Level >= BuildingCatalog.MaxLevel ? building.Level : nextLevel,
                NextSeconds = spec?.Seconds ?? 0,
                CanUpgrade = can,
                BlockCode = code,
                BlockMessage = message,
                BespokeMesh = def.BespokeMesh,
                Costs = spec == null ? Array.Empty<CostRow>() : Costs(spec.Cost),
                Needs = building.Kind == BuildingId.RoyalCastle && building.Level < BuildingCatalog.MaxLevel
                    ? CityEngine.MissingForCastle(state, building.Level + 1).Select(n => new CostRow { Id = n.kind.ToString(), Amount = n.level }).ToArray()
                    : Array.Empty<CostRow>(),
                PerHour = building.Level > 0 ? Costs(BuildingCatalog.Level(building.Kind, building.Level).ProductionPerHour) : Array.Empty<CostRow>(),
                NextPerHour = spec == null ? Array.Empty<CostRow>() : Costs(spec.ProductionPerHour)
            });
        }

        var options = new List<BuildOptionRow>();
        foreach (var option in CityEngine.BuildOptions(state, now))
        {
            options.Add(new BuildOptionRow
            {
                Kind = option.Kind.ToString(),
                Name = option.Name,
                Width = option.Width,
                Height = option.Height,
                Seconds = option.Seconds,
                Available = option.Available,
                BlockCode = option.BlockCode,
                BlockMessage = option.BlockMessage,
                BespokeMesh = option.BespokeMesh,
                Costs = Costs(option.Cost)
            });
        }

        return new CityPayload
        {
            ServerNow = now.ToUniversalTime().ToString("o"),
            AccountId = profile.AccountId.ToString(),
            DisplayName = profile.DisplayName,
            IsGuest = profile.IsGuest,
            StateId = profile.StateId,
            StateName = profile.State?.Name ?? KingdomRules.StateName(1),
            CastleLevel = castleLevel,
            QueueSlots = queueSlots,
            QueueUsed = queueUsed,
            Power = CityEngine.CityPower(state),
            CastleSkinId = profile.CastleSkinId ?? "",
            LegionSkinId = profile.LegionSkinId ?? "",
            CosmeticsAffectStats = Cosmetics.AffectsStats,
            Resources = resources.ToArray(),
            Storage = storage.ToArray(),
            Buildings = buildings.ToArray(),
            BuildOptions = options.ToArray(),
            Citizens = Population.Citizens(state),
            Happiness = Population.Happiness(state),
            Mood = Population.Mood(state)
        };
    }

    public static CostRow[] Costs(ResourceBag bag)
    {
        var list = new List<CostRow>();
        foreach (var id in new[] { ResourceId.Gold, ResourceId.Food, ResourceId.Lumber, ResourceId.Stone, ResourceId.Ore })
        {
            int amount = (int)bag[id];
            if (amount > 0) list.Add(new CostRow { Id = ResourceIds.Key(id), Amount = amount });
        }
        return list.ToArray();
    }

    private static float Float(decimal value) => (float)decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
