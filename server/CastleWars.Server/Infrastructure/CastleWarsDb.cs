using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CastleWars.Server.Infrastructure;

public sealed class Account
{
    public Guid Id { get; set; }
    public string? Email { get; set; }
    public string? DeviceId { get; set; }
    public string? PasswordHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Profile? Profile { get; set; }
    public City? City { get; set; }
}

public sealed class Profile
{
    public Guid AccountId { get; set; }
    public string DisplayName { get; set; } = "";
    public bool IsGuest { get; set; }
    public string StateId { get; set; } = "";
    public string CastleSkinId { get; set; } = "";
    public string LegionSkinId { get; set; } = "";
    public int Pity { get; set; }
    public int Summons { get; set; }
    public Account? Account { get; set; }
    public KingdomState? State { get; set; }
}

public sealed class KingdomState
{
    public string Id { get; set; } = "";
    public int Sequence { get; set; }
    public string Name { get; set; } = "";
    public int CastleCount { get; set; }
    public int Cap { get; set; }
    public string Status { get; set; } = "open";
    public List<Profile> Profiles { get; set; } = new();
}

public sealed class City
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public DateTimeOffset LastResourceAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    /// <summary>M10b: when food and water both ran dry (null otherwise); troops desert past the grace period.</summary>
    public DateTimeOffset? StarvedSince { get; set; }
    /// <summary>M10c: side of the unlocked square of land in the 128-tile frame (32..128).</summary>
    public int GridSize { get; set; } = CastleWars.Simulation.CityGrid.StartSize;
    /// <summary>M10c: 1 = old 24-grid coordinates (rows from before the migration), 2 = frame tiles.</summary>
    public int GridVersion { get; set; } = CastleWars.Simulation.CityGrid.Version;
    public Account? Account { get; set; }
    public List<CityBuilding> Buildings { get; set; } = new();
    public List<CityResource> Resources { get; set; } = new();
}

public sealed class CityBuilding
{
    public Guid Id { get; set; }
    public Guid CityId { get; set; }
    public string Kind { get; set; } = "";
    public int Level { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public DateTimeOffset? FinishesAt { get; set; }
    /// <summary>M10c: 0, 90, 180 or 270.</summary>
    public int Rotation { get; set; }
    /// <summary>M10c: the old 24-grid tile, kept for the down migration.</summary>
    public int? LegacyX { get; set; }
    public int? LegacyY { get; set; }
    public City? City { get; set; }
}

public sealed class CityResource
{
    public Guid CityId { get; set; }
    public string Resource { get; set; } = "";
    public decimal Amount { get; set; }
    public City? City { get; set; }
}

public sealed class LedgerEntry
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public string Action { get; set; } = "";
    public string DeltasJson { get; set; } = "{}";
    public string BalancesJson { get; set; } = "{}";
    public string ResultJson { get; set; } = "{}";
    public DateTimeOffset CreatedAt { get; set; }
    public Account? Account { get; set; }
}

public sealed class TroopRow
{
    public Guid CityId { get; set; }
    public string UnitId { get; set; } = "";
    public int Tier { get; set; }
    public int Count { get; set; }
    public City? City { get; set; }
}

public sealed class TrainingOrderRow
{
    public Guid Id { get; set; }
    public Guid CityId { get; set; }
    public string UnitId { get; set; } = "";
    public int Tier { get; set; }
    public int Count { get; set; }
    public string Hall { get; set; } = "";
    public DateTimeOffset FinishesAt { get; set; }
    public City? City { get; set; }
}

public sealed class CommanderRow
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public string Role { get; set; } = "";
    public string Rarity { get; set; } = "";
    public int Attack { get; set; }
    public int Defense { get; set; }
    public int Health { get; set; }
    public int ArmyBoost { get; set; }
    public int Power { get; set; }
    public string AbilityName { get; set; } = "";
    public string AbilityType { get; set; } = "";
    public int AbilityDamage { get; set; }
    public int AbilityCooldown { get; set; }
    public int AbilityBonus { get; set; }
    public Account? Account { get; set; }
}

public sealed class NpcTargetRow
{
    public Guid Id { get; set; }
    public Guid CityId { get; set; }
    public string CampId { get; set; } = "";
    public string Name { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public string Terrain { get; set; } = "";
    public int Level { get; set; }
    public string TroopsJson { get; set; } = "[]";
    public bool Defeated { get; set; }
    public City? City { get; set; }
}

public sealed class MarchRow
{
    public Guid Id { get; set; }
    public Guid CityId { get; set; }
    public Guid NpcId { get; set; }
    public DateTimeOffset DepartsAt { get; set; }
    public DateTimeOffset ArrivesAt { get; set; }
    public string TroopsJson { get; set; } = "[]";
    public Guid? CommanderId { get; set; }
    public string Status { get; set; } = "marching";
    public City? City { get; set; }
}

public sealed class BattleReportRow
{
    public Guid Id { get; set; }
    public Guid MarchId { get; set; }
    public Guid CityId { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>One shared-rules Progress record per account (heroes, research, hospital, quests, campaign, reports, garrison).</summary>
public sealed class ProgressRow
{
    public Guid AccountId { get; set; }
    public string Json { get; set; } = "{}";
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>One shared-rules WorldData record per state (castles on the map, alliances, chat, help, reinforcements, war score).</summary>
public sealed class StateWorldRow
{
    public string StateId { get; set; } = "";
    public string Json { get; set; } = "{}";
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class RefreshToken
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Account? Account { get; set; }
}

public sealed class CastleWarsDb : DbContext
{
    public CastleWarsDb(DbContextOptions<CastleWarsDb> options) : base(options) { }

    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<KingdomState> KingdomStates => Set<KingdomState>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<CityBuilding> CityBuildings => Set<CityBuilding>();
    public DbSet<CityResource> CityResources => Set<CityResource>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<TroopRow> Troops => Set<TroopRow>();
    public DbSet<TrainingOrderRow> TrainingOrders => Set<TrainingOrderRow>();
    public DbSet<CommanderRow> Commanders => Set<CommanderRow>();
    public DbSet<NpcTargetRow> NpcTargets => Set<NpcTargetRow>();
    public DbSet<MarchRow> Marches => Set<MarchRow>();
    public DbSet<BattleReportRow> BattleReports => Set<BattleReportRow>();
    public DbSet<ProgressRow> Progress => Set<ProgressRow>();
    public DbSet<StateWorldRow> Worlds => Set<StateWorldRow>();
    public DbSet<IdempotencyRequest> IdempotencyRequests => Set<IdempotencyRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Account>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Id).ValueGeneratedNever();
            entity.Property(a => a.Email).HasMaxLength(120);
            entity.Property(a => a.DeviceId).HasMaxLength(80);
            entity.HasIndex(a => a.Email).IsUnique().HasFilter("email IS NOT NULL");
            entity.HasIndex(a => a.DeviceId).IsUnique().HasFilter("device_id IS NOT NULL");
            entity.HasOne(a => a.Profile).WithOne(p => p.Account).HasForeignKey<Profile>(p => p.AccountId);
            entity.HasOne(a => a.City).WithOne(c => c.Account).HasForeignKey<City>(c => c.AccountId);
        });

        modelBuilder.Entity<Profile>(entity =>
        {
            entity.HasKey(p => p.AccountId);
            entity.Property(p => p.DisplayName).HasMaxLength(24);
            entity.Property(p => p.StateId).HasMaxLength(32);
            entity.Property(p => p.CastleSkinId).HasMaxLength(40);
            entity.Property(p => p.LegionSkinId).HasMaxLength(40);
            entity.HasOne(p => p.State).WithMany(s => s.Profiles).HasForeignKey(p => p.StateId);
        });

        modelBuilder.Entity<KingdomState>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).HasMaxLength(32);
            entity.Property(s => s.Name).HasMaxLength(40);
            entity.Property(s => s.Status).HasMaxLength(16);
            entity.HasIndex(s => s.Sequence).IsUnique();
        });

        modelBuilder.Entity<City>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Id).ValueGeneratedNever();
            entity.HasIndex(c => c.AccountId).IsUnique();
        });

        modelBuilder.Entity<CityBuilding>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.Id).ValueGeneratedNever();
            entity.Property(b => b.Kind).HasMaxLength(40);
            // M10b: houses and wells may repeat, so (city, kind) is no longer unique; CityEngine enforces MaxCount
            entity.HasIndex(b => new { b.CityId, b.Kind });
            entity.HasOne(b => b.City).WithMany(c => c.Buildings).HasForeignKey(b => b.CityId);
        });

        modelBuilder.Entity<CityResource>(entity =>
        {
            entity.HasKey(r => new { r.CityId, r.Resource });
            entity.Property(r => r.Resource).HasMaxLength(32);
            entity.Property(r => r.Amount).HasPrecision(18, 2);
            entity.HasOne(r => r.City).WithMany(c => c.Resources).HasForeignKey(r => r.CityId);
        });

        modelBuilder.Entity<LedgerEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.IdempotencyKey).HasMaxLength(80);
            entity.Property(e => e.Action).HasMaxLength(32);
            entity.HasIndex(e => new { e.AccountId, e.IdempotencyKey }).IsUnique();
            entity.HasOne(e => e.Account).WithMany().HasForeignKey(e => e.AccountId);
        });

        modelBuilder.Entity<TroopRow>(entity =>
        {
            entity.HasKey(t => new { t.CityId, t.UnitId, t.Tier });
            entity.Property(t => t.UnitId).HasMaxLength(40);
            entity.HasOne(t => t.City).WithMany().HasForeignKey(t => t.CityId);
        });

        modelBuilder.Entity<TrainingOrderRow>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Id).ValueGeneratedNever();
            entity.Property(t => t.UnitId).HasMaxLength(40);
            entity.Property(t => t.Hall).HasMaxLength(40);
            entity.HasOne(t => t.City).WithMany().HasForeignKey(t => t.CityId);
        });

        modelBuilder.Entity<CommanderRow>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Id).ValueGeneratedNever();
            entity.Property(c => c.Name).HasMaxLength(40);
            entity.Property(c => c.Title).HasMaxLength(40);
            entity.Property(c => c.Role).HasMaxLength(24);
            entity.Property(c => c.Rarity).HasMaxLength(16);
            entity.Property(c => c.AbilityName).HasMaxLength(40);
            entity.Property(c => c.AbilityType).HasMaxLength(16);
            entity.HasIndex(c => c.AccountId).IsUnique();
            entity.HasOne(c => c.Account).WithMany().HasForeignKey(c => c.AccountId);
        });

        modelBuilder.Entity<NpcTargetRow>(entity =>
        {
            entity.HasKey(n => n.Id);
            entity.Property(n => n.Id).ValueGeneratedNever();
            entity.Property(n => n.CampId).HasMaxLength(40);
            entity.Property(n => n.Name).HasMaxLength(40);
            entity.Property(n => n.Terrain).HasMaxLength(16);
            entity.HasIndex(n => new { n.CityId, n.CampId }).IsUnique();
            entity.HasOne(n => n.City).WithMany().HasForeignKey(n => n.CityId);
        });

        modelBuilder.Entity<MarchRow>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Id).ValueGeneratedNever();
            entity.Property(m => m.Status).HasMaxLength(16);
            entity.HasIndex(m => m.CityId).IsUnique().HasFilter("status = 'marching'");
            entity.HasOne(m => m.City).WithMany().HasForeignKey(m => m.CityId);
        });

        modelBuilder.Entity<BattleReportRow>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.Id).ValueGeneratedNever();
            entity.HasIndex(b => b.MarchId).IsUnique();
        });

        modelBuilder.Entity<ProgressRow>(entity =>
        {
            entity.ToTable("account_progress");
            entity.HasKey(p => p.AccountId);
            entity.Property(p => p.AccountId).ValueGeneratedNever();
            entity.Property(p => p.Json).HasColumnType("jsonb");
        });

        modelBuilder.Entity<StateWorldRow>(entity =>
        {
            entity.ToTable("state_worlds");
            entity.HasKey(w => w.StateId);
            entity.Property(w => w.StateId).HasMaxLength(40);
            entity.Property(w => w.Json).HasColumnType("jsonb");
        });

        modelBuilder.Entity<IdempotencyRequest>(entity =>
        {
            entity.ToTable("idempotency_requests");
            entity.HasKey(r => new { r.AccountId, r.Key });
            entity.Property(r => r.Key).HasMaxLength(80);
            entity.Property(r => r.Fingerprint).HasMaxLength(64);
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Id).ValueGeneratedNever();
            entity.Property(t => t.TokenHash).HasMaxLength(64);
            entity.HasIndex(t => t.TokenHash).IsUnique();
            entity.HasOne(t => t.Account).WithMany().HasForeignKey(t => t.AccountId);
        });
    }
}

public sealed class DesignTimeDbFactory : IDesignTimeDbContextFactory<CastleWarsDb>
{
    public CastleWarsDb CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CastleWarsDb>()
            .UseNpgsql("Host=127.0.0.1;Port=5432;Database=castlewars;Username=castlewars;Password=castlewars")
            .UseSnakeCaseNamingConvention()
            .Options;
        return new CastleWarsDb(options);
    }
}
