using System.Text.Json;

namespace CastleWars.Server.Contracts;

public static class ApiJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}

public sealed class ResourceRow
{
    public string Id { get; set; } = "";
    public float Amount { get; set; }
}

public sealed class StorageRow
{
    public string Id { get; set; } = "";
    public float Cap { get; set; }
    public float ProtectedAmount { get; set; }
    public float PerHour { get; set; }
}

public sealed class CostRow
{
    public string Id { get; set; } = "";
    public int Amount { get; set; }
}

public sealed class BuildingRow
{
    /// <summary>M10c: 0/90/180/270 and the spec footprint class (road, decoration, small, standard, large, main).</summary>
    public int Rotation { get; set; }
    public string Footprint { get; set; } = "";
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public int Level { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int Stage { get; set; }
    public bool Busy { get; set; }
    public string FinishesAt { get; set; } = "";
    public int NextLevel { get; set; }
    public int NextSeconds { get; set; }
    public bool CanUpgrade { get; set; }
    public string BlockCode { get; set; } = "";
    public string BlockMessage { get; set; } = "";
    public bool BespokeMesh { get; set; }
    public CostRow[] Costs { get; set; } = Array.Empty<CostRow>();
    /// <summary>Royal Castle only: halls still needed for the next level (id = building kind, amount = level).</summary>
    public CostRow[] Needs { get; set; } = Array.Empty<CostRow>();
    /// <summary>Per-hour output now and at the next level (resource buildings).</summary>
    public CostRow[] PerHour { get; set; } = Array.Empty<CostRow>();
    public CostRow[] NextPerHour { get; set; } = Array.Empty<CostRow>();
    /// <summary>M15: "" when the hall may be torn down, else why not (the keep, a hall the keep stands on, masons at work).</summary>
    public string DemolishBlock { get; set; } = "";
    /// <summary>M15: every hall but the keep can be moved.</summary>
    public bool CanMove { get; set; }
    /// <summary>M15: what CANCEL would return while masons are at work (half the level's cost).</summary>
    public CostRow[] CancelRefund { get; set; } = Array.Empty<CostRow>();
}

public sealed class BuildOptionRow
{
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public int Seconds { get; set; }
    public bool Available { get; set; }
    public string BlockCode { get; set; } = "";
    public string BlockMessage { get; set; } = "";
    public bool BespokeMesh { get; set; }
    public CostRow[] Costs { get; set; } = Array.Empty<CostRow>();
    /// <summary>M10c: footprint class, how many may stand, how many stand, laid at once (roads, planters).</summary>
    public string Footprint { get; set; } = "";
    public int MaxCount { get; set; } = 1;
    public int Count { get; set; }
    public bool Instant { get; set; }
}

/// <summary>M10c: the castle interior grid (spec CASTLE_INTERIOR).</summary>
public sealed class GridRow
{
    public int Frame { get; set; }
    public int TileMeters { get; set; }
    public int Size { get; set; }
    public int Offset { get; set; }
    public int MaxSize { get; set; }
    public int NextSize { get; set; }
    public int NextKeepLevel { get; set; }
    public CostRow[] NextCosts { get; set; } = Array.Empty<CostRow>();
}

public sealed class CityPayload
{
    public string ServerNow { get; set; } = "";
    public string AccountId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool IsGuest { get; set; }
    public string StateId { get; set; } = "";
    public string StateName { get; set; } = "";
    public int CastleLevel { get; set; }
    public int QueueSlots { get; set; }
    public int QueueUsed { get; set; }
    public int Power { get; set; }
    public string CastleSkinId { get; set; } = "";
    public string LegionSkinId { get; set; } = "";
    public bool CosmeticsAffectStats { get; set; }
    public ResourceRow[] Resources { get; set; } = Array.Empty<ResourceRow>();
    public StorageRow[] Storage { get; set; } = Array.Empty<StorageRow>();
    public BuildingRow[] Buildings { get; set; } = Array.Empty<BuildingRow>();
    public BuildOptionRow[] BuildOptions { get; set; } = Array.Empty<BuildOptionRow>();
    /// <summary>M10b: citizens housed, happiness 0-100 and a plain mood line for the HUD and keep card.</summary>
    public int Citizens { get; set; }
    public int Happiness { get; set; }
    public string Mood { get; set; } = "";
    public GridRow Grid { get; set; } = new();
}
