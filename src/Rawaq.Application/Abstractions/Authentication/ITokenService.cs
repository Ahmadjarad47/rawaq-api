namespace Rawaq.Application.Abstractions.Authentication;

/// <summary>Issues access tokens (JWT, 15 minutes, no permissions inside) and rotating refresh tokens.</summary>
public interface ITokenService
{
    AccessToken IssueAccessToken(Guid userId, Guid sessionId, string userName, DateTimeOffset now);

    /// <summary>A new random refresh token (shown to the client once; only its hash is stored).</summary>
    string NewRefreshToken();

    byte[] HashRefreshToken(string token);
}

/// <summary>An access token with its lifetime in seconds (<c>expiresIn</c>).</summary>
public sealed record AccessToken(string Token, int ExpiresIn, DateTimeOffset ExpiresAt);
