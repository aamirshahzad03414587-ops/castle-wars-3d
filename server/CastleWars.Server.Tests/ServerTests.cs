using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using CastleWars.Simulation;
using CastleWars.Server.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace CastleWars.Server.Tests;

[Collection("api")]
public class ServerTests : IAsyncLifetime
{
    private readonly ApiFactory _factory;

    public ServerTests(ApiFactory factory) => _factory = factory;

    public Task InitializeAsync() => _factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Health_and_modules_describe_what_is_actually_built()
    {
        var client = _factory.CreateClient();
        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        var modules = await Json(await client.GetAsync("/api/modules"));
        var names = modules.RootElement.EnumerateArray().ToDictionary(
            item => item.GetProperty("name").GetString()!,
            item => item.GetProperty("status").GetString()!);
        Assert.Equal("active", names["Auth"]);
        Assert.Equal("active", names["Construction"]);
        Assert.Equal("active", names["Economy"]);
        Assert.Equal("active", names["Military"]);
        Assert.Equal("active", names["Combat"]);
        Assert.Equal("active", names["WorldMap"]);
        Assert.Equal("planned", names["Purchases"]);
        Assert.Equal("planned", names["Admin"]);

        var catalog = await Json(await client.GetAsync("/api/catalog"));
        Assert.Equal(30, catalog.RootElement.GetProperty("buildings").GetArrayLength()); // + house, well, water tower (M10b), road, planter (M10c)
        Assert.Equal("temporary", catalog.RootElement.GetProperty("balance").GetString());
    }

    [Fact]
    public async Task Guest_city_survives_restart_and_construction_is_server_timed()
    {
        var client = _factory.CreateClient();
        var device = "device-" + Guid.NewGuid().ToString("N");
        var first = await Guest(client, device, "Aamir");
        var accountId = first.GetProperty("accountId").GetGuid();
        var token = first.GetProperty("accessToken").GetString()!;
        Authed(client, token);

        var city = await Json(await client.GetAsync("/api/city"));
        Assert.Equal("Aamir", city.RootElement.GetProperty("displayName").GetString());
        Assert.Equal("state-001", city.RootElement.GetProperty("stateId").GetString());
        Assert.Equal("Ember March", city.RootElement.GetProperty("stateName").GetString());
        // a level-0 ruin with a starter-only purse: no gold, no troops, materials only
        Assert.Equal(0, Amount(city.RootElement, "gold"), 0);
        Assert.Equal(150, Amount(city.RootElement, "lumber"), 0);
        // M11: the ruin plus a burned farm and two roofless cottages, saved as real level-0 rows
        Assert.Equal(4, city.RootElement.GetProperty("buildings").GetArrayLength());
        Assert.Equal(0, Building(city.RootElement, "Farm").GetProperty("level").GetInt32());
        Assert.Equal(CityEngine.RepairSeconds, Building(city.RootElement, "Farm").GetProperty("nextSeconds").GetInt32());
        Assert.Equal(0, Building(city.RootElement, "RoyalCastle").GetProperty("level").GetInt32());
        Assert.False(city.RootElement.GetProperty("cosmeticsAffectStats").GetBoolean());

        var denied = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await denied.GetAsync("/api/city")).StatusCode);

        var missing = await client.PostAsJsonAsync("/api/city/buildings", new { buildingId = "LumberMill", x = 48, y = 48 });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        var onRuin = await Send(client, "/api/city/buildings", "mill-on-ruin", new { buildingId = "LumberMill", x = 48, y = 48 });
        Assert.Equal("prerequisites", (await Json(onRuin)).RootElement.GetProperty("error").GetString());
        await Repair(client, "t1");

        var placed = await Send(client, "/api/city/buildings", "place-mill-0", new { buildingId = "LumberMill", x = 48, y = 48 });
        Assert.Equal(HttpStatusCode.OK, placed.StatusCode);
        var placedBody = await Json(placed);
        // M11: 150 - 70 farm repair + 70 T01 - 110 keep repair + 200 oath - the mill
        Assert.Equal(240 - (double)BuildingCatalog.Level(BuildingId.LumberMill, 1).Cost[ResourceId.Lumber], Amount(placedBody.RootElement.GetProperty("city"), "lumber"), 0);
        var farm = Building(placedBody.RootElement.GetProperty("city"), "LumberMill");
        // the keep lists the mill it still waits for (the repaired farm already stands)
        Assert.Equal("LumberMill", Building(placedBody.RootElement.GetProperty("city"), "RoyalCastle").GetProperty("needs").EnumerateArray().Single().GetProperty("id").GetString());
        Assert.Equal(0, farm.GetProperty("level").GetInt32());
        Assert.True(farm.GetProperty("busy").GetBoolean());
        Assert.False(farm.GetProperty("bespokeMesh").GetBoolean() == false && farm.GetProperty("kind").GetString() == "LumberMill");
        Assert.True(farm.GetProperty("bespokeMesh").GetBoolean());

        var replay = await Send(client, "/api/city/buildings", "place-mill-0", new { buildingId = "LumberMill", x = 48, y = 48 });
        Assert.True(replay.Headers.Contains("X-Idempotent-Replay"));
        var replayBody = await Json(replay);
        Assert.Equal(Amount(placedBody.RootElement.GetProperty("city"), "lumber"), Amount(replayBody.RootElement.GetProperty("city"), "lumber"), 0);

        var queued = await Send(client, "/api/city/buildings", "place-quarry-1", new { buildingId = "StoneQuarry", x = 52, y = 48 });
        Assert.Equal(HttpStatusCode.BadRequest, queued.StatusCode);
        Assert.Equal("queue_full", (await Json(queued)).RootElement.GetProperty("error").GetString());

        var trade = await Send(client, "/api/city/buildings", "place-trade-1", new { buildingId = "TradeCenter", x = 48, y = 52 });
        Assert.Equal("prerequisites", (await Json(trade)).RootElement.GetProperty("error").GetString());

        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddMinutes(1);
        var done = await Json(await client.GetAsync("/api/city"));
        Assert.Equal(1, Building(done.RootElement, "LumberMill").GetProperty("level").GetInt32());
        Assert.False(Building(done.RootElement, "LumberMill").GetProperty("busy").GetBoolean());
        // t75u rank rules on the server: the mill may not pass the level-1 castle
        var farmRow = Building(done.RootElement, "LumberMill");
        Assert.Equal("above_castle", farmRow.GetProperty("blockCode").GetString());
        var aboveCastle = await Send(client, "/api/city/buildings/" + farmRow.GetProperty("id").GetString() + "/upgrade", "mill-above-keep", new { });
        Assert.Equal("above_castle", (await Json(aboveCastle)).RootElement.GetProperty("error").GetString());
        Assert.Empty(Building(done.RootElement, "RoyalCastle").GetProperty("needs").EnumerateArray());
        Assert.True(farmRow.GetProperty("perHour").EnumerateArray().Single().GetProperty("amount").GetInt32() > 0);

        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddHours(1);
        var later = await Json(await client.GetAsync("/api/city"));
        Assert.True(Amount(later.RootElement, "food") > 216);
        Assert.Equal(0, Amount(later.RootElement, "gold"), 0); // gold is premium (t74u): the keep no longer taxes coins

        var again = _factory.CreateClient();
        var returned = await Guest(again, device, "Someone Else");
        Assert.Equal(accountId, returned.GetProperty("accountId").GetGuid());
        Assert.Equal("Aamir", returned.GetProperty("displayName").GetString());
        Authed(again, returned.GetProperty("accessToken").GetString()!);
        var restored = await Json(await again.GetAsync("/api/city"));
        Assert.Equal(1, Building(restored.RootElement, "LumberMill").GetProperty("level").GetInt32());
        Assert.Equal(1, Building(restored.RootElement, "Farm").GetProperty("level").GetInt32());

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CastleWarsDb>();
        var entries = await db.LedgerEntries.Where(entry => entry.AccountId == accountId).ToListAsync();
        decimal gold = 0;
        foreach (var entry in entries)
        {
            using var deltas = JsonDocument.Parse(entry.DeltasJson);
            if (deltas.RootElement.TryGetProperty("lumber", out var value)) gold += value.GetDecimal();
        }
        var stored = await db.CityResources.SingleAsync(row => row.Resource == "lumber" && row.City!.AccountId == accountId);
        Assert.Equal(stored.Amount, gold);
        Assert.Contains(entries, entry => entry.Action == "grant");
        Assert.Contains(entries, entry => entry.Action == "place");

        var tamper = await Assert.ThrowsAnyAsync<Exception>(() =>
            db.Database.ExecuteSqlRawAsync("UPDATE ledger_entries SET action = 'tamper'"));
        Assert.Contains("append-only", tamper.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Email_account_refresh_and_cosmetics_do_not_mint_resources()
    {
        var client = _factory.CreateClient();
        var created = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email = "aamir@dailytrend.test",
            password = "castle-wars",
            displayName = "Aamir"
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var duplicate = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email = "aamir@dailytrend.test",
            password = "castle-wars",
            displayName = "Aamir"
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var bad = await client.PostAsJsonAsync("/api/auth/login", new { email = "aamir@dailytrend.test", password = "wrong-password" });
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        var login = (await Json(await client.PostAsJsonAsync("/api/auth/login", new { email = "aamir@dailytrend.test", password = "castle-wars" }))).RootElement;
        var refresh = login.GetProperty("refreshToken").GetString();
        Authed(client, login.GetProperty("accessToken").GetString()!);
        var before = await Json(await client.GetAsync("/api/city"));
        var goldBefore = Amount(before.RootElement, "gold");

        var renamed = await client.PostAsJsonAsync("/api/profile/name", new { displayName = "Lord Aamir" });
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        var skins = await client.PostAsJsonAsync("/api/profile/cosmetics", new { castleSkinId = "royal-gold", legionSkinId = "crimson-legion" });
        var skinBody = await Json(skins);
        Assert.False(skinBody.RootElement.GetProperty("affectsStats").GetBoolean());
        var after = await Json(await client.GetAsync("/api/city"));
        Assert.Equal("royal-gold", after.RootElement.GetProperty("castleSkinId").GetString());
        Assert.Equal(goldBefore, Amount(after.RootElement, "gold"), 0);

        var refreshed = (await Json(await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh }))).RootElement;
        Assert.False(string.IsNullOrWhiteSpace(refreshed.GetProperty("accessToken").GetString()));
        var reused = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh });
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);
    }

    [Fact]
    public async Task War_window_follows_the_server_clock()
    {
        var client = _factory.CreateClient();
        await Guest(client, "device-" + Guid.NewGuid().ToString("N"), "Aamir");
        _factory.Clock.UtcNow = new DateTimeOffset(2026, 11, 27, 18, 0, 0, TimeSpan.Zero);
        var open = await Json(await client.GetAsync("/api/kingdom/war"));
        Assert.True(open.RootElement.GetProperty("open").GetBoolean());
        _factory.Clock.UtcNow = new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
        var closed = await Json(await client.GetAsync("/api/kingdom/war"));
        Assert.False(closed.RootElement.GetProperty("open").GetBoolean());
    }

    [Fact]
    public async Task WebSocket_pushes_the_authoritative_city()
    {
        var client = _factory.CreateClient();
        var guest = await Guest(client, "device-" + Guid.NewGuid().ToString("N"), "Aamir");
        var token = guest.GetProperty("accessToken").GetString()!;
        var wsClient = _factory.Server.CreateWebSocketClient();
        var uri = new UriBuilder(_factory.Server.BaseAddress)
        {
            Scheme = "ws",
            Path = "/ws/city",
            Query = "access_token=" + Uri.EscapeDataString(token)
        }.Uri;
        using var socket = await wsClient.ConnectAsync(uri, CancellationToken.None);
        var buffer = new byte[256 * 1024];
        var message = await socket.ReceiveAsync(buffer, CancellationToken.None);
        var text = Encoding.UTF8.GetString(buffer, 0, message.Count);
        Assert.Contains("RoyalCastle", text, StringComparison.Ordinal);
        Assert.Contains("Aamir", text, StringComparison.Ordinal);
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
    }

    [Fact]
    public async Task Infantry_commander_march_and_battle_reward_are_server_side()
    {
        var client = _factory.CreateClient();
        var guest = await Guest(client, "device-" + Guid.NewGuid().ToString("N"), "Aamir");
        var accountId = guest.GetProperty("accountId").GetGuid();
        var field = await Json(await client.GetAsync("/api/field"));
        Assert.Equal(3, field.RootElement.GetProperty("npcs").GetArrayLength());
        var toll = field.RootElement.GetProperty("npcs").EnumerateArray().First(npc => npc.GetProperty("campId").GetString() == "broken-toll");
        var tollId = toll.GetProperty("id").GetString();

        await Repair(client, "inf");
        var placed = await Send(client, "/api/city/buildings", "place-barracks", new { buildingId = "Barracks", x = 48, y = 48 });
        Assert.Equal(HttpStatusCode.OK, placed.StatusCode);
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddMinutes(1);
        var city = await Json(await client.GetAsync("/api/city"));
        Assert.Equal(1, Building(city.RootElement, "Barracks").GetProperty("level").GetInt32());

        var trained = await Send(client, "/api/field/train", "train-swords", new { unitId = "swordsman", count = 3, tier = 1 });
        Assert.True(trained.IsSuccessStatusCode, await trained.Content.ReadAsStringAsync());
        var replay = await Send(client, "/api/field/train", "train-swords", new { unitId = "swordsman", count = 3, tier = 1 });
        Assert.True(replay.Headers.Contains("X-Idempotent-Replay"));
        var horse = await Send(client, "/api/field/train", "train-horse", new { unitId = "cavalry", count = 1, tier = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, horse.StatusCode);

        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddSeconds(59);
        var drilling = await Json(await client.GetAsync("/api/field"));
        Assert.Equal(0, drilling.RootElement.GetProperty("troops").EnumerateArray().Sum(t => t.GetProperty("count").GetInt32())); // 20 s a soldier
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddSeconds(2);
        var ready = await Json(await client.GetAsync("/api/field"));
        Assert.Equal(3, ready.RootElement.GetProperty("troops")[0].GetProperty("count").GetInt32());

        // a new lord has no spare warrant: the legacy appointment is refused, the one starter ticket summons the commander
        var appointed = await Send(client, "/api/field/commander", "appoint-mara", new { description = "Mara the shield of the gate" });
        Assert.Equal(HttpStatusCode.BadRequest, appointed.StatusCode);
        Assert.Equal("insufficient_resources", (await Json(appointed)).RootElement.GetProperty("error").GetString());
        var summoned = await Send(client, "/api/progress", "summon-first", new { action = "summon", pulls = 1 });
        Assert.Equal(HttpStatusCode.OK, summoned.StatusCode);

        var marched = await Send(client, "/api/field/march", "march-toll", new
        {
            npcId = tollId,
            stacks = new[] { new { unitId = "swordsman", tier = 1, count = 3 } }
        });
        Assert.Equal(HttpStatusCode.OK, marched.StatusCode);
        var marchBody = await Json(marched);
        Assert.True(marchBody.RootElement.GetProperty("hasMarch").GetBoolean());
        var arrives = DateTimeOffset.Parse(marchBody.RootElement.GetProperty("march").GetProperty("arrivesAt").GetString()!);
        _factory.Clock.UtcNow = arrives.AddSeconds(5);
        var after = await Json(await client.GetAsync("/api/field"));
        Assert.False(after.RootElement.GetProperty("hasMarch").GetBoolean());
        Assert.True(after.RootElement.GetProperty("hasReport").GetBoolean());
        var report = after.RootElement.GetProperty("reportJson").GetString();
        Assert.Contains("rounds", report, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("winner", report, StringComparison.OrdinalIgnoreCase);
        var tollAfter = after.RootElement.GetProperty("npcs").EnumerateArray().First(npc => npc.GetProperty("campId").GetString() == "broken-toll");
        Assert.True(tollAfter.GetProperty("defeated").GetBoolean());

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CastleWarsDb>();
        var reward = await db.LedgerEntries.SingleAsync(entry => entry.AccountId == accountId && entry.Action == "battle_reward");
        using var deltas = JsonDocument.Parse(reward.DeltasJson);
        Assert.Equal(10m, deltas.RootElement.GetProperty("gold").GetDecimal()); // gold is premium (t74u): camps pay a few coins
        Assert.Contains("rounds", reward.ResultJson, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Heroes_campaign_quests_and_reports_are_server_side()
    {
        var client = _factory.CreateClient();
        await Guest(client, "device-" + Guid.NewGuid().ToString("N"), "Aamir");
        var start = await Json(await client.GetAsync("/api/progress"));
        var progress = start.RootElement.GetProperty("progress");
        Assert.Equal(1, progress.GetProperty("tickets").GetInt32()); // the guaranteed first commander only
        Assert.Equal(15, progress.GetProperty("research").GetArrayLength());
        Assert.Equal("t01_farm", progress.GetProperty("campaign").GetProperty("stepId").GetString());
        Assert.Equal(1, progress.GetProperty("campaign").GetProperty("chapterNo").GetInt32());
        Assert.Equal("building:Farm", progress.GetProperty("campaign").GetProperty("selector").GetString());

        var summoned = await Send(client, "/api/progress", "summon-one", new { action = "summon", pulls = 1 });
        Assert.Equal(HttpStatusCode.OK, summoned.StatusCode);
        var summonBody = await Json(summoned);
        var hero = summonBody.RootElement.GetProperty("newHeroes")[0];
        var heroName = hero.GetProperty("name").GetString();
        Assert.Equal("Tareth Ruun", heroName); // M11 T10: the first summon is always the captain
        Assert.Contains(hero.GetProperty("rarity").GetString(), new[] { "Rare", "Epic", "Legendary" });
        Assert.Equal(0, summonBody.RootElement.GetProperty("progress").GetProperty("tickets").GetInt32());
        var replay = await Send(client, "/api/progress", "summon-one", new { action = "summon", pulls = 1 });
        Assert.True(replay.Headers.Contains("X-Idempotent-Replay"));
        var ten = await Send(client, "/api/progress", "summon-ten", new { action = "summon", pulls = 10 });
        Assert.Equal(HttpStatusCode.BadRequest, ten.StatusCode);
        Assert.Equal("no_tickets", (await Json(ten)).RootElement.GetProperty("error").GetString());

        var early = await Send(client, "/api/progress", "campaign-0", new { action = "claim_campaign" });
        Assert.Equal(HttpStatusCode.BadRequest, early.StatusCode); // T01: the farm is still burned
        // a look-here step cannot be marked before it is current
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(client, "/api/progress", "mark-early", new { action = "story_mark", stepId = "t12_map" })).StatusCode);
        await Repair(client, "hero");
        var oath = await Json(await client.GetAsync("/api/progress"));
        Assert.Equal(0, oath.RootElement.GetProperty("progress").GetProperty("tickets").GetInt32());
        Assert.Equal("t03_catalog", oath.RootElement.GetProperty("progress").GetProperty("campaign").GetProperty("stepId").GetString());
        var cheat = await Send(client, "/api/progress", "free-gold", new { action = "free_gold" });
        Assert.Equal(HttpStatusCode.BadRequest, cheat.StatusCode);

        var tollId = (await Json(await client.GetAsync("/api/field"))).RootElement.GetProperty("npcs").EnumerateArray()
            .First(npc => npc.GetProperty("campId").GetString() == "broken-toll").GetProperty("id").GetString();
        await Send(client, "/api/city/buildings", "place-barracks", new { buildingId = "Barracks", x = 48, y = 48 });
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddMinutes(1);
        await client.GetAsync("/api/city");
        Assert.Equal(HttpStatusCode.OK, (await Send(client, "/api/field/train", "train-swords", new { unitId = "swordsman", count = 3, tier = 1 })).StatusCode);
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddMinutes(1);
        var marched = await Json(await Send(client, "/api/field/march", "march-toll", new { npcId = tollId, stacks = new[] { new { unitId = "swordsman", tier = 1, count = 3 } } }));
        Assert.True(marched.RootElement.TryGetProperty("hasMarch", out var hm) && hm.GetBoolean(), marched.RootElement.ToString());
        Assert.True(marched.RootElement.GetProperty("hasCommander").GetBoolean());
        Assert.Equal(heroName, marched.RootElement.GetProperty("commander").GetProperty("name").GetString());
        _factory.Clock.UtcNow = DateTimeOffset.Parse(marched.RootElement.GetProperty("march").GetProperty("arrivesAt").GetString()!).AddSeconds(5);

        var after = (await Json(await client.GetAsync("/api/progress"))).RootElement.GetProperty("progress");
        Assert.Equal(1, after.GetProperty("unread").GetInt32());
        var report = after.GetProperty("reports")[0];
        Assert.Contains("Broken Toll", report.GetProperty("title").GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains(heroName!, report.GetProperty("payload").GetString(), StringComparison.Ordinal);
        Assert.Equal(3, after.GetProperty("daily").EnumerateArray().First(q => q.GetProperty("id").GetString() == "d_train").GetProperty("progress").GetInt32());
        Assert.Equal(2, after.GetProperty("daily").EnumerateArray().First(q => q.GetProperty("id").GetString() == "d_upgrade").GetProperty("progress").GetInt32()); // keep repair + barracks
        var read = await Json(await Send(client, "/api/progress", "read-report-1", new { action = "read_report", reportId = report.GetProperty("id").GetString() }));
        Assert.True(read.RootElement.TryGetProperty("progress", out var rp), read.RootElement.ToString());
        Assert.Equal(0, rp.GetProperty("unread").GetInt32());
    }

    [Fact]
    public async Task Alliances_help_reinforcements_and_the_weekend_war_are_server_side()
    {
        var alice = _factory.CreateClient();
        var bors = _factory.CreateClient();
        await Guest(alice, "device-" + Guid.NewGuid().ToString("N"), "Alice");
        await Guest(bors, "device-" + Guid.NewGuid().ToString("N"), "Bors");
        await Repair(alice, "alice");
        await Repair(bors, "bors");
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddHours(12);
        // gold is premium (t74u) and chat opens at keep 4: stand in for the quests that would get them there
        await Lift("Alice", 4, 400);
        await Lift("Bors", 4, 0);
        await alice.GetAsync("/api/city");
        await bors.GetAsync("/api/city");

        var map = (await Json(await alice.GetAsync("/api/world"))).RootElement.GetProperty("world");
        // the state map is full: both lords plus bot lords up to the cap less 40 newcomer slots (t68u)
        Assert.Equal(960, map.GetProperty("castleCount").GetInt32());
        // t75u: one state map with all four continents; Alice landed on one of them
        Assert.Equal(1200, map.GetProperty("mapSize").GetInt32()); // M10c: 1200 x 1200 tiles of 20 m
        Assert.Equal(4, map.GetProperty("continents").GetArrayLength());
        Assert.Single(map.GetProperty("continents").EnumerateArray(), c => c.GetProperty("yours").GetBoolean());
        Assert.Contains(map.GetProperty("you").GetProperty("continent").GetString(), new[] { "snow", "desert", "marsh", "jungle" });
        Assert.True(map.GetProperty("you").GetProperty("shielded").GetBoolean(), "a new keep starts under the beginner shield");
        Assert.True(map.GetProperty("nodes").GetArrayLength() > 20);
        Assert.Equal(1000, map.GetProperty("cap").GetInt32());
        Assert.Contains("(border)", map.GetProperty("war").GetProperty("enemyStateName").GetString());
        Assert.True(map.GetProperty("war").GetProperty("targets").GetArrayLength() > 0);

        var founded = await Send(alice, "/api/world", "found-iron", new { action = "create_alliance", name = "Iron Oath", tag = "IRN" });
        Assert.Equal(HttpStatusCode.OK, founded.StatusCode);
        var allianceId = (await Json(founded)).RootElement.GetProperty("world").GetProperty("alliance").GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.OK, (await Send(bors, "/api/world", "join-iron", new { action = "join_alliance", allianceId })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(bors, "/api/world", "chat-hello", new { action = "chat", text = "Hold the gate" })).StatusCode);
        var seen = (await Json(await alice.GetAsync("/api/world"))).RootElement.GetProperty("world");
        Assert.Contains(seen.GetProperty("chat").EnumerateArray(), c => c.GetProperty("text").GetString() == "Hold the gate" && c.GetProperty("fromName").GetString() == "Bors");
        Assert.Equal(2, seen.GetProperty("members").GetArrayLength());

        // help shortens a real build timer
        var placed = await Send(alice, "/api/city/buildings", "place-barracks-a", new { buildingId = "Barracks", x = 48, y = 48 });
        Assert.True(placed.IsSuccessStatusCode, await placed.Content.ReadAsStringAsync());
        var asked = await Send(alice, "/api/world", "ask-help", new { action = "request_help", kind = "build" });
        Assert.Equal(HttpStatusCode.OK, asked.StatusCode);
        int BarracksLevel(JsonElement city) => city.GetProperty("buildings").EnumerateArray().First(b => b.GetProperty("kind").GetString() == "Barracks").GetProperty("level").GetInt32();
        Assert.Equal(0, BarracksLevel((await Json(await alice.GetAsync("/api/city"))).RootElement));
        Assert.Equal(HttpStatusCode.OK, (await Send(bors, "/api/world", "help-all", new { action = "help_all" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(bors, "/api/world", "help-all-again", new { action = "help_all" })).StatusCode);
        await alice.GetAsync("/api/world");
        // one 2-minute help covers the whole 20-second build: one second later (well before the 20s) it is done
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddSeconds(1);
        Assert.Equal(1, BarracksLevel((await Json(await alice.GetAsync("/api/city"))).RootElement));

        // reinforcements leave Alice's barracks yard and stand in Bors's keep, then come home when he sends them back
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddHours(2);
        await alice.GetAsync("/api/city");
        var trained = await Send(alice, "/api/field/train", "train-a-key", new { unitId = "swordsman", count = 4, tier = 1 });
        Assert.True(trained.IsSuccessStatusCode, await trained.Content.ReadAsStringAsync());
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddHours(1);
        int Home(JsonElement field) => field.GetProperty("troops").EnumerateArray().Where(t => t.GetProperty("unitId").GetString() == "swordsman").Sum(t => t.GetProperty("count").GetInt32());
        Assert.Equal(4, Home((await Json(await alice.GetAsync("/api/field"))).RootElement));
        var borsId = seen.GetProperty("members").EnumerateArray().First(m => m.GetProperty("name").GetString() == "Bors").GetProperty("id").GetString();
        var sent = await Send(alice, "/api/world", "reinforce-b", new { action = "reinforce", targetId = borsId, troops = new[] { new { unitId = "swordsman", tier = 1, count = 3 } } });
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        Assert.Equal(1, Home((await Json(await alice.GetAsync("/api/field"))).RootElement));
        var garrison = (await Json(await bors.GetAsync("/api/progress"))).RootElement.GetProperty("progress").GetProperty("garrison");
        Assert.Equal(3, garrison.GetProperty("count").GetInt32());
        var aliceId = garrison.GetProperty("entries")[0].GetProperty("fromId").GetString();
        Assert.Equal(HttpStatusCode.OK, (await Send(bors, "/api/progress", "send-home-a", new { action = "recall_garrison", fromId = aliceId })).StatusCode);
        await bors.GetAsync("/api/world");
        await alice.GetAsync("/api/world");
        Assert.Equal(4, Home((await Json(await alice.GetAsync("/api/field"))).RootElement));

        // raids on the paired state wait for the weekend war
        var target = map.GetProperty("war").GetProperty("targets")[0].GetProperty("id").GetString();
        var raid = new { action = "attack", targetId = target, troops = new[] { new { unitId = "swordsman", tier = 1, count = 4 } } };
        var closed = await Send(alice, "/api/world", "raid-early", raid);
        if (!WarWindow.Evaluate(_factory.Clock.UtcNow).Open)
        {
            Assert.Equal(HttpStatusCode.BadRequest, closed.StatusCode);
            Assert.Equal("war_closed", (await Json(closed)).RootElement.GetProperty("error").GetString());
        }
        _factory.Clock.UtcNow = WarWindow.Evaluate(_factory.Clock.UtcNow).StartsAt.AddHours(1);
        var marched = await Json(await Send(alice, "/api/world", "raid-war", raid));
        Assert.Equal("", marched.RootElement.GetProperty("error").GetString());
        Assert.Equal("", marched.RootElement.GetProperty("battleTitle").GetString());     // the column is still on the road
        Assert.Equal(1, marched.RootElement.GetProperty("world").GetProperty("war").GetProperty("marching").GetArrayLength());
        Assert.Equal(0, marched.RootElement.GetProperty("world").GetProperty("home").EnumerateArray().Sum(t => t.GetProperty("count").GetInt32()));
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddSeconds(WorldDesk.RaidMarchSeconds);
        var fought = await Json(await alice.GetAsync("/api/world"));
        Assert.True(fought.RootElement.GetProperty("battleTitle").GetString()!.StartsWith("War "), fought.RootElement.ToString());
        Assert.Equal(0, fought.RootElement.GetProperty("world").GetProperty("war").GetProperty("marching").GetArrayLength());
        // 4 recruits usually lose to a border keep; the raid must still be fought, logged on the war board and reported
        Assert.Contains(fought.RootElement.GetProperty("world").GetProperty("war").GetProperty("log").EnumerateArray(), l => l.GetProperty("ours").GetBoolean() && l.GetProperty("text").GetString()!.StartsWith("Alice"));
        var reports = (await Json(await alice.GetAsync("/api/progress"))).RootElement.GetProperty("progress").GetProperty("reports");
        Assert.Contains(reports.EnumerateArray(), r => r.GetProperty("title").GetString()!.StartsWith("War "));
    }

    [Fact]
    public async Task A_second_lord_joins_the_open_state()
    {
        var client = _factory.CreateClient();
        var first = await Guest(client, "device-" + Guid.NewGuid().ToString("N"), "One");
        var second = await Guest(client, "device-" + Guid.NewGuid().ToString("N"), "Two");
        Assert.Equal("state-001", first.GetProperty("stateId").GetString());
        Assert.Equal(first.GetProperty("stateId").GetString(), second.GetProperty("stateId").GetString());
    }

    [Fact]
    public async Task Gather_march_carries_lumber_home_from_a_map_site_on_the_server_clock()
    {
        var client = _factory.CreateClient();
        await Guest(client, "device-" + Guid.NewGuid().ToString("N"), "Aamir");
        await Repair(client, "gather");
        Assert.Equal(HttpStatusCode.OK, (await Send(client, "/api/city/buildings", "g-barracks", new { buildingId = "Barracks", x = 48, y = 48 })).StatusCode);
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddMinutes(2);
        await client.GetAsync("/api/city");
        var trained = await Send(client, "/api/field/train", "gather-train", new { unitId = "swordsman", count = 3, tier = 1 });
        Assert.True(trained.IsSuccessStatusCode, await trained.Content.ReadAsStringAsync());
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddMinutes(2);
        await client.GetAsync("/api/field");

        var world = (await Json(await client.GetAsync("/api/world"))).RootElement.GetProperty("world");
        var site = world.GetProperty("nodes").EnumerateArray().First(n => n.GetProperty("kind").GetString() == "lumber");
        var lumberBefore = Amount((await Json(await client.GetAsync("/api/city"))).RootElement, "lumber");
        var sent = await Send(client, "/api/world", "gather-march", new { action = "gather", targetId = site.GetProperty("id").GetString(), troops = new[] { new { unitId = "swordsman", tier = 1, count = 3 } } });
        Assert.True(sent.IsSuccessStatusCode, await sent.Content.ReadAsStringAsync());
        var replay = await Send(client, "/api/world", "gather-march", new { action = "gather", targetId = site.GetProperty("id").GetString(), troops = new[] { new { unitId = "swordsman", tier = 1, count = 3 } } });
        Assert.True(replay.Headers.Contains("X-Idempotent-Replay"));
        var march = (await Json(sent)).RootElement.GetProperty("world").GetProperty("gathers")[0];
        Assert.Equal("outbound", march.GetProperty("phase").GetString());
        int capacity = march.GetProperty("capacity").GetInt32();
        Assert.True(capacity > 0);
        var field = (await Json(await client.GetAsync("/api/field"))).RootElement;
        Assert.Equal(0, field.GetProperty("troops").EnumerateArray().Sum(t => t.GetProperty("count").GetInt32())); // the column left the barracks

        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddHours(2);
        var home = (await Json(await client.GetAsync("/api/world"))).RootElement.GetProperty("world");
        Assert.Equal(0, home.GetProperty("gathers").GetArrayLength());
        Assert.Equal(3, home.GetProperty("home").EnumerateArray().Sum(t => t.GetProperty("count").GetInt32()));
        var lumberAfter = Amount((await Json(await client.GetAsync("/api/city"))).RootElement, "lumber");
        Assert.True(lumberAfter >= lumberBefore + capacity, lumberBefore + " -> " + lumberAfter + " (carry " + capacity + ")");
        var depleted = home.GetProperty("nodes").EnumerateArray().First(n => n.GetProperty("id").GetString() == site.GetProperty("id").GetString());
        Assert.Equal(site.GetProperty("amount").GetInt32() - capacity, depleted.GetProperty("amount").GetInt32());
        // the cargo is in the append-only ledger exactly once
        await client.GetAsync("/api/world");
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CastleWarsDb>();
        var returns = await db.LedgerEntries.Where(e => e.Action == "gather_return").ToListAsync();
        Assert.Single(returns);
        Assert.Contains("\"lumber\":" + capacity, returns[0].DeltasJson);
    }

    [Fact]
    public async Task Rallies_recall_return_marches_and_scouting_are_server_side()
    {
        var client = _factory.CreateClient();
        await Guest(client, "device-" + Guid.NewGuid().ToString("N"), "Aamir");
        await Repair(client, "rally");
        Assert.Equal(HttpStatusCode.OK, (await Send(client, "/api/city/buildings", "r-barracks", new { buildingId = "Barracks", x = 48, y = 48 })).StatusCode);
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddMinutes(2);
        await client.GetAsync("/api/city");
        var trained = await Send(client, "/api/field/train", "rally-train", new { unitId = "swordsman", count = 6, tier = 1 });
        Assert.True(trained.IsSuccessStatusCode, await trained.Content.ReadAsStringAsync());
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddMinutes(3);
        await client.GetAsync("/api/field");

        var world = (await Json(await client.GetAsync("/api/world"))).RootElement.GetProperty("world");
        var biggest = world.GetProperty("alliances").EnumerateArray().Where(a => a.GetProperty("bot").GetBoolean()).OrderByDescending(a => a.GetProperty("members").GetInt32()).First();
        Assert.Equal(HttpStatusCode.OK, (await Send(client, "/api/world", "rally-join-al", new { action = "join_alliance", allianceId = biggest.GetProperty("id").GetString() })).StatusCode);
        var jumped = (await Json(await client.GetAsync("/api/world"))).RootElement.GetProperty("world");
        string ours = jumped.GetProperty("alliance").GetProperty("id").GetString()!;
        // the rival structures nearest the keep are listed in every view
        string rival = jumped.GetProperty("structures").EnumerateArray().First(x => x.GetProperty("allianceId").GetString() != ours && x.GetProperty("kind").GetString() == "AllianceTower").GetProperty("id").GetString()!;
        Assert.False(string.IsNullOrEmpty(rival), "no rival tower listed");
        // no watchtower: no scouts
        var scout = await Send(client, "/api/world", "rally-scout", new { action = "scout", targetId = rival });
        Assert.Equal(HttpStatusCode.BadRequest, scout.StatusCode);
        Assert.Contains("no_watchtower", await scout.Content.ReadAsStringAsync());

        var opened = await Send(client, "/api/world", "rally-open", new { action = "start_rally", targetId = rival, seconds = 60, troops = new[] { new { unitId = "swordsman", tier = 1, count = 6 } } });
        Assert.True(opened.IsSuccessStatusCode, await opened.Content.ReadAsStringAsync());
        var rally = (await Json(opened)).RootElement.GetProperty("world").GetProperty("rallies")[0];
        Assert.Equal("mustering", rally.GetProperty("phase").GetString());
        var field = (await Json(await client.GetAsync("/api/field"))).RootElement;
        Assert.Equal(0, field.GetProperty("troops").EnumerateArray().Sum(t => t.GetProperty("count").GetInt32())); // the soldiers are in the rally
        // the leader calls it off while it musters: they are home at once, on the server's troop rows
        var recalled = await Send(client, "/api/world", "rally-recall", new { action = "recall_march", requestId = rally.GetProperty("id").GetString() });
        Assert.True(recalled.IsSuccessStatusCode, await recalled.Content.ReadAsStringAsync());
        field = (await Json(await client.GetAsync("/api/field"))).RootElement;
        Assert.Equal(6, field.GetProperty("troops").EnumerateArray().Sum(t => t.GetProperty("count").GetInt32()));

        // a second rally marches, fights with the allied bots that answered, and walks home
        opened = await Send(client, "/api/world", "rally-open-2", new { action = "start_rally", targetId = rival, seconds = 60, troops = new[] { new { unitId = "swordsman", tier = 1, count = 6 } } });
        Assert.True(opened.IsSuccessStatusCode, await opened.Content.ReadAsStringAsync());
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddSeconds(30);
        var mustered = (await Json(await client.GetAsync("/api/world"))).RootElement.GetProperty("world").GetProperty("rallies")[0];
        Assert.True(mustered.GetProperty("seats").GetArrayLength() > 1, "no allied bot joined");
        long arrives = mustered.GetProperty("arrivesAt").GetInt64();
        _factory.Clock.UtcNow = DateTimeOffset.FromUnixTimeSeconds(arrives + 1);
        var landed = (await Json(await client.GetAsync("/api/world"))).RootElement.GetProperty("world");
        Assert.Equal(0, landed.GetProperty("rallies").GetArrayLength());
        var reports = (await Json(await client.GetAsync("/api/progress"))).RootElement.GetProperty("progress").GetProperty("reports");
        Assert.Contains(reports.EnumerateArray(), r => r.GetProperty("title").GetString()!.StartsWith("Rally "));
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddHours(1);
        var home = (await Json(await client.GetAsync("/api/world"))).RootElement.GetProperty("world");
        Assert.Equal(0, home.GetProperty("columns").GetArrayLength());
        Assert.InRange(home.GetProperty("home").EnumerateArray().Sum(t => t.GetProperty("count").GetInt32()), 0, 6);
    }

    /// <summary>M13: the mailbox, rankings, the timed event and chat moderation come from the server's WorldDesk; the
    /// welcome letter's gold lands on the server's city purse once.</summary>
    [Fact]
    public async Task Mail_rankings_events_and_moderation_are_server_side()
    {
        var client = _factory.CreateClient();
        await Guest(client, "device-" + Guid.NewGuid().ToString("N"), "Aamir");
        static decimal Gold(JsonDocument city) => city.RootElement.GetProperty("resources").EnumerateArray().First(r => string.Equals(r.GetProperty("id").GetString(), "gold", StringComparison.OrdinalIgnoreCase)).GetProperty("amount").GetDecimal();
        var world = (await Json(await client.GetAsync("/api/world"))).RootElement.GetProperty("world");
        var welcome = world.GetProperty("mail").EnumerateArray().First(m => m.GetProperty("kind").GetString() == "system");
        Assert.Equal(100, welcome.GetProperty("gold").GetInt32());
        Assert.True(world.GetProperty("mailUnread").GetInt32() >= 1);
        decimal before = Gold(await Json(await client.GetAsync("/api/city")));
        var claimed = await Send(client, "/api/world", "m13-claim", new { action = "mail_claim", requestId = welcome.GetProperty("id").GetString() });
        Assert.True(claimed.IsSuccessStatusCode, await claimed.Content.ReadAsStringAsync());
        decimal after = Gold(await Json(await client.GetAsync("/api/city")));
        Assert.Equal(before + 100, after);
        var again = await Send(client, "/api/world", "m13-claim-2", new { action = "mail_claim", requestId = welcome.GetProperty("id").GetString() });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal(after, Gold(await Json(await client.GetAsync("/api/city"))));

        world = (await Json(await client.GetAsync("/api/world"))).RootElement.GetProperty("world");
        Assert.Equal(21, world.GetProperty("rankPower").GetArrayLength());
        Assert.True(world.GetProperty("rankKills")[0].GetProperty("value").GetInt64() > 0);
        Assert.True(world.GetProperty("rankAlliances").GetArrayLength() > 0);
        var ev = world.GetProperty("events");
        Assert.False(string.IsNullOrEmpty(ev.GetProperty("name").GetString()));
        Assert.Equal(3, ev.GetProperty("tiers").GetArrayLength());
        var tier = await Send(client, "/api/world", "m13-tier", new { action = "event_claim", x = 0 });
        Assert.Contains("not_yet", await tier.Content.ReadAsStringAsync());

        // chat is locked at keep 0, mute and report still work
        string bot = world.GetProperty("nearby").EnumerateArray().First(c => c.GetProperty("bot").GetBoolean()).GetProperty("id").GetString()!;
        var chat = await Send(client, "/api/world", "m13-chat", new { action = "chat", kind = "kingdom", text = "hello" });
        Assert.Contains("chat_locked", await chat.Content.ReadAsStringAsync());
        var muted = await Send(client, "/api/world", "m13-mute", new { action = "mute", targetId = bot });
        Assert.True(muted.IsSuccessStatusCode, await muted.Content.ReadAsStringAsync());
        var reported = await Send(client, "/api/world", "m13-report", new { action = "report_chat", targetId = bot, text = "rude", kind = "kingdom" });
        Assert.True(reported.IsSuccessStatusCode, await reported.Content.ReadAsStringAsync());
        world = (await Json(await client.GetAsync("/api/world"))).RootElement.GetProperty("world");
        Assert.Contains(world.GetProperty("mutes").EnumerateArray(), m => m.GetProperty("id").GetString() == bot);
        Assert.Contains(world.GetProperty("mail").EnumerateArray(), m => m.GetProperty("subject").GetString() == "Report received");
        Assert.DoesNotContain(world.GetProperty("kingdomChat").EnumerateArray(), l => l.GetProperty("fromId").GetString() == bot);
    }

    /// <summary>The real opening: repair the level-0 keep, wait for the masons, swear the oath (campaign step 1).</summary>
    [Fact]
    public async Task Starter_quests_shop_login_speed_ups_and_three_chats_are_server_side()
    {
        var client = _factory.CreateClient();
        var other = _factory.CreateClient();
        await Guest(client, "device-" + Guid.NewGuid().ToString("N"), "Quester");
        await Guest(other, "device-" + Guid.NewGuid().ToString("N"), "Pen Pal");
        await Repair(client, "quester");
        await Repair(other, "penpal");
        var view = (await Json(await client.GetAsync("/api/progress"))).RootElement.GetProperty("progress");
        Assert.Equal("t03_catalog", view.GetProperty("campaign").GetProperty("stepId").GetString());
        Assert.Equal(0, view.GetProperty("gold").GetInt32());
        Assert.Equal(1, view.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetString() == "speed_build_5m").GetProperty("count").GetInt32());
        Assert.Contains(view.GetProperty("shop").EnumerateArray(), o => o.GetProperty("kind").GetString() == "pack" && !o.GetProperty("enabled").GetBoolean());

        // a real build timer, shortened by a speed-up the server applies
        // (M11: the farm is the repaired starter, already level 1)
        await Lift("Quester", 2, 0, 2000); // farm level 2 needs a level-2 castle (t75u)
        var farmId = Building((await Json(await client.GetAsync("/api/city"))).RootElement, "Farm").GetProperty("id").GetString();
        var up = await Send(client, "/api/city/buildings/" + farmId + "/upgrade", "q-farm-02", new { });
        Assert.Equal(HttpStatusCode.OK, up.StatusCode); // 88 s
        var used = await Send(client, "/api/progress", "q-use-01", new { action = "use_item", itemId = "speed_build_5m", target = "build", count = 1 });
        var usedBody = await Json(used);
        Assert.Equal(HttpStatusCode.OK, used.StatusCode);
        Assert.Equal(88, usedBody.RootElement.GetProperty("secondsSaved").GetInt32());
        var cityJson = (await Json(await client.GetAsync("/api/city"))).RootElement;
        var farm = Building(cityJson, "Farm");
        Assert.Equal(2, farm.GetProperty("level").GetInt32()); // finished at once, on the server clock
        var wrong = await Send(client, "/api/progress", "q-use-02", new { action = "use_item", itemId = "speed_build_5m", target = "build" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);

        // daily login pays gold, once
        var login = await Json(await Send(client, "/api/progress", "q-login-1", new { action = "claim_login" }));
        Assert.Equal(20, login.RootElement.GetProperty("progress").GetProperty("gold").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(client, "/api/progress", "q-login-02", new { action = "claim_login" })).StatusCode);
        // the shop spends it
        var bought = await Json(await Send(client, "/api/progress", "q-buy-01", new { action = "buy", offerId = "buy_speed_any_5m" }));
        Assert.Equal(10, bought.RootElement.GetProperty("progress").GetProperty("gold").GetInt32());
        var pack = await Send(client, "/api/progress", "q-pack-01", new { action = "buy", offerId = "pack_gold_100" });
        Assert.Equal("coming_soon", (await Json(pack)).RootElement.GetProperty("error").GetString());

        // chat: locked below keep 4, then kingdom and private lines with limits
        var locked = await Send(client, "/api/world", "q-chat-00", new { action = "chat", kind = "kingdom", text = "hello" });
        Assert.Equal("chat_locked", (await Json(locked)).RootElement.GetProperty("error").GetString());
        await Lift("Quester", 4, 10);
        await Lift("Pen Pal", 4, 0);
        Assert.Equal(HttpStatusCode.OK, (await Send(client, "/api/world", "q-chat-01", new { action = "chat", kind = "kingdom", text = "Hello, damn Ember March" })).StatusCode);
        var fast = await Send(client, "/api/world", "q-chat-02", new { action = "chat", kind = "kingdom", text = "again" });
        Assert.Equal("rate_limited", (await Json(fast)).RootElement.GetProperty("error").GetString());
        var penId = (await Json(await other.GetAsync("/api/world"))).RootElement.GetProperty("world").GetProperty("you").GetProperty("id").GetString();
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddSeconds(5);
        Assert.Equal(HttpStatusCode.OK, (await Send(client, "/api/world", "q-dm-001", new { action = "chat", kind = "private", targetId = penId, text = "Psst, Pen Pal" })).StatusCode);
        var theirs = (await Json(await other.GetAsync("/api/world"))).RootElement.GetProperty("world");
        Assert.Contains(theirs.GetProperty("kingdomChat").EnumerateArray(), c => c.GetProperty("text").GetString() == "Hello, d*** Ember March");
        Assert.Contains(theirs.GetProperty("privateChat").EnumerateArray(), c => c.GetProperty("text").GetString() == "Psst, Pen Pal" && c.GetProperty("fromName").GetString() == "Quester");
        var after = (await Json(await client.GetAsync("/api/progress"))).RootElement.GetProperty("progress");
        Assert.Equal("t03_catalog", after.GetProperty("campaign").GetProperty("stepId").GetString());
    }

    /// <summary>Test shortcut for progress a lord would earn through quests: a keep level and gold coins.</summary>
    private async Task Lift(string displayName, int keepLevel, decimal gold, decimal materials = -1)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CastleWarsDb>();
        var accountId = await db.Profiles.Where(p => p.DisplayName == displayName).Select(p => p.AccountId).SingleAsync();
        var city = await db.Cities.Include(c => c.Buildings).Include(c => c.Resources).SingleAsync(c => c.AccountId == accountId);
        city.Buildings.Single(b => b.Kind == "RoyalCastle").Level = keepLevel;
        var row = city.Resources.FirstOrDefault(r => r.Resource == "gold");
        if (row == null) city.Resources.Add(new CityResource { CityId = city.Id, Resource = "gold", Amount = gold });
        else row.Amount = gold;
        if (materials >= 0)
            foreach (var key in new[] { "food", "lumber", "stone", "ore" })
            {
                var m = city.Resources.FirstOrDefault(r => r.Resource == key);
                if (m == null) city.Resources.Add(new CityResource { CityId = city.Id, Resource = key, Amount = materials });
                else m.Amount = materials;
            }
        await db.SaveChangesAsync();
    }

    private async Task Repair(HttpClient client, string tag)
    {
        // M11 opening: repair the burned farm (T01, 5 s), bring the harvest in (T02), repair the keep, swear the oath
        var city = await Json(await client.GetAsync("/api/city"));
        var farm = Building(city.RootElement, "Farm");
        Assert.Equal(0, farm.GetProperty("level").GetInt32());
        Assert.Equal(HttpStatusCode.OK, (await Send(client, "/api/city/buildings/" + farm.GetProperty("id").GetString() + "/upgrade", "repair-farm-" + tag, new { })).StatusCode);
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddSeconds(6);
        await client.GetAsync("/api/city");
        Assert.Equal(HttpStatusCode.OK, (await Send(client, "/api/progress", "t01-claim-" + tag, new { action = "claim_campaign" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(client, "/api/progress", "t02-mark-" + tag, new { action = "story_mark", stepId = "t02_harvest" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(client, "/api/progress", "t02-claim-" + tag, new { action = "claim_campaign" })).StatusCode);
        var keep = Building(city.RootElement, "RoyalCastle");
        Assert.Equal(0, keep.GetProperty("level").GetInt32());
        var repaired = await Send(client, "/api/city/buildings/" + keep.GetProperty("id").GetString() + "/upgrade", "repair-keep-" + tag, new { });
        Assert.Equal(HttpStatusCode.OK, repaired.StatusCode);
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddMinutes(1);
        var standing = await Json(await client.GetAsync("/api/city"));
        Assert.Equal(1, Building(standing.RootElement, "RoyalCastle").GetProperty("level").GetInt32());
        var oath = await Send(client, "/api/progress", "oath-claim-" + tag, new { action = "claim_campaign" });
        Assert.Equal(HttpStatusCode.OK, oath.StatusCode);
    }

    [Fact]
    public async Task Cancel_demolish_and_move_are_decided_by_the_server()
    {
        var client = _factory.CreateClient();
        await Guest(client, "device-" + Guid.NewGuid().ToString("N"), "Aamir");
        await Repair(client, "works");
        var start = (await Json(await client.GetAsync("/api/city"))).RootElement;
        float lumber0 = Amount(start, "lumber");
        var placed = (await Json(await Send(client, "/api/city/buildings", "works-place-01", new { buildingId = "LumberMill", x = 50, y = 50 }))).RootElement.GetProperty("city");
        var mill = Building(placed, "LumberMill");
        string millId = mill.GetProperty("id").GetString()!;
        var cost = BuildingCatalog.Level(BuildingId.LumberMill, 1).Cost[ResourceId.Lumber];
        Assert.Equal(lumber0 - (float)cost, Amount(placed, "lumber"), 0);

        // CANCEL: the unfinished hall goes, half its lumber comes back, the row is gone from the database
        var cancelled = await Send(client, "/api/city/buildings/" + millId + "/cancel", "works-cancel-01", new { });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var afterCancel = (await Json(await client.GetAsync("/api/city"))).RootElement;
        Assert.DoesNotContain(afterCancel.GetProperty("buildings").EnumerateArray(), b => b.GetProperty("id").GetString() == millId);
        Assert.Equal(lumber0 - (float)cost + (float)decimal.Floor(cost / 2m), Amount(afterCancel, "lumber"), 0);
        // the same key again replays, it does not refund twice
        Assert.Equal(HttpStatusCode.OK, (await Send(client, "/api/city/buildings/" + millId + "/cancel", "works-cancel-01", new { })).StatusCode);
        Assert.Equal(Amount(afterCancel, "lumber"), Amount((await Json(await client.GetAsync("/api/city"))).RootElement, "lumber"), 0);
        var notBusy = await Send(client, "/api/city/buildings/" + Building(afterCancel, "Farm").GetProperty("id").GetString() + "/cancel", "works-cancel-02", new { });
        Assert.Equal("not_busy", (await Json(notBusy)).RootElement.GetProperty("error").GetString());

        // MOVE: build it again, let it finish, then move and turn it; the keep and taken ground are refused
        var again = (await Json(await Send(client, "/api/city/buildings", "works-place-02", new { buildingId = "LumberMill", x = 50, y = 50 }))).RootElement.GetProperty("city");
        millId = Building(again, "LumberMill").GetProperty("id").GetString()!;
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddHours(3);
        await client.GetAsync("/api/city");
        var moved = await Send(client, "/api/city/buildings/" + millId + "/move", "works-move-01", new { x = 50, y = 54, rotation = 90 });
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        var movedMill = Building((await Json(await client.GetAsync("/api/city"))).RootElement, "LumberMill");
        Assert.Equal((50, 54, 90, 1), (movedMill.GetProperty("x").GetInt32(), movedMill.GetProperty("y").GetInt32(), movedMill.GetProperty("rotation").GetInt32(), movedMill.GetProperty("level").GetInt32()));
        var onKeep = await Send(client, "/api/city/buildings/" + millId + "/move", "works-move-02", new { x = 62, y = 62, rotation = 0 });
        Assert.Equal("overlap", (await Json(onKeep)).RootElement.GetProperty("error").GetString());
        string keepId = Building(afterCancel, "RoyalCastle").GetProperty("id").GetString()!;
        // the payload tells the client what the card may offer
        Assert.False(Building(afterCancel, "RoyalCastle").GetProperty("canMove").GetBoolean());
        Assert.Contains("Royal Castle", Building(afterCancel, "RoyalCastle").GetProperty("demolishBlock").GetString());
        Assert.True(movedMill.GetProperty("canMove").GetBoolean());
        Assert.Equal("", movedMill.GetProperty("demolishBlock").GetString());
        var moveKeep = await Send(client, "/api/city/buildings/" + keepId + "/move", "works-move-03", new { x = 40, y = 40, rotation = 0 });
        Assert.Equal("protected", (await Json(moveKeep)).RootElement.GetProperty("error").GetString());

        // DEMOLISH: never the keep; the mill goes and its row with it
        var keepDown = await Send(client, "/api/city/buildings/" + keepId + "/demolish", "works-demo-01", new { });
        Assert.Equal("protected", (await Json(keepDown)).RootElement.GetProperty("error").GetString());
        var down = await Send(client, "/api/city/buildings/" + millId + "/demolish", "works-demo-02", new { });
        Assert.Equal(HttpStatusCode.OK, down.StatusCode);
        var end = (await Json(await client.GetAsync("/api/city"))).RootElement;
        Assert.DoesNotContain(end.GetProperty("buildings").EnumerateArray(), b => b.GetProperty("kind").GetString() == "LumberMill");
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CastleWarsDb>();
        Assert.False(await db.Set<CityBuilding>().AnyAsync(b => b.Id == Guid.Parse(millId)));
    }

    [Fact]
    public async Task Two_lords_racing_for_the_same_tiles_one_wins_the_other_is_refused()
    {
        var alice = _factory.CreateClient();
        var bors = _factory.CreateClient();
        await Guest(alice, "device-" + Guid.NewGuid().ToString("N"), "Alice");
        await Guest(bors, "device-" + Guid.NewGuid().ToString("N"), "Bors");
        await alice.GetAsync("/api/city");
        await bors.GetAsync("/api/city");
        // a coordinate jump streams the chunks round the tile with every object's logical footprint
        var near = (await Json(await alice.GetAsync("/api/world?x=300&y=300"))).RootElement.GetProperty("world");
        Assert.Equal(300, near.GetProperty("focusX").GetInt32());
        Assert.Equal(9, near.GetProperty("chunks").GetArrayLength());
        var taken = new List<TileRect>();
        foreach (var o in near.GetProperty("objects").EnumerateArray())
            taken.Add(new TileRect(o.GetProperty("x").GetInt32(), o.GetProperty("y").GetInt32(), o.GetProperty("w").GetInt32(), o.GetProperty("h").GetInt32()));
        int tx = -1, ty = -1;
        for (int y = 290; y < 330 && tx < 0; y++)
            for (int x = 290; x < 330 && tx < 0; x++)
            {
                var r = WorldGrid.Rect(WorldObjectKind.PlayerCastle, x, y);
                if (!WorldGrid.Buildable(r) || taken.Exists(t => t.Overlaps(r))) continue;
                tx = x; ty = y;
            }
        Assert.True(tx >= 0, "a free 2x2 near 300,300");
        var a = Send(alice, "/api/world", "teleport-alice", new { action = "teleport", x = tx, y = ty });
        var b = Send(bors, "/api/world", "teleport-bors", new { action = "teleport", x = tx + 1, y = ty });
        var replies = await Task.WhenAll(a, b);
        var errors = new List<string>();
        foreach (var r in replies) errors.Add((await Json(r)).RootElement.GetProperty("error").GetString() ?? "");
        Assert.True(errors.Count(e => e == "") == 1, string.Join("/", errors));
        Assert.True(errors.Count(e => e == "occupied") == 1, string.Join("/", errors));
        var after = (await Json(await alice.GetAsync("/api/world?x=" + tx + "&y=" + ty))).RootElement.GetProperty("world");
        var keeps = after.GetProperty("objects").EnumerateArray().Where(o => o.GetProperty("kind").GetString() == "PlayerCastle").Select(o => WorldGrid.Rect(WorldObjectKind.PlayerCastle, o.GetProperty("x").GetInt32(), o.GetProperty("y").GetInt32())).ToList();
        for (int i = 0; i < keeps.Count; i++) for (int j = i + 1; j < keeps.Count; j++) Assert.False(keeps[i].Overlaps(keeps[j]));
    }

    [Fact]
    public async Task Placement_is_server_side_on_the_interior_grid()
    {
        var client = _factory.CreateClient();
        await Guest(client, "device-" + Guid.NewGuid().ToString("N"), "Aamir");
        await Repair(client, "grid");
        var city = (await Json(await client.GetAsync("/api/city"))).RootElement;
        var grid = city.GetProperty("grid");
        Assert.Equal(128, grid.GetProperty("frame").GetInt32());
        Assert.Equal(4, grid.GetProperty("tileMeters").GetInt32());
        Assert.Equal(32, grid.GetProperty("size").GetInt32());
        Assert.Equal(48, grid.GetProperty("nextSize").GetInt32());
        var keep = city.GetProperty("buildings").EnumerateArray().Single(b => b.GetProperty("kind").GetString() == "RoyalCastle");
        Assert.Equal((61, 6, "main"), (keep.GetProperty("x").GetInt32(), keep.GetProperty("width").GetInt32(), keep.GetProperty("footprint").GetString()));
        Assert.Contains(city.GetProperty("buildOptions").EnumerateArray(), o => o.GetProperty("kind").GetString() == "Road" && o.GetProperty("instant").GetBoolean());

        // off the land, on the keep, a bad angle: all refused by the server
        var outside = await Send(client, "/api/city/buildings", "grid-out-0001", new { buildingId = "LumberMill", x = 10, y = 10 });
        Assert.Equal("out_of_bounds", (await Json(outside)).RootElement.GetProperty("error").GetString());
        var onKeep = await Send(client, "/api/city/buildings", "grid-keep-0001", new { buildingId = "LumberMill", x = 65, y = 65 });
        Assert.Equal("overlap", (await Json(onKeep)).RootElement.GetProperty("error").GetString());
        var angle = await Send(client, "/api/city/buildings", "grid-angle-001", new { buildingId = "LumberMill", x = 50, y = 50, rotation = 45 });
        Assert.Equal("bad_rotation", (await Json(angle)).RootElement.GetProperty("error").GetString());
        var ok = await Send(client, "/api/city/buildings", "grid-farm-0001", new { buildingId = "LumberMill", x = 50, y = 50, rotation = 90 });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var farm = (await Json(ok)).RootElement.GetProperty("city").GetProperty("buildings").EnumerateArray().Single(b => b.GetProperty("kind").GetString() == "LumberMill");
        Assert.Equal(90, farm.GetProperty("rotation").GetInt32());
        var turned = await Send(client, "/api/city/buildings/" + farm.GetProperty("id").GetString() + "/rotate", "grid-turn-0001", new { rotation = 180 });
        Assert.Equal(HttpStatusCode.OK, turned.StatusCode);
        var land = await Send(client, "/api/city/land/unlock", "grid-land-0001", new { });
        Assert.Equal("land_locked", (await Json(land)).RootElement.GetProperty("error").GetString());

        // two placements racing for the same tiles: the city row lock lets one in
        var road1 = Send(client, "/api/city/buildings", "grid-road-0001", new { buildingId = "Road", x = 55, y = 55 });
        var road2 = Send(client, "/api/city/buildings", "grid-road-0002", new { buildingId = "Decoration", x = 55, y = 55 });
        var both = await Task.WhenAll(road1, road2);
        Assert.Single(both, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(both, r => r.StatusCode == HttpStatusCode.BadRequest);
        var after = (await Json(await client.GetAsync("/api/city"))).RootElement.GetProperty("buildings").EnumerateArray()
            .Count(b => b.GetProperty("x").GetInt32() == 55 && b.GetProperty("y").GetInt32() == 55);
        Assert.Equal(1, after);
    }

    private async Task<JsonElement> Guest(HttpClient client, string deviceId, string name)
    {
        var response = await client.PostAsJsonAsync("/api/auth/guest", new { deviceId, displayName = name });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Authed(client, body.RootElement.GetProperty("accessToken").GetString()!);
        return body.RootElement;
    }

    private static void Authed(HttpClient client, string token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    private static async Task<HttpResponseMessage> Send(HttpClient client, string path, string key, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }

    private static async Task<JsonDocument> Json(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.BadRequest || response.StatusCode == HttpStatusCode.Conflict || response.StatusCode == HttpStatusCode.Unauthorized,
            text);
        return JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text);
    }

    private static float Amount(JsonElement city, string id)
    {
        foreach (var row in city.GetProperty("resources").EnumerateArray())
        {
            if (row.GetProperty("id").GetString() == id) return row.GetProperty("amount").GetSingle();
        }
        throw new InvalidOperationException(id);
    }

    private static JsonElement Building(JsonElement city, string kind)
    {
        foreach (var row in city.GetProperty("buildings").EnumerateArray())
        {
            if (row.GetProperty("kind").GetString() == kind) return row;
        }
        throw new InvalidOperationException(kind);
    }
}

[Collection("cap")]
public class CapTests : IAsyncLifetime
{
    private readonly CapFactory _factory;
    public CapTests(CapFactory factory) => _factory = factory;
    public Task InitializeAsync() => _factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task A_full_state_opens_the_next_one()
    {
        var client = _factory.CreateClient();
        var first = await client.PostAsJsonAsync("/api/auth/guest", new { deviceId = "device-" + Guid.NewGuid().ToString("N"), displayName = "One" });
        var second = await client.PostAsJsonAsync("/api/auth/guest", new { deviceId = "device-" + Guid.NewGuid().ToString("N"), displayName = "Two" });
        var firstBody = await first.Content.ReadFromJsonAsync<JsonElement>();
        var secondBody = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("state-001", firstBody.GetProperty("stateId").GetString());
        Assert.Equal("state-002", secondBody.GetProperty("stateId").GetString());
    }
}

[Collection("limit")]
public class RateLimitTests : IAsyncLifetime
{
    private readonly LimitFactory _factory;
    public RateLimitTests(LimitFactory factory) => _factory = factory;
    public Task InitializeAsync() => _factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task The_api_returns_429_after_the_window_is_spent()
    {
        var client = _factory.CreateClient();
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/modules")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/modules")).StatusCode);
    }

    [Fact]
    public async Task The_memory_limiter_resets_with_a_new_window()
    {
        var limiter = new MemoryWindowLimiter();
        Assert.True(await limiter.AllowAsync("memory-window", 1, TimeSpan.FromMilliseconds(30), CancellationToken.None));
        Assert.False(await limiter.AllowAsync("memory-window", 1, TimeSpan.FromMilliseconds(30), CancellationToken.None));
        await Task.Delay(40);
        Assert.True(await limiter.AllowAsync("memory-window", 1, TimeSpan.FromMilliseconds(30), CancellationToken.None));
    }
}

[Collection("redis")]
public class RedisLimitTests : IAsyncLifetime
{
    private readonly RedisFactory _factory;
    public RedisLimitTests(RedisFactory factory) => _factory = factory;
    public Task InitializeAsync() => _factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Redis_enforces_the_same_window()
    {
        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/catalog")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/catalog")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/catalog")).StatusCode);
    }
}
