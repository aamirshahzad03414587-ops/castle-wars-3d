namespace CastleWars.Server.Infrastructure;

public interface IWindowLimiter
{
    Task<bool> AllowAsync(string partition, int limit, TimeSpan window, CancellationToken cancellationToken);
}

public sealed class MemoryWindowLimiter : IWindowLimiter
{
    private readonly Dictionary<string, Bucket> _buckets = new();

    public Task<bool> AllowAsync(string partition, int limit, TimeSpan window, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        lock (_buckets)
        {
            if (!_buckets.TryGetValue(partition, out var bucket) || now - bucket.Start >= window)
            {
                bucket = new Bucket { Start = now, Count = 0 };
                _buckets[partition] = bucket;
            }
            bucket.Count++;
            return Task.FromResult(bucket.Count <= limit);
        }
    }

    private sealed class Bucket
    {
        public DateTimeOffset Start { get; set; }
        public int Count { get; set; }
    }
}

/// <summary>
/// Shared window counter in Redis / Render Key Value. A free Key Value instance is in-memory only and may restart at
/// any time, so any Redis error falls back to the in-process counter instead of failing the request.
/// </summary>
public sealed class RedisWindowLimiter : IWindowLimiter
{
    private readonly StackExchange.Redis.IConnectionMultiplexer _redis;
    private readonly string _prefix;
    private readonly MemoryWindowLimiter _fallback = new();

    public RedisWindowLimiter(string connectionString, string prefix)
    {
        var options = StackExchange.Redis.ConfigurationOptions.Parse(ConnectionStrings.Redis(connectionString));
        options.AbortOnConnectFail = false;
        options.ConnectTimeout = 3000;
        options.SyncTimeout = 2000;
        _redis = StackExchange.Redis.ConnectionMultiplexer.Connect(options);
        _prefix = prefix;
    }

    public async Task<bool> AllowAsync(string partition, int limit, TimeSpan window, CancellationToken cancellationToken)
    {
        try { return await CountAsync(partition, limit, window); }
        catch (Exception ex) when (ex is StackExchange.Redis.RedisException || ex is TimeoutException)
        {
            return await _fallback.AllowAsync(partition, limit, window, cancellationToken);
        }
    }

    private async Task<bool> CountAsync(string partition, int limit, TimeSpan window)
    {
        var db = _redis.GetDatabase();
        var windowSeconds = Math.Max(1, (long)window.TotalSeconds);
        var windowId = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / windowSeconds;
        var key = $"{_prefix}:{partition}:{windowId}";
        var count = await db.StringIncrementAsync(key);
        if (count == 1)
        {
            await db.KeyExpireAsync(key, window + TimeSpan.FromSeconds(5));
        }
        return count <= limit;
    }
}

public sealed class RateLimitOptions
{
    public int ApiPermitLimit { get; set; } = 120;
    public int AuthPermitLimit { get; set; } = 20;
    public int WindowSeconds { get; set; } = 60;
}

public sealed class RateLimitMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IWindowLimiter _limiter;
    private readonly RateLimitOptions _options;

    public RateLimitMiddleware(RequestDelegate next, IWindowLimiter limiter, RateLimitOptions options)
    {
        _next = next;
        _limiter = limiter;
        _options = options;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? "";
        if (path == "/health" || path == "/")
        {
            await _next(context);
            return;
        }
        if (!path.StartsWith("/api", StringComparison.Ordinal) && !path.StartsWith("/ws", StringComparison.Ordinal))
        {
            await _next(context);
            return;
        }

        var auth = path.StartsWith("/api/auth", StringComparison.Ordinal);
        var limit = auth ? _options.AuthPermitLimit : _options.ApiPermitLimit;
        var subject = context.User.FindFirst("sub")?.Value;
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var partition = (auth ? "auth:" : "api:") + (subject ?? ip);
        var allowed = await _limiter.AllowAsync(partition, limit, TimeSpan.FromSeconds(Math.Max(1, _options.WindowSeconds)), context.RequestAborted);
        if (!allowed)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync("{\"error\":\"rate_limited\",\"message\":\"Too many requests. Wait a moment and try again.\"}");
            return;
        }
        await _next(context);
    }
}
