using System.Net.WebSockets;
using System.Text;
using CastleWars.Server.Infrastructure;
using CastleWars.Simulation;
using Microsoft.EntityFrameworkCore;

namespace CastleWars.Server.Modules;

public static class Endpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/", () => Results.Json(new
        {
            game = GameInfo.ProductName,
            campaign = GameInfo.CampaignName,
            studio = GameInfo.Studio,
            bundleId = GameInfo.BundleId,
            simulation = GameInfo.SimulationVersion
        }));

        app.MapGet("/health", async (CastleWarsDb db, CancellationToken cancellationToken) =>
        {
            try
            {
                await db.Database.ExecuteSqlRawAsync("SELECT 1", cancellationToken);
                return Results.Json(new { status = "ok", database = "ok", game = GameInfo.ProductName });
            }
            catch (Exception)
            {
                return Results.Json(new { status = "degraded", database = "down", game = GameInfo.ProductName }, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        });

        app.MapGet("/api/modules", () => Results.Json(ModuleList.All));

        app.MapGet("/api/catalog", () =>
        {
            var buildings = BuildingCatalog.All.Select(def => new
            {
                id = def.Id.ToString(),
                name = def.Name,
                summary = def.Summary,
                width = def.Width,
                height = def.Height,
                minCastleLevel = def.MinCastleLevel,
                unique = def.Unique,
                legacyId = def.LegacyId,
                bespokeMesh = def.BespokeMesh,
                maxLevel = BuildingCatalog.MaxLevel,
                balance = BuildingCatalog.BalanceLabel,
                levelOne = new
                {
                    seconds = def.Levels[0].Seconds,
                    costs = CityMapper.Costs(def.Levels[0].Cost)
                }
            });
            return Results.Json(new
            {
                game = GameInfo.ProductName,
                balance = BuildingCatalog.BalanceLabel,
                note = "Numbers are enforced by CastleWars.Simulation. This list is a summary. The city payload includes the cost of the next level.",
                buildings
            });
        });

        app.MapPost("/api/auth/guest", async (GuestBody body, GameServices game, CancellationToken cancellationToken) =>
            await game.GuestAsync(body.DeviceId, body.DisplayName, cancellationToken));

        app.MapPost("/api/auth/register", async (RegisterBody body, GameServices game, CancellationToken cancellationToken) =>
            await game.RegisterAsync(body.Email, body.Password, body.DisplayName, cancellationToken));

        app.MapPost("/api/auth/login", async (LoginBody body, GameServices game, CancellationToken cancellationToken) =>
            await game.LoginAsync(body.Email, body.Password, cancellationToken));

        app.MapPost("/api/auth/refresh", async (RefreshBody body, GameServices game, CancellationToken cancellationToken) =>
            await game.RefreshAsync(body.RefreshToken, cancellationToken));

        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapGet("/profile", async (HttpContext http, GameServices game, CancellationToken cancellationToken) =>
            await game.ProfileAsync(RequireAccount(http), cancellationToken));
        api.MapPost("/profile/name", async (NameBody body, HttpContext http, GameServices game, CancellationToken cancellationToken) =>
            await game.RenameAsync(RequireAccount(http), body.DisplayName, cancellationToken));
        api.MapPost("/profile/cosmetics", async (CosmeticBody body, HttpContext http, GameServices game, CancellationToken cancellationToken) =>
            await game.SetCosmeticsAsync(RequireAccount(http), body.CastleSkinId, body.LegionSkinId, cancellationToken));
        api.MapGet("/kingdom/war", (GameServices game) => game.War());
        api.MapGet("/city", async (HttpContext http, GameServices game, CancellationToken cancellationToken) =>
            await game.GetCityAsync(RequireAccount(http), cancellationToken));
        api.MapPost("/city/buildings", async (PlaceBody body, HttpContext http, GameServices game, CancellationToken cancellationToken) =>
        {
            var key = IdempotencyKey(http);
            if (key == null) return MissingKey();
            return await game.PlaceAsync(RequireAccount(http), key, body.BuildingId, body.X, body.Y, cancellationToken, body.Rotation);
        });
        api.MapPost("/city/buildings/{id:guid}/rotate", async (Guid id, RotateBody body, HttpContext http, GameServices game, CancellationToken cancellationToken) =>
        {
            var key = IdempotencyKey(http);
            if (key == null) return MissingKey();
            return await game.RotateAsync(RequireAccount(http), key, id, body.Rotation, cancellationToken);
        });
        // M15: cancel the work on a hall (half back), tear one down, move one to another plot
        api.MapPost("/city/buildings/{id:guid}/cancel", async (Guid id, HttpContext http, GameServices game, CancellationToken cancellationToken) =>
        {
            var key = IdempotencyKey(http);
            if (key == null) return MissingKey();
            return await game.CancelWorkAsync(RequireAccount(http), key, id, cancellationToken);
        });
        api.MapPost("/city/buildings/{id:guid}/demolish", async (Guid id, HttpContext http, GameServices game, CancellationToken cancellationToken) =>
        {
            var key = IdempotencyKey(http);
            if (key == null) return MissingKey();
            return await game.DemolishAsync(RequireAccount(http), key, id, cancellationToken);
        });
        api.MapPost("/city/buildings/{id:guid}/move", async (Guid id, MoveBody body, HttpContext http, GameServices game, CancellationToken cancellationToken) =>
        {
            var key = IdempotencyKey(http);
            if (key == null) return MissingKey();
            return await game.MoveAsync(RequireAccount(http), key, id, body.X, body.Y, body.Rotation, cancellationToken);
        });
        api.MapPost("/city/land/unlock", async (HttpContext http, GameServices game, CancellationToken cancellationToken) =>
        {
            var key = IdempotencyKey(http);
            if (key == null) return MissingKey();
            return await game.UnlockLandAsync(RequireAccount(http), key, cancellationToken);
        });
        api.MapPost("/city/buildings/{id:guid}/upgrade", async (Guid id, HttpContext http, GameServices game, CancellationToken cancellationToken) =>
        {
            var key = IdempotencyKey(http);
            if (key == null) return MissingKey();
            return await game.UpgradeAsync(RequireAccount(http), key, id, cancellationToken);
        });
        api.MapPost("/city/collect", async (HttpContext http, GameServices game, CancellationToken cancellationToken) =>
        {
            var key = IdempotencyKey(http);
            if (key == null) return MissingKey();
            return await game.CollectAsync(RequireAccount(http), key, cancellationToken);
        });
        api.MapGet("/field", async (HttpContext http, CastleWarsDb db, IClock clock, CancellationToken cancellationToken) =>
            await MilitaryService.FieldAsync(db, clock, RequireAccount(http), cancellationToken));
        api.MapPost("/field/train", async (TrainBody body, HttpContext http, CastleWarsDb db, IClock clock, CancellationToken cancellationToken) =>
        {
            var key = IdempotencyKey(http);
            if (key == null) return MissingKey();
            return await MilitaryService.TrainAsync(db, clock, RequireAccount(http), key, body.UnitId, body.Count, body.Tier, cancellationToken);
        });
        api.MapPost("/field/commander", async (AppointBody body, HttpContext http, CastleWarsDb db, IClock clock, CancellationToken cancellationToken) =>
        {
            var key = IdempotencyKey(http);
            if (key == null) return MissingKey();
            return await MilitaryService.AppointAsync(db, clock, RequireAccount(http), key, body.Description, cancellationToken);
        });
        api.MapPost("/field/march", async (MarchBody body, HttpContext http, CastleWarsDb db, IClock clock, CancellationToken cancellationToken) =>
        {
            var key = IdempotencyKey(http);
            if (key == null) return MissingKey();
            return await MilitaryService.MarchAsync(db, clock, RequireAccount(http), key, body.NpcId, body.Stacks, cancellationToken);
        });

        api.MapGet("/progress", async (HttpContext http, CastleWarsDb db, IClock clock, CancellationToken cancellationToken) =>
            await ProgressService.GetAsync(db, clock, RequireAccount(http), cancellationToken));
        api.MapGet("/world", async (HttpContext http, CastleWarsDb db, IClock clock, CancellationToken cancellationToken) =>
            await WorldService.GetAsync(db, clock, RequireAccount(http), cancellationToken,
                int.TryParse(http.Request.Query["x"], out var fx) ? fx : -1, int.TryParse(http.Request.Query["y"], out var fy) ? fy : -1));
        api.MapPost("/world", async (HttpContext http, CastleWarsDb db, IClock clock, CancellationToken cancellationToken) =>
        {
            var key = IdempotencyKey(http);
            if (key == null) return MissingKey();
            using var reader = new StreamReader(http.Request.Body);
            var raw = await reader.ReadToEndAsync(cancellationToken);
            CastleWars.Simulation.WorldRequest? request;
            try { request = System.Text.Json.JsonSerializer.Deserialize<CastleWars.Simulation.WorldRequest>(string.IsNullOrWhiteSpace(raw) ? "{}" : raw, ProgressService.Json); }
            catch (System.Text.Json.JsonException) { request = null; }
            if (request == null) return Results.Json(new { error = "bad_request", message = "Send a JSON body with an action." }, statusCode: StatusCodes.Status400BadRequest);
            return await WorldService.PostAsync(db, clock, RequireAccount(http), key, request, cancellationToken);
        });
        api.MapPost("/progress", async (HttpContext http, CastleWarsDb db, IClock clock, CancellationToken cancellationToken) =>
        {
            var key = IdempotencyKey(http);
            if (key == null) return MissingKey();
            using var reader = new StreamReader(http.Request.Body);
            var raw = await reader.ReadToEndAsync(cancellationToken);
            CastleWars.Simulation.DeskRequest? request;
            try { request = System.Text.Json.JsonSerializer.Deserialize<CastleWars.Simulation.DeskRequest>(string.IsNullOrWhiteSpace(raw) ? "{}" : raw, ProgressService.Json); }
            catch (System.Text.Json.JsonException) { request = null; }
            if (request == null) return Results.Json(new { error = "bad_request", message = "Send a JSON body with an action." }, statusCode: StatusCodes.Status400BadRequest);
            return await ProgressService.PostAsync(db, clock, RequireAccount(http), key, request, cancellationToken);
        });

        app.Map("/ws/city", HandleSocket);
    }

    private static async Task HandleSocket(HttpContext context, IServiceScopeFactory scopes, CityNotifier notifier)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        var accountId = RequireAccount(context);
        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        var reader = notifier.Subscribe(accountId);
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        try
        {
            await SendCity(scopes, socket, accountId, cancel.Token);
            var incoming = new byte[32];
            while (socket.State == WebSocketState.Open && !cancel.IsCancellationRequested)
            {
                var receive = socket.ReceiveAsync(incoming, cancel.Token);
                var wait = reader.WaitToReadAsync(cancel.Token).AsTask();
                var delay = Task.Delay(TimeSpan.FromSeconds(20), cancel.Token);
                var finished = await Task.WhenAny(receive, wait, delay);
                if (finished == receive)
                {
                    var packet = await receive;
                    if (packet.MessageType == WebSocketMessageType.Close || socket.State != WebSocketState.Open)
                    {
                        break;
                    }
                    continue;
                }
                if (finished == wait && wait.IsCompletedSuccessfully)
                {
                    while (reader.TryRead(out _)) { }
                }
                if (socket.State == WebSocketState.Open)
                {
                    await SendCity(scopes, socket, accountId, cancel.Token);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (WebSocketException)
        {
        }
        finally
        {
            notifier.Unsubscribe(accountId, reader);
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "closing", CancellationToken.None);
            }
        }
    }

    private static async Task SendCity(IServiceScopeFactory scopes, WebSocket socket, Guid accountId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var game = scope.ServiceProvider.GetRequiredService<GameServices>();
        var json = await game.ReadCityJsonAsync(accountId, cancellationToken);
        var bytes = Encoding.UTF8.GetBytes(json);
        await socket.SendAsync(bytes, WebSocketMessageType.Text, true, cancellationToken);
    }

    private static Guid RequireAccount(HttpContext http)
    {
        var sub = http.User.FindFirst("sub")?.Value;
        if (!Guid.TryParse(sub, out var id))
        {
            throw new BadHttpRequestException("Missing account.", StatusCodes.Status401Unauthorized);
        }
        return id;
    }

    private static string? IdempotencyKey(HttpContext http)
    {
        if (!http.Request.Headers.TryGetValue("Idempotency-Key", out var value)) return null;
        var key = value.ToString();
        return InputRules.IdempotencyKey(key) ? key : null;
    }

    private static IResult MissingKey() =>
        Results.Json(new { error = "bad_request", message = "Send an Idempotency-Key header of 8 to 80 letters, numbers, dashes or underscores." }, statusCode: StatusCodes.Status400BadRequest);

    public sealed class GuestBody
    {
        public string? DeviceId { get; set; }
        public string? DisplayName { get; set; }
    }

    public sealed class RegisterBody
    {
        public string? Email { get; set; }
        public string? Password { get; set; }
        public string? DisplayName { get; set; }
    }

    public sealed class LoginBody
    {
        public string? Email { get; set; }
        public string? Password { get; set; }
    }

    public sealed class RefreshBody
    {
        public string? RefreshToken { get; set; }
    }

    public sealed class NameBody
    {
        public string? DisplayName { get; set; }
    }

    public sealed class CosmeticBody
    {
        public string? CastleSkinId { get; set; }
        public string? LegionSkinId { get; set; }
    }

    public sealed class PlaceBody
    {
        public string? BuildingId { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        /// <summary>M10c: 0, 90, 180 or 270.</summary>
        public int Rotation { get; set; }
    }

    public sealed class RotateBody
    {
        public int Rotation { get; set; }
    }

    /// <summary>M15: the new anchor (min corner) and rotation of a moved hall.</summary>
    public sealed class MoveBody
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Rotation { get; set; }
    }
}

public static class ModuleList
{
    public static readonly object[] All =
    {
        Mod("Auth", "active", "Guest and email accounts. JWT access tokens and rotating refresh tokens."),
        Mod("Profiles", "active", "Display name and cosmetic skin ids. Skins do not change stats."),
        Mod("Kingdom", "active", "State assignment, 1,000-castle cap, and the Friday war-window clock."),
        Mod("City", "active", "One city per account. The client reads it; it does not invent it."),
        Mod("Economy", "active", "Timestamp accrual, storage caps, protected stock, collect, and the ledger."),
        Mod("Construction", "active", "Server-timestamp build and upgrade queues."),
        Mod("Research", "active", "Fifteen studies in three trees with real effects, on server timers (/api/progress)."),
        Mod("Military", "active", "Infantry and archers train on server timers. One commander can be appointed."),
        Mod("Combat", "active", "Battles against NPC camps are resolved on the server. The client only replays the report."),
        Mod("WorldMap", "active", "Three NPC camps are seeded per city. Player-versus-player marches are not built."),
        Mod("Alliance", "active", "Found, join, leave, help on timers, reinforcements and the weekly war (/api/world). No ranks yet."),
        Mod("Chat", "active", "Kingdom, Alliance and Private channels from keep 4; length limit, rate limit and a profanity filter; clients poll /api/world."),
        Mod("Events", "active", "Starter quest chain, daily/weekly quests, a daily login calendar and one daily event with gold tiers."),
        Mod("Notifications", "planned", "No push notifications."),
        Mod("Purchases", "planned", "Gold-coin shop is live (crates, speed-ups, tickets). Real-money gold packs are listed as coming soon; there is no payment path."),
        Mod("Admin", "planned", "No admin dashboard.")
    };

    private static object Mod(string name, string status, string note) => new { name, status, note };
}
