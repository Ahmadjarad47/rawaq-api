using Rawaq.Application.Features.Identity.Auth.Common;

namespace Rawaq.Api.Endpoints.Identity.Auth.Common;

/// <summary>The body of login and refresh. The refresh token travels in the cookie only.</summary>
public sealed record SessionResponse(string AccessToken, int ExpiresIn, MeResponse User);
