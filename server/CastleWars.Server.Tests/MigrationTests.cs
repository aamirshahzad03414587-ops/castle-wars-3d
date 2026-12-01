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

    [Fact]
    public async Task Interior_grid_migration_moves_old_cities_into_the_frame_and_rolls_back_exactly()
    {
        var client = _factory.CreateClient();
        var guest = await client.PostAsJsonAsync("/api/auth/guest", new { deviceId = "grid-" + Guid.NewGuid().ToString("N"), displayName = "Aamir" });
        guest.EnsureSuccessStatusCode();
        var token = (await guest.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CastleWarsDb>();
        var migrator = db.GetService<IMigrator>();
        var city = await db.Cities.AsNoTracking().OrderByDescending(c => c.CreatedAt).FirstAsync();
        Assert.Equal(2, city.GridVersion); // new cities start on the frame
        Assert.Equal(32, city.GridSize);
        // make it a v0.11 city: keep at 10,10 and a farm and a market on the 24 grid (no M11 damaged starters back then)
        await db.Database.ExecuteSqlRawAsync("DELETE FROM city_buildings WHERE city_id = {0} AND kind <> 'RoyalCastle'", city.Id);
        var farmId = Guid.NewGuid();
        var marketId = Guid.NewGuid();
        db.CityBuildings.Add(new CityBuilding { Id = farmId, CityId = city.Id, Kind = "Farm", Level = 4, X = 13, Y = 10 });
        db.CityBuildings.Add(new CityBuilding { Id = marketId, CityId = city.Id, Kind = "Marketplace", Level = 1, X = 0, Y = 0 });
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("UPDATE cities SET grid_version = 1, grid_size = 32 WHERE id = {0}", city.Id);
        await db.Database.ExecuteSqlRawAsync("UPDATE city_buildings SET x = 10, y = 10 WHERE city_id = {0} AND kind = 'RoyalCastle'", city.Id);

        // the next read moves it onto the frame and stores the move
        var read = await client.GetFromJsonAsync<JsonElement>("/api/city");
        Assert.Equal(32, read.GetProperty("grid").GetProperty("size").GetInt32());
        Assert.Equal(48, read.GetProperty("grid").GetProperty("offset").GetInt32());
        db.ChangeTracker.Clear();
        var rows = await db.CityBuildings.AsNoTracking().Where(b => b.CityId == city.Id).ToListAsync();
        var keep = rows.Single(b => b.Kind == "RoyalCastle");
        Assert.Equal((61, 61, 10, 10), (keep.X, keep.Y, keep.LegacyX, keep.LegacyY));
        var farm = rows.Single(b => b.Id == farmId);
        Assert.Equal((13, 10), (farm.LegacyX, farm.LegacyY));
        Assert.Equal(2, (await db.Cities.AsNoTracking().SingleAsync(c => c.Id == city.Id)).GridVersion);
        foreach (var a in rows)
            foreach (var b in rows)
            {
                if (a.Id == b.Id) continue;
                int aw = CastleWars.Simulation.BuildingCatalog.Get(Enum.Parse<CastleWars.Simulation.BuildingId>(a.Kind)).Width;
                int bw = CastleWars.Simulation.BuildingCatalog.Get(Enum.Parse<CastleWars.Simulation.BuildingId>(b.Kind)).Width;
                Assert.False(CastleWars.Simulation.CityEngine.FootprintsOverlap(a.X, a.Y, aw, aw, b.X, b.Y, bw, bw), a.Kind + " / " + b.Kind);
            }
        // a road tile laid after the migration
        db.CityBuildings.Add(new CityBuilding { Id = Guid.NewGuid(), CityId = city.Id, Kind = "Road", Level = 1, X = 60, Y = 58 });
        await db.SaveChangesAsync();

        var applied = db.Database.GetAppliedMigrations().ToList();
        var before = applied[applied.FindIndex(m => m.EndsWith("_InteriorGrid")) - 1];
        try
        {
            await migrator.MigrateAsync(before);
            db.ChangeTracker.Clear();
            var back = await db.Database.SqlQueryRaw<string>("SELECT kind || ':' || x || ',' || y AS \"Value\" FROM city_buildings WHERE city_id = {0} ORDER BY kind", city.Id).ToListAsync();
            Assert.Equal(new[] { "Farm:13,10", "Marketplace:0,0", "RoyalCastle:10,10" }, back);
            var parked = await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM m10c_tile_backup").SingleAsync();
            Assert.Equal(1, parked);
        }
        finally
        {
            await migrator.MigrateAsync();
        }
        db.ChangeTracker.Clear();
        Assert.True(await db.CityBuildings.AsNoTracking().AnyAsync(b => b.CityId == city.Id && b.Kind == "Road"));
        Assert.Equal(1, (await db.Cities.AsNoTracking().SingleAsync(c => c.Id == city.Id)).GridVersion);
        Assert.Equal(4, (await db.CityBuildings.AsNoTracking().SingleAsync(b => b.Id == farmId)).Level);
    }
}
