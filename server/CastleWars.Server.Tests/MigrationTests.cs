using System.Net.Http.Json;
using System.Text.Json;
using CastleWars.Server.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace CastleWars.Server.Tests;

/// <summary>E-01: the FourResources migration converts live rows both ways without losing an amount.</summary>
[Collection("api")]
public class MigrationTests : IAsyncLifetime
{
    private readonly ApiFactory _factory;
    public MigrationTests(ApiFactory factory) => _factory = factory;
    public Task InitializeAsync() => _factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Four_resources_migration_is_reversible_on_real_rows()
    {
        var client = _factory.CreateClient();
        var guest = await client.PostAsJsonAsync("/api/auth/guest", new { deviceId = "mig-" + Guid.NewGuid().ToString("N"), displayName = "Aamir" });
        guest.EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CastleWarsDb>();
        var migrator = db.GetService<IMigrator>();
        async Task<Dictionary<string, decimal>> Rows() =>
            await db.CityResources.AsNoTracking().ToDictionaryAsync(r => r.Resource, r => r.Amount);

        var now = await Rows();
        Assert.Equal(150m, now["lumber"]);
        Assert.Equal(60m, now["ore"]);
        Assert.False(now.ContainsKey("wood"));

        var before = db.Database.GetAppliedMigrations().Last(m => !m.EndsWith("_FourResources"));
        try
        {
            await migrator.MigrateAsync(before); // Down: back to the v0.5 keys
            var old = await Rows();
            Assert.Equal(150m, old["wood"]);
            Assert.Equal(60m, old["iron"]);
            Assert.False(old.ContainsKey("lumber"));
        }
        finally
        {
            await migrator.MigrateAsync(); // Up again
        }
        var again = await Rows();
        Assert.Equal(now, again);
    }
}
