using Npgsql;

namespace CastleWars.Server.Infrastructure;

/// <summary>
/// Hosting platforms (Render among them) hand out URL-style connection strings:
/// <c>postgresql://user:pass@host:5432/db</c> and <c>redis://user:pass@host:6379</c>. Npgsql and StackExchange.Redis
/// want their own keyword formats, so both are translated here. Keyword strings pass through unchanged.
/// </summary>
public static class ConnectionStrings
{
    public static string Postgres(string value)
    {
        value = value.Trim();
        if (!value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) && !value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return value;
        var uri = new Uri(value);
        var b = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
        };
        var user = uri.UserInfo.Split(':', 2);
        if (user.Length > 0 && user[0].Length > 0) b.Username = Uri.UnescapeDataString(user[0]);
        if (user.Length > 1) b.Password = Uri.UnescapeDataString(user[1]);
        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(kv[0]);
            var val = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]) : "";
            if (key.Equals("sslmode", StringComparison.OrdinalIgnoreCase) && Enum.TryParse<SslMode>(val.Replace("-", ""), true, out var mode)) b.SslMode = mode;
        }
        return b.ConnectionString;
    }

    public static string Redis(string value)
    {
        value = value.Trim();
        bool tls = value.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase);
        if (!tls && !value.StartsWith("redis://", StringComparison.OrdinalIgnoreCase)) return value;
        var uri = new Uri(value);
        var parts = new List<string> { uri.Host + ":" + (uri.Port > 0 ? uri.Port : 6379) };
        var user = uri.UserInfo.Split(':', 2);
        if (user.Length == 2) { if (user[0].Length > 0) parts.Add("user=" + Uri.UnescapeDataString(user[0])); parts.Add("password=" + Uri.UnescapeDataString(user[1])); }
        else if (user.Length == 1 && user[0].Length > 0) parts.Add("password=" + Uri.UnescapeDataString(user[0]));
        if (tls) parts.Add("ssl=true");
        parts.Add("abortConnect=false");
        return string.Join(",", parts);
    }
}
