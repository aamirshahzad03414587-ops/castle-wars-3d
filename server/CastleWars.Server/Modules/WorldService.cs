using System.Text.Json;
using CastleWars.Server.Contracts;
using CastleWars.Server.Infrastructure;
using CastleWars.Simulation;
using Microsoft.EntityFrameworkCore;

namespace CastleWars.Server.Modules;

/// <summary>
/// Server side of alliances, the state map, reinforcements and the weekly cross-state war. Every rule is in the
/// shared <see cref="WorldDesk"/>; this class loads the state's WorldData (jsonb in state_worlds) and the war partner's,
/// builds the acting lord from the database, and applies the effects (troops, purse, timers, other lords' garrisons
/// and losses) in one transaction that holds the city row and both state locks.
/// </summary>
public static class WorldService
{
    /// <summary>GET /world?x=&amp;y= : the state map streamed round a focus tile (M10c coordinate jump); the keep by default.</summary>
    public static async Task<IResult> GetAsync(CastleWarsDb db, IClock clock, Guid accountId, CancellationToken cancellationToken, int focusX = -1, int focusY = -1)
        => JsonResults.From(await RunAsync(db, clock, accountId, null, null, cancellationToken, focusX, focusY));

    public static async Task<IResult> PostAsync(CastleWarsDb db, IClock clock, Guid accountId, string key, WorldRequest request, CancellationToken cancellationToken)
        => JsonResults.From(await RunAsync(db, clock, accountId, key, request, cancellationToken));

    private static async Task<ApiReply> RunAsync(CastleWarsDb db, IClock clock, Guid accountId, string? key, WorldRequest? request, CancellationToken cancellationToken, int focusX = -1, int focusY = -1)
    {
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var cityId = await db.Cities.Where(c => c.AccountId == accountId).Select(c => c.Id).SingleAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM cities WHERE id = {cityId} FOR UPDATE", cancellationToken);
        if (key != null)
        {
            var existing = await db.LedgerEntries.AsNoTracking().FirstOrDefaultAsync(e => e.AccountId == accountId && e.IdempotencyKey == key, cancellationToken);
            if (existing != null) { await tx.CommitAsync(cancellationToken); return new ApiReply(200, existing.ResultJson, true); }
        }
        db.ChangeTracker.Clear();
        var now = clock.UtcNow;
        var profile = await db.Profiles.Include(p => p.State).SingleAsync(p => p.AccountId == accountId, cancellationToken);
        var state = profile.State ?? await db.KingdomStates.SingleAsync(s => s.Id == profile.StateId, cancellationToken);
        int partnerSeq = WorldDesk.WarPartner(state.Sequence);
        var partner = await db.KingdomStates.AsNoTracking().SingleOrDefaultAsync(s => s.Sequence == partnerSeq, cancellationToken);
        string enemyId = partner != null ? partner.Id : "border-" + state.Id;
        // lock both worlds in a fixed order so two states raiding each other cannot deadlock
        foreach (var id in new[] { state.Id, enemyId }.OrderBy(x => x, StringComparer.Ordinal))
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({"world:" + id}))", cancellationToken);

        var (worldRow, world) = await LoadWorldAsync(db, state.Id, () => new WorldData { stateId = state.Id, stateName = state.Name, sequence = state.Sequence, cap = state.Cap, lastBotTick = now.ToUnixTimeSeconds() }, now, cancellationToken);
        var (enemyRow, enemy) = await LoadWorldAsync(db, enemyId, () => partner != null
            ? new WorldData { stateId = partner.Id, stateName = partner.Name, sequence = partner.Sequence, cap = partner.Cap, lastBotTick = now.ToUnixTimeSeconds() }
            : WorldDesk.Generate(enemyId, KingdomRules.StateName(partnerSeq) + " (border)", partnerSeq, KingdomRules.DefaultCastleCap, unchecked((int)Rng.HashString(enemyId)), now, true), now, cancellationToken);

        // every lord of the state stands on its map, even before opening it
        var known = new HashSet<string>(world.castles.Select(c => c.id));
        foreach (var lord in await db.Profiles.AsNoTracking().Where(p => p.StateId == state.Id).Select(p => new { p.AccountId, p.DisplayName }).ToListAsync(cancellationToken))
            if (!known.Contains(lord.AccountId.ToString())) WorldDesk.Register(world, lord.AccountId.ToString(), string.IsNullOrWhiteSpace(lord.DisplayName) ? "Lord" : lord.DisplayName, now.ToUnixTimeSeconds());
        if (partner != null)
        {
            var theirs = new HashSet<string>(enemy.castles.Select(c => c.id));
            foreach (var lord in await db.Profiles.AsNoTracking().Where(p => p.StateId == partner.Id).Select(p => new { p.AccountId, p.DisplayName }).ToListAsync(cancellationToken))
                if (!theirs.Contains(lord.AccountId.ToString())) WorldDesk.Register(enemy, lord.AccountId.ToString(), string.IsNullOrWhiteSpace(lord.DisplayName) ? "Lord" : lord.DisplayName, now.ToUnixTimeSeconds());
        }

        var city = await db.Cities.Include(c => c.Resources).Include(c => c.Buildings).SingleAsync(c => c.Id == cityId, cancellationToken);
        await MilitaryService.ResolveDueAsync(db, city, now, cancellationToken);
        var (progressRow, progress) = await ProgressService.LoadAsync(db, accountId, now, cancellationToken);
        var cityState = CityMapper.ToState(city);
        var actor = await ActorAsync(db, profile, city, cityState, progress, now, cancellationToken);

        WorldEffects fx;
        WorldResult result = WorldResult.Done();
        if (request == null) fx = WorldDesk.Sync(world, enemy, actor, now);
        else fx = WorldDesk.Apply(world, enemy, actor, request, cityState, now, System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue), out result);

        // quest bookkeeping for chat lines, the alliance and gathered loads, shared with the offline realm
        var meOnMap = world.Castle(accountId.ToString());
        ProgressionDesk.AfterWorld(progress, request, result, fx, meOnMap != null && !string.IsNullOrEmpty(meOnMap.allianceId), now);

        // effects that touch this lord
        foreach (var t in fx.TroopsOut) await TakeTroopsAsync(db, city.Id, t, cancellationToken);
        foreach (var t in fx.TroopsBack) await MilitaryService.AddTroopsAsync(db, city.Id, t.unitId, t.tier, t.count, cancellationToken);
        if (fx.Spent.AnyNonZero()) MilitaryService.Spend(city, fx.Spent);
        if (fx.Granted.AnyNonZero()) MilitaryService.AddResources(city, fx.Granted);
        if (fx.BuildSecondsSaved > 0)
        {
            var job = city.Buildings.Where(b => b.FinishesAt.HasValue && b.FinishesAt > now).OrderBy(b => b.FinishesAt).FirstOrDefault();
            // a help that covers the rest of the timer leaves it due now; the next settle completes it
            if (job != null) job.FinishesAt = Max(now, job.FinishesAt!.Value.AddSeconds(-fx.BuildSecondsSaved));
        }
        if (fx.ResearchSecondsSaved > 0 && progress.hasResearchJob)
            progress.researchJob.finishesAt = Math.Max(now.ToUnixTimeSeconds(), progress.researchJob.finishesAt - fx.ResearchSecondsSaved);
        // every raid column that arrived since the last visit fought; each gets its report and wounded
        foreach (var b in fx.Battles)
        {
            var battleJson = JsonSerializer.Serialize(b.Report, ApiJson.Options);
            ProgressionDesk.AfterBattle(progress, b.Report, b.Title, MilitaryService.Level(city, BuildingId.Hospital), battleJson, now);
        }
        // effects that touch other lords: allied garrisons and war losses
        foreach (var g in fx.Garrison)
        {
            if (!Guid.TryParse(g.TargetId, out var target)) continue;
            if (target == accountId) { WorldDesk.House(progress, g, now); continue; }
            var (row, hostProgress) = await ProgressService.LoadAsync(db, target, now, cancellationToken);
            WorldDesk.House(hostProgress, g, now);
            ProgressService.Store(row, hostProgress, now);
        }
        foreach (var loss in fx.DefenderLosses)
        {
            if (!Guid.TryParse(loss.TargetId, out var target)) continue;
            var targetCity = await db.Cities.Where(c => c.AccountId == target).Select(c => c.Id).SingleOrDefaultAsync(cancellationToken);
            if (targetCity == Guid.Empty) continue;
            foreach (var t in loss.Lost) await TakeTroopsAsync(db, targetCity, t, cancellationToken, clamp: true);
        }
        ProgressService.Store(progressRow, progress, now);
        Save(worldRow, world, now);
        Save(enemyRow, enemy, now);

        // the view sees the troops as they are after this action
        actor.Home = ApplyHome(actor.Home, fx);
        var reply = new WorldReply
        {
            error = result.Ok ? "" : result.Code, message = result.Message ?? "", world = WorldDesk.View(world, enemy, actor, now, focusX, focusY),
            battleTitle = fx.BattleTitle ?? "", battleWinner = fx.Battle?.Winner ?? "", battleSummary = fx.Battle?.Summary ?? ""
        };
        var json = JsonSerializer.Serialize(reply, ProgressService.Json);
        // every gather column that came home is ledgered once, by its id, whichever request found it home
        var gathered = new ResourceBag();
        foreach (var g in fx.Gathered)
        {
            var cargo = ResourceBag.Of((g.Resource, (decimal)g.Amount));
            gathered = gathered.Add(cargo);
            db.LedgerEntries.Add(new LedgerEntry
            {
                Id = Guid.NewGuid(), AccountId = accountId, IdempotencyKey = "gather:" + world.stateId + ":" + g.Id, Action = "gather_return",
                DeltasJson = JsonSerializer.Serialize(MilitaryService.NonZero(cargo), ApiJson.Options),
                BalancesJson = "{}", ResultJson = "{}", CreatedAt = now
            });
        }
        var deltas = fx.Granted.Subtract(gathered).Subtract(fx.Spent);
        if (key != null && request != null && result.Ok)
        {
            db.LedgerEntries.Add(new LedgerEntry
            {
                Id = Guid.NewGuid(), AccountId = accountId, IdempotencyKey = key, Action = "world:" + request.action,
                DeltasJson = JsonSerializer.Serialize(MilitaryService.NonZero(deltas), ApiJson.Options),
                BalancesJson = "{}", ResultJson = json, CreatedAt = now
            });
        }
        else if (deltas.AnyNonZero())
        {
            // war loot found on a plain visit (a raid that landed since the last one)
            db.LedgerEntries.Add(new LedgerEntry
            {
                Id = Guid.NewGuid(), AccountId = accountId, IdempotencyKey = "world-sync:" + Guid.NewGuid().ToString("N"), Action = "world:sync",
                DeltasJson = JsonSerializer.Serialize(MilitaryService.NonZero(deltas), ApiJson.Options),
                BalancesJson = "{}", ResultJson = "{}", CreatedAt = now
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new ApiReply(result.Ok ? 200 : 400, json, false);
    }

    private static async Task<WorldActor> ActorAsync(CastleWarsDb db, Profile profile, City city, CityState cityState, Progress progress, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var rows = await db.Troops.Where(t => t.CityId == city.Id && t.Count > 0).ToListAsync(cancellationToken);
        var home = rows.Select(t => new UnitCount { unitId = t.UnitId, tier = t.Tier, count = t.Count }).ToList();
        var building = city.Buildings.Where(b => b.FinishesAt.HasValue && b.FinishesAt > now).OrderBy(b => b.FinishesAt).FirstOrDefault();
        var node = progress.hasResearchJob ? ResearchCatalog.Get(progress.researchJob.id) : null;
        return new WorldActor
        {
            Id = profile.AccountId.ToString(),
            Name = string.IsNullOrWhiteSpace(profile.DisplayName) ? "Lord" : profile.DisplayName,
            KeepLevel = Math.Max(0, MilitaryService.Level(city, BuildingId.RoyalCastle)),
            Power = CityEngine.CityPower(cityState) + WorldDesk.Power(home, 0),
            Home = home,
            GarrisonFrom = progress.garrison.Select(g => g.fromId).Distinct().ToList(),
            Building = building != null,
            BuildingLabel = building != null ? building.Kind + " " + building.Level : "",
            Researching = progress.hasResearchJob && progress.researchJob.finishesAt > now.ToUnixTimeSeconds(),
            ResearchLabel = node != null ? node.Name + " " + progress.researchJob.toLevel : "",
            Commander = ProgressionDesk.Commander(progress),
            Mods = Research.Modifiers(progress, false),
            HospitalLevel = MilitaryService.Level(city, BuildingId.Hospital),
            WatchtowerLevel = MilitaryService.Level(city, BuildingId.Watchtower)
        };
    }

    private static List<UnitCount> ApplyHome(List<UnitCount> home, WorldEffects fx)
    {
        var list = WorldDesk.Copy(home);
        foreach (var t in fx.TroopsOut) Add(list, t, -t.count);
        foreach (var t in fx.TroopsBack) Add(list, t, t.count);
        list.RemoveAll(t => t.count <= 0);
        return list;
    }

    private static void Add(List<UnitCount> list, UnitCount t, int delta)
    {
        var row = list.FirstOrDefault(x => x.unitId == t.unitId && x.tier == t.tier);
        if (row == null) list.Add(new UnitCount { unitId = t.unitId, tier = t.tier, count = delta });
        else row.count += delta;
    }

    private static async Task TakeTroopsAsync(CastleWarsDb db, Guid cityId, UnitCount t, CancellationToken cancellationToken, bool clamp = false)
    {
        var row = db.Troops.Local.FirstOrDefault(x => x.CityId == cityId && x.UnitId == t.unitId && x.Tier == t.tier)
            ?? await db.Troops.SingleOrDefaultAsync(x => x.CityId == cityId && x.UnitId == t.unitId && x.Tier == t.tier, cancellationToken);
        if (row == null) { if (clamp) return; throw new InvalidOperationException("troops missing for " + t.unitId); }
        row.Count = clamp ? Math.Max(0, row.Count - t.count) : row.Count - t.count;
        if (row.Count < 0) throw new InvalidOperationException("troops went negative for " + t.unitId);
    }

    private static async Task<(StateWorldRow row, WorldData world)> LoadWorldAsync(CastleWarsDb db, string stateId, Func<WorldData> create, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var row = await db.Worlds.SingleOrDefaultAsync(w => w.StateId == stateId, cancellationToken);
        WorldData world;
        if (row == null)
        {
            world = create();
            row = new StateWorldRow { StateId = stateId, Json = JsonSerializer.Serialize(world, ProgressService.Json), UpdatedAt = now };
            db.Worlds.Add(row);
        }
        else world = JsonSerializer.Deserialize<WorldData>(row.Json, ProgressService.Json) ?? create();
        world.Normalise();
        return (row, world);
    }

    private static void Save(StateWorldRow row, WorldData world, DateTimeOffset now)
    {
        row.Json = JsonSerializer.Serialize(world, ProgressService.Json);
        row.UpdatedAt = now;
    }

    private static DateTimeOffset Max(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;
}
