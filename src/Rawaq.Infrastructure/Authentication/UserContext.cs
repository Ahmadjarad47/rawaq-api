using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Rawaq.Application.Abstractions.Authentication;

namespace Rawaq.Infrastructure.Authentication;

/// <summary>The caller of the current HTTP request, read from the validated Bearer token (claims <c>sub</c>, <c>sid</c>, <c>name</c>).</summary>
public sealed class UserContext(IHttpContextAccessor accessor) : IUserContext
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId => Guid.TryParse(Principal?.FindFirstValue(JwtClaims.Subject), out var id) ? id : null;

    public Guid? SessionId => Guid.TryParse(Principal?.FindFirstValue(JwtClaims.SessionId), out var id) ? id : null;

    public string? UserName => Principal?.FindFirstValue(JwtClaims.Name);

    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
