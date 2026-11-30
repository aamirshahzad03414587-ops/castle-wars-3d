using CastleWars.Server.Infrastructure;
using CastleWars.Server.Modules;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CastleWars.Server.Tests;

public class ApiFactory : WebApplicationFactory<Program>
{
    public MutableClock Clock { get; } = new()
    {
        UtcNow = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
    };

    public string ConnectionString { get; set; } =
        "Host=127.0.0.1;Port=5432;Database=castlewars_test;Username=castlewars;Password=castlewars";

    public int CastleCap { get; set; } = 1000;
    public int ApiLimit { get; set; } = 100000;
    public int AuthLimit { get; set; } = 100000;
    public string Redis { get; set; } = "";
    public string RedisPrefix { get; set; } = "castlewars-test";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = ConnectionString,
                ["ConnectionStrings:Redis"] = Redis,
                ["Auth:SigningKey"] = new string('t', 48),
                ["Auth:Issuer"] = "castlewars",
                ["Auth:Audience"] = "castlewars",
                ["Auth:AccessTokenMinutes"] = "60",
                ["Auth:RefreshTokenDays"] = "14",
                ["Kingdom:CastleCap"] = CastleCap.ToString(),
                ["RateLimit:ApiPermitLimit"] = ApiLimit.ToString(),
                ["RateLimit:AuthPermitLimit"] = AuthLimit.ToString(),
                ["RateLimit:WindowSeconds"] = "60"
            });
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<CastleWarsDb>>();
            services.RemoveAll<CastleWarsDb>();
            var connectionString = ConnectionString;
            services.AddDbContext<CastleWarsDb>(options =>
                options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());

            services.RemoveAll<KingdomOptions>();
            services.AddSingleton(new KingdomOptions { CastleCap = CastleCap });
            services.RemoveAll<RateLimitOptions>();
            services.AddSingleton(new RateLimitOptions
            {
                ApiPermitLimit = ApiLimit,
                AuthPermitLimit = AuthLimit,
                WindowSeconds = 60
            });
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
            if (!string.IsNullOrEmpty(Redis))
            {
                services.RemoveAll<IWindowLimiter>();
                var connection = Redis;
                var prefix = RedisPrefix;
                services.AddSingleton<IWindowLimiter>(_ => new RedisWindowLimiter(connection, prefix));
            }
        });
    }

    public async Task ResetAsync()
    {
        Clock.UtcNow = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CastleWarsDb>();
        await db.Database.ExecuteSqlRawAsync(
            """
            TRUNCATE TABLE
              account_progress,
              state_worlds,
              idempotency_requests,
              battle_reports,
              marches,
              npc_targets,
              commanders,
              training_orders,
              troops,
              ledger_entries,
              refresh_tokens,
              city_resources,
              city_buildings,
              cities,
              profiles,
              kingdom_states,
              accounts
            RESTART IDENTITY CASCADE
            """);
    }
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>;

[CollectionDefinition("cap")]
public sealed class CapCollection : ICollectionFixture<CapFactory>;

[CollectionDefinition("limit")]
public sealed class LimitCollection : ICollectionFixture<LimitFactory>;

[CollectionDefinition("redis")]
public sealed class RedisCollection : ICollectionFixture<RedisFactory>;

public sealed class CapFactory : ApiFactory
{
    public CapFactory() => CastleCap = 1;
}

public sealed class LimitFactory : ApiFactory
{
    public LimitFactory() => ApiLimit = 3;
}

public sealed class RedisFactory : ApiFactory
{
    public RedisFactory()
    {
        ApiLimit = 2;
        Redis = "127.0.0.1:6379";
        RedisPrefix = "castlewars-test-" + Guid.NewGuid().ToString("N");
    }
}
