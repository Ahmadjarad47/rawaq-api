using Microsoft.AspNetCore.Authorization;
using Rawaq.Application.Abstractions.Authentication;

namespace Rawaq.Infrastructure.Authentication;

/// <summary>Checks the permission against the user current access (cached, evicted on every change), so a revoked permission applies on the next request.</summary>
public sealed class PermissionAuthorizationHandler(IPermissionResolver resolver) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (Guid.TryParse(context.User.FindFirst(JwtClaims.Subject)?.Value, out var userId)
            && await resolver.HasPermissionAsync(userId, requirement.Permission, CancellationToken.None))
        {
            context.Succeed(requirement);
        }
    }
}
