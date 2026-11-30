using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CastleWars.Server.Tests;

/// <summary>P0 fixes from docs/AUDIT.md: X-02 idempotency fingerprint, A-03 refresh race, A-04 guest race.</summary>
[Collection("api")]
public class SecurityTests : IAsyncLifetime
{
    private readonly ApiFactory _factory;
    public SecurityTests(ApiFactory factory) => _factory = factory;
    public Task InitializeAsync() => _factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static async Task<JsonElement> Guest(HttpClient client, string device)
    {
        var response = await client.PostAsJsonAsync("/api/auth/guest", new { deviceId = device, displayName = "Aamir" });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static Task<HttpResponseMessage> Post(HttpClient client, string path, string key, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.Add("Idempotency-Key", key);
        return client.SendAsync(request);
    }

    [Fact]
    public async Task Reused_idempotency_key_with_a_different_payload_is_rejected()
    {
        var client = _factory.CreateClient();
        var auth = await Guest(client, "device-" + Guid.NewGuid().ToString("N"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());

        var first = await Post(client, "/api/world", "same-key-0001", new { action = "chat", text = "hello" });
        var retry = await Post(client, "/api/world", "same-key-0001", new { action = "chat", text = "hello" });
        var other = await Post(client, "/api/world", "same-key-0001", new { action = "chat", text = "a different message" });
        var otherRoute = await Post(client, "/api/progress", "same-key-0001", new { action = "chat", text = "hello" });

        Assert.NotEqual(HttpStatusCode.UnprocessableEntity, first.StatusCode);
        Assert.Equal(first.StatusCode, retry.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await retry.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, other.StatusCode);
        Assert.Contains("idempotency_mismatch", await other.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, otherRoute.StatusCode);
    }

    [Fact]
    public async Task One_refresh_token_cannot_be_redeemed_twice_even_concurrently()
    {
        var client = _factory.CreateClient();
        var auth = await Guest(client, "device-" + Guid.NewGuid().ToString("N"));
        var refresh = auth.GetProperty("refreshToken").GetString();
        var attempts = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            _factory.CreateClient().PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh })));
        Assert.Equal(1, attempts.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.All(attempts.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode));
    }

    [Fact]
    public async Task Parallel_guest_sign_ins_for_one_device_get_one_kingdom()
    {
        var device = "device-" + Guid.NewGuid().ToString("N");
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Guest(_factory.CreateClient(), device)));
        var ids = results.Select(r => r.GetProperty("accountId").GetGuid()).Distinct().ToList();
        Assert.Single(ids);
    }
}
