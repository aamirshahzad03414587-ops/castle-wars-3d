using CastleWars.Simulation;
using Xunit;

namespace CastleWars.Simulation.Tests;

public class ResourceMigrationTests
{
    [Fact]
    public void Five_materials_and_legacy_keys_still_load()
    {
        Assert.Equal(new[] { ResourceId.Food, ResourceId.Water, ResourceId.Lumber, ResourceId.Stone, ResourceId.Ore }, ResourceIds.Materials);
        Assert.True(ResourceIds.TryParse("water", out var w) && w == ResourceId.Water);
        Assert.False(ResourceIds.IsMaterial(ResourceId.Gold));
        Assert.True(ResourceIds.TryParse("wood", out var lumber));
        Assert.Equal(ResourceId.Lumber, lumber);
        Assert.True(ResourceIds.TryParse("iron", out var ore));
        Assert.Equal(ResourceId.Ore, ore);
        Assert.Equal("lumber", ResourceIds.Key(ResourceId.Lumber));
        Assert.Equal("ore", ResourceIds.Key(ResourceId.Ore));
        foreach (var def in BuildingCatalog.All)
            foreach (var lv in def.Levels) Assert.Equal(0m, lv.Cost[ResourceId.Gold]);
        foreach (var u in UnitCatalog.All) Assert.Equal(0m, u.Cost[ResourceId.Gold]);
    }
}
