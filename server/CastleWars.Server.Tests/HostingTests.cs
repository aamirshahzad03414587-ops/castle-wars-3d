using CastleWars.Server.Infrastructure;
using Npgsql;

namespace CastleWars.Server.Tests;

public class HostingTests
{
    [Fact]
    public void Render_style_postgres_urls_become_npgsql_keyword_strings()
    {
        var s = new NpgsqlConnectionStringBuilder(ConnectionStrings.Postgres("postgresql://castle_user:p%40ss:w0rd@dpg-abc123-a:5432/castlewars_db?sslmode=require"));
        Assert.Equal("dpg-abc123-a", s.Host);
        Assert.Equal(5432, s.Port);
        Assert.Equal("castlewars_db", s.Database);
        Assert.Equal("castle_user", s.Username);
        Assert.Equal("p@ss:w0rd", s.Password);
        Assert.Equal(SslMode.Require, s.SslMode);
        var keyword = "Host=127.0.0.1;Port=5432;Database=castlewars;Username=castlewars;Password=x";
        Assert.Equal(keyword, ConnectionStrings.Postgres(keyword));
    }

    [Fact]
    public void Render_style_redis_urls_become_stackexchange_options()
    {
        Assert.Equal("red-abc123:6379,abortConnect=false", ConnectionStrings.Redis("redis://red-abc123:6379"));
        Assert.Equal("host.example:6380,user=default,password=s3cret,ssl=true,abortConnect=false", ConnectionStrings.Redis("rediss://default:s3cret@host.example:6380"));
        Assert.Equal("localhost:6379", ConnectionStrings.Redis("localhost:6379"));
    }
}
