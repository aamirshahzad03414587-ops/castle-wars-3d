using System.Text;
using CastleWars.Server.Infrastructure;
using CastleWars.Server.Modules;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

const string DevKey = "dev-only-castle-wars-signing-key-change-before-deploy-0001";
var signingKey = builder.Configuration["Auth:SigningKey"];
if (string.IsNullOrWhiteSpace(signingKey)) signingKey = DevKey;
var allowDevKey = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Test");
if (!allowDevKey && (signingKey == DevKey || signingKey.Length < 32))
{
    throw new InvalidOperationException("Set Auth:SigningKey to a unique secret of at least 32 characters before running outside Development.");
}
if (signingKey.Length < 32)
{
    throw new InvalidOperationException("Auth:SigningKey must be at least 32 characters.");
}

var auth = builder.Configuration.GetSection("Auth").Get<AuthOptions>() ?? new AuthOptions();
auth.SigningKey = signingKey;
var kingdom = builder.Configuration.GetSection("Kingdom").Get<KingdomOptions>() ?? new KingdomOptions();
var rate = builder.Configuration.GetSection("RateLimit").Get<RateLimitOptions>() ?? new RateLimitOptions();

builder.Services.AddSingleton(auth);
builder.Services.AddSingleton(kingdom);
builder.Services.AddSingleton(rate);
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<PasswordService>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<CityNotifier>();
builder.Services.AddScoped<GameServices>();

var postgres = ConnectionStrings.Postgres(builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("ConnectionStrings:Postgres is required."));
builder.Services.AddDbContext<CastleWarsDb>(options =>
    options.UseNpgsql(postgres).UseSnakeCaseNamingConvention());

var redis = builder.Configuration.GetConnectionString("Redis");
if (string.IsNullOrWhiteSpace(redis))
{
    builder.Services.AddSingleton<IWindowLimiter, MemoryWindowLimiter>();
}
else
{
    builder.Services.AddSingleton<IWindowLimiter>(_ => new RedisWindowLimiter(redis, "castlewars"));
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = auth.Issuer,
            ValidateAudience = true,
            ValidAudience = auth.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "unique_name",
            RoleClaimType = "role"
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(accessToken) && context.HttpContext.Request.Path.StartsWithSegments("/ws"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

if (!builder.Environment.IsEnvironment("Test"))
{
    var port = Environment.GetEnvironmentVariable("PORT");
    if (string.IsNullOrWhiteSpace(port)) port = "5088";
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

// behind a hosting proxy (Render) the client address arrives in X-Forwarded-For; the guest/auth rate limit keys on it
var behindProxy = builder.Configuration.GetValue<bool>("Hosting:BehindProxy");
if (behindProxy)
{
    builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
        o.ForwardLimit = 1;
        o.KnownNetworks.Clear();
        o.KnownProxies.Clear();
    });
}

var app = builder.Build();
if (behindProxy) app.UseForwardedHeaders();
app.UseCors();
app.UseWebSockets();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<RateLimitMiddleware>();
app.UseMiddleware<IdempotencyGuardMiddleware>();
Endpoints.Map(app);

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CastleWarsDb>();
    await db.Database.MigrateAsync();
    await LedgerGuard.EnsureAsync(db, CancellationToken.None);
}

if (signingKey == DevKey)
{
    app.Logger.LogWarning("Castle Wars is using the development signing key. Do not expose this process.");
}

app.Run();

public partial class Program;
