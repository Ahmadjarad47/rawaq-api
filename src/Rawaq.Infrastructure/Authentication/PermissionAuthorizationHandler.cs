using Microsoft.AspNetCore.Authorization;
using Rawaq.Application.Abstractions.Authentication;

namespace Rawaq.Infrastructure.Authentication;

/// <summary>Checks the permission against the user current access (cached, evicted on every change), so a revoked permission applies on the next request. A requirement of several keys joined by <c>|</c> needs any one of them.</summary>
public sealed class PermissionAuthorizationHandler(IPermissionResolver resolver) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (!Guid.TryParse(context.User.FindFirst(JwtClaims.Subject)?.Value, out var userId))
        {
            return;
        }

        foreach (var permission in requirement.Permission.Split('|'))
        {
            if (await resolver.HasPermissionAsync(userId, permission, CancellationToken.None))
            {
                context.Succeed(requirement);
                return;
            }
        }
    }
}
