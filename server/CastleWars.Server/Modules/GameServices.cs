using System.Text.Json;
using CastleWars.Server.Contracts;
using CastleWars.Server.Infrastructure;
using CastleWars.Simulation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CastleWars.Server.Modules;

public sealed class KingdomOptions
{
    public int CastleCap { get; set; } = KingdomRules.DefaultCastleCap;
}

public sealed class GameServices
{
    private readonly CastleWarsDb _db;
    private readonly IClock _clock;
    private readonly PasswordService _passwords;
    private readonly TokenService _tokens;
    private readonly AuthOptions _auth;
    private readonly CityNotifier _notifier;
    private readonly int _castleCap;

    public GameServices(
        CastleWarsDb db,
        IClock clock,
        PasswordService passwords,
        TokenService tokens,
        AuthOptions auth,
        CityNotifier notifier,
        KingdomOptions kingdom)
    {
        _db = db;
        _clock = clock;
        _passwords = passwords;
        _tokens = tokens;
        _auth = auth;
        _notifier = notifier;
        _castleCap = kingdom.CastleCap < 1 ? 1 : kingdom.CastleCap;
    }

    public async Task<IResult> GuestAsync(string? deviceId, string? displayName, CancellationToken cancellationToken)
    {
        if (!InputRules.DeviceId(deviceId))
        {
            return Error(400, "bad_request", "The device id must be 16 to 80 letters, numbers, dashes or underscores.");
        }
        var existing = await _db.Accounts.Include(account => account.Profile)
            .FirstOrDefaultAsync(account => account.DeviceId == deviceId, cancellationToken);
        if (existing?.Profile != null)
        {
            return await IssueAsync(existing, existing.Profile, cancellationToken);
        }
        var name = InputRules.DisplayName(displayName) ? displayName!.Trim() : "Lord " + deviceId![..4];
        return await CreateAccountAsync(null, deviceId, null, name, true, cancellationToken);
    }

    public async Task<IResult> RegisterAsync(string? email, string? password, string? displayName, CancellationToken cancellationToken)
    {
        if (!InputRules.Email(email) || !InputRules.Password(password) || !InputRules.DisplayName(displayName))
        {
            return Error(400, "bad_request", "Use a real email, a display name of 2 to 24 characters, and a password of at least 8.");
        }
        return await CreateAccountAsync(email!.Trim().ToLowerInvariant(), null, password, displayName!.Trim(), false, cancellationToken);
    }

    public async Task<IResult> LoginAsync(string? email, string? password, CancellationToken cancellationToken)
    {
        if (!InputRules.Email(email) || string.IsNullOrEmpty(password))
        {
            return Error(401, "invalid_credentials", "The email or the password is wrong.");
        }
        var normalized = email!.Trim().ToLowerInvariant();
        var account = await _db.Accounts.Include(item => item.Profile)
            .FirstOrDefaultAsync(item => item.Email == normalized, cancellationToken);
        if (account?.Profile == null || account.PasswordHash == null || !_passwords.Verify(account, account.PasswordHash, password))
        {
            return Error(401, "invalid_credentials", "The email or the password is wrong.");
        }
        return await IssueAsync(account, account.Profile, cancellationToken);
    }

    public async Task<IResult> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return Error(401, "invalid_credentials", "That refresh token is not valid.");
        }
        var hash = TokenService.HashRefresh(refreshToken);
        var row = await _db.RefreshTokens.Include(token => token.Account!).ThenInclude(account => account.Profile)
            .FirstOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);
        if (row?.Account?.Profile == null || row.RevokedAt != null || row.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            return Error(401, "invalid_credentials", "That refresh token is not valid.");
        }
        // revoke with a conditional update so two concurrent refreshes of one token cannot both win
        var revokedAt = DateTimeOffset.UtcNow;
        int won = await _db.RefreshTokens.Where(token => token.Id == row.Id && token.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(token => token.RevokedAt, revokedAt), cancellationToken);
        if (won != 1)
        {
            return Error(401, "invalid_credentials", "That refresh token is not valid.");
        }
        row.RevokedAt = revokedAt;
        _db.Entry(row).State = EntityState.Unchanged;
        return await IssueAsync(row.Account, row.Account.Profile, cancellationToken);
    }

    public async Task<IResult> RenameAsync(Guid accountId, string? displayName, CancellationToken cancellationToken)
    {
        if (!InputRules.DisplayName(displayName))
        {
            return Error(400, "bad_request", "A display name is 2 to 24 letters, numbers, spaces, apostrophes or hyphens.");
        }
        var profile = await _db.Profiles.SingleAsync(item => item.AccountId == accountId, cancellationToken);
        profile.DisplayName = displayName!.Trim();
        await _db.SaveChangesAsync(cancellationToken);
        return Results.Json(ProfileBody(profile), ApiJson.Options);
    }

    public async Task<IResult> SetCosmeticsAsync(Guid accountId, string? castleSkinId, string? legionSkinId, CancellationToken cancellationToken)
    {
        castleSkinId ??= "";
        legionSkinId ??= "";
        if (!InputRules.SkinId(castleSkinId) || !InputRules.SkinId(legionSkinId))
        {
            return Error(400, "bad_request", "A skin id is empty or 1 to 40 lower-case letters, numbers, dashes or underscores.");
        }
        var profile = await _db.Profiles.SingleAsync(item => item.AccountId == accountId, cancellationToken);
        profile.CastleSkinId = castleSkinId;
        profile.LegionSkinId = legionSkinId;
        await _db.SaveChangesAsync(cancellationToken);
        return Results.Json(new
        {
            castleSkinId = profile.CastleSkinId,
            legionSkinId = profile.LegionSkinId,
            affectsStats = Cosmetics.AffectsStats
        }, ApiJson.Options);
    }

    public async Task<IResult> ProfileAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var profile = await _db.Profiles.Include(item => item.State).SingleAsync(item => item.AccountId == accountId, cancellationToken);
        return Results.Json(ProfileBody(profile), ApiJson.Options);
    }

    public IResult War()
    {
        var window = WarWindow.Evaluate(_clock.UtcNow);
        return Results.Json(new
        {
            open = window.Open,
            startsAt = window.StartsAt,
            endsAt = window.EndsAt,
            key = window.Key
        }, ApiJson.Options);
    }

    public async Task<IResult> GetCityAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var reply = await RunAsync(accountId, null, bare: true, (state, now) =>
        {
            var settled = CityEngine.Settle(state, now);
            return new CityWork(true, "", "", settled.State, settled.Accrued, new ResourceBag(), false, "sync", false);
        }, cancellationToken);
        return JsonResults.From(reply);
    }

    public async Task<string> ReadCityJsonAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var reply = await RunAsync(accountId, null, bare: true, (state, now) =>
        {
            var settled = CityEngine.Settle(state, now);
            return new CityWork(true, "", "", settled.State, settled.Accrued, new ResourceBag(), false, "sync", false);
        }, cancellationToken, poke: false);
        if (reply.Status != 200) throw new InvalidOperationException("The city could not be read.");
        return reply.Json;
    }

    public async Task<IResult> PlaceAsync(Guid accountId, string idempotencyKey, string? buildingId, int x, int y, CancellationToken cancellationToken, int rotation = 0)
    {
        if (!BuildingCatalog.TryGet(buildingId ?? "", out var definition))
        {
            return Error(400, RuleCodes.UnknownBuilding, "That building is not in the ledger.");
        }
        var kind = definition.Id;
        var id = Guid.NewGuid();
        var reply = await RunAsync(accountId, idempotencyKey, bare: false, (state, now) =>
        {
            var action = CityEngine.Place(state, id, kind, x, y, now, rotation);
            return new CityWork(action.Ok, action.Code, action.Message, action.State, action.Accrued, action.Spent, action.Ok, "place", false);
        }, cancellationToken);
        return JsonResults.From(reply);
    }

    public async Task<IResult> UpgradeAsync(Guid accountId, string idempotencyKey, Guid buildingId, CancellationToken cancellationToken)
    {
        var reply = await RunAsync(accountId, idempotencyKey, bare: false, (state, now) =>
        {
            var action = CityEngine.Upgrade(state, buildingId, now);
            return new CityWork(action.Ok, action.Code, action.Message, action.State, action.Accrued, action.Spent, action.Ok, "upgrade", false);
        }, cancellationToken);
        return JsonResults.From(reply);
    }

    /// <summary>M10c: turns a hall a quarter at a time; the turned footprint is checked like a placement.</summary>
    public async Task<IResult> RotateAsync(Guid accountId, string idempotencyKey, Guid buildingId, int rotation, CancellationToken cancellationToken)
    {
        var reply = await RunAsync(accountId, idempotencyKey, bare: false, (state, now) =>
        {
            var action = CityEngine.Rotate(state, buildingId, rotation, now);
            return new CityWork(action.Ok, action.Code, action.Message, action.State, action.Accrued, action.Spent, action.Ok, "rotate", false);
        }, cancellationToken);
        return JsonResults.From(reply);
    }

    /// <summary>M15: stops the masons; half the level's cost returns (recorded in the ledger as a gain).</summary>
    public Task<IResult> CancelWorkAsync(Guid accountId, string idempotencyKey, Guid buildingId, CancellationToken cancellationToken) =>
        CityActionAsync(accountId, idempotencyKey, "cancel", (state, now) => CityEngine.CancelWork(state, buildingId, now), cancellationToken);

    /// <summary>M15: tears a hall down (the keep and the halls it stands on are refused).</summary>
    public Task<IResult> DemolishAsync(Guid accountId, string idempotencyKey, Guid buildingId, CancellationToken cancellationToken) =>
        CityActionAsync(accountId, idempotencyKey, "demolish", (state, now) => CityEngine.Demolish(state, buildingId, now), cancellationToken);

    /// <summary>M15: moves a hall; the new footprint is checked like a placement.</summary>
    public Task<IResult> MoveAsync(Guid accountId, string idempotencyKey, Guid buildingId, int x, int y, int rotation, CancellationToken cancellationToken) =>
        CityActionAsync(accountId, idempotencyKey, "move", (state, now) => CityEngine.Move(state, buildingId, x, y, rotation, now), cancellationToken);

    private async Task<IResult> CityActionAsync(Guid accountId, string idempotencyKey, string name, Func<CityState, DateTimeOffset, ActionResult> run, CancellationToken cancellationToken)
    {
        var reply = await RunAsync(accountId, idempotencyKey, bare: false, (state, now) =>
        {
            var action = run(state, now);
            return new CityWork(action.Ok, action.Code, action.Message, action.State, action.Accrued, action.Spent, action.Ok, name, false);
        }, cancellationToken);
        return JsonResults.From(reply);
    }

    /// <summary>M10c: buys the next 16-tile ring of land.</summary>
    public async Task<IResult> UnlockLandAsync(Guid accountId, string idempotencyKey, CancellationToken cancellationToken)
    {
        var reply = await RunAsync(accountId, idempotencyKey, bare: false, (state, now) =>
        {
            var action = CityEngine.UnlockLand(state, now);
            return new CityWork(action.Ok, action.Code, action.Message, action.State, action.Accrued, action.Spent, action.Ok, "unlock_land", false);
        }, cancellationToken);
        return JsonResults.From(reply);
    }

    public async Task<IResult> CollectAsync(Guid accountId, string idempotencyKey, CancellationToken cancellationToken)
    {
        var reply = await RunAsync(accountId, idempotencyKey, bare: false, (state, now) =>
        {
            var settled = CityEngine.Settle(state, now);
            return new CityWork(true, "", "", settled.State, settled.Accrued, new ResourceBag(), true, "collect", true);
        }, cancellationToken);
        return JsonResults.From(reply);
    }

    private async Task<IResult> CreateAccountAsync(string? email, string? deviceId, string? password, string displayName, bool isGuest, CancellationToken cancellationToken)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({804211L})", cancellationToken);
            var rows = await _db.KingdomStates.ToListAsync(cancellationToken);
            var slots = rows.Select(row => new StateSlot
            {
                Id = row.Id,
                Sequence = row.Sequence,
                CastleCount = row.CastleCount,
                Cap = row.Cap,
                Status = row.Status
            }).ToList();
            var assigned = KingdomRules.AssignCastle(slots, _castleCap);
            foreach (var slot in assigned.States)
            {
                var row = rows.FirstOrDefault(item => item.Id == slot.Id);
                if (row == null)
                {
                    _db.KingdomStates.Add(new KingdomState
                    {
                        Id = slot.Id,
                        Sequence = slot.Sequence,
                        Name = KingdomRules.StateName(slot.Sequence),
                        CastleCount = slot.CastleCount,
                        Cap = slot.Cap,
                        Status = slot.Status
                    });
                }
                else
                {
                    row.CastleCount = slot.CastleCount;
                    row.Cap = slot.Cap;
                    row.Status = slot.Status;
                }
            }

            var now = _clock.UtcNow;
            var account = new Account
            {
                Id = Guid.NewGuid(),
                Email = email,
                DeviceId = deviceId,
                CreatedAt = now
            };
            if (password != null)
            {
                account.PasswordHash = _passwords.Hash(account, password);
            }
            var profile = new Profile
            {
                AccountId = account.Id,
                DisplayName = displayName,
                IsGuest = isGuest,
                StateId = assigned.StateId,
                CastleSkinId = "",
                LegionSkinId = ""
            };
            var castleId = Guid.NewGuid();
            var state = CityEngine.CreateNew(now, castleId);
            var city = new City
            {
                Id = Guid.NewGuid(),
                AccountId = account.Id,
                LastResourceAt = state.LastResourceAt,
                CreatedAt = now
            };
            _db.Accounts.Add(account);
            _db.Profiles.Add(profile);
            _db.Cities.Add(city);
            CityMapper.Apply(city, state);
            MilitaryService.SeedCamps(_db, city.Id);
            AddLedger(account.Id, "grant:" + account.Id.ToString("N"), "grant", state.Resources, state.Resources, "{}", now);
            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return await IssueAsync(account, profile, cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUnique(ex))
        {
            await tx.RollbackAsync(cancellationToken);
            var constraint = (ex.InnerException as PostgresException)?.ConstraintName ?? "";
            if (constraint.Contains("email", StringComparison.OrdinalIgnoreCase))
            {
                return Error(409, "email_taken", "That email is already registered.");
            }
            if (deviceId != null)
            {
                // a retried guest sign-in raced the first one: hand back the kingdom that won, never a second one
                _db.ChangeTracker.Clear();
                var winner = await _db.Accounts.Include(item => item.Profile)
                    .FirstOrDefaultAsync(item => item.DeviceId == deviceId, cancellationToken);
                if (winner?.Profile != null) return await IssueAsync(winner, winner.Profile, cancellationToken);
            }
            return Error(409, "conflict", "That account already exists.");
        }
    }

    private async Task<IResult> IssueAsync(Account account, Profile profile, CancellationToken cancellationToken)
    {
        var (access, expires) = _tokens.CreateAccessToken(account, profile.DisplayName);
        var refresh = _tokens.NewRefreshToken();
        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            AccountId = account.Id,
            TokenHash = TokenService.HashRefresh(refresh),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(_auth.RefreshTokenDays),
            CreatedAt = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
        return Results.Json(new
        {
            accessToken = access,
            refreshToken = refresh,
            expiresAt = expires,
            accountId = account.Id,
            displayName = profile.DisplayName,
            isGuest = profile.IsGuest,
            stateId = profile.StateId
        }, ApiJson.Options);
    }

    private async Task<ApiReply> RunAsync(Guid accountId, string? clientKey, bool bare, Func<CityState, DateTimeOffset, CityWork> work, CancellationToken cancellationToken, bool poke = true)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);
        var cityId = await _db.Cities.Where(city => city.AccountId == accountId).Select(city => city.Id).SingleAsync(cancellationToken);
        await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM cities WHERE id = {cityId} FOR UPDATE", cancellationToken);
        if (clientKey != null)
        {
            var existing = await _db.LedgerEntries.AsNoTracking()
                .FirstOrDefaultAsync(entry => entry.AccountId == accountId && entry.IdempotencyKey == clientKey, cancellationToken);
            if (existing != null)
            {
                await tx.CommitAsync(cancellationToken);
                return new ApiReply(StatusCodes.Status200OK, existing.ResultJson, true);
            }
        }

        _db.ChangeTracker.Clear();
        var city = await _db.Cities.Include(item => item.Buildings).Include(item => item.Resources)
            .SingleAsync(item => item.Id == cityId, cancellationToken);
        var profile = await _db.Profiles.Include(item => item.State)
            .SingleAsync(item => item.AccountId == accountId, cancellationToken);
        var now = _clock.UtcNow;
        await MilitaryService.ResolveDueAsync(_db, city, now, cancellationToken);
        var before = CityMapper.ToState(city);
        // M10b: the garrison eats and drinks, and deserts when both stores are empty past the grace period
        var troopRows = await _db.Troops.Where(row => row.CityId == city.Id && row.Count > 0).ToListAsync(cancellationToken);
        foreach (var row in troopRows) before.Troops.Add(new TroopStack { UnitId = row.UnitId, Tier = row.Tier, Count = row.Count });
        var outcome = work(before, now);
        foreach (var row in troopRows)
        {
            var left = outcome.State.Troops.FirstOrDefault(t => t.UnitId == row.UnitId && t.Tier == row.Tier);
            if (left != null && left.Count < row.Count) row.Count = left.Count;
        }
        var (progressRow, progress) = await ProgressService.LoadAsync(_db, accountId, now, cancellationToken);
        var researchBonus = Research.ProductionBonus(progress, outcome.Accrued, outcome.State);
        if (researchBonus.AnyNonZero()) outcome.State.Resources = outcome.State.Resources.Add(researchBonus);
        Quests.Record(progress, QuestEvent.Login, 1, now);
        if (outcome.Ok && outcome.Action == "collect") Quests.Record(progress, QuestEvent.Collect, 1, now);
        if (outcome.Ok && (outcome.Action == "place" || outcome.Action == "upgrade")) Quests.Record(progress, QuestEvent.Upgrade, 1, now);
        ProgressService.Store(progressRow, progress, now);
        CityMapper.Apply(city, outcome.State);

        if (!outcome.AccrualIsTheAction && outcome.Accrued.AnyNonZero())
        {
            AddLedger(accountId, "accrue:" + before.LastResourceAt.UtcTicks, "accrue", outcome.Accrued, outcome.State.Resources, "{}", now);
        }
        string? stored = null;
        if (outcome.WriteAction)
        {
            var payload = CityMapper.Map(outcome.State, profile, now);
            stored = JsonResults.Serialize(new { replayed = false, city = payload });
            var delta = outcome.AccrualIsTheAction ? outcome.Accrued : Negate(outcome.Spent);
            AddLedger(accountId, clientKey!, outcome.Action, delta, outcome.State.Resources, stored, now);
        }

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (clientKey != null && IsUnique(ex))
        {
            await tx.RollbackAsync(cancellationToken);
            var winner = await _db.LedgerEntries.AsNoTracking()
                .FirstOrDefaultAsync(entry => entry.AccountId == accountId && entry.IdempotencyKey == clientKey, cancellationToken);
            if (winner != null)
            {
                return new ApiReply(StatusCodes.Status200OK, winner.ResultJson, true);
            }
            throw;
        }

        if (poke) _notifier.Poke(accountId);
        var cityJson = JsonResults.Serialize(CityMapper.Map(outcome.State, profile, now));
        if (!outcome.Ok)
        {
            var error = JsonResults.Serialize(new { error = outcome.Code, message = outcome.Message, city = CityMapper.Map(outcome.State, profile, now) });
            return new ApiReply(StatusCodes.Status400BadRequest, error, false);
        }
        if (bare)
        {
            return new ApiReply(StatusCodes.Status200OK, cityJson, false);
        }
        return new ApiReply(StatusCodes.Status200OK, stored ?? cityJson, false);
    }

    private void AddLedger(Guid accountId, string key, string action, ResourceBag delta, ResourceBag balances, string resultJson, DateTimeOffset now)
    {
        _db.LedgerEntries.Add(new LedgerEntry
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            IdempotencyKey = key,
            Action = action,
            DeltasJson = JsonSerializer.Serialize(NonZero(delta), ApiJson.Options),
            BalancesJson = JsonSerializer.Serialize(NonZero(balances), ApiJson.Options),
            ResultJson = resultJson,
            CreatedAt = now
        });
    }

    private static Dictionary<string, decimal> NonZero(ResourceBag bag)
    {
        var dict = new Dictionary<string, decimal>();
        foreach (var entry in bag.Entries())
        {
            if (entry.Amount != 0m) dict[ResourceIds.Key(entry.Id)] = entry.Amount;
        }
        return dict;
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

    private static object ProfileBody(Profile profile) => new
    {
        accountId = profile.AccountId,
        displayName = profile.DisplayName,
        isGuest = profile.IsGuest,
        stateId = profile.StateId,
        stateName = profile.State?.Name ?? "",
        castleSkinId = profile.CastleSkinId,
        legionSkinId = profile.LegionSkinId,
        affectsStats = Cosmetics.AffectsStats,
        pity = profile.Pity,
        summons = profile.Summons
    };

    private static IResult Error(int status, string code, string message) =>
        Results.Json(new { error = code, message }, ApiJson.Options, statusCode: status);

    private static bool IsUnique(DbUpdateException exception) =>
        exception.InnerException is PostgresException postgres && postgres.SqlState == PostgresErrorCodes.UniqueViolation;

    private sealed record CityWork(
        bool Ok,
        string Code,
        string Message,
        CityState State,
        ResourceBag Accrued,
        ResourceBag Spent,
        bool WriteAction,
        string Action,
        bool AccrualIsTheAction);
}
