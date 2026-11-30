using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace CastleWars.Server.Infrastructure;

/// <summary>One fingerprint per (account, Idempotency-Key): the first request's method, path and body.</summary>
public sealed class IdempotencyRequest
{
    public Guid AccountId { get; set; }
    public string Key { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// Rejects a reused Idempotency-Key whose request differs from the first one (spec §16: same key with a different
/// payload is rejected). A matching retry passes through and the service replays its stored result from the ledger.
/// </summary>
public sealed class IdempotencyGuardMiddleware
{
    private readonly RequestDelegate _next;

    public IdempotencyGuardMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext http, CastleWarsDb db)
    {
        if (!HttpMethods.IsPost(http.Request.Method) || !http.Request.Path.StartsWithSegments("/api")
            || !http.Request.Headers.TryGetValue("Idempotency-Key", out var raw)
            || !Guid.TryParse(http.User.FindFirst("sub")?.Value, out var accountId))
        {
            await _next(http);
            return;
        }
        var key = raw.ToString().Trim();
        if (!InputRules.IdempotencyKey(key)) { await _next(http); return; }

        http.Request.EnableBuffering();
        string body;
        using (var reader = new StreamReader(http.Request.Body, Encoding.UTF8, false, 4096, leaveOpen: true))
            body = await reader.ReadToEndAsync(http.RequestAborted);
        http.Request.Body.Position = 0;
        var fingerprint = Fingerprint(http.Request.Method, http.Request.Path.Value ?? "", body);

        var now = DateTimeOffset.UtcNow;
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO idempotency_requests (account_id, key, fingerprint, created_at) VALUES ({accountId}, {key}, {fingerprint}, {now}) ON CONFLICT (account_id, key) DO NOTHING",
            http.RequestAborted);
        var stored = await db.IdempotencyRequests.AsNoTracking()
            .Where(r => r.AccountId == accountId && r.Key == key).Select(r => r.Fingerprint).SingleAsync(http.RequestAborted);
        if (stored != fingerprint)
        {
            http.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            await http.Response.WriteAsJsonAsync(new { error = "idempotency_mismatch", message = "That Idempotency-Key was already used for a different request. Send a new key." }, http.RequestAborted);
            return;
        }
        await _next(http);
    }

    public static string Fingerprint(string method, string path, string body)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(method.ToUpperInvariant() + " " + path.ToLowerInvariant() + "\n" + body));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
