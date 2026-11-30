using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace CastleWars.Server.Infrastructure;

public sealed class AuthOptions
{
    public string Issuer { get; set; } = "castlewars";
    public string Audience { get; set; } = "castlewars";
    public int AccessTokenMinutes { get; set; } = 60;
    public int RefreshTokenDays { get; set; } = 14;
    public string SigningKey { get; set; } = "";
}

public sealed class PasswordService
{
    private readonly PasswordHasher<Account> _hasher = new();

    public string Hash(Account account, string password) => _hasher.HashPassword(account, password);

    public bool Verify(Account account, string hash, string password) =>
        _hasher.VerifyHashedPassword(account, hash, password) != PasswordVerificationResult.Failed;
}

public sealed class TokenService
{
    private readonly AuthOptions _options;
    private readonly SigningCredentials _credentials;

    public TokenService(AuthOptions options)
    {
        _options = options;
        _credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey)),
            SecurityAlgorithms.HmacSha256);
    }

    public (string token, DateTimeOffset expires) CreateAccessToken(Account account, string displayName)
    {
        var expires = DateTimeOffset.UtcNow.AddMinutes(_options.AccessTokenMinutes);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, account.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.UniqueName, displayName),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };
        var jwt = new JwtSecurityToken(
            _options.Issuer,
            _options.Audience,
            claims,
            notBefore: DateTime.UtcNow.AddSeconds(-5),
            expires: expires.UtcDateTime,
            signingCredentials: _credentials);
        return (new JwtSecurityTokenHandler().WriteToken(jwt), expires);
    }

    public string NewRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static string HashRefresh(string token)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

public static class InputRules
{
    public static bool DeviceId(string? value) =>
        value != null && System.Text.RegularExpressions.Regex.IsMatch(value, "^[A-Za-z0-9_-]{16,80}$");

    public static bool IdempotencyKey(string? value) =>
        value != null && System.Text.RegularExpressions.Regex.IsMatch(value, "^[A-Za-z0-9_-]{8,80}$");

    public static bool DisplayName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var trimmed = value.Trim();
        if (trimmed.Length < 2 || trimmed.Length > 24) return false;
        foreach (var ch in trimmed)
        {
            if (char.IsLetterOrDigit(ch) || ch == ' ' || ch == '\'' || ch == '-') continue;
            return false;
        }
        return true;
    }

    public static bool Email(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 120) return false;
        try
        {
            var address = new System.Net.Mail.MailAddress(value);
            return address.Address == value.Trim();
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static bool Password(string? value) => value != null && value.Length >= 8 && value.Length <= 128;

    public static bool SkinId(string? value)
    {
        if (string.IsNullOrEmpty(value)) return true;
        return System.Text.RegularExpressions.Regex.IsMatch(value, "^[a-z0-9_-]{1,40}$");
    }
}
