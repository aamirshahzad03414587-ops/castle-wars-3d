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

        var applied = db.Database.GetAppliedMigrations().ToList();
        var before = applied[applied.FindIndex(m => m.EndsWith("_FourResources")) - 1];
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
        // water left with the rollback and the M10b migration re-granted the starter 300 to every city on the way up
        Assert.Equal(300m, again["water"]);
        again.Remove("water"); now.Remove("water");
        Assert.Equal(now, again);
    }

    [Fact]
    public async Task Water_population_migration_grants_water_and_rolls_back_cleanly()
    {
        var client = _factory.CreateClient();
        var guest = await client.PostAsJsonAsync("/api/auth/guest", new { deviceId = "wat-" + Guid.NewGuid().ToString("N"), displayName = "Aamir" });
        guest.EnsureSuccessStatusCode();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CastleWarsDb>();
        var migrator = db.GetService<IMigrator>();
        var city = await db.Cities.AsNoTracking().OrderByDescending(c => c.CreatedAt).FirstAsync();
        // a second house is legal now (no unique city+kind index)
        db.CityBuildings.Add(new CityBuilding { Id = Guid.NewGuid(), CityId = city.Id, Kind = "House", Level = 1, X = 0, Y = 0 });
        db.CityBuildings.Add(new CityBuilding { Id = Guid.NewGuid(), CityId = city.Id, Kind = "House", Level = 2, X = 1, Y = 0 });
        await db.SaveChangesAsync();
        var lumber = (await db.CityResources.AsNoTracking().SingleAsync(r => r.CityId == city.Id && r.Resource == "lumber")).Amount;
        var applied = db.Database.GetAppliedMigrations().ToList();
        var before = applied[applied.FindIndex(m => m.EndsWith("_WaterPopulation")) - 1];
        try
        {
            await migrator.MigrateAsync(before);
            db.ChangeTracker.Clear();
            Assert.False(await db.CityResources.AnyAsync(r => r.Resource == "water"));
            var houses = await db.Database.SqlQueryRaw<int>("SELECT level AS \"Value\" FROM city_buildings WHERE city_id = {0} AND kind = 'House'", city.Id).ToListAsync();
            Assert.Equal(new[] { 2 }, houses);
        }
        finally
        {
            await migrator.MigrateAsync();
        }
        db.ChangeTracker.Clear();
        Assert.Equal(300m, (await db.CityResources.AsNoTracking().SingleAsync(r => r.CityId == city.Id && r.Resource == "water")).Amount);
        Assert.Equal(lumber, (await db.CityResources.AsNoTracking().SingleAsync(r => r.CityId == city.Id && r.Resource == "lumber")).Amount);
    }
}
