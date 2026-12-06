namespace Rawaq.Application.Features.Identity.Auth.Common;

/// <summary>
/// What login and refresh produce. The API sends the access token and the user in the body and the refresh token only in the
/// <c>rawaq_rt</c> cookie.
/// </summary>
public sealed record SessionResult(string AccessToken, int ExpiresIn, MeResponse User, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);
