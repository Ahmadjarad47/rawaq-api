using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Rawaq.Application.Abstractions.Authentication;

namespace Rawaq.Infrastructure.Authentication;

/// <summary>
/// HS256 access tokens (<c>sub</c>, <c>sid</c>, <c>jti</c>, <c>iat</c>, <c>exp</c>, plus the display <c>name</c> the audit log snapshots;
/// 15 minutes, no permissions inside) and random 32 byte refresh tokens stored only as SHA-256.
/// </summary>
public sealed class JwtTokenService : ITokenService
{
    public const int AccessTokenSeconds = 900;

    private readonly string _issuer;
    private readonly string _audience;
    private readonly SigningCredentials _credentials;
    private readonly JsonWebTokenHandler _handler = new();

    public JwtTokenService(IConfiguration configuration)
    {
        var key = configuration["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(key) || key.Length < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be configured (at least 32 characters).");
        }

        _issuer = configuration["Jwt:Issuer"] ?? "rawaq";
        _audience = configuration["Jwt:Audience"] ?? "rawaq";
        _credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);
    }

    public AccessToken IssueAccessToken(Guid userId, Guid sessionId, string userName, DateTimeOffset now)
    {
        var expires = now.AddSeconds(AccessTokenSeconds);
        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _issuer,
            Audience = _audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = _credentials,
            Claims = new Dictionary<string, object>
            {
                [JwtClaims.Subject] = userId.ToString(),
                [JwtClaims.SessionId] = sessionId.ToString(),
                [JwtClaims.Name] = userName,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N"),
            },
        });
        return new AccessToken(token, AccessTokenSeconds, expires);
    }

    public string NewRefreshToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public byte[] HashRefreshToken(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}
