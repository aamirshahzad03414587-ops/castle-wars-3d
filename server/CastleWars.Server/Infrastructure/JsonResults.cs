using System.Text;
using System.Text.Json;
using CastleWars.Server.Contracts;

namespace CastleWars.Server.Infrastructure;

public readonly record struct ApiReply(int Status, string Json, bool Replay);

public sealed class RawJsonResult : IResult
{
    private readonly string _json;
    private readonly int _status;
    private readonly bool _replay;

    public RawJsonResult(string json, int status, bool replay)
    {
        _json = json;
        _status = status;
        _replay = replay;
    }

    public async Task ExecuteAsync(HttpContext httpContext)
    {
        httpContext.Response.StatusCode = _status;
        httpContext.Response.ContentType = "application/json; charset=utf-8";
        if (_replay)
        {
            httpContext.Response.Headers["X-Idempotent-Replay"] = "true";
        }
        await httpContext.Response.WriteAsync(_json, Encoding.UTF8);
    }
}

public static class JsonResults
{
    public static IResult From(ApiReply reply) => new RawJsonResult(reply.Json, reply.Status, reply.Replay);

    public static string Serialize(object value) => JsonSerializer.Serialize(value, ApiJson.Options);
}
