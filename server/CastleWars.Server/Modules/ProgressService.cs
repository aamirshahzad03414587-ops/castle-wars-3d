using System.Text.Json;
using CastleWars.Server.Contracts;
using CastleWars.Server.Infrastructure;
using CastleWars.Simulation;
using Microsoft.EntityFrameworkCore;

namespace CastleWars.Server.Modules;

/// <summary>
/// Server side of heroes, research, hospital, quests, campaign, reports and garrisons. Every decision is made by
/// the shared <see cref="ProgressionDesk"/>; this class only loads and stores the account's Progress record
/// (jsonb in account_progress) and the city's resources and troops inside one locked transaction.
/// </summary>
public static class ProgressService
{
    public static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    public static async Task<(ProgressRow row, Progress progress)> LoadAsync(CastleWarsDb db, Guid accountId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var row = await db.Progress.SingleOrDefaultAsync(item => item.AccountId == accountId, cancellationToken);
        if (row == null)
        {
            row = db.Progress.Local.FirstOrDefault(item => item.AccountId == accountId);
        }
        Progress progress;
        if (row == null)
        {
            progress = Progress.CreateNew();
            row = new ProgressRow { AccountId = accountId, Json = JsonSerializer.Serialize(progress, Json), UpdatedAt = now };
            db.Progress.Add(row);
        }
        else
        {
            progress = JsonSerializer.Deserialize<Progress>(row.Json, Json) ?? Progress.CreateNew();
        }
        progress.Normalise();
        return (row, progress);
    }

    public static void Store(ProgressRow row, Progress progress, DateTimeOffset now)
    {
        row.Json = JsonSerializer.Serialize(progress, Json);
        row.UpdatedAt = now;
    }

    public static async Task<IResult> GetAsync(CastleWarsDb db, IClock clock, Guid accountId, CancellationToken cancellationToken)
    {
        var reply = await InCityAsync(db, clock, accountId, null, async (city, now) =>
        {
            await MilitaryService.ResolveDueAsync(db, city, now, cancellationToken);
            var (row, progress) = await LoadAsync(db, accountId, now, cancellationToken);
            Store(row, progress, now);
            return (200, new DeskReply { progress = ProgressionDesk.View(progress, CityMapper.ToState(city), now) });
        }, cancellationToken);
        return JsonResults.From(reply);
    }

    public static async Task<IResult> PostAsync(CastleWarsDb db, IClock clock, Guid accountId, string key, DeskRequest request, CancellationToken cancellationToken)
    {
        var reply = await InCityAsync(db, clock, accountId, key, async (city, now) =>
        {
            await MilitaryService.ResolveDueAsync(db, city, now, cancellationToken);
            var (row, progress) = await LoadAsync(db, accountId, now, cancellationToken);
            var state = CityMapper.ToState(city);
            int seed = System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue);
            var fx = ProgressionDesk.Apply(progress, request, state, now, seed, out var result);
            foreach (var t in fx.TroopsHome) await MilitaryService.AddTroopsAsync(db, city.Id, t.unitId, t.tier, t.count, cancellationToken);
            if (!result.Ok)
            {
                Store(row, progress, now);
                return (400, new DeskReply { error = result.Code ?? "rejected", message = result.Message ?? "Rejected.", progress = ProgressionDesk.View(progress, state, now) });
            }
            if (fx.Spent.AnyNonZero()) MilitaryService.Spend(city, fx.Spent);
            if (fx.Granted.AnyNonZero()) MilitaryService.AddResources(city, fx.Granted);
            foreach (var t in result.Troops) await MilitaryService.AddTroopsAsync(db, city.Id, t.unitId, t.tier, t.count, cancellationToken);
            if (request.action == "heal") foreach (var t in progress.healJob.troops) Quests.Record(progress, QuestEvent.Heal, t.count, now);
            Store(row, progress, now);
            var body = new DeskReply
            {
                newHeroes = result.Heroes, granted = ProgressionDesk.Lines(fx.Granted), ticketsGranted = result.TicketsGranted,
                progress = ProgressionDesk.View(progress, CityMapper.ToState(city), now)
            };
            db.LedgerEntries.Add(new LedgerEntry
            {
                Id = Guid.NewGuid(),
                AccountId = accountId,
                IdempotencyKey = key,
                Action = "progress:" + request.action,
                DeltasJson = JsonSerializer.Serialize(MilitaryService.NonZero(fx.Granted.Add(Negate(fx.Spent))), ApiJson.Options),
                BalancesJson = "{}",
                ResultJson = JsonSerializer.Serialize(body, Json),
                CreatedAt = now
            });
            return (200, body);
        }, cancellationToken);
        return JsonResults.From(reply);
    }

    /// <summary>Quest progress for city and drill actions that happen outside the desk.</summary>
    public static async Task RecordAsync(CastleWarsDb db, Guid accountId, QuestEvent ev, int amount, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var (row, progress) = await LoadAsync(db, accountId, now, cancellationToken);
        Quests.Record(progress, ev, amount, now);
        Store(row, progress, now);
    }

    private static ResourceBag Negate(ResourceBag bag)
    {
        var next = new ResourceBag();
        foreach (var entry in bag.Entries()) if (entry.Amount != 0m) next = next.Set(entry.Id, -entry.Amount);
        return next;
    }

    private static async Task<ApiReply> InCityAsync(CastleWarsDb db, IClock clock, Guid accountId, string? clientKey, Func<City, DateTimeOffset, Task<(int status, DeskReply body)>> work, CancellationToken cancellationToken)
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
                return new ApiReply(200, existing.ResultJson, true);
            }
        }
        db.ChangeTracker.Clear();
        var city = await db.Cities.Include(item => item.Resources).Include(item => item.Buildings).SingleAsync(item => item.Id == cityId, cancellationToken);
        var now = clock.UtcNow;
        var (status, body) = await work(city, now);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new ApiReply(status, JsonSerializer.Serialize(body, Json), false);
    }
}
